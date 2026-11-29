using Microsoft.Extensions.Configuration;

namespace Nexum.Properties;

/// <summary>
/// Configuración estática de la aplicación. Se carga una única vez desde appsettings.json
/// y no cambia en tiempo de ejecución: los valores que el usuario puede modificar viven en
/// <see cref="Settings"/> y se guardan aparte.
/// </summary>
public sealed class AppConfiguration
{
    public string AppName { get; set; } = "NEXUM";

    public LocalizationConfiguration Localization { get; set; } = new();

    public LoggerConfiguration Logger { get; set; } = new();

    public UiConfiguration UI { get; set; } = new();

    public LauncherConfiguration Launcher { get; set; } = new();

    public HttpClientConfiguration HttpClient { get; set; } = new();

    public WebSearchConfiguration WebSearch { get; set; } = new();

    public FileSystemConfiguration FileSystem { get; set; } = new();

    public DatabaseConfiguration Database { get; set; } = new();

    public BrowserWindowConfiguration BrowserWindow { get; set; } = new();

    public CoreWebViewConfiguration CoreWebView { get; set; } = new();

    public WebCompatibilityConfiguration WebCompatibility { get; set; } = new();

    public TrayIconConfiguration TrayIcon { get; set; } = new();

    public SettingsConfiguration Settings { get; set; } = new();

    public OnboardingConfiguration Onboarding { get; set; } = new();

    public NotificationConfiguration Notification { get; set; } = new();

    public PermissionsConfiguration Permissions { get; set; } = new();

    public JumpListConfiguration JumpList { get; set; } = new();

    public DesktopShortcutConfiguration DesktopShortcut { get; set; } = new();

    /// <summary>
    /// Lee appsettings.json desde el directorio de ejecución y lo proyecta sobre el modelo tipado.
    /// Si el fichero falta o está mal formado se lanza una excepción en el arranque: la aplicación
    /// no puede funcionar sin su catálogo de comportamiento.
    /// </summary>
    public static AppConfiguration Load(string basePath)
    {
        var configuration = new ConfigurationBuilder()
            .SetBasePath(basePath)
            .AddJsonFile("appsettings.json", optional: false, reloadOnChange: false)
            .Build();

        return configuration.Get<AppConfiguration>()
            ?? throw new InvalidOperationException("No se pudo leer appsettings.json.");
    }
}

public sealed class LocalizationConfiguration
{
    public string DefaultCulture { get; set; } = "es-ES";

    public List<string> UICultures { get; set; } = ["es-ES", "en-US"];
}

public sealed class LoggerConfiguration
{
    public bool IsEnabled { get; set; } = true;

    public string DirectoryPath { get; set; } = "Logs";

    public string FileNamePrefix { get; set; } = "app";

    public string FileExtension { get; set; } = ".log";

    public string MinimumLevel { get; set; } = "Information";
}

public sealed class UiConfiguration
{
    public bool IsDarkMode { get; set; }

    public bool UseSystemTheme { get; set; } = true;

    public int MaximumWebSuggestionsCount { get; set; } = 4;

    public int HomeGreetingsCount { get; set; } = 5;

    public HomePageConfiguration HomePage { get; set; } = new();

    public SettingsWindowConfiguration SettingsWindow { get; set; } = new();

    public OnboardingWindowConfiguration OnboardingWindow { get; set; } = new();
}

public sealed class HomePageConfiguration
{
    public bool ShowGreeting { get; set; } = true;

    public bool ShowRecentWebSites { get; set; } = true;

    public int MaxHistoryItemsOnHomePage { get; set; } = 10;

    public int MaxHistoryItemsOnHomeMinRange { get; set; } = 10;

    public int MaxHistoryItemsOnHomeMaxRange { get; set; } = 60;

    public int DefaultBookmarksDisplayItemsCount { get; set; } = 8;

    public List<int> BookmarksDisplayItemsCountOptions { get; set; } = [4, 8, 12];

    public WallpaperConfiguration Wallpapers { get; set; } = new();
}

public sealed class WallpaperConfiguration
{
    public int DefaultWallpaperId { get; set; }

    public List<DefaultWallpaper> DefaultWallpapers { get; set; } = [];
}

public sealed class DefaultWallpaper
{
    public int Id { get; init; }

