using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Nexum.Properties;
using Nexum.Services;

namespace Nexum.ViewModels;

/// <summary>
/// Modelo de vista de la página de inicio: el saludo opcional, los mosaicos de accesos y las
/// tarjetas de sitios recientes. La ventana decide cómo navegar; el modelo solo publica intenciones.
/// </summary>
public partial class HomeViewModel : ObservableObject
{
    /// <summary>Número máximo de mosaicos de la cuadrícula superior, independiente de los ajustes.</summary>
    private const int MaxTileCount = 8;

    private readonly Settings _settings;
    private readonly HistoryRepository _history;
    private readonly BookmarksRepository _bookmarks;
    private readonly FaviconService _favicons;
    private readonly GreetingsService _greetings;

    public HomeViewModel(
        Settings settings,
        HistoryRepository history,
        BookmarksRepository bookmarks,
        FaviconService favicons,
        GreetingsService greetings)
    {
        _settings = settings;
        _history = history;
        _bookmarks = bookmarks;
        _favicons = favicons;
        _greetings = greetings;
    }

    /// <summary>Solicitud de navegación a una dirección concreta.</summary>
    public event Action<string>? NavigationRequested;

    public ObservableCollection<WebItemViewModel> RecentItems { get; } = [];

    public ObservableCollection<WebItemViewModel> BookmarkItems { get; } = [];

    /// <summary>Accesos de la cuadrícula superior: marcadores y, si faltan, sitios recientes.</summary>
    public ObservableCollection<WebItemViewModel> TileItems { get; } = [];

    [ObservableProperty]
    private string _greeting = string.Empty;

    [ObservableProperty]
    private bool _showGreeting = true;

    [ObservableProperty]
    private bool _showRecentWebSites = true;

    /// <summary>Recarga el contenido cada vez que la página vuelve a mostrarse.</summary>
    public void Load()
    {
        Greeting = _greetings.GetGreeting();
        ShowGreeting = _settings.ShowGreeting;
        ShowRecentWebSites = _settings.ShowRecentWebSites;

        RecentItems.Clear();

        // La cantidad la decide el usuario en Ajustes; el modelo no la recorta por su cuenta.
        int recentCount = Math.Clamp(_settings.MaxHistoryItemsOnHomePage, 4, 60);
        foreach (var entry in _history.GetRecent(recentCount))
        {
            var item = new WebItemViewModel(entry.Title, entry.Source, "\uE81C")
            {
                Subtitle = Helpers.RelativeTime.Format(entry.VisitTime.ToLocalTime())
            };
            ApplyFavicon(item);
            RecentItems.Add(item);
        }

        BookmarkItems.Clear();
        foreach (var bookmark in _bookmarks.GetAll().Take(Math.Clamp(_settings.BookmarksDisplayItemsCount, 1, 24)))
        {
            var item = new WebItemViewModel(bookmark.Title, bookmark.Source, "\uE8A4");
            ApplyFavicon(item);
            BookmarkItems.Add(item);
        }

        TileItems.Clear();
        foreach (var bookmark in BookmarkItems.Take(MaxTileCount))
        {
            TileItems.Add(bookmark);
        }

        // Si hay pocos marcadores, la cuadrícula se completa con los sitios visitados para que
        // no quede medio vacía en un primer uso.
        if (TileItems.Count < 4)
        {
            foreach (var recent in RecentItems)
            {
                if (TileItems.Count >= MaxTileCount)
                {
                    break;
                }

                if (!TileItems.Any(t => string.Equals(t.Url, recent.Url, StringComparison.OrdinalIgnoreCase)))
                {
                    TileItems.Add(recent);
                }
            }
        }
    }

    /// <summary>
    /// Asigna el icono ya descargado y, si no existe, lo pide en segundo plano. Así los mosaicos y las
    /// tarjetas muestran el icono real del sitio y no solo la inicial del dominio.
    /// </summary>
    /// <param name="item">Elemento al que asignar el icono.</param>
    private void ApplyFavicon(WebItemViewModel item)
    {
        string cached = _favicons.GetCachedPath(item.Url);
        item.IconPath = cached;

        if (string.IsNullOrEmpty(cached))
        {
            _ = DownloadFaviconAsync(item);
        }
    }

    private async Task DownloadFaviconAsync(WebItemViewModel item)
    {
        try
        {
            string path = await _favicons.GetOrCreateAsync(item.Url);
            if (!string.IsNullOrEmpty(path))
            {
                item.IconPath = path;
            }
        }
        catch (Exception)
        {
            // Si no hay icono se queda la inicial del dominio: no es un error para el usuario.
        }
    }

    [RelayCommand]
    private void OpenItem(WebItemViewModel? item)
    {
        if (item is null)
        {
            return;
        }

        NavigationRequested?.Invoke(item.Url);
    }
}
