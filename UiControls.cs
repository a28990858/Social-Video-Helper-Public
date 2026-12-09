using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal static class UiDrawing
{
    internal static readonly Color Ink = Color.FromArgb(34, 34, 36);
    internal static readonly Color Muted = Color.FromArgb(126, 126, 126);
    internal static readonly Color Border = Color.FromArgb(225, 225, 225);
    internal static readonly Color Disabled = Color.FromArgb(156, 163, 175);
    internal static readonly Color DisabledFill = Color.FromArgb(233, 237, 242);
    internal static readonly Color Blue = Color.FromArgb(8, 122, 255);
    internal static readonly Color BlueHover = Color.FromArgb(87, 164, 255);
    internal static readonly Color BluePressed = Color.FromArgb(0, 94, 204);
    internal static readonly Color Tertiary = Color.FromArgb(230, 243, 255);
    internal static readonly Color TertiaryHover = Color.FromArgb(245, 250, 255);
    internal static readonly Color TertiaryPressed = Color.FromArgb(204, 231, 255);
    // Chrome-inspired dark surfaces.  Keep the product blue separate so the
    // dark theme changes neutral colors only.
    internal static readonly Color DarkControl = Color.FromArgb(48, 49, 52);
    internal static readonly Color DarkBorder = Color.FromArgb(95, 99, 104);
    internal static readonly Color DarkDisabledFill = Color.FromArgb(28, 29, 32);
    internal static readonly Color DarkDisabledBorder = Color.FromArgb(58, 61, 65);
    internal static readonly Color DarkDisabled = Color.FromArgb(116, 121, 128);
    internal static readonly Color DarkHover = Color.FromArgb(60, 64, 67);
    internal static readonly Color DarkPressed = Color.FromArgb(72, 76, 80);
    internal static readonly Color DarkText = Color.FromArgb(215, 218, 223);
    internal static readonly Color DarkIcon = Color.FromArgb(189, 193, 198);
    internal static bool IsDark(Control control)
    {
        for (Control current = control; current != null; current = current.Parent)
            if (current.BackColor.GetBrightness() < .35f) return true;
        return false;
    }
    internal static GraphicsPath Round(Rectangle r, int radius)
    {
        int d = Math.Max(2, Math.Min(radius * 2, Math.Min(r.Width, r.Height)));
        var p = new GraphicsPath();
        p.AddArc(r.Left, r.Top, d, d, 180, 90); p.AddArc(r.Right - d, r.Top, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.Left, r.Bottom - d, d, d, 90, 90); p.CloseFigure(); return p;
    }
    internal static Image Icon(string name)
    {
        string asset = name.EndsWith("-disabled", StringComparison.Ordinal) ? name.Substring(0, name.Length - 9) : name;
        switch (name)
        {
            case "folder": asset = "folder-input-output"; break;
            case "clock": case "clock-disabled": asset = "clock-cover-settings"; break;
            case "preview": asset = "live-preview"; break;
            case "video-file": asset = "video-file-emblem"; break;
            case "skip-back": case "skip-back-disabled": asset = "turn-backward"; break;
            case "skip-forward": case "skip-forward-disabled": asset = "turn-forward"; break;
            case "play-state": case "play-state-disabled": asset = "play"; break;
            case "pause-state": case "pause-state-disabled": asset = "pause"; break;
            case "position-disabled": asset = "position"; break;
        }
        var vector = SvgIconRenderer.Load(asset, name.EndsWith("-disabled", StringComparison.Ordinal) ? (Color?)Disabled :
            name == "video-file" || name == "Information-emblem" ? (Color?)Blue : null);
        if (vector == null) throw new InvalidOperationException("Missing embedded SVG icon: " + asset);
        return vector;
    }
}

internal sealed class SvgIconBox : PictureBox
{
    internal string IconName;
    internal Color? IconColor;
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (IconName == null) return;
        int size = Math.Min(Width, Height);
        Color? color = IconColor ?? (UiDrawing.IsDark(this) ? (Color?)UiDrawing.DarkIcon : null);
        SvgIconRenderer.Draw(e.Graphics, IconName, new Rectangle((Width - size) / 2, (Height - size) / 2, size, size), color);
    }
}

internal sealed class SvgEmblemLabel : Label
{
    internal string IconName;
    internal int SlotSize;
    internal bool Muted;
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (IconName == null) return;
        int size = Math.Min(SlotSize, Math.Min(Width, Height));
        SvgIconRenderer.Draw(e.Graphics, IconName, new Rectangle((Width - size) / 2, (Height - size) / 2, size, size),
            Muted ? (Color?)(UiDrawing.IsDark(this) ? UiDrawing.DarkDisabled : UiDrawing.Disabled) : (UiDrawing.IsDark(this) ? (Color?)UiDrawing.DarkIcon : null));
    }
}

internal sealed class HeaderTitleLabel : Label
{
    public HeaderTitleLabel()
    {
        AutoSize = false;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }
    protected override void OnPaintBackground(PaintEventArgs e)
    {
        e.Graphics.Clear(Parent == null ? BackColor : Parent.BackColor);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        OnPaintBackground(e);
        e.Graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        using (var brush = new SolidBrush(ForeColor))
        using (var format = (StringFormat)StringFormat.GenericTypographic.Clone())
        {
            format.FormatFlags |= StringFormatFlags.NoWrap;
            format.LineAlignment = StringAlignment.Center;
            e.Graphics.DrawString(Text ?? "", Font, brush,
                new RectangleF(2, 0, Math.Max(0, Width - 4), Height), format);
        }
    }
}

internal sealed class Surface : Panel
{
    public Color BorderColor = Color.FromArgb(225, 225, 225);
    public int Radius = 16;
    public Surface() { DoubleBuffered = true; ResizeRedraw = true; }
    protected override void OnPaintBackground(PaintEventArgs e)
    {
        if (Width < 1 || Height < 1) return;
        // Panel's default background painter fills the entire rectangular
        // client area.  That square fill used to remain visible outside the
        // rounded outline whenever a field switched to its disabled color.
        e.Graphics.Clear(Parent == null ? SystemColors.Control : Parent.BackColor);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using (var path = UiDrawing.Round(new Rectangle(0, 0, Width - 1, Height - 1), Radius))
        using (var brush = new SolidBrush(BackColor)) e.Graphics.FillPath(brush, path);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e); if (Width < 3 || Height < 3) return;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using (var path = UiDrawing.Round(new Rectangle(0, 0, Width - 1, Height - 1), Radius))
        using (var pen = new Pen(BorderColor)) e.Graphics.DrawPath(pen, path);
    }
}

