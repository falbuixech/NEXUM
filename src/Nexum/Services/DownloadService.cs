using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.UI.Dispatching;
using Microsoft.Web.WebView2.Core;
using Nexum.Localization;
using Windows.Foundation;

namespace Nexum.Services;

/// <summary>Estado de una descarga tal y como lo muestra la interfaz.</summary>
public enum DownloadStatus
{
    InProgress,
    Paused,
    Completed,
    Canceled,
    Interrupted
}

/// <summary>
/// Una descarga concreta. Conserva la operación del motor para poder pausarla, reanudarla o
/// cancelarla desde la página de descargas, y expone solo lo que la vista necesita.
/// </summary>
public sealed class DownloadItemViewModel : ObservableObject
{
    private readonly CoreWebView2DownloadOperation _operation;
    private bool _paused;
    private bool _canceled;
    private string _fileName;
    private string _filePath;
    private double _progress;
    private string _sizeText = string.Empty;
    private DownloadStatus _status;

    public DownloadItemViewModel(CoreWebView2DownloadOperation operation)
    {
        _operation = operation;
        _fileName = Path.GetFileName(operation.ResultFilePath);
        _filePath = operation.ResultFilePath;
        _status = DownloadStatus.InProgress;
        UpdateProgress();
        UpdateState();
    }

    /// <summary>Nombre del archivo que verá el usuario.</summary>
    public string FileName
    {
        get => _fileName;
        private set => SetProperty(ref _fileName, value);
    }

    /// <summary>Ruta completa del archivo descargado.</summary>
    public string FilePath
    {
        get => _filePath;
        private set => SetProperty(ref _filePath, value);
    }

    /// <summary>Progreso entre cero y uno, listo para la barra.</summary>
    public double Progress
    {
        get => _progress;
        private set => SetProperty(ref _progress, value);
    }

    /// <summary>Texto con los megabytes recibidos y el total, cuando el sitio los declara.</summary>
    public string SizeText
    {
        get => _sizeText;
        private set => SetProperty(ref _sizeText, value);
    }

    public DownloadStatus Status
    {
        get => _status;
        private set
        {
            if (SetProperty(ref _status, value))
            {
                OnPropertyChanged(nameof(StatusText));
                OnPropertyChanged(nameof(IsActive));
                OnPropertyChanged(nameof(CanPause));
                OnPropertyChanged(nameof(CanResume));
                OnPropertyChanged(nameof(CanCancel));
                OnPropertyChanged(nameof(CanOpen));
            }
        }
    }

    public string StatusText => Status switch
    {
        DownloadStatus.Paused => Loc.Get("DownloadPaused"),
        DownloadStatus.Completed => Loc.Get("DownloadCompleted"),
        DownloadStatus.Canceled => Loc.Get("DownloadCanceled"),
        DownloadStatus.Interrupted => Loc.Get("DownloadInterrupted"),
        _ => Loc.Get("DownloadInProgress")
    };

    /// <summary>Verdadero mientras la descarga sigue viva y admite acciones.</summary>
    public bool IsActive => Status is DownloadStatus.InProgress or DownloadStatus.Paused;

    public bool CanPause => Status == DownloadStatus.InProgress && !_paused;

    public bool CanResume => Status == DownloadStatus.Paused;

    public bool CanCancel => IsActive;

    public bool CanOpen => Status == DownloadStatus.Completed && !string.IsNullOrEmpty(FilePath);

    /// <summary>Actualiza el progreso desde la operación del motor. Se llama en el hilo de interfaz.</summary>
    public void UpdateProgress()
    {
        long received = _operation.BytesReceived;
        long total = _operation.TotalBytesToReceive;

        Progress = total > 0 ? Math.Clamp((double)received / total, 0, 1) : 0;
        SizeText = total > 0
            ? $"{FormatSize(received)} / {FormatSize(total)}"
            : FormatSize(received);
    }

    /// <summary>Actualiza el estado y la ruta final. Se llama en el hilo de interfaz.</summary>
    public void UpdateState()
    {
        FileName = Path.GetFileName(_operation.ResultFilePath);
        FilePath = _operation.ResultFilePath;

        Status = MapStatus(_operation.State, _paused, _canceled);

        if (Status == DownloadStatus.Completed)
        {
            Progress = 1;
        }
    }

