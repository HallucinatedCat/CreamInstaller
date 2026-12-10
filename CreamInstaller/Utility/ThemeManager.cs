using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Linq;
using System.Windows.Forms;
using CreamInstaller.Components;

namespace CreamInstaller.Utility;

internal static class ThemeManager
{
    // -----------------------------------------------------------------
    // Palette. The two themes are the two unlockers this app installs: Smoke (dark, warm charcoal) and
    // Cream (light, warm paper). Ember, what smoke rises from, is the one action color: the primary button,
    // selection, focus, checked boxes and "->" switch marks. Everything else stays neutral.
    // Text, ember text and badge colors measure >= 4.5:1 (WCAG) on Surface and on Selection in both themes.
    // -----------------------------------------------------------------
    private sealed record Palette(
        Color Canvas, Color Surface, Color Raised, Color Line, Color LineStrong, Color ControlBorder,
        Color Text, Color TextDim, Color TextFaint,
        Color Ember, Color EmberHover, Color EmberPressed, Color OnEmber, Color EmberText, Color Selection,
        Color Brass, Color Sage, Color Amber, Color Link,
        Color SmokeBadge, Color CreamBadge, Color ScreamBadge, Color KoaloaderBadge, Color UplayBadge);

    private static readonly Palette Smoke = new(
        Canvas: Hex("#151413"), Surface: Hex("#1C1A18"), Raised: Hex("#262320"), Line: Hex("#36322D"),
        LineStrong: Hex("#4D4740"), ControlBorder: Hex("#756E65"),
        Text: Hex("#EDE8DF"), TextDim: Hex("#A59F95"), TextFaint: Hex("#706A62"),
        Ember: Hex("#F2782F"), EmberHover: Hex("#F68B4A"), EmberPressed: Hex("#D9661F"), OnEmber: Hex("#1B0E06"),
        EmberText: Hex("#F2782F"), Selection: Hex("#3A2517"),
        Brass: Hex("#CDA868"), Sage: Hex("#8FBF9F"), Amber: Hex("#E9B44C"), Link: Hex("#F2A36F"),
        SmokeBadge: Hex("#BDB6AA"), CreamBadge: Hex("#E6C38F"), ScreamBadge: Hex("#F28B82"),
        KoaloaderBadge: Hex("#8CC9A3"), UplayBadge: Hex("#8AB4F8"));

    private static readonly Palette Cream = new(
        Canvas: Hex("#F3EDE2"), Surface: Hex("#FBF8F3"), Raised: Hex("#FFFDF9"), Line: Hex("#E0D7C8"),
        LineStrong: Hex("#C4B8A4"), ControlBorder: Hex("#8F8578"),
        Text: Hex("#26211C"), TextDim: Hex("#6B6257"), TextFaint: Hex("#A0968A"),
        Ember: Hex("#B8410C"), EmberHover: Hex("#C94A10"), EmberPressed: Hex("#9C380A"), OnEmber: Hex("#FFFFFF"),
        EmberText: Hex("#A93C0B"), Selection: Hex("#F4DCC9"),
        Brass: Hex("#7E570F"), Sage: Hex("#2F6B4C"), Amber: Hex("#7E5300"), Link: Hex("#A93C0B"),
        SmokeBadge: Hex("#5B554C"), CreamBadge: Hex("#86561A"), ScreamBadge: Hex("#B3261E"),
        KoaloaderBadge: Hex("#2B6A47"), UplayBadge: Hex("#1F55C4"));

    private static Color Hex(string html) => ColorTranslator.FromHtml(html);

    private static Palette P => IsDark ? Smoke : Cream;

    internal static bool IsDark => Program.DarkModeEnabled;

    // Surfaces and text, for components that paint themselves
    internal static Color CanvasColor => P.Canvas;
    internal static Color SurfaceColor => P.Surface;
    internal static Color RaisedColor => P.Raised;
    internal static Color LineColor => P.Line;
    internal static Color LineStrongColor => P.LineStrong;
    internal static Color ControlBorderColor => P.ControlBorder; // control outlines: >= 3:1 on Canvas
    internal static Color TextColor => P.Text;
    internal static Color TextDimColor => P.TextDim;
    internal static Color TextFaintColor => P.TextFaint;
    internal static Color EmberColor => P.Ember;
    internal static Color EmberHoverColor => P.EmberHover;
    internal static Color EmberPressedColor => P.EmberPressed;
    internal static Color OnEmberColor => P.OnEmber;
    internal static Color EmberTextColor => P.EmberText;
    internal static Color AmberColor => P.Amber;
    internal static Color SageColor => P.Sage;
    internal static Color BrassColor => P.Brass;
    internal static Color DangerColor => P.ScreamBadge;

