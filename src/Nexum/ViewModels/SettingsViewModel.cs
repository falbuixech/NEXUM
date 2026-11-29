using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Nexum.Helpers;
using Nexum.Models;
using Nexum.Properties;
using Nexum.Services;

namespace Nexum.ViewModels;

/// <summary>Tipo de control que representa un ajuste en la interfaz.</summary>
public enum SettingKind
{
    Toggle = 0,
    Choice = 1,
    Text = 2,
    Number = 3,
    Action = 4,
    Info = 5
}

public sealed class ChoiceOption
{
    public ChoiceOption(string label, string value)
    {
        Label = label;
        Value = value;
    }

    public string Label { get; }

    public string Value { get; }

    public override string ToString() => Label;
}

/// <summary>
/// Un ajuste concreto. Lee su valor de <see cref="Settings"/> al construirse y lo escribe cuando
/// el usuario interactúa, sin necesidad de una clase por ajuste.
/// </summary>
public partial class SettingItemViewModel : ObservableObject
{
    private readonly Action<bool>? _applyToggle;
    private readonly Func<bool, Task<bool>>? _applyToggleAsync;
    private readonly Action<string>? _applyText;
    private readonly Action<int>? _applyNumber;
    private readonly Func<Task>? _action;
    private bool _initializing;
    private bool _suppressApply;

    public SettingItemViewModel(
        string id,
        string title,
        string description,
        string glyph,
        SettingKind kind,
        bool initialToggle = false,
        string initialText = "",
        int initialNumber = 0,
        IReadOnlyList<ChoiceOption>? options = null,
        string initialChoice = "",
        Action<bool>? applyToggle = null,
        Func<bool, Task<bool>>? applyToggleAsync = null,
        Action<string>? applyText = null,
        Action<int>? applyNumber = null,
        Func<Task>? action = null,
        string actionText = "",
        double minimum = 10,
        double maximum = 60,
        double step = 10)
    {
        Id = id;
        Title = title;
        Description = description;
        Glyph = glyph;
        Kind = kind;
        Options = options ?? [];
        ActionText = string.IsNullOrWhiteSpace(actionText) ? Localization.Loc.Get("Open") : actionText;
        Minimum = minimum;
        Maximum = maximum;
        Step = step;
        _applyToggle = applyToggle;
        _applyToggleAsync = applyToggleAsync;
        _applyText = applyText;
        _applyNumber = applyNumber;
        _action = action;

        _initializing = true;
        _isOn = initialToggle;
        _text = initialText;
        _number = initialNumber;
        _selectedOption = Options.FirstOrDefault(o => o.Value == initialChoice) ?? Options.FirstOrDefault();
        _initializing = false;
    }

    public string Id { get; }

    public string Title { get; }

    public string Description { get; }

    public string Glyph { get; }

    public SettingKind Kind { get; }

    public IReadOnlyList<ChoiceOption> Options { get; }

    /// <summary>Etiqueta del botón cuando el ajuste es una acción.</summary>
    public string ActionText { get; }

    /// <summary>Valor mínimo del ajuste numérico. Cada ajuste declara el suyo: no todos van de 10 a 60.</summary>
    public double Minimum { get; }

    /// <summary>Valor máximo del ajuste numérico.</summary>
    public double Maximum { get; }

    /// <summary>Incremento de los botones del ajuste numérico.</summary>
    public double Step { get; }

    public bool IsToggle => Kind == SettingKind.Toggle;

    public bool IsChoice => Kind == SettingKind.Choice;

    public bool IsText => Kind == SettingKind.Text;

    public bool IsNumber => Kind == SettingKind.Number;

    public bool IsAction => Kind == SettingKind.Action;

    public bool IsInfo => Kind == SettingKind.Info;

    [ObservableProperty]
    private bool _isOn;

    [ObservableProperty]
    private string _text = string.Empty;

    [ObservableProperty]
    private int _number;

    [ObservableProperty]
    private ChoiceOption? _selectedOption;

    partial void OnIsOnChanged(bool value)
    {
        if (_initializing || _suppressApply)
        {
            return;
        }

        // Los ajustes que dependen del sistema se aplican de forma asíncrona y pueden rechazarse; en
        // ese caso el interruptor vuelve solo a su estado anterior.
        if (_applyToggleAsync is not null)
        {
            _ = ApplyToggleAsync(value);
            return;
        }

        _applyToggle?.Invoke(value);
    }

