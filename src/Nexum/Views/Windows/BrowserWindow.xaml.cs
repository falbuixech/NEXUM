using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.Web.WebView2.Core;
using Nexum.Helpers;
using Nexum.Models;
using Nexum.Properties;
using Nexum.Services;
using Nexum.ViewModels;
using Nexum.Views.Pages;
using Windows.Graphics;
using WinUIEx;

namespace Nexum.Views.Windows;

/// <summary>
/// Ventana compacta de navegación. Es la pieza central del producto: una ventana por sitio, con
/// barra de herramientas autoocultable, título propio y un WebView2 que conserva la sesión cuando
/// la ventana se oculta en la bandeja.
/// </summary>
public sealed partial class BrowserWindow : Window, IBrowserHost
{
    /// <summary>Identificador de la extensión que implementa la recarga tirando hacia abajo.</summary>
    private const string PullToRefreshExtensionId = "com.Nexum.pullToRefresh";

    /// <summary>
    /// Posición fuera de pantalla donde se aparcan las ventanas ocultas en la bandeja. Se usa un punto
    /// muy alejado en lugar de ocultar el HWND para no perder la composición de WebView2.
    /// </summary>
    private const int HiddenWindowX = -20000;

    private const int HiddenWindowY = -20000;

    /// <summary>Tamaño máximo admitido para un favicon, en bytes.</summary>
    private const long MaxFaviconBytes = 2 * 1024 * 1024;

    /// <summary>Borde superior de la franja que devuelve la barra al acercar el cursor, en píxeles.</summary>
    private const int GripBandTop = 4;

    /// <summary>Borde inferior de esa franja. Cubre la zona de redimensionado y de arrastre.</summary>
    private const int GripBandBottom = 18;

    private readonly IServiceProvider _services;
    private readonly Settings _settings;
    private readonly AppConfiguration _configuration;
    private readonly ThemeService _themeService;
    private readonly SnackbarManager _snackbars;
    private readonly FaviconService _favicons;
    private readonly WebCompatibilityService _compatibility;
    private readonly JsExtensionsService _jsExtensions;
    private readonly HistoryRepository _history;
    private readonly SearchService _search;
    private readonly PermissionsRepository _permissions;
    private readonly DesktopShortcutService _shortcuts;
    private readonly BackdropService _backdrop;
    private readonly WindowPresetService _presets;
    private readonly DownloadService _downloads;
    private readonly TrayRepository _trayRepository;
    private readonly WebViewEnvironmentProvider _webViewEnvironments;
    private readonly LogService _log;
    private WindowPreset? _activePreset;

    private readonly DispatcherTimer _collapseTimer;

    /// <summary>
    /// Vigila la cercanía del cursor al borde superior mientras la barra está recogida. Sondea cada
    /// 120 ms porque los movimientos sobre la franja no llegan a XAML: los consume la zona de
    /// redimensionado del sistema.
    /// </summary>
    private readonly DispatcherTimer _gripPollTimer;

    /// <summary>Agrupa los cambios de posición y tamaño antes de guardar la geometría de la ventana.</summary>
    private readonly DispatcherTimer _geometryTimer;
    private bool _suppressAddressUpdate;
    private bool _shuttingDown;
    private bool _isFullScreen;
    private bool _webViewReady;
    private bool _isAddressMode;
    private string? _pendingNavigation;
    private bool _pendingSchemeGuessed;

    /// <summary>
    /// Intentos de navegación del destino actual. Se reinicia al navegar a otro sitio o al recargar, y
    /// es lo que impide que un sitio caído genere un bucle de reintentos.
    /// </summary>
    private int _navigationAttempts;

    /// <summary>
    /// Verdadero cuando la dirección la completó la aplicación con un esquema supuesto. Solo en ese
    /// caso tiene sentido probar HTTP tras un fallo de conexión.
    /// </summary>
    private bool _schemeWasGuessed;

    /// <summary>Temporizador de un solo uso para el reintento con espera.</summary>
    private DispatcherTimer? _retryTimer;

    /// <summary>Dirección que se va a reintentar y si el esquema se había supuesto.</summary>
    private string? _retryUrl;
    private bool _retrySchemeGuessed;

    /// <summary>Verdadero mientras el puntero esté sobre la barra de herramientas desplegada.</summary>
    private bool _pointerInsideToolbar;

    /// <summary>
    /// Geometría recuperada al crear la ventana. Se aplica en la primera presentación para devolver la
    /// ventana al sitio donde se cerró; a partir de ahí mandan las órdenes explícitas del usuario.
    /// </summary>
    private WindowGeometry? _restoredGeometry;

    /// <summary>Verdadero cuando la geometría recordada ya se consumió en esta sesión.</summary>
    private bool _geometryApplied;

    /// <summary>Último estado conocido de cercanía del cursor a la franja de agarre.</summary>
    private bool _cursorWasNearGrip;
    private HomePage? _homePage;
    private HomeViewModel? _homeViewModel;
    private BookmarksPage? _bookmarksPage;
    private HistoryPage? _historyPage;
    private DownloadsPage? _downloadsPage;

    public BrowserWindow(BrowserViewModel viewModel, IServiceProvider services)
    {
        ViewModel = viewModel;
        _services = services;
        _settings = services.GetRequiredService<Settings>();
        _configuration = services.GetRequiredService<AppConfiguration>();
        _themeService = services.GetRequiredService<ThemeService>();
        _snackbars = services.GetRequiredService<SnackbarManager>();
        _favicons = services.GetRequiredService<FaviconService>();
        _compatibility = services.GetRequiredService<WebCompatibilityService>();
        _jsExtensions = services.GetRequiredService<JsExtensionsService>();
        _history = services.GetRequiredService<HistoryRepository>();
        _search = services.GetRequiredService<SearchService>();
        _permissions = services.GetRequiredService<PermissionsRepository>();
        _shortcuts = services.GetRequiredService<DesktopShortcutService>();
        _backdrop = services.GetRequiredService<BackdropService>();
        _presets = services.GetRequiredService<WindowPresetService>();
        _downloads = services.GetRequiredService<DownloadService>();
        _trayRepository = services.GetRequiredService<TrayRepository>();
        _webViewEnvironments = services.GetRequiredService<WebViewEnvironmentProvider>();
        _permissions.MigrateLegacyKeys();
        _log = services.GetRequiredService<LogService>();

        InitializeComponent();

        ViewModel.AttachHost(this);
        ViewModel.PropertyChanged += OnViewModelPropertyChanged;

        _collapseTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(_configuration.BrowserWindow.ToolbarStateChangeDelayMilliseconds)
        };
        _collapseTimer.Tick += OnCollapseTimerTick;

