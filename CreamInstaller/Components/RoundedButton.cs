using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using CreamInstaller.Utility;

namespace CreamInstaller.Components;

/// <summary>
/// Button with a rounded, theme-aware appearance. Painted manually so every button in
/// the application shares the same shape and hover/pressed behavior.
/// </summary>
internal class RoundedButton : Button
{
    protected enum VisualState
    {
        Normal,
        Hover,
        Pressed,
        Disabled
    }

    private const int Radius = 4;

    private bool hovered;
    private bool pressed;

    internal RoundedButton()
    {
        SetStyle(ControlStyles.UserPaint
                 | ControlStyles.AllPaintingInWmPaint
                 | ControlStyles.OptimizedDoubleBuffer
                 | ControlStyles.ResizeRedraw, true);
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 1;
    }

    protected VisualState State => !Enabled
        ? VisualState.Disabled
        : pressed
            ? VisualState.Pressed
            : hovered
                ? VisualState.Hover
                : VisualState.Normal;

    /// <summary>
    /// Fill, border and text colors for the button in the given state; <see cref="PrimaryButton"/> overrides
    /// this with ember. Hover strengthens the border; pressed sinks the fill to the canvas.
    /// </summary>
    protected virtual (Color fill, Color border, Color text) GetPalette(VisualState state) => state switch
    {
        VisualState.Disabled => (ThemeManager.SurfaceColor, ThemeManager.LineColor, ThemeManager.TextFaintColor),
        VisualState.Pressed => (ThemeManager.CanvasColor, ThemeManager.ControlBorderColor, ThemeManager.TextColor),
        VisualState.Hover => (ThemeManager.RaisedColor, ThemeManager.TextDimColor, ThemeManager.TextColor),
        _ => (ThemeManager.RaisedColor, ThemeManager.ControlBorderColor, ThemeManager.TextColor)
    };

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        // The entire surface, including the rounded corners, is painted in OnPaint.
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics graphics = e.Graphics;
        graphics.SmoothingMode = SmoothingMode.AntiAlias;

        using (SolidBrush background = new(Parent?.BackColor ?? BackColor))
            graphics.FillRectangle(background, ClientRectangle);

        Rectangle bounds = new(0, 0, Width - 1, Height - 1);
        using GraphicsPath path = RoundedRectangle(bounds, Radius);

        (Color fill, Color border, Color text) = GetPalette(State);
        using (SolidBrush brush = new(fill))
            graphics.FillPath(brush, path);
        using (Pen pen = new(border))
            graphics.DrawPath(pen, path);

        TextRenderer.DrawText(graphics, Text, Font, bounds, text,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter
            | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

        // Keyboard focus: an ember ring just inside the edge, instead of a dotted rectangle
        if (Focused && ShowFocusCues)
        {
            using GraphicsPath ring = RoundedRectangle(Rectangle.Inflate(bounds, -2, -2), Radius - 1);
            using Pen focus = new(ThemeManager.EmberColor, 2);
            graphics.DrawPath(focus, ring);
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
        pressed = false;
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
            pressed = true;
        Invalidate();
        base.OnMouseDown(e);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        pressed = false;
        Invalidate();
        base.OnMouseUp(e);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Space)
        {
            pressed = true;
            Invalidate();
        }
        base.OnKeyDown(e);
    }

    protected override void OnKeyUp(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Space)
        {
            pressed = false;
            Invalidate();
        }
        base.OnKeyUp(e);
    }

    protected override void OnEnabledChanged(EventArgs e)
    {
        hovered = false;
        pressed = false;
        Invalidate();
        base.OnEnabledChanged(e);
    }

    protected override void OnGotFocus(EventArgs e)
    {
        Invalidate();
        base.OnGotFocus(e);
    }

    protected override void OnLostFocus(EventArgs e)
    {
        Invalidate();
        base.OnLostFocus(e);
    }

    private static GraphicsPath RoundedRectangle(Rectangle bounds, int radius)
    {
        int diameter = radius * 2;
        GraphicsPath path = new();
        path.AddArc(bounds.Left, bounds.Top, diameter, diameter, 180, 90);
        path.AddArc(bounds.Right - diameter, bounds.Top, diameter, diameter, 270, 90);
        path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(bounds.Left, bounds.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
        return path;
    }
}