internal sealed class TextScaleSelector : Control
{
    readonly ComboBox source;
    public bool Dark;
    internal ContextMenuStrip ActiveMenu;
    public TextScaleSelector(ComboBox source)
    {
        this.source = source;
        Font = EmbeddedUiFont.Create(12f);
        ForeColor = Color.FromArgb(34, 34, 36);
        AccessibleName = "Text size";
        AccessibleRole = AccessibleRole.ComboBox;
        Cursor = Cursors.Hand;
        TabStop = true;
        SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        source.SelectedIndexChanged += delegate { Invalidate(); };
    }
    protected override void OnClick(EventArgs e) { base.OnClick(e); OpenOptions(); }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space || e.KeyCode == Keys.Down)
        { OpenOptions(); e.Handled = e.SuppressKeyPress = true; }
        base.OnKeyDown(e);
    }
    void OpenOptions()
    {
        if (!Enabled || !source.Enabled) return;
        if (ActiveMenu != null && ActiveMenu.Visible) return;
        var menu = new UiDropDownMenu(Dark) { Font = Font };
        ActiveMenu = menu;
        menu.Closed += delegate { if (!IsDisposed && IsHandleCreated) BeginInvoke((MethodInvoker)delegate {
            menu.Dispose(); if (ReferenceEquals(ActiveMenu, menu)) ActiveMenu = null;
        }); };
        for (int i = 0; i < source.Items.Count; ++i)
        {
            int index = i;
            var item = new ToolStripMenuItem(source.GetItemText(source.Items[i])) { Checked = i == source.SelectedIndex,
                AutoSize = false, Size = new Size(Math.Max(100, Width - 2), 32), Padding = new Padding(8, 0, 0, 0), ForeColor = Dark ? Color.FromArgb(232, 234, 237) : UiDrawing.Ink };
            item.Click += delegate { source.SelectedIndex = index; };
            menu.Items.Add(item);
        }
        menu.Padding = new Padding(1);
        menu.Size = new Size(Width, source.Items.Count * 32 + menu.Padding.Vertical);
        menu.Show(this, new Point(0, Height + 2));
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(Parent == null ? Color.White : Parent.BackColor);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using (var shape = UiDrawing.Round(new Rectangle(1, 1, Width - 3, Height - 3), 8))
        using (var fill = new SolidBrush(Dark ? UiDrawing.DarkControl : Color.White))
        using (var border = new Pen(Dark ? UiDrawing.DarkBorder : Color.FromArgb(225, 225, 225)))
        { e.Graphics.FillPath(fill, shape); e.Graphics.DrawPath(border, shape); }
        TextRenderer.DrawText(e.Graphics, source.Text, Font,
            new Rectangle(12, 0, Math.Max(20, Width - 36), Height),
            Enabled ? (Dark ? Color.FromArgb(232, 234, 237) : Color.FromArgb(34, 34, 36)) : (Dark ? UiDrawing.DarkDisabled : Color.FromArgb(156, 163, 175)),
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
        SvgIconRenderer.Draw(e.Graphics, "chevron-down", new Rectangle(Width - 24, (Height - 12) / 2, 12, 12), Enabled ? (Dark ? (Color?)Color.FromArgb(232, 234, 237) : null) : (Dark ? UiDrawing.DarkDisabled : UiDrawing.Disabled), 1.8f);
        if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(e.Graphics, new Rectangle(3, 3, Width - 6, Height - 6));
    }
}

internal sealed class UiDropDownMenu : ContextMenuStrip
{
    public UiDropDownMenu() : this(false) { }
    public UiDropDownMenu(bool dark) : this(dark ? UiDrawing.DarkHover : Color.FromArgb(239, 243, 246), dark) { }
    public UiDropDownMenu(Color highlight) : this(highlight, false) { }
    public UiDropDownMenu(Color highlight, bool dark)
    {
        Renderer = new UiMenuRenderer(highlight, dark);
        AutoSize = false;
        ShowImageMargin = ShowCheckMargin = false;
        BackColor = dark ? UiDrawing.DarkControl : Color.White;
        Padding = new Padding(1);
        DropShadowEnabled = false;
    }
    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        if (Width < 2 || Height < 2) return;
        using (var path = UiDrawing.Round(new Rectangle(0, 0, Width, Height), 8))
        {
            var old = Region;
            Region = new Region(path);
            if (old != null) old.Dispose();
        }
    }
}

internal sealed class UiFontDropDown : ToolStripDropDown
{
    public UiFontDropDown(bool dark = false)
    {
        AutoSize = false;
        AutoClose = false;
        Padding = Padding.Empty;
        BackColor = dark ? UiDrawing.DarkControl : Color.White;
        DropShadowEnabled = false;
    }
    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        if (Width < 2 || Height < 2) return;
        using (var path = UiDrawing.Round(new Rectangle(0, 0, Width, Height), 8))
        {
            var previous = Region;
            Region = new Region(path);
            if (previous != null) previous.Dispose();
        }
    }
}

internal sealed class UiFontListBox : ListBox
{
    int hoveredIndex = -1;
    internal int HoveredIndex { get { return hoveredIndex; } }
    public UiFontListBox()
    {
        // Owner-drawn list rows otherwise erase the whole native ListBox before
        // repainting, which appears as a white flash while moving the pointer.
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
        UpdateStyles();
    }
    internal void TrackPointer(Point clientPoint)
    {
        int next = ClientRectangle.Contains(clientPoint) &&
            !(Items.Count > ClientSize.Height / Math.Max(1, ItemHeight) &&
              clientPoint.X >= ClientSize.Width - SystemInformation.VerticalScrollBarWidth)
            ? IndexFromPoint(clientPoint) : -1;
        SetHoveredIndex(next);
    }
    internal void SetHoveredIndex(int next)
    {
        if (next < 0 || next >= Items.Count) next = -1;
        if (next == hoveredIndex) return;
        int previous = hoveredIndex;
        hoveredIndex = next;
        Rectangle dirty = Rectangle.Empty;
        if (previous >= 0) dirty = GetItemRectangle(previous);
        if (hoveredIndex >= 0)
            dirty = dirty.IsEmpty ? GetItemRectangle(hoveredIndex) : Rectangle.Union(dirty, GetItemRectangle(hoveredIndex));
        if (!dirty.IsEmpty)
        {
            // Repaint the old and new rows in one native paint pass. Two
            // separate invalidations can expose a white frame between rows.
            Invalidate(dirty, false);
            Update();
        }
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        TrackPointer(e.Location);
        base.OnMouseMove(e);
    }
    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        // A non-activating ToolStrip popup can emit a transient MouseLeave
        // while the pointer is still over the native list. Verify the actual
        // screen position before clearing the hover row.
        if (!IsDisposed && IsHandleCreated) BeginInvoke((MethodInvoker)delegate {
            if (!IsDisposed) TrackPointer(PointToClient(Control.MousePosition));
        });
    }
    protected override void WndProc(ref Message m)
    {
        // The native LISTBOX erases its background in a separate frame before
        // WM_DRAWITEM. Suppress that frame so the hovered row never flashes white.
        if (m.Msg == 0x0014) { m.Result = (IntPtr)1; return; } // WM_ERASEBKGND
        base.WndProc(ref m);
    }
}

internal class PaletteLabel : Label
{
    protected override void OnPaint(PaintEventArgs e)
    {
        // These labels keep their themed text color when export disables the parent card.
        var bounds = Rectangle.FromLTRB(Padding.Left, Padding.Top,
            ClientSize.Width - Padding.Right, ClientSize.Height - Padding.Bottom);
        if (bounds.Width <= 0 || bounds.Height <= 0) return;

        const TextFormatFlags flags = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix |
            TextFormatFlags.PreserveGraphicsClipping;
        int height = TextRenderer.MeasureText(e.Graphics, Text, Font,
            new Size(bounds.Width, int.MaxValue), flags).Height;
        bounds.Y += Math.Max(0, (bounds.Height - height) / 2);
        bounds.Height = Math.Min(bounds.Height, height);
        TextRenderer.DrawText(e.Graphics, Text, Font, bounds, ForeColor, flags);
    }
}

internal sealed class RoundedInfoNote : PaletteLabel
{
    public int Radius = 8;
    public RoundedInfoNote()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
    }
    protected override void OnPaintBackground(PaintEventArgs e)
    {
        e.Graphics.Clear(Parent == null ? Color.Transparent : Parent.BackColor);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using (var fill = new SolidBrush(BackColor))
        using (var shape = UiDrawing.Round(new Rectangle(0, 0, Width - 1, Height - 1), Radius))
            e.Graphics.FillPath(fill, shape);
    }
}

internal sealed class UiMenuRenderer : ToolStripProfessionalRenderer
{
    readonly Color highlight;
    readonly bool dark;
    public UiMenuRenderer(Color highlight, bool dark) { this.highlight = highlight; this.dark = dark; }
    protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
    {
        var item = e.Item as ToolStripMenuItem;
        if (item == null || !item.Selected) return;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using (var fill = new SolidBrush(highlight))
        using (var shape = UiDrawing.Round(new Rectangle(0, 0, e.Item.Width, e.Item.Height), 4))
            e.Graphics.FillPath(fill, shape);
    }
    protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
    {
        e.Graphics.Clear(dark ? UiDrawing.DarkControl : Color.White);
    }
    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        if (e.Item is ToolStripMenuItem)
        {
            // ToolStrip's default text rectangle is aligned toward the top of
            // the fixed-height row. Give the label the entire row to center in.
            var bounds = new Rectangle(8, 2, Math.Max(1, e.Item.Width - 16), e.Item.Height);
            TextRenderer.DrawText(e.Graphics, e.Text, e.TextFont, bounds, dark ? Color.FromArgb(232, 234, 237) : UiDrawing.Ink,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            return;
        }
        base.OnRenderItemText(e);
    }
    protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using (var pen = new Pen(dark ? UiDrawing.DarkBorder : UiDrawing.Border))
        using (var path = UiDrawing.Round(new Rectangle(0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1), 8))
            e.Graphics.DrawPath(pen, path);
    }
    protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e) { }
}

