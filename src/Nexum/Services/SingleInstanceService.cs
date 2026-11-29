using System.IO.Pipes;
using System.Threading;
using Nexum.Platform;

namespace Nexum.Services;

/// <summary>
/// Garantiza una única instancia por sesión de Windows. La primera instancia escucha en una tubería
/// con nombre; las siguientes envían sus argumentos y terminan, de modo que abrir un acceso directo
/// reutiliza la ventana y el icono de bandeja ya existentes.
/// </summary>
public sealed class SingleInstanceService : IDisposable
{
    private const char Separator = '\u001f';

    private readonly Mutex _mutex;
    private readonly string _mutexName;
    private readonly string _pipeName;
    private readonly CancellationTokenSource _cancellation = new();
    private readonly Thread? _serverThread;
    private bool _disposed;

    public SingleInstanceService()
        : this(AppIdentity.Channel)
    {
    }

    /// <summary>
    /// Crea el servicio en el canal indicado. El canal separa la instancia empaquetada de la portable:
    /// sin él, abrir una copia cerraría la otra y se perderían sus ventanas y su icono de bandeja.
    /// </summary>
    public SingleInstanceService(string channel)
    {
        Channel = string.IsNullOrWhiteSpace(channel) ? "desktop" : channel;
        (_mutexName, _pipeName) = BuildNames(Channel);

        _mutex = new Mutex(initiallyOwned: true, _mutexName, out bool createdNew);
        IsFirstInstance = createdNew;

        if (IsFirstInstance)
        {
            _serverThread = new Thread(ServerLoop)
            {
                IsBackground = true,
                Name = _mutexName
            };
            _serverThread.Start();
        }
    }

    /// <summary>
    /// Nombres de mutex y tubería para un canal. Es una función pura para poder comprobar que los dos
    /// canales no colisionan sin abrir recursos del sistema.
    /// </summary>
    /// <param name="channel">Canal de ejecución: <c>packaged</c> o <c>desktop</c>.</param>
    public static (string MutexName, string PipeName) BuildNames(string channel)
    {
        string suffix = string.IsNullOrWhiteSpace(channel) ? "desktop" : channel;
        return (
            $@"Local\{AppIdentity.DataFolderName}.SingleInstance.{suffix}",
            $"{AppIdentity.DataFolderName}.Instance.{suffix}");
    }

    /// <summary>Canal de ejecución con el que se creó el servicio.</summary>
    public string Channel { get; }

    public bool IsFirstInstance { get; }

    /// <summary>Argumentos recibidos de otra instancia, ya en el hilo de escucha.</summary>
    public event Action<string[]>? CommandReceived;

    /// <summary>
    /// Envía los argumentos a la instancia existente. Devuelve falso si no hay servidor disponible
    /// (por ejemplo, si la instancia anterior se está cerrando).
    /// </summary>
    public bool TrySendToExisting(IEnumerable<string> arguments)
    {
        try
        {
            using var client = new NamedPipeClientStream(".", _pipeName, PipeDirection.Out);
            client.Connect(1500);
            using var writer = new StreamWriter(client) { AutoFlush = true };
            writer.WriteLine(string.Join(Separator, arguments));
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private void ServerLoop()
    {
        while (!_cancellation.IsCancellationRequested)
        {
            try
            {
                using var server = new NamedPipeServerStream(
                    _pipeName,
                    PipeDirection.In,
                    1,
                    PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous);

                server.WaitForConnectionAsync(_cancellation.Token).GetAwaiter().GetResult();
                using var reader = new StreamReader(server);
                string? line = reader.ReadLine();
                if (!string.IsNullOrWhiteSpace(line))
                {
                    string[] arguments = line.Split(Separator, StringSplitOptions.RemoveEmptyEntries);
                    CommandReceived?.Invoke(arguments);
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception)
            {
                // Una conexión rota no debe terminar el servidor.
                Thread.Sleep(250);
            }
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _cancellation.Cancel();

        try
        {
            // Desbloquea la espera de conexión para que el hilo pueda terminar.
            using var wake = new NamedPipeClientStream(".", _pipeName, PipeDirection.Out);
            wake.Connect(200);
        }
        catch (Exception)
        {
            // Si no hay servidor que despertar, el hilo es de fondo y no impide cerrar.
        }

        if (IsFirstInstance)
        {
            try
            {
                _mutex.ReleaseMutex();
            }
            catch (ApplicationException)
            {
                // El mutex ya no pertenece a este hilo.
            }
        }

        _mutex.Dispose();
        _cancellation.Dispose();
    }
}