    // Games tab strip (TabHeader): no tab fills, the selected tab is marked by text weight and an ember rule
    internal static Color TabBackgroundColor => P.Canvas;
    internal static Color TabTextColor => P.TextDim;
    internal static Color TabHoverTextColor => P.Text;
    internal static Color TabSelectedTextColor => P.Text;
    internal static Color TabAccentColor => P.Ember;

    // CustomTreeView row parts
    internal static Color CustomTreeViewPlatformColor => P.TextDim; // neutral, so ember stays the only warm accent
    internal static Color CustomTreeViewIdColor => P.TextDim;
    internal static Color CustomTreeViewProxyColor => P.Sage;
    internal static Color CustomTreeViewHighlightPlatformColor => P.Brass;
    internal static Color CustomTreeViewHighlightIdColor => P.TextDim;
    internal static Color CustomTreeViewDisabledPlatformColor => P.TextFaint;
    internal static Color CustomTreeViewDisabledIdColor => P.TextFaint;
    internal static Color CustomTreeViewDisabledProxyColor => P.TextFaint;
    internal static Color CustomTreeViewSelectionBackColor => P.Selection;
    internal static Color CustomTreeViewComboBackColor => P.Raised;
    internal static Color CustomTreeViewComboBorderColor => P.LineStrong;
    internal static Color CustomTreeViewComboTextColor => P.Text;

    /// <summary>Ink color of an installed unlocker's stamp in the games tree.</summary>
    internal static Color BadgeColor(InstalledUnlocker unlocker) => unlocker switch
    {
        InstalledUnlocker.SmokeAPI => P.SmokeBadge,
        InstalledUnlocker.CreamAPI => P.CreamBadge,
        InstalledUnlocker.ScreamAPI => P.ScreamBadge,
        InstalledUnlocker.Koaloader => P.KoaloaderBadge,
        _ => P.UplayBadge
    };

    // -----------------------------------------------------------------
    // Type: the system UI face, a semibold cut for emphasis, a monospace face for IDs.
    // Only families that are installed are used; Windows ships all of the first choices.
    // -----------------------------------------------------------------
    private static readonly Lazy<string> MonoFamily =
        new(() => FirstInstalled("Cascadia Mono", "Consolas", "Courier New") ?? FontFamily.GenericMonospace.Name);

    private static readonly Lazy<string> SemiboldFamily = new(() => FirstInstalled("Segoe UI Semibold"));

    private static string FirstInstalled(params string[] families)
    {
        using InstalledFontCollection installed = new();
        return families.FirstOrDefault(family => installed.Families.Any(f => f.Name == family));
    }

    /// <summary>Monospace font for app IDs, sized to sit on the same baseline as <paramref name="like"/>.</summary>
    internal static Font CreateMonoFont(Font like) => new(MonoFamily.Value, like.Size, FontStyle.Regular);

    /// <summary>Semibold (or bold, where Segoe UI Semibold is missing) version of <paramref name="like"/>.</summary>
    internal static Font CreateSemiboldFont(Font like) => SemiboldFamily.Value is { } family
        ? new Font(family, like.Size, FontStyle.Regular)
        : new Font(like.FontFamily, like.Size, FontStyle.Bold);

    // -----------------------------------------------------------------
    // Public / Internal API
    // -----------------------------------------------------------------

    /// <summary>
    /// Toggle dark mode and re-apply theming to all open forms.
    /// </summary>
    internal static void ToggleDarkMode(Form anyForm)
    {
        Program.DarkModeEnabled = !Program.DarkModeEnabled;
        ApplyToAllOpenForms();
    }

    /// <summary>
    /// Apply current theme to a single form and its child controls.
    /// </summary>
    internal static void Apply(Form form)
    {
        if (form is null) return;
        form.SuspendLayout();
        form.BackColor = P.Canvas;
        form.ForeColor = P.Text;
        ApplyTitleBar(form);
        foreach (Control c in form.Controls)
            ApplyControlTheme(c);
        form.ResumeLayout(true);
        form.Invalidate(true);
    }

