namespace Nexum.Helpers;

/// <summary>
/// Utilidades de origen. Un permiso o una confianza de certificado pertenecen a un sitio, no a una
/// ruta concreta: guardarlos por URL completa hacía que la misma decisión se pidiera otra vez al
/// cambiar de página dentro de la misma aplicación.
/// </summary>
public static class Origins
{
    /// <summary>
    /// Devuelve el origen en la forma canónica <c>esquema://host[:puerto]</c>. Si la cadena no es una
    /// dirección absoluta, la devuelve tal cual para no perder información al guardarla.
    /// </summary>
    public static string FromUri(string? uri)
    {
        if (string.IsNullOrWhiteSpace(uri))
        {
            return string.Empty;
        }

        if (!Uri.TryCreate(uri, UriKind.Absolute, out var parsed))
        {
            return uri.Trim();
        }

        // Uri.Authority incluye el puerto solo cuando no es el predeterminado del esquema, que es
        // justo la granularidad que se necesita para distinguir dos servicios del mismo host.
        return $"{parsed.Scheme}://{parsed.Authority}";
    }

    /// <summary>Verdadero cuando el esquema pertenece a la web y admite permisos y certificados.</summary>
    public static bool IsWebUri(string? uri) =>
        Uri.TryCreate(uri, UriKind.Absolute, out var parsed) &&
        (parsed.Scheme == Uri.UriSchemeHttp || parsed.Scheme == Uri.UriSchemeHttps);

    /// <summary>
    /// Cambia la dirección al mismo destino por HTTP. Se usa cuando se supuso HTTPS y el error sugiere
    /// que el sitio solo escucha en claro.
    /// </summary>
    public static string? ToHttp(string? uri)
    {
        if (!Uri.TryCreate(uri, UriKind.Absolute, out var parsed) || parsed.Scheme != Uri.UriSchemeHttps)
        {
            return null;
        }

        var builder = new UriBuilder(parsed) { Scheme = Uri.UriSchemeHttp, Port = -1 };
        return builder.Uri.AbsoluteUri;
    }
}
