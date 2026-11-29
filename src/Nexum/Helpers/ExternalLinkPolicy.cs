namespace Nexum.Helpers;

/// <summary>
/// Política de apertura de enlaces externos. Una página puede pedir abrir una ventana nueva con
/// cualquier esquema, incluidos los que Windows resuelve con manejadores locales. Nexum solo acepta
/// direcciones web: cualquier otro esquema se descarta para que el contenido de un sitio no pueda
/// lanzar aplicaciones ni acceder al sistema de ficheros a través del navegador.
/// </summary>
public static class ExternalLinkPolicy
{
    /// <summary>
    /// Indica si una dirección puede abrirse fuera de la ventana actual. Solo se admiten los
    /// esquemas http y https; se rechazan los relativos, los vacíos y los que no son URL absoluta.
    /// </summary>
    /// <param name="uri">Dirección solicitada por la página.</param>
    /// <returns>Verdadero si la dirección es web y puede abrirse.</returns>
    public static bool IsAllowed(string? uri)
    {
        return Uri.TryCreate(uri, UriKind.Absolute, out var parsed)
            && (parsed.Scheme == Uri.UriSchemeHttp || parsed.Scheme == Uri.UriSchemeHttps);
    }
}
