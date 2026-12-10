using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using System.Windows.Forms.VisualStyles;
using CreamInstaller.Forms;
using CreamInstaller.Resources;
using CreamInstaller.Utility;
using static CreamInstaller.Resources.Resources;

namespace CreamInstaller.Components;

internal sealed class CustomTreeView : TreeView
{
    private const string ProxyToggleString = "Proxy";
    private const string ExtraProtectionToggleString = "Extra Protection";

    private readonly Dictionary<Selection, Rectangle> checkBoxBounds = [];
    private readonly Dictionary<Selection, Rectangle> extraProtectionCheckBoxBounds = [];
    private readonly Dictionary<Selection, Rectangle> comboBoxBounds = [];

    private readonly Dictionary<TreeNode, Rectangle> selectionBounds = [];
    private SolidBrush backBrush;
    private Color lastBackColor; // Tracks the last background color

    // Selection background brush (used instead of SystemBrushes.Highlight to support dark mode)
    private SolidBrush selectionBrush;
    private Color lastSelectionBackColor;

    private ToolStripDropDown comboBoxDropDown;
    private Font comboBoxFont;
    private Font monoFont;
    private Font badgeFont;
    private Form form;

    private const TextFormatFlags CellFlags = TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix
        | TextFormatFlags.SingleLine | TextFormatFlags.NoClipping;

    internal CustomTreeView()
    {
            ShowNodeToolTips = true;
            DrawMode = TreeViewDrawMode.OwnerDrawAll;
        Invalidated += OnInvalidated;
        DrawNode += DrawTreeNode;
        Disposed += OnDisposed;
        SetStyle(ControlStyles.ResizeRedraw, true); // keeps the centered empty-state text centered
    }

