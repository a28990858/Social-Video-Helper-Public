using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

public sealed class ThemeToggle : Control
{
    bool dark;
    public bool Dark { get { return dark; } set { dark = value; Invalidate(); } }
    public event EventHandler ThemeChanged;
    public ThemeToggle() { DoubleBuffered = true; Cursor = Cursors.Hand; TabStop = true; SetStyle(ControlStyles.Selectable, true); AccessibleName = "Switch between light and dark mode"; AccessibleDescription = "Sun is light mode; moon is dark mode. Click to change the selected mode."; AccessibleRole = AccessibleRole.CheckButton; }
    protected override void OnClick(EventArgs e) { dark = !dark; Invalidate(); if (ThemeChanged != null) ThemeChanged(this, EventArgs.Empty); base.OnClick(e); }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) { OnClick(EventArgs.Empty); e.Handled = e.SuppressKeyPress = true; }
        base.OnKeyDown(e);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(Parent == null ? Color.White : Parent.BackColor);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        e.Graphics.ScaleTransform(Width / 140f, Height / 48f);
        using (var border = UiDrawing.Round(new Rectangle(1, 1, 137, 45), 8))
        using (var fill = new SolidBrush(dark ? UiDrawing.DarkControl : Color.White))
        using (var pen = new Pen(dark ? UiDrawing.DarkBorder : Color.FromArgb(225, 225, 225), 1))
        { e.Graphics.FillPath(fill, border); e.Graphics.DrawPath(pen, border); }
        Rectangle selected = dark ? new Rectangle(5, 5, 65, 38) : new Rectangle(70, 5, 65, 38);
        using (var shape = UiDrawing.Round(selected, 4))
        using (var selectedFill = new SolidBrush(dark ? Color.FromArgb(35, 65, 95) : Color.FromArgb(230, 243, 255))) e.Graphics.FillPath(selectedFill, shape);
        SvgIconRenderer.Draw(e.Graphics, "dark", new Rectangle(21, 8, 32, 32), dark ? (Color?)UiDrawing.Blue : null);
        SvgIconRenderer.Draw(e.Graphics, "light", new Rectangle(86, 8, 32, 32), dark ? (Color?)UiDrawing.DarkIcon : UiDrawing.Blue);
        if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(e.Graphics, new Rectangle(3, 3, 134, 42));
    }
}

public sealed partial class SocialVideoCoverHelperApp : Form
{
    const int DwmwaCaptionColor = 35;
    const int DwmwaTextColor = 36, DwmwaUseImmersiveDarkMode = 20;
    static readonly Color CaptionColor = Color.FromArgb(0xE6, 0xF3, 0xFF);

