using System.Runtime.InteropServices;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Windows.Graphics;

namespace Nexum.Helpers;

/// <summary>
/// Coloca las ventanas junto a la bandeja del sistema y al puntero. La aplicación vive en la
/// esquina inferior derecha de la pantalla, así que el cálculo se hace sobre el área de trabajo
/// del monitor que contiene el cursor, respetando el escalado por monitor.
/// </summary>
public static class WindowPlacement
{
    private const int MonitorDefaultToNearest = 2;

    /// <summary>
    /// Sitúa la ventana en la esquina inferior derecha del área de trabajo, con los márgenes
    /// configurados respecto a la barra de tareas. Si el monitor no se puede resolver, no se mueve.
    /// </summary>
    public static void PlaceNearTray(Window window, double widthDip, double heightDip, int rightMargin, int bottomMargin)
    {
        var workArea = GetWorkArea(GetCursorPosition());
        if (workArea is null)
        {
            return;
        }

        double scale = GetScale(window);
        int width = (int)Math.Round(widthDip * scale);
        int height = (int)Math.Round(heightDip * scale);
        int x = workArea.Value.X + workArea.Value.Width - width - (int)Math.Round(rightMargin * scale);
        int y = workArea.Value.Y + workArea.Value.Height - height - (int)Math.Round(bottomMargin * scale);

        Apply(window, x, y, width, height);
    }

    /// <summary>Aplica tamaño en unidades lógicas y posición en píxeles físicos.</summary>
    public static void Apply(Window window, int x, int y, int widthPixels, int heightPixels)
    {
        window.AppWindow.MoveAndResize(new RectInt32(x, y, widthPixels, heightPixels));
    }

    /// <summary>
    /// Coloca la ventana en la esquina indicada del monitor donde está el cursor. Se usa cuando
    /// una esquina activa abre la ventana principal o la última utilizada.
    /// </summary>
    public static void PlaceAtCorner(Window window, Nexum.Models.HotCorner corner, double widthDip, double heightDip, int margin = 8)
    {
        var area = GetWorkArea(GetCursorPosition());
        if (area is null)
        {
            return;
        }

        double scale = GetScale(window);
        int width = (int)Math.Round(widthDip * scale);
        int height = (int)Math.Round(heightDip * scale);
        int scaledMargin = (int)Math.Round(margin * scale);

        int x = corner switch
        {
            Nexum.Models.HotCorner.TopRight => area.Value.X + area.Value.Width - width - scaledMargin,
            Nexum.Models.HotCorner.BottomLeft => area.Value.X + scaledMargin,
            Nexum.Models.HotCorner.BottomRight => area.Value.X + area.Value.Width - width - scaledMargin,
            _ => area.Value.X + scaledMargin
        };

        int y = corner switch
        {
            Nexum.Models.HotCorner.BottomLeft => area.Value.Y + area.Value.Height - height - scaledMargin,
            Nexum.Models.HotCorner.BottomRight => area.Value.Y + area.Value.Height - height - scaledMargin,
            _ => area.Value.Y + scaledMargin
        };

        Apply(window, x, y, width, height);
    }

    /// <summary>
    /// Coloca la ventana en cascada dentro del área de trabajo del monitor del cursor. Cada
    /// ventana nueva se desplaza un paso en diagonal respecto a la anterior para que el borde
    /// de las ventanas ya abiertas siga siendo visible y se pueda cambiar entre ellas.
    /// </summary>
    /// <param name="window">Ventana a colocar.</param>
    /// <param name="widthDip">Ancho en unidades lógicas.</param>
    /// <param name="heightDip">Alto en unidades lógicas.</param>
    /// <param name="index">Número de ventanas ya abiertas; define el desplazamiento acumulado.</param>
    /// <param name="offset">Desplazamiento en unidades lógicas de cada paso.</param>
    /// <param name="margin">Margen respecto al borde del área de trabajo.</param>
    public static void PlaceCascaded(Window window, double widthDip, double heightDip, int index, int offset = 28, int margin = 12)
    {
        var area = GetWorkArea(GetCursorPosition());
        if (area is null)
        {
            return;
        }

        double scale = GetScale(window);
        int width = (int)Math.Round(widthDip * scale);
        int height = (int)Math.Round(heightDip * scale);
        int step = (int)Math.Round(offset * scale);
        int scaledMargin = (int)Math.Round(margin * scale);

        var (x, y) = ResolveCascadeOrigin(area.Value, width, height, index, step, scaledMargin);
        Apply(window, x, y, width, height);
    }

