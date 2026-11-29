using System.Net.Http;
using System.Text.Json;
using Nexum.Models;
using Nexum.Properties;

namespace Nexum.Services;

/// <summary>
/// Agrega los proveedores de búsqueda. Devuelve primero el resultado directo del motor, después
/// las predicciones de la web, luego los marcadores y por último el historial, respetando los
/// límites configurados. También decide si lo escrito es una dirección o una consulta.
/// </summary>
public sealed class SearchService
{
    private readonly AppConfiguration _configuration;
    private readonly Settings _settings;
    private readonly BookmarksRepository _bookmarks;
    private readonly HistoryRepository _history;
    private readonly HttpClient _httpClient;

    public SearchService(
        AppConfiguration configuration,
        Settings settings,
        BookmarksRepository bookmarks,
        HistoryRepository history,
        HttpClient httpClient)
    {
        _configuration = configuration;
        _settings = settings;
        _bookmarks = bookmarks;
        _history = history;
        _httpClient = httpClient;
    }

    /// <summary>
    /// Obtiene sugerencias combinadas para la barra de direcciones. Nunca lanza: un proveedor
    /// caído no debe impedir escribir ni navegar.
    /// </summary>
    public async Task<IReadOnlyList<SearchResult>> GetSuggestionsAsync(string query, CancellationToken cancellationToken = default)
    {
        var results = new List<SearchResult>();
        string trimmed = query.Trim();

        if (string.IsNullOrWhiteSpace(trimmed))
        {
            results.AddRange(_bookmarks.GetAll().Take(_configuration.WebSearch.BookmarksSearchProviderMaxCount)
                .Select(ToBookmarkResult));
            return results;
        }

        if (!IsWebAddress(trimmed))
        {
            results.Add(new SearchResult
            {
                Title = string.Format(Resource("SearchWithProvider"), trimmed, CurrentEngineName),
                Url = BuildSearchUrl(trimmed),
                Type = SearchResultType.SearchEngine,
                Glyph = "\uE721"
            });
        }

        if (_configuration.WebSearch.IsBookmarksSearchProviderEnabled)
        {
            results.AddRange(_bookmarks.Search(trimmed, _configuration.WebSearch.BookmarksSearchProviderMaxCount)
                .Select(ToBookmarkResult));
        }

        if (_configuration.WebSearch.IsHistorySearchProviderEnabled)
        {
            results.AddRange(_history.Search(trimmed, _configuration.WebSearch.HistorySearchProviderMaxCount)
                .Select(ToHistoryResult));
        }

        if (_configuration.WebSearch.IsWebSearchProviderEnabled)
        {
            var predictions = await GetWebPredictionsAsync(trimmed, cancellationToken).ConfigureAwait(false);
            results.AddRange(predictions);
        }

        return results
            .GroupBy(x => x.Url, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            .Take(12)
            .ToList();
    }

    /// <summary>
    /// Traduce lo escrito en la barra a una dirección navegable: URL absoluta, dominio sin esquema
    /// o consulta al motor configurado. Es la misma heurística que usa cualquier navegador.
    /// </summary>
    public string ResolveNavigationTarget(string input)
    {
        string value = input.Trim();
        if (string.IsNullOrWhiteSpace(value))
        {
            return _settings.StartPageUrl;
        }

        if (Uri.TryCreate(value, UriKind.Absolute, out var absolute) &&
            (absolute.Scheme == Uri.UriSchemeHttp || absolute.Scheme == Uri.UriSchemeHttps))
        {
            return absolute.AbsoluteUri;
        }

        if (IsWebAddress(value))
        {
            return BuildSchemeFromRules(value) + value;
        }

        return BuildSearchUrl(value);
    }

    /// <summary>
    /// Esquema con el que se abre un nombre escrito sin él. Una regla de compatibilidad puede fijarlo
    /// para servicios internos que solo escuchan en claro; si no hay regla, se usa HTTPS.
    /// </summary>
    /// <param name="value">Nombre sin esquema, por ejemplo <c>ia.montecristo.red</c>.</param>
    private string BuildSchemeFromRules(string value)
    {
        string hostPart = value;
        int slash = value.IndexOf('/');
        if (slash >= 0)
        {
            hostPart = value[..slash];
        }

        string? preferred = _configuration.WebCompatibility.Rules
            .Where(rule => rule.DomainNames.Any(domain => WebCompatibilityService.IsDomainMatch(hostPart, domain)))
            .Select(rule => rule.PreferredScheme)
            .FirstOrDefault(scheme => !string.IsNullOrWhiteSpace(scheme));

        if (!string.IsNullOrWhiteSpace(preferred))
        {
            return preferred!.EndsWith("://", StringComparison.Ordinal) ? preferred! : preferred + "://";
        }

        return "https://";
    }

    public string BuildSearchUrl(string query)
    {
        string endpoint = string.IsNullOrWhiteSpace(_settings.SearchQueryEndpoint)
            ? _configuration.WebSearch.DefaultSearchQueryEndpoint
            : _settings.SearchQueryEndpoint;

        return string.Format(endpoint, Uri.EscapeDataString(query));
    }

    /// <summary>
    /// Considera dirección a un texto sin espacios cuya parte de host contiene un punto y termina
    /// en un dominio alfabético de al menos dos letras. Así "3.14" o "hola mundo" se tratan como
    /// consultas y no como dominios.
    /// </summary>
    public static bool IsWebAddress(string value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Contains(' '))
        {
            return false;
        }

        if (Uri.TryCreate(value, UriKind.Absolute, out var uri) &&
            (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
        {
            return true;
        }

        string hostPart = value;
        int slash = value.IndexOf('/');
        if (slash >= 0)
        {
            hostPart = value[..slash];
        }

        if (hostPart.StartsWith('.') || hostPart.EndsWith('.'))
        {
            return false;
        }

        int dot = hostPart.LastIndexOf('.');
        if (dot <= 0 || dot == hostPart.Length - 1)
        {
            return false;
        }

        string topLevelDomain = hostPart[(dot + 1)..];
        return topLevelDomain.Length >= 2 && topLevelDomain.All(char.IsLetter);
    }

    public static bool IsWebUri(string? value)
    {
        return Uri.TryCreate(value, UriKind.Absolute, out var uri) &&
               (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
    }

    public string CurrentEngineName
    {
        get
        {
            string endpoint = _settings.SearchQueryEndpoint;
            var match = _configuration.WebSearch.SearchQueryEndpoints
                .FirstOrDefault(x => x.Endpoint == endpoint);
            return match?.DisplayName ?? "Google";
        }
    }

    private async Task<IReadOnlyList<SearchResult>> GetWebPredictionsAsync(string query, CancellationToken cancellationToken)
    {
        try
        {
            var predictions = new List<SearchResult>();
            string url = string.Format(_configuration.WebSearch.SearchPredictionEndpoint, Uri.EscapeDataString(query));
            using var response = await _httpClient.GetAsync(url, cancellationToken).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                return predictions;
            }

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken).ConfigureAwait(false);
            if (document.RootElement.ValueKind != JsonValueKind.Array || document.RootElement.GetArrayLength() < 2)
            {
                return predictions;
            }

            var suggestions = document.RootElement[1];
            if (suggestions.ValueKind != JsonValueKind.Array)
            {
                return predictions;
            }

            int max = Math.Max(1, _configuration.UI.MaximumWebSuggestionsCount);
            foreach (var item in suggestions.EnumerateArray().Take(max))
            {
                string text = item.GetString() ?? string.Empty;
                if (string.IsNullOrWhiteSpace(text))
                {
                    continue;
                }

                predictions.Add(new SearchResult
                {
                    Title = text,
                    Url = BuildSearchUrl(text),
                    Type = SearchResultType.WebSearchPrediction,
                    Glyph = "\uE721"
                });
            }

            return predictions;
        }
        catch (Exception)
        {
            return [];
        }
    }

    private static SearchResult ToBookmarkResult(WebItem item) => new()
    {
        Title = item.Title,
        Url = item.Source,
        Type = SearchResultType.Bookmark,
        Detail = item.Host,
        Glyph = "\uE8A4"
    };

    private static SearchResult ToHistoryResult(HistoryEntry item) => new()
    {
        Title = item.Title,
        Url = item.Source,
        Type = SearchResultType.History,
        Detail = item.Host,
        Glyph = "\uE81C"
    };

    private static string Resource(string key) => Localization.Loc.Get(key);
}

/// <summary>
/// Resuelve el modo de compatibilidad de un sitio: agente de usuario y extensiones requeridas.
/// La comparación es por sufijo de dominio, de modo que "youtube.com" cubre "m.youtube.com".
/// </summary>
public sealed class WebCompatibilityService
{
    private readonly WebCompatibilityConfiguration _configuration;

