using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

public sealed partial class SocialVideoCoverHelperApp
{
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool DestroyIcon(IntPtr handle);
    readonly Panel footer = new Panel();
    readonly Label instagramTitle = new Label();
    readonly Label subtitle = new Label(), accentTitle = new HeaderTitleLabel(), coverNote = new RoundedInfoNote(), coverDescription = new Label();
    readonly InformationGlyph coverNoteIcon = new InformationGlyph();
    readonly Label inputHeading = new Label(), inputDescription = new Label(), previewHeading = new Label();
    readonly Button skipBack = new TransportButton(true), skipForward = new TransportButton(false);
    readonly PreviewSeparator previewDivider = new PreviewSeparator();
    readonly ToolTip uiTips = new ToolTip();
    readonly System.Collections.Generic.Dictionary<string, Image> icons = new System.Collections.Generic.Dictionary<string, Image>();
    readonly System.Collections.Generic.Dictionary<Control, Surface> fieldSurfaces = new System.Collections.Generic.Dictionary<Control, Surface>();
    readonly System.Collections.Generic.Dictionary<Control, DisabledField> disabledFields = new System.Collections.Generic.Dictionary<Control, DisabledField>();
    readonly Button durationUp = new SpinnerArrow(true), durationDown = new SpinnerArrow(false);
    readonly Button sizeUp = new SpinnerArrow(true), sizeDown = new SpinnerArrow(false);
    readonly Label captionPlaceholder = new PaletteLabel();
    readonly Label durationHint = new Label { Text = "Not used for image export", Tag = "muted" };
    readonly SvgEmblemLabel textEmblem = new SvgEmblemLabel { IconName = "cover-text", SlotSize = 40 },
        positionEmblem = new SvgEmblemLabel { IconName = "position", SlotSize = 32 },
        sizeEmblem = new SvgEmblemLabel { IconName = "font-size", SlotSize = 32 },
        fontEmblem = new SvgEmblemLabel { IconName = "font", SlotSize = 32 };
    readonly ColorGlyph colorEmblem = new ColorGlyph();
    SelectorField colorSelector, positionSelector, fontSelector;
    ExportDialog exportDialog;
    bool redesignReady, layingOut;
    string fontSizeBeforeCompression;
    bool fontSizeShowsCompressionPlaceholder;
    string coverTimeBeforeDisabled, durationBeforeDisabled;
    bool coverTimeShowsDisabledDash, durationShowsDisabledDash;
    Image Asset(string name)
    {
        Image result; if (!icons.TryGetValue(name, out result)) { result = UiDrawing.Icon(name); icons.Add(name, result); } return result;
    }
    Label CopyLabel(string text, bool heading)
    {
        return new Label { Text = text, Font = EmbeddedUiFont.Create(heading ? 15F : 11F, heading ? FontStyle.Bold : FontStyle.Regular), Tag = heading ? null : "muted", AutoEllipsis = true };
    }
    PictureBox AddIcon(Panel parent, string name, int size)
    {
        var p = new SvgIconBox { IconName = name == "folder" ? "folder-input-output" : name == "clock" ? "clock-cover-settings" : "live-preview", Size = new Size(size, size), Tag = "icon:" + name, TabStop = false };
        parent.Controls.Add(p); return p;
    }
    void WrapField(Control field)
    {
        var parent = field.Parent; var surface = new Surface { Radius = 8 };
        parent.Controls.Add(surface); surface.Controls.Add(field); fieldSurfaces.Add(field, surface);
        var box = field as TextBox; if (box != null) box.BorderStyle = BorderStyle.None;
        var disabled = new DisabledField { Font = field.Font, DisplayText = field.Text, ShowSpinner = field == hold || field == fontSize };
        surface.Controls.Add(disabled); disabledFields.Add(field, disabled);
        field.TextChanged += delegate { disabled.DisplayText = field.Text; disabled.Invalidate(); };
    }
    void Field(Control c, int x, int y, int width, int height)
    {
        Surface p; if (!fieldSurfaces.TryGetValue(c, out p)) { c.SetBounds(x, y, width, height); return; }
        p.SetBounds(x, y, Math.Max(40, width), height); c.SetBounds(Sc(12), Math.Max(2, (height - c.PreferredSize.Height) / 2), Math.Max(20, width - Sc(24)), c.PreferredSize.Height);
        disabledFields[c].SetBounds(0, 0, p.Width, p.Height);
        disabledFields[c].Font = c.Font;
        // Paint disabled text in the same rectangle used by the native
        // borderless TextBox.  Centering it against the whole 40px surface
        // changes the glyph baseline by 1-2px when a mode is disabled.
        disabledFields[c].TextBounds = c.Bounds;
    }
    void InitializeRedesign()
    {
        using (var iconBitmap = new Bitmap(32, 32))
        {
            using (var graphics = Graphics.FromImage(iconBitmap))
            {
                graphics.Clear(Color.Transparent);
                graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                graphics.DrawImage(Asset("video-file"), new Rectangle(2, 2, 28, 28));
            }
            IntPtr iconHandle = iconBitmap.GetHicon();
            try { using (var handleIcon = Icon.FromHandle(iconHandle)) Icon = (Icon)handleIcon.Clone(); }
            finally { DestroyIcon(iconHandle); }
        }
        MinimumSize = new Size(640, 520); ClientSize = new Size(1440, 780);
        var screen = Screen.FromControl(this).WorkingArea;
        Size = new Size(Math.Min(Width, screen.Width - 32), Math.Min(Height, screen.Height - 32));
        footer.Dock = DockStyle.Bottom; footer.Height = 112; Controls.Add(footer); main.BringToFront();
        foreach (Control c in new Control[] { igLimit, estimate, create, cancel, status }) footer.Controls.Add(c);
        instagramTitle.Text = igLimit.Text; instagramTitle.AutoEllipsis = true;
        igLimit.Text = "";
        instagramTitle.Font = EmbeddedUiFont.Create(12F, FontStyle.Bold);
        instagramTitle.Cursor = Cursors.Default;
        footer.Controls.Add(instagramTitle); estimate.Tag = "muted"; estimate.Font = EmbeddedUiFont.Create(9F);
        main.Controls.Remove(progress); status.Visible = false;
        eyebrow.Visible = false; title.Text = "Prepare your"; title.Font = EmbeddedUiFont.Create(39, FontStyle.Bold);
        // The heading uses two colors, but the two controls must never
        // overlap.  The previous negative offset let the black Label repaint
        // over the left edge of the blue "S" on some font metrics.
        title.AutoSize = false; title.TextAlign = ContentAlignment.MiddleLeft;
        accentTitle.Text = "social video"; accentTitle.Font = title.Font;
        accentTitle.AutoSize = false; accentTitle.TextAlign = ContentAlignment.MiddleLeft;
        subtitle.Text = "Add a cover and create your video for social media."; subtitle.Font = EmbeddedUiFont.Create(18); subtitle.AutoEllipsis = true;
        header.Controls.Add(accentTitle); header.Controls.Add(subtitle);
        inputHeading.UseMnemonic = false; inputHeading.Text = "Input & Output"; inputHeading.Font = EmbeddedUiFont.Create(15, FontStyle.Bold);
        inputDescription.Text = "Select your video and output location"; inputDescription.Tag = "muted";
        sourceCard.Controls.AddRange(new Control[] { inputHeading, inputDescription }); AddIcon(sourceCard, "folder", 40);
        foreach (var button in sourceCard.Controls.OfType<ActionButton>()) { button.Kind = ActionButton.ButtonKind.Tertiary; button.Font = EmbeddedUiFont.Create(10.5F); button.Image = Asset("folder"); button.IconSize = 14; button.TextImageRelation = TextImageRelation.ImageBeforeText; }
        ((ActionButton)create).Kind = ActionButton.ButtonKind.Primary;
        ((ActionButton)cancel).Kind = ActionButton.ButtonKind.Secondary;
        foreach (var field in new[] { input, output })
        {
            WrapField(field); field.Font = EmbeddedUiFont.Create(10);
            var fileGlyph = new SvgIconBox { IconName = "video-file-emblem", IconColor = UiDrawing.Blue, TabStop = false };
            fieldSurfaces[field].Controls.Add(fileGlyph);
            fileGlyph.SetBounds(Sc(16), Sc(4), Sc(32), Sc(32));
            fileGlyph.BringToFront();
            var clear = new ClearFieldButton { AccessibleName = field == input ? "Clear input video" : "Clear output path", Tag = field == input ? "clear-input" : "clear-output" };
            clear.Padding = Padding.Empty; clear.Click += delegate { field.Clear(); }; sourceCard.Controls.Add(clear);
            clear.Visible = field.TextLength > 0;
            field.TextChanged += delegate { clear.Visible = field.TextLength > 0; };
            field.TextChanged += delegate { uiTips.SetToolTip(field, field.Text); };
        }
        imageMode.Text = "Extract cover"; compressMode.Text = "Compress video"; modeDescription.Visible = false;
        modePrompt.Font = EmbeddedUiFont.Create(12F, FontStyle.Regular);
        modePrompt.AutoSize = false; modePrompt.TextAlign = ContentAlignment.MiddleLeft;
        foreach (var mode in new[] { coverVideoMode, imageMode, compressMode }) mode.Font = EmbeddedUiFont.Create(10.5F, FontStyle.Regular);
        var coverHeading = coverCard.Controls.OfType<Label>().First(); coverHeading.Font = EmbeddedUiFont.Create(15, FontStyle.Bold);
        coverDescription.Text = "Set cover frame and duration"; coverDescription.Tag = "muted";
        coverNote.Font = EmbeddedUiFont.Create(9); coverNote.TextAlign = ContentAlignment.MiddleLeft;
        coverNote.Padding = new Padding(Sc(48), 0, Sc(10), 0);
        coverNote.Controls.Add(coverNoteIcon);
        coverCard.Controls.AddRange(new Control[] { coverDescription, coverNote }); AddIcon(coverCard, "clock", 40);
        durationHint.Font = EmbeddedUiFont.Create(9F); durationHint.AutoEllipsis = true; coverCard.Controls.Add(durationHint);
        // Keep one Cover text card; the previous separate Text style card becomes its child.
        main.Controls.Remove(styleCard); textCard.Controls.Add(styleCard); cards.Remove(styleCard);
        styleCard.Controls.Remove(styleCard.Controls.OfType<Label>().First());
        textEmblem.Text = ""; textCard.Controls.Add(textEmblem);
        styleCard.Controls.AddRange(new Control[] { colorEmblem, positionEmblem, sizeEmblem, fontEmblem });
        colorSelector = new SelectorField(color) { DisabledDisplayText = "-" };
        positionSelector = new SelectorField(position) { DisabledDisplayText = "-" };
        fontSelector = new SelectorField(fontChoice)
        {
            DisabledBorderColor = Color.FromArgb(225, 225, 225),
            DisabledDisplayText = "-"
        };
        styleCard.Controls.AddRange(new Control[] { colorSelector, positionSelector, fontSelector });
        var textLabels = textCard.Controls.OfType<Label>().ToArray(); textLabels[0].Font = EmbeddedUiFont.Create(15, FontStyle.Bold); textLabels[1].Text = "Optional — leave blank for a clean still"; textLabels[1].AutoSize = false;
        foreach (var box in new[] { coverTime, hold, caption, fontSize }) WrapField(box);
        textLabels[1].Font = EmbeddedUiFont.Create(12);
        var timeGlyph = new SvgIconBox { IconName = "clock-cover-settings", TabStop = false };
        fieldSurfaces[coverTime].Controls.Add(timeGlyph);
        captionPlaceholder.Text = "Type...."; captionPlaceholder.ForeColor = Color.FromArgb(190, 190, 190);
        captionPlaceholder.TextAlign = ContentAlignment.MiddleLeft;
        captionPlaceholder.BackColor = Color.Transparent; captionPlaceholder.Cursor = Cursors.IBeam;
        captionPlaceholder.Click += delegate { caption.Focus(); };
        fieldSurfaces[caption].Controls.Add(captionPlaceholder);
        caption.TextChanged += delegate { captionPlaceholder.Visible = caption.TextLength == 0 && (caption.ReadOnly || !caption.Focused); };
        caption.GotFocus += delegate { if (!caption.ReadOnly) captionPlaceholder.Visible = false; };
        caption.LostFocus += delegate { captionPlaceholder.Visible = caption.TextLength == 0; };
        foreach (var button in new[] { sizeUp, sizeDown })
        {
            button.FlatStyle = FlatStyle.Flat; button.FlatAppearance.BorderSize = 0;
            button.BackColor = Color.White; button.Font = EmbeddedUiFont.Create(9F, FontStyle.Bold);
            button.Cursor = Cursors.Hand; fieldSurfaces[fontSize].Controls.Add(button);
        }
        sizeUp.AccessibleName = "Increase cover text size"; sizeDown.AccessibleName = "Decrease cover text size";
        sizeUp.Click += delegate { AdjustFontSize(1); }; sizeDown.Click += delegate { AdjustFontSize(-1); };
        foreach (var button in new[] { durationUp, durationDown })
        {
            button.FlatStyle = FlatStyle.Flat; button.FlatAppearance.BorderSize = 0;
            button.BackColor = Color.White; button.ForeColor = Color.FromArgb(34, 34, 36);
            button.Font = EmbeddedUiFont.Create(12F, FontStyle.Bold);
            button.Cursor = Cursors.Hand; fieldSurfaces[hold].Controls.Add(button);
        }
        durationUp.AccessibleName = "Increase cover duration by 0.1 seconds";
        durationDown.AccessibleName = "Decrease cover duration by 0.1 seconds";
        durationUp.Click += delegate { AdjustDuration(0.1m); };
        durationDown.Click += delegate { AdjustDuration(-0.1m); };
        hold.KeyDown += delegate(object sender, KeyEventArgs e) {
            if (e.KeyCode != Keys.Up && e.KeyCode != Keys.Down) return;
            AdjustDuration(e.KeyCode == Keys.Up ? 0.1m : -0.1m); e.Handled = e.SuppressKeyPress = true;
        };
        foreach (var combo in new[] { color, position, fontChoice }) combo.Visible = false;
        previewHeading.Text = "Live preview"; previewHeading.Font = EmbeddedUiFont.Create(15, FontStyle.Bold);
        previewHint.Text = "See how your video";
        previewCard.Controls.Add(previewHeading); AddIcon(previewCard, "preview", 40);
        skipBack.AccessibleName = "Skip backward 10 seconds"; skipForward.AccessibleName = "Skip forward 10 seconds";
        skipBack.Click += delegate { SkipPreview(-10); }; skipForward.Click += delegate { SkipPreview(10); };
        previewCard.Controls.AddRange(new Control[] { skipBack, skipForward, previewDivider });
        previewPlay.AccessibleDescription = "Icon shows the current playback state; click to toggle playback.";
        preview.BackColor = Color.Black;
        previewClock.Font = EmbeddedUiFont.Create(9F);
        previewLoop.Font = EmbeddedUiFont.Create(12F);
        uiTips.SetToolTip(skipBack, "Back 10 seconds"); uiTips.SetToolTip(skipForward, "Forward 10 seconds");
        cancel.Visible = true; cancel.AccessibleName = "Close application";
        FormClosing += delegate(object sender, FormClosingEventArgs e) { if (working) { e.Cancel = true; CancelClick(sender, EventArgs.Empty); } };
        FormClosed += delegate { uiTips.Dispose(); foreach (var img in icons.Values) if (img != null) img.Dispose(); };
        foreach (var label in new[] { inputLabel, outputLabel, timeLabel, holdLabel }) label.Font = EmbeddedUiFont.Create(12F); secondsLabel.Font = EmbeddedUiFont.Create(10.5F); secondsLabel.AutoSize = false; secondsLabel.UseCompatibleTextRendering = true; secondsLabel.TextAlign = ContentAlignment.MiddleLeft; foreach (var box in new[] { coverTime, hold, caption, fontSize }) box.Font = EmbeddedUiFont.Create(10.5F); color.Font = position.Font = fontChoice.Font = EmbeddedUiFont.Create(10.5F); colorSelector.Font = color.Font; positionSelector.Font = position.Font; fontSelector.Font = fontChoice.Font; inputDescription.Font = coverDescription.Font = previewHint.Font = EmbeddedUiFont.Create(12); create.Font = EmbeddedUiFont.Create(12, FontStyle.Bold); cancel.Font = EmbeddedUiFont.Create(12); redesignReady = true; UpdatePlaybackVisual();
    }
    void SkipPreview(double offset)
    {
        if (!preview.Ready || working) return;
        bool resume = preview.PlaybackRequested;
        double seconds = Math.Max(0, Math.Min(Math.Max(0, preview.Duration - .001), preview.Position + offset));
        coverSeekTimer.Stop(); previewAtEnd = false; preview.Seek(seconds, resume); UpdatePreviewPosition(seconds, true);
    }
    void AdjustDuration(decimal delta)
    {
        decimal current;
        if (!Decimal.TryParse(hold.Text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out current)) current = 0.1m;
        hold.Text = Math.Max(0.1m, Math.Round(current + delta, 1, MidpointRounding.AwayFromZero)).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
    }
    void AdjustFontSize(int delta)
    {
        int current; if (!int.TryParse(fontSize.Text, out current)) current = 72;
        fontSize.Text = Math.Max(1, Math.Min(500, current + delta)).ToString();
    }
    static void SetDisabledDash(TextBox field, bool showDash, string fallback,
        ref string preservedValue, ref bool showingDash)
    {
        if (showDash)
        {
            if (!showingDash)
            {
                preservedValue = field.Text;
                showingDash = true;
            }
            if (field.Text != "-") field.Text = "-";
        }
        else if (showingDash)
        {
            field.Text = String.IsNullOrWhiteSpace(preservedValue) || preservedValue == "-" ? fallback : preservedValue;
            showingDash = false;
        }
    }
    void UpdatePlaybackVisual()
    {
        bool playing = preview.PlaybackRequested && !primingPreviewFrame;
        ((PlaybackButton)previewPlay).Playing = playing;
        previewPlay.Text = "";
        previewPlay.Invalidate();
        previewPlay.AccessibleName = playing ? "Playing — click to pause" : "Paused — click to play";
        uiTips.SetToolTip(previewPlay, previewPlay.AccessibleName);
    }
    void ApplyRedesignMode()
    {
        if (!redesignReady) return;
        bool video = coverVideoMode.Checked, cover = !compressMode.Checked;
        bool wasSyncingCover = syncingCover;
        syncingCover = true;
        try
        {
            SetDisabledDash(coverTime, compressMode.Checked, "00:00:00.0",
                ref coverTimeBeforeDisabled, ref coverTimeShowsDisabledDash);
        }
        finally { syncingCover = wasSyncingCover; }
        SetDisabledDash(hold, !video, "0.1",
            ref durationBeforeDisabled, ref durationShowsDisabledDash);
        // The updated Figma disabled state displays a dash for Size while
        // preserving the actual user value for when editing is restored.
        if (compressMode.Checked)
        {
            if (!fontSizeShowsCompressionPlaceholder)
            {
                fontSizeBeforeCompression = fontSize.Text;
                fontSizeShowsCompressionPlaceholder = true;
            }
            if (fontSize.Text != "-") fontSize.Text = "-";
        }
        else if (fontSizeShowsCompressionPlaceholder)
        {
            fontSize.Text = String.IsNullOrWhiteSpace(fontSizeBeforeCompression) ? "72" : fontSizeBeforeCompression;
            fontSizeShowsCompressionPlaceholder = false;
        }
        coverCard.Visible = textCard.Visible = styleCard.Visible = holdLabel.Visible = hold.Visible = secondsLabel.Visible = true;
        igLimit.Visible = estimate.Visible = instagramTitle.Visible = video;
        igLimit.Enabled = instagramTitle.Enabled = video && !working;
        durationHint.Visible = imageMode.Checked;
        coverCard.Enabled = !working;
        coverTime.Enabled = cover && !working;
        // Enable the parent first: a child reports Enabled=false while its parent is disabled.
        fieldSurfaces[hold].Enabled = video && !working;
        hold.Enabled = video && !working;
        // Labels stay enabled so Windows does not replace their normal glyph metrics.
        holdLabel.Enabled = secondsLabel.Enabled = true;
        textCard.Enabled = styleCard.Enabled = !working;
        color.Enabled = position.Enabled = fontChoice.Enabled = cover && !working;
        // Caption follows the same stable-renderer rule as Size: keep the
        // native TextBox and its placeholder in place, and lock it with
        // ReadOnly instead of replacing the text in compression mode.
        caption.Enabled = !working;
        caption.ReadOnly = !cover || working;
        caption.TabStop = cover && !working;
        // Keep the same native TextBox responsible for drawing Size in every
        // mode.  ReadOnly locks it for compression without swapping to the
        // differently-metric DisabledField text renderer.
        fontSize.Enabled = !working;
        fontSize.ReadOnly = !cover || working;
        fontSize.TabStop = cover && !working;
        timeLabel.Text = "Cover time *";
        holdLabel.Text = "Cover duration *";
        coverNote.Text = video ? "The frame at the cover time will be used as the opening cover, displayed for the specified duration." : imageMode.Checked ? "Export selected frame as PNG." : "Cover settings are not used for compression";
        cancel.Visible = true; cancel.Enabled = !working; ApplyRedesignTheme();
    }
    void ApplyRedesignTheme()
    {
        if (!redesignReady) return;
        footer.BackColor = header.BackColor = Bg; subtitle.ForeColor = Muted; accentTitle.ForeColor = Accent;
        instagramTitle.ForeColor = Ink;
        estimate.ForeColor = Muted;
        bool coverCardsInactive = compressMode.Checked || working;
        Color border = dark ? Color.FromArgb(82, 82, 88) : Color.FromArgb(225, 225, 225);
        foreach (var card in cards)
        {
            bool inactive = (card == coverCard || card == textCard) && coverCardsInactive;
            card.BackColor = inactive ? (dark ? UiDrawing.DarkDisabledFill : Color.FromArgb(239, 243, 246)) : Card;
            var surface = card as Surface; if (surface != null) surface.BorderColor = border;
            ThemeChildren(card); card.Invalidate();
        }
        styleCard.BackColor = textCard.BackColor; ((Surface)styleCard).BorderColor = textCard.BackColor;
        // Figma keeps the empty disabled placeholder at #E1E1E1; it is
        // intentionally lighter than normal disabled copy (#9CA3AF).
        captionPlaceholder.ForeColor = dark ? UiDrawing.DarkDisabled : Color.FromArgb(225, 225, 225);
        captionPlaceholder.BackColor = coverCardsInactive ? (dark ? UiDrawing.DarkDisabledFill : Color.FromArgb(233, 237, 242)) : (dark ? UiDrawing.DarkControl : Card);
        coverNoteIcon.Muted = coverCardsInactive;
        coverNoteIcon.Invalidate();
        Color disabledInk = dark ? UiDrawing.DarkDisabled : Color.FromArgb(156, 163, 175);
        var cardIcon = (SvgIconBox)coverCard.Controls.OfType<PictureBox>().First();
        cardIcon.IconColor = coverCardsInactive ? (Color?)disabledInk : null; cardIcon.Invalidate();
        var timeIcon = (SvgIconBox)fieldSurfaces[coverTime].Controls.OfType<PictureBox>().First();
        timeIcon.IconColor = coverCardsInactive ? (Color?)disabledInk : null; timeIcon.Invalidate();
        timeIcon.Visible = coverTime.Enabled;
        disabledFields[coverTime].OverlayIcon = Asset("clock-disabled");
        foreach (var emblem in new[] { positionEmblem, textEmblem, sizeEmblem, fontEmblem }) { emblem.Muted = coverCardsInactive; emblem.Invalidate(); }
        colorEmblem.Muted = coverCardsInactive; colorEmblem.Invalidate();
        foreach (var label in coverCard.Controls.OfType<Label>())
            if (label != coverNote) label.ForeColor = coverCardsInactive || (imageMode.Checked && (label == holdLabel || label == secondsLabel))
                ? disabledInk : (label.Tag as string == "muted" ? Muted : Ink);
        ((RequiredFieldLabel)holdLabel).MarkColor = coverCardsInactive || !coverVideoMode.Checked ? disabledInk : Danger;
        ((RequiredFieldLabel)timeLabel).MarkColor = coverCardsInactive ? disabledInk : Danger;
        foreach (var label in textCard.Controls.OfType<Label>()) label.ForeColor = coverCardsInactive ? disabledInk : (label.Tag as string == "muted" ? Muted : Ink);
        foreach (var label in styleCard.Controls.OfType<Label>()) label.ForeColor = coverCardsInactive ? disabledInk : (label.Tag as string == "muted" ? Muted : Ink);
        textEmblem.ForeColor = colorEmblem.ForeColor = positionEmblem.ForeColor = sizeEmblem.ForeColor = fontEmblem.ForeColor = coverCardsInactive ? disabledInk : Ink;
        foreach (var selector in new[] { colorSelector, positionSelector, fontSelector })
        {
            // Source.Enabled controls interaction and colors.  Keeping the
            // selector itself alive lets its native font TextBox remain the
            // renderer in both normal and disabled modes.
            selector.Enabled = !working;
            selector.ForeColor = Ink;
            selector.SyncSourceState();
        }
        foreach (var pair in fieldSurfaces)
        {
            bool stableReadOnlyField = pair.Key == caption || pair.Key == fontSize;
            bool enabled = pair.Key.Enabled && (!stableReadOnlyField || !((TextBox)pair.Key).ReadOnly);
            pair.Value.BackColor = enabled ? (dark ? UiDrawing.DarkControl : Card) : (dark ? UiDrawing.DarkDisabledFill : Color.FromArgb(233, 237, 242));
            // Figma uses #E1E1E1 for disabled Type/Size/Font fields, while
            // the compact Color/Position selectors use #D1D5DB.
            // All disabled input fields use the Figma #E1E1E1 outline.
            // The darker #D1D5DB outline belongs only to compact selectors.
            pair.Value.BorderColor = enabled ? border : (dark ? UiDrawing.DarkDisabledBorder : Color.FromArgb(225, 225, 225));
            pair.Value.Invalidate();
            pair.Key.BackColor = enabled ? (dark ? pair.Value.BackColor : Color.White) : (dark ? UiDrawing.DarkDisabledFill : Color.FromArgb(233, 237, 242));
            // Buttons retain their own opaque background across parent theme
            // changes. Repaint the entire arrow, including native hover fill.
            foreach (var arrow in pair.Value.Controls.OfType<SpinnerArrow>())
            {
                arrow.BackColor = dark ? pair.Value.BackColor : Color.White;
                arrow.FlatAppearance.MouseOverBackColor = dark ? pair.Value.BackColor : Color.Empty;
                arrow.FlatAppearance.MouseDownBackColor = dark ? pair.Value.BackColor : Color.Empty;
                arrow.Invalidate();
            }
            bool nativeDisabledText = stableReadOnlyField && pair.Key.Enabled && !enabled;
            disabledFields[pair.Key].Visible = !enabled && !nativeDisabledText;
            if (!enabled && !nativeDisabledText) disabledFields[pair.Key].BringToFront();
            if (nativeDisabledText)
            {
                pair.Key.ForeColor = disabledInk;
                pair.Key.BringToFront();
            }
            else if (stableReadOnlyField) pair.Key.ForeColor = Ink;
        }
        disabledFields[caption].DisplayText = caption.TextLength == 0 ? "Type...." : caption.Text;
        disabledFields[caption].Invalidate();
        // Export locks relevant fields without changing the values used by the encoder.
        disabledFields[coverTime].DisplayText = compressMode.Checked ? "-" : coverTime.Text;
        disabledFields[hold].DisplayText = coverVideoMode.Checked ? hold.Text : "-";
        disabledFields[coverTime].Invalidate();
        disabledFields[hold].Invalidate();
        durationUp.Enabled = durationDown.Enabled = hold.Enabled;
        durationUp.Visible = durationDown.Visible = hold.Enabled;
        sizeUp.Enabled = sizeDown.Enabled = fontSize.Enabled && !fontSize.ReadOnly;
        sizeUp.Visible = sizeDown.Visible = fontSize.Enabled;
        sizeUp.BringToFront(); sizeDown.BringToFront();
        captionPlaceholder.Visible = caption.TextLength == 0 && (coverCardsInactive || !caption.Focused);
        if (captionPlaceholder.Visible) captionPlaceholder.BringToFront();
        foreach (var mode in new[] { coverVideoMode, imageMode, compressMode }.OfType<ModeButton>()) { mode.BackColor = Card; mode.ForeColor = Ink; mode.BorderColor = border; mode.SelectedColor = dark ? Color.FromArgb(35, 65, 95) : Color.FromArgb(230, 243, 255); mode.Invalidate(); }
        foreach (var b in sourceCard.Controls.OfType<Button>()) { b.BackColor = dark ? Color.FromArgb(48, 48, 52) : Color.FromArgb(230, 243, 255); b.ForeColor = Ink; }
        foreach (var b in new[] { previewPlay, skipBack, skipForward }) { b.BackColor = Card; b.ForeColor = Accent; }
        coverNote.BackColor = coverCardsInactive ? (dark ? Color.FromArgb(54, 56, 59) : Color.FromArgb(233, 237, 242)) : dark ? Color.FromArgb(35, 55, 75) : Color.FromArgb(234, 244, 253);
        coverNote.ForeColor = coverCardsInactive ? disabledInk : Ink;
        previewClock.ForeColor = dark ? UiDrawing.DarkText : Color.White; previewClock.BackColor = Color.Transparent;
        previewLoop.BackColor = Card; previewLoop.ForeColor = Ink; darkToggle.Invalidate();
        instagramTitle.Font = EmbeddedUiFont.Create(12F * UiScale, FontStyle.Bold);
        estimate.Font = EmbeddedUiFont.Create(9F * UiScale);
    }
    void ThemeChildren(Control parent) { foreach (Control c in parent.Controls) { ThemeControl(c); if (c.HasChildren) ThemeChildren(c); } }
    static int SingleLineWidth(string text, Font font)
    {
        return TextRenderer.MeasureText(text, font, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width;
    }
    static int TitleSegmentWidth(string text, Font font)
    {
        using (var bitmap = new Bitmap(1, 1))
        using (var graphics = Graphics.FromImage(bitmap))
        using (var format = (StringFormat)StringFormat.GenericTypographic.Clone())
        {
            format.FormatFlags |= StringFormatFlags.NoWrap;
            return (int)Math.Ceiling(graphics.MeasureString(text ?? "", font, PointF.Empty, format).Width);
        }
    }
    void FitSingleLine(Label label, int available, float minimumSize)
    {
        Font original;
        if (!baseFonts.TryGetValue(label, out original)) original = label.Font;
        float size = original.SizeInPoints * UiScale;
        while (size > minimumSize && SingleLineWidth(label.Text, new Font(original.FontFamily, size, original.Style)) > available)
            size = Math.Max(minimumSize, size - .5f);
        if (Math.Abs(label.Font.SizeInPoints - size) > .01f)
            label.Font = new Font(original.FontFamily, size, original.Style);
    }
    void LayoutResponsiveUi()
    {
        if (!redesignReady || layingOut) return;
        layingOut = true;
        try
        {
            int margin = Sc(24), gap = Sc(12), width = main.ClientSize.Width - (main.VerticalScroll.Visible ? SystemInformation.VerticalScrollBarWidth : 0);
            bool wide = width >= Sc(1160), compact = width < Sc(850);
            header.Height = Sc(compact ? 160 : 136); footer.Height = Sc(width < Sc(850) ? 152 : 104);
            int titleSize = compact ? 22 : width < Sc(1250) ? 28 : 39;
            if (Math.Abs(title.Font.SizeInPoints - titleSize * UiScale * EmbeddedUiFont.PointScale) > .1)
            { title.Font = EmbeddedUiFont.Create(titleSize * UiScale, FontStyle.Bold); accentTitle.Font = title.Font; }
            // Draw both colored segments with no native Label padding. Their
            // bounds never overlap, and the measured space stays consistent
            // across text scale and Windows font metrics.
            int titleHeight = TextRenderer.MeasureText("Ag", title.Font, Size.Empty,
                TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Height + Sc(4);
            int firstWidth = TitleSegmentWidth(title.Text, title.Font);
            int accentWidth = TitleSegmentWidth(accentTitle.Text, accentTitle.Font);
            int normalSpace = Math.Max(8, TitleSegmentWidth("A A", title.Font) - TitleSegmentWidth("AA", title.Font));
            // The subtitle's native Label begins about five pixels inside its
            // bounds. The title renderer has a two-pixel safety inset.
            title.SetBounds(margin + 1, Sc(12), firstWidth + 4, titleHeight);
            accentTitle.SetBounds(title.Right + normalSpace, title.Top, accentWidth + 4, titleHeight);
            subtitle.SetBounds(margin, title.Bottom + Sc(2), header.Width - 2 * margin, Sc(36));
            int preferenceX = compact ? margin : header.Width - Sc(356);
            int preferenceY = compact ? Sc(104) : Sc(20);
            textScaleUi.SetBounds(preferenceX, preferenceY, Sc(140), Sc(48));
            preferenceSeparator.SetBounds(preferenceX + Sc(156), preferenceY + Sc(10), Sc(4), Sc(28));
            darkToggle.SetBounds(preferenceX + Sc(176), preferenceY, Sc(140), Sc(48));
            int usable = width - 2 * margin, leftW = wide ? (int)((usable - gap) * 780.0 / 1380) : usable;
            int sourceH = Sc(leftW < Sc(620) ? 372 : leftW < Sc(740) ? 316 : 248), settingsH = Sc(280);
            // Text scale must not force the two setting cards to lose width.
            // Their horizontal design grid stays in logical pixels; only use
            // the paired layout when both cards have enough real width.
            bool pair = leftW >= 740;
            int previewH = wide ? sourceH + gap + (pair ? settingsH : settingsH * 2 + gap) : Sc(480);
            Point scroll = main.AutoScrollPosition;
            sourceCard.SetBounds(margin + scroll.X, scroll.Y, leftW, sourceH);
            inputHeading.SetBounds(Sc(80), Sc(16), leftW - Sc(96), Sc(28)); inputDescription.SetBounds(Sc(80), Sc(48), leftW - Sc(96), Sc(24));
            PlaceIcon(sourceCard, Sc(24), Sc(20), Sc(40));
            int labelW = Math.Max(Sc(116), Math.Max(SingleLineWidth(inputLabel.Text, inputLabel.Font),
                Math.Max(SingleLineWidth("Save video as *", outputLabel.Font), SingleLineWidth("Save image as *", outputLabel.Font))) + Sc(4));
            int browseW = Sc(100);
            foreach (var browse in sourceCard.Controls.OfType<ActionButton>().Where(b => (string)b.Tag == "browse"))
                browseW = Math.Max(browseW, SingleLineWidth(browse.Text, browse.Font) + Sc(30) +
                    browse.IconSize);
            int fieldX = Sc(16) + labelW + Sc(8);
            inputLabel.SetBounds(Sc(16), Sc(96), labelW, Sc(24)); outputLabel.SetBounds(Sc(16), Sc(148), labelW, Sc(24));
            int fieldW = leftW - fieldX - browseW - Sc(24);
            Field(input, fieldX, Sc(88), fieldW, Sc(40)); Field(output, fieldX, Sc(140), fieldW, Sc(40));
            foreach (var field in new[] { input, output })
            {
                field.Left = Sc(64); field.Width = Math.Max(20, fieldW - Sc(96));
                var videoIcon = (SvgIconBox)fieldSurfaces[field].Controls.OfType<PictureBox>().First();
                videoIcon.SetBounds(Sc(16), Sc(4), Sc(32), Sc(32));
                videoIcon.Invalidate();
            }
            int bi = 0; foreach (var b in sourceCard.Controls.OfType<Button>().Where(b => (string)b.Tag == "browse")) b.SetBounds(leftW - browseW - Sc(16), Sc(bi++ == 0 ? 88 : 140), browseW, Sc(40));
            foreach (var b in sourceCard.Controls.OfType<Button>().Where(b => ((string)b.Tag ?? "").StartsWith("clear-"))) b.SetBounds(fieldX + fieldW - Sc(30), Sc((string)b.Tag == "clear-input" ? 98 : 150), Sc(20), Sc(20));
            // Measure the prompt separately. A narrow card keeps all three modes
            // on one row, with the prompt above it when they cannot share a row.
            var modes = new[] { coverVideoMode, imageMode, compressMode };
            Font promptBase;
            if (!baseFonts.TryGetValue(modePrompt, out promptBase)) promptBase = modePrompt.Font;
            if (Math.Abs(modePrompt.Font.SizeInPoints - promptBase.SizeInPoints * UiScale) > .01f)
                modePrompt.Font = new Font(promptBase.FontFamily, promptBase.SizeInPoints * UiScale, promptBase.Style);
            foreach (var mode in modes)
            {
                Font original;
                if (baseFonts.TryGetValue(mode, out original) && Math.Abs(mode.Font.SizeInPoints - original.SizeInPoints * UiScale) > .01f)
                    mode.Font = new Font(original.FontFamily, original.SizeInPoints * UiScale, FontStyle.Regular);
            }
            int[] widths = { Sc(149), Sc(146), Sc(164) };
            for (int i = 0; i < modes.Length; i++)
                widths[i] = Math.Max(widths[i], SingleLineWidth(modes[i].Text, modes[i].Font) +
                    Sc(20) + Sc(44));
            int modeGap = Sc(8), rowWidth = leftW - Sc(32);
            int totalModeWidth = widths.Sum() + 2 * modeGap;
            // On a desktop-sized viewport, reduce this row's text together only
            // as much as needed to keep the prompt and all choices on one line.
            while (leftW >= Sc(740) && totalModeWidth + SingleLineWidth(modePrompt.Text, modePrompt.Font) + Sc(28) > leftW &&
                modePrompt.Font.SizeInPoints > 9F * UiScale)
            {
                modePrompt.Font = new Font(promptBase.FontFamily, modePrompt.Font.SizeInPoints - .5f, promptBase.Style);
                for (int i = 0; i < modes.Length; i++)
                {
                    modes[i].Font = new Font(modes[i].Font.FontFamily, Math.Max(9F * UiScale, modes[i].Font.SizeInPoints - .5f), FontStyle.Regular);
                    widths[i] = Math.Max(Sc(new[] { 149, 146, 164 }[i]),
                        SingleLineWidth(modes[i].Text, modes[i].Font) + Sc(20) + Sc(44));
                }
                totalModeWidth = widths.Sum() + 2 * modeGap;
            }
            if (totalModeWidth > rowWidth)
            {
                foreach (var mode in modes)
                {
                    Font original;
                    if (!baseFonts.TryGetValue(mode, out original)) original = mode.Font;
                    float size = original.SizeInPoints * UiScale;
                    while (size > 9 && SingleLineWidth(mode.Text, new Font(original.FontFamily, size, FontStyle.Regular)) +
                        Sc(20) + Sc(44) > rowWidth / 3)
                        size = Math.Max(9, size - .5f);
                    if (Math.Abs(mode.Font.SizeInPoints - size) > .01f)
                        mode.Font = new Font(original.FontFamily, size, FontStyle.Regular);
                }
                int excess = totalModeWidth - rowWidth;
                for (int i = 0; i < widths.Length && excess > 0; i++)
                {
                    int minimum = SingleLineWidth(modes[i].Text, modes[i].Font) + Sc(20) + Sc(44);
                    int reduce = Math.Min(excess, Math.Max(0, widths[i] - minimum));
                    widths[i] -= reduce; excess -= reduce;
                }
                totalModeWidth = widths.Sum() + 2 * modeGap;
            }
            int availablePrompt = leftW - Sc(28) - totalModeWidth;
            bool promptAbove = leftW < Sc(740) || totalModeWidth + Sc(32) > leftW ||
                availablePrompt < SingleLineWidth(modePrompt.Text, modePrompt.Font);
            if (promptAbove && Math.Abs(modePrompt.Font.SizeInPoints - promptBase.SizeInPoints * UiScale) > .01f)
                modePrompt.Font = new Font(promptBase.FontFamily, promptBase.SizeInPoints * UiScale, promptBase.Style);
            int modeX = promptAbove ? Sc(16) : leftW - Sc(12) - totalModeWidth;
            int promptTop = Sc(promptAbove ? 192 : 200);
            int promptHeight = Math.Max(Sc(24), TextRenderer.MeasureText("Ag", modePrompt.Font, Size.Empty, TextFormatFlags.NoPadding).Height);
            int modeY = promptAbove ? Math.Max(Sc(232), promptTop + promptHeight + Sc(4)) : Sc(192);
            if (!promptAbove) FitSingleLine(modePrompt, modeX - Sc(16), 9F * UiScale);
            modePrompt.SetBounds(Sc(16), promptTop, promptAbove ? leftW - Sc(32) : modeX - Sc(16), promptHeight);
            for (int i = 0; i < modes.Length; i++)
            {
                modes[i].SetBounds(modeX, modeY, widths[i], Sc(40)); modeX += widths[i] + modeGap;
            }
            if (promptAbove && sourceH < modeY + Sc(56))
            {
                sourceH = Math.Max(Sc(316), modeY + Sc(56));
                sourceCard.Height = sourceH;
                if (wide) previewH = sourceH + gap + (pair ? settingsH : settingsH * 2 + gap);
            }
            int settingsY = wide ? sourceH + gap : sourceH + gap + previewH + gap;
            int smallW = pair ? (int)Math.Round((leftW - gap) * 372.0 / (372 + 396)) : leftW;
            coverCard.SetBounds(margin + scroll.X, settingsY + scroll.Y, smallW, settingsH);
            textCard.SetBounds(margin + (pair ? smallW + gap : 0) + scroll.X, settingsY + (pair ? 0 : settingsH + gap) + scroll.Y, pair ? leftW - smallW - gap : leftW, settingsH);
            LayoutCoverCard(); LayoutTextCard();
            LayoutPreview(wide ? margin + leftW + gap + scroll.X : margin + scroll.X, (wide ? 0 : sourceH + gap) + scroll.Y, wide ? usable - leftW - gap : usable, previewH);
            int bottom = settingsY + settingsH + (pair ? 0 : settingsH + gap);
            main.AutoScrollMinSize = new Size(0, bottom > main.ClientSize.Height ? bottom + gap + margin : bottom);
            int actionTop = compact ? footer.Height - Sc(68) : Sc(28);
            int createWidth = Math.Max(Sc(148), SingleLineWidth(create.Text, create.Font) + Sc(32));
            create.SetBounds(footer.Width - Sc(40) - createWidth, actionTop, createWidth, Sc(48));
            cancel.SetBounds(create.Left - Sc(116), actionTop, Sc(104), Sc(48));
            int instagramTop = Sc(compact ? 18 : 28);
            int instagramWidth = Math.Max(80, compact ? footer.Width - 2 * margin - Sc(48) : cancel.Left - margin - gap - Sc(48));
            igLimit.AutoSize = false; igLimit.SetBounds(margin, instagramTop, Sc(32), Sc(32));
            int titleLine = Math.Max(Sc(20), TextRenderer.MeasureText("Ag", instagramTitle.Font, Size.Empty, TextFormatFlags.NoPadding).Height);
            int estimateLine = Math.Max(Sc(16), TextRenderer.MeasureText("Ag", estimate.Font, Size.Empty, TextFormatFlags.NoPadding).Height);
            instagramTitle.SetBounds(margin + Sc(48), instagramTop, instagramWidth, titleLine);
            estimate.SetBounds(instagramTitle.Left, instagramTop + titleLine + Sc(4), instagramWidth, estimateLine);
        }
        finally { layingOut = false; }
    }
    void PlaceIcon(Panel panel, int x, int y, int size) { foreach (var p in panel.Controls.OfType<PictureBox>()) p.SetBounds(x, y, size, size); }
    void LayoutCoverCard()
    {
        int w = coverCard.Width; coverCard.Controls.OfType<Label>().First().SetBounds(71, Sc(15), w - 86, Sc(28));
        // This description is one line. Its former 44 px bounds covered the
        // upper edge of the cover-time input (which begins at 84 px).
        coverDescription.SetBounds(71, Sc(43), w - 86, Sc(24)); PlaceIcon(coverCard, 23, Sc(21), 40);
        FitSingleLine(coverDescription, w - 86, 9F * UiScale);
        // Figma uses separate columns: Cover time starts at x=132 (228px),
        // while Cover duration starts at x=150 (140px).
        int timeFieldX = 132, durationFieldX = 150;
        int durationLabelWidth = durationFieldX - 16;
        FitSingleLine(timeLabel, timeFieldX - 28, 9F * UiScale);
        FitSingleLine(holdLabel, durationLabelWidth, 9F * UiScale);
        timeLabel.SetBounds(16, Sc(92), timeFieldX - 28, Sc(24));
        int timeFieldWidth = UiScale <= 1.001F ? 228 : Math.Max(120, w - timeFieldX - 12);
        Field(coverTime, timeFieldX, Sc(84), timeFieldWidth, Sc(40));
        fieldSurfaces[coverTime].Controls.OfType<PictureBox>().First().SetBounds(fieldSurfaces[coverTime].Width - Sc(32), Sc(10), Sc(20), Sc(20));
        disabledFields[coverTime].IconBounds = fieldSurfaces[coverTime].Controls.OfType<PictureBox>().First().Bounds;
        coverTime.Width = Math.Max(20, coverTime.Width - Sc(20));
        disabledFields[coverTime].TextBounds = coverTime.Bounds;
        holdLabel.SetBounds(16, Sc(140), durationLabelWidth, Sc(24));
        int durationX = durationFieldX;
        int secondsWidth = UiScale <= 1.001F ? 49 :
            Math.Max(49, SingleLineWidth(secondsLabel.Text, secondsLabel.Font) + 2);
        int secondsGap = UiScale <= 1.001F ? 17 : 12;
        int durationWidth = UiScale <= 1.001F ? 140 : Math.Max(100, w - durationX - secondsGap - secondsWidth - 16);
        int secondsX = durationX + durationWidth + secondsGap;
        Field(hold, durationX, Sc(132), durationWidth, Sc(40));
        int arrowW = Sc(20), arrowH = Sc(18);
        durationUp.SetBounds(fieldSurfaces[hold].Width - arrowW - Sc(6), Sc(2), arrowW, arrowH);
        durationDown.SetBounds(durationUp.Left, Sc(20), arrowW, arrowH);
        hold.Width = Math.Max(20, fieldSurfaces[hold].Width - Sc(48));
        disabledFields[hold].TextBounds = hold.Bounds;
        disabledFields[hold].SpinnerUpBounds = durationUp.Bounds;
        disabledFields[hold].SpinnerDownBounds = durationDown.Bounds;
        secondsLabel.SetBounds(secondsX, Sc(140), secondsWidth, Sc(24));
        durationHint.SetBounds(durationX, Sc(178), Math.Max(40, w - durationX - 16), Sc(20));
        int noteWidth = w - 30, noteHeight = Sc(coverVideoMode.Checked ? 64 : 48);
        int noteTop = Sc(coverVideoMode.Checked ? 201 : 217);
        coverNote.SetBounds(15, noteTop, noteWidth, noteHeight);
        coverNote.Padding = new Padding(52, 0, 12, 0);
        coverNoteIcon.SetBounds(12, (noteHeight - 32) / 2, 32, 32);
    }
    void LayoutTextCard()
    {
        int w = textCard.Width; var labels = textCard.Controls.OfType<Label>().Where(l => l != textEmblem).ToArray();
        textEmblem.SetBounds(16, Sc(12), 40, Sc(56));
        labels[0].SetBounds(64, Sc(16), w - 80, Sc(28)); labels[1].SetBounds(64, Sc(44), w - 80, Sc(24));
        FitSingleLine(labels[1], w - 80, 9F * UiScale);
        Field(caption, 16, Sc(80), w - 32, Sc(40));
        captionPlaceholder.Font = caption.Font;
        captionPlaceholder.SetBounds(Sc(12), (fieldSurfaces[caption].Height - Sc(20)) / 2, fieldSurfaces[caption].Width - Sc(24), Sc(20));
        captionPlaceholder.Visible = caption.TextLength == 0 && (working || caption.ReadOnly || !caption.Focused);
        captionPlaceholder.BringToFront();
        styleCard.SetBounds(16, Sc(140), w - 32, Sc(124));
        int available = styleCard.Width, optionGap = available < 372 ? 8 : 16;
        int colorCol = 124, positionCol = 116;
        if (available < 372)
        {
            colorCol = Math.Max(112, (available - 2 * optionGap) / 3);
            positionCol = Math.Max(104, (available - 2 * optionGap) / 3);
            if (available - colorCol - positionCol - 2 * optionGap < 92)
            {
                int share = (available - 2 * optionGap) / 3;
                colorCol = positionCol = share;
            }
        }
        int positionX = colorCol + optionGap, sizeX = positionX + positionCol + optionGap, sizeCol = available - sizeX;
        // Each emblem owns a full 32px slot.  The former 28px compact inset
        // let the emblem control overlap the selector by 4px; because sibling
        // controls paint independently, that covered the selector's left
        // rounded border at narrower window widths.
        int selectorInset = 32;
        colorLabel.SetBounds(0, 0, colorCol, Sc(16)); colorEmblem.SetBounds(0, Sc(20), 32, Sc(40)); colorSelector.SetBounds(selectorInset, Sc(20), Math.Max(30, colorCol - selectorInset), Sc(40));
        positionLabel.SetBounds(positionX, 0, positionCol, Sc(16)); positionEmblem.SetBounds(positionX, Sc(20), 32, Sc(40)); positionSelector.SetBounds(positionX + selectorInset, Sc(20), Math.Max(30, positionCol - selectorInset), Sc(40));
        sizeLabel.SetBounds(sizeX, 0, sizeCol, Sc(16)); sizeEmblem.SetBounds(sizeX, Sc(20), 32, Sc(40)); Field(fontSize, sizeX + 36, Sc(20), Math.Max(40, sizeCol - 36), Sc(40));
        sizeUp.SetBounds(fieldSurfaces[fontSize].Width - Sc(22), Sc(3), Sc(16), Sc(17));
        sizeDown.SetBounds(sizeUp.Left, Sc(20), Sc(16), Sc(17));
        fontSize.Width = Math.Max(18, fontSize.Width - Sc(16));
        disabledFields[fontSize].TextBounds = fontSize.Bounds;
        disabledFields[fontSize].SpinnerUpBounds = sizeUp.Bounds;
        disabledFields[fontSize].SpinnerDownBounds = sizeDown.Bounds;
        // Keep the label entirely above the selector. Overlapping their
        // bounds by four pixels erased the selector's top border on Windows.
        fontLabel.SetBounds(0, Sc(64), available, Sc(16)); fontEmblem.SetBounds(0, Sc(84), 32, Sc(40)); fontSelector.SetBounds(40, Sc(84), Math.Max(40, available - 40), Sc(40));
    }
    void ShowExportProgress()
    {
        exportDialog = new ExportDialog(this, progress, () => status.Text, output.Text, () => CancelClick(this, EventArgs.Empty), dark, false);
        exportDialog.Show(this);
    }
    void CloseExportProgress() { if (exportDialog != null) { exportDialog.Finish(); exportDialog = null; } }
    void ShowExportDone() { CloseExportProgress(); using (var done = new ExportDialog(this, null, null, output.Text, null, dark, true)) done.ShowDialog(this); }
}
