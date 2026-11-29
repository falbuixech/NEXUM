using Nexum.Models;
using Nexum.Services;
using Windows.Graphics;
using Xunit;

namespace Nexum.Tests;

/// <summary>
/// Pruebas de la geometría recordada de las ventanas. Todo lo que se comprueba aquí son funciones puras:
/// el formato guardado y la traducción de esa geometría a una posición concreta.
/// </summary>
public sealed class WindowGeometryTests
{
    private static readonly RectInt32 Area = new(0, 0, 1920, 1080);

    [Fact]
    public void Serialize_ThenParse_KeepsEveryValue()
    {
        var original = new WindowGeometry
        {
            Width = 380.5,
            Height = 600.25,
            Anchor = WindowAnchor.BottomRight,
            MarginX = 15.5,
            MarginY = 6.5
        };

        Assert.True(WindowGeometry.TryParse(original.Serialize(), out var parsed));
        Assert.NotNull(parsed);
        Assert.Equal(original.Width, parsed.Width);
        Assert.Equal(original.Height, parsed.Height);
        Assert.Equal(original.Anchor, parsed.Anchor);
        Assert.Equal(original.MarginX, parsed.MarginX);
        Assert.Equal(original.MarginY, parsed.MarginY);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    [InlineData("BottomRight;15;6;380")]
    [InlineData("EsquinaRara;15;6;380;600")]
    [InlineData("BottomRight;quince;6;380;600")]
    [InlineData("BottomRight;15;6;0;600")]
    [InlineData("BottomRight;15;6;380;-1")]
    public void TryParse_RejectsTextThatCannotBeUsed(string? text)
    {
        Assert.False(WindowGeometry.TryParse(text, out var parsed));
        Assert.Null(parsed);
    }

    [Fact]
    public void ToPreset_ScalesMarginsToPhysicalPixels()
    {
        var geometry = new WindowGeometry { Anchor = WindowAnchor.TopLeft, MarginX = 15.5, MarginY = 6.5 };

        var preset = geometry.ToPreset(2);

        Assert.Equal(31, preset.MarginX);
        Assert.Equal(13, preset.MarginY);
        Assert.Equal(geometry.Width, preset.Width);
        Assert.Equal(WindowAnchor.TopLeft, preset.Anchor);
    }

    [Theory]
    [InlineData(WindowAnchor.TopLeft, 40, 30)]
    [InlineData(WindowAnchor.TopRight, 40, 30)]
    [InlineData(WindowAnchor.BottomLeft, 40, 30)]
    [InlineData(WindowAnchor.BottomRight, 40, 30)]
    public void ResolveRect_ReproducesThePositionThatWasCaptured(WindowAnchor anchor, int marginX, int marginY)
    {
        const int width = 380;
        const int height = 600;
        var geometry = new WindowGeometry
        {
            Width = width,
            Height = height,
            Anchor = anchor,
            MarginX = marginX,
            MarginY = marginY
        };

        var (x, y) = WindowPresetService.ResolveRect(geometry.ToPreset(1), Area, width, height);

        // El margen se mide desde la esquina elegida: por la izquierda y arriba se suma, por la derecha
        // y abajo se resta. Lo que importa es que la posición resultante sea la misma que se capturó.
        int expectedX = anchor is WindowAnchor.TopRight or WindowAnchor.BottomRight
            ? Area.X + Area.Width - width - marginX
            : Area.X + marginX;

        int expectedY = anchor is WindowAnchor.BottomLeft or WindowAnchor.BottomRight
            ? Area.Y + Area.Height - height - marginY
            : Area.Y + marginY;

        Assert.Equal(expectedX, x);
        Assert.Equal(expectedY, y);
    }

    [Theory]
    [InlineData(WindowAnchor.TopLeft, 37, 19)]
    [InlineData(WindowAnchor.TopRight, 53, 19)]
    [InlineData(WindowAnchor.BottomLeft, 37, 41)]
    [InlineData(WindowAnchor.BottomRight, 53, 41)]
    public void CaptureGeometry_ThenResolveRect_ReturnsTheSamePosition(WindowAnchor expectedAnchor, int marginX, int marginY)
    {
        const int width = 420;
        const int height = 620;

        // Márgenes distintos por eje y posiciones asimétricas: un error de signo o de eje se nota.
        var position = expectedAnchor switch
        {
            WindowAnchor.TopLeft => new PointInt32(Area.X + marginX, Area.Y + marginY),
            WindowAnchor.TopRight => new PointInt32(Area.X + Area.Width - width - marginX, Area.Y + marginY),
            WindowAnchor.BottomLeft => new PointInt32(Area.X + marginX, Area.Y + Area.Height - height - marginY),
            _ => new PointInt32(Area.X + Area.Width - width - marginX, Area.Y + Area.Height - height - marginY)
        };

        var geometry = WindowPresetService.CaptureGeometry(
            position,
            new SizeInt32(width, height),
            Area,
            scale: 1);

        Assert.NotNull(geometry);
        Assert.Equal(expectedAnchor, geometry!.Anchor);
        Assert.Equal(marginX, geometry.MarginX);
        Assert.Equal(marginY, geometry.MarginY);

        var (x, y) = WindowPresetService.ResolveRect(geometry.ToPreset(1), Area, width, height);

        Assert.Equal(position.X, x);
        Assert.Equal(position.Y, y);
    }

    [Fact]
    public void CaptureGeometry_ReturnsNullWhenTheWindowHasNoSize()
    {
        Assert.Null(WindowPresetService.CaptureGeometry(new PointInt32(10, 10), new SizeInt32(0, 0), Area, 1));
    }

    [Fact]
    public void CaptureGeometry_DividesSizeAndMarginsByScale()
    {
        var geometry = WindowPresetService.CaptureGeometry(
            new PointInt32(300, 200),
            new SizeInt32(630, 330),
            Area,
            scale: 1.5);

        Assert.NotNull(geometry);
        Assert.Equal(420, geometry!.Width);
        Assert.Equal(220, geometry.Height);
        Assert.Equal(200, geometry.MarginX);
        Assert.Equal(133, geometry.MarginY);
    }
}