internal class ActionButton : Button
{
    public enum ButtonKind { Primary, Secondary, Tertiary }
    public ButtonKind Kind = ButtonKind.Secondary;
    public int Radius = 8;
    public int IconSize = 24;
    public Color BorderColor = Color.FromArgb(225, 225, 225);
    bool hovered, pressed;
    public ActionButton() { FlatStyle = FlatStyle.Flat; FlatAppearance.BorderSize = 0; Cursor = Cursors.Hand; DoubleBuffered = true; }
    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hovered = true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hovered = pressed = false; Invalidate(); }
    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (e.Button == MouseButtons.Left) { pressed = true; Invalidate(); } }
    protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); pressed = false; Invalidate(); }
    protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); pressed = false; Invalidate(); }
    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(Parent == null ? BackColor : Parent.BackColor);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        bool active = Enabled;
        bool darkSurface = Parent != null && Parent.BackColor.GetBrightness() < .35f;
        Color fill = !active ? (darkSurface ? UiDrawing.DarkDisabledFill : UiDrawing.DisabledFill) : Kind == ButtonKind.Primary
            ? (pressed ? UiDrawing.BluePressed : hovered ? UiDrawing.BlueHover : UiDrawing.Blue)
            : Kind == ButtonKind.Tertiary
                ? (darkSurface ? pressed ? UiDrawing.DarkPressed : hovered ? UiDrawing.DarkHover : BackColor : pressed ? UiDrawing.TertiaryPressed : hovered ? UiDrawing.TertiaryHover : UiDrawing.Tertiary)
                : darkSurface ? pressed ? UiDrawing.DarkPressed : hovered ? UiDrawing.DarkHover : BackColor : Color.White;
        Color outline = Kind == ButtonKind.Secondary ? (darkSurface ? !active ? UiDrawing.DarkDisabledBorder : pressed ? UiDrawing.DarkText : hovered ? UiDrawing.DarkIcon : BorderColor : pressed ? UiDrawing.Ink : hovered ? UiDrawing.Muted : BorderColor) : fill;
        Color ink = !active ? (darkSurface ? UiDrawing.DarkDisabled : UiDrawing.Disabled) : Kind == ButtonKind.Primary ? Color.White : darkSurface ? ForeColor :
            Kind == ButtonKind.Secondary ? (hovered && !pressed ? UiDrawing.Ink : UiDrawing.Muted) : UiDrawing.Ink;
        using (var path = UiDrawing.Round(new Rectangle(1, 1, Width - 3, Height - 3), Radius))
        using (var brush = new SolidBrush(outline))
        {
            e.Graphics.FillPath(brush, path);
            if (Kind == ButtonKind.Secondary)
                using (var inner = UiDrawing.Round(new Rectangle(2, 2, Width - 5, Height - 5), Math.Max(2, Radius - 1)))
                using (var innerBrush = new SolidBrush(fill)) e.Graphics.FillPath(innerBrush, inner);
        }
        var area = new Rectangle(2, 0, Width - 4, Height);
        if (Image != null)
        {
            int s = Math.Min(Height - 4, IconSize);
            int x = Text.Length == 0 ? (Width - s) / 2 : Math.Max(8, (Width - s - TextRenderer.MeasureText(Text, Font, Size.Empty, TextFormatFlags.NoPadding).Width - 8) / 2);
            if (!(Kind == ButtonKind.Tertiary && SvgIconRenderer.Draw(e.Graphics, "folder-input-output",
                new Rectangle(x, (Height - s) / 2, s, s), darkSurface ? (Color?)UiDrawing.DarkIcon : null, 1.35f)))
                e.Graphics.DrawImage(Image, new Rectangle(x, (Height - s) / 2, s, s));
            if (Text.Length > 0) area = new Rectangle(x + s + 8, 0, Math.Max(1, Width - x - s - 12), Height);
        }
        TextRenderer.DrawText(e.Graphics, Text, Font, area, ink, (Image == null ? TextFormatFlags.HorizontalCenter : TextFormatFlags.Left) | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(e.Graphics, new Rectangle(6, 6, Width - 12, Height - 12));
    }
}

internal sealed class ClearFieldButton : Button
{
    public ClearFieldButton() { FlatStyle = FlatStyle.Flat; FlatAppearance.BorderSize = 0; Cursor = Cursors.Hand; SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true); }
    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(Parent == null ? Color.White : Parent.BackColor);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        SvgIconRenderer.Draw(e.Graphics, "close", new Rectangle((Width - 12) / 2, (Height - 12) / 2, 12, 12), Enabled ? (Color?)null : UiDrawing.Disabled);
        if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(e.Graphics, ClientRectangle);
    }
}

internal sealed class InformationGlyph : Control
{
    public bool Muted;
    public InformationGlyph() { SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true); TabStop = false; }
    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        int diameter = Math.Min(Width, Height);
        SvgIconRenderer.Draw(e.Graphics, "Information-emblem", new Rectangle(0, 0, diameter, diameter),
            Muted ? (Color?)(UiDrawing.IsDark(this) ? UiDrawing.DarkDisabled : UiDrawing.Disabled) : UiDrawing.Blue);
    }
}


internal sealed class SpinnerArrow : Button
{
    readonly bool up;
    public SpinnerArrow(bool upArrow)
    {
        up = upArrow; Text = "";
        FlatStyle = FlatStyle.Flat; FlatAppearance.BorderSize = 0;
        Cursor = Cursors.Hand; TabStop = true;
        SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }
    internal static void DrawChevron(Graphics graphics, Rectangle bounds, bool up, Color color)
    {
        int size = Math.Min(12, Math.Min(bounds.Width, bounds.Height));
        var rect = new Rectangle(bounds.Left + (bounds.Width - size) / 2, bounds.Top + (bounds.Height - size) / 2, size, size);
        SvgIconRenderer.Draw(graphics, up ? "chevron-up" : "chevron-down", rect, color, 1.8f);
    }
    protected override void OnPaintBackground(PaintEventArgs e)
    {
        if (UiDrawing.IsDark(this)) e.Graphics.Clear(Parent == null ? BackColor : Parent.BackColor);
        else base.OnPaintBackground(e);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(Parent == null ? BackColor : Parent.BackColor);
        bool dark = UiDrawing.IsDark(this);
        DrawChevron(e.Graphics, ClientRectangle, up, Enabled ? (dark ? Color.FromArgb(232, 234, 237) : Color.FromArgb(34, 34, 36)) : (dark ? UiDrawing.DarkDisabled : Color.FromArgb(156, 163, 175)));
        if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(e.Graphics, new Rectangle(1, 1, Width - 2, Height - 2));
    }
}