    /// <summary>
    /// Cambia el estado del interruptor sin ejecutar la acción que lo escribe. Se usa al revertir un
    /// ajuste que el sistema ha rechazado y al refrescar un valor leído del sistema.
    /// </summary>
    public void SetToggleSilently(bool value)
    {
        if (IsOn == value)
        {
            return;
        }

        _suppressApply = true;
        try
        {
            IsOn = value;
        }
        finally
        {
            _suppressApply = false;
        }
    }

    private async Task ApplyToggleAsync(bool value)
    {
        bool applied;
        try
        {
            applied = await _applyToggleAsync!(value);
        }
        catch (Exception)
        {
            applied = false;
        }

        if (!applied)
        {
            SetToggleSilently(!value);
        }
    }

    partial void OnTextChanged(string value)
    {
        if (!_initializing)
        {
            _applyText?.Invoke(value);
        }
    }

    partial void OnNumberChanged(int value)
    {
        if (!_initializing)
        {
            _applyNumber?.Invoke(value);
        }
    }

    partial void OnSelectedOptionChanged(ChoiceOption? value)
    {
        if (!_initializing && value is not null)
        {
            _applyText?.Invoke(value.Value);
        }
    }

    [RelayCommand]
    private async Task ExecuteAsync()
    {
        if (_action is not null)
        {
            await _action();
        }
    }
}

/// <summary>Sección de ajustes dentro de una categoría (por ejemplo, «Segundo plano»).</summary>
public sealed class SettingsSectionViewModel
{
    public SettingsSectionViewModel(string titleKey)
    {
        Title = Localization.Loc.Get(titleKey);
    }

    public string Title { get; }

    public ObservableCollection<SettingItemViewModel> Items { get; } = [];
}

/// <summary>Categoría de ajustes con sus secciones y sus ajustes sueltos.</summary>
public sealed class SettingsCategoryViewModel
{
    public SettingsCategoryViewModel(string id, string titleKey, string descriptionKey, string glyph)
    {
        Id = id;
        Title = Localization.Loc.Get(titleKey);
        Description = Localization.Loc.Get(descriptionKey);
        Glyph = glyph;
    }

    public string Id { get; }

    public string Title { get; }

    public string Description { get; }

    public string Glyph { get; }

    public ObservableCollection<SettingItemViewModel> Items { get; } = [];

    public ObservableCollection<SettingsSectionViewModel> Sections { get; } = [];

    public override string ToString() => Title;
}

/// <summary>
/// Modelo de vista de la ventana de ajustes. Construye el catálogo a partir de appsettings.json
/// y resuelve cada identificador contra su almacén correspondiente.
/// </summary>
public partial class SettingsViewModel : ObservableObject
{
    private readonly AppConfiguration _configuration;
    private readonly Settings _settings;
    private readonly StartupService _startup;
    private readonly HistoryRepository _history;
    private readonly PermissionsRepository _permissions;
    private readonly SnackbarManager _snackbars;
    private readonly WindowPresetService _presets;

    public SettingsViewModel(
        AppConfiguration configuration,
        Settings settings,
        StartupService startup,
        HistoryRepository history,
        PermissionsRepository permissions,
        SnackbarManager snackbars,
        WindowPresetService presets)
    {
        _configuration = configuration;
        _settings = settings;
        _startup = startup;
        _history = history;
        _permissions = permissions;
        _snackbars = snackbars;
        _presets = presets;
        Build();
        SelectedCategory = Categories.FirstOrDefault();
    }

    /// <summary>Solicita a la ventana que abra el gestor de presets, que necesita su XamlRoot.</summary>
    public event Action? ManagePresetsRequested;

    public ObservableCollection<SettingsCategoryViewModel> Categories { get; } = [];

    public ObservableCollection<SettingItemViewModel> SearchResults { get; } = [];

    [ObservableProperty]
    private SettingsCategoryViewModel? _selectedCategory;

    [ObservableProperty]
    private string _searchText = string.Empty;

    [ObservableProperty]
    private bool _isSearching;

    [ObservableProperty]
    private bool _hasSearchResults;

    partial void OnSearchTextChanged(string value)
    {
        ApplyFilter(value);
    }

