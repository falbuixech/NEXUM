using System.Globalization;
using System.Text.Json;
using Nexum.Platform;
using Nexum.Properties;

namespace Nexum.Services;

/// <summary>
/// Resuelve y crea las rutas de datos de la aplicación. Todo lo que Nexum escribe en disco
/// vive bajo un único directorio en LocalApplicationData, de modo que desinstalar consiste
/// en borrar esa carpeta y no hay nada repartido por el sistema.
/// </summary>
public sealed class PathService
{
    private readonly AppConfiguration _configuration;

    public PathService(AppConfiguration configuration)
        : this(configuration, null)
    {
    }

    public PathService(AppConfiguration configuration, string? rootOverride)
    {
        _configuration = configuration;
        RootDirectory = string.IsNullOrWhiteSpace(rootOverride)
            ? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                AppIdentity.DataFolderName)
            : rootOverride!;
        AssetsDirectory = Path.Combine(AppContext.BaseDirectory, "Assets");
        DatabasePath = Path.Combine(RootDirectory, configuration.Database.LocalFileName);
        FaviconsDirectory = Path.Combine(RootDirectory, configuration.FileSystem.FaviconsFolderName);
        LogsDirectory = Path.Combine(RootDirectory, configuration.Logger.DirectoryPath);
        ShortcutIconsDirectory = Path.Combine(RootDirectory, configuration.DesktopShortcut.IconsFolderName);
        SettingsFilePath = Path.Combine(RootDirectory, "settings.json");

        // WebView2 guarda aquí el perfil del motor (cookies, almacenamiento, contraseñas recordadas).
        // Se le da una ruta explícita porque, en modo empaquetado, la carpeta por defecto del motor
        // queda fuera de la carpeta local del paquete y Windows puede impedir escribir en ella.
        WebViewDataDirectory = Path.Combine(RootDirectory, "WebView2");

        EnsureDirectories();
    }

    public string RootDirectory { get; }

    public string AssetsDirectory { get; }

    public string DatabasePath { get; }

    public string FaviconsDirectory { get; }

    public string LogsDirectory { get; }

    public string ShortcutIconsDirectory { get; }

    public string SettingsFilePath { get; }

    /// <summary>Carpeta del perfil del motor WebView2 (cookies, almacenamiento y contraseñas).</summary>
    public string WebViewDataDirectory { get; }

    public string AppIconPath => Path.Combine(AssetsDirectory, "AppIcon.ico");

    public string FileExtensionForLogs => _configuration.Logger.FileExtension;

    public string JsDirectory => Path.Combine(AssetsDirectory, "JS");

    public string WallpapersDirectory => Path.Combine(AssetsDirectory, "Wallpapers");

    public string DownloadsDirectory =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            "Downloads");

    private void EnsureDirectories()
    {
        Directory.CreateDirectory(RootDirectory);
        Directory.CreateDirectory(FaviconsDirectory);
        Directory.CreateDirectory(LogsDirectory);
        Directory.CreateDirectory(ShortcutIconsDirectory);
        Directory.CreateDirectory(WebViewDataDirectory);
    }
}