internal sealed class PreviewTimeline : Control
{
    public int Minimum = 0, Maximum = 100000;
    int position;
    public int Value
    {
        get { return position; }
        set { position = Math.Max(Minimum, Math.Min(Maximum, value)); Invalidate(); }
    }
    public event EventHandler Scroll;
    public PreviewTimeline()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        Cursor = Cursors.Hand; TabStop = true; AccessibleName = "Preview timeline";
    }
    public int ValueAt(int x)
    {
        double fraction = Math.Max(0, Math.Min(1, (x - 8.0) / Math.Max(1, Width - 16)));
        return (int)Math.Round(Minimum + fraction * (Maximum - Minimum));
    }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        int step = e.Control ? 10000 : 1000;
        if (e.KeyCode == Keys.Left || e.KeyCode == Keys.Right)
        {
            Value += e.KeyCode == Keys.Left ? -step : step;
            if (Scroll != null) Scroll(this, EventArgs.Empty);
            e.Handled = e.SuppressKeyPress = true;
        }
        else if (e.KeyCode == Keys.Home || e.KeyCode == Keys.End)
        {
            Value = e.KeyCode == Keys.Home ? Minimum : Maximum;
            if (Scroll != null) Scroll(this, EventArgs.Empty);
            e.Handled = e.SuppressKeyPress = true;
        }
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(Parent == null ? BackColor : Parent.BackColor);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        int center = Height / 2, start = 8, end = Math.Max(start + 1, Width - 8);
        int thumb = start + (int)Math.Round((end - start) * (Value - Minimum) / (double)Math.Max(1, Maximum - Minimum));
        bool dark = UiDrawing.IsDark(this);
        using (var background = UiDrawing.Round(new Rectangle(start, center - 4, end - start, 8), 4))
        using (var gray = new SolidBrush(dark ? UiDrawing.DarkBorder : Color.FromArgb(209, 213, 219))) e.Graphics.FillPath(gray, background);
        if (thumb > start)
            using (var blue = UiDrawing.Round(new Rectangle(start, center - 4, thumb - start, 8), 4))
            using (var brush = new SolidBrush(Color.FromArgb(8, 122, 255))) e.Graphics.FillPath(brush, blue);
        using (var brush = new SolidBrush(dark ? Color.FromArgb(232, 234, 237) : Color.White))
        using (var border = new Pen(dark ? Color.FromArgb(232, 234, 237) : Color.FromArgb(225, 225, 225)))
        { e.Graphics.FillEllipse(brush, thumb - 8, center - 8, 15, 15); e.Graphics.DrawEllipse(border, thumb - 8, center - 8, 15, 15); }
    }
}

internal sealed class TransportButton : Button
{
    public bool Backward;
    bool pressed;
    public TransportButton(bool backward)
    {
        Backward = backward; Cursor = Cursors.Hand; FlatStyle = FlatStyle.Flat; FlatAppearance.BorderSize = 0;
        SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }
    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (e.Button == MouseButtons.Left) { pressed = true; Invalidate(); } }
    protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); pressed = false; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); pressed = false; Invalidate(); }
    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(Parent == null ? BackColor : Parent.BackColor);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        int size = Math.Min(36, Math.Min(Width, Height));
        bool dark = UiDrawing.IsDark(this);
        SvgIconRenderer.Draw(e.Graphics, Backward ? "turn-backward" : "turn-forward",
            new Rectangle((Width - size) / 2, (Height - size) / 2, size, size),
            !Enabled ? (Color?)(dark ? UiDrawing.DarkDisabled : UiDrawing.Disabled) : pressed ? (Color?)Color.FromArgb(94, 94, 98) : (dark ? (Color?)Color.FromArgb(232, 234, 237) : null));
    }
}

internal sealed class PlaybackButton : Button
{
    public bool Playing;
    bool hovered, pressed;
    public PlaybackButton()
    {
        Cursor = Cursors.Hand; FlatStyle = FlatStyle.Flat; FlatAppearance.BorderSize = 0;
        SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }
    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hovered = true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hovered = pressed = false; Invalidate(); }
    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (e.Button == MouseButtons.Left) { pressed = true; Invalidate(); } }
    protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); pressed = false; Invalidate(); }
    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(Parent == null ? BackColor : Parent.BackColor);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        int diameter = Math.Min(Width, Height) - 2, x = (Width - diameter) / 2, y = (Height - diameter) / 2;
        bool dark = UiDrawing.IsDark(this);
        using (var fill = new SolidBrush(dark ? !Enabled ? UiDrawing.DarkDisabledFill : pressed ? UiDrawing.DarkPressed : hovered ? UiDrawing.DarkHover : UiDrawing.DarkControl : Color.White))
        using (var border = new Pen(dark ? UiDrawing.DarkBorder : Color.FromArgb(225, 225, 225)))
        { e.Graphics.FillEllipse(fill, x, y, diameter, diameter); e.Graphics.DrawEllipse(border, x, y, diameter, diameter); }
        int iconSize = Math.Min(36, Math.Min(Width, Height) - 8);
        SvgIconRenderer.Draw(e.Graphics, Playing ? "pause" : "play",
            new Rectangle((Width - iconSize) / 2 + (Playing ? 0 : 3), (Height - iconSize) / 2, iconSize, iconSize),
            Enabled ? (Color?)UiDrawing.Blue : UiDrawing.Disabled);
    }
}

internal sealed class PreviewSeparator : Control
{
    public PreviewSeparator() { SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true); TabStop = false; }
    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(Parent == null ? BackColor : Parent.BackColor);
        using (var brush = new SolidBrush(UiDrawing.IsDark(this) ? UiDrawing.DarkBorder : Color.FromArgb(225, 225, 225))) e.Graphics.FillRectangle(brush, 0, 0, Width, Height);
    }
}

internal sealed class PreviewLoopButton : CheckBox
{
    bool hovered, pressed;
    public PreviewLoopButton()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Cursor = Cursors.Hand; TabStop = true;
    }
    protected override void OnEnabledChanged(EventArgs e)
    {
        base.OnEnabledChanged(e);
        Cursor = Enabled ? Cursors.Hand : Cursors.Default;
        Invalidate();
    }
    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hovered = true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hovered = pressed = false; Invalidate(); }
    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (e.Button == MouseButtons.Left) { pressed = true; Invalidate(); } }
    protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); pressed = false; Invalidate(); }
    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(Parent == null ? BackColor : Parent.BackColor);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        bool dark = UiDrawing.IsDark(this);
        using (var path = UiDrawing.Round(new Rectangle(1, 1, Width - 3, Height - 3), Math.Max(4, Height / 2 - 2)))
        using (var fill = new SolidBrush(dark ? !Enabled ? UiDrawing.DarkDisabledFill : pressed ? UiDrawing.DarkPressed : hovered ? UiDrawing.DarkHover : UiDrawing.DarkControl : Color.White))
        using (var border = new Pen(dark ? UiDrawing.DarkBorder : Color.FromArgb(225, 225, 225)))
        { e.Graphics.FillPath(fill, path); e.Graphics.DrawPath(border, path); }
        int x = 18, y = Height / 2 - 12;
        Color disabled = dark ? UiDrawing.DarkDisabled : Color.FromArgb(225, 225, 225);
        bool loopOn = Enabled && Checked;
        SvgIconRenderer.Draw(e.Graphics, "loop", new Rectangle(x, y, 24, 24), loopOn ? (dark ? (Color?)Color.FromArgb(232, 234, 237) : null) : disabled);
        TextRenderer.DrawText(e.Graphics, Text, Font, new Rectangle(52, 0, Math.Max(1, Width - 60), Height), loopOn ? ForeColor : disabled, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(e.Graphics, new Rectangle(6, 6, Width - 12, Height - 12));
    }
}