    /// <summary>
    /// Traduce el estado del motor al estado que se muestra. Es una función pura para poder probarla
    /// sin una descarga real: cuando el usuario cancela, el motor informa de una interrupción, y la
    /// cancelación debe ganar siempre a esa lectura para no mostrar «Interrumpida» tras pulsar Cancelar.
    /// </summary>
    /// <param name="state">Estado notificado por el motor de WebView2.</param>
    /// <param name="paused">Verdadero si el usuario pausó la descarga.</param>
    /// <param name="canceled">Verdadero si el usuario canceló la descarga.</param>
    public static DownloadStatus MapStatus(CoreWebView2DownloadState state, bool paused, bool canceled)
    {
        if (canceled)
        {
            return DownloadStatus.Canceled;
        }

        return state switch
        {
            CoreWebView2DownloadState.Completed => DownloadStatus.Completed,
            CoreWebView2DownloadState.Interrupted => DownloadStatus.Interrupted,
            _ => paused ? DownloadStatus.Paused : DownloadStatus.InProgress
        };
    }

    public void Pause()
    {
        try
        {
            _operation.Pause();
            _paused = true;
            Status = DownloadStatus.Paused;
        }
        catch (Exception)
        {
            // Si el motor ya terminó, la acción no tiene efecto.
        }
    }

    public void Resume()
    {
        try
        {
            _operation.Resume();
            _paused = false;
            Status = DownloadStatus.InProgress;
        }
        catch (Exception)
        {
            // Si la descarga no se puede reanudar, se mantiene el estado actual.
        }
    }

    /// <summary>
    /// Cancela la descarga en el motor. Es interna a propósito: la vista debe pasar por
    /// <see cref="DownloadService.Cancel(DownloadItemViewModel)"/>, que además suelta los
    /// controladores del motor y deja la fila visible con el estado «Cancelada».
    /// </summary>
    internal void Cancel()
    {
        // La marca se pone antes de llamar al motor: el evento de cambio de estado llega después y
        // debe encontrar la cancelación ya registrada para no sobrescribirla con «Interrumpida».
        _canceled = true;

        try
        {
            _operation.Cancel();
        }
        catch (Exception)
        {
            // Cancelar una descarga ya cerrada no es un error para el usuario.
        }

        Status = DownloadStatus.Canceled;
    }

    /// <summary>
    /// Verdadero mientras el estado siga cambiando. Cuando es falso la fila puede seguir en la lista,
    /// pero ya no hay nada que escuchar en el motor.
    /// </summary>
    public static bool ShouldKeepListening(DownloadStatus status) =>
        status is DownloadStatus.InProgress or DownloadStatus.Paused;

    /// <summary>Abre el archivo con la aplicación asociada, si todavía existe.</summary>
    public async void OpenFile()
    {
        try
        {
            if (!File.Exists(FilePath))
            {
                return;
            }

            var file = await global::Windows.Storage.StorageFile.GetFileFromPathAsync(FilePath);
            await global::Windows.System.Launcher.LaunchFileAsync(file);
        }
        catch (Exception)
        {
            // Abrir el archivo es una comodidad: si falla, el usuario puede ir a la carpeta.
        }
    }

    /// <summary>Abre la carpeta donde se guardó la descarga con el archivo seleccionado.</summary>
    public void OpenFolder()
    {
        try
        {
            string? folder = Path.GetDirectoryName(FilePath);
            if (!string.IsNullOrEmpty(folder) && Directory.Exists(folder))
            {
                _ = global::Windows.System.Launcher.LaunchFolderPathAsync(folder);
            }
        }
        catch (Exception)
        {
            // La carpeta puede haberse borrado: no hay nada que abrir.
        }
    }

    private static string FormatSize(long bytes)
    {
        if (bytes < 1024)
        {
            return $"{bytes} B";
        }

        double kilobytes = bytes / 1024.0;
        if (kilobytes < 1024)
        {
            return $"{kilobytes:0} kB";
        }

        double megabytes = kilobytes / 1024.0;
        return megabytes < 1024 ? $"{megabytes:0.0} MB" : $"{megabytes / 1024.0:0.00} GB";
    }
}

/// <summary>
/// Registro de descargas de la sesión. La ventana de navegación entrega cada operación del motor y
/// el servicio la sigue, notificando a la interfaz en el hilo correcto. La lista vive en memoria: las
/// descargas no sobreviven al cierre de la aplicación, igual que en el producto de referencia.
/// </summary>
public sealed class DownloadService
{
    /// <summary>
    /// Tope de filas terminadas que se conservan. Las descargas activas nunca se descartan: dejarían
    /// de verse mientras siguen en marcha, que es justo lo que el usuario no espera.
    /// </summary>
    public const int MaxFinishedDownloads = 100;

    private readonly DispatcherQueue _dispatcher;
    private readonly List<TrackedDownload> _tracked = [];

    public DownloadService(DispatcherQueue dispatcher)
    {
        _dispatcher = dispatcher;
    }

    public ObservableCollection<DownloadItemViewModel> Items { get; } = [];

