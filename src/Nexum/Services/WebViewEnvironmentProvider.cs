using Microsoft.Web.WebView2.Core;
using Nexum.Properties;

namespace Nexum.Services;

/// <summary>
/// Crea y conserva el entorno del motor WebView2. Todas las ventanas comparten un único entorno sobre
/// la misma carpeta de datos: crear uno por ventana multiplica objetos nativos, trabajo de arranque del
/// motor y bloqueos sobre el perfil, sin aportar nada, porque el perfil ya es común.
/// </summary>
public sealed class WebViewEnvironmentProvider : IDisposable
{
    private readonly PathService _paths;
    private readonly AppConfiguration _configuration;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private Task<CoreWebView2Environment>? _environment;
    private bool _disposed;

    public WebViewEnvironmentProvider(PathService paths, AppConfiguration configuration)
    {
        _paths = paths;
        _configuration = configuration;
    }

    /// <summary>
    /// Devuelve el entorno compartido, creándolo la primera vez. Si la creación falló en un intento
    /// anterior, se vuelve a intentar: el fallo típico (runtime ausente o perfil bloqueado) puede
    /// resolverse sin reiniciar la aplicación.
    /// </summary>
    public async Task<CoreWebView2Environment> GetAsync()
    {
        Task<CoreWebView2Environment>? cached = Volatile.Read(ref _environment);
        if (cached is { IsFaulted: false, IsCanceled: false })
        {
            return await cached;
        }

        await _gate.WaitAsync().ConfigureAwait(true);
        try
        {
            if (_environment is null || _environment.IsFaulted || _environment.IsCanceled)
            {
                _environment = CreateAsync();
            }

            return await _environment;
        }
        finally
        {
            _gate.Release();
        }
    }

    private Task<CoreWebView2Environment> CreateAsync()
    {
        // El perfil del motor vive dentro de la carpeta de datos de la aplicación. Es obligatorio en
        // modo empaquetado: la ruta por defecto queda fuera de la carpeta local del paquete y Windows
        // puede impedir que el motor escriba en ella.
        string userDataFolder = _paths.WebViewDataDirectory;
        Directory.CreateDirectory(userDataFolder);

        var options = new CoreWebView2EnvironmentOptions
        {
            AdditionalBrowserArguments = _configuration.CoreWebView.AdditionalBrowserArguments
        };

        return CoreWebView2Environment.CreateWithOptionsAsync(null, userDataFolder, options).AsTask();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _gate.Dispose();
    }
}
