using Microsoft.UI.Composition.SystemBackdrops;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Windows.UI.ViewManagement;

namespace Nexum.Services;

public enum BackdropMode
{
    Solid = 0,
    Mica = 1,
    MicaAlt = 2
}

/// <summary>
/// Aplica el material de fondo de Windows 11 (Mica o Mica Alt) a las ventanas. Cuando el sistema no
/// lo admite, hay alto contraste o los efectos avanzados están desactivados, se cae a fondo sólido
/// sin mostrar errores: el aspecto debe ser correcto en cualquier equipo.
/// </summary>
public sealed class BackdropService
{
    private readonly Settings _settings;

    public BackdropService(Settings settings)
    {
        _settings = settings;
    }

    public BackdropMode CurrentMode { get; private set; } = BackdropMode.Solid;

    public bool IsMaterialActive => CurrentMode != BackdropMode.Solid;

    public void Apply(Window window)
    {
        CurrentMode = ResolveMode();

        try
        {
            window.SystemBackdrop = CurrentMode switch
            {
                BackdropMode.Mica => new MicaBackdrop { Kind = MicaKind.Base },
                BackdropMode.MicaAlt => new MicaBackdrop { Kind = MicaKind.BaseAlt },
                _ => null
            };
        }
        catch (Exception)
        {
            // Un fallo del compositor no puede impedir abrir la ventana.
            CurrentMode = BackdropMode.Solid;
            try
            {
                window.SystemBackdrop = null;
            }
            catch (Exception)
            {
                // Sin más remedio, se mantiene el fondo sólido de XAML.
            }
        }
    }

    public BackdropMode ResolveMode()
    {
        string configured = (_settings.Backdrop ?? "solid").Trim();
        BackdropMode requested = configured.ToLowerInvariant() switch
        {
            "mica" => BackdropMode.Mica,
            "micaalt" => BackdropMode.MicaAlt,
            _ => BackdropMode.Solid
        };

        if (requested == BackdropMode.Solid)
        {
            return BackdropMode.Solid;
        }

        return IsSupported() ? requested : BackdropMode.Solid;
    }

    /// <summary>
    /// Mica exige Windows 11, efectos avanzados activos y ausencia de alto contraste. Se consulta
    /// en cada aplicación para que un cambio del sistema se refleje sin reiniciar.
    /// </summary>
    private static bool IsSupported()
    {
        if (Environment.OSVersion.Version.Build < 22000)
        {
            return false;
        }

        try
        {
            if (new AccessibilitySettings().HighContrast)
            {
                return false;
            }

            if (!new UISettings().AdvancedEffectsEnabled)
            {
                return false;
            }
        }
        catch (Exception)
        {
            return false;
        }

        return true;
    }
}
