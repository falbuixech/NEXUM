using Nexum.Helpers;
using Nexum.Properties;
using Nexum.Services;
using Nexum.ViewModels;
using Xunit;

namespace Nexum.Tests;

/// <summary>
/// Pruebas de las reglas que se corrigieron tras la revisión: política de enlaces externos,
/// tiempo relativo, escalonado de ventanas, búsquedas sin distinguir mayúsculas y límites de los
/// presets. Son funciones puras o servicios con base de datos temporal, sin ventanas ni interfaz.
/// </summary>
public sealed class ExternalLinkPolicyTests
{
    [Theory]
    [InlineData("https://example.com", true)]
    [InlineData("http://example.com/path?q=1", true)]
    [InlineData("file:///C:/Windows/System32/cmd.exe", false)]
    [InlineData("ms-settings:privacy", false)]
    [InlineData("javascript:alert(1)", false)]
    [InlineData("Nexum://settings", false)]
    [InlineData("/relativa", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsAllowed_OnlyAcceptsWebSchemes(string? uri, bool expected)
    {
        Assert.Equal(expected, ExternalLinkPolicy.IsAllowed(uri));
    }
}

public sealed class RelativeTimeTests
{
    [Fact]
    public void Format_UsesTheExpectedKeyForEachInterval()
    {
        Assert.Equal("RelativeNow", RelativeTime.Format(DateTime.Now.AddSeconds(-10)));
        Assert.Equal("RelativeMinutes", RelativeTime.Format(DateTime.Now.AddMinutes(-5)));
        Assert.Equal("RelativeHours", RelativeTime.Format(DateTime.Now.AddHours(-3)));
        Assert.Equal("RelativeDays", RelativeTime.Format(DateTime.Now.AddDays(-3).AddHours(-1)));
    }

    [Fact]
    public void Format_UsesSingularKeyForOneMonth()
    {
        Assert.Equal("RelativeMonthOne", RelativeTime.Format(DateTime.Now.AddDays(-40)));
    }

    [Fact]
    public void Format_UsesAbsoluteDateBeyondAYear()
    {
        DateTime old = DateTime.Now.AddDays(-400);
        Assert.Equal(old.ToString("dd/MM/yyyy"), RelativeTime.Format(old));
    }

    [Fact]
    public void Format_NeverReturnsANegativeInterval()
    {
        Assert.Equal("RelativeNow", RelativeTime.Format(DateTime.Now.AddMinutes(5)));
    }
}

public sealed class CascadePlacementTests
{
    private static readonly Windows.Graphics.RectInt32 Area = new(0, 0, 1920, 1040);

    [Fact]
    public void ResolveCascadeOrigin_StartsAtTheMargin()
    {
        var (x, y) = WindowPlacement.ResolveCascadeOrigin(Area, 340, 560, index: 0, step: 28, margin: 12);

        Assert.Equal(12, x);
        Assert.Equal(12, y);
    }

    [Fact]
    public void ResolveCascadeOrigin_StepsDownAndRight()
    {
        var (x, y) = WindowPlacement.ResolveCascadeOrigin(Area, 340, 560, index: 2, step: 28, margin: 12);

        Assert.Equal(68, x);
        Assert.Equal(68, y);
    }

    [Fact]
    public void ResolveCascadeOrigin_RestartsTheCycleWhenThereIsNoRoomForAnotherStep()
    {
        // Con 1920 x 1040 caben 16 escalones verticales, así que la ventana 17 vuelve al origen.
        var (x, y) = WindowPlacement.ResolveCascadeOrigin(Area, 340, 560, index: 17, step: 28, margin: 12);

        Assert.Equal(12, x);
        Assert.Equal(12, y);
    }

    [Fact]
    public void ResolveCascadeOrigin_KeepsTheWindowInsideTheWorkArea()
    {
        var area = new Windows.Graphics.RectInt32(100, 50, 400, 300);
        var (x, y) = WindowPlacement.ResolveCascadeOrigin(area, width: 500, height: 400, index: 3, step: 28, margin: 12);

        Assert.Equal(112, x);
        Assert.Equal(62, y);
    }
}

public sealed class CaseInsensitiveSearchTests : IDisposable
{
    private readonly string _root;
    private readonly AppConfiguration _configuration;
    private readonly DatabaseContext _database;

    public CaseInsensitiveSearchTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "Nexum-search-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
        _configuration = AppConfiguration.Load(AppContext.BaseDirectory);
        _database = new DatabaseContext(new PathService(_configuration, _root));
    }

    [Fact]
    public void BookmarkSearch_IgnoresCapitalisation()
    {
        var bookmarks = new BookmarksRepository(_database);
        bookmarks.Add("YouTube", "https://www.youtube.com");

        var results = bookmarks.Search("youtube", max: 10);

        Assert.Single(results);
        Assert.Equal("YouTube", results[0].Title);
    }

    [Fact]
    public void HistorySearch_IgnoresCapitalisation()
    {
        var history = new HistoryRepository(_database);
        history.Add("GitHub", "https://github.com");

        var results = history.Search("github", max: 10);

        Assert.Single(results);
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

public sealed class PresetLimitsTests : IDisposable
{
    private readonly string _root;
    private readonly AppConfiguration _configuration;
    private readonly DatabaseContext _database;

    public PresetLimitsTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "Nexum-limits-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
        _configuration = AppConfiguration.Load(AppContext.BaseDirectory);
        _database = new DatabaseContext(new PathService(_configuration, _root));
    }

    [Fact]
    public void BuiltInPresets_RespectTheConfiguredMinimums()
    {
        var service = new WindowPresetService(_database, _configuration);
        var compacto = service.GetAll().First(p => p.Name == "Compacto");

        Assert.True(compacto.Width >= _configuration.BrowserWindow.MinimumWidth);
        Assert.True(compacto.Height >= _configuration.BrowserWindow.MinimumHeight);
    }

    [Fact]
    public void LegacyBuiltInPresets_AreCorrectedOnStartup()
    {
        var legacy = new Nexum.Models.WindowPreset
        {
            Id = Guid.NewGuid(),
            Name = "Compacto",
            Width = 338,
            Height = 300,
            IsBuiltIn = true,
            SortIndex = 1
        };

        _database.WindowPresets.Insert(legacy);

        var service = new WindowPresetService(_database, _configuration);
        var corrected = service.GetAll().First(p => p.Name == "Compacto");

        Assert.Equal(_configuration.BrowserWindow.MinimumHeight, corrected.Height, 0);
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

public sealed class HomeCompositionTests : IDisposable{
    private readonly string _root;
    private readonly AppConfiguration _configuration;
    private readonly DatabaseContext _database;
    private readonly Settings _settings;

    public HomeCompositionTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "Nexum-home-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
        _configuration = AppConfiguration.Load(AppContext.BaseDirectory);
        var paths = new PathService(_configuration, _root);
        _database = new DatabaseContext(paths);
        _settings = new Settings(_configuration, paths);
    }

    [Fact]
    public void Load_UsesTheConfiguredNumberOfRecentSites()
    {
        var history = new HistoryRepository(_database);
        for (int index = 0; index < 12; index++)
        {
            history.Add($"Sitio {index}", $"https://sitio{index}.example.com");
        }

        _settings.MaxHistoryItemsOnHomePage = 11;

        var viewModel = CreateViewModel();

        Assert.Equal(11, viewModel.RecentItems.Count);
    }

    [Fact]
    public void Load_FillsTheTileGridWithBookmarksFirstAndWithoutDuplicates()
    {
        var bookmarks = new BookmarksRepository(_database);
        bookmarks.Add("Uno", "https://uno.example.com");
        bookmarks.Add("Dos", "https://dos.example.com");

        var history = new HistoryRepository(_database);
        history.Add("Uno", "https://uno.example.com");
        history.Add("Tres", "https://tres.example.com");
        history.Add("Cuatro", "https://cuatro.example.com");

        var viewModel = CreateViewModel();

        Assert.Equal("https://uno.example.com", viewModel.TileItems[0].Url);
        Assert.Equal("https://dos.example.com", viewModel.TileItems[1].Url);
        Assert.Equal(4, viewModel.TileItems.Count);
        Assert.Equal(
            viewModel.TileItems.Count,
            viewModel.TileItems.Select(item => item.Url).Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    private HomeViewModel CreateViewModel()
    {
        var viewModel = new HomeViewModel(
            _settings,
            new HistoryRepository(_database),
            new BookmarksRepository(_database),
            new FaviconService(new PathService(_configuration, _root), _configuration, new HttpClient()),
            new GreetingsService(_configuration));

        viewModel.Load();
        return viewModel;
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

public sealed class FaviconCacheTests : IDisposable
{
    private static readonly byte[] PngBytes = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D];
    private static readonly byte[] IcoBytes = [0x00, 0x00, 0x01, 0x00, 0x01, 0x00, 0x10, 0x10, 0x00, 0x00];

    private readonly string _root;
    private readonly AppConfiguration _configuration;
    private readonly PathService _paths;
    private readonly FaviconService _favicons;

    public FaviconCacheTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "Nexum-favicon-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
        _configuration = AppConfiguration.Load(AppContext.BaseDirectory);
        _paths = new PathService(_configuration, _root);
        _favicons = new FaviconService(_paths, _configuration, new HttpClient());
    }

    [Fact]
    public async Task SaveAsync_StoresAValidPng()
    {
        string path = await _favicons.SaveAsync("https://example.com/page", PngBytes);

        Assert.EndsWith(".png", path, StringComparison.OrdinalIgnoreCase);
        Assert.True(File.Exists(path));
        Assert.Equal(path, _favicons.GetCachedPath("https://example.com/otra"));
    }

    [Fact]
    public async Task SaveAsync_RejectsContentThatIsNotAnImage()
    {
        byte[] html = [0x3C, 0x68, 0x74, 0x6D, 0x6C, 0x3E];

        Assert.Equal(string.Empty, await _favicons.SaveAsync("https://example.org", html));
        Assert.Empty(Directory.GetFiles(_paths.FaviconsDirectory));
    }

    [Fact]
    public async Task SaveAsync_KeepsASingleIconPerOrigin()
    {
        await _favicons.SaveAsync("https://example.com", IcoBytes);
        await _favicons.SaveAsync("https://example.com", PngBytes);

        Assert.Single(Directory.GetFiles(_paths.FaviconsDirectory));
    }

    public void Dispose()
    {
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

public sealed class DownloadStatusTests
{
    [Fact]
    public void MapStatus_CanceledWinsOverInterrupted()
    {
        // El motor informa de interrupción al cancelar; la cancelación del usuario debe mandar para
        // que la fila no muestre «Interrumpida» después de pulsar Cancelar.
        var status = DownloadItemViewModel.MapStatus(
            Microsoft.Web.WebView2.Core.CoreWebView2DownloadState.Interrupted,
            paused: false,
            canceled: true);

        Assert.Equal(DownloadStatus.Canceled, status);
    }

    [Fact]
    public void ShouldKeepListening_OnlyWhileTheDownloadIsActive()
    {
        // La fila puede seguir en la lista aunque la descarga haya terminado; lo que cambia es que ya
        // no hay nada que escuchar en el motor.
        Assert.True(DownloadItemViewModel.ShouldKeepListening(DownloadStatus.InProgress));
        Assert.True(DownloadItemViewModel.ShouldKeepListening(DownloadStatus.Paused));
        Assert.False(DownloadItemViewModel.ShouldKeepListening(DownloadStatus.Completed));
        Assert.False(DownloadItemViewModel.ShouldKeepListening(DownloadStatus.Canceled));
        Assert.False(DownloadItemViewModel.ShouldKeepListening(DownloadStatus.Interrupted));
    }

    [Fact]
    public void MapStatus_ReportsRunningAndPausedStates()
    {
        Assert.Equal(
            DownloadStatus.InProgress,
            DownloadItemViewModel.MapStatus(
                Microsoft.Web.WebView2.Core.CoreWebView2DownloadState.InProgress,
                paused: false,
                canceled: false));

        Assert.Equal(
            DownloadStatus.Paused,
            DownloadItemViewModel.MapStatus(
                Microsoft.Web.WebView2.Core.CoreWebView2DownloadState.InProgress,
                paused: true,
                canceled: false));
    }

    [Fact]
    public void MapStatus_ReportsCompleted()
    {
        Assert.Equal(
            DownloadStatus.Completed,
            DownloadItemViewModel.MapStatus(
                Microsoft.Web.WebView2.Core.CoreWebView2DownloadState.Completed,
                paused: false,
                canceled: false));
    }
}

public sealed class AppEnvironmentTests
{
    [Fact]
    public void Create_ReturnsDesktopEnvironmentWhenThereIsNoPackageIdentity()
    {
        // El host de pruebas no tiene identidad de paquete, así que debe elegirse el modo escritorio.
        // Se trabaja sobre una raíz temporal para no tocar la carpeta real del usuario.
        string root = Path.Combine(Path.GetTempPath(), "Nexum-env-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);

        try
        {
            var configuration = AppConfiguration.Load(AppContext.BaseDirectory);
            var environment = Nexum.Platform.AppEnvironmentFactory.Create(configuration, root);

            Assert.False(environment.IsPackaged);
            Assert.Equal(Path.Combine(root, Nexum.Platform.AppIdentity.DataFolderName), environment.DataRoot);
            Assert.IsType<Nexum.Platform.RegistryStartupRegistrar>(environment.Startup);
        }
        finally
        {
            DeleteQuietly(root);
        }
    }

    [Fact]
    public void Create_MigratesDataFromThePreviousProductFolder()
    {
        // La carpeta de la versión anterior debe arrastrar preferencias, base de datos y las carpetas
        // configuradas, y solo una vez: el marcador de migración impide repetirla.
        string root = Path.Combine(Path.GetTempPath(), "Nexum-env-" + Guid.NewGuid().ToString("N"));
        string legacy = Path.Combine(root, Nexum.Platform.AppIdentity.LegacyDataFolderName);
        string current = Path.Combine(root, Nexum.Platform.AppIdentity.DataFolderName);
        Directory.CreateDirectory(legacy);

        try
        {
            var configuration = AppConfiguration.Load(AppContext.BaseDirectory);
            foreach (string folder in Nexum.Platform.AppEnvironmentFactory.GetMigratedFolderNames(configuration))
            {
                Directory.CreateDirectory(Path.Combine(legacy, folder));
                File.WriteAllText(Path.Combine(legacy, folder, "icono.ico"), "x");
            }

            // Carpeta que ya no existe en el producto actual: no debe migrarse.
            Directory.CreateDirectory(Path.Combine(legacy, "ShortcutIcons"));
            File.WriteAllText(Path.Combine(legacy, "settings.json"), "{}");

            Nexum.Platform.AppEnvironmentFactory.Create(configuration, root);

            Assert.True(File.Exists(Path.Combine(current, "settings.json")));
            Assert.True(File.Exists(Path.Combine(current, ".migrated-from-desktop")));
            Assert.False(Directory.Exists(Path.Combine(current, "ShortcutIcons")));

            foreach (string folder in Nexum.Platform.AppEnvironmentFactory.GetMigratedFolderNames(configuration))
            {
                Assert.True(File.Exists(Path.Combine(current, folder, "icono.ico")), folder);
            }

            // Segunda ejecución: el marcador impide volver a copiar, así que un archivo posterior del
            // origen no aparece en el destino.
            File.WriteAllText(Path.Combine(legacy, "tarde.json"), "{}");
            Nexum.Platform.AppEnvironmentFactory.Create(configuration, root);
            Assert.False(File.Exists(Path.Combine(current, "tarde.json")));
        }
        finally
        {
            DeleteQuietly(root);
        }
    }

    [Fact]
    public void GetMigratedFolderNames_ReadsNamesFromConfiguration()
    {
        var configuration = AppConfiguration.Load(AppContext.BaseDirectory);
        var folders = Nexum.Platform.AppEnvironmentFactory.GetMigratedFolderNames(configuration);

        // Los nombres salen del catálogo, no de literales duplicados en el código de migración.
        Assert.Contains(configuration.FileSystem.FaviconsFolderName, folders);
        Assert.Contains(configuration.DesktopShortcut.IconsFolderName, folders);
        Assert.Contains(configuration.Logger.DirectoryPath, folders);
    }

    private static void DeleteQuietly(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, recursive: true);
            }
        }
        catch (Exception)
        {
            // La limpieza de pruebas no debe hacer fallar la suite.
        }
    }
}

public sealed class StartupValueMigrationTests
{
    [Fact]
    public void Migrate_RemovesTheLegacyValueAndKeepsTheIntent()
    {
        // El valor antiguo apuntaba a un ejecutable inexistente: se retira y, como no había valor
        // actual, se conserva la intención de arrancar con Windows apuntando al ejecutable de ahora.
        var store = new FakeStartupStore { ["Lumon"] = "\"C:\\viejo\\Lumon.exe\"" };

        bool migrated = Nexum.Platform.StartupValueMigration.Migrate(
            store,
            "Lumon",
            "Nexum",
            "C:\\nuevo\\Nexum.exe");

        Assert.True(migrated);
        Assert.False(store.ContainsKey("Lumon"));
        Assert.Equal("\"C:\\nuevo\\Nexum.exe\"", store["Nexum"]);
    }

    [Fact]
    public void Migrate_KeepsAnExistingCurrentValue()
    {
        var store = new FakeStartupStore
        {
            ["Lumon"] = "\"C:\\viejo\\Lumon.exe\"",
            ["Nexum"] = "\"C:\\actual\\Nexum.exe\""
        };

        Assert.True(Nexum.Platform.StartupValueMigration.Migrate(store, "Lumon", "Nexum", "C:\\otro\\Nexum.exe"));
        Assert.Equal("\"C:\\actual\\Nexum.exe\"", store["Nexum"]);
        Assert.False(store.ContainsKey("Lumon"));
    }

    [Fact]
    public void Migrate_DoesNothingWhenThereIsNoLegacyValue()
    {
        var store = new FakeStartupStore();

        Assert.False(Nexum.Platform.StartupValueMigration.Migrate(store, "Lumon", "Nexum", "C:\\nuevo\\Nexum.exe"));
        Assert.False(store.ContainsKey("Nexum"));
    }

    private sealed class FakeStartupStore : Dictionary<string, string>, Nexum.Platform.IStartupValueStore
    {
        string? Nexum.Platform.IStartupValueStore.Read(string name) =>
            TryGetValue(name, out string? value) ? value : null;

        void Nexum.Platform.IStartupValueStore.Write(string name, string value) => this[name] = value;

        void Nexum.Platform.IStartupValueStore.Delete(string name) => Remove(name);
    }
}

public sealed class SingleInstanceChannelTests
{
    [Fact]
    public void BuildNames_SeparatesTheChannels()
    {
        // Una copia portable y una instalación empaquetada deben poder convivir: si compartieran mutex
        // o tubería, abrir una cerraría la otra.
        var packaged = Nexum.Services.SingleInstanceService.BuildNames("packaged");
        var desktop = Nexum.Services.SingleInstanceService.BuildNames("desktop");

        Assert.NotEqual(packaged.MutexName, desktop.MutexName);
        Assert.NotEqual(packaged.PipeName, desktop.PipeName);
        Assert.Contains("packaged", packaged.MutexName, StringComparison.Ordinal);
        Assert.Contains("desktop", desktop.PipeName, StringComparison.Ordinal);
    }

    [Fact]
    public void BuildNames_FallsBackToTheDesktopChannel()
    {
        var fallback = Nexum.Services.SingleInstanceService.BuildNames("   ");
        var desktop = Nexum.Services.SingleInstanceService.BuildNames("desktop");

        Assert.Equal(desktop.MutexName, fallback.MutexName);
        Assert.Equal(desktop.PipeName, fallback.PipeName);
    }
}
