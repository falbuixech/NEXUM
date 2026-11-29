using Microsoft.Web.WebView2.Core;

namespace Nexum.Helpers;

/// <summary>Acción que toca tomar tras un fallo de navegación.</summary>
public enum NavigationRetryAction
{
    /// <summary>No se reintenta: se muestra la página de error.</summary>
    None = 0,

    /// <summary>Se repite la misma dirección.</summary>
    RetrySame,

    /// <summary>Se repite la dirección sin esquema, esta vez por HTTP.</summary>
    RetryHttp
}

/// <summary>
/// Política de reintento de una navegación fallida. Es pura a propósito: recibe el estado del motor,
/// los intentos ya hechos y si la dirección se completó con un esquema supuesto, y decide qué hacer.
/// Así el comportamiento se puede probar sin red, sin motor y sin ventanas.
/// </summary>
public static class NavigationRetryPolicy
{
    /// <summary>Intentos totales permitidos, contando el primero. Dos reintentos bastan en intranet.</summary>
    public const int MaxAttempts = 3;

    /// <summary>
    /// Decide el siguiente paso.
    /// </summary>
    /// <param name="status">Estado de error notificado por el motor.</param>
    /// <param name="attemptsMade">Intentos ya realizados, empezando en uno tras la primera navegación.</param>
    /// <param name="schemeWasGuessed">
    /// Verdadero si el usuario escribió un nombre sin esquema y la aplicación eligió HTTPS. En ese caso,
    /// un fallo de conexión puede significar que el sitio solo escucha en HTTP.
    /// </param>
    public static NavigationRetryAction Decide(
        CoreWebView2WebErrorStatus status,
        int attemptsMade,
        bool schemeWasGuessed)
    {
        if (attemptsMade >= MaxAttempts)
        {
            return NavigationRetryAction.None;
        }

        if (!NavigationErrorClassifier.IsRetryable(status))
        {
            return NavigationRetryAction.None;
        }

        // Un fallo de conexión con esquema supuesto suele ser un sitio HTTP: se prueba una sola vez.
        if (schemeWasGuessed && attemptsMade == 1 && IsSchemeFailure(status))
        {
            return NavigationRetryAction.RetryHttp;
        }

        return NavigationRetryAction.RetrySame;
    }

    /// <summary>
    /// Espera antes del siguiente intento, en milisegundos. Crece con cada intento para dejar que la
    /// red se recupere, sin llegar a hacer esperar al usuario más de lo razonable.
    /// </summary>
    public static int DelayMilliseconds(int attemptsMade) => attemptsMade switch
    {
        <= 1 => 400,
        2 => 1200,
        _ => 0
    };

    /// <summary>
    /// Fallos que, con un esquema supuesto, apuntan a que el servidor habla HTTP y no HTTPS: no se
    /// pudo negociar TLS o la conexión se rechazó en el puerto seguro.
    /// </summary>
    private static bool IsSchemeFailure(CoreWebView2WebErrorStatus status) => status switch
    {
        CoreWebView2WebErrorStatus.CannotConnect => true,
        CoreWebView2WebErrorStatus.ConnectionReset => true,
        CoreWebView2WebErrorStatus.ConnectionAborted => true,
        CoreWebView2WebErrorStatus.ServerUnreachable => true,
        CoreWebView2WebErrorStatus.Timeout => true,
        _ => false
    };
}
