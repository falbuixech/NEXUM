using System.Globalization;

namespace Nexum.Models;

/// <summary>Tipo de elemento web almacenado. Determina en qué colección vive y cómo se muestra.</summary>
public enum WebItemType
{
    Default = 0,
    Bookmark = 1,
    History = 2
}

/// <summary>Origen de una sugerencia del buscador.</summary>
public enum SearchResultType
{
    WebSearchPrediction = 0,
    Bookmark = 1,
    History = 2,
    Web = 3,
    SearchEngine = 4
}

/// <summary>Tipo de ventana del navegador, con comportamientos distintos de ciclo de vida.</summary>
public enum BrowserWindowKind
{
    MainWindow = 0,
    TrayIconWindow = 1,
    RegularWindow = 2
}

/// <summary>Modo de visualización de un sitio, recordado por dominio.</summary>
public enum DisplayMode
{
    None = 0,
    Compact = 1,
    Full = 2
}

/// <summary>Anclaje de un preset de ventana respecto al área de trabajo del monitor.</summary>
public enum WindowAnchor
{
    TopLeft = 0,
    TopRight = 1,
    BottomLeft = 2,
    BottomRight = 3,
    Center = 4,
    Custom = 5
}

/// <summary>Esquina de activación del cursor.</summary>
public enum HotCorner
{
    None = 0,
    TopLeft = 1,
    TopRight = 2,
    BottomLeft = 3,
    BottomRight = 4
}

/// <summary>
/// Tamaño y posición reutilizables para una ventana. El anclaje relativo al área de trabajo
/// sobrevive a cambios de resolución, de DPI y de disposición de monitores.
/// </summary>
public sealed class WindowPreset
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string Name { get; set; } = string.Empty;

    public double Width { get; set; } = 380;

    public double Height { get; set; } = 600;

    public WindowAnchor Anchor { get; set; } = WindowAnchor.BottomRight;

    /// <summary>
    /// Distancia horizontal al borde de referencia, en píxeles físicos. El tamaño va en unidades lógicas:
    /// es una mezcla heredada que se conserva para no cambiar la colocación de los presets ya guardados.
    /// </summary>
    public int MarginX { get; set; } = 15;

    /// <summary>Distancia vertical al borde de referencia, en píxeles físicos. Ver <see cref="MarginX"/>.</summary>
    public int MarginY { get; set; } = 6;

    /// <summary>Posición absoluta opcional, usada solo cuando el anclaje es <see cref="WindowAnchor.Custom"/>.</summary>
    public int? CustomX { get; set; }

    public int? CustomY { get; set; }

    public bool IsBuiltIn { get; set; }

    public int SortIndex { get; set; }

    public string DisplaySummary => $"{Name} · {Width:0}×{Height:0}";
}

/// <summary>
/// Geometría recordada de una ventana: tamaño en unidades lógicas y distancia a la esquina del área de
/// trabajo que le sirve de referencia. Se guarda la esquina con sus márgenes en lugar de coordenadas
/// absolutas para que la ventana vuelva a su sitio aunque cambie la resolución o la escala del monitor.
/// </summary>
public sealed class WindowGeometry
{
    public double Width { get; set; } = 380;

    public double Height { get; set; } = 600;

    public WindowAnchor Anchor { get; set; } = WindowAnchor.BottomRight;

    /// <summary>Distancia horizontal al borde de referencia, en unidades lógicas.</summary>
    public double MarginX { get; set; }

    /// <summary>Distancia vertical al borde de referencia, en unidades lógicas.</summary>
    public double MarginY { get; set; }

    /// <summary>
    /// Convierte la geometría en un preset aplicable. Los márgenes del preset se expresan en píxeles
    /// físicos, que es como los interpreta el cálculo de colocación, de ahí la escala.
    /// </summary>
    public WindowPreset ToPreset(double scale) => new()
    {
        Width = Width,
        Height = Height,
        Anchor = Anchor,
        MarginX = (int)Math.Round(MarginX * scale),
        MarginY = (int)Math.Round(MarginY * scale)
    };

    /// <summary>
    /// Formato compacto en una sola línea y con cultura invariante: el separador decimal del sistema no
    /// puede cambiar el significado del valor guardado.
    /// </summary>
    public string Serialize() => string.Join(';',
        Anchor.ToString(),
        MarginX.ToString("0.##", CultureInfo.InvariantCulture),
        MarginY.ToString("0.##", CultureInfo.InvariantCulture),
        Width.ToString("0.##", CultureInfo.InvariantCulture),
        Height.ToString("0.##", CultureInfo.InvariantCulture));

