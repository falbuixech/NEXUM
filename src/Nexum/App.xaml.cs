using System.Globalization;
using System.Net.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Nexum.Localization;
using Nexum.Models;
using Nexum.Platform;
using Nexum.Properties;
using Nexum.Services;
using Nexum.ViewModels;
using Nexum.Views.Windows;

namespace Nexum;

/// <summary>
/// Punto de entrada y composición de la aplicación. Construye el contenedor de servicios, decide
/// qué ventana mostrar al arrancar y actúa como registro de ventanas abiertas para poder aplicar
/// cambios globales (tema) y cerrar de forma ordenada.
/// </summary>
public partial class App : Application
{
    private const int MaxRecoveredUiErrors = 5;

    private readonly List<BrowserWindow> _browserWindows = [];
    private readonly SingleInstanceService _singleInstance;
    private readonly Microsoft.UI.Dispatching.DispatcherQueue _dispatcher;
    private readonly HotCornerService _hotCorners;
    private readonly SnackbarManager _snackbars;
    private int _recoveredUiErrors;
    private BrowserWindow? _mainWindow;
    private SettingsWindow? _settingsWindow;
    private OnboardingWindow? _onboardingWindow;

    public App()
    {
        _singleInstance = new SingleInstanceService();
        _dispatcher = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();

        if (!_singleInstance.IsFirstInstance)
        {
            // Ya hay una instancia viva: se le pasan los argumentos y esta termina sin crear ventanas.
            _singleInstance.TrySendToExisting(Environment.GetCommandLineArgs().Skip(1));
            Environment.Exit(0);
            return;
        }

        _singleInstance.CommandReceived += OnCommandReceivedFromOtherInstance;

        Configuration = AppConfiguration.Load(AppContext.BaseDirectory);

        // El entorno decide dónde viven los datos y cómo se registra el arranque con Windows: con
        // identidad de paquete se usa ApplicationData, sin ella la carpeta del usuario. El catálogo
        // de configuración ya está cargado porque la migración necesita sus nombres de carpeta.
        Runtime = AppEnvironmentFactory.Create(Configuration);

        // Retira el arranque automático de la versión anterior del producto: apuntaba al ejecutable
        // antiguo, que ya no existe, y Windows fallaba al intentar lanzarlo en cada inicio de sesión.
        Runtime.Startup.MigrateLegacyRegistration();
        var paths = new PathService(Configuration, Runtime.DataRoot);
        Settings = new Settings(Configuration, paths);

        LocalizationService.Load(
            AppContext.BaseDirectory,
            Configuration.Localization.DefaultCulture,
            Settings.SelectedUICulture);

        ApplyCulture();

        var services = new ServiceCollection();
        services.AddSingleton(Configuration);
        services.AddSingleton(Runtime);
        services.AddSingleton(Runtime.Startup);
        services.AddSingleton(paths);
        services.AddSingleton(Settings);
        services.AddSingleton<LogService>();
        services.AddSingleton(_ => CreateHttpClient());
        services.AddSingleton<DatabaseContext>();
        services.AddSingleton<BookmarksRepository>();
        services.AddSingleton<HistoryRepository>();
        services.AddSingleton<TrayRepository>();
        services.AddSingleton<PermissionsRepository>();
        services.AddSingleton<FaviconService>();
        services.AddSingleton<SearchService>();
        services.AddSingleton<WebCompatibilityService>();
        services.AddSingleton<JsExtensionsService>();
        services.AddSingleton<ThemeService>();
        services.AddSingleton<GreetingsService>();
        services.AddSingleton<SnackbarManager>();
        services.AddSingleton<StartupService>();
        services.AddSingleton<DesktopShortcutService>();
        services.AddSingleton<BackdropService>();
        services.AddSingleton<WindowPresetService>();
        services.AddSingleton(_ => new DownloadService(_dispatcher));
        services.AddSingleton<WebViewEnvironmentProvider>();
        services.AddSingleton<TrayIconManager>();
        services.AddSingleton<BrowserWindowFactory>();
        services.AddSingleton<SettingsWindowFactory>();
        services.AddSingleton<OnboardingWindowFactory>();

        Services = services.BuildServiceProvider();
        TrayIcons = Services.GetRequiredService<TrayIconManager>();
        _snackbars = Services.GetRequiredService<SnackbarManager>();
        _snackbars.SnackbarRequested += OnSnackbarRequested;

        _hotCorners = new HotCornerService(Settings, _dispatcher, Services.GetRequiredService<LogService>());
        _hotCorners.Activated += OnHotCornerActivated;

        UnhandledException += OnUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;

        InitializeComponent();

        Settings.ValueChanged += OnSettingsChanged;
    }