        _gripPollTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) };
        _gripPollTimer.Tick += OnGripPollTick;

        _geometryTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        _geometryTimer.Tick += OnGeometryTimerTick;
        _gripPollTimer.Start();
        _cursorWasNearGrip = IsCursorInGripBand();

        ConfigureWindow();
        ApplyTheme();
        UpdateVisualState();
        RegisterAccelerators();

        Activated += OnActivated;
        Closed += OnClosed;
        AppWindow.Closing += OnAppWindowClosing;
        AppWindow.Changed += OnAppWindowChanged;
        RootGrid.SizeChanged += OnRootSizeChanged;

        _ = InitializeWebViewAsync();
    }

    public BrowserViewModel ViewModel { get; }

    public bool IsDisposed { get; private set; }

    public bool IsHidden { get; private set; }

    public bool IsActive { get; private set; }

    public BrowserWindowKind Kind => ViewModel.Kind;

    /// <summary>
    /// Configura la ventana como marco de aplicación: título extendido, tamaño recordado, mínimos,
    /// siempre visible y sin botones de maximizar en las ventanas de bandeja.
    /// </summary>
    private void ConfigureWindow()
    {
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(TitleDragArea);

        var config = _configuration.BrowserWindow;
        _activePreset = _presets.ResolveFor(ViewModel.WebItem, _settings);

        // Geometría recordada: es lo que devuelve la ventana al sitio donde se cerró. Si no hay ninguna
        // se mantiene el comportamiento de siempre, con el preset del sitio o junto a la bandeja.
        WindowGeometry? geometry = _settings.RememberWindowsSize ? ReadStoredGeometry() : null;

        double width;
        double height;

        if (_activePreset is not null)
        {
            width = _activePreset.Width;
            height = _activePreset.Height;
        }
        else if (geometry is not null)
        {
            width = geometry.Width;
            height = geometry.Height;
        }
        else
        {
            width = config.DefaultWidth;
            height = config.DefaultHeight;
        }

        width = Math.Clamp(width, config.MinimumWidth, config.MaximumWidth);
        height = Math.Clamp(height, config.MinimumHeight, config.MaximumHeight);
        this.SetWindowSize(width, height);

        // El tamaño se fija aquí; la posición espera a la primera presentación. Windows recoloca la
        // ventana al hacerla visible por primera vez, así que colocarla antes se pierde.
        _restoredGeometry = geometry;

        if (_settings.KeepWindowsTopmost)
        {
            this.SetIsAlwaysOnTop(true);
        }

        AppWindow.SetIcon(_services.GetRequiredService<PathService>().AppIconPath);
        AppWindow.IsShownInSwitchers = Kind != BrowserWindowKind.TrayIconWindow;

        ConfigurePresenter();
    }

    /// <summary>
    /// Aplica al presentador el marco de la aplicación: sin botones del sistema y con los límites de
    /// tamaño del catálogo. Debe repetirse cada vez que Windows crea un presentador nuevo, algo que
    /// ocurre al entrar y salir de la pantalla completa.
    /// </summary>
    private void ConfigurePresenter()
    {
        if (AppWindow.Presenter is not OverlappedPresenter presenter)
        {
            return;
        }

        var config = _configuration.BrowserWindow;
        presenter.IsMinimizable = Kind != BrowserWindowKind.TrayIconWindow;
        presenter.IsMaximizable = Kind == BrowserWindowKind.RegularWindow;
        presenter.PreferredMinimumWidth = (int)config.MinimumWidth;
        presenter.PreferredMinimumHeight = (int)config.MinimumHeight;
        presenter.PreferredMaximumWidth = (int)config.MaximumWidth;
        presenter.PreferredMaximumHeight = (int)config.MaximumHeight;
        presenter.SetBorderAndTitleBar(true, false);
    }

    private async Task InitializeWebViewAsync()
    {
        try
        {
            // Un único entorno por proceso: el perfil es común a todas las ventanas.
            var environment = await _webViewEnvironments.GetAsync();
            await WebView.EnsureCoreWebView2Async(environment);
            var core = WebView.CoreWebView2;
            if (core is null)
            {
                return;
            }

            _log.Info($"WebView2 inicializado. Versión del motor: {environment.BrowserVersionString}.");

            core.Settings.IsStatusBarEnabled = false;
            core.Settings.IsBuiltInErrorPageEnabled = false;
            core.Settings.AreBrowserAcceleratorKeysEnabled = false;
            core.Settings.IsGeneralAutofillEnabled = _settings.RememberPasswords;
            core.Settings.IsPasswordAutosaveEnabled = _settings.RememberPasswords;
            core.Settings.AreDevToolsEnabled = false;
            core.Settings.AreDefaultContextMenusEnabled = true;

            core.NavigationStarting += OnNavigationStarting;
            core.NavigationCompleted += OnNavigationCompleted;
            core.SourceChanged += OnSourceChanged;
            core.DocumentTitleChanged += OnDocumentTitleChanged;
            core.FaviconChanged += OnFaviconChanged;
            core.NewWindowRequested += OnNewWindowRequested;
            core.PermissionRequested += OnPermissionRequested;
            core.ServerCertificateErrorDetected += OnServerCertificateErrorDetected;
            core.DownloadStarting += OnDownloadStarting;
            core.ProcessFailed += OnProcessFailed;
            core.ContainsFullScreenElementChanged += OnContainsFullScreenElementChanged;

            await ApplyExtensionsAsync(core, ViewModel.WebItem?.Source);

            _webViewReady = true;

            if (!string.IsNullOrWhiteSpace(_pendingNavigation))
            {
                var target = _pendingNavigation;
                _pendingNavigation = null;
                _schemeWasGuessed = _pendingSchemeGuessed;
                StartNavigation(target);
            }
            else if (ViewModel.WebItem is { } item)
            {
                Navigate(item.Source);
            }
            else
            {
                ShowHome();
            }
        }
        catch (Exception exception)
        {
            _log.Error("No se pudo inicializar WebView2.", exception);
            SnackbarHost.Children.Add(new InfoBar
            {
                Severity = InfoBarSeverity.Error,
                Title = "WebView2",
                Message = exception.Message,
                IsOpen = true,
                IsClosable = true
            });
        }
    }

    /// <summary>
    /// Inyecta los scripts que el sitio necesita antes de cargar su primer documento. La lista
    /// depende del dominio, de modo que un sitio móvil no recibe extensiones pensadas para escritorio.
    /// </summary>
    private async Task ApplyExtensionsAsync(CoreWebView2 core, string? source)
    {
        Uri? uri = Uri.TryCreate(source, UriKind.Absolute, out var parsed) ? parsed : null;
        foreach (string id in _compatibility.GetRequiredExtensions(uri))
        {
            // La recarga tirando hacia abajo es opcional: el script consulta esta variable global
            // antes de activarse, así que se publica el valor del ajuste en cada documento.
            string prefix = id == PullToRefreshExtensionId
                ? $"window.__NexumPullToRefreshEnabled = {(_settings.PullToRefreshEnabled ? "true" : "false")};\n"
                : string.Empty;

            string? script = _jsExtensions.GetScript(id);
            if (!string.IsNullOrWhiteSpace(script))
            {
                await core.AddScriptToExecuteOnDocumentCreatedAsync(prefix + script);
            }
        }

        core.Settings.UserAgent = _compatibility.GetUserAgent(uri);
    }

    public void Navigate(string address)
    {
        if (string.IsNullOrWhiteSpace(address) || address.Equals("about:blank", StringComparison.OrdinalIgnoreCase))
        {
            ShowHome();
            return;
        }

        // Una dirección completa se respeta tal cual. Si el usuario escribe solo el nombre, la
        // aplicación elige esquema: se marca como supuesto para poder probar HTTP si HTTPS no responde.
        bool wasWebUri = SearchService.IsWebUri(address);
        string target = wasWebUri ? address : _search.ResolveNavigationTarget(address);

        ShowWebContent();
        ViewModel.IsHomeVisible = false;
        _navigationAttempts = 0;
        _schemeWasGuessed = !wasWebUri && SearchService.IsWebAddress(address);
        StartNavigation(target);
    }

    /// <summary>
    /// Muestra el contenido web y esconde las páginas locales. Es el único punto que restaura la vista
    /// tras una página de error: antes, recargar dejaba el error montado encima del motor, así que el
    /// reintento parecía no hacer nada.
    /// </summary>
    private void ShowWebContent()
    {
        WebView.Visibility = Visibility.Visible;
        WebBackdrop.Visibility = Visibility.Visible;
        ContentFrame.Visibility = Visibility.Collapsed;
    }

    /// <summary>
    /// Lanza la navegación aplicando antes el agente de usuario del sitio. Se cuenta el intento para
    /// que la política de reintento sepa cuántos se han hecho.
    /// </summary>
    /// <param name="target">Dirección absoluta que se va a abrir.</param>
    private void StartNavigation(string target)
    {
        if (!_webViewReady || WebView.CoreWebView2 is null)
        {
            _pendingNavigation = target;
            _pendingSchemeGuessed = _schemeWasGuessed;
            return;
        }

        ApplyUserAgent(target);
        _navigationAttempts++;
        WebView.CoreWebView2.Navigate(target);
    }

    /// <summary>
    /// Fija el agente de usuario correspondiente al dominio antes de pedir el documento. Hacerlo después,
    /// en el cambio de origen, llegaba tarde: la primera petición salía con el agente anterior y algunos
    /// sitios respondían con una maqueta móvil o rechazaban la carga.
    /// </summary>
    private void ApplyUserAgent(string? url)
    {
        if (WebView.CoreWebView2 is null)
        {
            return;
        }

        Uri? uri = Uri.TryCreate(url, UriKind.Absolute, out var parsed) ? parsed : null;
        string agent = _compatibility.GetUserAgent(uri);
        if (!string.IsNullOrWhiteSpace(agent))
        {
            WebView.CoreWebView2.Settings.UserAgent = agent;
        }
    }

    public void GoBack()
    {
        if (WebView.CoreWebView2?.CanGoBack == true)
        {
            WebView.CoreWebView2.GoBack();
        }
    }

    public void GoForward()
    {
        if (WebView.CoreWebView2?.CanGoForward == true)
        {
            WebView.CoreWebView2.GoForward();
        }
    }

    public void Reload()
    {
        if (WebView.CoreWebView2 is null || ViewModel.IsHomeVisible)
        {
            return;
        }

        // Recargar desde la página de error debe devolver la vista del motor: si no, la recarga ocurre
        // detrás de la página de error y el usuario no ve nada.
        ShowWebContent();
        _navigationAttempts = 0;
        ApplyUserAgent(WebView.CoreWebView2.Source);
        _navigationAttempts = 1;
        WebView.CoreWebView2.Reload();
    }

    public void ShowHome()
    {
        WebView.Visibility = Visibility.Collapsed;
        WebBackdrop.Visibility = Visibility.Collapsed;
        ContentFrame.Visibility = Visibility.Visible;

        if (_homePage is null || _homeViewModel is null)
        {
            _homeViewModel = ActivatorUtilities.CreateInstance<HomeViewModel>(_services);
            _homeViewModel.NavigationRequested += Navigate;
            _homePage = new HomePage(_homeViewModel);

            // Después de cada navegación desde la página de inicio se refresca su contenido,
            // porque el historial y los marcadores pueden haber cambiado.
            _homePage.Loaded += (_, _) => _homeViewModel.Load();
        }

        _homeViewModel.Load();
        ContentFrame.Content = _homePage;
        ViewModel.IsHomeVisible = true;
        ViewModel.IsErrorVisible = false;
        ViewModel.Title = Localization.Loc.Get("Home");
        ApplyFavicon(string.Empty);
        UpdateVisualState();
    }

    public void ShowBookmarks()
    {
        WebView.Visibility = Visibility.Collapsed;
        WebBackdrop.Visibility = Visibility.Collapsed;
        ContentFrame.Visibility = Visibility.Visible;

        if (_bookmarksPage is null)
        {
            var viewModel = ActivatorUtilities.CreateInstance<BookmarksViewModel>(_services);
            viewModel.NavigationRequested += Navigate;
            _bookmarksPage = new BookmarksPage(viewModel);
        }

        ((BookmarksViewModel)_bookmarksPage.DataContext).Load();
        ContentFrame.Content = _bookmarksPage;
        ViewModel.IsHomeVisible = false;

        // La píldora de la cabecera refleja dónde está el usuario, igual que en la página de inicio.
        ViewModel.Title = Localization.Loc.Get("BookmarksTitle");
        ApplyFavicon(string.Empty);
        UpdateVisualState();
    }

    public void ShowHistory()
    {
        WebView.Visibility = Visibility.Collapsed;
        WebBackdrop.Visibility = Visibility.Collapsed;
        ContentFrame.Visibility = Visibility.Visible;

        if (_historyPage is null)
        {
            var viewModel = ActivatorUtilities.CreateInstance<HistoryViewModel>(_services);
            viewModel.NavigationRequested += Navigate;
            _historyPage = new HistoryPage(viewModel);
        }

        ((HistoryViewModel)_historyPage.DataContext).Load();
        ContentFrame.Content = _historyPage;
        ViewModel.IsHomeVisible = false;

        ViewModel.Title = Localization.Loc.Get("HistoryTitle");
        ApplyFavicon(string.Empty);
        UpdateVisualState();
    }

    /// <summary>Muestra la página de descargas de la sesión.</summary>
    public void ShowDownloads()
    {
        WebView.Visibility = Visibility.Collapsed;
        WebBackdrop.Visibility = Visibility.Collapsed;
        ContentFrame.Visibility = Visibility.Visible;

        _downloadsPage ??= new DownloadsPage(_downloads);
        ContentFrame.Content = _downloadsPage;
        ViewModel.IsHomeVisible = false;

        ViewModel.Title = Localization.Loc.Get("DownloadsTitle");
        ApplyFavicon(string.Empty);
        UpdateVisualState();
    }

    public void ShowFind()
    {
        FindBar.Visibility = Visibility.Visible;
        FindBox.Focus(FocusState.Programmatic);
    }

    public void ToggleFullScreen()
    {
        _isFullScreen = !_isFullScreen;
        if (_isFullScreen)
        {
            AppWindow.SetPresenter(AppWindowPresenterKind.FullScreen);
        }
        else
        {
            // Al volver de la pantalla completa Windows crea un presentador nuevo, con sus botones
            // nativos y sin los límites de tamaño, así que hay que volver a configurarlo.
            AppWindow.SetPresenter(AppWindowPresenterKind.Overlapped);
            ConfigurePresenter();
        }

        ViewModel.IsFullScreen = _isFullScreen;
    }

    public void ToggleDevTools()
    {
        var core = WebView.CoreWebView2;
        if (core is null)
        {
            return;
        }

        core.Settings.AreDevToolsEnabled = !core.Settings.AreDevToolsEnabled;
        if (core.Settings.AreDevToolsEnabled)
        {
            core.OpenDevToolsWindow();
        }
    }

    public void CloseWindow() => Close();

    public void HideWindow() => HideToTray();

    /// <summary>
    /// Acción de cierre común al menú y a Ctrl+W: la ventana principal se oculta en la bandeja para no
    /// perder la sesión, y cualquier otra se cierra. El atajo y la entrada del menú llaman aquí para
    /// que la etiqueta y el comportamiento no se separen.
    /// </summary>
    private void CloseOrHide()
    {
        if (Kind == BrowserWindowKind.MainWindow)
        {
            HideToTray();
        }
        else
        {
            Close();
        }
    }

    public void SetToolbarExpanded(bool expanded)
    {
        ViewModel.IsToolbarExpanded = expanded;
        ApplyToolbarVisibility();
        SetTitleBar(expanded ? TitleDragArea : CaptionStrip);

        if (expanded)
        {
            RestartCollapseTimer();
        }
        else
        {
            _collapseTimer.Stop();

            // Si el cursor ya estaba en la franja al recogerse, no debe desplegarla otra vez sin salir.
            _cursorWasNearGrip = IsCursorInGripBand();
            ExitAddressMode();
        }
    }

    /// <summary>
    /// Único punto que traduce el estado del modelo de vista a la visibilidad de la barra y de la
    /// franja de agarre. Antes había dos escrituras distintas y podían dejarlas en desacuerdo.
    /// </summary>
    private void ApplyToolbarVisibility()
    {
        ToolbarHost.Visibility = ViewModel.IsToolbarExpanded ? Visibility.Visible : Visibility.Collapsed;
        CaptionStrip.Visibility = ViewModel.IsToolbarExpanded ? Visibility.Collapsed : Visibility.Visible;
    }

    /// <summary>Convierte la píldora de título en la barra de direcciones.</summary>
    private void EnterAddressMode()
    {
        if (_isAddressMode)
        {
            return;
        }

        _isAddressMode = true;
        SetAddressText(ViewModel.AddressText);
        TitlePill.Visibility = Visibility.Collapsed;
        AddressBar.Visibility = Visibility.Visible;
        AddressBar.Focus(FocusState.Programmatic);
    }

    private void ExitAddressMode()
    {
        if (!_isAddressMode)
        {
            return;
        }

        _isAddressMode = false;
        AddressBar.Visibility = Visibility.Collapsed;
        TitlePill.Visibility = Visibility.Visible;
        ViewModel.IsSuggestionsOpen = false;
    }

    private void OnPillClick(object sender, RoutedEventArgs e) => EnterAddressMode();

    private void OnAddressKeyDown(object sender, Microsoft.UI.Xaml.Input.KeyRoutedEventArgs e)
    {
        if (e.Key == global::Windows.System.VirtualKey.Escape)
        {
            e.Handled = true;
            ExitAddressMode();
        }
    }

    private void OnAddressLostFocus(object sender, RoutedEventArgs e)
    {
        // Se aplaza la comprobación para no cerrar la barra mientras el desplegable de sugerencias
        // está tomando el foco.
        DispatcherQueue.TryEnqueue(() =>
        {
            if (!_isAddressMode)
            {
                return;
            }

            if (ViewModel.IsSuggestionsOpen || IsFocusInsideAddressBar())
            {
                return;
            }

            ExitAddressMode();
        });
    }

    /// <summary>
    /// Comprueba si el foco está dentro de la barra de direcciones. No sirve <c>FocusState</c> del
    /// AutoSuggestBox: el foco real lo tiene su cuadro de texto interno y el control compuesto se
    /// declara sin foco, lo que cerraba la barra justo al empezar a escribir.
    /// </summary>
    private bool IsFocusInsideAddressBar()
    {
        object? focused = Microsoft.UI.Xaml.Input.FocusManager.GetFocusedElement(RootGrid.XamlRoot);
        if (focused is null)
        {
            return false;
        }

        if (ReferenceEquals(focused, AddressBar))
        {
            return true;
        }

        if (focused is not DependencyObject node)
        {
            return false;
        }

        for (DependencyObject? current = node; current is not null; current = VisualTreeHelper.GetParent(current))
        {
            if (ReferenceEquals(current, AddressBar))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Cuando la barra está recogida se vigila la cercanía del cursor al borde superior. Se sondea en
    /// lugar de escuchar eventos de puntero porque la franja vive bajo la zona de redimensionado del
    /// sistema y esos movimientos no llegan a XAML. Solo cuenta la entrada en la franja: si el cursor
    /// ya estaba dentro cuando la barra se recogió, hay que salir y volver para desplegarla, que es
    /// justo lo que evita el bucle de mostrar y ocultar.
    /// </summary>
    private void OnGripPollTick(object? sender, object e)
    {
        if (ViewModel.IsToolbarExpanded || IsHidden || IsDisposed)
        {
            return;
        }

        bool near = IsCursorInGripBand();
        if (near && !_cursorWasNearGrip)
        {
            _cursorWasNearGrip = true;
            SetToolbarExpanded(true);
            return;
        }

        _cursorWasNearGrip = near;
    }

    /// <summary>
    /// Comprueba si el cursor está en la franja de agarre, en coordenadas de pantalla. La franja
    /// empieza unos píxeles por debajo del borde para no chocar con la zona de redimensionado.
    /// </summary>
    private bool IsCursorInGripBand()
    {
        var point = WindowPlacement.GetCursorPosition();
        var position = AppWindow.Position;
        var size = AppWindow.Size;

        return point.X >= position.X
            && point.X <= position.X + size.Width
            && point.Y >= position.Y + GripBandTop
            && point.Y <= position.Y + GripBandBottom;
    }

    /// <summary>
    /// Marca que el puntero está sobre la barra. Mientras lo esté no se recoge, para no quitarla de
    /// debajo del cursor mientras el usuario lee o pulsa algo.
    /// </summary>
    private void OnToolbarPointerMoved(object sender, Microsoft.UI.Xaml.Input.PointerRoutedEventArgs e)
    {
        _pointerInsideToolbar = true;
    }

    private void OnToolbarPointerEntered(object sender, Microsoft.UI.Xaml.Input.PointerRoutedEventArgs e)
    {
        _pointerInsideToolbar = true;
    }

    private void OnToolbarPointerExited(object sender, Microsoft.UI.Xaml.Input.PointerRoutedEventArgs e)
    {
        _pointerInsideToolbar = false;

        // Al salir de la barra se reanuda la cuenta atrás para recogerla.
        if (_settings.CollapseToolbar && ViewModel.IsToolbarExpanded && !_isAddressMode)
        {
            RestartCollapseTimer();
        }
    }

    /// <summary>Muestra la ventana junto a la bandeja y la trae al frente.</summary>
    public void ShowNearTray()
    {
        // Primera presentación con geometría recordada: se muestra y después se coloca. Al hacer visible
        // la ventana por primera vez, Windows la recoloca y pisaría una posición aplicada antes.
        if (HasPendingGeometry)
        {
            IsHidden = false;
            this.SetForegroundWindow();
            Activate();
            return;
        }

        if (_activePreset is not null)
        {
            _presets.Apply(this, _activePreset);
        }
        else
        {
            var config = _configuration.BrowserWindow;
            int right = config.DefaultTrayMargin.Count > 2 ? config.DefaultTrayMargin[2] : 15;
            int bottom = config.DefaultTrayMargin.Count > 3 ? config.DefaultTrayMargin[3] : 6;
            WindowPlacement.PlaceNearTray(
                this,
                RootGrid.ActualWidth > 0 ? RootGrid.ActualWidth : config.DefaultWidth,
                RootGrid.ActualHeight > 0 ? RootGrid.ActualHeight : config.DefaultHeight,
                right,
                bottom);
        }

        IsHidden = false;
        this.SetForegroundWindow();
        Activate();
    }

    /// <summary>Muestra la ventana en la esquina indicada, usada por las esquinas activas.</summary>
    public void ShowAtCorner(Models.HotCorner corner)
    {
        // Colocar la ventana en una esquina es una orden explícita: la geometría recordada deja de tener
        // voz en esta sesión.
        MarkGeometryConsumed();

        var config = _configuration.BrowserWindow;
        double width = _activePreset?.Width ?? (RootGrid.ActualWidth > 0 ? RootGrid.ActualWidth : config.DefaultWidth);
        double height = _activePreset?.Height ?? (RootGrid.ActualHeight > 0 ? RootGrid.ActualHeight : config.DefaultHeight);

        width = Math.Clamp(width, config.MinimumWidth, config.MaximumWidth);
        height = Math.Clamp(height, config.MinimumHeight, config.MaximumHeight);

        WindowPlacement.PlaceAtCorner(this, corner, width, height);
        IsHidden = false;
        this.SetForegroundWindow();
        Activate();
    }

    /// <summary>
    /// Muestra la ventana en cascada, desplazada según cuántas ventanas normales hay abiertas.
    /// Respeta el preset asociado al sitio para no romper el tamaño elegido por el usuario.
    /// </summary>
    /// <param name="index">Posición de la ventana dentro de la cascada.</param>
    public void ShowCascaded(int index)
    {
        // Una ventana nueva con geometría recordada recupera su sitio; la cascada es solo para las que
        // no tienen nada guardado. Igual que en la bandeja, la posición se aplica tras mostrarla.
        if (HasPendingGeometry)
        {
            Activate();
            return;
        }

        var config = _configuration.BrowserWindow;
        double width = _activePreset?.Width ?? config.DefaultWidth;
        double height = _activePreset?.Height ?? config.DefaultHeight;

        width = Math.Clamp(width, config.MinimumWidth, config.MaximumWidth);
        height = Math.Clamp(height, config.MinimumHeight, config.MaximumHeight);

        WindowPlacement.PlaceCascaded(this, width, height, index);
        Activate();
    }

    /// <summary>
    /// Oculta la ventana sin destruirla. Las ventanas de bandeja se mueven fuera del escritorio
    /// visible; el resto se minimiza. Así el sitio conserva sesión, audio y estado del formulario.
    /// </summary>
    public void HideToTray()
    {
        // Con "Mantener las ventanas abiertas" desactivado, ocultar una ventana de sitio la cierra:
        // se pierde la sesión, pero el icono de la bandeja sigue ahí y la vuelve a crear al abrirla.
        if (Kind == BrowserWindowKind.TrayIconWindow && !_settings.KeepWindowsOpen)
        {
            Close();
            return;
        }

        if (Kind == BrowserWindowKind.TrayIconWindow || Kind == BrowserWindowKind.MainWindow)
        {
            // Se marca como oculta antes de moverla: el evento de cambio de posición llega dentro del
            // propio movimiento y, sin esta marca, el aparcamiento se guardaría como última posición.
            IsHidden = true;
            AppWindow.Move(new PointInt32(HiddenWindowX, HiddenWindowY));
            return;
        }

        this.Minimize();
    }

    public void CloseForShutdown()
    {
        _shuttingDown = true;
        Close();
    }

    /// <summary>
    /// Aplica el tema resuelto a la ventana y ajusta los botones nativos del título para que no
    /// desentonen con el contenido.
    /// </summary>
    public void ApplyTheme()
    {
        RootGrid.RequestedTheme = _themeService.ResolveTheme();
        _backdrop.Apply(this);
        SolidBackground.Visibility = _backdrop.IsMaterialActive ? Visibility.Collapsed : Visibility.Visible;

        bool dark = _themeService.ResolveIsDark();

        var titleBar = AppWindow.TitleBar;
        titleBar.ButtonBackgroundColor = Colors.Transparent;
        titleBar.ButtonInactiveBackgroundColor = Colors.Transparent;
        titleBar.ButtonForegroundColor = dark ? Colors.White : Colors.Black;
        titleBar.ButtonInactiveForegroundColor = dark ? Colors.Gray : Colors.DarkGray;
        titleBar.ButtonHoverBackgroundColor = dark
            ? global::Windows.UI.Color.FromArgb(30, 255, 255, 255)
            : global::Windows.UI.Color.FromArgb(20, 0, 0, 0);
        titleBar.ButtonPressedBackgroundColor = dark
            ? global::Windows.UI.Color.FromArgb(45, 255, 255, 255)
            : global::Windows.UI.Color.FromArgb(35, 0, 0, 0);
    }

    private void OnBackClick(object sender, RoutedEventArgs e) => GoBack();

    private void OnForwardClick(object sender, RoutedEventArgs e) => GoForward();

    private void OnPinClick(object sender, RoutedEventArgs e) => ViewModel.TogglePinCommand.Execute(null);

    private void OnAddressTextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
    {
        if (_suppressAddressUpdate || args.Reason != AutoSuggestionBoxTextChangeReason.UserInput)
        {
            return;
        }

        _ = ViewModel.UpdateSuggestionsAsync(sender.Text);
    }

    private void OnAddressQuerySubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args)
    {
        ExitAddressMode();

        if (args.ChosenSuggestion is WebItemViewModel item)
        {
            Navigate(item.Url);
            return;
        }

        ViewModel.SubmitQueryCommand.Execute(args.QueryText);
    }

    private void OnSuggestionChosen(AutoSuggestBox sender, AutoSuggestBoxSuggestionChosenEventArgs args)
    {
        if (args.SelectedItem is WebItemViewModel item)
        {
            ExitAddressMode();
            Navigate(item.Url);
        }
    }

    private void OnFindKeyDown(object sender, Microsoft.UI.Xaml.Input.KeyRoutedEventArgs e)
    {
        if (e.Key == global::Windows.System.VirtualKey.Enter)
        {
            FindInPage();
        }
    }

    private void OnFindNextClick(object sender, RoutedEventArgs e) => FindInPage();

    private void OnFindCloseClick(object sender, RoutedEventArgs e)
    {
        FindBar.Visibility = Visibility.Collapsed;
    }

    private async void FindInPage()
    {
        if (WebView.CoreWebView2 is null || string.IsNullOrWhiteSpace(FindBox.Text))
        {
            return;
        }

        // El texto se serializa como literal de JavaScript: comillas, barras y saltos de línea
        // quedan escapados y no rompen el script.
        string literal = System.Text.Json.JsonSerializer.Serialize(FindBox.Text);
        try
        {
            await WebView.CoreWebView2.ExecuteScriptAsync(
                $"window.find({literal}, false, false, true, false, true, false);");
        }
        catch (Exception exception)
        {
            _log.Warn($"No se pudo buscar en la página: {exception.Message}");
        }
    }

    private void OnMoreClick(object sender, RoutedEventArgs e)
    {
        var flyout = new MenuFlyout
        {
            // Tarjeta redondeada con borde sutil y ancho fijo, como el menú del producto de referencia.
            MenuFlyoutPresenterStyle = (Style)Application.Current.Resources["NexumMenuPresenterStyle"]
        };

        AddMenuItem(flyout, Localization.Loc.Get("NewWindowMenu"), "\uE8A7", "Ctrl+N", () => App.Current.OpenRegularWindow());
        AddMenuItem(flyout, Localization.Loc.Get("BookmarksTitle"), "\uE8A4", null, ShowBookmarks);
        AddMenuItem(flyout, Localization.Loc.Get("HistoryTitle"), "\uE81C", null, ShowHistory);
        AddMenuItem(flyout, Localization.Loc.Get("DownloadsTitle"), "\uE896", null, ShowDownloads);

        flyout.Items.Add(new MenuFlyoutSeparator());

        AddMenuItem(flyout, Localization.Loc.Get("Home"), "\uE80F", null, ShowHome);

        string bookmarkText = ViewModel.IsCurrentUriBookmark
            ? Localization.Loc.Get("RemoveBookmarkTip")
            : Localization.Loc.Get("BookmarkTip");
        AddMenuItem(flyout, bookmarkText, "\uE8A4", null, () => ViewModel.ToggleBookmarkCommand.Execute(null));

        // Las acciones del sitio y las de la ventana se agrupan en submenús: el menú principal se
        // mantiene corto y las acciones poco frecuentes siguen estando a una pulsación de distancia.
        flyout.Items.Add(BuildSiteMenu());
        flyout.Items.Add(BuildWindowMenu());

        flyout.Items.Add(new MenuFlyoutSeparator());

        AddMenuItem(flyout, Localization.Loc.Get("PrivacySecurityMenu"), "\uEA18", null, ShowPrivacySettings);
        flyout.Items.Add(BuildDisplayModeMenu());
        AddMenuItem(flyout, Localization.Loc.Get("FindTip"), "\uE721", "Ctrl+F", ShowFind);

        flyout.Items.Add(new MenuFlyoutSeparator());

        AddMenuItem(flyout, Localization.Loc.Get("Settings"), "\uE713", "Ctrl+Shift+S", () => App.Current.ShowSettingsWindow());

        flyout.Items.Add(new MenuFlyoutSeparator());

        // La última acción cierra la ventana (u la oculta si es la principal) y va en color de aviso.
        AddMenuItem(
            flyout,
            Localization.Loc.Get(Kind == BrowserWindowKind.MainWindow ? "HideTip" : "CloseTip"),
            "\uE711",
            "Ctrl+W",
            CloseOrHide,
            destructive: true);

        flyout.ShowAt(MoreButton);
    }

    /// <summary>
    /// Añade una entrada al menú con icono y atajo visible. El atajo se muestra a la derecha y su
    /// comportamiento real lo registra <see cref="RegisterAccelerators"/>, de modo que la etiqueta y
    /// la acción no se separan nunca.
    /// </summary>
    private static void AddMenuItem(
        MenuFlyout flyout,
        string text,
        string glyph,
        string? shortcut,
        Action action,
        bool destructive = false)
    {
        flyout.Items.Add(CreateItem(text, glyph, shortcut, action, destructive));
    }

    private static MenuFlyoutItem CreateItem(
        string text,
        string glyph,
        string? shortcut,
        Action action,
        bool destructive = false)
    {
        var item = new MenuFlyoutItem
        {
            Text = text,
            Icon = new FontIcon { Glyph = glyph, FontSize = 14 },
            KeyboardAcceleratorTextOverride = shortcut ?? string.Empty
        };

        if (destructive && Application.Current.Resources.TryGetValue("NexumDestructiveMenuItemStyle", out object? style))
        {
            // El color de aviso vive en un estilo con recurso de tema: así se adapta al tema claro,
            // al oscuro y al modo de alto contraste sin fijar un color literal desde el código.
            item.Style = style as Style;
        }

        item.Click += (_, _) => action();
        return item;
    }

    /// <summary>Submenú del sitio actual: bandeja, navegador externo, acceso directo, enlace y desarrollo.</summary>
    private MenuFlyoutSubItem BuildSiteMenu()
    {
        var submenu = new MenuFlyoutSubItem { Text = Localization.Loc.Get("SiteMenuTitle") };

        submenu.Items.Add(CreateItem(
            Localization.Loc.Get(ViewModel.IsPinnedToTray ? "UnpinTip" : "PinTip"),
            "\uE718",
            null,
            () => ViewModel.TogglePinCommand.Execute(null)));

        submenu.Items.Add(CreateItem(
            Localization.Loc.Get("OpenInBrowser"),
            "\uE774",
            null,
            OpenCurrentInBrowser));

        submenu.Items.Add(CreateItem(
            Localization.Loc.Get("CreateShortcut"),
            "\uE8A7",
            null,
            () => _ = CreateShortcutAsync()));

        submenu.Items.Add(CreateItem(
            Localization.Loc.Get("CopyLink"),
            "\uE8C8",
            null,
            () => ViewModel.CopyLinkCommand.Execute(null)));

        submenu.Items.Add(new MenuFlyoutSeparator());

        // Herramientas de desarrollo es una acción de diagnóstico: se aparta del menú principal para
        // que la lista de opciones habituales no se alargue con acciones de uso esporádico.
        submenu.Items.Add(CreateItem(
            Localization.Loc.Get("DevToolsTip"),
            "\uE943",
            null,
            ToggleDevTools));

        return submenu;
    }

    /// <summary>Submenú de tema: claro, oscuro o el que tenga Windows en ese momento.</summary>
    private static MenuFlyoutSubItem BuildDisplayModeMenu()
    {
        var submenu = new MenuFlyoutSubItem { Text = Localization.Loc.Get("DisplayModeTitle") };

        submenu.Items.Add(CreateItem(Localization.Loc.Get("ThemeLight"), "\uE706", null, () =>
        {
            App.Current.Settings.UseSystemTheme = false;
            App.Current.Settings.IsDarkTheme = false;
        }));

        submenu.Items.Add(CreateItem(Localization.Loc.Get("ThemeDark"), "\uE708", null, () =>
        {
            App.Current.Settings.UseSystemTheme = false;
            App.Current.Settings.IsDarkTheme = true;
        }));

        submenu.Items.Add(CreateItem(Localization.Loc.Get("DisplayModeSystem"), "\uE770", null, () =>
            App.Current.Settings.UseSystemTheme = true));

        return submenu;
    }

    /// <summary>Abre Ajustes directamente en la categoría de privacidad.</summary>
    private static void ShowPrivacySettings() => App.Current.ShowSettingsWindow("privacy");

    /// <summary>Abre la dirección actual con el navegador predeterminado del sistema.</summary>
    private void OpenCurrentInBrowser()
    {
        if (SearchService.IsWebUri(ViewModel.CurrentUrl))
        {
            _ = global::Windows.System.Launcher.LaunchUriAsync(new Uri(ViewModel.CurrentUrl));
        }
    }

    /// <summary>Crea en el escritorio un acceso directo al sitio que se está viendo.</summary>
    private async Task CreateShortcutAsync()
    {
        if (string.IsNullOrWhiteSpace(ViewModel.CurrentUrl))
        {
            return;
        }

        var item = new WebItem
        {
            Id = Guid.NewGuid(),
            Title = string.IsNullOrWhiteSpace(ViewModel.Title) ? ViewModel.CurrentUrl : ViewModel.Title,
            Source = ViewModel.CurrentUrl
        };

        string? path = await _shortcuts.CreateAsync(item);
        if (!string.IsNullOrEmpty(path))
        {
            _snackbars.Show(Localization.Loc.Get("ShortcutCreated"), SnackbarSeverity.Success);
        }
    }

    /// <summary>
    /// Registra los atajos de la ventana. Se mantienen desactivados los atajos internos de WebView2
    /// para que no compitan con los de la aplicación.
    /// </summary>
    private void RegisterAccelerators()
    {
        AddAccelerator(global::Windows.System.VirtualKey.N, global::Windows.System.VirtualKeyModifiers.Control, () => App.Current.OpenRegularWindow());
        AddAccelerator(global::Windows.System.VirtualKey.W, global::Windows.System.VirtualKeyModifiers.Control, CloseOrHide);
        AddAccelerator(
            global::Windows.System.VirtualKey.S,
            global::Windows.System.VirtualKeyModifiers.Control | global::Windows.System.VirtualKeyModifiers.Shift,
            () => App.Current.ShowSettingsWindow());
        AddAccelerator(global::Windows.System.VirtualKey.L, global::Windows.System.VirtualKeyModifiers.Control, FocusAddressBarInternal);
        AddAccelerator(global::Windows.System.VirtualKey.F, global::Windows.System.VirtualKeyModifiers.Control, ShowFind);
        AddAccelerator(global::Windows.System.VirtualKey.F5, global::Windows.System.VirtualKeyModifiers.None, Reload);
        AddAccelerator(global::Windows.System.VirtualKey.F11, global::Windows.System.VirtualKeyModifiers.None, ToggleFullScreen);
    }

    private void AddAccelerator(
        global::Windows.System.VirtualKey key,
        global::Windows.System.VirtualKeyModifiers modifiers,
        Action action)
    {
        var accelerator = new Microsoft.UI.Xaml.Input.KeyboardAccelerator { Key = key, Modifiers = modifiers };
        accelerator.Invoked += (_, args) =>
        {
            args.Handled = true;
            action();
        };

        RootGrid.KeyboardAccelerators.Add(accelerator);
    }

    /// <summary>Despliega la barra si hace falta y pasa el foco a la dirección.</summary>
    private void FocusAddressBarInternal()
    {
        SetToolbarExpanded(true);
        EnterAddressMode();
    }


    /// <summary>
    /// Submenú de la ventana: presets de tamaño y posición, captura del tamaño actual y las acciones
    /// de presentación (pantalla completa y ocultar la barra).
    /// </summary>
    private MenuFlyoutSubItem BuildWindowMenu()
    {
        var submenu = new MenuFlyoutSubItem { Text = Localization.Loc.Get("WindowMenu") };

        foreach (var preset in _presets.GetAll())
        {
            var item = new MenuFlyoutItem
            {
                Text = $"{preset.DisplaySummary} · {Localization.Loc.DescribeAnchor(preset.Anchor)}"
            };
            item.Click += (_, _) => ApplyPreset(preset);
            submenu.Items.Add(item);
        }

        submenu.Items.Add(new MenuFlyoutSeparator());

        var save = new MenuFlyoutItem { Text = Localization.Loc.Get("SaveCurrentSize") };
        save.Click += async (_, _) => await PromptSavePresetAsync();
        submenu.Items.Add(save);

        submenu.Items.Add(new MenuFlyoutSeparator());

        submenu.Items.Add(CreateItem(
            Localization.Loc.Get("FullScreenTip"),
            "\uE740",
            "F11",
            ToggleFullScreen));

        submenu.Items.Add(CreateItem(
            Localization.Loc.Get("CollapseTip"),
            "\uE70E",
            null,
            () => SetToolbarExpanded(false)));

        return submenu;
    }

    /// <summary>
    /// Aplica un preset a la ventana actual y, si es una ventana de sitio fijado, lo guarda en su
    /// ficha para que se use en las próximas aperturas.
    /// </summary>
    private void ApplyPreset(WindowPreset preset)
    {
        // Aplicar un preset es una orden explícita de tamaño y sitio: la memoria no debe devolver la
        // ventana a su posición anterior en la siguiente presentación.
        MarkGeometryConsumed();

        try
        {
            _presets.Apply(this, preset);
            _activePreset = preset;
        }
        catch (Exception exception)
        {
            _log.Warn($"No se pudo aplicar el preset {preset.Name}: {exception.Message}");
            _snackbars.Show(Localization.Loc.Get("PresetApplyFailed"), SnackbarSeverity.Warning);
            return;
        }

        PersistPresetForCurrentSite(preset);
    }

    private async Task PromptSavePresetAsync()
    {
        var input = new TextBox { PlaceholderText = Localization.Loc.Get("PresetNamePlaceholder") };
        var dialog = new ContentDialog
        {
            XamlRoot = RootGrid.XamlRoot,
            Title = Localization.Loc.Get("SavePresetTitle"),
            Content = input,
            PrimaryButtonText = Localization.Loc.Get("Save"),
            CloseButtonText = Localization.Loc.Get("Cancel"),
            DefaultButton = ContentDialogButton.Primary
        };

        if (await dialog.ShowAsync() != ContentDialogResult.Primary)
        {
            return;
        }

        var preset = _presets.Capture(this, input.Text);
        _activePreset = preset;
        PersistPresetForCurrentSite(preset);
        _snackbars.Show(Localization.Loc.Get("PresetCreated"), SnackbarSeverity.Success);
    }

    private void PersistPresetForCurrentSite(WindowPreset preset)
    {
        if (ViewModel.WebItem is not { } item)
        {
            return;
        }

        var stored = _trayRepository.Find(item.Source);
        if (stored is null)
        {
            return;
        }

        stored.PresetId = preset.Id;
        _trayRepository.Update(stored);
    }

    private void OnCollapseTimerTick(object? sender, object e)
    {
        _collapseTimer.Stop();

        // No se recoge mientras el usuario esté usando la barra: escribiendo en la dirección, viendo
        // sugerencias o con el puntero encima. En esos casos se vuelve a armar la cuenta atrás, de modo
        // que se recoja sola cuando deje de interactuar.
        if (!_settings.CollapseToolbar || _isAddressMode || _pointerInsideToolbar || ViewModel.IsSuggestionsOpen)
        {
            RestartCollapseTimer();
            return;
        }

        if (_isFullScreen)
        {
            return;
        }

        SetToolbarExpanded(false);
    }

    private void RestartCollapseTimer()
    {
        _collapseTimer.Stop();
        if (_settings.CollapseToolbar)
        {
            _collapseTimer.Start();
        }
    }

    private void OnActivated(object sender, WindowActivatedEventArgs args)
    {
        IsActive = args.WindowActivationState != WindowActivationState.Deactivated;
        if (IsActive)
        {
            App.Current.SetActiveWindow(this);

            // La geometría recordada se aplica aquí, con la ventana ya visible: si se aplica antes,
            // Windows recoloca la ventana al mostrarla por primera vez y la posición se pierde.
            if (HasPendingGeometry)
            {
                ApplyRestoredGeometry();
            }
        }

        if (IsActive && _settings.CollapseToolbar && ViewModel.IsToolbarExpanded)
        {
            RestartCollapseTimer();
        }
    }

    private void OnNavigationStarting(CoreWebView2 sender, CoreWebView2NavigationStartingEventArgs args)
    {
        ViewModel.IsLoading = true;
        ViewModel.IsErrorVisible = false;

        // Una redirección o un enlace dentro del sitio pueden cambiar de dominio: el agente de usuario
        // se recalcula aquí, antes de que la petición salga.
        ApplyUserAgent(args.Uri);
    }

    private void OnNavigationCompleted(CoreWebView2 sender, CoreWebView2NavigationCompletedEventArgs args)
    {
        string url = sender.Source ?? ViewModel.CurrentUrl;

        if (args.IsSuccess)
        {
            _navigationAttempts = 0;
            _schemeWasGuessed = false;
            _retryTimer?.Stop();

            string title = sender.DocumentTitle ?? string.Empty;
            ViewModel.OnNavigationCompleted(url, title, true);
            _ = EnsureFaviconAsync(url);
            UpdateVisualState();
            return;
        }

        var errorClass = NavigationErrorClassifier.Classify(args.WebErrorStatus);
        _log.Warn($"Navegación fallida hacia {url}: {args.WebErrorStatus} ({errorClass}).");

        // Un fallo de certificado no se presenta como error todavía: lo resuelve el diálogo de
        // certificado, que puede terminar en una carga correcta.
        if (errorClass == NavigationErrorClass.Certificate)
        {
            ViewModel.IsLoading = false;
            UpdateVisualState();
            return;
        }

        if (TryScheduleRetry(args.WebErrorStatus, url))
        {
            return;
        }

        string message = Localization.Loc.Get(NavigationErrorClassifier.MessageKey(args.WebErrorStatus));
        ViewModel.OnNavigationCompleted(url, sender.DocumentTitle ?? string.Empty, false, message);
        ShowErrorPage(message);
        UpdateVisualState();
    }

    /// <summary>
    /// Programa un reintento cuando el fallo es pasajero. Los fallos definitivos y los de certificado
    /// no se reintentan: repetirlos oculta el problema real y multiplica peticiones contra un servidor
    /// que ya ha dicho que no.
    /// </summary>
    /// <param name="status">Estado de error del motor.</param>
    /// <param name="failedUrl">Dirección que falló.</param>
    private bool TryScheduleRetry(CoreWebView2WebErrorStatus status, string failedUrl)
    {
        var action = NavigationRetryPolicy.Decide(status, _navigationAttempts, _schemeWasGuessed);
        if (action == NavigationRetryAction.None)
        {
            return false;
        }

        string? target = failedUrl;
        bool guessed = _schemeWasGuessed;

        if (action == NavigationRetryAction.RetryHttp)
        {
            target = Origins.ToHttp(failedUrl);
            guessed = false;
            if (string.IsNullOrWhiteSpace(target))
            {
                return false;
            }
        }

        int delay = NavigationRetryPolicy.DelayMilliseconds(_navigationAttempts);
        _log.Info($"Reintentando {target} en {delay} ms (intento {_navigationAttempts + 1} de {NavigationRetryPolicy.MaxAttempts}).");
        ShowWebContent();

        _retryUrl = target;
        _retrySchemeGuessed = guessed;
        _retryTimer ??= CreateRetryTimer();
        _retryTimer.Stop();
        _retryTimer.Interval = TimeSpan.FromMilliseconds(delay);
        _retryTimer.Start();
        return true;
    }

    private DispatcherTimer CreateRetryTimer()
    {
        var timer = new DispatcherTimer();
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            if (string.IsNullOrWhiteSpace(_retryUrl))
            {
                return;
            }

            string target = _retryUrl;
            _schemeWasGuessed = _retrySchemeGuessed;
            StartNavigation(target);
        };

        return timer;
    }

    /// <summary>
    /// Recoge el icono que el motor ha resuelto para la página, incluido el declarado en el HTML, y lo
    /// guarda en la caché común. Es la vía más fiable para que los mosaicos de la página de inicio, las
    /// tarjetas de recientes y el icono de la bandeja muestren el icono real del sitio.
    /// </summary>
    private async void OnFaviconChanged(CoreWebView2 sender, object args)
    {
        try
        {
            string url = sender.Source ?? ViewModel.CurrentUrl;
            if (string.IsNullOrWhiteSpace(url))
            {
                return;
            }

            using var stream = await sender.GetFaviconAsync(CoreWebView2FaviconImageFormat.Png);
            if (stream is null || stream.Size == 0 || stream.Size > MaxFaviconBytes)
            {
                return;
            }

            byte[] bytes = new byte[stream.Size];
            var reader = new global::Windows.Storage.Streams.DataReader(stream.GetInputStreamAt(0));
            await reader.LoadAsync((uint)stream.Size);
            reader.ReadBytes(bytes);

            string path = await _favicons.SaveAsync(url, bytes);
            if (!string.IsNullOrEmpty(path))
            {
                ViewModel.OnFaviconChanged(path);
            }
        }
        catch (Exception exception)
        {
            _log.Warn($"No se pudo guardar el favicon de la página: {exception.Message}");
        }
    }

    private async Task EnsureFaviconAsync(string url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return;
        }

        try
        {
            // Si el motor ya ha publicado el icono declarado en la página, se usa como primer candidato.
            string? declared = WebView.CoreWebView2?.FaviconUri;
            string path = await _favicons.GetOrCreateAsync(url, declared);
            if (!string.IsNullOrEmpty(path))
            {
                ViewModel.OnFaviconChanged(path);
            }
        }
        catch (Exception)
        {
            // El favicon es cosmético.
        }
    }

    private void ShowErrorPage(string message)
    {
        WebView.Visibility = Visibility.Collapsed;
        WebBackdrop.Visibility = Visibility.Collapsed;
        ContentFrame.Visibility = Visibility.Visible;
        var page = new NavigationFailedPage(message, Reload, () => App.Current.ShowSettingsWindow());
        ContentFrame.Content = page;
    }

    private void OnSourceChanged(CoreWebView2 sender, CoreWebView2SourceChangedEventArgs args)
    {
        string url = sender.Source ?? string.Empty;
        SetAddressText(url);
        ApplySourceCompatibility(url);
    }

    /// <summary>
    /// Ajusta agente de usuario y extensiones al dominio real de cada navegación. Un cambio de
    /// dominio dentro de la misma ventana debe cambiar el modo de compatibilidad.
    /// </summary>
    private void ApplySourceCompatibility(string url)
    {
        if (WebView.CoreWebView2 is null ||
            !Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            return;
        }

        // El agente de usuario ya se ha aplicado al iniciar la navegación; aquí solo se refrescan los
        // estados que dependen de la dirección actual.
        ViewModel.IsPinnedToTray = App.Current.TrayIcons.IsPinned(url);
        ViewModel.IsCurrentUriBookmark = _services.GetRequiredService<BookmarksRepository>().FindBySource(url) is not null;
    }

    private void OnDocumentTitleChanged(CoreWebView2 sender, object args)
    {
        if (!string.IsNullOrWhiteSpace(sender.DocumentTitle))
        {
            ViewModel.Title = sender.DocumentTitle;
        }
    }

    private void OnNewWindowRequested(CoreWebView2 sender, CoreWebView2NewWindowRequestedEventArgs args)
    {
        args.Handled = true;

        // Solo se abren direcciones web. Un sitio puede pedir esquemas que Windows resuelve con
        // manejadores locales (file:, ms-settings:, protocolos registrados); abrirlos desde el
        // contenido de la página permitiría lanzar aplicaciones del equipo.
        if (!ExternalLinkPolicy.IsAllowed(args.Uri))
        {
            _log.Warn($"Se ha bloqueado un enlace con esquema no permitido: {args.Uri}.");
            return;
        }

        if (_settings.OpenExternalLinksInApp)
        {
            App.Current.OpenRegularWindow(args.Uri);
            return;
        }

        _ = global::Windows.System.Launcher.LaunchUriAsync(new Uri(args.Uri));
    }

    private async void OnPermissionRequested(CoreWebView2 sender, CoreWebView2PermissionRequestedEventArgs args)
    {
        var deferral = args.GetDeferral();
        try
        {
            // La clave es el origen, no la URL completa: una decisión tomada en una página del sitio
            // tiene que valer para el resto del mismo sitio.
            string origin = Origins.FromUri(args.Uri);
            string kind = args.PermissionKind.ToString();

            switch (ResolvePermissionPolicy(args.PermissionKind))
            {
                case PermissionPolicy.AllowSilently:
                    args.State = CoreWebView2PermissionState.Allow;
                    return;

                case PermissionPolicy.DenySilently:
                    // Tipos que la aplicación no sabe explicar: se deniegan sin interrumpir la carga.
                    _log.Info($"Permiso {kind} denegado para {origin}: no hay interfaz para decidirlo.");
                    args.State = CoreWebView2PermissionState.Deny;
                    return;
            }

            // El ajuste de notificaciones de sitios decide sin preguntar: si está desactivado se
            // deniega y no se guarda nada, de modo que el cambio también afecta a los sitios que ya
            // tenían permiso concedido.
            if (args.PermissionKind == CoreWebView2PermissionKind.Notifications && !_settings.AllowWebsiteNotifications)
            {
                args.State = CoreWebView2PermissionState.Deny;
                return;
            }

            string saved = _permissions.GetState(origin, kind);

            if (saved.Equals("Allow", StringComparison.OrdinalIgnoreCase))
            {
                args.State = CoreWebView2PermissionState.Allow;
                return;
            }

            if (saved.Equals("Deny", StringComparison.OrdinalIgnoreCase))
            {
                args.State = CoreWebView2PermissionState.Deny;
                return;
            }

            var dialog = new ContentDialog
            {
                XamlRoot = RootGrid.XamlRoot,
                Title = Localization.Loc.Get("PermissionRequestTitle"),
                Content = $"{origin}\n{DescribePermissionKind(args.PermissionKind)}",
                PrimaryButtonText = Localization.Loc.Get("PermissionAllow"),
                CloseButtonText = Localization.Loc.Get("PermissionDeny"),
                DefaultButton = ContentDialogButton.Close
            };

            var result = await dialog.ShowAsync();
            bool allow = result == ContentDialogResult.Primary;
            args.State = allow ? CoreWebView2PermissionState.Allow : CoreWebView2PermissionState.Deny;
            _permissions.SetState(origin, kind, allow ? "Allow" : "Deny");
        }
        catch (Exception exception)
        {
            _log.Warn($"No se pudo resolver el permiso: {exception.Message}");
            args.State = CoreWebView2PermissionState.Deny;
        }
        finally
        {
            deferral.Complete();
        }
    }

    /// <summary>
    /// Nombre legible del tipo de permiso. Si no hay traducción se usa el nombre del enumerado, de modo
    /// que un tipo nuevo del motor nunca deja el diálogo sin texto.
    /// </summary>
    private static string DescribePermissionKind(CoreWebView2PermissionKind kind)
    {
        string key = $"PermissionKind{kind}";
        string text = Localization.Loc.Get(key);
        return text.StartsWith("PermissionKind", StringComparison.Ordinal) ? kind.ToString() : text;
    }

    /// <summary>Qué hacer con un tipo de permiso antes de consultar al usuario.</summary>
    private enum PermissionPolicy
    {
        /// <summary>Requiere decisión del usuario, recordada por origen.</summary>
        Ask = 0,

        /// <summary>Se concede sin preguntar: es necesario para que la web funcione y no expone datos.</summary>
        AllowSilently = 1,

        /// <summary>Se deniega sin preguntar: no hay interfaz que explique la decisión.</summary>
        DenySilently = 2
    }

    /// <summary>
    /// Política de cada tipo de permiso. Conceder los inocuos y denegar en silencio los que no se saben
    /// explicar evita que un diálogo aparezca en mitad de la carga, que es lo que hacía que algunas
    /// páginas parecieran no cargar.
    /// </summary>
    private static PermissionPolicy ResolvePermissionPolicy(CoreWebView2PermissionKind kind) => kind switch
    {
        CoreWebView2PermissionKind.Autoplay => PermissionPolicy.AllowSilently,
        CoreWebView2PermissionKind.PersistentStorage => PermissionPolicy.AllowSilently,
        CoreWebView2PermissionKind.MultipleAutomaticDownloads => PermissionPolicy.AllowSilently,

        CoreWebView2PermissionKind.LocalFonts => PermissionPolicy.DenySilently,
        CoreWebView2PermissionKind.WindowManagement => PermissionPolicy.DenySilently,
        CoreWebView2PermissionKind.UnknownPermission => PermissionPolicy.DenySilently,

        _ => PermissionPolicy.Ask
    };

    /// <summary>
    /// Resuelve un error de certificado. La aplicación nunca acepta un certificado por su cuenta: si el
    /// usuario ya confió en ese origen se aplica su decisión, y si no se le muestra el certificado con
    /// sus datos para que decida, con la posibilidad de recordarlo.
    /// </summary>
    private async void OnServerCertificateErrorDetected(
        CoreWebView2 sender,
        CoreWebView2ServerCertificateErrorDetectedEventArgs args)
    {
        var deferral = args.GetDeferral();
        try
        {
            string origin = Origins.FromUri(args.RequestUri);
            if (_permissions.GetState(origin, CertificatePermissionKind).Equals("Allow", StringComparison.OrdinalIgnoreCase))
            {
                // El motor cachea esta decisión durante la sesión, así que no vuelve a preguntar por el
                // mismo certificado y host.
                args.Action = CoreWebView2ServerCertificateErrorAction.AlwaysAllow;
                return;
            }

            var certificate = args.ServerCertificate;
            string details = string.Join(
                "\n",
                Localization.Loc.Get("CertificateDialogOrigin").Replace("{0}", origin, StringComparison.Ordinal),
                Localization.Loc.Get("CertificateDialogIssuer").Replace("{0}", certificate?.Issuer ?? "-", StringComparison.Ordinal),
                Localization.Loc.Get("CertificateDialogValidity").Replace("{0}", certificate?.ValidTo.ToString("d") ?? "-", StringComparison.Ordinal),
                Localization.Loc.Get("CertificateDialogError").Replace("{0}", args.ErrorStatus.ToString(), StringComparison.Ordinal));

            var dialog = new ContentDialog
            {
                XamlRoot = RootGrid.XamlRoot,
                Title = Localization.Loc.Get("CertificateDialogTitle"),
                Content = details,
                PrimaryButtonText = Localization.Loc.Get("CertificateDialogTrust"),
                SecondaryButtonText = Localization.Loc.Get("CertificateDialogOnce"),
                CloseButtonText = Localization.Loc.Get("Cancel"),
                DefaultButton = ContentDialogButton.Close
            };

            var result = await dialog.ShowAsync();
            if (result == ContentDialogResult.None)
            {
                args.Action = CoreWebView2ServerCertificateErrorAction.Cancel;
                string message = Localization.Loc.Get("ErrorCertificateMessage");
                ViewModel.OnNavigationCompleted(origin, string.Empty, false, message);
                ShowErrorPage(message);
                return;
            }

            if (result == ContentDialogResult.Primary)
            {
                _permissions.SetState(origin, CertificatePermissionKind, "Allow");
            }

            args.Action = CoreWebView2ServerCertificateErrorAction.AlwaysAllow;
        }
        catch (Exception exception)
        {
            _log.Warn($"No se pudo resolver el certificado de {args.RequestUri}: {exception.Message}");
            args.Action = CoreWebView2ServerCertificateErrorAction.Cancel;
        }
        finally
        {
            deferral.Complete();
        }
    }

    /// <summary>Tipo con el que se guarda la confianza de certificado en el almacén de permisos.</summary>
    private const string CertificatePermissionKind = "Certificate";

    private async void OnDownloadStarting(CoreWebView2 sender, CoreWebView2DownloadStartingEventArgs args)
    {
        // El ajuste se consulta aquí y no al crear la ventana, así que cambiarlo afecta a la
        // siguiente descarga sin reiniciar. El SDK de WebView2 no ofrece un conmutador para el
        // diálogo de carpeta, de modo que se pide la ruta con el selector del sistema.
        if (_settings.AskWhereToSaveFile)
        {
            var deferral = args.GetDeferral();
            try
            {
                var picker = new global::Windows.Storage.Pickers.FileSavePicker
                {
                    SuggestedFileName = Path.GetFileName(args.ResultFilePath)
                };

                nint handle = WinRT.Interop.WindowNative.GetWindowHandle(this);
                WinRT.Interop.InitializeWithWindow.Initialize(picker, handle);

                string extension = Path.GetExtension(args.ResultFilePath);
                picker.FileTypeChoices.Add(
                    string.IsNullOrEmpty(extension) ? Localization.Loc.Get("AllFilesFilter") : extension.ToUpperInvariant(),
                    [string.IsNullOrEmpty(extension) ? "*" : extension]);

                var file = await picker.PickSaveFileAsync();
                if (file is null)
                {
                    // El usuario ha cancelado: la descarga no continúa.
                    args.Cancel = true;
                    return;
                }

                args.ResultFilePath = file.Path;
            }
            catch (Exception exception)
            {
                _log.Warn($"No se pudo pedir la carpeta de descarga: {exception.Message}");
            }
            finally
            {
                deferral.Complete();
            }
        }

        var operation = args.DownloadOperation;

        // La página de descargas sigue la operación aunque la ventana cambie de página; el servicio
        // se encarga de actualizar el progreso en el hilo de interfaz.
        var tracked = _downloads.Track(operation);

        // El aviso se engancha al modelo de vista, que ya notifica en el hilo de interfaz, y se
        // desengancha en cuanto la descarga deja de estar activa. Así no queda una suscripción viva
        // por cada descarga que hace la ventana.
        void OnDownloadStatusChanged(object? sender, PropertyChangedEventArgs args)
        {
            if (args.PropertyName != nameof(DownloadItemViewModel.Status))
            {
                return;
            }

            if (tracked.Status == DownloadStatus.Completed && _settings.NotifyOnDownloadCompleted)
            {
                ShowSnackbarMessage(new Snackbar
                {
                    Title = Localization.Loc.Get("DownloadCompleted"),
                    Message = tracked.FileName,
                    Severity = SnackbarSeverity.Success,
                    ActionText = Localization.Loc.Get("OpenDownloadedFile"),
                    Action = tracked.OpenFile
                });
            }

            if (!tracked.IsActive)
            {
                tracked.PropertyChanged -= OnDownloadStatusChanged;
            }
        }

        tracked.PropertyChanged += OnDownloadStatusChanged;
    }


    private void OnProcessFailed(CoreWebView2 sender, CoreWebView2ProcessFailedEventArgs args)
    {
        _log.Warn($"Proceso de WebView2 fallido: {args.ProcessFailedKind}.");
    }

    private void OnContainsFullScreenElementChanged(CoreWebView2 sender, object args)
    {
        // El sitio puede entrar en pantalla completa por su cuenta; se refleja en el icono del menú.
        ViewModel.IsFullScreen = sender.ContainsFullScreenElement;
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(BrowserViewModel.Title):
                PillTitle.Text = ViewModel.Title;
                Title = ViewModel.Title;
                break;
            case nameof(BrowserViewModel.AddressText):
                SetAddressText(ViewModel.AddressText);
                break;
            case nameof(BrowserViewModel.CanGoBack):
                BackButton.IsEnabled = ViewModel.CanGoBack;
                break;
            case nameof(BrowserViewModel.CanGoForward):
                ForwardButton.IsEnabled = ViewModel.CanGoForward;
                break;
            case nameof(BrowserViewModel.IsPinnedToTray):
                PinIcon.Glyph = ViewModel.IsPinnedToTray ? "\uE77A" : "\uE718";
                break;
            case nameof(BrowserViewModel.IconPath):
                ApplyFavicon(ViewModel.IconPath);
                break;
        }

        UpdateVisualState();
    }

    private void UpdateVisualState()
    {
        BackButton.IsEnabled = ViewModel.CanGoBack;
        ForwardButton.IsEnabled = ViewModel.CanGoForward;
        PinIcon.Glyph = ViewModel.IsPinnedToTray ? "\uE77A" : "\uE718";
        PillTitle.Text = ViewModel.Title;
        ApplyToolbarVisibility();
    }

    private void SetAddressText(string value)
    {
        if (AddressBar.Text == value)
        {
            return;
        }

        _suppressAddressUpdate = true;
        AddressBar.Text = value;
        _suppressAddressUpdate = false;
    }

    private void ApplyFavicon(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            PillIcon.Visibility = Visibility.Collapsed;
            PillFallbackIcon.Visibility = Visibility.Visible;
            PillFallbackIcon.Glyph = ViewModel.IsHomeVisible ? "\uE80F" : "\uE774";
            return;
        }

        try
        {
            PillIcon.Source = new BitmapImage(new Uri(path));
            PillIcon.Visibility = Visibility.Visible;
            PillFallbackIcon.Visibility = Visibility.Collapsed;
        }
        catch (Exception)
        {
            PillIcon.Visibility = Visibility.Collapsed;
            PillFallbackIcon.Visibility = Visibility.Visible;
            PillFallbackIcon.Glyph = "\uE774";
        }
    }

    /// <summary>
    /// Muestra un aviso en esta ventana. La aplicación decide en cuál se muestra para que el mismo
    /// mensaje no aparezca duplicado en todas las ventanas abiertas.
    /// </summary>
    public void ShowSnackbarMessage(Snackbar snackbar)
    {
        if (IsDisposed)
        {
            return;
        }

        ShowSnackbar(snackbar);
    }

    private void ShowSnackbar(Snackbar snackbar)
    {
        var bar = new InfoBar
        {
            Title = snackbar.Title,
            Message = snackbar.Message,
            IsOpen = true,
            IsClosable = true,
            Severity = snackbar.Severity switch
            {
                SnackbarSeverity.Success => InfoBarSeverity.Success,
                SnackbarSeverity.Warning => InfoBarSeverity.Warning,
                SnackbarSeverity.Error => InfoBarSeverity.Error,
                _ => InfoBarSeverity.Informational
            }
        };

        if (snackbar.ActionText is not null && snackbar.Action is not null)
        {
            var button = new Button { Content = snackbar.ActionText };
            button.Click += (_, _) => snackbar.Action();
            bar.ActionButton = button;
        }

        bar.Closed += (_, _) => SnackbarHost.Children.Remove(bar);
        SnackbarHost.Children.Add(bar);

        _ = DismissLaterAsync(bar);
    }

    private async Task DismissLaterAsync(InfoBar bar)
    {
        await Task.Delay(5000);
        bar.IsOpen = false;
    }

    private void OnRootSizeChanged(object sender, SizeChangedEventArgs e)
    {
        // Un único punto de guardado para tamaño y posición: el tamaño cambia por arrastre del marco y
        // la posición la vigila el evento de la ventana. Los dos acaban en la misma clave.
        ScheduleGeometrySave();
    }

    private void OnAppWindowClosing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        if (_shuttingDown || App.Current.IsShuttingDown)
        {
            return;
        }

        if (Kind == BrowserWindowKind.MainWindow && _settings.RunInBackground)
        {
            args.Cancel = true;
            HideToTray();
        }
    }

    private void OnClosed(object sender, WindowEventArgs args)
    {
        // Última oportunidad de recordar el sitio: cerrar es justo el gesto del que se aprende.
        PersistGeometry();

        IsDisposed = true;
        _collapseTimer.Stop();
        _gripPollTimer.Stop();
        _gripPollTimer.Tick -= OnGripPollTick;
        _geometryTimer.Stop();
        _geometryTimer.Tick -= OnGeometryTimerTick;
        _retryTimer?.Stop();
        ViewModel.PropertyChanged -= OnViewModelPropertyChanged;
        AppWindow.Closing -= OnAppWindowClosing;
        AppWindow.Changed -= OnAppWindowChanged;

        try
        {
            WebView.Close();
        }
        catch (Exception)
        {
            // El cierre del motor no debe impedir cerrar la ventana.
        }

        App.Current.UnregisterWindow(this);
    }

    /// <summary>Verdadero mientras haya una geometría recordada sin aplicar en esta sesión.</summary>
    private bool HasPendingGeometry => _restoredGeometry is not null && !_geometryApplied;

    /// <summary>
    /// Aplica la geometría recordada en la primera presentación. Marca la memoria como consumida para que
    /// las órdenes explícitas del usuario no se vean contradichas después por una posición ya obsoleta.
    /// </summary>
    private void ApplyRestoredGeometry()
    {
        if (_restoredGeometry is not { } geometry || _geometryApplied)
        {
            return;
        }

        MarkGeometryConsumed();

        try
        {
            _presets.ApplyGeometry(this, geometry);
        }
        catch (Exception exception)
        {
            // Restaurar el sitio no puede impedir que la ventana se abra.
            _log.Warn($"No se pudo restaurar la posición de la ventana: {exception.Message}");
        }
    }

    /// <summary>
    /// Da por usada la geometría recordada. Se llama en toda colocación explícita: si el usuario pide una
    /// esquina, un preset o una cascada, la memoria no puede devolver la ventana a su sitio anterior en la
    /// siguiente presentación. También se descarta la copia en memoria para que no se reaplique nunca una
    /// posición ya obsoleta.
    /// </summary>
    private void MarkGeometryConsumed()
    {
        _geometryApplied = true;
        _restoredGeometry = null;
    }

    /// <summary>
    /// Geometría guardada de esta ventana, si existe y está bien formada. Los perfiles anteriores a la
    /// 2.2.0 solo tenían tamaño guardado: se convierten una sola vez, anclados abajo a la derecha con los
    /// márgenes de la bandeja, que es donde se colocaban entonces. A partir de ahí la clave antigua no se
    /// vuelve a leer.
    /// </summary>
    private WindowGeometry? ReadStoredGeometry()
    {
        if (WindowGeometry.TryParse(_settings.GetValue(Key("Geometry"), string.Empty), out var stored))
        {
            return stored;
        }

        double width = _settings.GetValue(Key("Width"), 0.0);
        double height = _settings.GetValue(Key("Height"), 0.0);
        if (width <= 0 || height <= 0)
        {
            return null;
        }

        var config = _configuration.BrowserWindow;
        var migrated = new WindowGeometry
        {
            Width = width,
            Height = height,
            Anchor = WindowAnchor.BottomRight,
            MarginX = config.DefaultTrayMargin.Count > 2 ? config.DefaultTrayMargin[2] : 15,
            MarginY = config.DefaultTrayMargin.Count > 3 ? config.DefaultTrayMargin[3] : 6
        };

        _settings.SetValue(Key("Geometry"), migrated.Serialize());
        return migrated;
    }

    /// <summary>
    /// Guarda tamaño y sitio. Se descartan los estados en los que la posición no significa nada: la
    /// ventana oculta se aparca fuera del escritorio y a pantalla completa manda el presentador. Sin ese
    /// filtro, el aparcamiento de la bandeja se convertiría en la posición de la próxima apertura.
    /// </summary>
    private void PersistGeometry()
    {
        if (!_settings.RememberWindowsSize || IsHidden || _isFullScreen)
        {
            return;
        }

        // Mientras la geometría recordada no se haya aplicado, la posición actual es la que eligió
        // Windows al crear la ventana: guardarla borraría el sitio que se quiere recuperar.
        if (_restoredGeometry is not null && !_geometryApplied)
        {
            return;
        }

        var position = AppWindow.Position;
        if (position.X <= HiddenWindowX + 200 || position.Y <= HiddenWindowY + 200)
        {
            return;
        }

        if (_presets.CaptureGeometry(this) is { } geometry)
        {
            _settings.SetValue(Key("Geometry"), geometry.Serialize());
        }
    }

    /// <summary>
    /// Agrupa los cambios de posición y tamaño antes de capturar. Arrastrar una ventana dispara decenas
    /// de eventos por segundo y cada captura consulta el monitor: no hay motivo para hacerlo por evento.
    /// </summary>
    private void ScheduleGeometrySave()
    {
        _geometryTimer.Stop();
        _geometryTimer.Start();
    }

    private void OnGeometryTimerTick(object? sender, object e)
    {
        _geometryTimer.Stop();
        PersistGeometry();
    }

    private void OnAppWindowChanged(AppWindow sender, AppWindowChangedEventArgs args)
    {
        if (args.DidPositionChange || args.DidSizeChange)
        {
            ScheduleGeometrySave();
        }
    }

    private string Key(string name)
    {
        if (Kind == BrowserWindowKind.TrayIconWindow && ViewModel.WebItem is { } item)
        {
            return $"BrowserWindow:{item.Id}:{name}";
        }

        return $"BrowserWindow:{Kind}:{name}";
    }
}