internal sealed class ModeButton : RadioButton
{
    public Color Accent = Color.FromArgb(8, 122, 255), SelectedColor = Color.FromArgb(230, 243, 255), BorderColor = Color.FromArgb(225, 225, 225);
    public ModeButton() { SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true); Cursor = Cursors.Hand; }
    bool hovered, pressed;
    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hovered = true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hovered = pressed = false; Invalidate(); }
    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (e.Button == MouseButtons.Left) { pressed = true; Invalidate(); } }
    protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); pressed = false; Invalidate(); }
    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(Parent.BackColor); e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        // Paint both states from the identical outer silhouette. A centered
        // DrawPath stroke extends half a pixel outside the fill and makes the
        // unchecked button appear slightly larger when selection changes.
        bool dark = UiDrawing.IsDark(this);
        Color selectedFill = dark && Enabled ? pressed ? Color.FromArgb(56, 89, 120) : hovered ? Color.FromArgb(47, 79, 110) : SelectedColor : SelectedColor;
        using (var outer = UiDrawing.Round(new Rectangle(1, 1, Width - 3, Height - 3), 20))
        using (var fill = new SolidBrush(Checked ? selectedFill : BorderColor))
        {
            e.Graphics.FillPath(fill, outer);
            if (!Checked)
                using (var inner = UiDrawing.Round(new Rectangle(2, 2, Width - 5, Height - 5), 19))
                using (var background = new SolidBrush(hovered && Enabled ? (dark ? pressed ? UiDrawing.DarkPressed : UiDrawing.DarkHover : Color.FromArgb(247, 251, 255)) : BackColor))
                    e.Graphics.FillPath(background, inner);
        }
        int s = 20, x = 16, y = (Height - s) / 2;
        using (var pen = new Pen(Checked ? Accent : (UiDrawing.IsDark(this) ? Color.FromArgb(232, 234, 237) : UiDrawing.Ink), 1f)) e.Graphics.DrawEllipse(pen, x, y, s - 1, s - 1);
        if (Checked)
        {
            using (var pen = new Pen(Accent, 1f)) e.Graphics.DrawEllipse(pen, x + 5, y + 5, s - 11, s - 11);
            using (var b = new SolidBrush(Accent)) e.Graphics.FillEllipse(b, x + 5, y + 5, s - 10, s - 10);
        }
        TextRenderer.DrawText(e.Graphics, Text, Font, new Rectangle(x + s + 8, 0, Width - x - s - 20, Height), ForeColor, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(e.Graphics, new Rectangle(5, 5, Width - 10, Height - 10));
    }
}

internal sealed class InstagramCheckBox : CheckBox
{
    public Color Accent = Color.FromArgb(8, 122, 255);
    public InstagramCheckBox()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Cursor = Cursors.Hand; AccessibleName = "Keep output under 100 MB for Instagram";
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(Parent == null ? BackColor : Parent.BackColor);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        int size = 32;
        bool dark = UiDrawing.IsDark(this);
        using (var p = UiDrawing.Round(new Rectangle(1, 1, size - 3, size - 3), Math.Max(4, size / 8)))
        using (var b = new SolidBrush(Checked ? Accent : (dark ? UiDrawing.DarkControl : Color.White)))
        using (var pen = new Pen(Checked ? Accent : (dark ? UiDrawing.DarkBorder : Color.FromArgb(225, 225, 225)), 2))
        { e.Graphics.FillPath(b, p); e.Graphics.DrawPath(pen, p); }
        if (Checked) SvgIconRenderer.Draw(e.Graphics, "check", new Rectangle(size / 8, size / 8, size * 3 / 4, size * 3 / 4), dark ? UiDrawing.DarkText : Color.White);
        TextRenderer.DrawText(e.Graphics, Text, Font, new Rectangle(48, 0, Math.Max(0, Width - size - 16), Math.Min(Height, 20)), Enabled ? ForeColor : Color.FromArgb(156, 163, 175), TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(e.Graphics, new Rectangle(size + 8, 0, Math.Max(0, Width - size - 8), size));
    }
}