    public new static App Current => (App)Application.Current;

    public IServiceProvider Services { get; }

    public AppConfiguration Configuration { get; }

    /// <summary>Modo de ejecución: con identidad de paquete o como aplicación de escritorio.</summary>
    public IAppEnvironment Runtime { get; }

    public Settings Settings { get; }

    public TrayIconManager TrayIcons { get; }

    public bool IsShuttingDown { get; private set; }

    /// <summary>Última ventana de navegación que recibió el foco, usada por las esquinas activas.</summary>
    public BrowserWindow? ActiveWindow { get; private set; }

    public void SetActiveWindow(BrowserWindow window) => ActiveWindow = window;

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        TrayIcons.QuitRequested += Shutdown;
        TrayIcons.Initialize();
        _hotCorners.Refresh();
        _ = ConfigureJumpListAsync();

        if (!Settings.IsOnboardingCompleted && Configuration.Onboarding.IsEnabled)
        {
            ShowOnboardingWindow();
        }
        else if (Settings.ShowMainWindowOnStart)
        {
            GetOrCreateMainWindow().ShowNearTray();
        }

        HandleCommandLine(Environment.GetCommandLineArgs());
    }

    public BrowserWindow GetOrCreateMainWindow()
    {
        if (_mainWindow is null || _mainWindow.IsDisposed)
        {
            _mainWindow = Services.GetRequiredService<BrowserWindowFactory>()
                .Create(null, BrowserWindowKind.MainWindow);
        }

        return _mainWindow;
    }

    /// <summary>Abre una ventana normal, opcionalmente con una dirección ya cargada.</summary>
    public BrowserWindow OpenRegularWindow(string? url = null)
    {
        WebItem? item = null;
        if (!string.IsNullOrWhiteSpace(url))
        {
            item = new WebItem { Title = url, Source = url };
        }

        // El índice lo marca cuántas ventanas normales siguen abiertas, para que cada una
        // aparezca un escalón por debajo de la anterior y no se apilen exactamente igual.
        int openRegularWindows = _browserWindows.Count(w => w.Kind == BrowserWindowKind.RegularWindow);

        var window = Services.GetRequiredService<BrowserWindowFactory>()
            .Create(item, BrowserWindowKind.RegularWindow);

        window.ShowCascaded(openRegularWindows);
        return window;
    }

    public void ShowSettingsWindow(string? categoryId = null)
    {
        if (_settingsWindow is null || _settingsWindow.IsDisposed)
        {
            _settingsWindow = Services.GetRequiredService<SettingsWindowFactory>().Create();
        }

        if (!string.IsNullOrWhiteSpace(categoryId))
        {
            _settingsWindow.SelectCategory(categoryId);
        }

        _settingsWindow.ShowAndActivate();
    }

    public void ShowOnboardingWindow()
    {
        if (_onboardingWindow is null || _onboardingWindow.IsDisposed)
        {
            _onboardingWindow = Services.GetRequiredService<OnboardingWindowFactory>().Create();
            _onboardingWindow.Completed += () =>
            {
                _onboardingWindow?.Close();
                _onboardingWindow = null;
                GetOrCreateMainWindow().ShowNearTray();
            };
        }

        _onboardingWindow.ShowAndActivate();
    }

    public void RefreshTrayIcon() => TrayIcons.EnsureMainIconVisibility();

    public void RegisterWindow(BrowserWindow window, bool isMain)
    {
        if (!_browserWindows.Contains(window))
        {
            _browserWindows.Add(window);
        }

        if (isMain)
        {
            _mainWindow = window;
        }

        window.ApplyTheme();
    }

    public void UnregisterWindow(BrowserWindow window)
    {
        _browserWindows.Remove(window);
        if (ReferenceEquals(window, _mainWindow))
        {
            _mainWindow = null;
        }

        if (ReferenceEquals(window, ActiveWindow))
        {
            ActiveWindow = null;
        }
    }

    /// <summary>
    /// Abre la ventana configurada por la esquina activa: la principal o la última utilizada.
    /// Si la ventana ya está visible y activa, no hace nada para evitar bucles.
    /// </summary>
    private void OnHotCornerActivated(Models.HotCorner corner)
    {
        BrowserWindow? target = string.Equals(Settings.HotCornerTarget, "active", StringComparison.OrdinalIgnoreCase)
            ? ActiveWindow
            : _mainWindow;

        target ??= GetOrCreateMainWindow();

        if (target.IsActive && !target.IsHidden)
        {
            return;
        }

        target.ShowAtCorner(corner);
    }

    /// <summary>Aplica el tema resuelto a todas las ventanas abiertas sin reiniciar.</summary>
    public void ApplyThemeToAllWindows()
    {
        foreach (var window in _browserWindows.ToList())
        {
            window.ApplyTheme();
        }

        _settingsWindow?.ApplyTheme();
        _onboardingWindow?.ApplyTheme();
    }

    public void Shutdown()
    {
        if (IsShuttingDown)
        {
            return;
        }

        IsShuttingDown = true;
        Settings.ValueChanged -= OnSettingsChanged;
        _snackbars.SnackbarRequested -= OnSnackbarRequested;
        _singleInstance.CommandReceived -= OnCommandReceivedFromOtherInstance;
        _singleInstance.Dispose();
        _hotCorners.Activated -= OnHotCornerActivated;
        _hotCorners.Dispose();

        foreach (var window in _browserWindows.ToList())
        {
            window.CloseForShutdown();
        }

        // Las preferencias se escriben con retardo, así que hay que forzar el volcado antes de cerrar.
        Settings.Flush();

        _settingsWindow?.Close();
        _onboardingWindow?.Close();
        TrayIcons.Dispose();
        (Services as IDisposable)?.Dispose();
        Exit();
    }

    /// <summary>
    /// Reparte los avisos a una sola ventana: la activa o, si está oculta, la principal o la primera
    /// visible. Antes cada ventana mostraba el aviso que pillaba y se perdía cuando ninguna tenía el
    /// foco.
    /// </summary>
    private void OnSnackbarRequested(object? sender, Snackbar snackbar)
    {
        BrowserWindow? target = ActiveWindow ?? _mainWindow;

        if (target is null || target.IsDisposed || target.IsHidden)
        {
            target = _browserWindows.FirstOrDefault(window => !window.IsDisposed && !window.IsHidden)
                     ?? _mainWindow
                     ?? _browserWindows.FirstOrDefault(window => !window.IsDisposed);
        }

        target?.ShowSnackbarMessage(snackbar);
    }

    private void OnSettingsChanged(object? sender, SettingsChangedEventArgs e)    {
        switch (e.Key)
        {
            case nameof(Settings.IsDarkTheme):
            case nameof(Settings.UseSystemTheme):
                ApplyThemeToAllWindows();
                break;
            case nameof(Settings.ShowMainWindowIconInSystemTray):
                RefreshTrayIcon();
                break;
            case nameof(Settings.HotCornersEnabled):
            case nameof(Settings.HotCorner):
            case nameof(Settings.HotCornerTarget):
                _hotCorners.Refresh();
                break;
            case nameof(Settings.Backdrop):
                ApplyThemeToAllWindows();
                break;
        }
    }

    private void OnCommandReceivedFromOtherInstance(string[] arguments)
    {
        _dispatcher?.TryEnqueue(() => HandleCommandLine(arguments));
    }

    private void HandleCommandLine(IReadOnlyList<string> arguments)
    {
        for (int index = 0; index < arguments.Count; index++)
        {
            string argument = arguments[index];
            if (argument.Equals("--open", StringComparison.OrdinalIgnoreCase) && index + 1 < arguments.Count)
            {
                OpenRegularWindow(arguments[index + 1]);
                index++;
            }
            else if (argument.Equals("--new-window", StringComparison.OrdinalIgnoreCase))
            {
                OpenRegularWindow();
            }
            else if (argument.Equals("--settings", StringComparison.OrdinalIgnoreCase))
            {
                ShowSettingsWindow();
            }
            else if (argument.StartsWith("nexum://", StringComparison.OrdinalIgnoreCase))
            {
                string target = argument["nexum://".Length..].TrimEnd('/');
                if (target.Equals("settings", StringComparison.OrdinalIgnoreCase))
                {
                    ShowSettingsWindow();
                }
                else if (target.Equals("newWindow", StringComparison.OrdinalIgnoreCase))
                {
                    OpenRegularWindow();
                }
                else if (target.StartsWith("web-item/", StringComparison.OrdinalIgnoreCase))
                {
                    string id = target["web-item/".Length..];
                    var item = TrayIcons.GetPinnedItemById(id);
                    if (item is not null)
                    {
                        OpenRegularWindow(item.Source);
                    }
                }
            }
        }
    }

    private async Task ConfigureJumpListAsync()
    {
        try
        {
            if (!Configuration.JumpList.IsEnabled || !Windows.UI.StartScreen.JumpList.IsSupported())
            {
                return;
            }

            var jumpList = await Windows.UI.StartScreen.JumpList.LoadCurrentAsync();
            jumpList.Items.Clear();
            foreach (var action in Configuration.JumpList.Actions)
            {
                var item = Windows.UI.StartScreen.JumpListItem.CreateWithArguments(
                    action.Argument,
                    Loc.Get(action.TitleKey));
                jumpList.Items.Add(item);
            }

            await jumpList.SaveAsync();
        }
        catch (Exception exception)
        {
            Services.GetRequiredService<LogService>().Warn($"No se pudo configurar la jump list: {exception.Message}");
        }
    }

    private HttpClient CreateHttpClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        try
        {
            client.DefaultRequestHeaders.UserAgent.ParseAdd(Configuration.HttpClient.UserAgent);
        }
        catch (FormatException)
        {
            // Un agente mal formado no debe impedir las descargas.
        }

        return client;
    }

    private static void ApplyCulture()
    {
        try
        {
            var culture = CultureInfo.GetCultureInfo(LocalizationService.Instance.CultureName);
            CultureInfo.DefaultThreadCurrentCulture = culture;
            CultureInfo.DefaultThreadCurrentUICulture = culture;
            CultureInfo.CurrentCulture = culture;
            CultureInfo.CurrentUICulture = culture;
        }
        catch (CultureNotFoundException)
        {
            // Se mantiene la cultura del sistema.
        }
    }

    private void OnUnhandledException(object sender, Microsoft.UI.Xaml.UnhandledExceptionEventArgs e)
    {
        var log = Services.GetRequiredService<LogService>();
        log.Error("Excepción no controlada en la interfaz.", e.Exception);
        Settings.FatalCrashInfo = e.Exception.ToString();

        // Un fallo dentro de un manejador de la interfaz no debe cerrar el navegador y llevarse por
        // delante todas las ventanas, sus sesiones y la bandeja. Se registra, se avisa una sola vez
        // por sesión y se continúa. Si los fallos se repiten, se deja de silenciar para no ocultar
        // un estado roto.
        if (Interlocked.Increment(ref _recoveredUiErrors) > MaxRecoveredUiErrors)
        {
            return;
        }

        e.Handled = true;

        try
        {
            Services.GetRequiredService<SnackbarManager>().Show(
                Localization.Loc.Get("UnexpectedErrorMessage"),
                SnackbarSeverity.Error,
                Localization.Loc.Get("UnexpectedErrorTitle"));
        }
        catch (Exception)
        {
            // Avisar es un extra: si también falla, el error ya está registrado.
        }
    }

    private void OnDomainUnhandledException(object? sender, System.UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is Exception exception)
        {
            Services.GetRequiredService<LogService>().Error("Excepción no controlada del proceso.", exception);
            Settings.FatalCrashInfo = exception.ToString();
        }
    }

    private void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        Services.GetRequiredService<LogService>().Error("Excepción de tarea no observada.", e.Exception);
        e.SetObserved();
    }
}
