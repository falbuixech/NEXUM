using Microsoft.Win32;
using Nexum.Properties;

namespace Nexum.Platform;

/// <summary>
/// Identidad que el código necesita del producto: la carpeta de datos, la carpeta heredada y el canal
/// de ejecución. El nombre visible no vive aquí: está en los diccionarios de idioma y en el manifiesto
/// del paquete, que son los sitios que lo muestran.
/// </summary>
public static class AppIdentity
{
    /// <summary>Nombre de la carpeta de datos en LocalApplicationData.</summary>
    public const string DataFolderName = "Nexum";

    /// <summary>
    /// Carpeta de datos de la versión anterior del producto (Lumon). Se conserva solo para migrar sus
    /// datos la primera vez que arranca esta versión; no se vuelve a escribir en ella.
    /// </summary>
    public const string LegacyDataFolderName = "Lumon";

    /// <summary>
    /// Sufijo que separa los canales de distribución en los nombres de mutex y de tubería. Una
    /// instalación empaquetada y una copia portable deben poder convivir en el mismo equipo sin
    /// robarse los mensajes de la otra.
    /// </summary>
    public static string Channel => IsPackaged ? "packaged" : "desktop";

    /// <summary>
    /// Verdadero cuando el proceso tiene identidad de paquete. La comprobación se hace una sola vez:
    /// la identidad no cambia durante la vida del proceso.
    /// </summary>
    public static bool IsPackaged { get; } = DetectPackaged();

    private static bool DetectPackaged()
    {
        try
        {
            _ = global::Windows.ApplicationModel.Package.Current.Id.Name;
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }
}

/// <summary>
/// Diferencias entre ejecutarse con identidad de paquete (Microsoft Store o MSIX instalado) y
/// ejecutarse como aplicación de escritorio sin empaquetar. Todo lo que depende de esa identidad se
/// resuelve aquí, de modo que el resto del código no consulta cómo se distribuyó la aplicación.
/// </summary>
public interface IAppEnvironment
{
    /// <summary>Verdadero cuando la aplicación corre con identidad de paquete.</summary>
    bool IsPackaged { get; }

    /// <summary>Carpeta raíz donde se guardan preferencias, base de datos, caché y registros.</summary>
    string DataRoot { get; }

    /// <summary>Registro del arranque automático con Windows.</summary>
    IStartupRegistrar Startup { get; }
}

/// <summary>Arranque automático al iniciar sesión, con una implementación por modo de ejecución.</summary>
public interface IStartupRegistrar
{
    /// <summary>
    /// Estado conocido del arranque automático. Nunca bloquea el hilo de interfaz: es una lectura
    /// instantánea de un valor ya resuelto por la implementación.
    /// </summary>
    bool IsEnabled();

    /// <summary>
    /// Consulta el estado real al sistema. En modo empaquetado la respuesta la da Windows, así que
    /// puede no coincidir con <see cref="IsEnabled"/> si el valor cacheado aún no se había refrescado.
    /// </summary>
    Task<bool> IsEnabledAsync();

    /// <summary>
    /// Activa o desactiva el arranque automático. Es asíncrono porque en modo empaquetado la petición
    /// la resuelve Windows y puede tardar o requerir confirmación del usuario. Devuelve el estado que
    /// quedó aplicado.
    /// </summary>
    Task<bool> SetEnabledAsync(bool enabled);

    /// <summary>
    /// Retira los registros de arranque de versiones anteriores del producto. En el canal empaquetado
    /// no hay nada que retirar y la implementación no hace nada.
    /// </summary>
    void MigrateLegacyRegistration();
}

/// <summary>
/// Acceso mínimo al almacén de valores de arranque con Windows. Se abstrae para poder probar la
/// migración del valor heredado sin escribir en el registro real.
/// </summary>
public interface IStartupValueStore
{
    string? Read(string name);

    void Write(string name, string value);

