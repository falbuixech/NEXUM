using Microsoft.UI.Xaml;
using Microsoft.Win32;
using Nexum.Platform;
using Nexum.Models;
using Nexum.Properties;

namespace Nexum.Services;

/// <summary>
/// Aplica el tema claro u oscuro. En WinUI 3 el tema se decide por elemento raíz, no por proceso:
/// así una ventana puede cambiar sin reiniciar la aplicación y el título nativo acompaña al contenido.
/// </summary>
public sealed class ThemeService
{
    private const string PersonalizeKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

    private readonly Settings _settings;
    private readonly AppConfiguration _configuration;

    public ThemeService(Settings settings, AppConfiguration configuration)
    {
        _settings = settings;
        _configuration = configuration;
    }

    /// <summary>
    /// Lee la preferencia de Windows. Si la clave no existe se asume tema claro, que es el valor
    /// por defecto del sistema.
    /// </summary>
    public bool IsSystemDark()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(PersonalizeKey);
            object? value = key?.GetValue("AppsUseLightTheme");
            return value is int intValue && intValue == 0;
        }
        catch (Exception)
        {
            return false;
        }
    }

    public ElementTheme ResolveTheme()
    {
        if (_settings.UseSystemTheme)
        {
            return IsSystemDark() ? ElementTheme.Dark : ElementTheme.Light;
        }

        return _settings.IsDarkTheme ? ElementTheme.Dark : ElementTheme.Light;
    }

    public bool ResolveIsDark() => ResolveTheme() == ElementTheme.Dark;

    /// <summary>
    /// Aplica el tema a un elemento raíz. Se llama al crear cada ventana y cada vez que cambia
    /// la preferencia, sin reiniciar.
    /// </summary>
    public void Apply(FrameworkElement root)
    {
        root.RequestedTheme = ResolveTheme();
    }
}

/// <summary>
/// Carga los scripts que se inyectan en cada documento. Los ficheros son recursos de la aplicación,
/// no código generado: modificarlos no requiere recompilar la lógica.
/// </summary>
public sealed class JsExtensionsService
{
    private readonly Dictionary<string, string> _scripts = new(StringComparer.OrdinalIgnoreCase);

    public JsExtensionsService(PathService paths, AppConfiguration configuration)
    {
        foreach (var extension in configuration.WebCompatibility.DefaultRequiredExtensions)
        {
            string fileName = extension switch
            {
                "com.Nexum.scrollBarExtension" => "scrollBarExtension.js",
                "com.Nexum.backgroundMediaPlayback" => "backgroundMediaPlayback.js",
                "com.Nexum.pullToRefresh" => "pullToRefresh.js",
                _ => string.Empty
            };

            if (string.IsNullOrEmpty(fileName))
            {
                continue;
            }

            string path = Path.Combine(paths.JsDirectory, fileName);
            if (File.Exists(path))
            {
                _scripts[extension] = File.ReadAllText(path);
            }
        }
    }

    public string? GetScript(string id) => _scripts.TryGetValue(id, out var script) ? script : null;

    public IReadOnlyCollection<string> AvailableExtensions => _scripts.Keys;
}

/// <summary>
/// Saludos de la página de inicio. Se elige uno al azar entre los configurados y se adapta al
/// momento del día cuando el idioma lo permite.
/// </summary>
public sealed class GreetingsService
{
    private readonly AppConfiguration _configuration;

    public GreetingsService(AppConfiguration configuration)
    {
        _configuration = configuration;
    }

    public string GetGreeting()
    {
        int hour = DateTime.Now.Hour;
        int index = hour switch
        {
            >= 6 and < 12 => 1,
            >= 12 and < 20 => 2,
            _ => 3
        };

        string key = $"Greeting{index}";
        string localized = Localization.Loc.Get(key);
        if (!string.Equals(localized, key, StringComparison.Ordinal))
        {
            return localized;
        }

        int count = Math.Max(1, _configuration.UI.HomeGreetingsCount);
        return Localization.Loc.Get($"Greeting{Random.Shared.Next(1, count + 1)}");
    }
}

/// <summary>
/// Canal de avisos efímeros. Las ventanas se suscriben y muestran el aviso en su propio presentador;
/// el servicio no conoce la interfaz, lo que permite probarlo de forma aislada.
/// </summary>
public sealed class SnackbarManager
{
    public event EventHandler<Snackbar>? SnackbarRequested;

    public void Show(Snackbar snackbar)
    {
        SnackbarRequested?.Invoke(this, snackbar);
    }

    public void Show(string message, SnackbarSeverity severity = SnackbarSeverity.Informational, string? title = null)
    {
        Show(new Snackbar { Message = message, Title = title ?? string.Empty, Severity = severity });
    }
}

/// <summary>
/// Arranque automático al iniciar sesión. Delega en el registro del entorno de ejecución, de modo que
/// la versión portable escribe la clave Run del usuario y la versión empaquetada usa la tarea de
/// inicio declarada en el manifiesto, que es la única vía admitida con identidad de paquete.
/// </summary>
public sealed class StartupService
{
    private readonly IStartupRegistrar _registrar;

    public StartupService(IStartupRegistrar registrar)
    {
        _registrar = registrar;
    }

    /// <summary>Estado conocido del ajuste. No bloquea el hilo de interfaz.</summary>
    public bool IsEnabled() => _registrar.IsEnabled();

    /// <summary>Consulta el estado real al sistema (útil en modo empaquetado).</summary>
    public Task<bool> IsEnabledAsync() => _registrar.IsEnabledAsync();

    /// <summary>Activa o desactiva el arranque automático y devuelve el estado final.</summary>
    public Task<bool> SetEnabledAsync(bool enabled) => _registrar.SetEnabledAsync(enabled);

    /// <summary>Retira el registro de arranque de la versión anterior del producto, si existe.</summary>
    public void MigrateLegacyRegistration() => _registrar.MigrateLegacyRegistration();
}
