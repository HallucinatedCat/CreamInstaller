using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using CreamInstaller.Utility;

namespace CreamInstaller.Components;

/// <summary>
/// A thin ember bar on a hairline track. The native progress bar ignores colors under visual styles.
/// </summary>
internal sealed class FlatProgressBar : ProgressBar
{
    private const int BarHeight = 6;

    internal FlatProgressBar()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        using (SolidBrush back = new(Parent?.BackColor ?? ThemeManager.CanvasColor))
            g.FillRectangle(back, ClientRectangle);

        g.SmoothingMode = SmoothingMode.AntiAlias;
        int height = Math.Min(BarHeight, Height);
        Rectangle track = new(0, (Height - height) / 2, Width - 1, height - 1);
        using (GraphicsPath trackPath = ThemeManager.RoundedRect(track, Math.Max(1, height / 2 - 1)))
        using (SolidBrush trackBrush = new(ThemeManager.LineColor))
            g.FillPath(trackBrush, trackPath);

        int range = Maximum - Minimum;
        int filled = range <= 0 ? 0 : (int)((long)(Width - 1) * (Value - Minimum) / range);
        if (filled < height)
            return;
        using GraphicsPath barPath = ThemeManager.RoundedRect(track with { Width = filled }, Math.Max(1, height / 2 - 1));
        using SolidBrush bar = new(ThemeManager.EmberColor);
        g.FillPath(bar, barPath);
    }
}