    void Delete(string name);
}

/// <summary>
/// Migración del valor de arranque de la versión anterior del producto. Cuando la aplicación cambia de
/// nombre, el valor antiguo queda apuntando a un ejecutable que ya no existe y Windows falla al
/// intentar arrancarlo en cada inicio de sesión.
/// </summary>
public static class StartupValueMigration
{
    /// <summary>
    /// Mueve la intención de arrancar con Windows del nombre anterior al actual.
    /// </summary>
    /// <param name="store">Almacén de valores (el registro en producción, un diccionario en pruebas).</param>
    /// <param name="legacyName">Nombre del valor de la versión anterior.</param>
    /// <param name="currentName">Nombre del valor actual.</param>
    /// <param name="executable">Ruta del ejecutable que debe quedar registrada.</param>
    /// <returns>Verdadero si había un valor heredado y se ha retirado.</returns>
    public static bool Migrate(
        IStartupValueStore store,
        string legacyName,
        string currentName,
        string executable)
    {
        if (store.Read(legacyName) is null)
        {
            return false;
        }

        // Si el ajuste actual no existe, se conserva la intención del usuario apuntando al ejecutable
        // que hay ahora. Si ya existe, se respeta su valor y solo se retira el obsoleto.
        if (store.Read(currentName) is null && !string.IsNullOrWhiteSpace(executable))
        {
            store.Write(currentName, $"\"{executable}\"");
        }

        store.Delete(legacyName);
        return true;
    }
}

/// <summary>
/// Arranque mediante la clave Run del usuario. Es la vía correcta cuando no hay identidad de paquete
/// y no requiere privilegios administrativos.
/// </summary>
public sealed class RegistryStartupRegistrar : IStartupRegistrar
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = AppIdentity.DataFolderName;

    public bool IsEnabled()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            return key?.GetValue(ValueName) is string;
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>La lectura del registro ya es inmediata; la tarea nace terminada.</summary>
    public Task<bool> IsEnabledAsync() => Task.FromResult(IsEnabled());

    /// <summary>
    /// La escritura en el registro es inmediata, así que la tarea ya está terminada cuando se devuelve.
    /// Se mantiene la firma asíncrona para que los dos modos compartan el mismo contrato.
    /// </summary>
    public Task<bool> SetEnabledAsync(bool enabled) => Task.FromResult(SetEnabledCore(enabled));

    /// <summary>
    /// Retira el valor de arranque del nombre anterior del producto, conservando la intención de
    /// arrancar con Windows si estaba activado.
    /// </summary>
    public void MigrateLegacyRegistration()
    {
        try
        {
            StartupValueMigration.Migrate(
                new RegistryStartupValueStore(),
                AppIdentity.LegacyDataFolderName,
                ValueName,
                Environment.ProcessPath ?? string.Empty);
        }
        catch (Exception)
        {
            // Un registro inaccesible no debe impedir el arranque de la aplicación.
        }
    }

    private static bool SetEnabledCore(bool enabled)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKey);
            if (key is null)
            {
                return false;
            }

            if (enabled)
            {
                string executable = Environment.ProcessPath ?? string.Empty;
                key.SetValue(ValueName, $"\"{executable}\"");
            }
            else
            {
                key.DeleteValue(ValueName, throwOnMissingValue: false);
            }

            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>Vista del registro sobre la clave Run del usuario actual.</summary>
    private sealed class RegistryStartupValueStore : IStartupValueStore
    {
        public string? Read(string name)
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            return key?.GetValue(name) as string;
        }

        public void Write(string name, string value)
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKey);
            key?.SetValue(name, value);
        }

        public void Delete(string name)
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true);
            key?.DeleteValue(name, throwOnMissingValue: false);
        }
    }
}

/// <summary>
/// Arranque mediante la tarea de inicio declarada en el manifiesto del paquete. Windows la reconoce
/// sin escribir en el registro y el usuario puede desactivarla desde la configuración del sistema.
/// </summary>
public sealed class PackagedStartupRegistrar : IStartupRegistrar
{
    /// <summary>Identificador de la tarea declarada en Package.appxmanifest.</summary>
    private const string TaskId = "NexumStartup";

