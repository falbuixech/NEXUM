using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Nexum.Models;
using Nexum.Properties;
using Nexum.Services;

namespace Nexum.ViewModels;

/// <summary>
/// Modelo de vista de una ventana de navegación. Concentra el estado que la vista dibuja y las
/// acciones que el usuario puede ejecutar; no conoce WebView2 ni Win32, solo el contrato
/// <see cref="IBrowserHost"/> que implementa la ventana.
/// </summary>
public partial class BrowserViewModel : ObservableObject
{
    private readonly Settings _settings;
    private readonly AppConfiguration _configuration;
    private readonly SearchService _searchService;
    private readonly BookmarksRepository _bookmarks;
    private readonly HistoryRepository _history;
    private readonly TrayRepository _trayRepository;
    private readonly TrayIconManager _trayIconManager;
    private readonly SnackbarManager _snackbars;
    private CancellationTokenSource? _suggestionCancellation;

    public BrowserViewModel(
        Settings settings,
        AppConfiguration configuration,
        SearchService searchService,
        BookmarksRepository bookmarks,
        HistoryRepository history,
        TrayRepository trayRepository,
        TrayIconManager trayIconManager,
        SnackbarManager snackbars)
    {
        _settings = settings;
        _configuration = configuration;
        _searchService = searchService;
        _bookmarks = bookmarks;
        _history = history;
        _trayRepository = trayRepository;
        _trayIconManager = trayIconManager;
        _snackbars = snackbars;
    }

    public IBrowserHost? Host { get; set; }

    public WebItem? WebItem { get; private set; }

    public BrowserWindowKind Kind { get; private set; } = BrowserWindowKind.MainWindow;

    public bool IsTrayWindow => Kind == BrowserWindowKind.TrayIconWindow;

    public string CurrentUrl { get; private set; } = string.Empty;

    public ObservableCollection<WebItemViewModel> Suggestions { get; } = [];

    [ObservableProperty]
    private string _title = "NEXUM";

    [ObservableProperty]
    private string _addressText = string.Empty;

    [ObservableProperty]
    private bool _isLoading;

    [ObservableProperty]
    private bool _canGoBack;

    [ObservableProperty]
    private bool _canGoForward;

    [ObservableProperty]
    private bool _isToolbarExpanded = true;

    [ObservableProperty]
    private bool _isCurrentUriBookmark;

    [ObservableProperty]
    private bool _isPinnedToTray;

    [ObservableProperty]
    private bool _isHomeVisible = true;

    [ObservableProperty]
    private bool _isErrorVisible;

    [ObservableProperty]
    private string _errorMessage = string.Empty;

    [ObservableProperty]
    private string _iconPath = string.Empty;

    [ObservableProperty]
    private bool _isFullScreen;

    [ObservableProperty]
    private bool _isSuggestionsOpen;

    [ObservableProperty]
    private string _homeGreeting = string.Empty;

    [ObservableProperty]
    private int _selectedSuggestionIndex = -1;

    /// <summary>
    /// Prepara el modelo para una ventana concreta. Se llama justo antes de construir la ventana,
    /// de modo que el XAML encuentra ya el estado correcto.
    /// </summary>
    public void Configure(WebItem? item, BrowserWindowKind kind)
    {
        WebItem = item;
        Kind = kind;
        IsToolbarExpanded = !_settings.CollapseToolbar;

        if (item is not null)
        {
            Title = string.IsNullOrWhiteSpace(item.Title) ? item.Host : item.Title;
            CurrentUrl = item.Source;
            AddressText = item.Source;
            IsHomeVisible = false;
            IconPath = item.Favicon;
            OnPropertyChanged(nameof(IsTrayWindow));
        }
    }

    public void AttachHost(IBrowserHost host)
    {
        Host = host;
    }

    /// <summary>
    /// Marca el resultado de una navegación. Es la única puerta por la que la ventana informa de
    /// cambios de estado, evitando que el modelo dependa de los eventos de WebView2.
    /// </summary>
    public void OnNavigationCompleted(string url, string title, bool success, string errorMessage = "")
    {
        CurrentUrl = url;
        AddressText = url;
        IsLoading = false;
        IsErrorVisible = !success && !string.IsNullOrEmpty(errorMessage);
        ErrorMessage = errorMessage;

        if (!string.IsNullOrWhiteSpace(title))
        {
            Title = title;
        }
        else if (Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            Title = uri.Host;
        }

        IsHomeVisible = string.IsNullOrEmpty(url) ||
                        url.Equals("about:blank", StringComparison.OrdinalIgnoreCase);
        IsCurrentUriBookmark = _bookmarks.FindBySource(url) is not null;
        IsPinnedToTray = _trayRepository.Find(url) is not null;

        if (success && _settings.SaveHistory && !IsHomeVisible)
        {
            _history.Add(Title, url);
        }
    }

    public void OnFaviconChanged(string path)
    {
        IconPath = path;
    }