    /// <summary>
    /// Calcula el origen de una ventana dentro de una cascada y reinicia el ciclo cuando ya no cabe
    /// otro escalón. Es una función pura para poder probar la colocación sin crear ventanas.
    /// </summary>
    /// <param name="area">Área de trabajo del monitor, en píxeles físicos.</param>
    /// <param name="width">Ancho de la ventana, en píxeles físicos.</param>
    /// <param name="height">Alto de la ventana, en píxeles físicos.</param>
    /// <param name="index">Número de ventanas ya abiertas.</param>
    /// <param name="step">Desplazamiento de cada escalón, en píxeles físicos.</param>
    /// <param name="margin">Margen respecto al borde del área de trabajo.</param>
    /// <returns>Esquina superior izquierda de la ventana.</returns>
    public static (int X, int Y) ResolveCascadeOrigin(RectInt32 area, int width, int height, int index, int step, int margin)
    {
        if (step <= 0 || width >= area.Width || height >= area.Height)
        {
            return (area.X + margin, area.Y + margin);
        }

        int maxStepsX = Math.Max(0, (area.Width - width - 2 * margin) / step);
        int maxStepsY = Math.Max(0, (area.Height - height - 2 * margin) / step);
        int maxSteps = Math.Min(maxStepsX, maxStepsY);
        int steps = maxSteps > 0 ? Math.Max(0, index) % (maxSteps + 1) : 0;

        return (area.X + margin + steps * step, area.Y + margin + steps * step);
    }

    /// <summary>Centra la ventana en el área de trabajo del monitor actual.</summary>
    public static void Center(Window window, double widthDip, double heightDip)
    {
        var area = GetWorkArea(GetCursorPosition());
        if (area is null)
        {
            return;
        }

        double scale = GetScale(window);
        int width = (int)Math.Round(widthDip * scale);
        int height = (int)Math.Round(heightDip * scale);
        int x = area.Value.X + Math.Max(0, (area.Value.Width - width) / 2);
        int y = area.Value.Y + Math.Max(0, (area.Value.Height - height) / 2);

        Apply(window, x, y, width, height);
    }

    public static double GetScale(Window window)
    {
        try
        {
            nint hwnd = WinRT.Interop.WindowNative.GetWindowHandle(window);
            uint dpi = GetDpiForWindow(hwnd);
            return dpi == 0 ? 1.0 : dpi / 96.0;
        }
        catch (Exception)
        {
            return 1.0;
        }
    }

    /// <summary>Tamaño del área de trabajo en píxeles físicos.</summary>
    public static RectInt32? GetWorkArea(POINT point)
    {
        nint monitor = MonitorFromPoint(point, MonitorDefaultToNearest);
        if (monitor == 0)
        {
            return null;
        }

        var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
        if (!GetMonitorInfo(monitor, ref info))
        {
            return null;
        }

        var work = info.rcWork;
        return new RectInt32(work.Left, work.Top, work.Right - work.Left, work.Bottom - work.Top);
    }

    public static POINT GetCursorPosition()
    {
        return GetCursorPos(out var point) ? point : new POINT { X = 0, Y = 0 };
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct POINT
    {
        public int X;
        public int Y;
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
    private static extern bool GetCursorPos(out POINT point);

    [DllImport("user32.dll")]
    private static extern nint MonitorFromPoint(POINT point, int flags);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool GetMonitorInfo(nint monitor, ref MONITORINFO info);

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(nint hwnd);
}
