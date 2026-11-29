using Microsoft.Web.WebView2.Core;

namespace Nexum.Helpers;

/// <summary>Clase de fallo de una navegación, según lo que el usuario puede hacer al respecto.</summary>
public enum NavigationErrorClass
{
    /// <summary>No hubo error.</summary>
    None = 0,

    /// <summary>Fallo pasajero: la red se cayó un momento o el servidor no respondió a tiempo.</summary>
    Transient,

    /// <summary>El certificado del servidor no se pudo verificar.</summary>
    Certificate,

    /// <summary>El servidor pide credenciales, propio o del proxy corporativo.</summary>
    Authentication,

    /// <summary>Fallo que no se resuelve reintentando: esquema no soportado, redirección rota, política.</summary>
    Permanent
}

/// <summary>
/// Traduce el estado de error del motor a una clase de fallo y a la clave de texto que se muestra.
/// Es una función pura: no toca el motor ni la interfaz, de modo que se puede probar con cualquier
/// combinación de estados sin abrir una ventana.
/// </summary>
public static class NavigationErrorClassifier
{
    public static NavigationErrorClass Classify(CoreWebView2WebErrorStatus status) => status switch
    {
        // Errores de red que suelen resolverse solos con un segundo intento.
        CoreWebView2WebErrorStatus.Timeout => NavigationErrorClass.Transient,
        CoreWebView2WebErrorStatus.ConnectionReset => NavigationErrorClass.Transient,
        CoreWebView2WebErrorStatus.ConnectionAborted => NavigationErrorClass.Transient,
        CoreWebView2WebErrorStatus.CannotConnect => NavigationErrorClass.Transient,
        CoreWebView2WebErrorStatus.HostNameNotResolved => NavigationErrorClass.Transient,
        CoreWebView2WebErrorStatus.Disconnected => NavigationErrorClass.Transient,
        CoreWebView2WebErrorStatus.RedirectFailed => NavigationErrorClass.Transient,
        CoreWebView2WebErrorStatus.UnexpectedError => NavigationErrorClass.Transient,
        CoreWebView2WebErrorStatus.ServerUnreachable => NavigationErrorClass.Transient,
        CoreWebView2WebErrorStatus.ErrorHttpInvalidServerResponse => NavigationErrorClass.Transient,
        CoreWebView2WebErrorStatus.Unknown => NavigationErrorClass.Transient,

        // Fallos de TLS: no se reintentan a ciegas, necesitan una decisión del usuario.
        CoreWebView2WebErrorStatus.CertificateCommonNameIsIncorrect => NavigationErrorClass.Certificate,
        CoreWebView2WebErrorStatus.CertificateExpired => NavigationErrorClass.Certificate,
        CoreWebView2WebErrorStatus.ClientCertificateContainsErrors => NavigationErrorClass.Certificate,
        CoreWebView2WebErrorStatus.CertificateRevoked => NavigationErrorClass.Certificate,
        CoreWebView2WebErrorStatus.CertificateIsInvalid => NavigationErrorClass.Certificate,

        // El servidor o el proxy piden credenciales. Reintentar no aporta nada.
        CoreWebView2WebErrorStatus.ValidAuthenticationCredentialsRequired => NavigationErrorClass.Authentication,
        CoreWebView2WebErrorStatus.ValidProxyAuthenticationRequired => NavigationErrorClass.Authentication,

        _ => NavigationErrorClass.Permanent
    };

    /// <summary>
    /// Verdadero solo para los fallos que tiene sentido reintentar. Los de certificado, los de
    /// credenciales y los permanentes se quedan como están: reintentarlos oculta el problema real.
    /// </summary>
    public static bool IsRetryable(CoreWebView2WebErrorStatus status) =>
        Classify(status) == NavigationErrorClass.Transient;

    /// <summary>Clave del texto que explica el fallo en la página de error.</summary>
    public static string MessageKey(CoreWebView2WebErrorStatus status) => Classify(status) switch
    {
        NavigationErrorClass.Transient => "ErrorTransientMessage",
        NavigationErrorClass.Certificate => "ErrorCertificateMessage",
        NavigationErrorClass.Authentication => "ErrorAuthMessage",
        _ => "PageNotFoundMessage"
    };
}