    /// <summary>
    /// Apply the theme to all currently open forms.
    /// </summary>
    internal static void ApplyToAllOpenForms()
    {
        foreach (Form openForm in Application.OpenForms.Cast<Form>())
            Apply(openForm);
    }

    // -----------------------------------------------------------------
    // Control theming helpers
    // -----------------------------------------------------------------

    private static void ApplyControlTheme(Control control)
    {
        if (control is null) return;

        foreach (Control child in control.Controls)
            ApplyControlTheme(child);

        ApplyControl(control);
        TryApplyScrollbarTheme(control);
    }

    private static void ApplyControl(Control control)
    {
        switch (control)
        {
            // Sections read as a caption and a hairline rule, not a box (PaintGroupBox)
            case GroupBox gb:
                gb.BackColor = P.Canvas;
                gb.ForeColor = P.Text;
                gb.Paint -= PaintGroupBox;
                gb.Paint += PaintGroupBox;
                gb.Invalidate();
                break;

            // RoundedButton and PrimaryButton paint from the palette; plain buttons get the same flat look
            case Button b:
                b.FlatStyle = FlatStyle.Flat;
                b.FlatAppearance.BorderColor = P.Line;
                b.BackColor = P.Raised;
                b.ForeColor = P.Text;
                b.Invalidate();
                break;

            // The System style ignores colors (white box under some renderers), so checkboxes paint from the palette
            case CheckBox cb:
                cb.FlatStyle = FlatStyle.Standard;
                cb.BackColor = P.Canvas;
                cb.ForeColor = P.Text;
                cb.Paint -= PaintCheckBox;
                cb.Paint += PaintCheckBox;
                cb.Invalidate();
                break;

            case LinkLabel ll:
                ll.BackColor = Color.Transparent;
                ll.ForeColor = P.Text;
                ll.LinkColor = P.Link;
                ll.ActiveLinkColor = P.EmberText;
                ll.VisitedLinkColor = P.Link;
                break;

            case Label lbl:
                lbl.BackColor = Color.Transparent;
                lbl.ForeColor = P.Text;
                break;

            case ProgressBar pb:
                pb.ForeColor = P.Ember;
                pb.BackColor = P.Line;
                pb.Invalidate();
                break;

            case TreeView tv:
                tv.BackColor = P.Surface;
                tv.ForeColor = P.Text;
                tv.LineColor = P.Line;
                tv.Invalidate();
                break;

            case RichTextBox rtb:
                rtb.BackColor = P.Surface;
                rtb.ForeColor = P.Text;
                break;

            case ListBox lb:
                lb.BackColor = P.Surface;
                lb.ForeColor = P.Text;
                break;

            case TextBox tb:
                tb.BackColor = P.Raised;
                tb.ForeColor = P.Text;
                tb.BorderStyle = BorderStyle.FixedSingle;
                NativeMethods.RefreshCueBanner(tb);
                break;

            case TableLayoutPanel tlp:
                tlp.BackColor = P.Canvas;
                break;
            case FlowLayoutPanel flp:
                flp.BackColor = P.Canvas;
                break;

            // ComboBox: the native control paints its border and button with the system theme, so visual styles are
            // switched off and ComboBoxChrome paints the frame and arrow from the palette, in both themes.
            case ComboBox cb:
                cb.FlatStyle = FlatStyle.Flat;
                cb.BackColor = P.Raised;
                cb.ForeColor = P.Text;
                ComboBoxChrome chrome = ComboBoxChromes.GetValue(cb, static c => new ComboBoxChrome());
                chrome.Attach(cb);
                cb.Invalidate();
                break;

            case Panel p:
                p.BackColor = P.Canvas;
                break;
            case SplitContainer sc:
                sc.BackColor = P.Canvas;
                break;
            case TabHeader th:
                th.Invalidate();
                break;
            case ToggleSwitch ts:
                ts.Invalidate();
                break;
        }
    }

