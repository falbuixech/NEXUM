using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Nexum.Models;
using Nexum.Services;

namespace Nexum.ViewModels;

/// <summary>
/// Marcadores de la ventana de navegación. La vista muestra una lista simple; el modelo conserva
/// el orden y permite abrir o eliminar sin conocer los controles.
/// </summary>
public partial class BookmarksViewModel : ObservableObject
{
    private readonly BookmarksRepository _repository;
    private readonly FaviconService _favicons;

    public BookmarksViewModel(BookmarksRepository repository, FaviconService favicons)
    {
        _repository = repository;
        _favicons = favicons;
    }

    public event Action<string>? NavigationRequested;

    public ObservableCollection<WebItemViewModel> Items { get; } = [];

    [ObservableProperty]
    private bool _isEmpty;

    public void Load()
    {
        Items.Clear();
        foreach (var item in _repository.GetAll())
        {
            var card = new WebItemViewModel(item.Title, item.Source, "\uE8A4")
            {
                IconPath = _favicons.GetCachedPath(item.Source)
            };
            Items.Add(card);
        }

        IsEmpty = Items.Count == 0;
    }

    [RelayCommand]
    private void Open(WebItemViewModel? item)
    {
        if (item is not null)
        {
            NavigationRequested?.Invoke(item.Url);
        }
    }

    [RelayCommand]
    private void Delete(WebItemViewModel? item)
    {
        if (item is null)
        {
            return;
        }

        var stored = _repository.FindBySource(item.Url);
        if (stored is not null)
        {
            _repository.Remove(stored.Id);
        }

        Load();
    }

    public void CreateFolder(string name)
    {
        if (!string.IsNullOrWhiteSpace(name))
        {
            _repository.CreateFolder(name.Trim());
        }
    }
}

/// <summary>Entrada de historial con la hora ya formateada para la lista.</summary>
public sealed class HistoryEntryViewModel
{
    public HistoryEntryViewModel(HistoryEntry entry, string faviconPath)
    {
        Id = entry.Id;
        Title = entry.Title;
        Url = entry.Source;
        IconPath = faviconPath;
        When = FormatWhen(entry.VisitTime.ToLocalTime());
    }

    public Guid Id { get; }

    public string Title { get; }

    public string Url { get; }

    public string IconPath { get; }

    public string When { get; }

    public bool HasIcon => !string.IsNullOrEmpty(IconPath) && File.Exists(IconPath);

    public Microsoft.UI.Xaml.Media.ImageSource? IconSource =>
        HasIcon ? new Microsoft.UI.Xaml.Media.Imaging.BitmapImage(new Uri(IconPath, UriKind.Absolute)) : null;

    public string Host
    {
        get
        {
            if (Uri.TryCreate(Url, UriKind.Absolute, out var uri))
            {
                return uri.Host;
            }

            return Url;
        }
    }

    private static string FormatWhen(DateTime time)
    {
        TimeSpan delta = DateTime.Now - time;
        if (delta.TotalMinutes < 1)
        {
            return "Ahora";
        }

        if (delta.TotalHours < 1)
        {
            return $"Hace {(int)delta.TotalMinutes} min";
        }

        if (time.Date == DateTime.Today)
        {
            return time.ToString("HH:mm");
        }

        if (time.Date == DateTime.Today.AddDays(-1))
        {
            return $"Ayer {time:HH:mm}";
        }

        return time.ToString("dd/MM/yyyy HH:mm");
    }
}

/// <summary>Modelo de vista del historial: carga, abre y elimina entradas.</summary>
public partial class HistoryViewModel : ObservableObject
{
    private readonly HistoryRepository _repository;
    private readonly FaviconService _favicons;

    public HistoryViewModel(HistoryRepository repository, FaviconService favicons)
    {
        _repository = repository;
        _favicons = favicons;
    }

    public event Action<string>? NavigationRequested;

    public ObservableCollection<HistoryEntryViewModel> Items { get; } = [];

    [ObservableProperty]
    private bool _isEmpty;

    public void Load()
    {
        Items.Clear();
        foreach (var entry in _repository.GetAll())
        {
            Items.Add(new HistoryEntryViewModel(entry, _favicons.GetCachedPath(entry.Source)));
        }

        IsEmpty = Items.Count == 0;
    }

    [RelayCommand]
    private void Open(HistoryEntryViewModel? item)
    {
        if (item is not null)
        {
            NavigationRequested?.Invoke(item.Url);
        }
    }

    [RelayCommand]
    private void Delete(HistoryEntryViewModel? item)
    {
        if (item is null)
        {
            return;
        }

        _repository.Remove(item.Id);
        Load();
    }

    public void ClearAll()
    {
        _repository.Clear();
        Load();
    }
}