    /// <summary>Reconstruye el catálogo tras cambiar los presets desde su gestor.</summary>
    public void Reload()
    {
        string? selectedId = SelectedCategory?.Id;
        Categories.Clear();
        Build();
        SelectedCategory = Categories.FirstOrDefault(c => c.Id == selectedId) ?? Categories.FirstOrDefault();
        ApplyFilter(SearchText);
    }

    private void ApplyFilter(string value)
    {
        IsSearching = !string.IsNullOrWhiteSpace(value);
        SearchResults.Clear();
        if (!IsSearching)
        {
            HasSearchResults = false;
            return;
        }

        foreach (var item in EnumerateItems())
        {
            if (item.Title.Contains(value, StringComparison.CurrentCultureIgnoreCase) ||
                item.Description.Contains(value, StringComparison.CurrentCultureIgnoreCase))
            {
                SearchResults.Add(item);
            }
        }

        HasSearchResults = SearchResults.Count > 0;
    }

    private IEnumerable<SettingItemViewModel> EnumerateItems()
    {
        foreach (var category in Categories)
        {
            foreach (var item in category.Items)
            {
                yield return item;
            }

            foreach (var section in category.Sections)
            {
                foreach (var item in section.Items)
                {
                    yield return item;
                }
            }
        }
    }

    private void Build()
    {
        foreach (var category in _configuration.Settings.Categories)
        {
            var viewModel = new SettingsCategoryViewModel(
                category.Id,
                category.TitleKey,
                category.DescriptionKey,
                MapGlyph(category.IconSourceKey));

            foreach (var declaration in category.Settings)
            {
                if (CreateSetting(declaration) is { } item)
                {
                    viewModel.Items.Add(item);
                }
            }

            foreach (var section in category.Sections)
            {
                var sectionViewModel = new SettingsSectionViewModel(section.TitleKey);
                foreach (var declaration in section.Settings)
                {
                    if (CreateSetting(declaration) is { } item)
                    {
                        sectionViewModel.Items.Add(item);
                    }
                }

                if (sectionViewModel.Items.Count > 0)
                {
                    viewModel.Sections.Add(sectionViewModel);
                }
            }

            if (viewModel.Items.Count > 0 || viewModel.Sections.Count > 0)
            {
                Categories.Add(viewModel);
            }
        }
    }

