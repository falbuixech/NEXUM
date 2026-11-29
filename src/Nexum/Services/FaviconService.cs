using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using Nexum.Models;
using Nexum.Properties;

namespace Nexum.Services;

/// <summary>
/// Descarga y cachea los favicons de los sitios. La caché es un directorio plano con un nombre
/// derivado del origen, de modo que no crece con cada dirección visitada y se puede borrar entera.
/// </summary>
public sealed class FaviconService
{
    private readonly PathService _paths;
    private readonly AppConfiguration _configuration;
    private readonly HttpClient _httpClient;

    public FaviconService(PathService paths, AppConfiguration configuration, HttpClient httpClient)
    {
        _paths = paths;
        _configuration = configuration;
        _httpClient = httpClient;
    }

    /// <summary>
    /// Devuelve la ruta local del favicon del sitio, descargándolo si aún no está en caché.
    /// Si no se puede obtener, devuelve cadena vacía y la interfaz usa el icono por defecto.
    /// </summary>
    public async Task<string> GetOrCreateAsync(string pageUrl, string? declaredIconUrl = null, CancellationToken cancellationToken = default)
    {
        if (!Uri.TryCreate(pageUrl, UriKind.Absolute, out var pageUri))
        {
            return string.Empty;
        }

        string cached = GetCachedPath(pageUrl);
        if (!string.IsNullOrEmpty(cached))
        {
            return cached;
        }

        var candidates = new List<Uri>();
        if (!string.IsNullOrWhiteSpace(declaredIconUrl) &&
            Uri.TryCreate(pageUri, declaredIconUrl, out var declared) &&
            IsAllowed(declared))
        {
            candidates.Add(declared);
        }

        // Rutas habituales del icono. Muchos sitios ya no publican /favicon.ico y sirven el icono
        // declarado en el HTML o en una ruta distinta; probar varias aumenta el acierto sin salir
        // del propio dominio.
        foreach (string relative in new[] { _configuration.HttpClient.DefaultFaviconPath, "/favicon.png", "/apple-touch-icon.png" })
        {
            if (Uri.TryCreate(pageUri, relative, out var fallback) &&
                IsAllowed(fallback) &&
                !candidates.Contains(fallback))
            {
                candidates.Add(fallback);
            }
        }

        foreach (var candidate in candidates)
        {
            try
            {
                using var response = await _httpClient.GetAsync(candidate, cancellationToken).ConfigureAwait(false);
                if (!response.IsSuccessStatusCode)
                {
                    continue;
                }

                byte[] bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
                string path = await SaveAsync(pageUrl, bytes, cancellationToken).ConfigureAwait(false);
                if (!string.IsNullOrEmpty(path))
                {
                    return path;
                }
            }
            catch (Exception)
            {
                // Se prueba el siguiente candidato; un favicon ausente nunca es un error fatal.
            }
        }

        return string.Empty;
    }

    /// <summary>
    /// Guarda en la caché el icono ya descargado. Se usa tanto para los favicons obtenidos por HTTP
    /// como para el que entrega el motor de WebView2 de la propia página, que es la fuente más fiable
    /// porque respeta el enlace declarado en el HTML y devuelve siempre un mapa de bits.
    /// </summary>
    /// <param name="pageUrl">Dirección de la página a la que pertenece el icono.</param>
    /// <param name="bytes">Contenido del icono.</param>
    /// <param name="cancellationToken">Token de cancelación.</param>
    /// <returns>Ruta local del icono, o cadena vacía si el contenido no es una imagen admitida.</returns>
    public async Task<string> SaveAsync(string pageUrl, byte[] bytes, CancellationToken cancellationToken = default)
    {
        if (!Uri.TryCreate(pageUrl, UriKind.Absolute, out var pageUri) ||
            bytes.Length == 0 ||
            bytes.Length > 2 * 1024 * 1024)
        {
            return string.Empty;
        }

        // Solo se guardan imágenes que la interfaz sabe dibujar. Un SVG o una página de error con
        // extensión .ico dejarían un hueco en blanco en los mosaicos y un icono de bandeja inválido.
        string? extension = DetectExtension(bytes);
        if (extension is null)
        {
            return string.Empty;
        }

        string baseName = BuildFileName(pageUri);
        string path = Path.Combine(_paths.FaviconsDirectory, baseName + extension);

        try
        {
            // Se deja un único icono por origen: si antes había un .ico y ahora llega el PNG del
            // motor, el .ico se descarta para que no convivan dos ficheros con la misma identidad.
            foreach (string otherExtension in new[] { ".ico", ".png", ".jpg" })
            {
                string other = Path.Combine(_paths.FaviconsDirectory, baseName + otherExtension);
                if (!string.Equals(other, path, StringComparison.OrdinalIgnoreCase) && File.Exists(other))
                {
                    File.Delete(other);
                }
            }

            string temporary = path + ".tmp";
            await File.WriteAllBytesAsync(temporary, bytes, cancellationToken).ConfigureAwait(false);

            if (File.Exists(path))
            {
                File.Delete(path);
            }

            File.Move(temporary, path);
            return path;
        }
        catch (Exception)
        {
            return string.Empty;
        }
    }