    /// <summary>Empieza a seguir una descarga y la coloca la primera de la lista.</summary>
    public DownloadItemViewModel Track(CoreWebView2DownloadOperation operation)
    {
        var item = new DownloadItemViewModel(operation);

        // Los controladores se guardan en la entrada para poder desengancharlos cuando la descarga
        // termina: si se dejan, la operación mantiene viva la lista y el modelo de vista indefinidamente.
        TrackedDownload? entry = null;

        TypedEventHandler<CoreWebView2DownloadOperation, object> onProgress =
            (_, _) => _dispatcher.TryEnqueue(item.UpdateProgress);

        TypedEventHandler<CoreWebView2DownloadOperation, object> onState = (_, _) => _dispatcher.TryEnqueue(() =>
        {
            item.UpdateState();

            // Al llegar a un estado terminal se deja de escuchar, pero la fila se queda en la lista
            // para que el usuario vea el resultado y pueda abrir el archivo o su carpeta.
            if (entry is not null && !DownloadItemViewModel.ShouldKeepListening(item.Status))
            {
                StopListening(entry);
                TrimFinished();
            }
        });

        entry = new TrackedDownload(item, operation, onProgress, onState);
        operation.BytesReceivedChanged += onProgress;
        operation.StateChanged += onState;

        _tracked.Add(entry);
        Items.Insert(0, item);
        TrimFinished();

        return item;
    }

    /// <summary>
    /// Cancela una descarga concreta y deja de escucharla. La fila permanece en la lista mostrando el
    /// estado «Cancelada» hasta que el usuario limpie las terminadas.
    /// </summary>
    public void Cancel(DownloadItemViewModel item)
    {
        item.Cancel();

        var entry = Find(item);
        if (entry is not null)
        {
            StopListening(entry);
        }
    }

    /// <summary>Quita de la lista las descargas que ya no están activas.</summary>
    public void ClearCompleted()
    {
        foreach (var item in Items.Where(x => !x.IsActive).ToList())
        {
            var entry = Find(item);
            if (entry is not null)
            {
                Discard(entry);
            }
            else
            {
                Items.Remove(item);
            }
        }
    }

    /// <summary>
    /// Recorta solo las filas terminadas que superan el tope. Se aplica al añadir una descarga y
    /// después de cada finalización, de modo que una sesión larga no acumule entradas sin límite sin
    /// hacer desaparecer nada que siga en curso.
    /// </summary>
    private void TrimFinished()
    {
        int finished = _tracked.Count(x => !x.Item.IsActive);
        if (finished <= MaxFinishedDownloads)
        {
            return;
        }

        // Las más antiguas son las que están al principio de la lista de seguimiento.
        foreach (var entry in _tracked.Where(x => !x.Item.IsActive).Take(finished - MaxFinishedDownloads).ToList())
        {
            Discard(entry);
        }
    }

    private TrackedDownload? Find(DownloadItemViewModel item) =>
        _tracked.FirstOrDefault(x => ReferenceEquals(x.Item, item));

    /// <summary>Deja de escuchar el motor. La fila sigue visible con su último estado conocido.</summary>
    private void StopListening(TrackedDownload entry)
    {
        if (entry.IsListening)
        {
            try
            {
                entry.Operation.BytesReceivedChanged -= entry.OnProgress;
                entry.Operation.StateChanged -= entry.OnState;
            }
            catch (Exception)
            {
                // Si el motor ya destruyó la operación, los controladores desaparecen con ella.
            }

            entry.IsListening = false;
        }
    }

    /// <summary>Deja de escuchar y retira la fila de la lista visible.</summary>
    private void Discard(TrackedDownload entry)
    {
        StopListening(entry);
        _tracked.Remove(entry);
        Items.Remove(entry.Item);
    }

    /// <summary>Una descarga seguida junto con los controladores que hay que soltar al terminar.</summary>
    private sealed class TrackedDownload(
        DownloadItemViewModel item,
        CoreWebView2DownloadOperation operation,
        TypedEventHandler<CoreWebView2DownloadOperation, object> onProgress,
        TypedEventHandler<CoreWebView2DownloadOperation, object> onState)
    {
        public DownloadItemViewModel Item { get; } = item;

        public CoreWebView2DownloadOperation Operation { get; } = operation;

        public TypedEventHandler<CoreWebView2DownloadOperation, object> OnProgress { get; } = onProgress;

        public TypedEventHandler<CoreWebView2DownloadOperation, object> OnState { get; } = onState;

        /// <summary>Verdadero mientras los controladores estén suscritos a la operación del motor.</summary>
        public bool IsListening { get; set; } = true;
    }
}