    /// <summary>
    /// Último estado conocido. La consulta real a Windows es asíncrona, así que se resuelve en segundo
    /// plano al construir el registro y cada vez que se cambia el ajuste. La lectura desde la interfaz
    /// devuelve este valor y nunca bloquea el hilo de interfaz.
    /// </summary>
    private volatile bool _enabled;

    public PackagedStartupRegistrar()
    {
        _ = RefreshAsync();
    }

    public bool IsEnabled() => _enabled;

    /// <summary>Consulta el estado a Windows y actualiza el valor cacheado.</summary>
    public async Task<bool> IsEnabledAsync()
    {
        await RefreshAsync();
        return _enabled;
    }

    public async Task<bool> SetEnabledAsync(bool enabled)
    {
        try
        {
            var task = await global::Windows.ApplicationModel.StartupTask.GetAsync(TaskId);
            if (task is null)
            {
                return false;
            }

            if (enabled)
            {
                var result = await task.RequestEnableAsync();
                _enabled = result is global::Windows.ApplicationModel.StartupTaskState.Enabled
                    or global::Windows.ApplicationModel.StartupTaskState.EnabledByPolicy;
            }
            else
            {
                task.Disable();
                _enabled = false;
            }

            return _enabled;
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>
    /// En el canal empaquetado el arranque lo gobierna la tarea del manifiesto, que se elimina con el
    /// propio paquete: no hay valores de registro que retirar.
    /// </summary>
    public void MigrateLegacyRegistration()
    {
    }

    /// <summary>
    /// Lee el estado real de la tarea de inicio. Si el paquete no la declara, el ajuste queda
    /// desactivado en lugar de provocar un error en la interfaz.
    /// </summary>
    private async Task RefreshAsync()
    {
        try
        {
            var task = await global::Windows.ApplicationModel.StartupTask.GetAsync(TaskId);
            _enabled = task?.State is global::Windows.ApplicationModel.StartupTaskState.Enabled
                or global::Windows.ApplicationModel.StartupTaskState.EnabledByPolicy;
        }
        catch (Exception)
        {
            _enabled = false;
        }
    }
}

/// <summary>Entorno de la aplicación sin empaquetar: datos en LocalApplicationData y arranque por Run.</summary>
public sealed class DesktoppedAppEnvironment : IAppEnvironment
{
    public DesktoppedAppEnvironment(string dataRoot)
    {
        DataRoot = dataRoot;
    }

    public bool IsPackaged => false;

    public string DataRoot { get; }

    public IStartupRegistrar Startup { get; } = new RegistryStartupRegistrar();
}

/// <summary>
/// Entorno de la aplicación empaquetada: datos en la carpeta local del paquete y arranque mediante la
/// tarea de inicio del manifiesto.
/// </summary>
public sealed class PackagedAppEnvironment : IAppEnvironment
{
    public PackagedAppEnvironment(string dataRoot)
    {
        DataRoot = dataRoot;
    }

    public bool IsPackaged => true;

    public string DataRoot { get; }

    public IStartupRegistrar Startup { get; } = new PackagedStartupRegistrar();
}

/// <summary>
/// Elige el entorno de ejecución y migra, si hace falta, los datos de instalaciones anteriores:
/// primero los de la versión con el nombre anterior del producto y después los de una copia portable
/// de esta misma versión. La migración solo se ejecuta una vez por destino.
/// </summary>
public static class AppEnvironmentFactory
{
    /// <param name="configuration">
    /// Catálogo de configuración, ya cargado. Se usa para conocer los nombres reales de las carpetas
    /// que hay que migrar en lugar de repetirlos como literales.
    /// </param>
    /// <param name="localAppDataRoot">
    /// Raíz alternativa de datos locales. Solo la usan las pruebas, para trabajar sobre una carpeta
    /// temporal en lugar de la carpeta real del usuario.
    /// </param>
    public static IAppEnvironment Create(AppConfiguration configuration, string? localAppDataRoot = null)
    {
        string localAppData = string.IsNullOrWhiteSpace(localAppDataRoot)
            ? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)
            : localAppDataRoot!;

        string currentRoot = Path.Combine(localAppData, AppIdentity.DataFolderName);
        string legacyRoot = Path.Combine(localAppData, AppIdentity.LegacyDataFolderName);

        if (AppIdentity.IsPackaged && TryGetPackagedDataRoot(out string? packagedRoot))
        {
            // La carpeta del paquete es distinta de la de escritorio: se recogen los dos orígenes
            // posibles para que nadie pierda sus marcadores al pasar a la versión de la Store.
            MigrateData(legacyRoot, packagedRoot, configuration, ".migrated-from-desktop");
            MigrateData(currentRoot, packagedRoot, configuration, ".migrated-from-portable");
            return new PackagedAppEnvironment(packagedRoot);
        }

        MigrateData(legacyRoot, currentRoot, configuration, ".migrated-from-desktop");
        return new DesktoppedAppEnvironment(currentRoot);
    }

    /// <summary>
    /// Carpetas de la raíz de datos que hay que arrastrar en una migración. Se derivan del catálogo de
    /// configuración para que renombrar una carpeta en appsettings.json no deje la migración apuntando
    /// a un nombre que ya no existe.
    /// </summary>
    public static IReadOnlyList<string> GetMigratedFolderNames(AppConfiguration configuration) =>
    [
        configuration.FileSystem.FaviconsFolderName,
        configuration.Logger.DirectoryPath,
        configuration.DesktopShortcut.IconsFolderName
    ];

    /// <summary>
    /// Copia preferencias, base de datos y caché de iconos desde una raíz anterior si la raíz de
    /// destino todavía no contiene el marcador de migración. Se copia en lugar de moverse para no
    /// romper la instalación de origen, que puede seguir usándose en el mismo equipo.
    /// </summary>
    private static void MigrateData(
        string sourceRoot,
        string destinationRoot,
        AppConfiguration configuration,
        string markerName)
    {
        try
        {
            if (!Directory.Exists(sourceRoot))
            {
                return;
            }

            Directory.CreateDirectory(destinationRoot);

            string marker = Path.Combine(destinationRoot, markerName);
            if (File.Exists(marker))
            {
                return;
            }

            // Los archivos sueltos de la raíz son settings.json y la base de datos; se copian todos
            // los que existan para que la migración no dependa de cómo se llamen.
            foreach (string file in Directory.EnumerateFiles(sourceRoot))
            {
                string destination = Path.Combine(destinationRoot, Path.GetFileName(file));
                if (!File.Exists(destination))
                {
                    File.Copy(file, destination);
                }
            }

            foreach (string folderName in GetMigratedFolderNames(configuration))
            {
                string source = Path.Combine(sourceRoot, folderName);
                if (!Directory.Exists(source))
                {
                    continue;
                }

                CopyDirectory(source, Path.Combine(destinationRoot, folderName));
            }

            File.WriteAllText(marker, DateTime.UtcNow.ToString("O"));
        }
        catch (Exception)
        {
            // Si la migración falla, la aplicación arranca con datos vacíos en lugar de no arrancar.
        }
    }

    private static void CopyDirectory(string source, string destination)
    {
        Directory.CreateDirectory(destination);

        foreach (string file in Directory.EnumerateFiles(source))
        {
            string target = Path.Combine(destination, Path.GetFileName(file));
            if (!File.Exists(target))
            {
                File.Copy(file, target);
            }
        }
    }

    /// <summary>
    /// Devuelve la carpeta local del paquete. Se llama solo cuando ya se sabe que hay identidad de
    /// paquete; aun así se protege, porque una carpeta inaccesible no debe impedir el arranque.
    /// </summary>
    private static bool TryGetPackagedDataRoot(out string dataRoot)
    {
        try
        {
            dataRoot = global::Windows.Storage.ApplicationData.Current.LocalFolder.Path;
            return !string.IsNullOrWhiteSpace(dataRoot);
        }
        catch (Exception)
        {
            dataRoot = string.Empty;
            return false;
        }
    }
}
