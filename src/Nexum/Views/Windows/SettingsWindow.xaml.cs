using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Nexum.Helpers;
using Nexum.Properties;
using Nexum.Services;
using Nexum.ViewModels;
using Nexum.Views.SettingsViews;
using WinUIEx;

namespace Nexum.Views.Windows;

/// <summary>
/// Ventana de configuración. El catálogo llega desde appsettings.json y se dibuja en tarjetas
/// generadas en tiempo de ejecución; añadir un ajuste al catálogo no obliga a tocar esta ventana.
/// </summary>
public sealed partial class SettingsWindow : Window
{
    private readonly ThemeService _themeService;
    private readonly BackdropService _backdrop;
    private readonly WindowPresetService _presets;
    private readonly AppConfiguration _configuration;

    public SettingsWindow(SettingsViewModel viewModel, IServiceProvider services)
    {
        ViewModel = viewModel;
        _themeService = services.GetRequiredService<ThemeService>();
        _backdrop = services.GetRequiredService<BackdropService>();
        _presets = services.GetRequiredService<WindowPresetService>();
        _configuration = services.GetRequiredService<AppConfiguration>();

        InitializeComponent();
        ConfigureWindow();
        BuildNavigation();
        ApplyTheme();
        RenderContent();

        ViewModel.ManagePresetsRequested += OnManagePresetsRequested;
        RootGrid.SizeChanged += OnRootSizeChanged;
        Closed += (_, _) => IsDisposed = true;
    }

    public SettingsViewModel ViewModel { get; }

    public bool IsDisposed { get; private set; }

    public void ShowAndActivate()
    {
        Activate();
        this.SetForegroundWindow();
    }

    /// <summary>
    /// Selecciona una categoría antes de mostrar la ventana, para que entradas como "Privacidad y
    /// seguridad" del menú de la ventana abran directamente la sección correspondiente.
    /// </summary>
    /// <param name="categoryId">Identificador de la categoría del catálogo.</param>
    public void SelectCategory(string categoryId)
    {
        var category = ViewModel.Categories.FirstOrDefault(
            c => string.Equals(c.Id, categoryId, StringComparison.OrdinalIgnoreCase));

        if (category is null)
        {
            return;
        }

        ViewModel.SelectedCategory = category;
        Nav.SelectedItem = Nav.MenuItems
            .OfType<NavigationViewItem>()
            .FirstOrDefault(item => item.Tag is SettingsCategoryViewModel candidate
                && string.Equals(candidate.Id, category.Id, StringComparison.OrdinalIgnoreCase));
    }

    public void ApplyTheme()
    {
        RootGrid.RequestedTheme = _themeService.ResolveTheme();
        _backdrop.Apply(this);

        SolidBackground.Visibility = _backdrop.IsMaterialActive ? Visibility.Collapsed : Visibility.Visible;
        Nav.Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Colors.Transparent);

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

    private void ConfigureWindow()
    {
        var config = _configuration.UI.SettingsWindow;
        Title = Localization.Loc.Get("Settings");
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(TitleBar);
        this.SetWindowSize(config.DefaultWidth, config.DefaultHeight);
        WindowPlacement.Center(this, config.DefaultWidth, config.DefaultHeight);
        AppWindow.SetIcon(Services.GetRequiredService<PathService>().AppIconPath);

        if (AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.PreferredMinimumWidth = (int)config.MinimumWidth;
            presenter.PreferredMinimumHeight = (int)config.MinimumHeight;
            presenter.SetBorderAndTitleBar(true, false);
        }
    }

    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();

    private IServiceProvider Services => App.Current.Services;

    private void BuildNavigation()
    {
        Nav.MenuItems.Clear();

        foreach (var category in ViewModel.Categories)
        {
            Nav.MenuItems.Add(new NavigationViewItem
            {
                Content = category.Title,
                Tag = category,
                Icon = new FontIcon { Glyph = category.Glyph }
            });
        }

        var selected = ViewModel.SelectedCategory;
        var target = selected is not null
            ? Nav.MenuItems.OfType<NavigationViewItem>().FirstOrDefault(i => ReferenceEquals(i.Tag, selected))
            : null;

        if (target is null && Nav.MenuItems.FirstOrDefault() is NavigationViewItem first)
        {
            target = first;
            ViewModel.SelectedCategory = first.Tag as SettingsCategoryViewModel;
        }

        if (target is not null)
        {
            Nav.SelectedItem = target;
        }
    }

    private async void OnManagePresetsRequested()
    {
        var dialog = new WindowPresetsDialog(_presets, RootGrid.XamlRoot);
        await dialog.ShowAsync();

        ViewModel.Reload();
        BuildNavigation();
        RenderContent();
    }

    private void OnNavigationSelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (args.SelectedItem is NavigationViewItem { Tag: SettingsCategoryViewModel category })
        {
            ViewModel.SelectedCategory = category;
            if (!string.IsNullOrEmpty(SearchBox.Text))
            {
                SearchBox.Text = string.Empty;
            }

            RenderContent();
        }
    }

    private void OnSearchTextChanged(object sender, TextChangedEventArgs e)
    {
        ViewModel.SearchText = SearchBox.Text;
        RenderContent();
    }

    private void RenderContent()
    {
        SettingsPanel.Children.Clear();

        if (ViewModel.IsSearching)
        {
            if (!ViewModel.HasSearchResults)
            {
                SettingsPanel.Children.Add(new TextBlock
                {
                    Text = Localization.Loc.Get("NoSettingsFound"),
                    Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["TextFillColorSecondaryBrush"],
                    Margin = new Thickness(4, 16, 0, 0)
                });
                return;
            }

            foreach (var item in ViewModel.SearchResults)
            {
                SettingsPanel.Children.Add(SettingsControlBuilder.BuildCard(item));
            }

            return;
        }

        var selected = ViewModel.SelectedCategory;
        if (selected is null)
        {
            return;
        }

        SettingsPanel.Children.Add(new TextBlock
        {
            Text = selected.Title,
            Style = (Style)Application.Current.Resources["TitleTextBlockStyle"],
            Margin = new Thickness(2, 4, 0, 0)
        });

        if (!string.IsNullOrWhiteSpace(selected.Description))
        {
            SettingsPanel.Children.Add(new TextBlock
            {
                Text = selected.Description,
                TextWrapping = TextWrapping.Wrap,
                Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["TextFillColorSecondaryBrush"],
                Margin = new Thickness(2, 0, 0, 6)
            });
        }

        foreach (var item in selected.Items)
        {
            SettingsPanel.Children.Add(SettingsControlBuilder.BuildCard(item));
        }

        foreach (var section in selected.Sections)
        {
            SettingsPanel.Children.Add(new TextBlock
            {
                Text = section.Title,
                Style = (Style)Application.Current.Resources["BodyStrongTextBlockStyle"],
                Margin = new Thickness(2, 14, 0, 2)
            });

            foreach (var item in section.Items)
            {
                SettingsPanel.Children.Add(SettingsControlBuilder.BuildCard(item));
            }
        }
    }

    private void OnRootSizeChanged(object sender, SizeChangedEventArgs e)
    {
        double threshold = _configuration.UI.SettingsWindow.SearchBarHideThreshold;
        SearchBox.Visibility = e.NewSize.Width < threshold ? Visibility.Collapsed : Visibility.Visible;
    }
}