    /// <summary>
    /// Lee el formato compacto. Devuelve falso ante un texto incompleto o con valores inutilizables: un
    /// perfil dañado no debe impedir abrir la ventana, simplemente se coloca como si no hubiera nada
    /// guardado.
    /// </summary>
    public static bool TryParse(string? text, out WindowGeometry? geometry)
    {
        geometry = null;

        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        string[] parts = text.Split(';');
        if (parts.Length != 5)
        {
            return false;
        }

        if (!Enum.TryParse(parts[0], ignoreCase: true, out WindowAnchor anchor))
        {
            return false;
        }

        if (!TryRead(parts[1], out double marginX) ||
            !TryRead(parts[2], out double marginY) ||
            !TryRead(parts[3], out double width) ||
            !TryRead(parts[4], out double height))
        {
            return false;
        }

        if (width <= 0 || height <= 0)
        {
            return false;
        }

        geometry = new WindowGeometry
        {
            Anchor = anchor,
            MarginX = marginX,
            MarginY = marginY,
            Width = width,
            Height = height
        };

        return true;
    }

    private static bool TryRead(string text, out double value) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) &&
        !double.IsNaN(value) &&
        !double.IsInfinity(value);
}

/// <summary>
/// Elemento web genérico: un marcador, un sitio fijado a la bandeja o una entrada de historial.
/// Se guarda en LiteDB y se reutiliza en toda la interfaz.
/// </summary>
public sealed class WebItem
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string Title { get; set; } = string.Empty;

    public string Source { get; set; } = string.Empty;

    public string Favicon { get; set; } = string.Empty;

    public Guid? FolderId { get; set; }

    public int SortIndex { get; set; }

    public WebItemType Type { get; set; } = WebItemType.Default;

    public bool IsStayOpen { get; set; }

    /// <summary>Preset de tamaño y posición asignado al sitio, si tiene uno.</summary>
    public Guid? PresetId { get; set; }

    public string Host
    {
        get
        {
            if (Uri.TryCreate(Source, UriKind.Absolute, out var uri))
            {
                return uri.Host;
            }

            return Source;
        }
    }
}

/// <summary>Carpeta de marcadores. La jerarquía se resuelve por <see cref="ParentId"/>.</summary>
public sealed class BookmarkFolder
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string Title { get; set; } = string.Empty;

    public Guid? ParentId { get; set; }

    public int SortIndex { get; set; }
}

/// <summary>Entrada de historial. Se guarda aparte de <see cref="WebItem"/> para incluir la visita.</summary>
public sealed class HistoryEntry
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string Title { get; set; } = string.Empty;

    public string Source { get; set; } = string.Empty;

    public string Favicon { get; set; } = string.Empty;

    public DateTime VisitTime { get; set; } = DateTime.UtcNow;

    public string Host
    {
        get
        {
            if (Uri.TryCreate(Source, UriKind.Absolute, out var uri))
            {
                return uri.Host;
            }

            return Source;
        }
    }
}

/// <summary>Permiso concedido o denegado a un origen concreto para un tipo de permiso.</summary>
public sealed class WebsitePermission
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string Origin { get; set; } = string.Empty;

    public string Kind { get; set; } = string.Empty;

    public string State { get; set; } = "Default";

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>Resultado unificado de los proveedores de búsqueda.</summary>
public sealed class SearchResult
{
    public string Title { get; set; } = string.Empty;

    public string Url { get; set; } = string.Empty;

    public SearchResultType Type { get; set; }

    public string Detail { get; set; } = string.Empty;

    /// <summary>Glifo de Segoe Fluent Icons usado como icono de la sugerencia.</summary>
    public string Glyph { get; set; } = "\uE721";
}

/// <summary>Solicitud de aviso efímero mostrada en la ventana activa.</summary>
public sealed class Snackbar
{
    public string Title { get; init; } = string.Empty;

    public string Message { get; init; } = string.Empty;

    public SnackbarSeverity Severity { get; init; } = SnackbarSeverity.Informational;

    public string? ActionText { get; init; }

    public Action? Action { get; init; }
}

public enum SnackbarSeverity
{
    Informational = 0,
    Success = 1,
    Warning = 2,
    Error = 3
}