    /// <summary>
    /// Calcula sugerencias con retardo para no lanzar una petición por pulsación. Cada nueva
    /// llamada cancela la anterior; el resultado se descarta si llega tarde.
    /// </summary>
    public async Task UpdateSuggestionsAsync(string query)
    {
        _suggestionCancellation?.Cancel();
        _suggestionCancellation?.Dispose();
        _suggestionCancellation = new CancellationTokenSource();
        var token = _suggestionCancellation.Token;

        if (string.IsNullOrWhiteSpace(query))
        {
            Suggestions.Clear();
            IsSuggestionsOpen = false;
            return;
        }

        try
        {
            await Task.Delay(_configuration.WebSearch.SearchPredictionDelayMilliseconds, token);
            var results = await _searchService.GetSuggestionsAsync(query, token);
            if (token.IsCancellationRequested)
            {
                return;
            }

            Suggestions.Clear();
            foreach (var result in results)
            {
                Suggestions.Add(new WebItemViewModel(result.Title, result.Url, result.Glyph));
            }

            IsSuggestionsOpen = Suggestions.Count > 0;
        }
        catch (OperationCanceledException)
        {
            // La siguiente pulsación ya está preparando su propia consulta.
        }
    }

    [RelayCommand]
    private void SubmitQuery(string? query)
    {
        string value = query ?? AddressText;
        if (string.IsNullOrWhiteSpace(value))
        {
            return;
        }

        IsSuggestionsOpen = false;
        string target = _searchService.ResolveNavigationTarget(value);
        AddressText = target;
        Host?.Navigate(target);
    }

    [RelayCommand]
    private void NavigateTo(WebItemViewModel? item)
    {
        if (item is null)
        {
            return;
        }

        IsSuggestionsOpen = false;
        AddressText = item.Url;
        Host?.Navigate(item.Url);
    }

    [RelayCommand]
    private void GoBack() => Host?.GoBack();

    [RelayCommand]
    private void GoForward() => Host?.GoForward();

    [RelayCommand]
    private void Refresh() => Host?.Reload();

    [RelayCommand]
    private void GoHome()
    {
        IsHomeVisible = true;
        IsErrorVisible = false;
        Host?.ShowHome();
    }

    [RelayCommand]
    private void OpenBookmarks() => Host?.ShowBookmarks();

    [RelayCommand]
    private void OpenHistory() => Host?.ShowHistory();

    [RelayCommand]
    private void OpenSettings() => App.Current.ShowSettingsWindow();

    [RelayCommand]
    private void NewWindow() => App.Current.OpenRegularWindow();

    [RelayCommand]
    private void ToggleFullScreen() => Host?.ToggleFullScreen();

    [RelayCommand]
    private void ToggleDevTools() => Host?.ToggleDevTools();

    [RelayCommand]
    private void Find() => Host?.ShowFind();

    [RelayCommand]
    private void CloseWindow() => Host?.CloseWindow();

    [RelayCommand]
    private void HideWindow() => Host?.HideWindow();

    [RelayCommand]
    private void ExpandToolbar()
    {
        IsToolbarExpanded = true;
        Host?.SetToolbarExpanded(true);
    }

    [RelayCommand]
    private void CollapseToolbar()
    {
        IsToolbarExpanded = false;
        Host?.SetToolbarExpanded(false);
    }

    /// <summary>Añade o quita el sitio actual de marcadores y refleja el cambio en el icono.</summary>
    [RelayCommand]
    private void ToggleBookmark()
    {
        if (string.IsNullOrWhiteSpace(CurrentUrl) || IsHomeVisible)
        {
            return;
        }

        var existing = _bookmarks.FindBySource(CurrentUrl);
        if (existing is not null)
        {
            _bookmarks.Remove(existing.Id);
            IsCurrentUriBookmark = false;
            _snackbars.Show(Localization.Loc.Get("RemoveBookmarkTip"));
            return;
        }

        _bookmarks.Add(Title, CurrentUrl, IconPath);
        IsCurrentUriBookmark = true;
        _snackbars.Show(Localization.Loc.Get("BookmarkTip"), SnackbarSeverity.Success);
    }

    /// <summary>Fija o desfija el sitio actual en la bandeja del sistema.</summary>
    [RelayCommand]
    private async Task TogglePinAsync()
    {
        if (IsHomeVisible || string.IsNullOrWhiteSpace(CurrentUrl))
        {
            return;
        }

        var existing = _trayRepository.Find(CurrentUrl);
        if (existing is not null)
        {
            _trayIconManager.Unpin(existing);
            IsPinnedToTray = false;
            return;
        }

        var item = new WebItem
        {
            Id = WebItem?.Id ?? Guid.NewGuid(),
            Title = string.IsNullOrWhiteSpace(Title) ? CurrentUrl : Title,
            Source = CurrentUrl,
            Favicon = IconPath
        };

        await _trayIconManager.PinAsync(item);
        IsPinnedToTray = true;
    }

    /// <summary>Copia el enlace actual y avisa al usuario.</summary>
    [RelayCommand]
    private void CopyLink()
    {
        if (string.IsNullOrWhiteSpace(CurrentUrl))
        {
            return;
        }

        var package = new Windows.ApplicationModel.DataTransfer.DataPackage();
        package.SetText(CurrentUrl);
        Windows.ApplicationModel.DataTransfer.Clipboard.SetContent(package);
        _snackbars.Show(Localization.Loc.Get("LinkCopied"));
    }

    [RelayCommand]
    private void CreateDesktopShortcut()
    {
        if (IsHomeVisible || string.IsNullOrWhiteSpace(CurrentUrl))
        {
            return;
        }

        var service = App.Current.Services.GetService(typeof(DesktopShortcutService)) as DesktopShortcutService;
        if (service is null)
        {
            return;
        }

        var item = new WebItem
        {
            Title = string.IsNullOrWhiteSpace(Title) ? CurrentUrl : Title,
            Source = CurrentUrl
        };

        _ = service.CreateAsync(item);
    }
}