    private SettingItemViewModel? CreateSetting(SettingDeclaration declaration)
    {
        string glyph = MapGlyph(declaration.IconSourceKey);
        string title = Localization.Loc.Get(declaration.TitleKey);
        string description = Localization.Loc.Get(declaration.DescriptionKey);

        switch (declaration.Id)
        {
            case "general.appTheme":
                return new SettingItemViewModel(
                    declaration.Id, title, description, glyph, SettingKind.Choice,
                    options:
                    [
                        new ChoiceOption(Localization.Loc.Get("ThemeLight"), "light"),
                        new ChoiceOption(Localization.Loc.Get("ThemeDark"), "dark")
                    ],
                    initialChoice: _settings.IsDarkTheme ? "dark" : "light",
                    applyText: value => _settings.IsDarkTheme = value == "dark");

            case "general.useSystemTheme":
                return new SettingItemViewModel(
                    declaration.Id, title, description, glyph, SettingKind.Toggle,
                    initialToggle: _settings.UseSystemTheme,
                    applyToggle: value => _settings.UseSystemTheme = value);

            case "general.language":
                return new SettingItemViewModel(
                    declaration.Id, title, description, glyph, SettingKind.Choice,
                    options:
                    [
                        new ChoiceOption("Español", "es-ES"),
                        new ChoiceOption("English", "en-US")
                    ],
                    initialChoice: ResolveLanguage(_settings.SelectedUICulture),
                    applyText: value =>
                    {
                        _settings.SelectedUICulture = value;
                        _snackbars.Show(Localization.Loc.Get("RestartRequired"));
                    });

            case "general.launchOnStartup":
                return BuildStartupSetting(declaration, title, description, glyph);

            case "general.collapseToolbar":
                return new SettingItemViewModel(
                    declaration.Id, title, description, glyph, SettingKind.Toggle,
                    initialToggle: _settings.CollapseToolbar,
                    applyToggle: value => _settings.CollapseToolbar = value);

            case "general.pullToRefresh":
                return new SettingItemViewModel(
                    declaration.Id, title, description, glyph, SettingKind.Toggle,
                    initialToggle: _settings.PullToRefreshEnabled,
                    applyToggle: value => _settings.PullToRefreshEnabled = value);

            case "general.showMainWindowOnStart":
                return new SettingItemViewModel(
                    declaration.Id, title, description, glyph, SettingKind.Toggle,
                    initialToggle: _settings.ShowMainWindowOnStart,
                    applyToggle: value => _settings.ShowMainWindowOnStart = value);

            case "general.openExternalLinksIn":
                return new SettingItemViewModel(
                    declaration.Id, title, description, glyph, SettingKind.Choice,
                    options:
                    [
                        new ChoiceOption(Localization.Loc.Get("OpenLinksInApp"), "app"),
                        new ChoiceOption(Localization.Loc.Get("OpenLinksInBrowser"), "browser")
                    ],
                    initialChoice: _settings.OpenExternalLinksInApp ? "app" : "browser",
                    applyText: value => _settings.OpenExternalLinksInApp = value == "app");

            case "general.traySettings":
                return new SettingItemViewModel(
                    declaration.Id, title, description, glyph, SettingKind.Toggle,
                    initialToggle: _settings.ShowMainWindowIconInSystemTray,
                    applyToggle: value =>
                    {
                        _settings.ShowMainWindowIconInSystemTray = value;
                        App.Current.RefreshTrayIcon();
                    });

            case "general.startPage":
                return new SettingItemViewModel(
                    declaration.Id, title, description, glyph, SettingKind.Text,
                    initialText: _settings.StartPageUrl,
                    applyText: value => _settings.StartPageUrl = string.IsNullOrWhiteSpace(value) ? "about:blank" : value.Trim());

            case "general.maxHistoryItemsCount":
                return new SettingItemViewModel(
                    declaration.Id, title, description, glyph, SettingKind.Number,
                    initialNumber: _settings.MaxHistoryItemsOnHomePage,
                    applyNumber: value => _settings.MaxHistoryItemsOnHomePage = Math.Clamp(value, 10, 60));

            case "general.showGreeting":
                return new SettingItemViewModel(
                    declaration.Id, title, description, glyph, SettingKind.Toggle,
                    initialToggle: _settings.ShowGreeting,
                    applyToggle: value => _settings.ShowGreeting = value);

            case "general.showRecentSites":
                return new SettingItemViewModel(
                    declaration.Id, title, description, glyph, SettingKind.Toggle,
                    initialToggle: _settings.ShowRecentWebSites,
                    applyToggle: value => _settings.ShowRecentWebSites = value);

            case "general.runInBackground":
                return new SettingItemViewModel(
                    declaration.Id, title, description, glyph, SettingKind.Toggle,
                    initialToggle: _settings.RunInBackground,
                    applyToggle: value => _settings.RunInBackground = value);

            case "general.keepWindowsOpen":
                return new SettingItemViewModel(
                    declaration.Id, title, description, glyph, SettingKind.Toggle,
                    initialToggle: _settings.KeepWindowsOpen,
                    applyToggle: value => _settings.KeepWindowsOpen = value);

            case "general.rememberWindowsSize":
                return new SettingItemViewModel(
                    declaration.Id, title, description, glyph, SettingKind.Toggle,
                    initialToggle: _settings.RememberWindowsSize,
                    applyToggle: value => _settings.RememberWindowsSize = value);

            case "general.backdrop":
                return new SettingItemViewModel(
                    declaration.Id, title, description, glyph, SettingKind.Choice,
                    options:
                    [
                        new ChoiceOption(Localization.Loc.Get("BackdropSolid"), "solid"),
                        new ChoiceOption(Localization.Loc.Get("BackdropMica"), "mica"),
                        new ChoiceOption(Localization.Loc.Get("BackdropMicaAlt"), "micaalt")
                    ],
                    initialChoice: _settings.Backdrop,
                    applyText: value => _settings.Backdrop = value);

            case "general.hotCornerEnabled":
                return new SettingItemViewModel(
                    declaration.Id, title, description, glyph, SettingKind.Toggle,
                    initialToggle: _settings.HotCornersEnabled,
                    applyToggle: value => _settings.HotCornersEnabled = value);

            case "general.hotCorner":
                return new SettingItemViewModel(
                    declaration.Id, title, description, glyph, SettingKind.Choice,
                    options:
                    [
                        new ChoiceOption(Localization.Loc.Get("HotCornerNone"), "none"),
                        new ChoiceOption(Localization.Loc.Get("HotCornerTopLeft"), "topleft"),
                        new ChoiceOption(Localization.Loc.Get("HotCornerTopRight"), "topright"),
                        new ChoiceOption(Localization.Loc.Get("HotCornerBottomLeft"), "bottomleft"),
                        new ChoiceOption(Localization.Loc.Get("HotCornerBottomRight"), "bottomright")
                    ],
                    initialChoice: _settings.HotCorner,
                    applyText: value => _settings.HotCorner = value);

            case "general.hotCornerTarget":
                return new SettingItemViewModel(
                    declaration.Id, title, description, glyph, SettingKind.Choice,
                    options:
                    [
                        new ChoiceOption(Localization.Loc.Get("HotCornerTargetMain"), "main"),
                        new ChoiceOption(Localization.Loc.Get("HotCornerTargetActive"), "active")
                    ],
                    initialChoice: _settings.HotCornerTarget,
                    applyText: value => _settings.HotCornerTarget = value);

            case "general.windowPresetDefault":
                var presetOptions = new List<ChoiceOption>
                {
                    new(Localization.Loc.Get("PresetNone"), string.Empty)
                };
                presetOptions.AddRange(_presets.GetAll().Select(p => new ChoiceOption(p.Name, p.Id.ToString())));
                return new SettingItemViewModel(
                    declaration.Id, title, description, glyph, SettingKind.Choice,
                    options: presetOptions,
                    initialChoice: _settings.DefaultWindowPresetId,
                    applyText: value => _settings.DefaultWindowPresetId = value);

            case "general.windowPresets.manage":
                return new SettingItemViewModel(
                    declaration.Id, title, description, glyph, SettingKind.Action,
                    action: () =>
                    {
                        ManagePresetsRequested?.Invoke();
                        return Task.CompletedTask;
                    },
                    actionText: Localization.Loc.Get("Manage"));

            case "privacy.passwords.remember":
                return new SettingItemViewModel(
                    declaration.Id, title, description, glyph, SettingKind.Toggle,
                    initialToggle: _settings.RememberPasswords,
                    applyToggle: value => _settings.RememberPasswords = value);

            case "search.searchEngine":
                var options = _configuration.WebSearch.SearchQueryEndpoints
                    .Select(x => new ChoiceOption(x.DisplayName, x.Endpoint))
                    .ToList();
                return new SettingItemViewModel(
                    declaration.Id, title, description, glyph, SettingKind.Choice,
                    options: options,
                    initialChoice: _settings.SearchQueryEndpoint,
                    applyText: value => _settings.SearchQueryEndpoint = value);

            case "privacy.data.saveHistory":
                return new SettingItemViewModel(
                    declaration.Id, title, description, glyph, SettingKind.Toggle,
                    initialToggle: _settings.SaveHistory,
                    applyToggle: value => _settings.SaveHistory = value);

            case "privacy.data.clearData":
                return new SettingItemViewModel(
                    declaration.Id, title, description, glyph, SettingKind.Action,
                    action: ClearDataAsync,
                    actionText: Localization.Loc.Get("Clear"));

            case "downloads.notifications.notifyOnDownloadComplete":
                return new SettingItemViewModel(
                    declaration.Id, title, description, glyph, SettingKind.Toggle,
                    initialToggle: _settings.NotifyOnDownloadCompleted,
                    applyToggle: value => _settings.NotifyOnDownloadCompleted = value);

            case "downloads.downloadsLocation.askWhereToSave":
                return new SettingItemViewModel(
                    declaration.Id, title, description, glyph, SettingKind.Toggle,
                    initialToggle: _settings.AskWhereToSaveFile,
                    applyToggle: value => _settings.AskWhereToSaveFile = value);

            case "notifications.general.appNotifications":
                return new SettingItemViewModel(
                    declaration.Id, title, description, glyph, SettingKind.Toggle,
                    initialToggle: _settings.IsAppNotificationsEnabled,
                    applyToggle: value => _settings.IsAppNotificationsEnabled = value);

            case "notifications.websites.allowWebNotifications":
                return new SettingItemViewModel(
                    declaration.Id, title, description, glyph, SettingKind.Toggle,
                    initialToggle: _settings.AllowWebsiteNotifications,
                    applyToggle: value => _settings.AllowWebsiteNotifications = value);

            case "about.productInfo":
                return new SettingItemViewModel(
                    declaration.Id,
                    Localization.Loc.Format("VersionTitleKey", string.Empty).Trim(),
                    $"{Localization.Loc.Get("AppName")} {typeof(SettingsViewModel).Assembly.GetName().Version?.ToString(3) ?? "1.0.0"}",
                    glyph,
                    SettingKind.Info);

            default:
                // Los ajustes sin implementación específica se muestran como informativos para
                // que el catálogo nunca quede incompleto sin explicación.
                return new SettingItemViewModel(declaration.Id, title, description, glyph, SettingKind.Info);
        }
    }