    public WebCompatibilityService(AppConfiguration configuration)
    {
        _configuration = configuration.WebCompatibility;
    }

    public string GetUserAgentMode(Uri? uri)
    {
        return FindRule(uri)?.UserAgentMode ?? _configuration.DefaultUserAgentMode;
    }

    public string GetUserAgent(Uri? uri)
    {
        string mode = GetUserAgentMode(uri);
        if (_configuration.UserAgents.TryGetValue(mode, out var agent) && !string.IsNullOrWhiteSpace(agent))
        {
            return agent;
        }

        return _configuration.UserAgents.Values.FirstOrDefault() ?? string.Empty;
    }

    public IReadOnlyCollection<string> GetRequiredExtensions(Uri? uri)
    {
        return _configuration.DefaultRequiredExtensions
            .Concat(FindRule(uri)?.RequiredExtensions ?? [])
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    public bool IsDesktopMode(Uri? uri) =>
        string.Equals(GetUserAgentMode(uri), _configuration.FullUserAgentMode, StringComparison.OrdinalIgnoreCase);

    private WebCompatibilityRule? FindRule(Uri? uri)
    {
        if (uri is null || !uri.IsAbsoluteUri)
        {
            return null;
        }

        string host = uri.IdnHost.TrimEnd('.');
        return _configuration.Rules.FirstOrDefault(rule =>
            rule.DomainNames.Any(domain => IsDomainMatch(host, domain)));
    }

    public static bool IsDomainMatch(string host, string domainName)
    {
        if (string.IsNullOrWhiteSpace(domainName))
        {
            return false;
        }

        string normalized = domainName.Trim().Trim('.');
        return host.Equals(normalized, StringComparison.OrdinalIgnoreCase) ||
               host.EndsWith("." + normalized, StringComparison.OrdinalIgnoreCase);
    }
}
