using Nexum.Helpers;
using Nexum.Models;
using Nexum.Properties;
using Nexum.Services;
using Xunit;

namespace Nexum.Tests;

public sealed class HotCornerTests
{
    [Theory]
    [InlineData(HotCorner.TopLeft, 4, 4, HotCorner.TopLeft)]
    [InlineData(HotCorner.TopRight, 1916, 4, HotCorner.TopRight)]
    [InlineData(HotCorner.BottomLeft, 4, 1036, HotCorner.BottomLeft)]
    [InlineData(HotCorner.BottomRight, 1916, 1036, HotCorner.BottomRight)]
    [InlineData(HotCorner.TopLeft, 500, 500, HotCorner.None)]
    [InlineData(HotCorner.TopLeft, 1916, 4, HotCorner.None)]
    [InlineData(HotCorner.None, 4, 4, HotCorner.None)]
    public void DetectCorner_OnlyMatchesConfiguredCorner(HotCorner configured, int x, int y, HotCorner expected)
    {
        var area = new Windows.Graphics.RectInt32(0, 0, 1920, 1040);
        var point = new WindowPlacement.POINT { X = x, Y = y };

        Assert.Equal(expected, HotCornerService.DetectCorner(point, area, configured));
    }
}

public sealed class WindowPresetTests : IDisposable
{
    private readonly string _root;
    private readonly AppConfiguration _configuration;
    private readonly DatabaseContext _database;
    private readonly WindowPresetService _service;

    public WindowPresetTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "Nexum-presets-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
        _configuration = AppConfiguration.Load(AppContext.BaseDirectory);
        _database = new DatabaseContext(new PathService(_configuration, _root));
        _service = new WindowPresetService(_database);
    }

    [Fact]
    public void FirstUse_SeedsTheFourBuiltInPresets()
    {
        var presets = _service.GetAll();

        Assert.Equal(4, presets.Count);
        Assert.All(presets, p => Assert.True(p.IsBuiltIn));
        Assert.Contains(presets, p => p.Name == "Compacto" && p.Width == 340);
        Assert.Contains(presets, p => p.Name == "Estándar" && p.Width == 380);
    }

    [Fact]
    public void BuiltInPresets_CannotBeDeleted()
    {
        var preset = _service.GetAll().First();

        Assert.False(_service.Delete(preset.Id));
        Assert.Equal(4, _service.GetAll().Count);
    }

    [Fact]
    public void UserPreset_CanBeCreatedAndDeleted()
    {
        var preset = new WindowPreset { Name = "Prueba", Width = 500, Height = 700, Anchor = WindowAnchor.TopLeft };
        _service.Save(preset);

        Assert.Contains(_service.GetAll(), p => p.Id == preset.Id);
        Assert.True(_service.Delete(preset.Id));
        Assert.DoesNotContain(_service.GetAll(), p => p.Id == preset.Id);
    }

    [Fact]
    public void ResolveFor_PrefersSitePresetThenDefault()
    {
        var settings = new Settings(_configuration, new PathService(_configuration, _root));
        var sitePreset = _service.GetAll().First(p => p.Name == "Compacto");
        var defaultPreset = _service.GetAll().First(p => p.Name == "Amplio");

        settings.DefaultWindowPresetId = defaultPreset.Id.ToString();
        var item = new WebItem { Source = "https://example.com", PresetId = sitePreset.Id };

        Assert.Equal(sitePreset.Id, _service.ResolveFor(item, settings)?.Id);
        Assert.Equal(defaultPreset.Id, _service.ResolveFor(null, settings)?.Id);

        settings.DefaultWindowPresetId = string.Empty;
        Assert.Null(_service.ResolveFor(new WebItem { Source = "https://example.com" }, settings));
    }

    [Theory]
    [InlineData(WindowAnchor.TopLeft, 15, 10)]
    [InlineData(WindowAnchor.TopRight, 1365, 10)]
    [InlineData(WindowAnchor.BottomLeft, 15, 690)]
    [InlineData(WindowAnchor.BottomRight, 1365, 690)]
    [InlineData(WindowAnchor.Center, 690, 350)]
    public void ResolveRect_PlacesTheWindowAccordingToTheAnchor(WindowAnchor anchor, int expectedX, int expectedY)
    {
        var area = new Windows.Graphics.RectInt32(0, 0, 1920, 1040);
        var preset = new WindowPreset { Anchor = anchor, MarginX = 15, MarginY = 10 };

        var (x, y) = WindowPresetService.ResolveRect(preset, area, 540, 340);

        Assert.Equal(expectedX, x);
        Assert.Equal(expectedY, y);
    }

    [Fact]
    public void ResolveRect_UsesCustomCoordinatesWhenProvided()
    {
        var area = new Windows.Graphics.RectInt32(0, 0, 1920, 1040);
        var preset = new WindowPreset { Anchor = WindowAnchor.Custom, CustomX = 321, CustomY = 123 };

        var (x, y) = WindowPresetService.ResolveRect(preset, area, 300, 300);

        Assert.Equal(321, x);
        Assert.Equal(123, y);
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
