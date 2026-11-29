using System.Collections.Specialized;
using System.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Nexum.ViewModels;

namespace Nexum.Views.Pages;

/// <summary>
/// Página de inicio compacta: una cuadrícula de accesos y una lista de sitios recientes en
/// tarjetas, sin saludo ni buscador grande. La búsqueda vive ahora en la barra de la ventana.
/// </summary>
public sealed partial class HomePage : Page
{
    public HomePage(HomeViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
        DataContext = viewModel;

        ViewModel.PropertyChanged += OnViewModelPropertyChanged;
        ViewModel.RecentItems.CollectionChanged += OnCollectionChanged;
        ViewModel.TileItems.CollectionChanged += OnCollectionChanged;

        UpdateSections();
    }

    public HomeViewModel ViewModel { get; }

    private void OnCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e) => UpdateSections();

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(HomeViewModel.ShowGreeting)
            or nameof(HomeViewModel.ShowRecentWebSites))
        {
            UpdateSections();
        }
    }

    private void UpdateSections()
    {
        GreetingText.Text = ViewModel.Greeting;
        GreetingText.Visibility = ViewModel.ShowGreeting && !string.IsNullOrWhiteSpace(ViewModel.Greeting)
            ? Visibility.Visible
            : Visibility.Collapsed;

        TileRepeater.Visibility = ViewModel.TileItems.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

        bool hasRecent = ViewModel.ShowRecentWebSites && ViewModel.RecentItems.Count > 0;
        RecentList.Visibility = hasRecent ? Visibility.Visible : Visibility.Collapsed;

        EmptyState.Visibility = ViewModel.RecentItems.Count == 0 && ViewModel.TileItems.Count == 0
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    private void OnItemClick(object sender, RoutedEventArgs e)
    {
        // Los mosaicos se generan con ItemsRepeater, que no siempre deja el elemento de datos en
        // DataContext; se guarda también en Tag para que el clic funcione en cualquier caso.
        var element = sender as FrameworkElement;
        WebItemViewModel? item = element?.Tag as WebItemViewModel ?? element?.DataContext as WebItemViewModel;
        if (item is not null)
        {
            ViewModel.OpenItemCommand.Execute(item);
        }
    }

    private void OnRecentItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is WebItemViewModel item)
        {
            ViewModel.OpenItemCommand.Execute(item);
        }
    }

    /// <summary>
    /// El engranaje de la cabecera abre la ventana de ajustes, en la categoría General. Antes mostraba
    /// un menú con dos conmutadores, lo que confundía: el usuario esperaba llegar a los ajustes.
    /// </summary>
    private void OnHomeSettingsClick(object sender, RoutedEventArgs e) => App.Current.ShowSettingsWindow();
}