    public string SourceUri { get; init; } = string.Empty;
}

public sealed class SettingsWindowConfiguration
{
    public double MinimumWidth { get; set; } = 500;

    public double MinimumHeight { get; set; } = 390;

    public double DefaultWidth { get; set; } = 920;

    public double DefaultHeight { get; set; } = 700;

    public double SearchBarHideThreshold { get; set; } = 650;
}

public sealed class OnboardingWindowConfiguration
{
    public double MinimumWidth { get; set; } = 850;

    public double MinimumHeight { get; set; } = 620;

    public double MaximumWidth { get; set; } = 1120;

    public double MaximumHeight { get; set; } = 960;

    public double DefaultWidth { get; set; } = 850;

    public double DefaultHeight { get; set; } = 650;
}

public sealed class LauncherConfiguration
{
    public bool OpenExternalLinksInApp { get; set; } = true;
}

public sealed class HttpClientConfiguration
{
    public string UserAgent { get; set; } =
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 Chrome/140.0 Safari/537.36";

    public string DefaultFaviconPath { get; set; } = "/favicon.ico";

    public List<string> IconMediaTypes { get; set; } = ["image/x-icon", "image/vnd.microsoft.icon", "image/svg+xml"];
}

public sealed class WebSearchConfiguration
{
    public string DefaultSearchQueryEndpoint { get; set; } = "https://www.google.com/search?q={0}";

    public string SearchPredictionEndpoint { get; set; } = "https://www.google.com/complete/search?output=chrome&q={0}";

    public int SearchPredictionDelayMilliseconds { get; set; } = 420;

    public int BookmarksSearchProviderMaxCount { get; set; } = 6;

    public int HistorySearchProviderMaxCount { get; set; } = 5;

    public bool IsWebSearchProviderEnabled { get; set; } = true;

    public bool IsBookmarksSearchProviderEnabled { get; set; } = true;

    public bool IsHistorySearchProviderEnabled { get; set; } = true;

    public List<SearchQueryEndpoint> SearchQueryEndpoints { get; set; } = [];
}

public sealed class SearchQueryEndpoint
{
    public string Id { get; set; } = string.Empty;

    public string DisplayName { get; set; } = string.Empty;

    public string Endpoint { get; set; } = string.Empty;
}

public sealed class FileSystemConfiguration
{
    public string FaviconsFolderName { get; set; } = "FaviconsCache";

    public string DownloadFileSuffix { get; set; } = ".download";

    public string FaviconSearchPattern { get; set; } = "*.ico";
}

public sealed class DatabaseConfiguration
{
    public string LocalFileName { get; set; } = "Nexum.db";
}

public sealed class BrowserWindowConfiguration
{
    public double DefaultHeight { get; set; } = 600;

    public double DefaultWidth { get; set; } = 380;

    public double MinimumHeight { get; set; } = 300;

    public double MinimumWidth { get; set; } = 338;

    public double MaximumHeight { get; set; } = 1000;

    public double MaximumWidth { get; set; } = 1000;

    public List<int> DefaultTrayMargin { get; set; } = [0, 0, 15, 6];

    public string MainIcon { get; set; } = "Assets/AppIcon.ico";

    public bool KeepWebsiteWork { get; set; } = true;

    public bool RememberWindowsSize { get; set; } = true;

    public bool KeepWindowsTopmost { get; set; } = true;

    public bool ShowMainWindowOnStart { get; set; } = true;

    public bool CollapseToolbar { get; set; } = true;

    public int ToolbarStateChangeDelayMilliseconds { get; set; } = 3000;
}

public sealed class CoreWebViewConfiguration
{
    public string AboutBlankUrl { get; set; } = "about:blank";

    public string WebsiteDisplayModeKeyPrefix { get; set; } = "WebsiteDisplayMode:";

    public string WebsiteThemeKeyPrefix { get; set; } = "WebsiteTheme:";

    public bool SaveBrowserHistory { get; set; } = true;

    public bool PullToRefreshEnabled { get; set; } = true;

    public string AdditionalBrowserArguments { get; set; } = string.Empty;
}