    /// <summary>
    /// Construye el ajuste de arranque con Windows. Se aplica de forma asíncrona porque en el canal
    /// empaquetado la petición la resuelve Windows y puede rechazarse; si eso ocurre, el interruptor
    /// vuelve a su estado anterior y se avisa, en lugar de mostrar un valor que no existe.
    /// </summary>
    private SettingItemViewModel BuildStartupSetting(
        SettingDeclaration declaration,
        string title,
        string description,
        string glyph)
    {
        // El refresco del estado real llega después de crear la tarjeta: si el usuario ya ha tocado el
        // interruptor, su decisión manda y no se sobrescribe.
        bool userTouched = false;

        var item = new SettingItemViewModel(
            declaration.Id,
            title,
            description,
            glyph,
            SettingKind.Toggle,
            initialToggle: _startup.IsEnabled(),
            applyToggleAsync: async value =>
            {
                userTouched = true;
                bool applied = await _startup.SetEnabledAsync(value);
                if (!applied)
                {
                    _snackbars.Show(Localization.Loc.Get("StartupChangeFailed"), SnackbarSeverity.Warning);
                }

                return applied;
            });

        _ = RefreshStartupStateAsync(item, () => userTouched);
        return item;
    }

    /// <summary>
    /// Consulta al sistema el estado real del arranque automático y ajusta el interruptor sin volver a
    /// escribir el ajuste. Evita enseñar «desactivado» cuando la tarea de inicio sí está activa.
    /// </summary>
    private async Task RefreshStartupStateAsync(SettingItemViewModel item, Func<bool> userTouched)
    {
        try
        {
            bool actual = await _startup.IsEnabledAsync();
            if (!userTouched())
            {
                item.SetToggleSilently(actual);
            }
        }
        catch (Exception)
        {
            // Si la consulta falla se conserva el valor cacheado; no hay nada que corregir.
        }
    }

