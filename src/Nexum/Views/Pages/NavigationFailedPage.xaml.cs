using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Nexum.Views.Pages;

/// <summary>Pantalla mostrada cuando una navegación falla, con reintento y acceso a la red.</summary>
public sealed partial class NavigationFailedPage : Page
{
    private readonly Action _retry;
    private readonly Action _openNetworkSettings;

    public NavigationFailedPage(string message, Action retry, Action openNetworkSettings)
    {
        _retry = retry;
        _openNetworkSettings = openNetworkSettings;
        InitializeComponent();
        MessageText.Text = message;
    }

    private void OnRetryClick(object sender, RoutedEventArgs e) => _retry();

    private void OnNetworkClick(object sender, RoutedEventArgs e) => _openNetworkSettings();
}