public sealed class WebCompatibilityConfiguration
{
    /// <summary>
    /// Modo de agente de usuario por defecto. Escritorio: el producto abre sitios de escritorio en
    /// ventanas de escritorio, y un UA móvil hacía que algunos servicios internos devolvieran una
    /// maqueta reducida o rechazaran la carga. Los sitios que necesitan el modo móvil lo declaran.
    /// </summary>
    public string DefaultUserAgentMode { get; set; } = "Desktop";

    public string CompactUserAgentMode { get; set; } = "Desktop";

    public string FullUserAgentMode { get; set; } = "Desktop";

    public Dictionary<string, string> UserAgents { get; set; } = new();

    public List<string> DefaultRequiredExtensions { get; set; } = [];

    public List<WebCompatibilityRule> Rules { get; set; } = [];
}

public sealed class WebCompatibilityRule
{
    public List<string> DomainNames { get; set; } = [];

    public string UserAgentMode { get; set; } = "Desktop";

    public List<string> RequiredExtensions { get; set; } = [];

    /// <summary>
    /// Esquema con el que se abre el sitio cuando el usuario escribe el nombre sin él. Vacío significa
    /// HTTPS. Sirve para servicios internos que solo escuchan en claro.
    /// </summary>
    public string PreferredScheme { get; set; } = string.Empty;
}

public sealed class TrayIconConfiguration
{
    public int TooltipMaxLength { get; set; } = 26;

    public string TooltipFormat { get; set; } = "{0}...";
}

public sealed class SettingsConfiguration
{
    public List<SettingsCategoryConfiguration> Categories { get; set; } = [];
}

public sealed class SettingsCategoryConfiguration
{
    public string Id { get; set; } = string.Empty;

    public string TitleKey { get; set; } = string.Empty;

    public string DescriptionKey { get; set; } = string.Empty;

    public string IconSourceKey { get; set; } = string.Empty;

    public List<SettingsSectionConfiguration> Sections { get; set; } = [];

    public List<SettingDeclaration> Settings { get; set; } = [];
}

public sealed class SettingsSectionConfiguration
{
    public string Id { get; set; } = string.Empty;

    public string TitleKey { get; set; } = string.Empty;

    public List<SettingDeclaration> Settings { get; set; } = [];
}

public sealed class SettingDeclaration
{
    public string Id { get; set; } = string.Empty;

    public string TitleKey { get; set; } = string.Empty;

    public string DescriptionKey { get; set; } = string.Empty;

    public string IconSourceKey { get; set; } = string.Empty;
}

public sealed class OnboardingConfiguration
{
    public bool IsEnabled { get; set; } = true;

    public string DefaultStepId { get; set; } = "welcome";

    public List<OnboardingStepConfiguration> Steps { get; set; } = [];
}

public sealed class OnboardingStepConfiguration
{
    public string Id { get; set; } = string.Empty;

    public string TitleKey { get; set; } = string.Empty;

    public string DescriptionKey { get; set; } = string.Empty;

    public string IconSourceKey { get; set; } = string.Empty;

    public List<SettingDeclaration> Settings { get; set; } = [];
}

public sealed class NotificationConfiguration
{
    public bool IsAppNotificationsEnabled { get; set; } = true;

    public bool AllowWebsiteNotifications { get; set; } = true;

    public bool NotifyOnDownloadCompleted { get; set; } = true;
}

public sealed class PermissionsConfiguration
{
    public string DefaultOriginScheme { get; set; } = "https";

    public bool IsFullScreenAllowed { get; set; } = true;
}

public sealed class JumpListConfiguration
{
    public bool IsEnabled { get; set; } = true;

    public string SettingsActionId { get; set; } = "settings";

    public string NewWindowActionId { get; set; } = "newWindow";

    public List<JumpListAction> Actions { get; set; } = [];
}

public sealed class JumpListAction
{
    public string Id { get; set; } = string.Empty;

    public string Argument { get; set; } = string.Empty;

    public string TitleKey { get; set; } = string.Empty;
}

public sealed class DesktopShortcutConfiguration
{
    public string ShortcutFileExtension { get; set; } = ".lnk";

    public string IconsFolderName { get; set; } = "DesktopShortcutIcons";

    public string IconFileNameTemplate { get; set; } = "{0}.ico";

    public string DefaultTitle { get; set; } = "Sitio web";

    public int TitleMaxLength { get; set; } = 80;
}
