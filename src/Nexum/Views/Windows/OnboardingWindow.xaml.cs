using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Nexum.Helpers;
using Nexum.Properties;
using Nexum.Services;
using Nexum.ViewModels;
using Nexum.Views.SettingsViews;
using WinUIEx;

namespace Nexum.Views.Windows;

/// <summary>
/// Asistente de primera ejecución. Los pasos y los ajustes que contiene cada uno vienen del
/// catálogo; la ventana solo los presenta y deja que el modelo decida cuándo terminar.
/// </summary>
public sealed partial class OnboardingWindow : Window
{
    private readonly ThemeService _themeService;
    private readonly BackdropService _backdrop;
    private readonly AppConfiguration _configuration;

    /// <summary>Color de acento ya resuelto; nulo mientras no se haya consultado al sistema.</summary>
    private global::Windows.UI.Color? _accentColor;

    public OnboardingWindow(OnboardingViewModel viewModel, IServiceProvider services)
    {
        ViewModel = viewModel;
        _themeService = services.GetRequiredService<ThemeService>();
        _backdrop = services.GetRequiredService<BackdropService>();
        _configuration = services.GetRequiredService<AppConfiguration>();

        InitializeComponent();
        ConfigureWindow();
        ApplyTheme();
        RenderStep();
        ViewModel.Completed += OnCompleted;

        Closed += (_, _) => IsDisposed = true;
    }

    public OnboardingViewModel ViewModel { get; }

    public bool IsDisposed { get; private set; }

    /// <summary>Se dispara cuando el asistente termina; la aplicación abre entonces la ventana principal.</summary>
    public event Action? Completed;

    public void ShowAndActivate()
    {
        Activate();
        this.SetForegroundWindow();
    }

    public void ApplyTheme()
    {
        RootGrid.RequestedTheme = _themeService.ResolveTheme();
        _backdrop.Apply(this);
        SolidBackground.Visibility = _backdrop.IsMaterialActive ? Visibility.Collapsed : Visibility.Visible;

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
        var config = _configuration.UI.OnboardingWindow;
        Title = Localization.Loc.Get("AppName");
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(TitleBar);
        this.SetWindowSize(config.DefaultWidth, config.DefaultHeight);
        WindowPlacement.Center(this, config.DefaultWidth, config.DefaultHeight);
        AppWindow.SetIcon(App.Current.Services.GetRequiredService<PathService>().AppIconPath);

        if (AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.PreferredMinimumWidth = (int)config.MinimumWidth;
            presenter.PreferredMinimumHeight = (int)config.MinimumHeight;
            presenter.PreferredMaximumWidth = (int)config.MaximumWidth;
            presenter.PreferredMaximumHeight = (int)config.MaximumHeight;
            presenter.SetBorderAndTitleBar(true, false);
        }
    }

    private void OnCloseClick(object sender, RoutedEventArgs e) => App.Current.Shutdown();

    private void OnMinimizeClick(object sender, RoutedEventArgs e) => this.Minimize();

    private void RenderStep()
    {
        StepIcon.Glyph = ViewModel.Glyph;
        StepTitle.Text = ViewModel.Title;
        StepDescription.Text = ViewModel.Description;
        TitleBackButton.IsEnabled = !ViewModel.IsFirstStep;
        BackButton.IsEnabled = !ViewModel.IsFirstStep;
        NextButtonText.Text = ViewModel.IsLastStep
            ? Localization.Loc.Get("Finish")
            : Localization.Loc.Get("Next");

        // El botón contiene una pila con texto e icono, así que el nombre accesible se fija a mano y
        // se mantiene sincronizado con la etiqueta visible.
        AutomationProperties.SetName(BackButton, Localization.Loc.Get("Previous"));
        AutomationProperties.SetName(NextButton, NextButtonText.Text);

        RenderDots();

        StepSettings.Children.Clear();
        foreach (var item in ViewModel.CurrentItems)
        {
            StepSettings.Children.Add(SettingsControlBuilder.BuildCard(item));
        }
    }

    /// <summary>
    /// Dibuja los puntos de progreso de la barra de titulo: el paso actual se alarga y toma el color
    /// de acento, el resto queda como puntos pequeños y neutros.
    /// </summary>
    private void RenderDots()
    {
        StepDots.Children.Clear();

        var accent = GetAccentColor();

        for (int index = 0; index < ViewModel.StepCount; index++)
        {
            bool active = index == ViewModel.SelectedStepIndex;
            var brush = new Microsoft.UI.Xaml.Media.SolidColorBrush(
                active ? accent : global::Windows.UI.Color.FromArgb(80, 128, 128, 128));

            StepDots.Children.Add(new Border
            {
                Width = active ? 16 : 6,
                Height = 6,
                CornerRadius = new CornerRadius(3),
                Margin = new Thickness(3, 0, 3, 0),
                Background = brush
            });
        }
    }

    /// <summary>
    /// Color de acento de Windows, consultado una sola vez por sesión del asistente. Crear un
    /// <c>UISettings</c> en cada paso era caro y podía fallar en equipos sin servicio de temas; en ese
    /// caso se usa un gris neutro para que los puntos se sigan viendo.
    /// </summary>
    private global::Windows.UI.Color GetAccentColor()
    {
        if (_accentColor is { } cached)
        {
            return cached;
        }

        global::Windows.UI.Color accent;
        try
        {
            accent = new global::Windows.UI.ViewManagement.UISettings()
                .GetColorValue(global::Windows.UI.ViewManagement.UIColorType.Accent);
        }
        catch (Exception)
        {
            accent = global::Windows.UI.Color.FromArgb(255, 128, 128, 128);
        }

        _accentColor = accent;
        return accent;
    }

    private void OnBackClick(object sender, RoutedEventArgs e)
    {        ViewModel.BackCommand.Execute(null);
        RenderStep();
    }

    private void OnNextClick(object sender, RoutedEventArgs e)
    {
        bool wasLast = ViewModel.IsLastStep;
        ViewModel.NextCommand.Execute(null);
        if (!wasLast && !IsDisposed)
        {
            RenderStep();
        }
    }

    private void OnCompleted()
    {
        Completed?.Invoke();
    }
}
