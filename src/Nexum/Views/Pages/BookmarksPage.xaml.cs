using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Nexum.ViewModels;

namespace Nexum.Views.Pages;

/// <summary>Lista de marcadores guardados, con creación de carpetas y eliminación directa.</summary>
public sealed partial class BookmarksPage : Page
{
    public BookmarksPage(BookmarksViewModel viewModel)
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

    public BookmarksViewModel ViewModel { get; }

    private void OnItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is WebItemViewModel item)
        {
            ViewModel.OpenCommand.Execute(item);
        }
    }

    private void OnDeleteClick(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is WebItemViewModel item)
        {
            ViewModel.DeleteCommand.Execute(item);
        }
    }

    private async void OnNewFolderClick(object sender, RoutedEventArgs e)
    {
        var input = new TextBox { PlaceholderText = Localization.Loc.Get("FolderName") };
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = Localization.Loc.Get("NewFolder"),
            Content = input,
            PrimaryButtonText = Localization.Loc.Get("Add"),
            CloseButtonText = Localization.Loc.Get("Cancel"),
            DefaultButton = ContentDialogButton.Primary
        };

        var result = await dialog.ShowAsync();
        if (result == ContentDialogResult.Primary)
        {
            ViewModel.CreateFolder(input.Text);
        }
    }
}