internal sealed class SelectorField : Control, IMessageFilter
{
    [DllImport("user32.dll")] static extern bool IsChild(IntPtr parent, IntPtr child);
    public ComboBox Source;
    public string DisabledDisplayText;
    public Color DisabledBorderColor = Color.FromArgb(209, 213, 219);
    internal ContextMenuStrip ActiveMenu;
    internal ToolStripDropDown ActiveFontPopup;
    internal TextBox FontSearch;
    internal ListBox FontList;
    bool searchingFont;
    bool trackingFontClicks;
    bool clickingFontSuggestion;
    public Color BorderColor = Color.FromArgb(225, 225, 225);
    public SelectorField(ComboBox source)
    {
        Source = source; SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        TabStop = true; Cursor = Cursors.Hand;
        if (source.DropDownStyle == ComboBoxStyle.DropDown)
        {
            FontSearch = new TextBox { BorderStyle = BorderStyle.None, Font = Font, Text = source.Text, AccessibleName = "Search installed fonts" };
            Controls.Add(FontSearch);
            FontSearch.Enter += delegate { BeginFontSearch(); };
            FontSearch.Click += delegate { BeginFontSearch(); };
            FontSearch.Leave += delegate {
                if (!IsDisposed && IsHandleCreated) BeginInvoke((MethodInvoker)delegate {
                    if (ActiveFontPopup != null && ActiveFontPopup.Visible && !FontSearch.Focused &&
                        !ActiveFontPopup.ContainsFocus && !clickingFontSuggestion &&
                        !ActiveFontPopup.Bounds.Contains(Control.MousePosition)) ActiveFontPopup.Close();
                });
            };
            FontSearch.TextChanged += delegate {
                if (updatingFontText) return;
                searchingFont = true;
                if (ActiveFontPopup == null || !ActiveFontPopup.Visible) OpenFontMenu();
                else RefreshFontList();
            };
            FontSearch.KeyDown += delegate(object sender, KeyEventArgs e) {
                if (e.KeyCode == Keys.Down && FontList != null && FontList.Items.Count > 0) { FontList.Focus(); e.Handled = true; }
                if (e.KeyCode == Keys.Enter) { ChooseFont(); e.Handled = e.SuppressKeyPress = true; }
                if (e.KeyCode == Keys.Escape) { if (ActiveFontPopup != null) ActiveFontPopup.Close(); e.Handled = true; }
            };
            source.SelectedIndexChanged += delegate { SyncFontText(); Invalidate(); };
        }
        else source.SelectedIndexChanged += delegate { Invalidate(); };
        Click += delegate { OpenMenu(); };
        KeyDown += delegate(object sender, KeyEventArgs e) { if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space || e.KeyCode == Keys.Down) { OpenMenu(); e.Handled = true; } };
    }
    bool updatingFontText;
    public bool PreFilterMessage(ref Message message)
    {
        if (!trackingFontClicks || ActiveFontPopup == null || !ActiveFontPopup.Visible) return false;
        int id = message.Msg;
        if (id == 0x0200 && FontList is UiFontListBox) // WM_MOUSEMOVE
        {
            var list = (UiFontListBox)FontList;
            list.TrackPointer(list.PointToClient(Control.MousePosition));
            return false;
        }
        if (id == 0x0202 || id == 0x0205 || id == 0x0208) { clickingFontSuggestion = false; return false; }
        if (id != 0x0201 && id != 0x0204 && id != 0x0207 && id != 0x00A1 && id != 0x00A4) return false;
        IntPtr target = message.HWnd;
        bool inSelector = IsHandleCreated && (target == Handle || IsChild(Handle, target));
        bool inPopup = ActiveFontPopup.IsHandleCreated &&
            (target == ActiveFontPopup.Handle || IsChild(ActiveFontPopup.Handle, target));
        if (inPopup) clickingFontSuggestion = true;
        if (!inSelector && !inPopup) ActiveFontPopup.Close();
        return false; // Still deliver the original click to its target.
    }
    void StopTrackingFontClicks()
    {
        if (!trackingFontClicks) return;
        Application.RemoveMessageFilter(this);
        trackingFontClicks = false;
        clickingFontSuggestion = false;
    }
    void BeginFontSearch()
    {
        if (!Enabled || !Source.Enabled || searchingFont) return;
        searchingFont = true;
        updatingFontText = true;
        FontSearch.Clear();
        updatingFontText = false;
        OpenFontMenu();
    }
    protected override void OnFontChanged(EventArgs e)
    {
        base.OnFontChanged(e);
        if (FontSearch == null) return;
        FontSearch.Font = Font;
        LayoutFontSearch();
        Invalidate();
    }
    void SyncFontText()
    {
        if (FontSearch == null) return;
        updatingFontText = true; FontSearch.Text = Source.Text; updatingFontText = false;
    }
    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        LayoutFontSearch();
    }
    void LayoutFontSearch()
    {
        if (FontSearch != null) FontSearch.SetBounds(12, Math.Max(2, (Height - FontSearch.PreferredHeight) / 2), Math.Max(20, Width - 36), FontSearch.PreferredHeight);
    }
    protected override void OnEnabledChanged(EventArgs e)
    {
        base.OnEnabledChanged(e);
        if (!Enabled && ActiveFontPopup != null && ActiveFontPopup.Visible) ActiveFontPopup.Close();
        SyncSourceState();
    }
    internal void SyncSourceState()
    {
        bool interactive = Enabled && Source.Enabled;
        if (!interactive && ActiveFontPopup != null && ActiveFontPopup.Visible) ActiveFontPopup.Close();
        if (FontSearch != null)
        {
            // The same native TextBox paints the selected font in all modes.
            // ReadOnly changes behavior without changing glyph metrics.
            FontSearch.Visible = Enabled;
            FontSearch.ReadOnly = !interactive;
            FontSearch.TabStop = interactive;
            bool dark = UiDrawing.IsDark(this);
            FontSearch.BackColor = interactive ? (dark ? UiDrawing.DarkControl : Color.White) : (dark ? UiDrawing.DarkDisabledFill : Color.FromArgb(233, 237, 242));
            FontSearch.ForeColor = interactive ? ForeColor : (dark ? UiDrawing.DarkDisabled : Color.FromArgb(156, 163, 175));
            string displayText = !interactive && DisabledDisplayText != null ? DisabledDisplayText : Source.Text;
            if (FontSearch.Text != displayText)
            {
                updatingFontText = true;
                FontSearch.Text = displayText;
                updatingFontText = false;
            }
        }
        Invalidate();
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            StopTrackingFontClicks();
            if (ActiveFontPopup != null && !ActiveFontPopup.IsDisposed) ActiveFontPopup.Dispose();
        }
        base.Dispose(disposing);
    }
    void OpenMenu()
    {
        if (!Enabled || !Source.Enabled) return;
        if (Source.DropDownStyle == ComboBoxStyle.DropDown) { BeginFontSearch(); FontSearch.Focus(); return; }
        bool dark = UiDrawing.IsDark(this);
        var menu = new UiDropDownMenu(dark ? UiDrawing.DarkHover : Color.FromArgb(233, 237, 242), dark) { Font = Font };
        ActiveMenu = menu;
        // Closed fires while WinForms is still processing the clicked item.
        // Disposing here makes ToolStripDropDown.OnItemClicked access a disposed handle.
        menu.Closed += delegate {
            if (!IsDisposed && IsHandleCreated)
                BeginInvoke((MethodInvoker)delegate { menu.Dispose(); if (ReferenceEquals(ActiveMenu, menu)) ActiveMenu = null; });
        };
        for (int i = 0; i < Source.Items.Count; ++i)
        {
            int index = i;
            var item = new ToolStripMenuItem(Source.GetItemText(Source.Items[i])) { Checked = i == Source.SelectedIndex,
                AutoSize = false, Size = new Size(Math.Max(70, Width - 2), 28), Padding = new Padding(8, 0, 0, 0), ForeColor = dark ? Color.FromArgb(232, 234, 237) : UiDrawing.Ink };
            item.Click += delegate { Source.SelectedIndex = index; Invalidate(); };
            menu.Items.Add(item);
        }
        menu.Padding = new Padding(1);
        menu.Size = new Size(Width, Source.Items.Count * 28 + menu.Padding.Vertical);
        menu.Show(this, new Point(0, Height + 2));
    }
    void OpenFontMenu()
    {
        if (ActiveFontPopup != null && ActiveFontPopup.Visible) { FontSearch.Focus(); return; }
        // Eight 28px rows with 8px padding and a 1px border, as in the font menu component.
        int width = Math.Max(Width, 324), height = 242;
        bool dark = UiDrawing.IsDark(this);
        var panel = new Panel { Size = new Size(width, height), BackColor = dark ? UiDrawing.DarkControl : Color.White };
        var list = new UiFontListBox { Font = Font, IntegralHeight = false, AccessibleName = "Installed fonts", DrawMode = DrawMode.OwnerDrawFixed, ItemHeight = 28, BorderStyle = BorderStyle.None };
        list.DrawItem += delegate(object sender, DrawItemEventArgs e) {
            if (e.Index < 0) return;
            bool highlighted = e.Index == list.HoveredIndex || (list.Focused && (e.State & DrawItemState.Selected) != 0);
            using (var white = new SolidBrush(dark ? UiDrawing.DarkControl : Color.White)) e.Graphics.FillRectangle(white, e.Bounds);
            if (highlighted)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (var fill = new SolidBrush(dark ? UiDrawing.DarkHover : Color.FromArgb(239, 243, 246)))
                using (var shape = UiDrawing.Round(new Rectangle(e.Bounds.X, e.Bounds.Y, e.Bounds.Width, e.Bounds.Height), 4))
                    e.Graphics.FillPath(fill, shape);
            }
            TextRenderer.DrawText(e.Graphics, Source.GetItemText(list.Items[e.Index]), Font,
                new Rectangle(e.Bounds.X + 8, e.Bounds.Y + 2, e.Bounds.Width - 12, e.Bounds.Height), dark ? Color.FromArgb(232, 234, 237) : UiDrawing.Ink,
                TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        };
        list.SetBounds(8, 9, width - 16, height - 18);
        panel.Controls.Add(list);
        panel.Paint += delegate(object sender, PaintEventArgs e) {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var edge = new Pen(dark ? UiDrawing.DarkBorder : UiDrawing.Border))
            using (var shape = UiDrawing.Round(new Rectangle(0, 0, width - 1, height - 1), 8))
                e.Graphics.DrawPath(edge, shape);
        };
        var popup = new UiFontDropDown(dark) { Size = panel.Size };
        popup.Items.Add(new ToolStripControlHost(panel) { AutoSize = false, Margin = Padding.Empty, Padding = Padding.Empty, Size = panel.Size });
        ActiveFontPopup = popup; FontList = list;
        Form ownerForm = FindForm();
        EventHandler ownerDeactivated = delegate {
            if (!popup.Visible || clickingFontSuggestion) return;
            // Activating the suggestion window also deactivates the main form.
            // Only cancel when focus has actually moved outside both windows.
            if (!IsDisposed && IsHandleCreated) BeginInvoke((MethodInvoker)delegate {
                if (popup.Visible && !FontSearch.Focused && !popup.ContainsFocus &&
                    !clickingFontSuggestion) popup.Close();
            });
        };
        if (ownerForm != null) ownerForm.Deactivate += ownerDeactivated;
        list.MouseUp += delegate(object sender, MouseEventArgs e) {
            if (e.Button != MouseButtons.Left || !popup.Visible) return;
            // A scrollbar click must scroll, rather than select the highlighted font.
            if (list.Items.Count > list.ClientSize.Height / list.ItemHeight &&
                e.X >= list.ClientSize.Width - SystemInformation.VerticalScrollBarWidth) return;
            int index = list.IndexFromPoint(e.Location);
            if (index < 0) return;
            list.SelectedIndex = index;
            ChooseFont();
        };
        list.KeyDown += delegate(object sender, KeyEventArgs e) {
            if (e.KeyCode == Keys.Enter) { ChooseFont(); e.Handled = e.SuppressKeyPress = true; }
            if (e.KeyCode == Keys.Escape) { popup.Close(); e.Handled = true; }
        };
        popup.Closed += delegate {
            if (ownerForm != null) ownerForm.Deactivate -= ownerDeactivated;
            StopTrackingFontClicks();
            if (ReferenceEquals(ActiveFontPopup, popup))
            {
                ActiveFontPopup = null; FontList = null; searchingFont = false; SyncFontText();
            }
            if (!IsDisposed && IsHandleCreated)
                BeginInvoke((MethodInvoker)delegate { popup.Dispose(); });
            else popup.Dispose();
        };
        RefreshFontList(); popup.Show(this, new Point(0, Height + 2)); FontSearch.Focus();
        Application.AddMessageFilter(this);
        trackingFontClicks = true;
    }
    void RefreshFontList()
    {
        if (FontList == null || FontList.IsDisposed) return;
        object selected = FontList.SelectedItem ?? Source.SelectedItem;
        FontList.BeginUpdate(); FontList.Items.Clear();
        string query = FontSearch.Text.Trim();
        foreach (object entry in Source.Items)
            if (Source.GetItemText(entry).IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0) FontList.Items.Add(entry);
        if (FontList.Items.Count > 0) FontList.SelectedItem = FontList.Items.Contains(selected) ? selected : FontList.Items[0];
        FontList.EndUpdate();
    }
    void ChooseFont()
    {
        if (FontList == null || FontList.SelectedItem == null) return;
        Source.SelectedItem = FontList.SelectedItem;
        SyncFontText(); Invalidate(); ActiveFontPopup.Close();
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        bool interactive = Enabled && Source.Enabled;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        bool dark = UiDrawing.IsDark(this);
        using (var p = UiDrawing.Round(new Rectangle(1, 1, Width - 3, Height - 3), 8))
        using (var b = new SolidBrush(interactive ? (dark ? UiDrawing.DarkControl : Color.White) : (dark ? UiDrawing.DarkDisabledFill : Color.FromArgb(233, 237, 242))))
        using (var pen = new Pen(interactive ? (dark ? UiDrawing.DarkBorder : BorderColor) : (dark ? UiDrawing.DarkDisabledBorder : DisabledBorderColor)))
        { e.Graphics.FillPath(b, p); e.Graphics.DrawPath(pen, p); }
        if (FontSearch == null || !FontSearch.Visible)
        {
            // FontSearch renders the enabled value as a native borderless
            // TextBox.  Reuse its exact bounds for the disabled paint path so
            // switching modes changes color only, not the text baseline.
            Rectangle textBounds = FontSearch == null
                ? new Rectangle(12, 0, Math.Max(0, Width - 36), Height)
                : FontSearch.Bounds;
            string displayText = !interactive && DisabledDisplayText != null ? DisabledDisplayText : Source.Text;
            TextRenderer.DrawText(e.Graphics, displayText, Font, textBounds,
                interactive ? ForeColor : (dark ? UiDrawing.DarkDisabled : Color.FromArgb(156, 163, 175)),
                TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        }
        SvgIconRenderer.Draw(e.Graphics, "chevron-down", new Rectangle(Width - 24, (Height - 12) / 2, 12, 12), interactive ? (dark ? (Color?)Color.FromArgb(232, 234, 237) : null) : (dark ? UiDrawing.DarkDisabled : UiDrawing.Disabled), 1.8f);
        if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(e.Graphics, new Rectangle(3, 3, Width - 6, Height - 6));
    }
}

