using System.Runtime.InteropServices;
using Microsoft.UI.Dispatching;
using Nexum.Helpers;
using Nexum.Models;

namespace Nexum.Services;

/// <summary>
/// Vigila la proximidad del cursor a la esquina configurada. Usa sondeo periódico en lugar de un
/// hook global: no es intrusivo, se puede suspender en cualquier momento y su consumo es
/// despreciable. Exige permanencia para evitar disparos al pasar por la esquina.
/// </summary>
public sealed class HotCornerService : IDisposable
{
    private const int ZonePixels = 12;
    private const int DwellMilliseconds = 250;
    private const int PollMilliseconds = 120;

    private readonly Settings _settings;
    private readonly LogService? _log;
    private readonly Microsoft.UI.Dispatching.DispatcherQueueTimer _timer;
    private HotCorner _currentCorner = HotCorner.None;
    private DateTimeOffset _enteredAt;
    private bool _triggered;
    private bool _disposed;

    public HotCornerService(Settings settings, DispatcherQueue dispatcher, LogService? log = null)
    {
        _settings = settings;
        _log = log;

        if (dispatcher is null)
        {
            throw new ArgumentNullException(nameof(dispatcher));
        }

        // El temporizador se crea sobre la cola del hilo de interfaz que se recibe, de modo que las
        // comprobaciones del cursor y el aviso a las ventanas ocurren siempre en ese hilo.
        _timer = dispatcher.CreateTimer();
        _timer.Interval = TimeSpan.FromMilliseconds(PollMilliseconds);
        _timer.Tick += OnTick;
    }

    /// <summary>Se dispara cuando el cursor permanece en la esquina el tiempo suficiente.</summary>
    public event Action<HotCorner>? Activated;

    public HotCorner ConfiguredCorner =>
        Enum.TryParse<HotCorner>(_settings.HotCorner, ignoreCase: true, out var corner) ? corner : HotCorner.None;

    public bool IsEnabled => _settings.HotCornersEnabled && ConfiguredCorner != HotCorner.None;

    /// <summary>Aplica el estado actual de las preferencias: arranca, detiene o reinicia el vigilante.</summary>
    public void Refresh()
    {
        ResetState();

        if (IsEnabled)
        {
            if (!_timer.IsRunning)
            {
                _timer.Start();
            }

            _log?.Info($"Esquinas activas: esquina={ConfiguredCorner}, objetivo={_settings.HotCornerTarget}.");
        }
        else
        {
            _timer.Stop();
            _log?.Info("Esquinas activas desactivadas.");
        }
    }

    private void OnTick(Microsoft.UI.Dispatching.DispatcherQueueTimer sender, object args)
    {
        if (_disposed || !IsEnabled)
        {
            return;
        }

        var point = WindowPlacement.GetCursorPosition();
        var area = WindowPlacement.GetWorkArea(point);
        if (area is null)
        {
            ResetState();
            return;
        }

        HotCorner corner = DetectCorner(point, area.Value, ConfiguredCorner);
        if (corner == HotCorner.None)
        {
            ResetState();
            return;
        }

        if (corner != _currentCorner)
        {
            _currentCorner = corner;
            _enteredAt = DateTimeOffset.UtcNow;
            _triggered = false;
            return;
        }

        if (_triggered || IsForegroundFullScreen())
        {
            return;
        }

        if ((DateTimeOffset.UtcNow - _enteredAt).TotalMilliseconds < DwellMilliseconds)
        {
            return;
        }

        _triggered = true;
        _log?.Info($"Activando la esquina {corner}.");
        Activated?.Invoke(corner);
    }

    private void ResetState()
    {
        _currentCorner = HotCorner.None;
        _triggered = false;
    }

    /// <summary>
    /// Comprueba la esquina activa sobre el área de trabajo del monitor. La zona se mide contra
    /// el borde del área útil, no contra el borde físico, para no chocar con la barra de tareas.
    /// </summary>
    public static HotCorner DetectCorner(WindowPlacement.POINT point, Windows.Graphics.RectInt32 area, HotCorner configured)
    {
        if (configured == HotCorner.None)
        {
            return HotCorner.None;
        }

        bool left = point.X <= area.X + ZonePixels;
        bool right = point.X >= area.X + area.Width - ZonePixels;
        bool top = point.Y <= area.Y + ZonePixels;
        bool bottom = point.Y >= area.Y + area.Height - ZonePixels;

        bool inCorner = configured switch
        {
            HotCorner.TopLeft => left && top,
            HotCorner.TopRight => right && top,
            HotCorner.BottomLeft => left && bottom,
            HotCorner.BottomRight => right && bottom,
            _ => false
        };

        return inCorner ? configured : HotCorner.None;
    }

    /// <summary>
    /// Evita abrir ventanas mientras otra aplicación está en pantalla completa (juegos, vídeo),
    /// que es cuando una aparición inesperada resulta más molesta.
    /// </summary>
    private static bool IsForegroundFullScreen()
    {
        nint foreground = GetForegroundWindow();
        if (foreground == 0)
        {
            return false;
        }

        GetWindowThreadProcessId(foreground, out uint processId);
        if (processId == (uint)Environment.ProcessId)
        {
            return false;
        }

        if (!GetWindowRect(foreground, out var rect))
        {
            return false;
        }

        nint monitor = MonitorFromWindow(foreground, 2);
        if (monitor == 0)
        {
            return false;
        }

        var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
        if (!GetMonitorInfo(monitor, ref info))
        {
            return false;
        }

        return rect.Left <= info.rcMonitor.Left &&
               rect.Top <= info.rcMonitor.Top &&
               rect.Right >= info.rcMonitor.Right &&
               rect.Bottom >= info.rcMonitor.Bottom;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _timer.Stop();
        _timer.Tick -= OnTick;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MONITORINFO
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public uint dwFlags;
    }

    [DllImport("user32.dll")]
    private static extern nint GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(nint hwnd, out uint processId);

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(nint hwnd, out RECT rect);

    [DllImport("user32.dll")]
    private static extern nint MonitorFromWindow(nint hwnd, int flags);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool GetMonitorInfo(nint monitor, ref MONITORINFO info);
}