    private static void PaintGroupBox(object sender, PaintEventArgs e)
    {
        if (sender is not GroupBox gb) return;
        Graphics g = e.Graphics;
        using (SolidBrush back = new(gb.BackColor))
            g.FillRectangle(back, gb.ClientRectangle);

        int x = gb.DisplayRectangle.Left;
        string caption = gb.Text.ToUpperInvariant();
        using Font font = CreateSemiboldFont(gb.Font);
        Size size = caption.Length > 0 ? TextRenderer.MeasureText(g, caption, font) : Size.Empty;
        if (caption.Length > 0)
            TextRenderer.DrawText(g, caption, font, new Point(x - 2, 0), P.TextDim);
        int y = Math.Max(size.Height, 8) / 2;
        using Pen rule = new(P.Line);
        g.DrawLine(rule, caption.Length > 0 ? x - 2 + size.Width + 4 : 0, y, gb.Width - 1, y);
    }

    private static void PaintCheckBox(object sender, PaintEventArgs e)
    {
        if (sender is not CheckBox cb) return;
        Graphics g = e.Graphics;
        g.Clear(cb.BackColor);
        const int box = 13;
        Rectangle glyph = new(0, (cb.Height - box) / 2, box, box);
        DrawCheckBox(g, glyph.Location, glyph.Size, cb.CheckState != CheckState.Unchecked, cb.Enabled);
        TextRenderer.DrawText(g, cb.Text, cb.Font, new Rectangle(box + 4, 0, cb.Width - box - 4, cb.Height),
            cb.Enabled ? P.Text : P.TextFaint,
            TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.HidePrefix);
        if (!cb.Focused) return;
        using Pen ring = new(P.TextDim); // quiet: an ember outline read as an error on unchecked boxes
        g.DrawRectangle(ring, Rectangle.Inflate(glyph, 1, 1) with { Width = box + 1, Height = box + 1 });
    }

    // -----------------------------------------------------------------
    // Titlebar / platform-specific helpers
    // -----------------------------------------------------------------

    private static void ApplyTitleBar(Form form)
    {
        try
        {
            NativeMethods.EnableDarkTitleBar(form.Handle, IsDark ? 1 : 0);
            // Windows 11 can tint the caption to the canvas; older systems ignore it.
            NativeMethods.SetCaptionColors(form.Handle, P.Canvas, P.Text);
        }
        catch (Exception ex) { ProgramData.Log.Warn($"[Theme] Title bar theming failed: {ex.Message}"); }
    }

    private static void TryApplyScrollbarTheme(Control control)
    {
        try
        {
            // ComboBox chrome is fully owned by ComboBoxChrome (which disables visual styles itself).
            if (control is ComboBox) return;
            NativeImports.SetWindowTheme(control.Handle, IsDark ? "DarkMode_Explorer" : null, null);
        }
        catch (Exception ex) { ProgramData.Log.Warn($"[Theme] Scrollbar theming failed: {ex.Message}"); }
    }

    // -----------------------------------------------------------------
    // Context menu / ToolStrip theming
    // -----------------------------------------------------------------

    internal static void ApplyContextMenu(ContextMenuStrip contextMenu)
    {
        if (contextMenu is null) return;
        contextMenu.BackColor = P.Raised;
        contextMenu.ForeColor = P.Text;
        contextMenu.Renderer = new PaletteMenuRenderer();
        foreach (ToolStripItem item in contextMenu.Items)
            ApplyContextMenuItem(item);
    }

    private static void ApplyContextMenuItem(ToolStripItem item)
    {
        if (item is null) return;
        item.BackColor = P.Raised;
        item.ForeColor = P.Text;
        if (item is ToolStripMenuItem menuItem)
            foreach (ToolStripItem subItem in menuItem.DropDownItems)
                ApplyContextMenuItem(subItem);
    }

    internal static void ApplyToolStripDropDown(ToolStripDropDown dropDown)
    {
        if (dropDown is null) return;
        dropDown.BackColor = P.Raised;
        dropDown.ForeColor = P.Text;
        dropDown.Renderer = new PaletteMenuRenderer();
        foreach (ToolStripItem item in dropDown.Items)
        {
            item.BackColor = P.Raised;
            item.ForeColor = P.Text;
        }
    }

