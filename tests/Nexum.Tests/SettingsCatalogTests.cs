using Nexum.Properties;
using Nexum.Services;
using Nexum.ViewModels;
using Xunit;

namespace Nexum.Tests;

/// <summary>
/// Comprueba que el catálogo declarativo se traduce en ajustes funcionales y que escribir en ellos
/// llega al almacén de preferencias. Es la prueba que protege el contrato entre appsettings.json y
/// la ventana de configuración.
/// </summary>
public sealed class SettingsCatalogTests : IDisposable
{
    private readonly string _root;
    private readonly AppConfiguration _configuration;
    private readonly Settings _settings;
    private readonly SettingsViewModel _viewModel;
    private readonly DatabaseContext _database;

    public SettingsCatalogTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "Nexum-settings-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
        _configuration = AppConfiguration.Load(AppContext.BaseDirectory);
        var paths = new PathService(_configuration, _root);
        _settings = new Settings(_configuration, paths);
        _database = new DatabaseContext(paths);
        _viewModel = new SettingsViewModel(
            _configuration,
            _settings,
            new StartupService(new Nexum.Platform.RegistryStartupRegistrar()),
            new HistoryRepository(_database),
            new PermissionsRepository(_database, _configuration),
            new SnackbarManager(),
            new WindowPresetService(_database));
    }

    [Fact]
    public void EveryDeclaredSetting_IsMappedToAFunctionalControl()
    {
        var items = _viewModel.Categories
            .SelectMany(c => c.Items.Concat(c.Sections.SelectMany(s => s.Items)))
            .Where(item => item.Id != "about.productInfo")
            .ToList();

        Assert.All(items, item => Assert.NotEqual(SettingKind.Info, item.Kind));
        Assert.NotEmpty(items);
    }

    [Fact]
    public void TogglingAnOption_WritesThroughToSettings()
    {
        var item = Find("general.collapseToolbar");
        Assert.Equal(_settings.CollapseToolbar, item.IsOn);

        item.IsOn = !item.IsOn;

        Assert.Equal(item.IsOn, _settings.CollapseToolbar);

        // Las preferencias se vuelcan con retardo; se fuerza el guardado antes de releer el fichero.
        _settings.Flush();

        var reloaded = new Settings(_configuration, new PathService(_configuration, _root));
        Assert.Equal(item.IsOn, reloaded.CollapseToolbar);
    }

    [Fact]
    public void ChoosingATemporaryTheme_WritesThroughToSettings()
    {
        var item = Find("general.appTheme");
        Assert.Equal(SettingKind.Choice, item.Kind);

        item.SelectedOption = item.Options.First(option => option.Value == "dark");

        Assert.True(_settings.IsDarkTheme);
        item.SelectedOption = item.Options.First(option => option.Value == "light");
        Assert.False(_settings.IsDarkTheme);
    }

    [Fact]
    public void RememberPasswords_WritesThroughToSettings()
    {
        var item = Find("privacy.passwords.remember");
        Assert.False(item.IsOn);

        item.IsOn = true;

        Assert.True(_settings.RememberPasswords);

        _settings.Flush();

        Assert.True(new Settings(_configuration, new PathService(_configuration, _root)).RememberPasswords);
    }

    [Fact]
    public void BackdropChoice_WritesThroughToSettings()
    {
        var item = Find("general.backdrop");
        Assert.Equal(SettingKind.Choice, item.Kind);

        item.SelectedOption = item.Options.First(option => option.Value == "micaalt");

        Assert.Equal("micaalt", _settings.Backdrop);
    }

    [Fact]
    public void HotCornerSettings_AreExposedAsFunctionalControls()
    {
        Assert.Equal(SettingKind.Toggle, Find("general.hotCornerEnabled").Kind);
        Assert.Equal(SettingKind.Choice, Find("general.hotCorner").Kind);
        Assert.Equal(SettingKind.Choice, Find("general.hotCornerTarget").Kind);

        var corner = Find("general.hotCorner");
        corner.SelectedOption = corner.Options.First(option => option.Value == "topright");
        Assert.Equal("topright", _settings.HotCorner);
    }

    private SettingItemViewModel Find(string id)
    {
        return _viewModel.Categories
            .SelectMany(c => c.Items.Concat(c.Sections.SelectMany(s => s.Items)))
            .First(item => item.Id == id);
    }

    public void Dispose()
    {
        _database.Dispose();
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
            // La limpieza de pruebas no debe hacer fallar la suite.
        }
    }
}