    /// <summary>Shown centered while the list is enabled and has no rows.</summary>
    internal string EmptyText { get; set; }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x203)
            m.Result = nint.Zero;
        else
            base.WndProc(ref m);
        form = FindForm();
        if (m.Msg == 0x000F && Enabled && Nodes.Count == 0 && !string.IsNullOrEmpty(EmptyText))
        {
            using Graphics graphics = CreateGraphics();
            TextRenderer.DrawText(graphics, EmptyText, Font, ClientRectangle, ThemeManager.TextDimColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak
                | TextFormatFlags.NoPrefix);
        }
    }

    private void OnDisposed(object sender, EventArgs e)
    {
        backBrush?.Dispose();
        backBrush = null;
        selectionBrush?.Dispose();
        selectionBrush = null;
        comboBoxFont?.Dispose();
        comboBoxFont = null;
        monoFont?.Dispose();
        monoFont = null;
        badgeFont?.Dispose();
        badgeFont = null;
        comboBoxDropDown?.Dispose();
        comboBoxDropDown = null;
    }

    // Draws a short status note ("old", "→ smoke") after the badge and returns its right edge.
    private static int DrawNote(Graphics graphics, string text, int x, Rectangle row, Color color, Font font)
    {
        Size size = TextRenderer.MeasureText(graphics, text, font, Size.Empty, TextFormatFlags.NoPadding);
        TextRenderer.DrawText(graphics, text, font, new Rectangle(x, row.Y, size.Width, row.Height), color,
            TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        return x + size.Width;
    }

    private void OnInvalidated(object sender, EventArgs e)
    {
        checkBoxBounds.Clear();
        extraProtectionCheckBoxBounds.Clear();
        comboBoxBounds.Clear();
        selectionBounds.Clear();
        backBrush?.Dispose();
        backBrush = null;
        lastBackColor = Color.Empty;

        selectionBrush?.Dispose();
        selectionBrush = null;
        lastSelectionBackColor = Color.Empty;
    }

    private void DrawTreeNode(object sender, DrawTreeNodeEventArgs e)
    {
        TreeNode node = e.Node;
        if (node is not { IsVisible: true })
        {
            e.DrawDefault = true;
            return;
        }

        bool highlighted = (e.State & TreeNodeStates.Selected) == TreeNodeStates.Selected && Focused;
        Graphics graphics = e.Graphics;

        // Recreate back brush if background color changed
        if (backBrush == null || lastBackColor != BackColor)
        {
            backBrush?.Dispose();
            backBrush = new(BackColor);
            lastBackColor = BackColor;
        }

        // If highlighted, prepare a selection brush that respects the theme
        if (highlighted)
        {
            Color selColor = ThemeManager.CustomTreeViewSelectionBackColor;
            if (selectionBrush == null || lastSelectionBackColor != selColor)
            {
                selectionBrush?.Dispose();
                selectionBrush = new(selColor);
                lastSelectionBackColor = selColor;
            }
        }

        Form form = FindForm();

        if (CheckBoxes)
        {
            // Rows are owner-drawn in both themes, so they share the palette's checkboxes, chevrons and selection.
            e.DrawDefault = false;

            Rectangle rowRect = new(0, node.Bounds.Top, ClientSize.Width, node.Bounds.Height);
            graphics.FillRectangle(highlighted ? selectionBrush : backBrush, rowRect);
            if (highlighted)
                using (SolidBrush marker = new(ThemeManager.EmberColor))
                    graphics.FillRectangle(marker, 0, rowRect.Top, 3, rowRect.Height);

            Font nodeFont = node.NodeFont ?? Font;
            TextRenderer.DrawText(graphics, node.Text, nodeFont, node.Bounds,
                Enabled ? ForeColor : ThemeManager.TextFaintColor, CellFlags);

            Size cbSize = CheckBoxRenderer.GetGlyphSize(graphics, CheckBoxState.UncheckedNormal);
            ThemeManager.DrawCheckBox(graphics, new Point(node.Bounds.Left - cbSize.Width - 2,
                node.Bounds.Top + node.Bounds.Height / 2 - cbSize.Height / 2), cbSize, node.Checked, Enabled);

            // Expand/collapse chevron: the system skips its glyph when DrawDefault is false
            if (node.Nodes.Count > 0)
            {
                const int glyphSize = 13;
                int glyphX = node.Level * Indent + (Indent - glyphSize) / 2 + (ShowRootLines ? 0 : -Indent);
                ThemeManager.DrawChevron(graphics, new Rectangle(glyphX,
                    node.Bounds.Top + node.Bounds.Height / 2 - glyphSize / 2, glyphSize, glyphSize), node.IsExpanded);
            }
        }
        else
            e.DrawDefault = true;

        Font font = node.NodeFont ?? Font;
        Brush brush = highlighted ? (Brush)selectionBrush : backBrush;
        Rectangle bounds = node.Bounds;
        Rectangle selectionBounds = bounds;

        if (form is not MainForm and not ScanDialog)
            return;

        string id = node.Name;
        Platform platform = (node.Tag as Platform?).GetValueOrDefault(Platform.None);
        DLCType dlcType = (node.Tag as DLCType?).GetValueOrDefault(DLCType.None);
        if (string.IsNullOrWhiteSpace(id) || platform is Platform.None && dlcType is DLCType.None)
            return;

        Color color = Enabled
            ? ThemeManager.CustomTreeViewPlatformColor
            : ThemeManager.CustomTreeViewDisabledPlatformColor;
        string text;
        if (dlcType is not DLCType.None)
        {
            SelectionDLC dlc = SelectionDLC.FromId(dlcType, node.Parent?.Name, id);
            text = dlc?.Selection != null ? dlc.Selection.Platform.ToString() : dlcType.ToString();
        }
        else
        {
            text = platform.ToString();
            if (platform is Platform.Steam)
            {
                Selection selection = Selection.FromId(platform, id);
                if (selection is not null && selection.SteamApiDllMissing)
                    text = "Proxy Only";
            }
        }

        Size size = TextRenderer.MeasureText(graphics, text, font);
        bounds = bounds with { X = bounds.X + bounds.Width, Width = size.Width };
        selectionBounds = new(selectionBounds.Location, selectionBounds.Size + bounds.Size with { Height = 0 });
        graphics.FillRectangle(brush, bounds);
        TextRenderer.DrawText(graphics, text, font, bounds with { X = bounds.X - 1 }, color, CellFlags);

        if (platform is not Platform.Paradox)
        {
            // App IDs in a monospace face, so they read as identifiers and line up digit for digit
            color = Enabled ? ThemeManager.CustomTreeViewIdColor : ThemeManager.CustomTreeViewDisabledIdColor;
            monoFont ??= ThemeManager.CreateMonoFont(font);
            text = id;
            size = TextRenderer.MeasureText(graphics, text, monoFont);
            const int left = -4;
            bounds = bounds with { X = bounds.X + bounds.Width + left, Width = size.Width };
            selectionBounds = new(selectionBounds.Location,
                selectionBounds.Size + new Size(bounds.Size.Width + left, 0));
            graphics.FillRectangle(brush, bounds);
            TextRenderer.DrawText(graphics, text, monoFont, bounds with { X = bounds.X - 1 }, color, CellFlags);
        }

        // Draw "NEW" tag after the AppID for newly discovered DLCs
        if (dlcType is not DLCType.None)
        {
            SelectionDLC dlc = SelectionDLC.FromId(dlcType, node.Parent?.Name, id);
            if (dlc?.IsNew == true)
            {
                const string newTag = " NEW";
                size = TextRenderer.MeasureText(graphics, newTag, font);
                bounds = bounds with { X = bounds.X + bounds.Width + 1, Width = size.Width };
                selectionBounds = new(selectionBounds.Location,
                    selectionBounds.Size + new Size(bounds.Size.Width + 1, 0));
                graphics.FillRectangle(brush, bounds);
                TextRenderer.DrawText(graphics, newTag, font, bounds with { X = bounds.X - 1 },
                    ThemeManager.EmberTextColor, CellFlags);
            }
        }

        if (form is MainForm)
        {
            Selection selection = Selection.FromId(platform, id);
            if (selection is not null)
            {
                if (bounds == node.Bounds)
                {
                    size = new(4, 0);
                    bounds = bounds with { X = bounds.X + bounds.Width, Width = size.Width };
                    graphics.FillRectangle(brush, bounds);
                }

                // Unlocker badge
                if (selection.InstalledUnlocker != InstalledUnlocker.None)
                {
                    // The installed unlocker as a stamp in its own ink, then plain-text notes: "old" when its DLL is
                    // older than the one this build installs, and "-> X" when a checked game will switch on the next
                    // Generate and Install.
                    int start = bounds.X + bounds.Width;
                    badgeFont ??= ThemeManager.CreateSemiboldFont(font);
                    Rectangle stamp = ThemeManager.DrawBadge(graphics, new Point(start + 4, bounds.Y + 2),
                        bounds.Height - 4, selection.InstalledUnlockerName, badgeFont,
                        ThemeManager.BadgeColor(selection.InstalledUnlocker));
                    int end = stamp.Right;
                    if (selection.UnlockerOutdated)
                        end = DrawNote(graphics, "old", end + 5, bounds, ThemeManager.AmberColor, font);
                    if (selection.Enabled && selection.InstalledUnlocker is InstalledUnlocker.SmokeAPI or InstalledUnlocker.CreamAPI &&
                        (selection.InstalledUnlocker == InstalledUnlocker.SmokeAPI) != Program.UseSmokeAPI)
                        end = DrawNote(graphics, Program.UseSmokeAPI ? "→ smoke" : "→ CreamAPI", end + 5, bounds,
                            ThemeManager.EmberTextColor, font);
                    selectionBounds = new(selectionBounds.Location, selectionBounds.Size + new Size(end - start + 2, 0));
                    bounds = bounds with { X = start, Width = end - start + 2 };
                }

                // Show Extra Protection checkbox for CreamAPI:
                // - When CreamAPI is installed, OR
                // - When no unlocker is installed yet AND user hasn't enabled SmokeAPI mode, OR
                // - When SmokeAPI is installed BUT user has disabled SmokeAPI mode (about to replace with CreamAPI)
                bool showExtraProtection = selection.InstalledUnlocker == InstalledUnlocker.CreamAPI ||
                    (selection.InstalledUnlocker == InstalledUnlocker.None && !Program.UseSmokeAPI) ||
                    (selection.InstalledUnlocker == InstalledUnlocker.SmokeAPI && !Program.UseSmokeAPI);

                if (showExtraProtection)
                {
                    CheckBoxState extraProtState = selection.UseExtraProtection
                        ? (Enabled ? CheckBoxState.CheckedNormal : CheckBoxState.CheckedDisabled)
                        : (Enabled ? CheckBoxState.UncheckedNormal : CheckBoxState.UncheckedDisabled);
                    size = CheckBoxRenderer.GetGlyphSize(graphics, extraProtState);
                    bounds = bounds with { X = bounds.X + bounds.Width, Width = size.Width };
                    selectionBounds = new(selectionBounds.Location, selectionBounds.Size + bounds.Size with { Height = 0 });
                    Rectangle extraProtCheckBoxBounds = bounds;
                    graphics.FillRectangle(brush, bounds);
                    Point point = new(bounds.Left, bounds.Top + bounds.Height / 2 - size.Height / 2);
                    ThemeManager.DrawCheckBox(graphics, point, size, selection.UseExtraProtection, Enabled);

                    text = ExtraProtectionToggleString;
                    size = TextRenderer.MeasureText(graphics, text, font);
                    int leftEP = 1;
                    bounds = bounds with { X = bounds.X + bounds.Width, Width = size.Width + leftEP };
                    selectionBounds = new(selectionBounds.Location, selectionBounds.Size + bounds.Size with { Height = 0 });
                    extraProtCheckBoxBounds = new(extraProtCheckBoxBounds.Location, extraProtCheckBoxBounds.Size + bounds.Size with { Height = 0 });
                    graphics.FillRectangle(brush, bounds);
                    TextRenderer.DrawText(graphics, text, font, bounds with { X = bounds.X - 1 + leftEP },
                        Enabled ? ThemeManager.CustomTreeViewProxyColor : ThemeManager.CustomTreeViewDisabledProxyColor,
                        CellFlags);

                    extraProtectionCheckBoxBounds[selection] = RectangleToClient(extraProtCheckBoxBounds);

                    // Add spacing before proxy checkbox
                    size = new(4, 0);
                    bounds = bounds with { X = bounds.X + bounds.Width, Width = size.Width };
                    graphics.FillRectangle(brush, bounds);
                }

                CheckBoxState proxyState = selection.UseProxy
                    ? (Enabled ? CheckBoxState.CheckedNormal : CheckBoxState.CheckedDisabled)
                    : (Enabled ? CheckBoxState.UncheckedNormal : CheckBoxState.UncheckedDisabled);
                size = CheckBoxRenderer.GetGlyphSize(graphics, proxyState);
                bounds = bounds with { X = bounds.X + bounds.Width, Width = size.Width };
                selectionBounds = new(selectionBounds.Location, selectionBounds.Size + bounds.Size with { Height = 0 });
                Rectangle checkBoxBounds = bounds;
                graphics.FillRectangle(brush, bounds);
                ThemeManager.DrawCheckBox(graphics, new Point(bounds.Left, bounds.Top + bounds.Height / 2 - size.Height / 2),
                    size, selection.UseProxy, Enabled);

                text = ProxyToggleString;
                size = TextRenderer.MeasureText(graphics, text, font);
                int left = 1;
                bounds = bounds with { X = bounds.X + bounds.Width, Width = size.Width + left };
                selectionBounds = new(selectionBounds.Location, selectionBounds.Size + bounds.Size with { Height = 0 });
                checkBoxBounds = new(checkBoxBounds.Location, checkBoxBounds.Size + bounds.Size with { Height = 0 });
                graphics.FillRectangle(brush, bounds);
                TextRenderer.DrawText(graphics, text, font, bounds with { X = bounds.X - 1 + left },
                    Enabled ? ThemeManager.CustomTreeViewProxyColor : ThemeManager.CustomTreeViewDisabledProxyColor,
                    CellFlags);

                this.checkBoxBounds[selection] = RectangleToClient(checkBoxBounds);

                if (selection.UseProxy)
                {
                    // Same size as the row text: the old 6 pt picker was too small to read.
                    comboBoxFont ??= new Font(font, FontStyle.Regular);

                    text = selection.GetSelectedProxyOption().DisplayName;
                    size = TextRenderer.MeasureText(graphics, text, comboBoxFont) + new Size(6, 0);
                    const int padding = 2;
                    bounds = new(bounds.X + bounds.Width, bounds.Y + padding / 2, size.Width, bounds.Height - padding);
                    selectionBounds = new(selectionBounds.Location,
                        selectionBounds.Size + bounds.Size with { Height = 0 });
                    Rectangle comboBoxBounds = bounds;

                    // Themed combobox background + text (centralized in ThemeManager)
                    ThemeManager.DrawCustomComboBox(graphics, bounds, comboBoxFont, text);

                    size = new(14, 0);
                    left = -1;
                    bounds = bounds with { X = bounds.X + bounds.Width + left, Width = size.Width };
                    selectionBounds = new(selectionBounds.Location,
                        selectionBounds.Size + new Size(bounds.Size.Width + left, 0));
                    comboBoxBounds = new(comboBoxBounds.Location,
                        comboBoxBounds.Size + new Size(bounds.Size.Width + left, 0));

                    // Themed combobox dropdown button (centralized in ThemeManager)
                    ThemeManager.DrawCustomComboBoxButton(graphics, bounds);

                    this.comboBoxBounds[selection] = RectangleToClient(comboBoxBounds);
                }
                else
                    _ = comboBoxBounds.Remove(selection);
            }
        }

        this.selectionBounds[node] = RectangleToClient(selectionBounds);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Refresh();
        Point clickPoint = PointToClient(e.Location);
        MainForm selectForm = (form ??= FindForm()) as MainForm;
        foreach (KeyValuePair<TreeNode, Rectangle> pair in selectionBounds)
            if (pair.Key.TreeView is null)
                _ = selectionBounds.Remove(pair.Key);
            else if (pair.Key.IsVisible && pair.Value.Contains(clickPoint))
            {
                SelectedNode = pair.Key;
                if (e.Button is MouseButtons.Right && selectForm is not null)
                    selectForm.OnNodeRightClick(pair.Key, e.Location);
                break;
            }

        if (e.Button is not MouseButtons.Left || !ComboBoxRenderer.IsSupported)
            return;

        if (comboBoxBounds.Count > 0 && selectForm is not null)
            foreach (KeyValuePair<Selection, Rectangle> pair in comboBoxBounds)
                if (!Selection.All.ContainsKey(pair.Key))
                    _ = comboBoxBounds.Remove(pair.Key);
                else if (pair.Value.Contains(clickPoint))
                {
                    ProxyOption[] proxies = pair.Key.GetAvailableProxies().ToArray();
                    comboBoxDropDown ??= new();
                    comboBoxDropDown.ShowItemToolTips = false;
                    comboBoxDropDown.Items.Clear();

                    HashSet<string> imported = null;
                    string primaryExecutable = pair.Key.PrimaryExecutablePath;
                    if (primaryExecutable is not null &&
                        PeImports.TryGetImportedModules(primaryExecutable, out HashSet<string> importedModules))
                        imported = importedModules;

                    IEnumerable<ProxyOption> ordered = imported is null
                        ? proxies
                        : proxies.Where(option => imported.Contains(option.FileName))
                            .Concat(proxies.Where(option => !imported.Contains(option.FileName)));

                    foreach (ProxyOption proxy in ordered)
                    {
                        bool canUse = true;
                        foreach ((string directory, BinaryType _) in pair.Key.ExecutableDirectories)
                        {
                            string path = directory + @"\" + proxy.FileName;
                            if (!path.FileExists() || path.IsResourceFile(ResourceIdentifier.Koaloader) ||
                                path.IsResourceFile(ResourceIdentifier.Steamworks32) ||
                                path.IsResourceFile(ResourceIdentifier.Steamworks64))
                                continue;
                            canUse = false;
                            break;
                        }

                        if (canUse)
                        {
                            ToolStripMenuItem menuItem = new(proxy.DisplayName, null, (_, _) =>
                            {
                                pair.Key.Proxy = proxy.Name;
                                pair.Key.ProxyKind = proxy.Kind;
                                pair.Key.ProxyExplicitlySet = true;
                                selectForm.OnProxyChanged();
                            })
                            {
                                Font = comboBoxFont
                            };
                            _ = comboBoxDropDown.Items.Add(menuItem);
                        }
                    }

                    // Apply theme using ThemeManager
                    ThemeManager.ApplyToolStripDropDown(comboBoxDropDown);

                    comboBoxDropDown.Show(this, PointToScreen(new(pair.Value.Left, pair.Value.Bottom - 1)));
                    break;
                }

        foreach (KeyValuePair<Selection, Rectangle> pair in checkBoxBounds)
            if (!Selection.All.ContainsKey(pair.Key))
                _ = checkBoxBounds.Remove(pair.Key);
            else if (pair.Value.Contains(clickPoint))
            {
                if (pair.Key.SteamApiDllMissing)
                    return;
                pair.Key.UseProxy = !pair.Key.UseProxy;
                pair.Key.ProxyExplicitlySet = true;
                selectForm?.OnProxyChanged();
                break;
            }

        foreach (KeyValuePair<Selection, Rectangle> pair in extraProtectionCheckBoxBounds)
            if (!Selection.All.ContainsKey(pair.Key))
                _ = extraProtectionCheckBoxBounds.Remove(pair.Key);
            else if (pair.Value.Contains(clickPoint))
            {
                pair.Key.UseExtraProtection = !pair.Key.UseExtraProtection;
                selectForm?.OnExtraProtectionChanged();
                break;
            }
    }
}