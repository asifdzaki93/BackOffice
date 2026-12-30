using Microsoft.UI.Composition.SystemBackdrops;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Windows.UI.Composition;
using BackOffice.Core.Models;
using WinUIEx;

namespace BackOffice.Core.Helpers;

public partial class BackdropHelper
{
    public static void SetRequestedBackdropAsync(Window window, BackdropType type)
    {
        if (window is null) return;

        window.SystemBackdrop = type switch
        {
            BackdropType.None => null,
            BackdropType.Mica => MicaController.IsSupported()
                ? new MicaBackdrop { Kind = MicaKind.Base }
                : (DesktopAcrylicController.IsSupported() ? new DesktopAcrylicBackdrop() : null),
            BackdropType.MicaAlt => MicaController.IsSupported()
                ? new MicaBackdrop { Kind = MicaKind.BaseAlt }
                : (DesktopAcrylicController.IsSupported() ? new DesktopAcrylicBackdrop() : null),
            BackdropType.Acrylic => DesktopAcrylicController.IsSupported()
                ? new DesktopAcrylicBackdrop()
                : null,
            BackdropType.Blur => new BlurredBackdrop(),
            BackdropType.Transparent => new TransparentTintBackdrop(),
            _ => MicaController.IsSupported()
                ? new MicaBackdrop { Kind = MicaKind.Base }
                : (DesktopAcrylicController.IsSupported() ? new DesktopAcrylicBackdrop() : null),
        };
    }

    private partial class BlurredBackdrop : CompositionBrushBackdrop
    {
        protected override CompositionBrush CreateBrush(Compositor compositor)
            => compositor.CreateHostBackdropBrush();
    }
}
