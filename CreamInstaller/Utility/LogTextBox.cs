using System.Drawing;
using System.Windows.Forms;

namespace CreamInstaller.Utility;

internal static class LogTextBox
{
    // From the palette: the log sits on the theme's surface, and fixed light colors vanished on the light theme.
    internal static Color Background => ThemeManager.SurfaceColor;
    internal static Color Operation => ThemeManager.TextDimColor;
    internal static Color Action => ThemeManager.TextColor;
    internal static Color Success => ThemeManager.SageColor;
    internal static Color Cleanup => ThemeManager.BrassColor;
    internal static Color Failure => ThemeManager.DangerColor;
    internal static Color Warning => ThemeManager.AmberColor;
    internal static Color Error => ThemeManager.DangerColor;

    internal static void AppendText(this RichTextBox textBox, string text, Color color, bool scroll = false)
    {
        textBox.SelectionStart = textBox.TextLength;
        textBox.SelectionLength = 0;
        textBox.SelectionColor = color;
        if (scroll)
            textBox.ScrollToCaret();
        textBox.AppendText(text);
        if (scroll)
            textBox.ScrollToCaret();
        textBox.SelectionColor = textBox.ForeColor;
        textBox.Invalidate();
    }
}