    [DllImport("dwmapi.dll", PreserveSig = true)]
    static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int valueSize);

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        ApplyCaptionTheme();
    }

    void ApplyCaptionTheme()
    {
        if (!IsHandleCreated) return;
        // Windows 11 draws the native caption; COLORREF is BGR, not RGB.
        int useDark = dark ? 1 : 0;
        DwmSetWindowAttribute(Handle, DwmwaUseImmersiveDarkMode, ref useDark, sizeof(int));
        int color = ColorTranslator.ToWin32(dark ? Bg : CaptionColor);
        // Older Windows versions return an unsupported-attribute HRESULT.
        DwmSetWindowAttribute(Handle, DwmwaCaptionColor, ref color, sizeof(int));
        int textColor = dark ? ColorTranslator.ToWin32(UiDrawing.DarkText) : -1;
        DwmSetWindowAttribute(Handle, DwmwaTextColor, ref textColor, sizeof(int));
    }

    const int CaptionSideMargin = 60;
    TextBox input = Box(), output = Box(), coverTime = Box(), hold = Box(), caption = Box(), fontSize = Box();
    ComboBox color = Combo(), position = Combo(), fontChoice = Combo(), textScale = Combo(); bool filteringFonts;
    ThemeToggle darkToggle = new ThemeToggle(); TextScaleSelector textScaleUi; readonly Panel preferenceSeparator = new Panel(); RadioButton coverVideoMode = new ModeButton(), imageMode = new ModeButton(), compressMode = new ModeButton(); CheckBox igLimit = new InstagramCheckBox();
    Button create = new ActionButton(), cancel = new ActionButton(); ProgressBar progress = new ProgressBar(); Label status = new Label(), estimate = new Label(), title = new HeaderTitleLabel(), eyebrow = new Label(), modePrompt, modeDescription;
    Label inputLabel, outputLabel, timeLabel, holdLabel, secondsLabel, colorLabel, positionLabel, sizeLabel, fontLabel;
    Panel header = new Panel(), main = new Panel(), sourceCard, coverCard, textCard, styleCard;
    readonly List<Panel> cards = new List<Panel>(); readonly List<FontEntry> installedFonts = new List<FontEntry>(); readonly Dictionary<Control, Font> baseFonts = new Dictionary<Control, Font>(); bool dark, working, cancelRequested; volatile int pendingProgress; Process activeProcess; string toolDir, captionFile; int videoWidth = 1080;
    Color Bg { get { return dark ? Color.FromArgb(24, 24, 28) : Color.FromArgb(247, 251, 255); } }
    Color Card { get { return dark ? Color.FromArgb(34, 34, 36) : Color.White; } }
    Color Ink { get { return dark ? UiDrawing.DarkText : Color.FromArgb(34, 34, 36); } }
    Color Muted { get { return dark ? Color.FromArgb(174, 185, 205) : Color.FromArgb(126, 126, 126); } }
    readonly Color Accent = Color.FromArgb(8, 122, 255), Danger = Color.FromArgb(255, 98, 56);
    float UiScale { get { return textScale.SelectedIndex == 2 ? 1.20F : textScale.SelectedIndex == 1 ? 1.10F : 1F; } }
    int Sc(int value) { return (int)Math.Round(value * UiScale); }

    [STAThread] public static void Main() { Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false); Application.Run(new SocialVideoCoverHelperApp()); }
    static TextBox Box() { return new TextBox { BorderStyle = BorderStyle.FixedSingle, Font = EmbeddedUiFont.Create(10F), Height = 30 }; }
    static ComboBox Combo() { return new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, Font = EmbeddedUiFont.Create(10F) }; }

    public SocialVideoCoverHelperApp()
    {
        Text = "Social Video Helper"; AutoScaleMode = AutoScaleMode.None; Size = new Size(1440, 900); MinimumSize = new Size(1180, 850); StartPosition = FormStartPosition.CenterScreen;
        header.Dock = DockStyle.Top; header.Height = 104; main.Dock = DockStyle.Fill; main.AutoScroll = true; Controls.Add(main); Controls.Add(header);
        eyebrow.Text = "SOCIAL COVER"; eyebrow.Font = EmbeddedUiFont.Create(10F, FontStyle.Bold); eyebrow.AutoSize = true; eyebrow.Left = 32; eyebrow.Top = 20;
        title.Text = "Prepare your social video"; title.Font = EmbeddedUiFont.Create(22F, FontStyle.Bold); title.AutoSize = true; title.Left = 30; title.Top = 42;
        darkToggle.Width = 122; darkToggle.Height = 54; darkToggle.Top = 25; darkToggle.Anchor = AnchorStyles.Top | AnchorStyles.Right; darkToggle.ThemeChanged += delegate { dark = darkToggle.Dark; ApplyTheme(); };
        textScale.Items.AddRange(new object[] { "Text 100%", "Text 110%", "Text 120%" }); textScale.SelectedIndex = 0; textScale.Width = 112; textScale.Top = 40; textScale.SelectedIndexChanged += delegate { ApplyTextScale(); };
        textScaleUi = new TextScaleSelector(textScale);
        textScale.Visible = false;
        preferenceSeparator.BackColor = Color.FromArgb(225, 225, 225);
        header.Controls.Add(eyebrow); header.Controls.Add(title); header.Controls.Add(textScale); header.Controls.Add(textScaleUi); header.Controls.Add(preferenceSeparator); header.Controls.Add(darkToggle);
        sourceCard = NewCard(); sourceCard.AllowDrop = true; sourceCard.DragEnter += VideoDragEnter; sourceCard.DragDrop += VideoDragDrop; inputLabel = AddFile(sourceCard, "Input video *", input, 20, true); input.AllowDrop = true; input.DragEnter += VideoDragEnter; input.DragDrop += VideoDragDrop; outputLabel = AddFile(sourceCard, "Save output as *", output, 82, false);
        input.TextChanged += delegate { if (File.Exists(input.Text)) SuggestOutput(); ValidateFields(); QueuePreview(); };
        output.TextChanged += delegate { ValidateFields(); };
        modePrompt = Small("Choose what to create", 20, 142); sourceCard.Controls.Add(modePrompt);
        coverVideoMode.Text = "Cover + video"; imageMode.Text = "Extract cover image"; compressMode.Text = "Compress video only";
        RadioButton[] modes = { coverVideoMode, imageMode, compressMode }; for (int i = 0; i < modes.Length; i++) { modes[i].AutoSize = false; modes[i].Width = TextRenderer.MeasureText(modes[i].Text, EmbeddedUiFont.Create(9.5F, FontStyle.Bold)).Width + 30; modes[i].Height = 28; modes[i].Font = EmbeddedUiFont.Create(9.5F, FontStyle.Bold); modes[i].Top = 164; modes[i].CheckedChanged += delegate(object sender, EventArgs e) { if (((RadioButton)sender).Checked) UpdateMode(); }; sourceCard.Controls.Add(modes[i]); } coverVideoMode.Checked = true;
        modeDescription = Small("Cover + video: opening frame + optional title", 20, 188); modeDescription.AutoSize = false; modeDescription.Height = 30; sourceCard.Controls.Add(modeDescription);
        coverCard = NewCard(); coverCard.Controls.Add(Heading("Cover settings", 20, 16)); timeLabel = AddField(coverCard, "Cover time *", coverTime, 54); coverTime.Text = "00:00:00.0"; holdLabel = AddField(coverCard, "Cover duration *", hold, 108); hold.Text = "0.1"; secondsLabel = new CompactSingleLineLabel { Text = "seconds", Left = 390, Top = 113, Tag = "muted" }; coverCard.Controls.Add(secondsLabel);
        coverTime.TextChanged += delegate { ValidateFields(); QueueCoverSeek(); }; hold.TextChanged += delegate { ValidateFields(); };
        textCard = NewCard(); textCard.Controls.Add(Heading("Cover text", 20, 16)); textCard.Controls.Add(new Label { Text = "Optional — leave blank for a clean still", Left = 20, Top = 43, AutoSize = true, Tag = "muted" }); caption.Left = 20; caption.Top = 70; textCard.Controls.Add(caption);
        styleCard = NewCard(); styleCard.Controls.Add(Heading("Text style", 20, 16)); colorLabel = Small("Color", 20, 51); colorLabel.AutoSize = false; styleCard.Controls.Add(colorLabel); color.Items.AddRange(new object[] { "White", "Black" }); color.SelectedIndex = 0; color.Left = 20; color.Top = 72; styleCard.Controls.Add(color);
        positionLabel = Small("Position", 145, 51); positionLabel.AutoSize = false; styleCard.Controls.Add(positionLabel); position.Items.AddRange(new object[] { "Top", "Center", "Bottom" }); position.SelectedIndex = 0; position.Left = 145; position.Top = 72; styleCard.Controls.Add(position);
        sizeLabel = Small("Size", 270, 51); sizeLabel.AutoSize = false; styleCard.Controls.Add(sizeLabel); fontSize.Text = "72"; fontSize.Left = 270; fontSize.Top = 72; fontSize.Width = 80; styleCard.Controls.Add(fontSize);
        fontLabel = Small("Font", 20, 112); fontLabel.AutoSize = false; styleCard.Controls.Add(fontLabel);
        fontChoice.Left = 20; fontChoice.Top = 132; fontChoice.Height = 30; fontChoice.DropDownWidth = 420; fontChoice.DropDownStyle = ComboBoxStyle.DropDown; fontChoice.FlatStyle = FlatStyle.Standard; fontChoice.Text = "Search or choose an installed font"; fontChoice.ForeColor = Color.FromArgb(92, 104, 124); fontChoice.GotFocus += delegate { if (fontChoice.Text.StartsWith("Search or choose")) { filteringFonts = true; fontChoice.Text = ""; fontChoice.ForeColor = Color.FromArgb(34, 34, 36); filteringFonts = false; } }; fontChoice.LostFocus += delegate { if (fontChoice.Text.Length == 0) { filteringFonts = true; fontChoice.Text = "Search or choose an installed font"; fontChoice.ForeColor = Color.FromArgb(92, 104, 124); filteringFonts = false; } }; fontChoice.TextUpdate += delegate { if (!filteringFonts) { FilterFonts(fontChoice.Text, true); fontChoice.DroppedDown = true; } }; styleCard.Controls.Add(fontChoice); LoadInstalledFonts();
        igLimit.Text = "Keep output under 100 MB for Instagram"; igLimit.AutoSize = true; igLimit.Font = EmbeddedUiFont.Create(10F, FontStyle.Bold); igLimit.CheckedChanged += delegate { UpdateEstimate(); };
        create.Text = "Create video"; create.FlatStyle = FlatStyle.Flat; create.FlatAppearance.BorderSize = 0; create.Font = EmbeddedUiFont.Create(10F, FontStyle.Bold); create.Width = 178; create.Height = 40; create.Click += CreateClick;
        cancel.Text = "Cancel"; cancel.FlatStyle = FlatStyle.Flat; cancel.FlatAppearance.BorderSize = 1; cancel.Font = EmbeddedUiFont.Create(10F, FontStyle.Bold); cancel.Width = 86; cancel.Height = 40; cancel.Visible = false; cancel.Click += CancelClick;
        progress.Height = 10; progress.Visible = false;
        main.Controls.Add(igLimit); main.Controls.Add(estimate); main.Controls.Add(create); main.Controls.Add(cancel); main.Controls.Add(progress); main.Controls.Add(status);
        InitializePreview(); InitializeRedesign();
        NormalizeUiFonts(this); CaptureFonts(this); SetButtonCursors(this); Resize += delegate { LayoutUi(); }; ApplyTheme(); UpdateMode();
    }

    Panel NewCard() { var p = new Surface { BackColor = Card }; cards.Add(p); main.Controls.Add(p); return p; }
    Label Heading(string text, int left, int top) { return new Label { Text = text, Left = left, Top = top, AutoSize = true, Font = EmbeddedUiFont.Create(11F, FontStyle.Bold) }; }
    Label Small(string text, int left, int top) { return new Label { Text = text, Left = left, Top = top, AutoSize = true, Font = EmbeddedUiFont.Create(9F), Tag = "muted" }; }
    Label AddFile(Panel p, string text, TextBox box, int y, bool isInput)
    {
        var label = new RequiredFieldLabel { Text = text, Left = 20, Top = y + 4, Width = 155, Font = EmbeddedUiFont.Create(9F, FontStyle.Bold) }; p.Controls.Add(label);
        box.Left = 178; box.Top = y; p.Controls.Add(box);
        var browse = new ActionButton { Text = "Browse", Width = 98, Height = 31, Top = y - 1, FlatStyle = FlatStyle.Flat, ForeColor = Color.White, BackColor = Color.FromArgb(65, 82, 128) }; browse.FlatAppearance.BorderSize = 0; browse.Click += delegate { if (isInput) BrowseInput(); else BrowseOutput(); }; p.Controls.Add(browse); browse.Tag = "browse";
        return label;
    }
    Label AddField(Panel p, string text, TextBox box, int y)
    {
        var label = new RequiredFieldLabel { Text = text, Left = 20, Top = y + 4, Width = 155, Font = EmbeddedUiFont.Create(9F, FontStyle.Bold) }; p.Controls.Add(label); box.Left = 178; box.Top = y; box.Width = 190; p.Controls.Add(box); return label;
    }
    void LayoutUi() { LayoutResponsiveUi(); }
    void ApplyTheme()
    {
        ApplyCaptionTheme();
        BackColor = Bg; main.BackColor = Bg; header.BackColor = dark ? Color.FromArgb(27, 39, 63) : Color.White; eyebrow.ForeColor = Accent; title.ForeColor = Ink;
        darkToggle.Dark = dark;
        textScaleUi.Dark = dark;
        textScaleUi.Invalidate();
        foreach (Panel card in cards) { card.BackColor = Card; foreach (Control c in card.Controls) ThemeControl(c); }
        ThemeControl(igLimit); ThemeControl(estimate); ThemeControl(status); ThemeControl(textScale); create.BackColor = create.Enabled ? Accent : Color.FromArgb(130, 140, 160); create.ForeColor = dark ? UiDrawing.DarkText : Color.White; cancel.BackColor = Card; cancel.ForeColor = Ink; ApplyRedesignTheme(); LayoutUi();
    }
    void CaptureFonts(Control root)
    {
        if (!baseFonts.ContainsKey(root)) baseFonts.Add(root, root.Font);
        foreach (Control child in root.Controls) CaptureFonts(child);
    }
    void SetButtonCursors(Control root)
    {
        Button button = root as Button; if (button != null) button.Cursor = Cursors.Hand;
        RadioButton radio = root as RadioButton; if (radio != null) radio.Cursor = Cursors.Hand;
        foreach (Control child in root.Controls) SetButtonCursors(child);
    }
    void NormalizeUiFonts(Control root)
    {
        if (!(root is ThemeToggle) && root.Font.FontFamily.Name != "Roboto")
            root.Font = EmbeddedUiFont.Create(root.Font.SizeInPoints, root.Font.Style);
        foreach (Control child in root.Controls) NormalizeUiFonts(child);
    }
    void ApplyTextScale()
    {
        if (baseFonts.Count == 0) return;
        float factor = UiScale;
        foreach (KeyValuePair<Control, Font> item in baseFonts) if (!item.Key.IsDisposed) item.Key.Font = new Font(item.Value.FontFamily, item.Value.SizeInPoints * factor, item.Value.Style);
        MinimumSize = new Size(640, 520);
        // Changing text size also changes the scrollable content height.  A
        // retained negative AutoScrollPosition made the upper Input & Output
        // content appear clipped immediately after selecting 110% or 120%.
        main.AutoScrollPosition = Point.Empty;
        LayoutUi();
        main.AutoScrollPosition = Point.Empty;
    }
    void ThemeControl(Control c)
    {
        var label = c as Label; if (label != null) label.ForeColor = (label.Tag as string == "muted") ? Muted : Ink;
        var box = c as TextBox; if (box != null && box.BackColor != Color.FromArgb(255, 232, 234)) { box.BackColor = dark ? UiDrawing.DarkControl : Color.White; box.ForeColor = dark ? Ink : Color.FromArgb(34, 34, 36); }
        var check = c as CheckBox; if (check != null) check.ForeColor = Ink;
        var radio = c as RadioButton; if (radio != null) radio.ForeColor = Ink;
        var combo = c as ComboBox; if (combo != null) { combo.BackColor = dark ? UiDrawing.DarkControl : Color.White; if (!combo.Text.StartsWith("Search or choose")) combo.ForeColor = dark ? Ink : Color.FromArgb(34, 34, 36); }
        var button = c as Button; if (button != null && button.AccessibleName != null && button.AccessibleName.StartsWith("Help:")) { button.BackColor = Card; button.ForeColor = Ink; }
    }
    void SuggestOutput()
    {
        if (!File.Exists(input.Text)) return;
        string suffix = imageMode.Checked ? "_cover.png" : compressMode.Checked ? "_compressed.mp4" : "_with-cover.mp4";
        string folder = Path.GetDirectoryName(input.Text); string stem = Path.GetFileNameWithoutExtension(input.Text) + suffix; string candidate = Path.Combine(folder, stem); string ext = Path.GetExtension(stem); int serial = 1;
        while (File.Exists(candidate)) { candidate = Path.Combine(folder, Path.GetFileNameWithoutExtension(stem) + " (" + serial.ToString(CultureInfo.InvariantCulture) + ")" + ext); serial++; }
        output.Text = candidate;
    }
    void UpdateMode()
    {
        if (coverCard == null) return;
        bool cover = !compressMode.Checked, video = coverVideoMode.Checked;
        if (!redesignReady)
        {
            coverCard.Visible = cover; textCard.Visible = video; styleCard.Visible = video;
            holdLabel.Visible = video; hold.Visible = video; secondsLabel.Visible = video;
        }
        igLimit.Visible = video; estimate.Visible = video; igLimit.Enabled = video;
        outputLabel.Text = imageMode.Checked ? "Save image as *" : "Save video as *";
        create.Text = imageMode.Checked ? "Extract cover" : compressMode.Checked ? "Compress video" : "Create video";
        modeDescription.Text = coverVideoMode.Checked ? "Cover + video: Use the selected frame as the opening cover, with optional text." : imageMode.Checked ? "Extract cover image: Save one PNG image from the selected time." : "Compress video only: Create a smaller H.264 MP4, targeting about 92 MB. No file is saved if it cannot stay below 100 MB.";
        if (File.Exists(input.Text)) SuggestOutput(); UpdateEstimate(); ValidateFields(); ApplyRedesignMode(); LayoutUi();
    }
    void UpdateEstimate() { estimate.Text = "Targets 92 MB for Instagram"; }
    void BrowseInput() { using (var d = new OpenFileDialog { Filter = "Video files|*.mp4;*.mov;*.m4v;*.avi;*.webm|All files|*.*" }) if (d.ShowDialog() == DialogResult.OK) input.Text = d.FileName; }
    void VideoDragEnter(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            string[] files = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (files != null && files.Length > 0 && IsVideoFile(files[0])) { e.Effect = DragDropEffects.Copy; return; }
        }
        e.Effect = DragDropEffects.None;
    }
    void VideoDragDrop(object sender, DragEventArgs e)
    {
        string[] files = e.Data.GetData(DataFormats.FileDrop) as string[];
        if (files != null && files.Length > 0 && IsVideoFile(files[0])) input.Text = files[0];
    }
    static bool IsVideoFile(string path)
    {
        if (!File.Exists(path)) return false;
        string ext = Path.GetExtension(path).ToLowerInvariant();
        return ext == ".mp4" || ext == ".mov" || ext == ".m4v" || ext == ".avi" || ext == ".webm";
    }
    void BrowseOutput() { bool image = imageMode.Checked; using (var d = new SaveFileDialog { Filter = image ? "PNG image|*.png" : "MP4 video|*.mp4", DefaultExt = image ? "png" : "mp4", FileName = output.Text }) if (d.ShowDialog() == DialogResult.OK) output.Text = d.FileName; }
    void SetRequired(TextBox box, Label label, bool valid) { box.BackColor = dark ? UiDrawing.DarkControl : (valid || String.IsNullOrWhiteSpace(box.Text)) ? Color.White : Color.FromArgb(255, 232, 234); label.ForeColor = valid ? Ink : Danger; }
    bool ValidateFields()
    {
        string folder = String.IsNullOrWhiteSpace(output.Text) ? "" : Path.GetDirectoryName(output.Text);
        bool format = imageMode.Checked ? String.Equals(Path.GetExtension(output.Text), ".png", StringComparison.OrdinalIgnoreCase) : String.Equals(Path.GetExtension(output.Text), ".mp4", StringComparison.OrdinalIgnoreCase);
        bool a = File.Exists(input.Text), b = !String.IsNullOrWhiteSpace(output.Text) && Directory.Exists(folder) && format, c = compressMode.Checked || IsValidTime(coverTime.Text), d = !coverVideoMode.Checked || IsValidNumber(hold.Text);
        SetRequired(input, inputLabel, a); SetRequired(output, outputLabel, b); if (!compressMode.Checked) { SetRequired(coverTime, timeLabel, c); if (coverVideoMode.Checked) SetRequired(hold, holdLabel, d); }
        create.Enabled = !working && a && b && c && d;
        create.BackColor = create.Enabled ? Accent : Color.FromArgb(233, 237, 242);
        return create.Enabled;
    }
    static bool IsValidTime(string value) { try { double seconds = ParseTime(value); return !Double.IsNaN(seconds) && !Double.IsInfinity(seconds) && seconds >= 0; } catch { return false; } }
    static bool IsValidNumber(string value) { double n; return Double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out n) && n > 0; }
    void BeginWork()
    {
        preview.Pause(); previewCard.Enabled = false; coverSeekTimer.Stop();
        working = true; cancelRequested = false; pendingProgress = 0; progress.Value = 0; progress.Style = ProgressBarStyle.Marquee; progress.MarqueeAnimationSpeed = 28; progress.Visible = true; cancel.Visible = true; cancel.Enabled = true; cancel.Text = "Cancel"; cancel.ForeColor = Ink; cancel.BringToFront(); create.BringToFront();
        sourceCard.Enabled = false; coverCard.Enabled = false; textCard.Enabled = false; styleCard.Enabled = false; igLimit.Enabled = false; create.Enabled = false; darkToggle.Enabled = textScale.Enabled = textScaleUi.Enabled = false; cancel.Enabled = false;
        ApplyRedesignTheme();
        LayoutUi(); ShowExportProgress();
    }
    void EndWork()
    {
        previewCard.Enabled = true;
        CloseExportProgress(); activeProcess = null; working = false; progress.Visible = false; cancel.Visible = true; darkToggle.Enabled = textScale.Enabled = textScaleUi.Enabled = true;
        sourceCard.Enabled = true; coverCard.Enabled = true; textCard.Enabled = true; styleCard.Enabled = true; igLimit.Enabled = coverVideoMode.Checked; ApplyRedesignMode(); LayoutUi();
    }
    void Busy(string message) { status.Text = message; status.ForeColor = Ink; Application.DoEvents(); }
    void CancelClick(object sender, EventArgs e)
    {
        if (!working) { Close(); return; } cancelRequested = true; cancel.Enabled = false; status.Text = "Cancelling current export...";
        try { if (activeProcess != null && !activeProcess.HasExited) activeProcess.Kill(); } catch { }
    }

    void CreateClick(object sender, EventArgs e)
    {
        if (working) return;
        string temporaryOutput = null;
        try
        {
            if (!ValidateFields()) throw new Exception("Fill in every required field marked with *.");
            string destination = Path.GetFullPath(output.Text);
            bool replaceExisting = false;
            if (File.Exists(destination))
            {
                if (String.Equals(Path.GetFullPath(input.Text), destination, StringComparison.OrdinalIgnoreCase)) throw new Exception("The output must be a different file from the input video.");
                DialogResult replace = MessageBox.Show("An output file with this name already exists. Replace it?", "Confirm replacement", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                if (replace != DialogResult.Yes) return;
                replaceExisting = true;
            }
            if (imageMode.Checked && !String.Equals(Path.GetExtension(output.Text), ".png", StringComparison.OrdinalIgnoreCase)) throw new Exception("Choose a PNG filename for the cover image.");
            if (!imageMode.Checked && !String.Equals(Path.GetExtension(output.Text), ".mp4", StringComparison.OrdinalIgnoreCase)) throw new Exception("Choose an MP4 filename for the video.");
            int size = 58; if (!String.IsNullOrWhiteSpace(caption.Text) && !compressMode.Checked && (!Int32.TryParse(fontSize.Text, out size) || size < 12 || size > 300)) throw new Exception("Font size must be between 12 and 300.");
            BeginWork(); Busy("Preparing video engine..."); toolDir = null; toolDir = EnsureTools(); string probe = Path.Combine(toolDir, "ffprobe.exe"), ffmpeg = Path.Combine(toolDir, "ffmpeg.exe");
            double total = Double.Parse(Run(probe, "-v error -show_entries format=duration -of default=noprint_wrappers=1:nokey=1 " + Quote(input.Text)).Trim(), CultureInfo.InvariantCulture);
            int videoHeight; ProbeVideoDimensions(probe, out videoWidth, out videoHeight);
            temporaryOutput = ReserveTemporaryOutput(destination);
            if (imageMode.Checked)
            {
                double seconds = ParseTime(coverTime.Text); if (seconds < 0 || seconds >= total) throw new Exception("Check the cover time.");
                PrepareCaptionFile(videoWidth, size);
                Busy("Exporting cover image..."); ExportCoverImage(ffmpeg, seconds, temporaryOutput);
            }
            else
            {
                bool hasAudio = Run(probe, "-v error -select_streams a:0 -show_entries stream=index -of csv=p=0 " + Quote(input.Text)).Trim().Length > 0;
                if (compressMode.Checked)
                {
                    bool resize = CompressionScaleFilter(videoWidth, videoHeight).Length > 0;
                    Busy(resize ? "Resizing and compressing for Instagram..." : "Compressing for Instagram...");
                    CompressOnly(ffmpeg, hasAudio, total, temporaryOutput, videoWidth, videoHeight);
                }
                else
                {
                    double seconds = ParseTime(coverTime.Text), coverDuration = ParseNumber(hold.Text); if (seconds < 0 || coverDuration <= 0 || seconds >= total) throw new Exception("Check the cover time and cover duration.");
                    string scale = igLimit.Checked ? CompressionScaleFilter(videoWidth, videoHeight) : "";
                    int coverWidth = scale.StartsWith("scale=1080:", StringComparison.Ordinal) ? 1080 : scale.Length > 0 ? 1920 : videoWidth;
                    PrepareCaptionFile(coverWidth, size);
                    Busy(igLimit.Checked ? (scale.Length > 0 ? "Resizing, rendering, and compressing..." : "Rendering and compressing...") : "Rendering video...");
                    RenderCover(ffmpeg, BuildFilter(seconds, coverDuration, hasAudio, size, scale), hasAudio, total + coverDuration, temporaryOutput, igLimit.Checked);
                }
            }
            if (cancelRequested) throw new OperationCanceledException();
            if (replaceExisting && File.Exists(destination)) File.Replace(temporaryOutput, destination, null);
            else File.Move(temporaryOutput, destination);
            temporaryOutput = null;
            status.Text = "Done — " + destination;
            ShowExportDone();
        }
        catch (OperationCanceledException) { status.ForeColor = Muted; status.Text = "Cancelled — your original video was not changed."; }
        catch (Exception ex) { CloseExportProgress(); status.ForeColor = Danger; status.Text = "Export could not be completed."; MessageBox.Show(ex.Message, "Could not create file", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        finally
        {
            DeleteExportTemporaryFile(temporaryOutput);
            DeleteExportTemporaryFile(captionFile);
            captionFile = null;
            CleanupTools(toolDir);
            toolDir = null;
            EndWork();
            ValidateFields();
            if (status.ForeColor != Danger) status.ForeColor = Muted;
        }
    }

    static string ReserveTemporaryOutput(string destination)
    {
        // Keep the intermediate beside the destination for the final move or replace.
        string name = "social-video-helper.rendering." + Guid.NewGuid().ToString("N") + Path.GetExtension(destination);
        string path = Path.Combine(Path.GetDirectoryName(destination), name);
        using (FileStream reservation = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            return path;
    }

    static void DeleteExportTemporaryFile(string path)
    {
        if (String.IsNullOrEmpty(path)) return;
        try { File.Delete(path); }
        catch (IOException) { /* File in use or output folder unavailable. */ }
        catch (UnauthorizedAccessException) { /* Cleanup must not prevent resetting the export UI. */ }
    }

    void CompressOnly(string ffmpeg, bool audio, double duration, string target, int width, int height)
    {
        int kbps = Math.Max(350, (int)((92d * 1024d * 1024d * 8d / duration / 1000d) - (audio ? 128 : 0)));
        string scale = CompressionScaleFilter(width, height);
        string videoFilter = scale.Length > 0 ? " -vf " + Quote(scale) : "";
        string map = " -map 0:v:0" + (audio ? " -map 0:a?" : ""); string args = "-hide_banner -y -i " + Quote(input.Text) + map + videoFilter + " -c:v libx264 -preset medium -b:v " + kbps + "k -maxrate " + kbps + "k -bufsize " + (kbps * 2) + "k" + (audio ? " -c:a aac -b:a 128k" : "") + " -pix_fmt yuv420p -movflags +faststart" + RemoveGpsMetadata + " " + Quote(target); RunWithProgress(ffmpeg, args, duration, scale.Length > 0 ? "Resizing and compressing video" : "Compressing video"); AssertLimit(target);
    }
    static string CompressionScaleFilter(int width, int height)
    {
        bool portrait = height > width;
        int targetWidth = portrait ? 1080 : 1920, targetHeight = portrait ? 1920 : 1080;
        if (width <= targetWidth && height <= targetHeight) return "";
        return "scale=" + targetWidth + ":" + targetHeight + ":force_original_aspect_ratio=decrease:force_divisible_by=2:flags=lanczos,pad=" + targetWidth + ":" + targetHeight + ":(ow-iw)/2:(oh-ih)/2,setsar=1";
    }
    void ProbeVideoDimensions(string probe, out int width, out int height)
    {
        width = 0; height = 0; int rotation = 0;
        string details = Run(probe, "-v error -select_streams v:0 -show_entries stream=width,height:stream_tags=rotate:stream_side_data=rotation -of default=noprint_wrappers=1 " + Quote(input.Text));
        foreach (string rawLine in details.Replace("\r", "").Split('\n'))
        {
            string[] pair = rawLine.Split(new char[] { '=' }, 2); if (pair.Length != 2) continue;
            int value; if (!Int32.TryParse(pair[1].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out value)) continue;
            if (pair[0] == "width") width = value;
            else if (pair[0] == "height") height = value;
            else if (pair[0] == "TAG:rotate" || pair[0] == "rotation") rotation = value;
        }
        rotation = Math.Abs(rotation) % 180;
        if (rotation == 90) { int storedWidth = width; width = height; height = storedWidth; }
        if (width < 1) width = 1080;
        if (height < 1) height = 1920;
    }
    void ExportCoverImage(string ffmpeg, double seconds, string target)
    {
        int size; if (!int.TryParse(fontSize.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out size)) size = 58;
        string filter = CaptionFilter(size);
        RunWithProgress(ffmpeg, "-hide_banner -y -ss " + seconds.ToString("0.000", CultureInfo.InvariantCulture) + " -i " + Quote(input.Text) + " -map 0:v:0" + (filter.Length == 0 ? "" : " -vf " + Quote(filter.Substring(1))) + " -frames:v 1 -c:v png " + Quote(target), 0, "Exporting cover image");
    }
    void RenderCover(string ffmpeg, string filter, bool audio, double duration, string target, bool compress)
    {
        string common = "-hide_banner -y -i " + Quote(input.Text) + " -filter_complex " + Quote(filter) + " -map \"[outv]\"" + (audio ? " -map \"[outa]\" -c:a aac -b:a 128k" : "") + " -pix_fmt yuv420p -movflags +faststart ";
        string codec = " -c:v libx264 -preset medium -crf 18";
        if (compress) { int kbps = Math.Max(350, (int)((92d * 1024d * 1024d * 8d / duration / 1000d) - (audio ? 128 : 0))); codec = " -c:v libx264 -preset medium -b:v " + kbps + "k -maxrate " + kbps + "k -bufsize " + (kbps * 2) + "k"; }
        RunWithProgress(ffmpeg, common + codec + RemoveGpsMetadata + " " + Quote(target), duration, compress ? "Rendering and compressing" : "Rendering video"); if (compress) AssertLimit(target);
    }

    // FFmpeg can expose the same QuickTime coordinates under multiple metadata keys.
    const string RemoveGpsMetadata = " -metadata location= -metadata location-eng= -metadata com.apple.quicktime.location.ISO6709=";
    void PrepareCaptionFile(int width, int size)
    {
        captionFile = null;
        if (String.IsNullOrEmpty(caption.Text)) return;
        string folder = Path.Combine(Path.GetTempPath(), "SocialVideoCoverHelper", "captions");
        Directory.CreateDirectory(folder);
        captionFile = Path.Combine(folder, "caption-" + Guid.NewGuid().ToString("N") + ".txt");
        File.WriteAllText(captionFile, WrapCaption(caption.Text, width, size, SelectedFontFile()), new UTF8Encoding(false));
    }
    string WrapCaption(string text, int width, int size, string fontPath)
    {
        Font font = null; PrivateFontCollection collection = null;
        try { collection = new PrivateFontCollection(); if (!String.IsNullOrEmpty(fontPath) && File.Exists(fontPath)) collection.AddFontFile(fontPath); font = new Font(collection != null && collection.Families.Length > 0 ? collection.Families[0] : new FontFamily("Segoe UI"), size, FontStyle.Regular, GraphicsUnit.Pixel); }
        catch { font = new Font("Segoe UI", size, FontStyle.Regular, GraphicsUnit.Pixel); }
        using (font) using (var bitmap = new Bitmap(1, 1)) using (var graphics = Graphics.FromImage(bitmap))
        {
            float maxWidth = Math.Max(1, width - CaptionSideMargin * 2); var result = new StringBuilder(); string[] lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            for (int lineIndex = 0; lineIndex < lines.Length; lineIndex++)
            {
                string[] words = lines[lineIndex].Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
                if (words.Length == 0) { if (result.Length > 0) result.Append('\n'); continue; }
                string current = "";
                foreach (string word in words)
                {
                    string candidate = current.Length == 0 ? word : current + " " + word;
                    if (current.Length > 0 && graphics.MeasureString(candidate, font).Width > maxWidth)
                    {
                        if (result.Length > 0) result.Append('\n');
                        result.Append(current);
                        current = word;
                    }
                    else current = candidate;
                    // Split oversized words (including unspaced CJK text) at text-element boundaries.
                    while (graphics.MeasureString(current, font).Width > maxWidth)
                    {
                        int[] elements = StringInfo.ParseCombiningCharacters(current);
                        if (elements.Length < 2) break;
                        int split = 1;
                        while (split < elements.Length && graphics.MeasureString(current.Substring(0, elements[split]), font).Width <= maxWidth) split++;
                        int boundary = elements[split == 1 ? 1 : split - 1];
                        if (result.Length > 0) result.Append('\n');
                        result.Append(current.Substring(0, boundary));
                        current = current.Substring(boundary);
                    }
                }
                if (result.Length > 0) result.Append('\n'); result.Append(current);
            }
            return result.ToString();
        }
    }
    sealed class FontEntry
    {
        public string Name, Path;
        public FontEntry(string name, string path) { Name = name; Path = path; }
        public override string ToString() { return Name; }
    }
    void LoadInstalledFonts()
    {
        var fonts = new List<FontEntry>(); var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        fonts.Add(new FontEntry("Automatic — Microsoft JhengHei / system fallback", ""));
        string fontFolder = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
        RegistryKey[] keys = { Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Fonts"), Registry.CurrentUser.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Fonts") };
        foreach (RegistryKey key in keys)
        {
            if (key == null) continue;
            foreach (string name in key.GetValueNames())
            {
                string value = key.GetValue(name) as string; if (String.IsNullOrEmpty(value)) continue;
                string path = Path.IsPathRooted(value) ? value : Path.Combine(fontFolder, value);
                if (!File.Exists(path) || !seen.Add(path)) continue;
                string label = name.Replace(" (TrueType)", "").Replace(" (OpenType)", "");
                fonts.Add(new FontEntry(label, path));
            }
            key.Close();
        }
        // Cover text defaults to the exact Poppins Bold face.  Do not use a
        // substring as the first match because registry order could choose
        // "Poppins Bold Italic" instead.
        FontEntry preferred = fonts.Find(delegate(FontEntry entry) { return String.Equals(entry.Name, "Poppins Bold", StringComparison.OrdinalIgnoreCase); });
        if (preferred == null)
        {
            string localPoppins = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                @"Microsoft\Windows\Fonts\Poppins-Bold.ttf");
            string systemPoppins = Path.Combine(fontFolder, "Poppins-Bold.ttf");
            string poppinsPath = File.Exists(localPoppins) ? localPoppins : File.Exists(systemPoppins) ? systemPoppins : null;
            if (poppinsPath != null)
            {
                preferred = new FontEntry("Poppins Bold", poppinsPath);
                if (seen.Add(poppinsPath)) fonts.Add(preferred);
            }
        }
        if (preferred == null)
            preferred = fonts.Find(delegate(FontEntry entry) { return String.Equals(entry.Name, "Segoe UI Variable", StringComparison.OrdinalIgnoreCase); });
        if (preferred == null && File.Exists("C:\\Windows\\Fonts\\SegUIVar.ttf")) { preferred = new FontEntry("Segoe UI Variable", "C:\\Windows\\Fonts\\SegUIVar.ttf"); fonts.Add(preferred); }
        fonts.Sort(delegate(FontEntry a, FontEntry b) { return String.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase); });
        installedFonts.Clear(); installedFonts.AddRange(fonts); FilterFonts("", false);
        if (preferred != null)
        {
            fontChoice.SelectedItem = preferred;
            fontChoice.Text = preferred.Name;
        }
    }
    void FilterFonts(string rawQuery, bool preserveTypedQuery)
    {
        string query = (rawQuery ?? "").Trim().ToLowerInvariant(); FontEntry prior = fontChoice.SelectedItem as FontEntry;
        filteringFonts = true;
        fontChoice.BeginUpdate(); fontChoice.Items.Clear();
        foreach (FontEntry font in installedFonts) if (FontMatches(font.Name, query)) fontChoice.Items.Add(font);
        fontChoice.EndUpdate();
        if (!preserveTypedQuery && fontChoice.Items.Count > 0)
            fontChoice.SelectedItem = prior != null && fontChoice.Items.Contains(prior) ? prior : fontChoice.Items[0];
        if (preserveTypedQuery)
        {
            fontChoice.Text = rawQuery;
            fontChoice.SelectionStart = rawQuery.Length;
        }
        filteringFonts = false;
    }
    static bool FontMatches(string fontName, string query)
    {
        if (String.IsNullOrEmpty(query)) return true;
        string name = fontName.ToLowerInvariant(); if (name.Contains(query)) return true;
        string[] terms = null;
        if (query.Contains("繁") || query.Contains("中文") || query.Contains("台灣") || query.Contains("traditional") || query == "tc") terms = new string[] { "jheng", "mingliu", "kai", "noto sans cjk tc", "noto sans tc", "han" };
        else if (query.Contains("簡") || query.Contains("simplified") || query == "sc") terms = new string[] { "yahei", "simsun", "fangsong", "song", "noto sans cjk sc" };
        else if (query.Contains("日") || query.Contains("japanese") || query == "jp") terms = new string[] { "meiryo", "yu gothic", "ms gothic", "noto sans cjk jp" };
        else if (query.Contains("韓") || query.Contains("korean") || query == "kr") terms = new string[] { "malgun", "gulim", "batang", "noto sans cjk kr" };
        else if (query.Contains("arabic") || query.Contains("阿拉伯")) terms = new string[] { "arabic", "tahoma", "segoe" };
        else if (query.Contains("emoji") || query.Contains("表情")) terms = new string[] { "emoji", "symbol" };
        else if (query.Contains("手寫") || query.Contains("hand") || query.Contains("script") || query.Contains("書法")) terms = new string[] { "script", "hand", "kai", "brush", "comic" };
        else if (query.Contains("明") || query.Contains("serif")) terms = new string[] { "serif", "ming", "times", "song", "cambria" };
        else if (query.Contains("圓") || query.Contains("rounded")) terms = new string[] { "rounded", "jheng", "yahei", "malgun", "gothic" };
        else if (query.Contains("無襯") || query.Contains("sans") || query.Contains("modern") || query.Contains("現代")) terms = new string[] { "sans", "segoe", "arial", "noto", "gothic", "hei" };
        if (terms == null) return false; foreach (string term in terms) if (name.Contains(term)) return true; return false;
    }
    string SelectedFontFile()
    {
        FontEntry choice = fontChoice.SelectedItem as FontEntry;
        if (choice == null && fontChoice.Items.Count > 0) choice = fontChoice.Items[0] as FontEntry;
        return choice != null && !String.IsNullOrEmpty(choice.Path) ? choice.Path : DefaultFontFile();
    }
    string DefaultFontFile()
    {
        string[] candidates = { "C:\\Windows\\Fonts\\SegUIVar.ttf", "C:\\Windows\\Fonts\\msjh.ttc", "C:\\Windows\\Fonts\\msyh.ttc", "C:\\Windows\\Fonts\\malgun.ttf", "C:\\Windows\\Fonts\\meiryo.ttc", "C:\\Windows\\Fonts\\segoeui.ttf" };
        foreach (string font in candidates) if (File.Exists(font)) return font;
        return "C:\\Windows\\Fonts\\arial.ttf";
    }
    void AssertLimit(string path) { if (new FileInfo(path).Length > 100L * 1024L * 1024L) { File.Delete(path); throw new Exception("This video could not be compressed below 100 MB at the minimum quality setting. Try a shorter video."); } }
    string BuildFilter(double time, double duration, bool audio, int size, string scaleFilter)
    {
        string t = time.ToString("0.000", CultureInfo.InvariantCulture), end = (time + 0.05).ToString("0.000", CultureInfo.InvariantCulture), d = duration.ToString("0.000", CultureInfo.InvariantCulture), textFilter = CaptionFilter(size);
        string prefix = "", coverInput = "[0:v]", mainInput = "[0:v]";
        if (!String.IsNullOrEmpty(scaleFilter))
        {
            prefix = "[0:v]" + scaleFilter + ",split=2[coverinput][maininput];";
            coverInput = "[coverinput]"; mainInput = "[maininput]";
        }
        string f = prefix + coverInput + "trim=start=" + t + ":end=" + end + ",setpts=PTS-STARTPTS,tpad=stop_mode=clone:stop_duration=" + d + ",trim=duration=" + d + textFilter + "[cover];" + mainInput + "setpts=PTS-STARTPTS[main]";
        return audio ? f + ";anullsrc=r=48000:cl=stereo,atrim=duration=" + d + "[silent];[cover][silent][main][0:a]concat=n=2:v=1:a=1[outv][outa]" : f + ";[cover][main]concat=n=2:v=1:a=0[outv]";
    }
    string CaptionFilter(int size)
    {
        if (String.IsNullOrEmpty(captionFile)) return "";
        string font = SelectedFontFile().Replace("\\", "/").Replace(":", "\\:");
        string file = captionFile.Replace("\\", "/").Replace(":", "\\:").Replace("'", "\\'");
        string y = position.Text == "Top" ? "300" : position.Text == "Center" ? "(h-text_h)/2" : "h-text_h-h*0.12";
        return ",drawtext=fontfile='" + font + "':textfile='" + file + "':fontcolor=" + color.Text.ToLowerInvariant() + ":fontsize=" + size + ":text_align=C+T:x=(w-text_w)/2:y=" + y + ":shadowcolor=0x808080@0.7:shadowx=2:shadowy=2";
    }
    static double ParseTime(string value) { double n; if (Double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out n)) return n; TimeSpan ts; if (TimeSpan.TryParse(value, CultureInfo.InvariantCulture, out ts)) return ts.TotalSeconds; throw new Exception("Cover time must be seconds, MM:SS, or HH:MM:SS."); }
    static double ParseNumber(string value) { double n; if (!Double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out n)) throw new Exception("Cover duration must be a number."); return n; }
    static string Quote(string value) { return "\"" + value.Replace("\"", "\\\"") + "\""; }
    string EnsureTools()
    {
        string root = Path.Combine(Path.GetTempPath(), "SocialVideoCoverHelper");
        string dir = Path.Combine(root, "ffmpeg-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            using (ExtractTool("ffmpeg.exe", dir))
            using (ExtractTool("ffprobe.exe", dir))
                return dir;
        }
        catch { CleanupTools(dir); throw; }
    }
    static FileStream ExtractTool(string name, string dir)
    {
        string target = Path.Combine(dir, name);
        using (Stream resource = typeof(SocialVideoCoverHelperApp).Assembly.GetManifestResourceStream(name))
        {
            if (resource == null) throw new FileNotFoundException("The embedded video engine is missing.", name);
            using (FileStream output = new FileStream(target, FileMode.CreateNew, FileAccess.Write, FileShare.None)) resource.CopyTo(output);
        }
        byte[] expected;
        using (Stream resource = typeof(SocialVideoCoverHelperApp).Assembly.GetManifestResourceStream(name))
        using (SHA256 sha256 = SHA256.Create()) { expected = sha256.ComputeHash(resource); }
        var verifiedFile = new FileStream(target, FileMode.Open, FileAccess.Read, FileShare.Read);
        try
        {
            using (SHA256 sha256 = SHA256.Create())
            {
                if (!expected.SequenceEqual(sha256.ComputeHash(verifiedFile)))
                    throw new InvalidDataException("The embedded video engine failed integrity verification.");
            }
            return verifiedFile;
        }
        catch
        {
            verifiedFile.Dispose();
            throw;
        }
    }
    static void CleanupTools(string dir)
    {
        if (String.IsNullOrEmpty(dir)) return;
        try
        {
            foreach (string name in new string[] { "ffmpeg.exe", "ffprobe.exe" }) { string path = Path.Combine(dir, name); if (File.Exists(path)) File.Delete(path); }
            if (Directory.Exists(dir)) Directory.Delete(dir, false);
        }
        catch { /* Best-effort cleanup; never delete recursively or outside the unique tool directory. */ }
    }
    void RunWithProgress(string exe, string args, double duration, string phase)
    {
        pendingProgress = 0; progress.Style = duration > 0 ? ProgressBarStyle.Continuous : ProgressBarStyle.Marquee; if (duration > 0) progress.Value = 0;
        var p = new Process(); p.StartInfo.FileName = exe; p.StartInfo.Arguments = "-progress pipe:1 -nostats " + args; p.StartInfo.UseShellExecute = false; p.StartInfo.CreateNoWindow = true; p.StartInfo.RedirectStandardOutput = true; p.StartInfo.RedirectStandardError = true; p.StartInfo.StandardOutputEncoding = Encoding.UTF8;
        var errors = new StringBuilder(); p.OutputDataReceived += delegate(object sender, DataReceivedEventArgs e) { if (e.Data != null && duration > 0 && e.Data.StartsWith("out_time_")) { int mark = e.Data.IndexOf('='); double microseconds; if (mark > 0 && Double.TryParse(e.Data.Substring(mark + 1), NumberStyles.Float, CultureInfo.InvariantCulture, out microseconds)) pendingProgress = Math.Max(0, Math.Min(99, (int)(microseconds / 1000000d / duration * 100d))); } }; p.ErrorDataReceived += delegate(object sender, DataReceivedEventArgs e) { if (e.Data != null) errors.AppendLine(e.Data); };
        activeProcess = p; p.Start(); p.BeginOutputReadLine(); p.BeginErrorReadLine();
        while (!p.WaitForExit(80))
        {
            if (cancelRequested) { try { p.Kill(); } catch { } }
            if (duration > 0) { progress.Value = Math.Max(0, Math.Min(99, pendingProgress)); status.Text = phase + "... " + progress.Value + "%"; }
            else status.Text = phase + "...";
            Application.DoEvents(); Thread.Sleep(10);
        }
        p.WaitForExit(); activeProcess = null;
        if (cancelRequested) throw new OperationCanceledException();
        if (p.ExitCode != 0) throw new Exception("Video processing failed.\n" + errors.ToString());
        if (duration > 0) { progress.Value = 100; status.Text = phase + "... 100%"; Application.DoEvents(); }
    }
    static string Run(string exe, string args) { var p = new Process(); p.StartInfo.FileName = exe; p.StartInfo.Arguments = args; p.StartInfo.UseShellExecute = false; p.StartInfo.CreateNoWindow = true; p.StartInfo.RedirectStandardOutput = true; p.StartInfo.RedirectStandardError = true; p.StartInfo.StandardOutputEncoding = Encoding.UTF8; var errors = new StringBuilder(); p.ErrorDataReceived += delegate(object sender, DataReceivedEventArgs e) { if (e.Data != null) errors.AppendLine(e.Data); }; p.Start(); p.BeginErrorReadLine(); string output = p.StandardOutput.ReadToEnd(); p.WaitForExit(); if (p.ExitCode != 0) throw new Exception("Video processing failed.\n" + errors.ToString()); return output; }
}
