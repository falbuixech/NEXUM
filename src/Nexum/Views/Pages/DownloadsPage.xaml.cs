using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Nexum.Services;

namespace Nexum.Views.Pages;

/// <summary>
/// Página de descargas de la ventana de navegación. Muestra el progreso de las descargas activas y
/// permite pausarlas, reanudarlas, cancelarlas o abrir el archivo y su carpeta.
/// </summary>
public sealed partial class DownloadsPage : Page
{
    public DownloadsPage(DownloadService downloads)
    {
        Downloads = downloads;
        InitializeComponent();
        DataContext = downloads;

        Downloads.Items.CollectionChanged += (_, _) => UpdateEmptyState();
        UpdateEmptyState();
    }

    public DownloadService Downloads { get; }

    private void UpdateEmptyState()
    {
        bool empty = Downloads.Items.Count == 0;
        EmptyState.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
        DownloadList.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
    }

    private static DownloadItemViewModel? ItemFrom(object sender) =>
        (sender as FrameworkElement)?.DataContext as DownloadItemViewModel;

    private void OnPauseClick(object sender, RoutedEventArgs e) => ItemFrom(sender)?.Pause();

    private void OnResumeClick(object sender, RoutedEventArgs e) => ItemFrom(sender)?.Resume();

    private void OnCancelClick(object sender, RoutedEventArgs e)
    {
        if (ItemFrom(sender) is { } item)
        {
            Downloads.Cancel(item);
        }
    }

    private void OnOpenFileClick(object sender, RoutedEventArgs e) => ItemFrom(sender)?.OpenFile();

    private void OnOpenFolderClick(object sender, RoutedEventArgs e) => ItemFrom(sender)?.OpenFolder();

    private void OnClearClick(object sender, RoutedEventArgs e) => Downloads.ClearCompleted();
}
