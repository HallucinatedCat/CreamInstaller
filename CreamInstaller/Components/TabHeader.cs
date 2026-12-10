using System;
using System.Drawing;
using System.Windows.Forms;
using CreamInstaller.Utility;

namespace CreamInstaller.Components;

/// <summary>
/// A games tab-strip header. Painted entirely in managed code using the active theme colors so it blends with the
/// dark (or light) theme, unlike the native <see cref="TabControl"/> which always paints a light system body/frame.
/// </summary>
internal sealed class TabHeader : Control
{
    private bool hovered;
    private bool selected;

    internal TabHeader()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint
            | ControlStyles.ResizeRedraw, true);
        Cursor = Cursors.Hand;
        Height = 30;
        Width = 170;
        TabStop = false;
    }

    internal bool IsSelected
    {
        get => selected;
        set
        {
            if (selected == value)
                return;
            selected = value;
            Invalidate();
        }
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        hovered = true;
        Invalidate();
        base.OnMouseEnter(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        hovered = false;
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        // No tab fills: the selected tab is full-strength text over an ember rule; the rest stay dim until hovered.
        Color fore = selected
            ? ThemeManager.TabSelectedTextColor
            : hovered
                ? ThemeManager.TabHoverTextColor
                : ThemeManager.TabTextColor;

        using (SolidBrush brush = new(ThemeManager.TabBackgroundColor))
            e.Graphics.FillRectangle(brush, ClientRectangle);
        using (Pen rule = new(ThemeManager.LineColor))
            e.Graphics.DrawLine(rule, 0, Height - 1, Width, Height - 1);
        if (selected)
            using (SolidBrush accent = new(ThemeManager.TabAccentColor))
                e.Graphics.FillRectangle(accent, 12, Height - 3, Width - 24, 3);

        TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle with { Height = Height - 3 }, fore,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
    }
}
