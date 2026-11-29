using Microsoft.UI.Xaml;
using Nexum.Helpers;
using Nexum.Models;
using Nexum.Properties;
using Windows.Graphics;

namespace Nexum.Services;

/// <summary>
/// Gestiona los presets de tamaño y posición. Los presets viven en la base local, se siembran
/// cuatro de fábrica la primera vez y se aplican con anclaje relativo al área de trabajo del
/// monitor correspondiente, de modo que sobreviven a cambios de resolución y de DPI.
/// </summary>
public sealed class WindowPresetService
{
    private readonly DatabaseContext _context;
    private readonly AppConfiguration? _configuration;

    public WindowPresetService(DatabaseContext context)
        : this(context, null)
    {
    }

    public WindowPresetService(DatabaseContext context, AppConfiguration? configuration = null)
    {
        _context = context;
        _configuration = configuration;
        EnsureBuiltIns();
    }

    public IReadOnlyList<WindowPreset> GetAll()
    {
        return _context.WindowPresets
            .FindAll()
            .OrderBy(x => x.SortIndex)
            .ThenBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    public WindowPreset? Get(Guid? id)
    {
        return id.HasValue ? _context.WindowPresets.FindById(id.Value) : null;
    }

    /// <summary>
    /// Resuelve el preset aplicable: primero el asignado al sitio, después el preset por defecto
    /// de las preferencias. Devuelve nulo si no hay ninguno, en cuyo caso se usa el tamaño recordado.
    /// </summary>
    public WindowPreset? ResolveFor(WebItem? item, Settings settings)
    {
        var sitePreset = Get(item?.PresetId);
        if (sitePreset is not null)
        {
            return sitePreset;
        }

        if (Guid.TryParse(settings.DefaultWindowPresetId, out var defaultId))
        {
            return Get(defaultId);
        }

        return null;
    }

    public void Save(WindowPreset preset)
    {
        if (preset.Id == Guid.Empty)
        {
            preset.Id = Guid.NewGuid();
        }

        if (preset.SortIndex <= 0)
        {
            preset.SortIndex = _context.WindowPresets.Count() + 1;
        }

        _context.WindowPresets.Upsert(preset);
    }

    public bool Delete(Guid id)
    {
        var preset = _context.WindowPresets.FindById(id);
        if (preset is null || preset.IsBuiltIn)
        {
            return false;
        }

        return _context.WindowPresets.Delete(id);
    }

    /// <summary>Aplica tamaño y posición al monitor en el que se encuentra la ventana.</summary>
    public void Apply(Window window, WindowPreset preset)
    {
        var area = ResolveArea(window.AppWindow.Position);

        double scale = WindowPlacement.GetScale(window);
        var limits = ResolveLimits();

        // El tamaño se acota con los límites del catálogo, que son los mismos que aplica el
        // presentador de la ventana: así lo que anuncia el menú es lo que se obtiene.
        double widthDip = Math.Clamp(preset.Width, limits.MinWidth, limits.MaxWidth);
        double heightDip = Math.Clamp(preset.Height, limits.MinHeight, limits.MaxHeight);
        int width = Math.Clamp((int)Math.Round(widthDip * scale), 1, area.Width);
        int height = Math.Clamp((int)Math.Round(heightDip * scale), 1, area.Height);

        int x;
        int y;

        if (preset.Anchor == WindowAnchor.Custom && preset.CustomX.HasValue && preset.CustomY.HasValue)
        {
            x = preset.CustomX.Value;
            y = preset.CustomY.Value;
        }
        else
        {
            (x, y) = ResolveRect(preset, area, width, height);
        }

        x = Math.Clamp(x, area.X, Math.Max(area.X, area.X + area.Width - width));
        y = Math.Clamp(y, area.Y, Math.Max(area.Y, area.Y + area.Height - height));

        WindowPlacement.Apply(window, x, y, width, height);
    }

    /// <summary>
    /// Captura el tamaño y el sitio actuales de la ventana como geometría recordable. Devuelve nulo si
    /// la ventana aún no tiene un tamaño utilizable, caso que ocurre antes de la primera presentación.
    /// </summary>
    public WindowGeometry? CaptureGeometry(Window window)
    {
        var position = window.AppWindow.Position;
        return CaptureGeometry(
            position,
            window.AppWindow.Size,
            ResolveArea(position),
            WindowPlacement.GetScale(window));
    }

    /// <summary>
    /// Captura la geometría a partir de datos sueltos. Es una función pura, y por eso es la que se prueba:
    /// la conversión de posición a márgenes tiene una convención de signos que no puede quedar sin
    /// cubrir. Los márgenes se guardan en unidades lógicas, mientras que el tamaño ya lo está.
    /// </summary>
    public static WindowGeometry? CaptureGeometry(PointInt32 position, SizeInt32 size, RectInt32 area, double scale)
    {
        if (size.Width <= 0 || size.Height <= 0 || scale <= 0)
        {
            return null;
        }

        var anchor = ResolveNearestCorner(position, size, area);
        (int marginX, int marginY) = ResolveMargins(anchor, area, size, position);

        return new WindowGeometry
        {
            Width = Math.Round(size.Width / scale),
            Height = Math.Round(size.Height / scale),
            Anchor = anchor,
            MarginX = Math.Round(marginX / scale),
            MarginY = Math.Round(marginY / scale)
        };
    }

    /// <summary>
    /// Devuelve la ventana al tamaño y al sitio recordados. Reutiliza la aplicación de presets, que ya
    /// acota el resultado al área de trabajo: una geometría guardada en un monitor que ya no existe
    /// termina dentro de la pantalla en lugar de quedar perdida.
    /// </summary>
    public void ApplyGeometry(Window window, WindowGeometry geometry)
    {
        double scale = WindowPlacement.GetScale(window);
        Apply(window, geometry.ToPreset(scale));
    }

    /// <summary>
    /// Área de trabajo del monitor donde está la ventana. Si el punto no cae en ningún monitor se usa el
    /// del cursor y, como último recurso, un área de 1080p.
    /// </summary>
    private static RectInt32 ResolveArea(PointInt32 position)
    {
        return WindowPlacement.GetWorkArea(new WindowPlacement.POINT { X = position.X, Y = position.Y })
               ?? WindowPlacement.GetWorkArea(WindowPlacement.GetCursorPosition())
               ?? new RectInt32(0, 0, 1920, 1080);
    }

    /// <summary>
    /// Distancia desde cada borde de referencia hasta la ventana, en píxeles físicos y siempre positiva.
    /// Es la convención que espera <see cref="ResolveRect"/>: los márgenes se suman por la izquierda y
    /// por arriba y se restan por la derecha y por abajo.
    /// </summary>
    private static (int X, int Y) ResolveMargins(WindowAnchor anchor, RectInt32 area, SizeInt32 size, PointInt32 position)
    {
        int marginX = anchor is WindowAnchor.TopRight or WindowAnchor.BottomRight
            ? area.X + area.Width - size.Width - position.X
            : position.X - area.X;

        int marginY = anchor is WindowAnchor.BottomLeft or WindowAnchor.BottomRight
            ? area.Y + area.Height - size.Height - position.Y
            : position.Y - area.Y;

        return (marginX, marginY);
    }

    /// <summary>
    /// Calcula la esquina superior izquierda del rectángulo según el anclaje y los márgenes.
    /// Es una función pura para poder probar la colocación sin crear ventanas.
    /// </summary>
    public static (int X, int Y) ResolveRect(WindowPreset preset, RectInt32 area, int width, int height)
    {
        return preset.Anchor switch
        {
            WindowAnchor.TopLeft => (area.X + preset.MarginX, area.Y + preset.MarginY),
            WindowAnchor.TopRight => (area.X + area.Width - width - preset.MarginX, area.Y + preset.MarginY),
            WindowAnchor.BottomLeft => (area.X + preset.MarginX, area.Y + area.Height - height - preset.MarginY),
            WindowAnchor.Center => (area.X + (area.Width - width) / 2, area.Y + (area.Height - height) / 2),
            WindowAnchor.Custom => (preset.CustomX ?? area.X, preset.CustomY ?? area.Y),
            _ => (area.X + area.Width - width - preset.MarginX, area.Y + area.Height - height - preset.MarginY)
        };
    }

    /// <summary>
    /// Crea un preset a partir del tamaño y la posición actuales de la ventana. El anclaje se
    /// deduce de la esquina más cercana al centro de la ventana.
    /// </summary>
    public WindowPreset Capture(Window window, string name)
    {
        var size = window.AppWindow.Size;
        var position = window.AppWindow.Position;
        var area = ResolveArea(position);
        double scale = WindowPlacement.GetScale(window);
        var anchor = ResolveNearestCorner(position, size, area);
        (int marginX, int marginY) = ResolveMargins(anchor, area, size, position);

        var preset = new WindowPreset
        {
            Id = Guid.NewGuid(),
            Name = string.IsNullOrWhiteSpace(name) ? "Preset" : name.Trim(),
            Width = Math.Max(200, size.Width / scale),
            Height = Math.Max(150, size.Height / scale),
            Anchor = anchor,

            // Los márgenes son la distancia real a esa esquina. Antes se dejaban en el valor por defecto
            // y el preset solo recordaba el tamaño: al aplicarlo la ventana saltaba al margen estándar en
            // lugar de volver al sitio donde se guardó.
            MarginX = marginX,
            MarginY = marginY
        };

        Save(preset);
        return preset;
    }

    /// <summary>
    /// Siembra los presets integrados la primera vez y corrige los que se crearon con límites
    /// anteriores. Un preset integrado de 338 × 300 no se puede aplicar con un mínimo de 420 de alto,
    /// así que la etiqueta estaría mintiendo.
    /// </summary>
    private void EnsureBuiltIns()
    {
        if (_context.WindowPresets.Count() == 0)
        {
            var defaults = new[]
            {
                new WindowPreset { Name = "Compacto", Width = 340, Height = 420, Anchor = WindowAnchor.BottomRight, MarginX = 15, MarginY = 6, IsBuiltIn = true, SortIndex = 1 },
                new WindowPreset { Name = "Estándar", Width = 380, Height = 600, Anchor = WindowAnchor.BottomRight, MarginX = 15, MarginY = 6, IsBuiltIn = true, SortIndex = 2 },
                new WindowPreset { Name = "Amplio", Width = 620, Height = 900, Anchor = WindowAnchor.Center, MarginX = 0, MarginY = 0, IsBuiltIn = true, SortIndex = 3 },
                new WindowPreset { Name = "Columna", Width = 380, Height = 1000, Anchor = WindowAnchor.TopRight, MarginX = 15, MarginY = 10, IsBuiltIn = true, SortIndex = 4 }
            };

            foreach (var preset in defaults)
            {
                ApplyLimits(preset);
                _context.WindowPresets.Insert(preset);
            }

            return;
        }

        // Se materializa la lista antes de recorrerla: actualizar dentro de una consulta perezosa
        // invalida el lector de LiteDB.
        foreach (var preset in _context.WindowPresets.Find(x => x.IsBuiltIn).ToList())
        {
            double width = preset.Width;
            double height = preset.Height;
            ApplyLimits(preset);
            if (Math.Abs(width - preset.Width) > 0.5 || Math.Abs(height - preset.Height) > 0.5)
            {
                _context.WindowPresets.Update(preset);
            }
        }
    }

    /// <summary>Acota un preset a los límites de tamaño configurados.</summary>
    private void ApplyLimits(WindowPreset preset)
    {
        var limits = ResolveLimits();
        preset.Width = Math.Clamp(preset.Width, limits.MinWidth, limits.MaxWidth);
        preset.Height = Math.Clamp(preset.Height, limits.MinHeight, limits.MaxHeight);
    }

    /// <summary>
    /// Límites de tamaño de la ventana de navegación. Cuando el servicio se construye sin
    /// configuración (pruebas) se usan valores amplios que no alteran los presets.
    /// </summary>
    private (double MinWidth, double MinHeight, double MaxWidth, double MaxHeight) ResolveLimits()
    {
        if (_configuration is null)
        {
            return (1, 1, double.MaxValue, double.MaxValue);
        }

        var window = _configuration.BrowserWindow;
        return (window.MinimumWidth, window.MinimumHeight, window.MaximumWidth, window.MaximumHeight);
    }

    /// <summary>
    /// Esquina del área de trabajo más cercana al centro de la ventana. Se consideran solo las cuatro
    /// esquinas: el centro no sirve como referencia porque los márgenes no lo reproducen.
    /// </summary>
    private static WindowAnchor ResolveNearestCorner(PointInt32 position, SizeInt32 size, RectInt32 area)
    {
        double centerX = position.X + size.Width / 2.0;
        double centerY = position.Y + size.Height / 2.0;

        var anchors = new (WindowAnchor Anchor, double X, double Y)[]
        {
            (WindowAnchor.TopLeft, area.X, area.Y),
            (WindowAnchor.TopRight, area.X + area.Width, area.Y),
            (WindowAnchor.BottomLeft, area.X, area.Y + area.Height),
            (WindowAnchor.BottomRight, area.X + area.Width, area.Y + area.Height)
        };

        return anchors
            .OrderBy(a => Math.Pow(a.X - centerX, 2) + Math.Pow(a.Y - centerY, 2))
            .First()
            .Anchor;
    }
}
