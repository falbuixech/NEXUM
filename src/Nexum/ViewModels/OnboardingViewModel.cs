using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Nexum.Properties;
using Nexum.Services;

namespace Nexum.ViewModels;

/// <summary>
/// Asistente de primera ejecución. Recorre los pasos declarados en appsettings.json y reutiliza
/// los mismos ajustes que la ventana de configuración, de modo que lo elegido aquí ya queda aplicado.
/// </summary>
public partial class OnboardingViewModel : ObservableObject
{
    private readonly AppConfiguration _configuration;
    private readonly SettingsViewModel _settingsViewModel;
    private readonly Settings _settings;

    public OnboardingViewModel(
        AppConfiguration configuration,
        SettingsViewModel settingsViewModel,
        Settings settings)
    {
        _configuration = configuration;
        _settingsViewModel = settingsViewModel;
        _settings = settings;
        Steps = configuration.Onboarding.Steps;
        LoadStep(0);
    }

    public IReadOnlyList<OnboardingStepConfiguration> Steps { get; }

    public ObservableCollection<SettingItemViewModel> CurrentItems { get; } = [];

    public event Action? Completed;

    [ObservableProperty]
    private int _selectedStepIndex;

    [ObservableProperty]
    private string _title = string.Empty;

    [ObservableProperty]
    private string _description = string.Empty;

    [ObservableProperty]
    private string _glyph = "\uE774";

    [ObservableProperty]
    private bool _isFirstStep;

    [ObservableProperty]
    private bool _isLastStep;

    [ObservableProperty]
    private bool _isWelcomeStep;

    public int StepNumber => SelectedStepIndex + 1;

    public int StepCount => Steps.Count;

    [RelayCommand]
    private void Next()
    {
        if (SelectedStepIndex >= Steps.Count - 1)
        {
            Finish();
            return;
        }

        LoadStep(SelectedStepIndex + 1);
    }

    [RelayCommand]
    private void Back()
    {
        if (SelectedStepIndex == 0)
        {
            return;
        }

        LoadStep(SelectedStepIndex - 1);
    }

    [RelayCommand]
    private void Finish()
    {
        _settings.IsOnboardingCompleted = true;
        Completed?.Invoke();
    }

    private void LoadStep(int index)
    {
        if (Steps.Count == 0)
        {
            IsLastStep = true;
            return;
        }

        SelectedStepIndex = index;
        var step = Steps[index];
        Title = Localization.Loc.Get(step.TitleKey);
        Description = Localization.Loc.Get(step.DescriptionKey);
        Glyph = SettingsViewModel.MapGlyph(step.IconSourceKey);
        IsFirstStep = index == 0;
        IsLastStep = index == Steps.Count - 1;
        IsWelcomeStep = string.Equals(step.Id, "welcome", StringComparison.OrdinalIgnoreCase);

        CurrentItems.Clear();
        var catalog = _settingsViewModel.Categories
            .SelectMany(c => c.Items.Concat(c.Sections.SelectMany(s => s.Items)))
            .ToDictionary(x => x.Id, StringComparer.OrdinalIgnoreCase);

        foreach (var declaration in step.Settings)
        {
            if (catalog.TryGetValue(declaration.Id, out var item))
            {
                CurrentItems.Add(item);
            }
        }

        OnPropertyChanged(nameof(StepNumber));
        OnPropertyChanged(nameof(StepCount));
    }
}
