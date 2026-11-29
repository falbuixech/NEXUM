using System.Text.Json;
using Nexum.Properties;
using Nexum.Services;
using Xunit;

namespace Nexum.Tests;

public sealed class SearchHeuristicsTests
{
    [Theory]
    [InlineData("example.com", true)]
    [InlineData("www.youtube.com", true)]
    [InlineData("https://example.com/path", true)]
    [InlineData("http://localhost:5000", true)]
    [InlineData("hola mundo", false)]
    [InlineData("3.14", false)]
    [InlineData("localhost", false)]
    [InlineData(".com", false)]
    [InlineData("", false)]
    public void IsWebAddress_ClassifiesInput(string input, bool expected)
    {
        Assert.Equal(expected, SearchService.IsWebAddress(input));
    }

    [Theory]
    [InlineData("https://example.com", true)]
    [InlineData("Nexum://settings", false)]
    [InlineData("about:blank", false)]
    [InlineData(null, false)]
    public void IsWebUri_OnlyAcceptsHttp(string? input, bool expected)
    {
        Assert.Equal(expected, SearchService.IsWebUri(input));
    }
}

public sealed class DomainMatchTests
{
    [Theory]
    [InlineData("youtube.com", "youtube.com", true)]
    [InlineData("m.youtube.com", "youtube.com", true)]
    [InlineData("notyoutube.com", "youtube.com", false)]
    [InlineData("youtube.com", "m.youtube.com", false)]
    [InlineData("www.github.com", "github.com", true)]
    public void IsDomainMatch_ComparesBySuffix(string host, string domain, bool expected)
    {
        Assert.Equal(expected, WebCompatibilityService.IsDomainMatch(host, domain));
    }
}

public sealed class LocalizationTests
{
    [Fact]
    public void ResolveCulture_PrefersExactMatch()
    {
        string result = Localization.LocalizationService.ResolveCulture(
            "es-ES",
            "en-US",
            ["es-ES", "en-US"]);

        Assert.Equal("en-US", result);
    }

    [Fact]
    public void ResolveCulture_FallsBackToDefault()
    {
        string result = Localization.LocalizationService.ResolveCulture(
            "es-ES",
            null,
            ["es-ES", "en-US"]);

        Assert.Contains(result, new[] { "es-ES", "en-US" });
    }
}

public sealed class ConfigurationTests
{
    private static AppConfiguration Load() => AppConfiguration.Load(AppContext.BaseDirectory);

    [Fact]
    public void AppSettings_ContainsTheSixSettingsCategories()
    {
        var configuration = Load();

        Assert.Equal(6, configuration.Settings.Categories.Count);
        Assert.Equal(
            ["general", "search", "privacy", "downloads", "notifications", "about"],
            configuration.Settings.Categories.Select(x => x.Id));
    }

    [Fact]
    public void AppSettings_ContainsTheSixOnboardingSteps()
    {
        var configuration = Load();

        Assert.Equal(6, configuration.Onboarding.Steps.Count);
        Assert.Equal("welcome", configuration.Onboarding.Steps[0].Id);
        Assert.Equal("finish", configuration.Onboarding.Steps[^1].Id);
    }

    [Fact]
    public void AppSettings_ContainsTheFiveSearchProviders()
    {
        var configuration = Load();

        Assert.Equal(5, configuration.WebSearch.SearchQueryEndpoints.Count);
        Assert.Contains(configuration.WebSearch.SearchQueryEndpoints, x => x.DisplayName == "Google");
    }

    [Fact]
    public void AppSettings_SettingIdsAreUnique()
    {
        var configuration = Load();
        var ids = configuration.Settings.Categories
            .SelectMany(c => c.Settings.Concat(c.Sections.SelectMany(s => s.Settings)))
            .Select(s => s.Id)
            .ToList();

        Assert.Equal(ids.Count, ids.Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    [Fact]
    public void EveryInterfaceKey_ExistsInSpanishAndEnglish()
    {
        var configuration = Load();
        var spanish = ReadCatalog("es");
        var english = ReadCatalog("en");
        var keys = CollectKeys(configuration).Distinct().ToList();

        Assert.All(keys, key => Assert.True(spanish.ContainsKey(key), $"Falta la clave '{key}' en es.json."));
        Assert.All(keys, key => Assert.True(english.ContainsKey(key), $"Falta la clave '{key}' en en.json."));
    }

    private static Dictionary<string, string> ReadCatalog(string culture)
    {
        string path = Path.Combine(AppContext.BaseDirectory, "Strings", culture + ".json");
        using var stream = File.OpenRead(path);
        return JsonSerializer.Deserialize<Dictionary<string, string>>(stream)
            ?? throw new InvalidOperationException($"No se pudo leer {path}.");
    }

    private static IEnumerable<string> CollectKeys(AppConfiguration configuration)
    {
        foreach (var step in configuration.Onboarding.Steps)
        {
            yield return step.TitleKey;
            yield return step.DescriptionKey;
            foreach (var setting in step.Settings)
            {
                yield return setting.TitleKey;
                yield return setting.DescriptionKey;
            }
        }

        foreach (var category in configuration.Settings.Categories)
        {
            yield return category.TitleKey;
            yield return category.DescriptionKey;

            foreach (var setting in category.Settings)
            {
                yield return setting.TitleKey;
                yield return setting.DescriptionKey;
            }

            foreach (var section in category.Sections)
            {
                yield return section.TitleKey;
                foreach (var setting in section.Settings)
                {
                    yield return setting.TitleKey;
                    yield return setting.DescriptionKey;
                }
            }
        }

        foreach (var action in configuration.JumpList.Actions)
        {
            yield return action.TitleKey;
        }
    }
}

public sealed class SettingsStoreTests : IDisposable
{
    private readonly string _root;
    private readonly AppConfiguration _configuration;

    public SettingsStoreTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "Nexum-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
        _configuration = AppConfiguration.Load(AppContext.BaseDirectory);
    }

    [Fact]
    public void SetValue_RaisesChangeAndPersists()
    {
        var paths = new PathService(_configuration, _root);
        var settings = new Settings(_configuration, paths);
        var changedKeys = new List<string>();
        settings.ValueChanged += (_, args) => changedKeys.Add(args.Key);

        settings.CollapseToolbar = false;
        settings.MaxHistoryItemsOnHomePage = 30;

        Assert.Contains(nameof(Settings.CollapseToolbar), changedKeys);
        Assert.Contains(nameof(Settings.MaxHistoryItemsOnHomePage), changedKeys);

        // Las preferencias se escriben con retardo: hay que forzar el volcado antes de releerlas.
        settings.Flush();

        var reloaded = new Settings(_configuration, paths);
        Assert.False(reloaded.CollapseToolbar);
        Assert.Equal(30, reloaded.MaxHistoryItemsOnHomePage);
    }

    [Fact]
    public void GetValue_ReturnsDefaultWhenMissing()
    {
        var paths = new PathService(_configuration, _root);
        var settings = new Settings(_configuration, paths);

        Assert.Equal("about:blank", settings.StartPageUrl);
        Assert.True(settings.RunInBackground);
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