internal sealed class ColorGlyph : Control
{
    internal bool Muted;
    public ColorGlyph() { SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true); TabStop = false; }
    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        int s = Math.Min(32, Math.Min(Width, Height));
        bool darkDisabled = Muted && UiDrawing.IsDark(this);
        SvgIconRenderer.Draw(e.Graphics, "text-color-white", new Rectangle(0, (Height - s) / 2, s, s),
            Enabled && !Muted ? (Color?)null : darkDisabled ? UiDrawing.DarkDisabled : UiDrawing.Disabled, 1f, darkDisabled);
    }
}

internal sealed class DisabledField : Control
{
    public string DisplayText = "";
    public bool ShowSpinner;
    public Rectangle TextBounds, SpinnerUpBounds, SpinnerDownBounds;
    public Image OverlayIcon;
    public Rectangle IconBounds;
    public DisabledField() { SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true); TabStop = false; }
    protected override void OnPaintBackground(PaintEventArgs e)
    {
        // This overlay occupies the complete field surface.  Clear its four
        // outer corners with the card color before painting the rounded
        // disabled fill, otherwise Control's default square background hides
        // the 8px radius.
        Color backdrop = Parent != null && Parent.Parent != null
            ? Parent.Parent.BackColor
            : Parent == null ? SystemColors.Control : Parent.BackColor;
        e.Graphics.Clear(backdrop);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        bool dark = UiDrawing.IsDark(this);
        using (var p = UiDrawing.Round(new Rectangle(0, 0, Width - 1, Height - 1), 8))
        using (var b = new SolidBrush(dark ? UiDrawing.DarkDisabledFill : Color.FromArgb(233, 237, 242)))
        using (var pen = new Pen(dark ? UiDrawing.DarkDisabledBorder : Color.FromArgb(209, 213, 219)))
        { e.Graphics.FillPath(b, p); e.Graphics.DrawPath(pen, p); }
        var textArea = TextBounds.IsEmpty ? new Rectangle(12, 0, Width - 24, Height) : TextBounds;
        TextRenderer.DrawText(e.Graphics, DisplayText, Font, textArea, dark ? UiDrawing.DarkDisabled : Color.FromArgb(156, 163, 175), TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        if (OverlayIcon != null && !IconBounds.IsEmpty)
        {
            SvgIconRenderer.Draw(e.Graphics, "clock-cover-settings", IconBounds, dark ? UiDrawing.DarkDisabled : UiDrawing.Disabled);
        }
        if (ShowSpinner)
        {
            var arrowColor = dark ? UiDrawing.DarkDisabled : Color.FromArgb(156, 163, 175);
            SpinnerArrow.DrawChevron(e.Graphics, SpinnerUpBounds, true, arrowColor);
            SpinnerArrow.DrawChevron(e.Graphics, SpinnerDownBounds, false, arrowColor);
        }
    }
}

internal sealed class RequiredFieldLabel : Label
{
    Color markColor = Color.FromArgb(255, 98, 56);
    public Color MarkColor { get { return markColor; } set { markColor = value; Invalidate(); } }
    public RequiredFieldLabel()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
        AutoSize = false;
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaintBackground(e);
        string label = Text ?? "";
        bool required = label.EndsWith("*", StringComparison.Ordinal);
        if (required) label = label.Substring(0, label.Length - 1).TrimEnd();
        e.Graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        using (var format = (StringFormat)StringFormat.GenericTypographic.Clone())
        using (var ink = new SolidBrush(ForeColor))
        using (var mark = new SolidBrush(markColor))
        {
            format.FormatFlags |= StringFormatFlags.NoWrap | StringFormatFlags.MeasureTrailingSpaces;
            format.LineAlignment = StringAlignment.Center;
            e.Graphics.DrawString(label, Font, ink, new RectangleF(0, 0, Width, Height), format);
            if (!required) return;
            float offset = e.Graphics.MeasureString(label + " ", Font, PointF.Empty, format).Width;
            e.Graphics.DrawString("*", Font, mark, new RectangleF(offset, 0, Math.Max(0, Width - offset), Height), format);
        }
    }
}

internal sealed class CompactSingleLineLabel : Label
{
    public CompactSingleLineLabel()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        AutoSize = false;
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        OnPaintBackground(e);
        e.Graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        using (var format = (StringFormat)StringFormat.GenericTypographic.Clone())
        using (var brush = new SolidBrush(ForeColor))
        {
            format.FormatFlags |= StringFormatFlags.NoWrap;
            format.LineAlignment = StringAlignment.Center;
            SizeF measured = e.Graphics.MeasureString(Text ?? "", Font, PointF.Empty, format);
            float scaleX = measured.Width > 0 ? Math.Min(1F, Width / measured.Width) : 1F;
            var state = e.Graphics.Save();
            e.Graphics.ScaleTransform(scaleX, 1F);
            e.Graphics.DrawString(Text ?? "", Font, brush,
                new RectangleF(0, 0, Width / scaleX, Height), format);
            e.Graphics.Restore(state);
        }
    }
}

internal sealed class ExportCloseButton : Control
{
    public ExportCloseButton()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Selectable, true);
        TabStop = true; Cursor = Cursors.Hand; AccessibleName = "Close"; AccessibleRole = AccessibleRole.PushButton;
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(Parent.BackColor);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        SvgIconRenderer.Draw(e.Graphics, "close", new Rectangle((Width - 16) / 2, (Height - 16) / 2, 16, 16), ForeColor);
        if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(e.Graphics, ClientRectangle);
    }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) { OnClick(EventArgs.Empty); e.Handled = e.SuppressKeyPress = true; }
        base.OnKeyDown(e);
    }
}

