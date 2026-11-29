using Microsoft.Extensions.DependencyInjection;
using Nexum.Models;
using Nexum.Properties;
using Nexum.ViewModels;
using Nexum.Views.Windows;

namespace Nexum.Services;

/// <summary>
/// Construye ventanas de navegación. Centralizar la creación garantiza que todas reciban el mismo
/// modelo de vista configurado y que la aplicación pueda registrar su ciclo de vida.
/// </summary>
public sealed class BrowserWindowFactory
{
    private readonly IServiceProvider _services;
    private readonly AppConfiguration _configuration;

    public BrowserWindowFactory(IServiceProvider services, AppConfiguration configuration)
    {
        _services = services;
        _configuration = configuration;
    }

    public BrowserWindow Create(WebItem? item = null, BrowserWindowKind kind = BrowserWindowKind.MainWindow)
    {
        var viewModel = ActivatorUtilities.CreateInstance<BrowserViewModel>(_services);
        viewModel.Configure(item, kind);

        var window = new BrowserWindow(viewModel, _services);
        App.Current.RegisterWindow(window, kind == BrowserWindowKind.MainWindow);
        return window;
    }
}

/// <summary>
/// Construye la ventana de ajustes. Es única: si ya existe se reutiliza y se trae al frente.
/// </summary>
public sealed class SettingsWindowFactory
{
    private readonly IServiceProvider _services;

    public SettingsWindowFactory(IServiceProvider services)
    {
        _services = services;
    }

    public SettingsWindow Create()
    {
        var viewModel = ActivatorUtilities.CreateInstance<SettingsViewModel>(_services);
        return new SettingsWindow(viewModel, _services);
    }
}

/// <summary>Construye el asistente de primera ejecución.</summary>
public sealed class OnboardingWindowFactory
{
    private readonly IServiceProvider _services;

    public OnboardingWindowFactory(IServiceProvider services)
    {
        _services = services;
    }

    public OnboardingWindow Create()
    {
        var settingsViewModel = ActivatorUtilities.CreateInstance<SettingsViewModel>(_services);
        var viewModel = new OnboardingViewModel(
            _services.GetRequiredService<AppConfiguration>(),
            settingsViewModel,
            _services.GetRequiredService<Settings>());

        return new OnboardingWindow(viewModel, _services);
    }
}
