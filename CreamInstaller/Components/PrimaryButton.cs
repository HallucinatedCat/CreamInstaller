using System.Drawing;
using CreamInstaller.Utility;

namespace CreamInstaller.Components;

/// <summary>
/// The one action a window exists for. Filled with ember, the only accent color in the palette.
/// Keeps the regular weight: the designer layouts size these buttons for it.
/// </summary>
internal sealed class PrimaryButton : RoundedButton
{
    protected override (Color fill, Color border, Color text) GetPalette(VisualState state) => state switch
    {
        VisualState.Disabled => base.GetPalette(state),
        VisualState.Pressed => (ThemeManager.EmberPressedColor, ThemeManager.EmberPressedColor, ThemeManager.OnEmberColor),
        VisualState.Hover => (ThemeManager.EmberHoverColor, ThemeManager.EmberHoverColor, ThemeManager.OnEmberColor),
        _ => (ThemeManager.EmberColor, ThemeManager.EmberColor, ThemeManager.OnEmberColor)
    };
}
