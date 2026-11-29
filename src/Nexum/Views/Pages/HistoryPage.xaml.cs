using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Nexum.ViewModels;

namespace Nexum.Views.Pages;

/// <summary>Historial de navegación con apertura directa y borrado completo confirmado.</summary>
public sealed partial class HistoryPage : Page
{
    public HistoryPage(HistoryViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
        DataContext = viewModel;
        ItemsList.ItemsSource = viewModel.Items;
        EmptyState.Visibility = viewModel.IsEmpty ? Visibility.Visible : Visibility.Collapsed;
        viewModel.PropertyChanged += (_, _) =>
        {
            EmptyState.Visibility = ViewModel.IsEmpty ? Visibility.Visible : Visibility.Collapsed;
        };
    }

    public HistoryViewModel ViewModel { get; }

    private void OnItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is HistoryEntryViewModel item)
        {
            ViewModel.OpenCommand.Execute(item);
        }
    }

    private void OnDeleteClick(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is HistoryEntryViewModel item)
        {
            ViewModel.DeleteCommand.Execute(item);
        }
    }

    private async void OnClearClick(object sender, RoutedEventArgs e)
    {
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = Localization.Loc.Get("ClearHistoryTitle"),
            Content = Localization.Loc.Get("ClearHistoryMessage"),
            PrimaryButtonText = Localization.Loc.Get("Clear"),
            CloseButtonText = Localization.Loc.Get("Cancel"),
            DefaultButton = ContentDialogButton.Close
        };

        if (await dialog.ShowAsync() == ContentDialogResult.Primary)
        {
            ViewModel.ClearAll();
        }
    }
}
