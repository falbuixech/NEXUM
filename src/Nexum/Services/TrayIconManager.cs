using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml.Controls;
using Nexum.Helpers;
using Nexum.Models;
using Nexum.Properties;
using Nexum.Views.Windows;
using WinUIEx;

namespace Nexum.Services;

/// <summary>
/// Icono de la bandeja asociado a un sitio fijado. Mantiene la ventana viva aunque esté oculta,
/// que es lo que permite conservar la sesión y la reproducción en segundo plano.
/// </summary>
public sealed class WebTrayIcon : IDisposable
{
    public WebTrayIcon(uint id, string iconPath, string tooltip, WebItem item)
    {
        Item = item;
        Icon = new TrayIcon(id, iconPath, tooltip);
    }

    public uint Id => Icon.TrayIconId;

    public TrayIcon Icon { get; }

    public WebItem Item { get; }

    public BrowserWindow? Window { get; set; }

    public void Dispose()
    {
        Icon.Dispose();
    }
}

/// <summary>
/// Gestiona el icono principal y los iconos de los sitios fijados. Es el corazón del producto:
/// cada icono abre su propia ventana compacta y sobrevive al cierre de la ventana principal.
/// </summary>
public sealed class TrayIconManager : IDisposable
{
    private readonly IServiceProvider _services;
    private readonly TrayRepository _trayRepository;
    private readonly Settings _settings;
    private readonly AppConfiguration _configuration;
    private readonly PathService _paths;
    private readonly FaviconService _favicons;
    private readonly SnackbarManager _snackbars;

    private readonly Dictionary<uint, WebTrayIcon> _siteIcons = new();
    private TrayIcon? _mainIcon;
    private uint _nextId = 1;
    private bool _disposed;

    public TrayIconManager(
        IServiceProvider services,
        TrayRepository trayRepository,
        Settings settings,
        AppConfiguration configuration,
        PathService paths,
        FaviconService favicons,
        SnackbarManager snackbars)
    {
        _services = services;
        _trayRepository = trayRepository;
        _settings = settings;
        _configuration = configuration;
        _paths = paths;
        _favicons = favicons;
        _snackbars = snackbars;
    }

    /// <summary>Se dispara cuando el usuario elige salir desde el menú de la bandeja.</summary>
    public event Action? QuitRequested;

    /// <summary>Crea el icono principal y restaura todos los sitios fijados de la base de datos.</summary>
    public void Initialize()
    {
        if (_settings.ShowMainWindowIconInSystemTray)
        {
            EnsureMainIcon();
        }

        foreach (var item in _trayRepository.GetAll())
        {
            try
            {
                CreateSiteIcon(item);
            }
            catch (Exception)
            {
                // Un icono que ya no se puede restaurar no debe impedir arrancar el resto.
            }
        }
    }

    public bool IsPinned(string source) =>
        _trayRepository.Find(source) is not null;

    /// <summary>Busca un sitio fijado por su identificador, para resolver activaciones externas.</summary>
    public WebItem? GetPinnedItemById(string id)
    {
        if (!Guid.TryParse(id, out var guid))
        {
            return null;
        }

        return _siteIcons.Values.Select(x => x.Item).FirstOrDefault(x => x.Id == guid)
               ?? _trayRepository.GetAll().FirstOrDefault(x => x.Id == guid);
    }

    /// <summary>
    /// Fija un sitio: descarga su favicon si es posible, crea el icono y persiste la ficha.
    /// La ventana asociada se crea de forma perezosa la primera vez que se abre el icono.
    /// </summary>
    public async Task<WebTrayIcon?> PinAsync(WebItem item)
    {
        if (_trayRepository.Find(item.Source) is { } existing)
        {
            return _siteIcons.Values.FirstOrDefault(x => x.Item.Id == existing.Id);
        }

        string iconPath = _paths.AppIconPath;
        try
        {
            string downloaded = await _favicons.GetOrCreateAsync(item.Source).ConfigureAwait(true);
            if (downloaded.EndsWith(".ico", StringComparison.OrdinalIgnoreCase))
            {
                iconPath = downloaded;
            }
        }
        catch (Exception)
        {
            // Sin favicon se usa el icono de la aplicación.
        }

        item.Favicon = _favicons.GetCachedPath(item.Source);
        _trayRepository.Add(item);

        var trayIcon = CreateSiteIcon(item, iconPath);
        if (_settings.ShowPinnedToTrayOnboardingNotification)
        {
            _snackbars.Show(
                Localization.Loc.Get("PinnedNotificationMessage"),
                SnackbarSeverity.Success,
                Localization.Loc.Get("PinnedNotificationTitle"));
            _settings.ShowPinnedToTrayOnboardingNotification = false;
        }

        return trayIcon;
    }

    public void Unpin(WebItem item)
    {
        var icon = _siteIcons.Values.FirstOrDefault(x => x.Item.Id == item.Id);
        if (icon is not null)
        {
            icon.Window?.Close();
            _siteIcons.Remove(icon.Id);
            icon.Dispose();
        }

        _trayRepository.Remove(item.Id);
        _snackbars.Show(Localization.Loc.Get("UnpinnedNotificationMessage"));
    }

