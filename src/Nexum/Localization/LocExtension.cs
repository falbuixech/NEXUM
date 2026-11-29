using Microsoft.UI.Xaml.Markup;

namespace Nexum.Localization;

/// <summary>
/// Extensión de marcado que resuelve una clave de texto en XAML: <c>Text="{loc:Loc Clave}"</c>.
/// Evita duplicar literales en las vistas y concentra la traducción en los diccionarios JSON.
/// </summary>
[MarkupExtensionReturnType(ReturnType = typeof(string))]
public sealed class LocExtension : MarkupExtension
{
    public LocExtension()
    {
    }

    public LocExtension(string key)
    {
        Key = key;
    }

    /// <summary>Clave del diccionario de textos.</summary>
    public string Key { get; set; } = string.Empty;

    protected override object ProvideValue()
    {
        return LocalizationService.Instance.Get(Key);
    }
}

/// <summary>
/// Fachada estática de traducción para código C#.
/// </summary>
public static class Loc
{
    public static string Get(string key) => LocalizationService.Instance.Get(key);

    public static string Format(string key, params object?[] arguments) =>
        LocalizationService.Instance.Format(key, arguments);

    /// <summary>
    /// Nombre traducido de una esquina de anclaje. Se usa en las etiquetas de tamaño y posición para que
    /// un preset diga de un vistazo dónde coloca la ventana y no solo cuánto mide.
    /// </summary>
    public static string DescribeAnchor(Nexum.Models.WindowAnchor anchor) => Get(anchor switch
    {
        Nexum.Models.WindowAnchor.TopLeft => "AnchorTopLeft",
        Nexum.Models.WindowAnchor.TopRight => "AnchorTopRight",
        Nexum.Models.WindowAnchor.BottomLeft => "AnchorBottomLeft",
        Nexum.Models.WindowAnchor.Center => "AnchorCenter",
        _ => "AnchorBottomRight"
    });
}