/// <summary>
/// Preferencias del usuario. Se guardan en un JSON propio porque la aplicación se distribuye
/// sin identidad de paquete; así el mismo binario funciona copiado en cualquier carpeta.
/// Cada cambio dispara <see cref="ValueChanged"/> para que las ventanas abiertas se actualicen
/// sin reiniciar.
/// </summary>
public sealed class Settings : IDisposable
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    /// <summary>Espera antes de escribir en disco, para agrupar cambios seguidos.</summary>
    private const int SaveDelayMilliseconds = 500;

    private readonly AppConfiguration _configuration;
    private readonly string _filePath;
    private readonly SettingsData _data;
    private readonly object _sync = new();
    private readonly Timer _saveTimer;

    public Settings(AppConfiguration configuration, PathService paths)
    {
        _configuration = configuration;
        _filePath = paths.SettingsFilePath;
        _data = Load();
        _saveTimer = new Timer(_ => SaveImmediately(), null, Timeout.Infinite, Timeout.Infinite);
    }

    public event EventHandler<SettingsChangedEventArgs>? ValueChanged;

    public bool IsOnboardingCompleted
    {
        get => GetValue(nameof(IsOnboardingCompleted), !_configuration.Onboarding.IsEnabled);
        set => SetValue(nameof(IsOnboardingCompleted), value);
    }

    public bool UseSystemTheme
    {
        get => GetValue(nameof(UseSystemTheme), _configuration.UI.UseSystemTheme);
        set => SetValue(nameof(UseSystemTheme), value);
    }

    public bool IsDarkTheme
    {
        get => GetValue(nameof(IsDarkTheme), _configuration.UI.IsDarkMode);
        set => SetValue(nameof(IsDarkTheme), value);
    }

    public string SelectedUICulture
    {
        get => GetValue(nameof(SelectedUICulture), string.Empty);
        set => SetValue(nameof(SelectedUICulture), value);
    }

    public string SearchQueryEndpoint
    {
        get => GetValue(nameof(SearchQueryEndpoint), _configuration.WebSearch.DefaultSearchQueryEndpoint);
        set => SetValue(nameof(SearchQueryEndpoint), value);
    }

    public bool ShowMainWindowIconInSystemTray
    {
        get => GetValue(nameof(ShowMainWindowIconInSystemTray), true);
        set => SetValue(nameof(ShowMainWindowIconInSystemTray), value);
    }

    public bool ShowMainWindowOnStart
    {
        get => GetValue(nameof(ShowMainWindowOnStart), _configuration.BrowserWindow.ShowMainWindowOnStart);
        set => SetValue(nameof(ShowMainWindowOnStart), value);
    }

    public bool ShowPinnedToTrayOnboardingNotification
    {
        get => GetValue(nameof(ShowPinnedToTrayOnboardingNotification), true);
        set => SetValue(nameof(ShowPinnedToTrayOnboardingNotification), value);
    }

    public bool UnpinTrayIconOnDoubleClick
    {
        get => GetValue(nameof(UnpinTrayIconOnDoubleClick), false);
        set => SetValue(nameof(UnpinTrayIconOnDoubleClick), value);
    }

    public bool CollapseToolbar
    {
        get => GetValue(nameof(CollapseToolbar), _configuration.BrowserWindow.CollapseToolbar);
        set => SetValue(nameof(CollapseToolbar), value);
    }

    public bool PullToRefreshEnabled
    {
        get => GetValue(nameof(PullToRefreshEnabled), _configuration.CoreWebView.PullToRefreshEnabled);
        set => SetValue(nameof(PullToRefreshEnabled), value);
    }

    public bool SaveHistory
    {
        get => GetValue(nameof(SaveHistory), _configuration.CoreWebView.SaveBrowserHistory);
        set => SetValue(nameof(SaveHistory), value);
    }

    public bool KeepWindowsOpen
    {
        get => GetValue(nameof(KeepWindowsOpen), _configuration.BrowserWindow.KeepWebsiteWork);
        set => SetValue(nameof(KeepWindowsOpen), value);
    }

    public bool RememberWindowsSize
    {
        get => GetValue(nameof(RememberWindowsSize), _configuration.BrowserWindow.RememberWindowsSize);
        set => SetValue(nameof(RememberWindowsSize), value);
    }

    public bool KeepWindowsTopmost
    {
        get => GetValue(nameof(KeepWindowsTopmost), _configuration.BrowserWindow.KeepWindowsTopmost);
        set => SetValue(nameof(KeepWindowsTopmost), value);
    }

    public bool RunInBackground
    {
        get => GetValue(nameof(RunInBackground), true);
        set => SetValue(nameof(RunInBackground), value);
    }

    /// <summary>Material de fondo de las ventanas: solid, mica o micaalt.</summary>
    public string Backdrop
    {
        get => GetValue(nameof(Backdrop), "mica");
        set => SetValue(nameof(Backdrop), value);
    }

    public bool HotCornersEnabled
    {
        get => GetValue(nameof(HotCornersEnabled), false);
        set => SetValue(nameof(HotCornersEnabled), value);
    }

    /// <summary>Esquina activa: none, topleft, topright, bottomleft o bottomright.</summary>
    public string HotCorner
    {
        get => GetValue(nameof(HotCorner), "none");
        set => SetValue(nameof(HotCorner), value);
    }

    /// <summary>Ventana que aparece al activar la esquina: main o active.</summary>
    public string HotCornerTarget
    {
        get => GetValue(nameof(HotCornerTarget), "main");
        set => SetValue(nameof(HotCornerTarget), value);
    }

    public string DefaultWindowPresetId
    {
        get => GetValue(nameof(DefaultWindowPresetId), string.Empty);
        set => SetValue(nameof(DefaultWindowPresetId), value);
    }

    /// <summary>Activa el autoguardado de contraseñas del motor WebView2.</summary>
    public bool RememberPasswords
    {
        get => GetValue(nameof(RememberPasswords), false);
        set => SetValue(nameof(RememberPasswords), value);
    }

    public bool ShowGreeting
    {
        get => GetValue(nameof(ShowGreeting), _configuration.UI.HomePage.ShowGreeting);
        set => SetValue(nameof(ShowGreeting), value);
    }

    public bool ShowRecentWebSites
    {
        get => GetValue(nameof(ShowRecentWebSites), _configuration.UI.HomePage.ShowRecentWebSites);
        set => SetValue(nameof(ShowRecentWebSites), value);
    }

    public int MaxHistoryItemsOnHomePage
    {
        get => GetValue(nameof(MaxHistoryItemsOnHomePage), _configuration.UI.HomePage.MaxHistoryItemsOnHomePage);
        set => SetValue(nameof(MaxHistoryItemsOnHomePage), value);
    }

    public int BookmarksDisplayItemsCount
    {
        get => GetValue(nameof(BookmarksDisplayItemsCount), _configuration.UI.HomePage.DefaultBookmarksDisplayItemsCount);
        set => SetValue(nameof(BookmarksDisplayItemsCount), value);
    }

    public bool OpenExternalLinksInApp
    {
        get => GetValue(nameof(OpenExternalLinksInApp), _configuration.Launcher.OpenExternalLinksInApp);
        set => SetValue(nameof(OpenExternalLinksInApp), value);
    }

    public bool IsAppNotificationsEnabled
    {
        get => GetValue(nameof(IsAppNotificationsEnabled), _configuration.Notification.IsAppNotificationsEnabled);
        set => SetValue(nameof(IsAppNotificationsEnabled), value);
    }

    public bool AllowWebsiteNotifications
    {
        get => GetValue(nameof(AllowWebsiteNotifications), _configuration.Notification.AllowWebsiteNotifications);
        set => SetValue(nameof(AllowWebsiteNotifications), value);
    }

    public bool NotifyOnDownloadCompleted
    {
        get => GetValue(nameof(NotifyOnDownloadCompleted), _configuration.Notification.NotifyOnDownloadCompleted);
        set => SetValue(nameof(NotifyOnDownloadCompleted), value);
    }

    public bool AskWhereToSaveFile
    {
        get => GetValue(nameof(AskWhereToSaveFile), false);
        set => SetValue(nameof(AskWhereToSaveFile), value);
    }

    public string DownloadsFolder
    {
        get => GetValue(nameof(DownloadsFolder), string.Empty);
        set => SetValue(nameof(DownloadsFolder), value);
    }

    public string StartPageUrl
    {
        get => GetValue(nameof(StartPageUrl), "about:blank");
        set => SetValue(nameof(StartPageUrl), value);
    }

    public string SelectedWallpaperUriSource
    {
        get => GetValue(nameof(SelectedWallpaperUriSource), string.Empty);
        set => SetValue(nameof(SelectedWallpaperUriSource), value);
    }

    public string FatalCrashInfo
    {
        get => GetValue(nameof(FatalCrashInfo), string.Empty);
        set => SetValue(nameof(FatalCrashInfo), value);
    }

    /// <summary>
    /// Lee un valor tipado de la bolsa de preferencias. Los valores se guardan como cadenas
    /// invariantes para que el fichero sea legible y portable entre versiones.
    /// </summary>
    public T GetValue<T>(string key, T defaultValue)
    {
        lock (_sync)
        {
            if (!_data.Values.TryGetValue(key, out var raw) || raw is null)
            {
                return defaultValue;
            }

            try
            {
                var target = Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T);
                if (target == typeof(string))
                {
                    return (T)(object)raw;
                }

                if (target == typeof(bool))
                {
                    return (T)(object)bool.Parse(raw);
                }

                if (target.IsEnum)
                {
                    return (T)Enum.Parse(target, raw, ignoreCase: true);
                }

                return (T)Convert.ChangeType(raw, target, CultureInfo.InvariantCulture);
            }
            catch (Exception)
            {
                // Un valor corrupto no debe impedir el arranque: se descarta y se usa el valor por defecto.
                return defaultValue;
            }
        }
    }

    /// <summary>
    /// Escribe un valor y notifica a los suscriptores. La notificación se emite fuera del bloqueo
    /// para que un manejador pueda leer otras claves sin bloquearse.
    /// </summary>
    public void SetValue<T>(string key, T value)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            throw new ArgumentException("La clave de preferencia no puede estar vacía.", nameof(key));
        }

        string serialized = value switch
        {
            null => string.Empty,
            bool boolean => boolean ? "true" : "false",
            IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
            _ => value.ToString() ?? string.Empty
        };

        lock (_sync)
        {
            if (_data.Values.TryGetValue(key, out var current) && current == serialized)
            {
                return;
            }

            _data.Values[key] = serialized;
            ScheduleSave();
        }

        ValueChanged?.Invoke(this, new SettingsChangedEventArgs(key));
    }

    /// <summary>
    /// Fuerza la escritura de los cambios pendientes. Se llama al cerrar la aplicación y en las
    /// pruebas que necesitan leer el fichero justo después de escribir una preferencia.
    /// </summary>
    public void Flush() => SaveImmediately();

    /// <summary>
    /// Agrupa los cambios seguidos en una sola escritura. Redimensionar una ventana dispara decenas
    /// de cambios por segundo; escribir el fichero en cada uno bloqueaba el hilo de interfaz.
    /// </summary>
    private void ScheduleSave() => _saveTimer.Change(SaveDelayMilliseconds, Timeout.Infinite);

    private void SaveImmediately()
    {
        lock (_sync)
        {
            Write();
        }
    }

    private void Write()
    {
        try
        {
            string json = JsonSerializer.Serialize(_data, SerializerOptions);

            // Se escribe en un fichero temporal y se sustituye el definitivo de forma atómica, para
            // que un cierre inesperado no deje las preferencias a medias.
            string temporary = _filePath + ".tmp";
            File.WriteAllText(temporary, json);

            if (File.Exists(_filePath))
            {
                File.Replace(temporary, _filePath, destinationBackupFileName: null);
            }
            else
            {
                File.Move(temporary, _filePath);
            }
        }
        catch (Exception)
        {
            // Guardar preferencias nunca debe tumbar la aplicación.
        }
    }

    private SettingsData Load()
    {
        try
        {
            if (File.Exists(_filePath))
            {
                string json = File.ReadAllText(_filePath);
                var loaded = JsonSerializer.Deserialize<SettingsData>(json, SerializerOptions);
                if (loaded is not null)
                {
                    return loaded;
                }
            }
        }
        catch (Exception)
        {
            // Si el fichero está dañado se empieza de cero en lugar de impedir el uso de la aplicación.
        }

        return new SettingsData();
    }

    private sealed class SettingsData
    {
        public Dictionary<string, string> Values { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    }

    public void Dispose() => _saveTimer.Dispose();
}

public sealed class SettingsChangedEventArgs : EventArgs
{
    public SettingsChangedEventArgs(string key)
    {
        Key = key;
    }

    public string Key { get; }
}
