using System.Globalization;
using System.Text.Json;

namespace Nexum.Localization;

/// <summary>
/// Servicio de textos de la interfaz. Los diccionarios viven en ficheros JSON junto al ejecutable,
/// con una entrada por idioma, de modo que traducir consiste en añadir un fichero y no en recompilar.
/// El idioma se fija al arrancar según la preferencia del usuario o la cultura del sistema.
/// </summary>
public sealed class LocalizationService
{
    private readonly Dictionary<string, string> _strings;
    private readonly Dictionary<string, Dictionary<string, string>> _catalogs;

    private LocalizationService(
        string cultureName,
        Dictionary<string, string> strings,
        Dictionary<string, Dictionary<string, string>> catalogs)
    {
        CultureName = cultureName;
        _strings = strings;
        _catalogs = catalogs;
    }

    /// <summary>
    /// Instancia activa. La extensión de marcado <c>{loc:Loc}</c> la consulta durante el análisis
    /// del XAML, antes de que el contenedor de servicios esté disponible.
    /// </summary>
    public static LocalizationService Instance { get; private set; } = CreateEmpty();

    public string CultureName { get; }

    public static IReadOnlyList<string> AvailableCultures => ["es-ES", "en-US"];

    /// <summary>
    /// Carga todos los diccionarios disponibles y activa el idioma indicado. Si la cultura pedida
    /// no existe se cae al idioma por defecto y, si tampoco está, a las claves sin traducir.
    /// </summary>
    public static LocalizationService Load(string baseDirectory, string defaultCulture, string? preferredCulture)
    {
        string stringsDirectory = Path.Combine(baseDirectory, "Strings");
        var catalogs = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);

        if (Directory.Exists(stringsDirectory))
        {
            foreach (string file in Directory.EnumerateFiles(stringsDirectory, "*.json"))
            {
                try
                {
                    using var stream = File.OpenRead(file);
                    var catalog = JsonSerializer.Deserialize<Dictionary<string, string>>(stream);
                    if (catalog is not null)
                    {
                        catalogs[Path.GetFileNameWithoutExtension(file)] = catalog;
                    }
                }
                catch (Exception)
                {
                    // Un diccionario dañado se ignora: el resto de idiomas sigue disponible.
                }
            }
        }

        string selected = ResolveCulture(defaultCulture, preferredCulture, catalogs.Keys);
        var strings = catalogs.TryGetValue(selected, out var selectedCatalog)
            ? selectedCatalog
            : new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        // Se combinan el idioma por defecto y el elegido para que una traducción incompleta
        // no muestre claves en crudo.
        if (catalogs.TryGetValue(defaultCulture, out var fallback))
        {
            foreach (var pair in fallback)
            {
                strings.TryAdd(pair.Key, pair.Value);
            }
        }

        Instance = new LocalizationService(selected, strings, catalogs);
        return Instance;
    }

    public static string ResolveCulture(string defaultCulture, string? preferredCulture, IEnumerable<string> available)
    {
        var availableList = available.ToList();
        if (!string.IsNullOrWhiteSpace(preferredCulture) &&
            availableList.FirstOrDefault(c => c.Equals(preferredCulture, StringComparison.OrdinalIgnoreCase)) is { } exact)
        {
            return exact;
        }

        string systemName = CultureInfo.CurrentUICulture.Name;
        if (!string.IsNullOrWhiteSpace(systemName))
        {
            var systemMatch = availableList.FirstOrDefault(c => c.Equals(systemName, StringComparison.OrdinalIgnoreCase))
                ?? availableList.FirstOrDefault(c =>
                    CultureInfo.GetCultureInfo(c).TwoLetterISOLanguageName.Equals(
                        CultureInfo.CurrentUICulture.TwoLetterISOLanguageName,
                        StringComparison.OrdinalIgnoreCase));

            if (systemMatch is not null)
            {
                return systemMatch;
            }
        }

        return availableList.FirstOrDefault(c => c.Equals(defaultCulture, StringComparison.OrdinalIgnoreCase))
            ?? defaultCulture;
    }

    /// <summary>
    /// Devuelve el texto de una clave. Si no existe, devuelve la propia clave: así un fallo de
    /// traducción es visible en la interfaz pero nunca impide usarla.
    /// </summary>
    public string Get(string key)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return string.Empty;
        }

        return _strings.TryGetValue(key, out var value) ? value : key;
    }

    /// <summary>
    /// Formatea una clave con argumentos, útil para textos con recuentos o nombres.
    /// </summary>
    public string Format(string key, params object?[] arguments)
    {
        try
        {
            return string.Format(CultureInfo.CurrentCulture, Get(key), arguments);
        }
        catch (FormatException)
        {
            return Get(key);
        }
    }

    public bool TryGet(string key, out string value)
    {
        return _strings.TryGetValue(key, out value!);
    }

    private static LocalizationService CreateEmpty()
    {
        return new LocalizationService(
            "es-ES",
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase),
            new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase));
    }
}