    /// <summary>Busca un favicon ya descargado sin tocar la red.</summary>
    public string GetCachedPath(string pageUrl)
    {
        if (!Uri.TryCreate(pageUrl, UriKind.Absolute, out var uri))
        {
            return string.Empty;
        }

        string baseName = BuildFileName(uri);
        foreach (string extension in new[] { ".ico", ".png", ".jpg" })
        {
            string path = Path.Combine(_paths.FaviconsDirectory, baseName + extension);
            if (File.Exists(path))
            {
                return path;
            }
        }

        return string.Empty;
    }

    /// <summary>
    /// Un favicon en formato ICO es el único que la bandeja puede mostrar directamente; el resto
    /// se usa en la interfaz y la bandeja cae al icono de la aplicación.
    /// </summary>
    public string GetTrayCompatibleIcon(string pageUrl)
    {
        string cached = GetCachedPath(pageUrl);
        return cached.EndsWith(".ico", StringComparison.OrdinalIgnoreCase) ? cached : string.Empty;
    }

    public void CleanupTemporary()
    {
        try
        {
            foreach (string file in Directory.EnumerateFiles(_paths.FaviconsDirectory))
            {
                var info = new FileInfo(file);
                if (info.LastAccessTimeUtc < DateTime.UtcNow.AddDays(-30))
                {
                    info.Delete();
                }
            }
        }
        catch (Exception)
        {
            // La limpieza es oportunista.
        }
    }

    private static string BuildFileName(Uri uri)
    {
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(uri.GetLeftPart(UriPartial.Authority)));
        return Convert.ToHexString(hash)[..16].ToLowerInvariant();
    }

    private static bool IsAllowed(Uri uri) =>
        uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps;

    private static string? DetectExtension(byte[] bytes)
    {
        if (bytes.Length >= 4 && bytes[0] == 0x00 && bytes[1] == 0x00 && bytes[2] == 0x01 && bytes[3] == 0x00)
        {
            return ".ico";
        }

        if (bytes.Length >= 8 && bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47)
        {
            return ".png";
        }

        if (bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF)
        {
            return ".jpg";
        }

        // Cualquier otro contenido (SVG, HTML de error, JSON) se descarta.
        return null;
    }
}

/// <summary>
/// Crea accesos directos en el escritorio hacia un sitio concreto. Se usa el objeto COM de Shell
/// (WScript.Shell) para no depender de interoperabilidad de bajo nivel y para escribir un .lnk
/// que Windows reconoce sin registro previo del protocolo.
/// </summary>
public sealed class DesktopShortcutService
{
    private readonly PathService _paths;
    private readonly AppConfiguration _configuration;
    private readonly FaviconService _favicons;

    public DesktopShortcutService(PathService paths, AppConfiguration configuration, FaviconService favicons)
    {
        _paths = paths;
        _configuration = configuration;
        _favicons = favicons;
    }

    public async Task<string?> CreateAsync(WebItem item, CancellationToken cancellationToken = default)
    {
        try
        {
            string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            string safeTitle = MakeSafeFileName(item.Title, _configuration.DesktopShortcut.TitleMaxLength);
            string shortcutPath = Path.Combine(
                desktop,
                safeTitle + _configuration.DesktopShortcut.ShortcutFileExtension);

            string iconPath = await PrepareIconAsync(item, cancellationToken).ConfigureAwait(false);
            string executable = Environment.ProcessPath ?? string.Empty;

            Type? shellType = Type.GetTypeFromProgID("WScript.Shell");
            if (shellType is null)
            {
                return null;
            }

            dynamic shell = Activator.CreateInstance(shellType)!;
            dynamic shortcut = shell.CreateShortcut(shortcutPath);
            shortcut.TargetPath = executable;
            shortcut.Arguments = $"--open \"{item.Source}\"";
            shortcut.WorkingDirectory = AppContext.BaseDirectory;
            shortcut.Description = item.Title;
            if (!string.IsNullOrEmpty(iconPath))
            {
                shortcut.IconLocation = iconPath;
            }

            shortcut.Save();
            return shortcutPath;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private async Task<string> PrepareIconAsync(WebItem item, CancellationToken cancellationToken)
    {
        string icon = _favicons.GetTrayCompatibleIcon(item.Source);
        if (!string.IsNullOrEmpty(icon))
        {
            return icon;
        }

        string downloaded = await _favicons.GetOrCreateAsync(item.Source, cancellationToken: cancellationToken).ConfigureAwait(false);
        return downloaded.EndsWith(".ico", StringComparison.OrdinalIgnoreCase) ? downloaded : string.Empty;
    }

    private static string MakeSafeFileName(string title, int maxLength)
    {
        string fallback = string.IsNullOrWhiteSpace(title) ? "Sitio web" : title;
        var invalid = Path.GetInvalidFileNameChars();
        var builder = new StringBuilder(fallback.Length);
        foreach (char character in fallback)
        {
            builder.Append(invalid.Contains(character) ? '_' : character);
        }

        string result = builder.ToString().Trim();
        if (result.Length == 0)
        {
            result = "Sitio web";
        }

        return result.Length > maxLength ? result[..maxLength] : result;
    }
}