    private sealed class PaletteMenuRenderer : ToolStripProfessionalRenderer
    {
        public PaletteMenuRenderer() : base(new PaletteMenuColorTable()) => RoundedEdges = false;

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? P.Text : P.TextFaint;
            base.OnRenderItemText(e);
        }
    }

    private sealed class PaletteMenuColorTable : ProfessionalColorTable
    {
        public override Color MenuItemSelected => P.Selection;
        public override Color MenuItemSelectedGradientBegin => P.Selection;
        public override Color MenuItemSelectedGradientEnd => P.Selection;
        public override Color MenuItemBorder => P.Selection;
        public override Color MenuBorder => P.LineStrong;
        public override Color MenuItemPressedGradientBegin => P.Raised;
        public override Color MenuItemPressedGradientEnd => P.Raised;
        public override Color ImageMarginGradientBegin => P.Raised;
        public override Color ImageMarginGradientMiddle => P.Raised;
        public override Color ImageMarginGradientEnd => P.Raised;
        public override Color ToolStripDropDownBackground => P.Raised;
        public override Color SeparatorDark => P.Line;
        public override Color SeparatorLight => P.Line;
    }

    // -----------------------------------------------------------------
    // Painting helpers for CustomTreeView
    // -----------------------------------------------------------------

    /// <summary>
    /// Draws a checkbox glyph from the palette: an ember box with a tick when checked, a hairline box when not.
    /// Used in owner-drawn rows in both themes (CheckBoxRenderer always paints the system look).
    /// </summary>
    internal static void DrawCheckBox(Graphics g, Point point, Size glyphSize, bool isChecked, bool enabled = true)
    {
        if (g is null) return;
        int w = glyphSize.Width;
        int h = glyphSize.Height;
        Rectangle box = new(point.X, point.Y, w - 1, h - 1);
        SmoothingMode previous = g.SmoothingMode;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using GraphicsPath path = RoundedRect(box, 2);

        if (isChecked)
        {
            using SolidBrush fill = new(enabled ? P.Ember : Color.FromArgb(110, P.Ember));
            g.FillPath(fill, path);
            using Pen tick = new(enabled ? P.OnEmber : P.TextFaint, 1.7f)
            {
                StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round
            };
            float sx = w / 13f, sy = h / 13f;
            g.DrawLines(tick, [
                new PointF(point.X + 3 * sx, point.Y + 6.5f * sy),
                new PointF(point.X + 5.5f * sx, point.Y + 9 * sy),
                new PointF(point.X + 10 * sx, point.Y + 3.5f * sy)
            ]);
        }
        else
        {
            using SolidBrush fill = new(P.Raised);
            g.FillPath(fill, path);
            using Pen border = new(enabled ? P.ControlBorder : P.Line);
            g.DrawPath(border, path);
        }

        g.SmoothingMode = previous;
    }

    /// <summary>Expand/collapse chevron for owner-drawn tree rows.</summary>
    internal static void DrawChevron(Graphics g, Rectangle rect, bool expanded)
    {
        SmoothingMode previous = g.SmoothingMode;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using Pen pen = new(P.TextDim, 1.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        float cx = rect.Left + rect.Width / 2f, cy = rect.Top + rect.Height / 2f;
        g.DrawLines(pen, expanded
            ? [new PointF(cx - 3.5f, cy - 1.5f), new PointF(cx, cy + 2f), new PointF(cx + 3.5f, cy - 1.5f)]
            : [new PointF(cx - 1.5f, cy - 3.5f), new PointF(cx + 2f, cy), new PointF(cx - 1.5f, cy + 3.5f)]);
        g.SmoothingMode = previous;
    }

    /// <summary>
    /// Draws an installed unlocker as a stamp: a hairline box in the unlocker's ink with a faint wash of it inside.
    /// Returns the stamp's bounds.
    /// </summary>
    internal static Rectangle DrawBadge(Graphics g, Point location, int height, string text, Font font, Color ink)
    {
        const int padding = 5;
        Size size = TextRenderer.MeasureText(g, text, font, Size.Empty, TextFormatFlags.NoPadding);
        Rectangle stamp = new(location.X, location.Y, size.Width + padding * 2, height);
        using (SolidBrush wash = new(Color.FromArgb(IsDark ? 34 : 26, ink)))
            g.FillRectangle(wash, stamp);
        using (Pen border = new(ink))
            g.DrawRectangle(border, stamp.X, stamp.Y, stamp.Width - 1, stamp.Height - 1);
        TextRenderer.DrawText(g, text, font, stamp, ink,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        return stamp;
    }

    internal static GraphicsPath RoundedRect(Rectangle r, int radius)
    {
        int d = radius * 2;
        GraphicsPath path = new();
        path.AddArc(r.Left, r.Top, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Top, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    /// <summary>
    /// Draws the proxy picker field (background, border and text) used in CustomTreeView rows.
    /// </summary>
    internal static void DrawCustomComboBox(Graphics graphics, Rectangle rect, Font font, string text)
    {
        if (graphics is null) return;
        using SolidBrush comboBrush = new(CustomTreeViewComboBackColor);
        using Pen borderPen = new(CustomTreeViewComboBorderColor);
        graphics.FillRectangle(comboBrush, rect);
        graphics.DrawRectangle(borderPen, rect);
        TextRenderer.DrawText(graphics, text, font, rect with { X = rect.X + 3, Width = rect.Width - 3 },
            CustomTreeViewComboTextColor, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
    }

    /// <summary>
    /// Draws the proxy picker's dropdown button (right-side arrow) used in CustomTreeView rows.
    /// </summary>
    internal static void DrawCustomComboBoxButton(Graphics graphics, Rectangle rect)
    {
        if (graphics is null) return;
        using SolidBrush comboBrush = new(CustomTreeViewComboBackColor);
        using Pen borderPen = new(CustomTreeViewComboBorderColor);
        graphics.FillRectangle(comboBrush, rect);
        graphics.DrawRectangle(borderPen, rect);
        DrawChevron(graphics, rect, true);
    }

    // -----------------------------------------------------------------
    // ComboBox chrome
    //
    // The built-in ComboBox paints its border and dropdown arrow with the
    // LIGHT theme no matter what per-window theme (DarkMode_Explorer etc.) is
    // applied, because the native control draws them in WM_PAINT on the client
    // area.  The only reliable dark border + arrow is to disable visual styles
    // on the control entirely (SetWindowTheme(handle, "", "")) and paint the
    // chrome by hand from a NativeWindow subclass, exactly like the CustomTreeView
    // combo already does in managed drawing.
    // -----------------------------------------------------------------

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<ComboBox, ComboBoxChrome> ComboBoxChromes = new();

    private sealed class ComboBoxChrome : NativeWindow
    {
        private const int WM_NCPAINT = 0x0085;
        private const int WM_NCACTIVATE = 0x0086;
        private const int WM_PAINT = 0x000F;

        private ComboBox? _combo;

        internal void Attach(ComboBox combo)
        {
            Detach();
            _combo = combo;
            combo.HandleCreated += OnHandleCreated;
            combo.HandleDestroyed += OnHandleDestroyed;
            if (combo.IsHandleCreated)
                OnHandleCreated(combo, EventArgs.Empty);
        }

        internal void Detach()
        {
            ComboBox? combo = _combo;
            if (combo is null) return;
            combo.HandleCreated -= OnHandleCreated;
            combo.HandleDestroyed -= OnHandleDestroyed;
            ReleaseHandle();
            _combo = null;
            // Re-enable the default visual style so the control renders normally
            // again in light mode.
            try { NativeImports.SetWindowTheme(combo.Handle, null, null); }
            catch (Exception ex) { ProgramData.Log.Warn($"[Theme] ComboBox chrome detach failed: {ex.Message}"); }
        }

        private void OnHandleCreated(object? sender, EventArgs e)
        {
            if (_combo?.IsHandleCreated != true) return;
            try { NativeImports.SetWindowTheme(_combo.Handle, "", ""); }
            catch (Exception ex) { ProgramData.Log.Warn($"[Theme] ComboBox theme disable failed: {ex.Message}"); }
            AssignHandle(_combo.Handle);
        }

        private void OnHandleDestroyed(object? sender, EventArgs e) => ReleaseHandle();

        protected override void WndProc(ref Message m)
        {
            switch (m.Msg)
            {
                case WM_NCPAINT:
                    PaintRing();
                    // Validate exactly what we painted so the system doesn't loop NC paint.
                    if (m.WParam == (IntPtr)1)
                    {
                        _ = GetUpdateRect(_combo!.Handle, IntPtr.Zero, false);
                        _ = ValidateRect(_combo.Handle, IntPtr.Zero);
                        // Re-queue the client paint separately so the field still renders.
                        _ = InvalidateRect(_combo.Handle, IntPtr.Zero, false);
                    }
                    else
                    {
                        _ = ValidateRgn(_combo!.Handle, m.WParam);
                    }
                    m.Result = IntPtr.Zero;
                    return;

                case WM_NCACTIVATE:
                    base.WndProc(ref m); // default activation feedback
                    PaintRing();         // then re-cover the light NC frame it drew
                    return;

                case WM_PAINT:
                    base.WndProc(ref m); // native paints dark field + light button
                    PaintButton();       // then cover the light button with dark + arrow
                    PaintRing();         // then re-cover the light 3D bevel frame the
                                         // native client paint drew over our NC ring
                    m.Result = IntPtr.Zero;
                    return;

                default:
                    base.WndProc(ref m);
                    break;
            }
        }

        private void PaintRing()
        {
            if (_combo?.Handle == IntPtr.Zero) return;
            IntPtr hdc = GetWindowDC(_combo.Handle);
            if (hdc == IntPtr.Zero) return;
            try
            {
                using Graphics g = Graphics.FromHdc(hdc);
                int w = _combo.Width, h = _combo.Height;
                using SolidBrush back = new(P.Raised);
                using Pen border = new(P.LineStrong);
                // Cover only the outer 2px frame (the native NC frame plus the
                // native client-area bevel) - never the interior, so the text
                // and arrow painted by WM_PAINT remain visible.
                g.FillRectangle(back, 0, 0, w, 2);        // top
                g.FillRectangle(back, 0, h - 2, w, 2);    // bottom
                g.FillRectangle(back, 0, 0, 2, h);        // left
                g.FillRectangle(back, w - 2, 0, 2, h);    // right
                g.DrawRectangle(border, 0, 0, w - 1, h - 1);
            }
            finally
            {
                _ = ReleaseDC(_combo.Handle, hdc);
            }
        }

        private void PaintButton()
        {
            if (_combo?.Handle == IntPtr.Zero) return;
            COMBOBOXINFO info = new() { cbSize = System.Runtime.InteropServices.Marshal.SizeOf<COMBOBOXINFO>() };
            if (!GetComboBoxInfo(_combo.Handle, ref info)) return;
            Rectangle btn = new(
                info.rcButton.left, info.rcButton.top,
                info.rcButton.right - info.rcButton.left,
                info.rcButton.bottom - info.rcButton.top);
            if (btn.Width <= 0 || btn.Height <= 0) return;

            using Graphics g = _combo.CreateGraphics();
            using SolidBrush back = new(P.Raised);
            using Pen sep = new(P.LineStrong);
            using SolidBrush arrow = new(P.Text);
            g.FillRectangle(back, btn);
            g.DrawLine(sep, btn.Left, btn.Top, btn.Left, btn.Bottom - 1);
            int cx = btn.Left + btn.Width / 2;
            int cy = btn.Top + btn.Height / 2;
            Point[] pts =
            [
                new(cx, cy + 2),
                new(cx - 5, cy - 2),
                new(cx + 5, cy - 2)
            ];
            g.FillPolygon(arrow, pts);
        }

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        private struct RECT
        {
            public int left, top, right, bottom;
        }

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        private struct COMBOBOXINFO
        {
            public int cbSize;
            public RECT rcItem;
            public RECT rcButton;
            public int stateButton;
            public IntPtr hwndCombo;
            public IntPtr hwndItem;
            public IntPtr hwndList;
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern IntPtr GetWindowDC(IntPtr hWnd);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        private static extern bool GetComboBoxInfo(IntPtr hWnd, ref COMBOBOXINFO pcbi);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool GetUpdateRect(IntPtr hWnd, IntPtr lpRect, bool bErase);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool ValidateRect(IntPtr hWnd, IntPtr lpRect);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool InvalidateRect(IntPtr hWnd, IntPtr lpRect, bool bErase);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool ValidateRgn(IntPtr hWnd, IntPtr hRgn);
    }
}

    /// <summary>
    /// Wraps Win32 API calls that have no managed equivalent in WinForms.
/// These P/Invoke declarations are required because .NET does not expose
/// the underlying Windows messages or DWM attributes through its own APIs.
/// </summary>
internal static class NativeMethods
{
    // DWM attribute index for enabling/disabling the immersive dark title bar.
    // Documented in dwmapi.h; value 20 corresponds to DWMWA_USE_IMMERSIVE_DARK_MODE
    // (Windows 10 build 19041+ / Windows 11).
    private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;

    // DwmSetWindowAttribute allows setting per-window Desktop Window Manager attributes.
    // We use it here to flip the title bar to dark or light depending on the active theme,
    // since WinForms has no built-in API to control title bar coloring.
    [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(System.IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    /// <summary>
    /// Toggles the dark/light title bar chrome for the given window handle.
    /// Pass <c>1</c> for dark mode, <c>0</c> for light mode.
    /// </summary>
    internal static void EnableDarkTitleBar(System.IntPtr handle, int useDark)
    {
        _ = DwmSetWindowAttribute(handle, DWMWA_USE_IMMERSIVE_DARK_MODE, ref useDark, sizeof(int));
    }

    // DWMWA_CAPTION_COLOR / DWMWA_TEXT_COLOR: Windows 11 (build 22000+); earlier versions return an error, ignored.
    private const int DWMWA_CAPTION_COLOR = 35;
    private const int DWMWA_TEXT_COLOR = 36;

    /// <summary>Tints the title bar to the theme's canvas and text colors where Windows supports it.</summary>
    internal static void SetCaptionColors(System.IntPtr handle, System.Drawing.Color caption, System.Drawing.Color text)
    {
        int captionRef = System.Drawing.ColorTranslator.ToWin32(caption);
        int textRef = System.Drawing.ColorTranslator.ToWin32(text);
        _ = DwmSetWindowAttribute(handle, DWMWA_CAPTION_COLOR, ref captionRef, sizeof(int));
        _ = DwmSetWindowAttribute(handle, DWMWA_TEXT_COLOR, ref textRef, sizeof(int));
    }

    // The following three uxtheme.dll exports are undocumented; they are reached by
    // ordinal.  Opting the process into dark mode (SetPreferredAppMode) is a
    // prerequisite for "DarkMode_Explorer" window themes — without it, uxtheme
    // silently renders those controls with the light theme instead.
    [System.Runtime.InteropServices.DllImport("uxtheme.dll", EntryPoint = "#104")]
    private static extern void RefreshImmersiveColorPolicyState();

    [System.Runtime.InteropServices.DllImport("uxtheme.dll", EntryPoint = "#135")]
    private static extern int SetPreferredAppMode(int appMode);

    [System.Runtime.InteropServices.DllImport("uxtheme.dll", EntryPoint = "#136")]
    private static extern void FlushMenuThemes();

    /// <summary>
    /// Opts the process into Windows 10/11 dark mode for common controls.
    /// Must be called once at startup, before any window or control is created,
    /// otherwise SetWindowTheme(handle, "DarkMode_Explorer", null) falls back
    /// to light rendering.
    /// </summary>
    internal static void EnableProcessDarkMode()
    {
        try
        {
            RefreshImmersiveColorPolicyState();
            _ = SetPreferredAppMode(1); // PreferredAppMode.AllowDark
            FlushMenuThemes();
        }
        catch (Exception ex) { ProgramData.Log.Warn($"[Theme] Dark mode opt-in failed: {ex.Message}"); }
    }

    // Win32 Edit control message that sets or updates the cue (placeholder) banner text.
    // WinForms sets PlaceholderText once at creation time via this same message internally,
    // but does not re-send it when the control's colors change.  When we restyle a TextBox
    // for dark/light mode the cue banner can disappear, so we must re-send the message
    // manually to make the placeholder visible again.
    private const int EM_SETCUEBANNER = 0x1501;

    // SendMessage is the standard Win32 mechanism for posting messages directly to a
    // window/control handle.  We use the Unicode variant so the placeholder string is
    // transmitted without any ANSI conversion.
    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    private static extern System.IntPtr SendMessage(System.IntPtr hWnd, int msg, System.IntPtr wParam, string lParam);

    /// <summary>
    /// Re-sends <c>EM_SETCUEBANNER</c> to the given TextBox so its placeholder text
    /// is redrawn after a theme change has altered the control's background or foreground colors.
    /// Does nothing if the control handle has not yet been created or the placeholder is empty.
    /// </summary>
    internal static void RefreshCueBanner(System.Windows.Forms.TextBox textBox)
    {
        if (textBox?.IsHandleCreated == true && textBox.PlaceholderText is { Length: > 0 })
            SendMessage(textBox.Handle, EM_SETCUEBANNER, (System.IntPtr)1, textBox.PlaceholderText);
    }
}