    /// <summary>Abre o reactiva la ventana del sitio y la coloca junto a la bandeja.</summary>
    public void ToggleSiteWindow(WebTrayIcon trayIcon)
    {
        var factory = _services.GetRequiredService<BrowserWindowFactory>();

        if (trayIcon.Window is null || trayIcon.Window.IsDisposed)
        {
            trayIcon.Window = factory.Create(trayIcon.Item, BrowserWindowKind.TrayIconWindow);
        }

        var window = trayIcon.Window;
        if (window.IsHidden)
        {
            window.ShowNearTray();
            return;
        }

        if (window.IsActive)
        {
            window.HideToTray();
            return;
        }

        window.ShowNearTray();
    }

    public void EnsureMainIconVisibility()
    {
        if (_settings.ShowMainWindowIconInSystemTray)
        {
            EnsureMainIcon();
        }
        else if (_mainIcon is not null)
        {
            _mainIcon.IsVisible = false;
            _mainIcon.Dispose();
            _mainIcon = null;
        }
    }

    private void EnsureMainIcon()
    {
        if (_mainIcon is not null)
        {
            _mainIcon.IsVisible = true;
            return;
        }

        _mainIcon = new TrayIcon(_nextId++, _paths.AppIconPath, _configuration.AppName)
        {
            IsVisible = true
        };

        _mainIcon.Selected += (_, _) => ShowMainWindow();
        _mainIcon.ContextMenu += (_, args) => args.Flyout = BuildMainMenu();
    }

    private MenuFlyout BuildMainMenu()
    {
        var flyout = new MenuFlyout();

        var open = new MenuFlyoutItem { Text = Localization.Loc.Get("TrayOpen") };
        open.Click += (_, _) => ShowMainWindow();
        flyout.Items.Add(open);

        var newWindow = new MenuFlyoutItem { Text = Localization.Loc.Get("NewWindowAction/Text") };

        // Se usa el punto de entrada de la aplicación y no la fábrica: además de crear la ventana hay
        // que mostrarla y colocarla en cascada. Crearla y descartar la referencia dejaba una ventana
        // invisible con su proceso de WebView2 vivo.
        newWindow.Click += (_, _) => App.Current.OpenRegularWindow();
        flyout.Items.Add(newWindow);

        flyout.Items.Add(new MenuFlyoutSeparator());

        var settings = new MenuFlyoutItem { Text = Localization.Loc.Get("Settings") };
        settings.Click += (_, _) => App.Current.ShowSettingsWindow();
        flyout.Items.Add(settings);

        flyout.Items.Add(new MenuFlyoutSeparator());

        var quit = new MenuFlyoutItem { Text = Localization.Loc.Get("TrayQuit") };
        quit.Click += (_, _) => QuitRequested?.Invoke();
        flyout.Items.Add(quit);

        return flyout;
    }

    private void ShowMainWindow()
    {
        var window = App.Current.GetOrCreateMainWindow();
        if (window.IsHidden)
        {
            window.ShowNearTray();
        }
        else
        {
            window.Activate();
        }
    }

    private WebTrayIcon CreateSiteIcon(WebItem item, string? overrideIconPath = null)
    {
        string iconPath = overrideIconPath
            ?? (_favicons.GetTrayCompatibleIcon(item.Source) is { Length: > 0 } cached
                ? cached
                : _paths.AppIconPath);

        var tooltip = TruncateTooltip(item.Title);
        var trayIcon = new WebTrayIcon(_nextId++, iconPath, tooltip, item) { };
        trayIcon.Icon.IsVisible = true;
        trayIcon.Icon.Selected += (_, _) => ToggleSiteWindow(trayIcon);
        trayIcon.Icon.ContextMenu += (_, args) => args.Flyout = BuildSiteMenu(trayIcon);
        trayIcon.Icon.LeftDoubleClick += (_, _) =>
        {
            if (_settings.UnpinTrayIconOnDoubleClick)
            {
                Unpin(trayIcon.Item);
            }
            else
            {
                ToggleSiteWindow(trayIcon);
            }
        };

        _siteIcons[trayIcon.Id] = trayIcon;
        return trayIcon;
    }

    private MenuFlyout BuildSiteMenu(WebTrayIcon trayIcon)
    {
        var flyout = new MenuFlyout();

        var open = new MenuFlyoutItem { Text = Localization.Loc.Get("TrayOpen") };
        open.Click += (_, _) => ToggleSiteWindow(trayIcon);
        flyout.Items.Add(open);

        var close = new MenuFlyoutItem { Text = Localization.Loc.Get("TrayCloseWindow") };
        close.Click += (_, _) =>
        {
            trayIcon.Window?.Close();
            trayIcon.Window = null;
        };
        flyout.Items.Add(close);

        flyout.Items.Add(new MenuFlyoutSeparator());

        var unpin = new MenuFlyoutItem { Text = Localization.Loc.Get("TrayUnpin") };
        unpin.Click += (_, _) => Unpin(trayIcon.Item);
        flyout.Items.Add(unpin);

        return flyout;
    }

    private string TruncateTooltip(string title)
    {
        int max = Math.Max(8, _configuration.TrayIcon.TooltipMaxLength);
        if (title.Length <= max)
        {
            return title;
        }

        return string.Format(_configuration.TrayIcon.TooltipFormat, title[..max]);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _mainIcon?.Dispose();
        foreach (var icon in _siteIcons.Values)
        {
            icon.Dispose();
        }

        _siteIcons.Clear();
        _favicons.CleanupTemporary();
    }
}
