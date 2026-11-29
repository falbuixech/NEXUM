using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;

namespace Nexum.ViewModels;

/// <summary>Elemento mostrado en las listas de la página de inicio y del buscador.</summary>
public sealed class WebItemViewModel : ObservableObject
{
    private string _iconPath = string.Empty;
    private ImageSource? _iconSource;
    private Brush? _tileBrush;

    public WebItemViewModel(string title, string url, string glyph = "\uE774")
    {
        Title = title;
        Url = url;
        Glyph = glyph;
    }

    public string Title { get; }

    public string Url { get; }

    public string Glyph { get; }

    /// <summary>Ruta local del favicon. Vacía cuando el sitio aún no tiene icono en caché.</summary>
    public string IconPath
    {
        get => _iconPath;
        set
        {
            if (SetProperty(ref _iconPath, value))
            {
                // El pincel y el mapa de bits derivan de la ruta, así que se descartan al cambiarla.
                _iconSource = null;
                OnPropertyChanged(nameof(HasIcon));
                OnPropertyChanged(nameof(HasNoIcon));
                OnPropertyChanged(nameof(IconSource));
            }
        }
    }

    public bool HasIcon => !string.IsNullOrEmpty(IconPath) && File.Exists(IconPath);

    /// <summary>
    /// Verdadero cuando no hay icono y la plantilla debe mostrar la inicial del dominio. Se expone
    /// aparte para poder ocultar la inicial en cuanto llega el favicon, aunque su PNG sea transparente.
    /// </summary>
    public bool HasNoIcon => !HasIcon;

    /// <summary>
    /// Imagen del favicon. Se crea una sola vez por elemento: las plantillas de la cuadrícula la
    /// piden varias veces y crear un mapa de bits nuevo en cada lectura cuesta memoria y tiempo.
    /// </summary>
    public ImageSource? IconSource => _iconSource ??= CreateIconSource();

    /// <summary>Texto secundario de la tarjeta, normalmente el tiempo relativo de la visita.</summary>
    public string Subtitle { get; set; } = string.Empty;

    /// <summary>Inicial usada cuando el sitio no tiene favicon disponible.</summary>
    public string Initial
    {
        get
        {
            string host = Host;
            if (string.IsNullOrWhiteSpace(host))
            {
                return "?";
            }

            string trimmed = host.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? host[4..] : host;
            return string.IsNullOrEmpty(trimmed) ? "?" : trimmed[..1].ToUpperInvariant();
        }
    }

    /// <summary>
    /// Color estable derivado del dominio. Da identidad visual a los accesos sin favicon y evita
    /// que todas las tarjetas vacías se vean iguales. Se calcula una sola vez por elemento.
    /// </summary>
    public Brush TileBrush => _tileBrush ??= CreateTileBrush();

    public string Host
    {
        get
        {
            if (Uri.TryCreate(Url, UriKind.Absolute, out var uri))
            {
                return uri.Host;
            }

            return Url;
        }
    }

    private ImageSource? CreateIconSource()
    {
        if (!HasIcon)
        {
            return null;
        }

        try
        {
            return new BitmapImage(new Uri(IconPath, UriKind.Absolute));
        }
        catch (UriFormatException)
        {
            return null;
        }
    }

    private Brush CreateTileBrush()
    {
        int hash = StringComparer.OrdinalIgnoreCase.GetHashCode(Host);
        byte red = (byte)(150 + Math.Abs(hash % 80));
        byte green = (byte)(150 + Math.Abs((hash / 7) % 80));
        byte blue = (byte)(150 + Math.Abs((hash / 13) % 80));
        return new SolidColorBrush(Windows.UI.Color.FromArgb(255, red, green, blue));
    }
}