    private async Task ClearDataAsync()
    {
        _history.Clear();
        _permissions.ClearAll();
        _snackbars.Show(Localization.Loc.Get("ClearDataSettingTitle"), SnackbarSeverity.Success);
        await Task.CompletedTask;
    }

    private static string ResolveLanguage(string selected)
    {
        if (!string.IsNullOrWhiteSpace(selected))
        {
            return selected;
        }

        return Localization.LocalizationService.Instance.CultureName;
    }

    /// <summary>
    /// Traduce el nombre simbólico del icono del catálogo a un glifo de Segoe Fluent Icons.
    /// Mantener el nombre en la configuración permite cambiar el icono sin tocar código.
    /// </summary>
    public static string MapGlyph(string iconKey) => iconKey switch
    {
        "General" => "\uE713",
        "Theme" => "\uE790",
        "Language" => "\uE8C1",
        "LaunchOnStartup" => "\uE7E8",
        "AutoHideToolbar" => "\uE8A5",
        "PullToRefresh" => "\uE72C",
        "Window" => "\uE8A7",
        "Open" => "\uE8E5",
        "Tray" => "\uE8B7",
        "Home" => "\uE80F",
        "History" => "\uE81C",
        "Background" => "\uE8D8",
        "RunInBackground" => "\uE7F4",
        "KeepWindowsOpen" => "\uE8A7",
        "RememberWindowsSize" => "\uE740",
        "Search" => "\uE721",
        "Shield" => "\uE83D",
        "ClearData" => "\uE74D",
        "Downloads" => "\uE896",
        "Notifications" => "\uEA8F",
        "WebNotifications" => "\uE8BD",
        "AskWhereToSave" => "\uE8B7",
        "App" => "\uE8B9",
        "HotCorner" => "\uE7C4",
        "Password" => "\uE192",
        "Globe" => "\uE774",
        "Checkmark" => "\uE73E",
        "Appearance" => "\uE790",
        _ => "\uE713"
    };
}
