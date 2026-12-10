using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using CreamInstaller.Utility;

namespace CreamInstaller.Components;

internal sealed class ToggleSwitch : Control
{
    private bool _checked;
    private const int TrackPadding = 2; // leaves exactly the room the focus ring needs

    public ToggleSwitch()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Size = new Size(44, 22);
        TabStop = true;
        Cursor = Cursors.Hand;
    }

    public bool Checked
    {
        get => _checked;
        set
        {
            if (_checked == value)
                return;
            _checked = value;
            Invalidate();
            CheckedChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public event EventHandler CheckedChanged;

    protected override void OnClick(EventArgs e)
    {
        Checked = !Checked;
        base.OnClick(e);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode is Keys.Space or Keys.Enter)
        {
            Checked = !Checked;
            e.Handled = true;
            return;
        }

        base.OnKeyDown(e);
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

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        using (SolidBrush back = new(Parent?.BackColor ?? ThemeManager.CanvasColor))
            g.FillRectangle(back, ClientRectangle);

        // On: an ember track with a dark thumb. Off: an outlined track with a dim thumb.
        Rectangle trackRect = new(TrackPadding, TrackPadding, Width - TrackPadding * 2 - 1, Height - TrackPadding * 2 - 1);
        using GraphicsPath trackPath = CreateRoundedRect(trackRect, trackRect.Height / 2);
        using (SolidBrush track = new(_checked ? ThemeManager.EmberColor : ThemeManager.RaisedColor))
            g.FillPath(track, trackPath);
        using (Pen outline = new(_checked ? ThemeManager.EmberColor : ThemeManager.ControlBorderColor))
            g.DrawPath(outline, trackPath);

        int thumb = trackRect.Height - 6;
        int thumbX = _checked ? trackRect.Right - 3 - thumb : trackRect.Left + 3;
        int thumbY = trackRect.Top + 3;
        using (SolidBrush thumbBrush = new(_checked ? ThemeManager.OnEmberColor : ThemeManager.TextDimColor))
            g.FillEllipse(thumbBrush, thumbX, thumbY, thumb, thumb);

        if (Focused && ShowFocusCues)
        {
            using GraphicsPath ring = CreateRoundedRect(Rectangle.Inflate(trackRect, 2, 2), trackRect.Height / 2 + 2);
            using Pen focus = new(ThemeManager.TextDimColor, 1);
            g.DrawPath(focus, ring);
        }
    }

    private static GraphicsPath CreateRoundedRect(Rectangle rect, int radius)
    {
        int d = radius * 2;
        GraphicsPath path = new();
        path.StartFigure();
        path.AddArc(rect.X, rect.Y, d, d, 180, 90);
        path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
        path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
        path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}