internal sealed class ExportActionButton : Button
{
    bool hovered, pressed;
    public ExportActionButton()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        Cursor = Cursors.Hand;
    }
    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hovered = true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hovered = pressed = false; Invalidate(); }
    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (e.Button == MouseButtons.Left) { pressed = true; Invalidate(); } }
    protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); pressed = false; Invalidate(); }
    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(Parent.BackColor);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using (var shape = UiDrawing.Round(new Rectangle(1, 1, Width - 3, Height - 3), 8))
        using (var fill = new SolidBrush(Color.White))
        using (var outline = new Pen(pressed ? UiDrawing.Ink : hovered ? UiDrawing.Muted : UiDrawing.Border, 1))
        { e.Graphics.FillPath(fill, shape); e.Graphics.DrawPath(outline, shape); }
        TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle,
            Enabled ? pressed ? UiDrawing.Ink : ForeColor : UiDrawing.Disabled,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
        if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(e.Graphics, new Rectangle(4, 4, Width - 8, Height - 8));
    }
}

internal sealed class ExportProgressTrack : Control
{
    int percentage, frame;
    public int Percentage { get { return percentage; } set { percentage = Math.Max(0, Math.Min(100, value)); Invalidate(); } }
    public bool Indeterminate { get; set; }
    public void Advance() { frame = (frame + 6) % Math.Max(1, Width + 90); Invalidate(); }
    public ExportProgressTrack() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true); }
    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(Parent.BackColor);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var track = new Rectangle(0, (Height - 8) / 2, Width, 8);
        using (var shape = UiDrawing.Round(track, 4))
        using (var fill = new SolidBrush(Color.FromArgb(209, 213, 219))) e.Graphics.FillPath(fill, shape);
        int fillWidth = Indeterminate ? Math.Min(84, Width) : (int)Math.Round(Width * percentage / 100d);
        if (fillWidth <= 0) return;
        e.Graphics.SetClip(track);
        var blue = new Rectangle(Indeterminate ? frame - 84 : 0, track.Top, fillWidth, track.Height);
        using (var shape = UiDrawing.Round(blue, 4))
        using (var fill = new SolidBrush(Color.FromArgb(8, 122, 255))) e.Graphics.FillPath(fill, shape);
        e.Graphics.ResetClip();
    }
}

internal sealed class ExportDialog : Form
{
    readonly Label heading = new Label(), message = new Label(), destination = new Label();
    readonly ExportActionButton action = new ExportActionButton();
    readonly ExportCloseButton closeButton = new ExportCloseButton();
    readonly ExportProgressTrack progressTrack = new ExportProgressTrack();
    readonly Panel titleBar = new Panel();
    readonly ProgressBar bar;
    readonly Timer timer = new Timer { Interval = 100 };
    readonly Func<string> getStatus;
    readonly Action cancel;
    bool allowClose;
    const int CsDropShadow = 0x00020000;
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
    protected override CreateParams CreateParams
    {
        get { var parameters = base.CreateParams; parameters.ClassStyle |= CsDropShadow; return parameters; }
    }
    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        int rounded = 2;
        DwmSetWindowAttribute(Handle, 33, ref rounded, sizeof(int));
    }
    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        if (Width <= 0 || Height <= 0) return;
        using (var shape = UiDrawing.Round(new Rectangle(0, 0, Width, Height), 8))
        {
            Region old = Region;
            Region = new Region(shape);
            if (old != null) old.Dispose();
        }
    }
    public ExportDialog(Form owner, ProgressBar progress, Func<string> status, string path, Action cancelAction, bool dark, bool done)
    {
        getStatus = status; cancel = cancelAction; bar = progress;
        Text = done ? "Done" : "Outputting"; ShowInTaskbar = false; FormBorderStyle = FormBorderStyle.None;
        MaximizeBox = MinimizeBox = false; StartPosition = FormStartPosition.CenterParent;
        AutoScaleMode = AutoScaleMode.None; ClientSize = new Size(467, 252);
        BackColor = dark ? Color.FromArgb(34, 34, 36) : Color.FromArgb(249, 252, 255);
        ForeColor = dark ? Color.White : Color.FromArgb(34, 34, 36); Font = EmbeddedUiFont.Create(10.5f);
        titleBar.BackColor = dark ? Color.FromArgb(48, 48, 52) : Color.FromArgb(230, 243, 255);
        titleBar.SetBounds(0, 0, 467, 40); titleBar.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        heading.Text = Text; heading.BackColor = titleBar.BackColor; heading.ForeColor = ForeColor;
        heading.SetBounds(16, 6, 395, 28); heading.Font = EmbeddedUiFont.Create(12); heading.TextAlign = ContentAlignment.MiddleLeft;
        closeButton.SetBounds(431, 10, 20, 20); closeButton.ForeColor = ForeColor;
        closeButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        closeButton.Click += delegate { Close(); };
        titleBar.Controls.AddRange(new Control[] { heading, closeButton });
        // Roboto descenders (g, p, y) extend below a 16px WinForms Label even
        // though the Figma line-height is 16px. Use a 24px paint box while
        // preserving the original visual baselines.
        message.Text = done ? "Your file is ready." : "Preparing..."; message.SetBounds(24, 80, 419, 24); message.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        message.TextAlign = ContentAlignment.MiddleLeft;
        destination.Text = (done ? "Done - " : "Saving to - ") + path; destination.SetBounds(24, done ? 104 : 120, 419, done ? 48 : 24); destination.Anchor = message.Anchor;
        destination.TextAlign = done ? ContentAlignment.TopLeft : ContentAlignment.MiddleLeft;
        destination.ForeColor = dark ? Color.LightGray : Color.FromArgb(126, 126, 126); destination.AutoEllipsis = true;
        var tips = new ToolTip(); tips.SetToolTip(destination, path); destination.DoubleClick += delegate { Clipboard.SetText(path); };
        action.Text = done ? "OK" : "Cancel"; action.SetBounds(done ? 368 : 344, 196, done ? 75 : 99, 40); action.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
        action.Font = EmbeddedUiFont.Create(10.5f); action.ForeColor = done ? UiDrawing.Ink : UiDrawing.Muted;
        action.Click += delegate { if (done) Close(); else RequestCancel(); };
        Controls.AddRange(new Control[] { titleBar, message, destination, action });
        Point drag = Point.Empty;
        MouseEventHandler startDrag = delegate(object sender, MouseEventArgs e) { if (e.Button == MouseButtons.Left) drag = ((Control)sender).PointToScreen(e.Location); };
        MouseEventHandler moveDrag = delegate(object sender, MouseEventArgs e) { if (e.Button == MouseButtons.Left) { Point now = ((Control)sender).PointToScreen(e.Location); Location = new Point(Left + now.X - drag.X, Top + now.Y - drag.Y); drag = now; } };
        titleBar.MouseDown += startDrag; titleBar.MouseMove += moveDrag; heading.MouseDown += startDrag; heading.MouseMove += moveDrag;
        if (!done)
        {
            progressTrack.SetBounds(24, 104, 419, 16); progressTrack.Anchor = message.Anchor;
            Controls.Add(progressTrack);
            timer.Tick += delegate {
                message.Text = getStatus();
                progressTrack.Indeterminate = bar.Style == ProgressBarStyle.Marquee;
                progressTrack.Percentage = bar.Value;
                if (progressTrack.Indeterminate) progressTrack.Advance();
            };
            timer.Start();
        }
        FormClosing += delegate(object sender, FormClosingEventArgs e) { if (!done && !allowClose) { e.Cancel = true; RequestCancel(); } };
        FormClosed += delegate { timer.Dispose(); tips.Dispose(); };
        AcceptButton = action;
    }
    void RequestCancel() { action.Enabled = false; message.Text = "Cancelling..."; cancel(); }
    public void Finish() { allowClose = true; if (bar != null && bar.Parent == this) Controls.Remove(bar); Close(); Dispose(); }
}
