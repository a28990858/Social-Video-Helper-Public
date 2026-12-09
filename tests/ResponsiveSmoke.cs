using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

class ResponsiveSmoke
{
    [DllImport("user32.dll", EntryPoint = "GetClassLongPtrW")] static extern IntPtr GetClassLongPtr(IntPtr hwnd, int index);
    static T Field<T>(object app, string name) { return (T)app.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(app); }
    static void Call(object app, string name, params object[] args) { app.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(app, args); }
    static void Check(bool condition, string message) { if (!condition) throw new Exception(message); Console.WriteLine("PASS " + message); }
    static System.Collections.Generic.IEnumerable<Control> AllControls(Control root)
    {
        yield return root;
        foreach (Control child in root.Controls)
            foreach (Control nested in AllControls(child)) yield return nested;
    }
    static bool DarkTextPixel(Color c) { return c.R < 120 && c.G < 120 && c.B < 120; }
    static int[] RenderPixels(Control control)
    {
        using (var bitmap = new Bitmap(control.Width, control.Height))
        {
            control.DrawToBitmap(bitmap, new Rectangle(Point.Empty, bitmap.Size));
            return Enumerable.Range(0, bitmap.Width * bitmap.Height)
                .Select(i => bitmap.GetPixel(i % bitmap.Width, i / bitmap.Width).ToArgb()).ToArray();
        }
    }
    static void CheckHeaderAlignment(SocialVideoCoverHelperApp app, string scenario)
    {
        var header = Field<Panel>(app, "header");
        var title = Field<Label>(app, "title");
        var subtitle = Field<Label>(app, "subtitle");
        int blackLeft = int.MaxValue, blackRight = 0, blueLeft = int.MaxValue, grayLeft = int.MaxValue;
        using (var bitmap = new Bitmap(header.Width, header.Height))
        {
            header.DrawToBitmap(bitmap, new Rectangle(Point.Empty, bitmap.Size));
            for (int y = title.Top; y < Math.Min(bitmap.Height, title.Bottom); y++)
                for (int x = 0; x < Math.Min(bitmap.Width, 700); x++)
                {
                    Color p = bitmap.GetPixel(x, y);
                    if (p.R < 90 && p.G < 100 && p.B < 110) { blackLeft = Math.Min(blackLeft, x); blackRight = Math.Max(blackRight, x); }
                    if (p.R < 45 && p.G > 70 && p.G < 200 && p.B > 205) blueLeft = Math.Min(blueLeft, x);
                }
            for (int y = subtitle.Top; y < Math.Min(bitmap.Height, subtitle.Bottom); y++)
                for (int x = 0; x < Math.Min(bitmap.Width, 700); x++)
                {
                    Color p = bitmap.GetPixel(x, y);
                    if (Math.Abs(p.R - p.G) < 4 && p.R > 90 && p.R < 200) grayLeft = Math.Min(grayLeft, x);
                }
        }
        Check(blackLeft != int.MaxValue && grayLeft != int.MaxValue && Math.Abs(blackLeft - grayLeft) <= 3 &&
            blueLeft - blackRight >= 8 && blueLeft - blackRight <= 23 && title.Right <= Field<Label>(app, "accentTitle").Left,
            "title and subtitle glyphs align with one normal space at " + scenario + ": black=" + blackLeft + ".." + blackRight +
            " blue=" + blueLeft + " gray=" + grayLeft + " bounds=" + title.Bounds + "/" + Field<Label>(app, "accentTitle").Bounds);
    }
    static bool HasAsteriskColor(Label label, Color desired)
    {
        if (!label.Text.EndsWith("*")) return false;
        using (var bitmap = new Bitmap(label.Width, label.Height))
        {
            label.DrawToBitmap(bitmap, new Rectangle(Point.Empty, bitmap.Size));
            string word = label.Text.Substring(0, label.Text.Length - 1).TrimEnd();
            int end = TextRenderer.MeasureText(word, label.Font, Size.Empty,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width;
            for (int x = Math.Max(0, end - 8); x < Math.Min(bitmap.Width, end + 18); x++)
                for (int y = 0; y < bitmap.Height; y++)
                {
                    Color pixel = bitmap.GetPixel(x, y);
                    int tolerance = desired.R == 156 ? 60 : 15;
                    if (Math.Abs(pixel.R - desired.R) < tolerance && Math.Abs(pixel.G - desired.G) < tolerance &&
                        Math.Abs(pixel.B - desired.B) < tolerance) return true;
                }
        }
        return false;
    }
    [STAThread] static int Main(string[] args)
    {
        try
        {
            Application.EnableVisualStyles();
            using (var app = new SocialVideoCoverHelperApp())
            {
                app.ShowInTaskbar = false; app.StartPosition = FormStartPosition.Manual; app.Location = new Point(-3000, 0); app.Show();
                var bundled = app.GetType().Assembly.GetManifestResourceNames();
                Check(bundled.Contains("fonts.Roboto-Regular.ttf") && bundled.Contains("fonts.Roboto-Bold.ttf") &&
                    Field<Label>(app, "title").Font.FontFamily.Name == "Roboto" &&
                    Field<Label>(app, "inputHeading").Font.FontFamily.Name == "Roboto" &&
                    ((FontFamily)app.GetType().Assembly.GetType("EmbeddedUiFont")
                        .GetField("roboto", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null)).IsStyleAvailable(FontStyle.Bold),
                    "Roboto Regular and Bold are embedded and applied to the UI");
                var textControls = AllControls(app).Where(c => !String.IsNullOrWhiteSpace(c.Text) &&
                    (c is Label || c is TextBox || c is ButtonBase || c is ComboBox)).ToArray();
                Check(textControls.All(c => c.Font.FontFamily.Name == "Roboto"),
                    "all " + textControls.Length + " application text controls use bundled Roboto");
                Directory.CreateDirectory(args[0]);
                foreach (var size in new[] { new Size(1584, 808), new Size(1440, 808), new Size(1420, 808), new Size(1400, 808), new Size(1280, 680), new Size(800, 600), new Size(640, 520) })
                {
                    app.ClientSize = size; Application.DoEvents(); Call(app, "LayoutUi"); Application.DoEvents();
                    var main = Field<Panel>(app, "main"); var footer = Field<Panel>(app, "footer");
                    var source = Field<Panel>(app, "sourceCard"); var preview = Field<Panel>(app, "previewCard"); var cover = Field<Panel>(app, "coverCard");
                    Check(!main.HorizontalScroll.Visible, "no horizontal scrolling " + size);
                    Check(footer.Parent == app && footer.Bottom <= app.ClientSize.Height && footer.Top >= main.Bottom, "Instagram footer remains visible " + size);
                    var instagramText = Field<Label>(app, "instagramTitle"); var target = Field<Label>(app, "estimate");
                    Check(instagramText.Visible && target.Visible && instagramText.Bottom <= target.Top && target.Bottom <= footer.Height, "Instagram target line visible without overlap " + size);
                    Check(!source.Bounds.IntersectsWith(preview.Bounds) && !cover.Bounds.IntersectsWith(preview.Bounds), "cards do not overlap " + size);
                    Check(Field<Button>(app, "create").Right <= footer.Width, "output button fits " + size);
                    var durationSurface = Field<TextBox>(app, "hold").Parent;
                    var secondsAtSize = Field<Label>(app, "secondsLabel");
                    Check(secondsAtSize.Left == durationSurface.Right + 17,
                        "seconds stays attached to Cover duration while resizing " + size);
                    var videoPreview = Field<MediaFoundationPreview>(app, "preview");
                    var playAtSize = Field<Button>(app, "previewPlay");
                    var backAtSize = Field<Button>(app, "skipBack");
                    var forwardAtSize = Field<Button>(app, "skipForward");
                    var dividerAtSize = Field<Control>(app, "previewDivider");
                    var loopAtSize = Field<CheckBox>(app, "previewLoop");
                    int trailingGap = preview.Width >= 544 ? 24 : 12;
                    Check(Math.Abs((playAtSize.Left + playAtSize.Width / 2) - (videoPreview.Left + videoPreview.Width / 2)) <= 1 &&
                        backAtSize.Right + 12 == playAtSize.Left && playAtSize.Right + 12 == forwardAtSize.Left &&
                        forwardAtSize.Right + trailingGap == dividerAtSize.Left && dividerAtSize.Right + trailingGap == loopAtSize.Left,
                        "Play/Pause stays centered on preview and Loop follows the controls " + size);
                    var modes = new[] { Field<RadioButton>(app, "coverVideoMode"), Field<RadioButton>(app, "imageMode"), Field<RadioButton>(app, "compressMode") };
                    var modeBounds = modes.Select(m => m.Bounds).ToArray();
                    foreach (var mode in modes)
                    {
                        mode.Checked = true; Application.DoEvents();
                        bool showInstagram = mode == modes[0];
                        Check(Field<CheckBox>(app, "igLimit").Visible == showInstagram &&
                            Field<Label>(app, "instagramTitle").Visible == showInstagram &&
                            Field<Label>(app, "estimate").Visible == showInstagram,
                            "Instagram limit is shown only for Cover + video at " + size + " in " + mode.Text);
                        Check(modes.Select((m, i) => m.Bounds == modeBounds[i]).All(same => same), "mode buttons keep their bounds when selection changes " + size);
                        int required = TextRenderer.MeasureText(mode.Text, mode.Font, Size.Empty, TextFormatFlags.NoPadding).Width;
                        int available = mode.Width - 12 - (int)(22 * mode.DeviceDpi / 96f) - 10 - 12;
                        Check(mode.Font.Style == FontStyle.Regular && required <= available,
                            "regular mode label fits inside " + mode.Text + " at " + size);
                    }
                    modes[0].Checked = true; Application.DoEvents();
                    if (size.Width == 1280)
                    {
                        main.AutoScrollPosition = new Point(0, 10000); Application.DoEvents();
                        Check(cover.Bottom <= main.ClientSize.Height, "cover controls can scroll fully above footer");
                        main.AutoScrollPosition = Point.Empty; Application.DoEvents();
                    }
                    using (var bitmap = new Bitmap(app.Width, app.Height)) { app.DrawToBitmap(bitmap, new Rectangle(0,0,app.Width,app.Height)); bitmap.Save(Path.Combine(args[0], size.Width + ".png")); }
                }
                app.ClientSize = new Size(1440, 808);
                Call(app, "LayoutUi"); Application.DoEvents();
                CheckHeaderAlignment(app, "1440px");
                Check(!Field<Panel>(app, "main").VerticalScroll.Visible, "1440 design fits without clipped mode buttons");
                Check(Field<Label>(app, "coverDescription").Bottom <= Field<TextBox>(app, "coverTime").Parent.Top &&
                    Field<Label>(app, "fontLabel").Bottom <= Field<Control>(app, "fontSelector").Top,
                    "section captions never cover the upper borders of the time and font inputs");
                var scaleUi = Field<Control>(app, "textScaleUi");
                var separator = Field<Panel>(app, "preferenceSeparator");
                var themeUi = Field<Control>(app, "darkToggle");
                Check(!Field<ComboBox>(app, "textScale").Visible && scaleUi.Bounds == new Rectangle(1084, 20, 140, 48) &&
                    separator.Bounds == new Rectangle(1240, 30, 4, 28) && themeUi.Bounds == new Rectangle(1260, 20, 140, 48),
                    "display preferences match Figma size and spacing");
                using (var selectorImage = new Bitmap(scaleUi.Width, scaleUi.Height))
                {
                    scaleUi.DrawToBitmap(selectorImage, new Rectangle(Point.Empty, selectorImage.Size));
                    Check(selectorImage.GetPixel(30, 4).ToArgb() == Color.White.ToArgb(), "text selector has a white interior");
                }
                scaleUi.GetType().GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(scaleUi, new object[] { EventArgs.Empty });
                var scaleMenu = (ContextMenuStrip)scaleUi.GetType().GetField("ActiveMenu", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(scaleUi);
                Check(scaleMenu != null && scaleMenu.Items.Count == 3, "styled text selector opens the three scale options");
                Check(scaleMenu.Width == scaleUi.Width && Math.Abs(scaleMenu.Height - 98) <= 2 &&
                    scaleMenu.Items[2].Bounds.Bottom <= scaleMenu.Height && scaleMenu.Region != null &&
                    !scaleMenu.Region.IsVisible(0, 0), "Text 100% menu follows Figma 140px rounded dropdown geometry: " + scaleMenu.Size + " / " + scaleUi.Size);
                scaleMenu.Items[0].Select(); Application.DoEvents();
                using (var menuPixels = new Bitmap(scaleMenu.Width, scaleMenu.Height))
                {
                    scaleMenu.DrawToBitmap(menuPixels, new Rectangle(Point.Empty, menuPixels.Size));
                    var row = scaleMenu.Items[0].Bounds;
                    Color hovered = menuPixels.GetPixel(row.Left + 3, row.Top + row.Height / 2);
                    Check(Math.Abs(hovered.R - 239) < 6 && Math.Abs(hovered.G - 243) < 6 &&
                        Math.Abs(hovered.B - 246) < 6, "Text 100% menu highlights its hovered option in #EFF3F6");
                }
                scaleMenu.Items[1].PerformClick(); Application.DoEvents();
                Check(Field<ComboBox>(app, "textScale").Text == "Text 110%" && scaleUi.Visible && scaleUi.Width == 154,
                    "styled text selector applies the chosen text scale");
                Field<ComboBox>(app, "textScale").SelectedIndex = 0; Application.DoEvents();
                themeUi.GetType().GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(themeUi, new object[] { EventArgs.Empty });
                Check(Field<bool>(app, "dark"), "styled theme selector switches to dark mode");
                themeUi.GetType().GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(themeUi, new object[] { EventArgs.Empty });
                Check(!Field<bool>(app, "dark"), "styled theme selector returns to light mode");
                Call(app, "LayoutUi"); Application.DoEvents();
                Check(Field<Panel>(app, "sourceCard").Width == 780, "1440 design keeps 780px configuration panel");
                Check(Field<Panel>(app, "coverCard").Width == 372 && Field<Panel>(app, "textCard").Width == 396 &&
                    Field<Panel>(app, "textCard").Left - Field<Panel>(app, "coverCard").Right == 12,
                    "Figma uses 372px cover settings and 396px cover text with a 12px gap");
                var coverMode = Field<RadioButton>(app, "coverVideoMode");
                using (var selected = new Bitmap(coverMode.Width, coverMode.Height))
                using (var unselected = new Bitmap(coverMode.Width, coverMode.Height))
                {
                    coverMode.Checked = true; Application.DoEvents();
                    coverMode.DrawToBitmap(selected, new Rectangle(Point.Empty, selected.Size));
                    Field<RadioButton>(app, "imageMode").Checked = true; Application.DoEvents();
                    coverMode.DrawToBitmap(unselected, new Rectangle(Point.Empty, unselected.Size));
                    int different = 0;
                    for (int y = 6; y < selected.Height - 6; y++)
                        for (int x = 45; x < selected.Width - 6; x++)
                            if (DarkTextPixel(selected.GetPixel(x, y)) != DarkTextPixel(unselected.GetPixel(x, y))) different++;
                    Check(different < 8, "mode label keeps the same weight when selected and unselected");
                    coverMode.Checked = true; Application.DoEvents();
                }
                Check(Field<Control>(app, "fontSelector").Visible && !Field<ComboBox>(app, "fontChoice").Visible, "cover text uses design styled selector");
                var defaultFontChoice = Field<ComboBox>(app, "fontChoice");
                object defaultFontEntry = defaultFontChoice.SelectedItem;
                string defaultFontPath = defaultFontEntry == null ? "" :
                    (string)defaultFontEntry.GetType().GetField("Path").GetValue(defaultFontEntry);
                Check(defaultFontChoice.Text == "Poppins Bold" && defaultFontEntry != null &&
                    Path.GetFileName(defaultFontPath).Equals("Poppins-Bold.ttf", StringComparison.OrdinalIgnoreCase) &&
                    String.Equals((string)app.GetType().GetMethod("SelectedFontFile", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(app, null),
                        defaultFontPath, StringComparison.OrdinalIgnoreCase),
                    "Poppins Bold is the selected default cover font and output font file");
                Check(Field<Label>(app, "captionPlaceholder").Visible, "empty cover text shows design placeholder");
                var emptyClearButtons = Field<Panel>(app, "sourceCard").Controls.OfType<Button>()
                    .Where(b => (b.Tag as string ?? "").StartsWith("clear-")).ToArray();
                Check(emptyClearButtons.Length == 2 && emptyClearButtons.All(b => !b.Visible),
                    "empty file fields do not show clear icons");
                Call(app, "SyncTimeOverlay");
                var clockWindow = Field<Form>(app, "previewTimeWindow");
                Check(!Field<Label>(app, "previewClock").Visible && clockWindow.Visible && clockWindow.TransparencyKey == Color.Empty,
                    "time appears in a per-pixel transparent window above the video");
                using (var clockImage = (Bitmap)clockWindow.GetType().GetMethod("DrawTime", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(clockWindow, null))
                {
                    int painted = 0;
                    bool pureWhite = true;
                    Color firstTint = Color.Empty;
                    for (int y = 0; y < clockImage.Height; y++) for (int x = 0; x < clockImage.Width; x++)
                    {
                        Color pixel = clockImage.GetPixel(x, y);
                        if (pixel.A == 0) continue;
                        if (pixel.R != pixel.G || pixel.G != pixel.B || (pixel.A == 255 && pixel.R != 255)) { pureWhite = false; if (firstTint == Color.Empty) firstTint = pixel; }
                        painted++;
                    }
                    Check(pureWhite, "time text has white glyphs without pink fringe: " + firstTint);
                    Check(painted > 20 && clockImage.GetPixel(clockImage.Width - 1, 0).A == 0,
                        "time text is visible over a fully transparent background");
                }
                Check(Field<Label>(app, "modePrompt").Font.SizeInPoints >= 11.9f && Field<RadioButton>(app, "coverVideoMode").Font.SizeInPoints >= 10.4f, "mode typography matches 16px prompt and 14px options");
                var requiredFields = new[] { Field<Label>(app, "inputLabel"), Field<Label>(app, "outputLabel"),
                    Field<Label>(app, "timeLabel"), Field<Label>(app, "holdLabel") };
                Check(requiredFields.All(l => HasAsteriskColor(l, Color.FromArgb(255, 98, 56))),
                    "all active required marks paint Figma orange #FF6238");
                Field<RadioButton>(app, "imageMode").Checked = true; Application.DoEvents();
                Check(HasAsteriskColor(Field<Label>(app, "holdLabel"), Color.FromArgb(156, 163, 175)) &&
                    new[] { Field<Label>(app, "inputLabel"), Field<Label>(app, "outputLabel"), Field<Label>(app, "timeLabel") }
                        .All(l => HasAsteriskColor(l, Color.FromArgb(255, 98, 56))),
                    "image mode retains a gray duration mark and orange required fields");
                using (var extractImage = new Bitmap(app.Width, app.Height))
                { app.DrawToBitmap(extractImage, new Rectangle(Point.Empty, extractImage.Size)); extractImage.Save(Path.Combine(args[0], "1440-extract.png")); }
                Field<RadioButton>(app, "compressMode").Checked = true; Application.DoEvents();
                Check(HasAsteriskColor(Field<Label>(app, "holdLabel"), Color.FromArgb(156, 163, 175)) &&
                    HasAsteriskColor(Field<Label>(app, "timeLabel"), Color.FromArgb(156, 163, 175)) &&
                    HasAsteriskColor(Field<Label>(app, "inputLabel"), Color.FromArgb(255, 98, 56)) &&
                    HasAsteriskColor(Field<Label>(app, "outputLabel"), Color.FromArgb(255, 98, 56)),
                    "compression mutes unused marks and keeps file fields orange");
                using (var compressImage = new Bitmap(app.Width, app.Height))
                { app.DrawToBitmap(compressImage, new Rectangle(Point.Empty, compressImage.Size)); compressImage.Save(Path.Combine(args[0], "1440-compress.png")); }
                Field<RadioButton>(app, "coverVideoMode").Checked = true; Application.DoEvents();
                var duration = Field<TextBox>(app, "hold");
                var up = Field<Button>(app, "durationUp"); var down = Field<Button>(app, "durationDown");
                var sizeUp = Field<Button>(app, "sizeUp"); var sizeDown = Field<Button>(app, "sizeDown");
                Check(up.Visible && down.Visible && sizeUp.Visible && sizeDown.Visible && up.GetType().Name == "SpinnerArrow" && sizeUp.GetType().Name == "SpinnerArrow", "both duration and font size show drawn arrow controls");
                using (var arrow = new Bitmap(sizeUp.Width, sizeUp.Height))
                {
                    sizeUp.DrawToBitmap(arrow, new Rectangle(Point.Empty, arrow.Size));
                    int darkPixels = 0;
                    for (int y = 0; y < arrow.Height; y++) for (int x = 0; x < arrow.Width; x++) if (arrow.GetPixel(x, y).R < 120) darkPixels++;
                    Check(darkPixels > 4, "font size up arrow paints visible dark chevron");
                }
                duration.Text = "0.1"; up.PerformClick(); Check(duration.Text == "0.2", "duration increment works in cover video mode");
                down.PerformClick(); down.PerformClick(); Check(duration.Text == "0.1", "duration decrement stops at minimum");
                var seconds = Field<Label>(app, "secondsLabel");
                Check(duration.Parent.Left == 150 && duration.Parent.Width == 140 && duration.Parent.Right + 17 == seconds.Left &&
                    seconds.Left == 307 && seconds.Right == Field<Panel>(app, "coverCard").Width - 16 &&
                    Math.Abs((duration.Parent.Top + duration.Parent.Height / 2) - (seconds.Top + seconds.Height / 2)) <= 1 &&
                    Math.Abs(seconds.Font.SizeInPoints - 10.5F) < .01F && seconds.GetType().Name == "CompactSingleLineLabel" &&
                    Field<TextBox>(app, "coverTime").Parent.Bounds == new Rectangle(132, 84, 228, 40) &&
                    Math.Abs(Field<Label>(app, "timeLabel").Font.SizeInPoints - 12F) < .01F &&
                    Math.Abs(Field<Label>(app, "holdLabel").Font.SizeInPoints - 12F) < .01F,
                    "Cover duration uses the 140px Figma field and keeps seconds aligned inside the card: duration=" +
                    duration.Parent.Bounds + ", seconds=" + seconds.Bounds + ", card=" + Field<Panel>(app, "coverCard").ClientSize);
                var note = Field<Label>(app, "coverNote");
                Check(note.GetType().Name == "RoundedInfoNote" && note.Height == 64,
                    "Cover video uses the rounded 64px information note");
                var fontSizeInput = Field<TextBox>(app, "fontSize");
                Check(fontSizeInput.ForeColor == Color.FromArgb(34, 34, 36),
                    "default Font size value uses Figma #222224");
                var originalCoverTimeText = Field<TextBox>(app, "coverTime").Text;
                var originalDurationText = duration.Text;
                fontSizeInput.Text = "72"; sizeUp.PerformClick(); Check(fontSizeInput.Text == "73", "font size increase arrow works");
                sizeDown.PerformClick(); Check(fontSizeInput.Text == "72", "font size decrease arrow works");
                var limit = Field<CheckBox>(app, "igLimit");
                Check(limit.GetType().Name == "InstagramCheckBox" && limit.Height >= 32 && Field<Label>(app, "estimate").Left == limit.Left + 48, "Instagram option uses 32px checkbox and aligned two-line label");
                var instagramTitle = Field<Label>(app, "instagramTitle");
                bool originalLimit = limit.Checked;
                typeof(Control).GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(instagramTitle, new object[] { EventArgs.Empty });
                typeof(Control).GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(Field<Label>(app, "estimate"), new object[] { EventArgs.Empty });
                Check(limit.Checked == originalLimit && instagramTitle.Cursor == Cursors.Default,
                    "Instagram title and description do not toggle the option");
                typeof(Control).GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(limit, new object[] { EventArgs.Empty }); Application.DoEvents();
                Check(limit.Checked != originalLimit, "only the Instagram checkbox toggles the option");
                typeof(Control).GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(limit, new object[] { EventArgs.Empty }); Application.DoEvents();
                Check(Field<Label>(app, "estimate").Top == Field<Label>(app, "instagramTitle").Bottom + 4,
                    "Instagram description clears the full title line");
                Check(limit.Width == 32 && !limit.Bounds.IntersectsWith(Field<Label>(app, "estimate").Bounds), "Instagram checkbox cannot paint over target text");
                var stableControls = new Control[] { Field<TextBox>(app, "coverTime"), duration, fontSizeInput,
                    Field<Control>(app, "fontSelector"), Field<Label>(app, "textEmblem"),
                    Field<Label>(app, "previewClock"), up, down, sizeUp, sizeDown };
                var originalBounds = stableControls.Select(c => c.Bounds).ToArray();
                var originalFontSizes = stableControls.Select(c => c.Font.SizeInPoints).ToArray();
                var fontSelector = Field<Control>(app, "fontSelector");
                var fontSearch = fontSelector.Controls.OfType<TextBox>().Single();
                var fontSearchBounds = fontSearch.Bounds;
                var originalFontSizeText = fontSizeInput.Text;
                var originalFontChoiceText = Field<ComboBox>(app, "fontChoice").Text;
                Action<string> checkStable = mode => {
                    for (int i = 0; i < stableControls.Length; ++i)
                        Check(stableControls[i].Bounds == originalBounds[i] && Math.Abs(stableControls[i].Font.SizeInPoints - originalFontSizes[i]) < .01F,
                            mode + " keeps position and font size of " + stableControls[i].GetType().Name + " #" + i);
                    Check(fontSearch.Bounds == fontSearchBounds && Math.Abs(fontSearch.Font.SizeInPoints - fontSelector.Font.SizeInPoints) < .01F,
                        mode + " keeps the same font and text inset in enabled and disabled font selector");
                };
                Field<RadioButton>(app, "imageMode").Checked = true; Application.DoEvents();
                Check(Field<Panel>(app, "textCard").Visible && Field<Panel>(app, "textCard").Enabled && Field<TextBox>(app, "caption").Enabled, "image mode keeps text card in place and enables image captions");
                Check(Field<Label>(app, "coverNote").TextAlign == ContentAlignment.MiddleLeft, "hint text is vertically centered in image mode");
                Check(Field<Label>(app, "coverNote").Height == 48 && Field<Label>(app, "coverNote").Top == 217,
                    "image mode uses the rounded 48px information note");
                Check(Field<Label>(app, "captionPlaceholder").Visible, "image mode retains cover text placeholder");
                var placeholder = Field<Label>(app, "captionPlaceholder");
                var disabledCaption = placeholder.Parent.Controls.Cast<Control>().First(c => c.GetType().Name == "DisabledField");
                Check(placeholder.Parent.Controls.GetChildIndex(placeholder) < placeholder.Parent.Controls.GetChildIndex(disabledCaption), "cover text placeholder stays above field fill");
                checkStable("image mode");
                Check(Field<TextBox>(app, "coverTime").Enabled && !Field<TextBox>(app, "hold").Enabled, "image mode only enables cover time");
                Check(duration.Parent.Controls.Cast<Control>().Any(c => c.GetType().Name == "DisabledField" && c.Visible), "disabled duration covers native white field");
                var disabledDuration = duration.Parent.Controls.Cast<Control>().First(c => c.GetType().Name == "DisabledField");
                Check((string)disabledDuration.GetType().GetField("DisplayText").GetValue(disabledDuration) == "-" &&
                    duration.Text == "-" &&
                    (Color)duration.Parent.GetType().GetField("BorderColor").GetValue(duration.Parent) == Color.FromArgb(225, 225, 225),
                    "Extract cover displays a gray dash in disabled Cover duration");
                using (var disabledFieldPixels = new Bitmap(duration.Parent.Width, duration.Parent.Height))
                {
                    duration.Parent.DrawToBitmap(disabledFieldPixels, new Rectangle(Point.Empty, disabledFieldPixels.Size));
                    Color corner = disabledFieldPixels.GetPixel(0, 0);
                    Color middle = disabledFieldPixels.GetPixel(disabledFieldPixels.Width / 2, disabledFieldPixels.Height / 2);
                    Check(corner.ToArgb() != Color.FromArgb(233, 237, 242).ToArgb() &&
                        Math.Abs(middle.R - 233) < 3 && Math.Abs(middle.G - 237) < 3 && Math.Abs(middle.B - 242) < 3,
                        "disabled Cover duration paints an 8px rounded fill instead of square corners");
                }
                Check(!Field<TextBox>(app, "caption").Parent.Controls.Cast<Control>().Any(c => c.GetType().Name == "DisabledField" && c.Visible), "image caption remains editable");
                Check(Field<Label>(app, "outputLabel").Text == "Save image as *", "image output label");
                Check(Field<Button>(app, "create").Text == "Extract cover", "image primary action matches Figma copy");
                using (var imageModeShot = new Bitmap(app.Width, app.Height)) { app.DrawToBitmap(imageModeShot, new Rectangle(0, 0, app.Width, app.Height)); imageModeShot.Save(Path.Combine(args[0], "image-mode.png")); }
                // Reproduce switching modes while the empty Type field owns
                // focus; the disabled placeholder must remain visible and
                // must not be replaced by a differently-positioned label.
                Field<TextBox>(app, "caption").Focus();
                Field<RadioButton>(app, "compressMode").Checked = true;
                var mutedCaption = Field<TextBox>(app, "caption").Parent.Controls.Cast<Control>()
                    .First(c => c.GetType().Name == "DisabledField");
                Check((string)mutedCaption.GetType().GetField("DisplayText").GetValue(mutedCaption) == "Type....",
                    "disabled cover text retains its placeholder");
                Check(Field<Panel>(app, "coverCard").Enabled && Field<Panel>(app, "textCard").Enabled &&
                    !Field<TextBox>(app, "coverTime").Enabled && Field<TextBox>(app, "caption").ReadOnly,
                    "compression keeps cards in place and makes cover text read-only");
                Check(Field<Label>(app, "coverNote").Height == 48 && Field<Label>(app, "coverNote").Top == 217,
                    "compression uses the rounded 48px disabled information note");
                var disabledTime = Field<TextBox>(app, "coverTime").Parent.Controls.Cast<Control>().First(c => c.GetType().Name == "DisabledField");
                Check(disabledTime.Visible && disabledTime.GetType().GetField("OverlayIcon").GetValue(disabledTime) != null, "compress mode paints clock on disabled cover time field");
                Check((string)disabledTime.GetType().GetField("DisplayText").GetValue(disabledTime) == "-" &&
                    (string)disabledDuration.GetType().GetField("DisplayText").GetValue(disabledDuration) == "-" &&
                    Field<TextBox>(app, "coverTime").Text == "-" && duration.Text == "-",
                    "Compress video displays dashes in disabled Cover time and Cover duration");
                var disabledSize = fontSizeInput.Parent.Controls.Cast<Control>().First(c => c.GetType().Name == "DisabledField");
                Check(fontSizeInput.ReadOnly && fontSizeInput.Visible && !disabledSize.Visible &&
                    fontSearch.Visible && fontSearch.ReadOnly && fontSearch.Bounds == fontSearchBounds &&
                    fontSizeInput.Text == "-" && fontSearch.Text == "-",
                    "Compress video keeps the native Size and Font text renderers in place");
                var captionInput = Field<TextBox>(app, "caption");
                var captionHint = Field<Label>(app, "captionPlaceholder");
                Check(captionInput.ReadOnly && captionInput.Visible && !mutedCaption.Visible && captionHint.Visible &&
                    captionHint.ForeColor == Color.FromArgb(225, 225, 225) &&
                    captionInput.Parent.BackColor == Color.FromArgb(233, 237, 242),
                    "Compress video keeps Type in place with Figma disabled colors");
                Check(Field<Panel>(app, "textCard").BackColor == Color.FromArgb(239, 243, 246) &&
                    (Color)captionInput.Parent.GetType().GetField("BorderColor").GetValue(captionInput.Parent) == Color.FromArgb(225, 225, 225) &&
                    (Color)fontSizeInput.Parent.GetType().GetField("BorderColor").GetValue(fontSizeInput.Parent) == Color.FromArgb(225, 225, 225) &&
                    (Color)Field<Control>(app, "fontSelector").GetType().GetField("DisabledBorderColor").GetValue(Field<Control>(app, "fontSelector")) == Color.FromArgb(225, 225, 225),
                    "Compress video matches Figma Cover text card and field colors");
                Check(Field<Control>(app, "colorSelector").GetType().GetField("DisabledDisplayText").GetValue(Field<Control>(app, "colorSelector")).ToString() == "-" &&
                    Field<Control>(app, "positionSelector").GetType().GetField("DisabledDisplayText").GetValue(Field<Control>(app, "positionSelector")).ToString() == "-",
                    "Compress video uses Figma dash values for disabled Color and Position");
                checkStable("compression mode");
                using (var compressShot = new Bitmap(app.Width, app.Height)) { app.DrawToBitmap(compressShot, new Rectangle(0, 0, app.Width, app.Height)); compressShot.Save(Path.Combine(args[0], "compress-mode.png")); }
                Field<RadioButton>(app, "coverVideoMode").Checked = true;
                Check(Field<Panel>(app, "coverCard").Enabled && Field<Panel>(app, "textCard").Enabled, "cover mode restores controls");
                Check(Field<Label>(app, "coverNote").TextAlign == ContentAlignment.MiddleLeft && Field<Label>(app, "previewClock").BackColor == Color.Transparent,
                    "cover hint centers text and preview clock has no opaque background");
                Check(duration.Enabled && duration.Parent.Enabled && up.Enabled && down.Enabled, "cover duration unlocks after switching from compression");
                Check(!captionInput.ReadOnly && !fontSizeInput.ReadOnly && !fontSearch.ReadOnly,
                    "cover mode restores Type, Size and Font editing without replacing their text controls");
                Check(fontSizeInput.Text == originalFontSizeText && fontSearch.Text == originalFontChoiceText,
                    "cover mode restores the Size and Font values hidden by compression");
                Check(Field<TextBox>(app, "coverTime").Text == originalCoverTimeText && duration.Text == originalDurationText,
                    "cover mode restores Cover time and Cover duration values hidden by disabled states");
                checkStable("restored cover mode");
                Field<RadioButton>(app, "imageMode").Checked = true;
                Field<RadioButton>(app, "coverVideoMode").Checked = true;
                Check(duration.Enabled && duration.Parent.Enabled && up.Enabled && down.Enabled, "cover duration unlocks after switching from image export");
                duration.Text = "0.1"; up.PerformClick(); Check(duration.Text == "0.2", "restored cover duration arrows adjust value");
                app.ClientSize = new Size(1440, 808);
                foreach (int scaleIndex in new[] { 1, 2 })
                {
                    Field<ComboBox>(app, "textScale").SelectedIndex = scaleIndex;
                    Application.DoEvents();
                    var scaledCover = Field<Panel>(app, "coverCard");
                    var scaledText = Field<Panel>(app, "textCard");
                    var scaledSeconds = Field<Label>(app, "secondsLabel");
                    var scaledDuration = Field<TextBox>(app, "hold").Parent;
                    var scaledColor = Field<Control>(app, "colorSelector");
                    var scaledPosition = Field<Control>(app, "positionSelector");
                    var scaledSize = Field<TextBox>(app, "fontSize").Parent;
                    Check(scaledSeconds.Right <= scaledCover.Width - 12 && scaledSeconds.Left > scaledDuration.Right &&
                        scaledColor.Left >= 0 && scaledColor.Right <= scaledColor.Parent.Width &&
                        scaledPosition.Left >= scaledColor.Right && scaledPosition.Right <= scaledPosition.Parent.Width &&
                        scaledSize.Left >= scaledPosition.Right && scaledSize.Right <= scaledSize.Parent.Width,
                        "Text " + (scaleIndex == 1 ? "110%" : "120%") + " keeps seconds and all Cover text controls inside their cards: " +
                        "cover=" + scaledCover.Width + " duration=" + scaledDuration.Bounds + " seconds=" + scaledSeconds.Bounds +
                        " style=" + scaledColor.Parent.Width + " color=" + scaledColor.Bounds + " position=" + scaledPosition.Bounds + " size=" + scaledSize.Bounds);
                    Check(!scaledColor.Bounds.IntersectsWith(scaledPosition.Bounds) &&
                        !scaledPosition.Bounds.IntersectsWith(scaledSize.Bounds),
                        "Text " + (scaleIndex == 1 ? "110%" : "120%") + " keeps Color, Position and Size from overlapping");
                    Check(Field<Panel>(app, "main").AutoScrollPosition.Y == 0 && Field<Panel>(app, "sourceCard").Top >= 0,
                        "Text " + (scaleIndex == 1 ? "110%" : "120%") + " returns the upper Input & Output content to view");
                    var scaledMain = Field<Panel>(app, "main");
                    int farthestRight = scaledMain.Controls.Cast<Control>().Where(c => c.Visible).Max(c => c.Right);
                    Check(!scaledMain.HorizontalScroll.Visible,
                        "Text " + (scaleIndex == 1 ? "110%" : "120%") + " uses vertical scrolling only: client=" +
                        scaledMain.ClientSize + " display=" + scaledMain.DisplayRectangle + " min=" + scaledMain.AutoScrollMinSize +
                        " farthestRight=" + farthestRight);
                    using (var scaledShot = new Bitmap(app.Width, app.Height))
                    {
                        app.DrawToBitmap(scaledShot, new Rectangle(Point.Empty, scaledShot.Size));
                        scaledShot.Save(Path.Combine(args[0], scaleIndex == 1 ? "1440-text-110.png" : "1440-text-120.png"));
                    }
                }
                Field<ComboBox>(app, "textScale").SelectedIndex = 2; app.ClientSize = new Size(800, 600); Application.DoEvents();
                CheckHeaderAlignment(app, "800px with 120 percent text");
                Check(!Field<Panel>(app, "main").HorizontalScroll.Visible, "120 percent text fits narrow window");
                Check(Field<Label>(app, "estimate").Visible && Field<Label>(app, "estimate").Bottom <= Field<Panel>(app, "footer").Height, "Instagram target remains visible at 120 percent text");
                var scaledBounds = stableControls.Select(c => c.Bounds).ToArray();
                var scaledFonts = stableControls.Select(c => c.Font.SizeInPoints).ToArray();
                foreach (var mode in new[] { "imageMode", "compressMode", "coverVideoMode" })
                {
                    Field<RadioButton>(app, mode).Checked = true; Application.DoEvents();
                    Check(stableControls.Select((c, i) => c.Bounds == scaledBounds[i] && Math.Abs(c.Font.SizeInPoints - scaledFonts[i]) < .01F).All(same => same),
                        mode + " keeps positions and font sizes at 120 percent text");
                    Check(Math.Abs(fontSearch.Font.SizeInPoints - fontSelector.Font.SizeInPoints) < .01F && fontSearch.Left == 12,
                        mode + " keeps font selector typography aligned at 120 percent text");
                }
                using (var b = new Bitmap(app.Width, app.Height)) { app.DrawToBitmap(b, new Rectangle(0,0,app.Width,app.Height)); b.Save(Path.Combine(args[0], "800-large-text.png")); }
                Check(Field<Button>(app, "previewPlay").AccessibleName.StartsWith("Paused"), "initial playback state is paused");
                var colorSelectorBounds = Field<Control>(app, "colorSelector").Bounds;
                var colorEmblemBounds = Field<Control>(app, "colorEmblem").Bounds;
                var positionSelectorBounds = Field<Control>(app, "positionSelector").Bounds;
                var positionEmblemBounds = Field<Control>(app, "positionEmblem").Bounds;
                Check(colorEmblemBounds.Right <= colorSelectorBounds.Left &&
                    positionEmblemBounds.Right <= positionSelectorBounds.Left,
                    "Cover text emblems do not cover selector left borders");
                Field<ComboBox>(app, "textScale").SelectedIndex = 0;
                foreach (var mode in new[] { "coverVideoMode", "imageMode", "compressMode" })
                {
                    Field<RadioButton>(app, mode).Checked = true;
                    var coverCard = Field<Panel>(app, "coverCard");
                    var textCard = Field<Panel>(app, "textCard");
                    var coverTime = Field<TextBox>(app, "coverTime");
                    var noteColor = Field<Label>(app, "coverNote").BackColor;
                    var coverTimeValue = coverTime.Text;
                    var durationValue = duration.Text;
                    Call(app, "BeginWork"); Application.DoEvents();
                    Check(!coverCard.Enabled && !textCard.Enabled &&
                        coverCard.BackColor == Color.FromArgb(239, 243, 246) && textCard.BackColor == coverCard.BackColor &&
                        coverTime.Parent.BackColor == Color.FromArgb(233, 237, 242) && duration.Parent.BackColor == coverTime.Parent.BackColor &&
                        captionHint.BackColor == coverTime.Parent.BackColor &&
                        Field<Label>(app, "coverNote").ForeColor == Color.FromArgb(156, 163, 175) &&
                        Field<Label>(app, "coverNote").BackColor == coverTime.Parent.BackColor &&
                        coverTime.Text == coverTimeValue && duration.Text == durationValue,
                        mode + " locks both cover cards and applies their disabled palette without changing export values");
                    Call(app, "EndWork"); Application.DoEvents();
                    Check(coverCard.Enabled && textCard.Enabled &&
                        Field<Label>(app, "coverNote").BackColor == noteColor &&
                        coverTime.Enabled == (mode != "compressMode") &&
                        duration.Enabled == (mode == "coverVideoMode"),
                        mode + " restores its own field states and note palette after export");
                }
                Field<RadioButton>(app, "compressMode").Checked = true;
                var compressionNote = Field<Label>(app, "coverNote");
                var noteBeforeExport = RenderPixels(compressionNote);
                var hintBeforeExport = RenderPixels(captionHint);
                Call(app, "BeginWork"); Application.DoEvents();
                Check(!compressionNote.Enabled && !captionHint.Enabled &&
                    noteBeforeExport.SequenceEqual(RenderPixels(compressionNote)) &&
                    hintBeforeExport.SequenceEqual(RenderPixels(captionHint)),
                    "starting compression preserves the disabled note and Type placeholder appearance");
                var dialog = Field<Form>(app, "exportDialog"); Check(dialog.Visible, "export progress dialog shown");
                Check(AllControls(dialog).Where(c => !String.IsNullOrWhiteSpace(c.Text) &&
                    (c is Label || c is TextBox || c is ButtonBase)).All(c => c.Font.FontFamily.Name == "Roboto"),
                    "progress dialog text uses bundled Roboto");
                var titleBar = Field<Panel>(dialog, "titleBar");
                var popupClose = Field<Control>(dialog, "closeButton");
                var track = Field<Control>(dialog, "progressTrack");
                var progressMessage = Field<Label>(dialog, "message");
                var progressDestination = Field<Label>(dialog, "destination");
                Check(titleBar.BackColor == Color.FromArgb(230, 243, 255) && dialog.BackColor == Color.FromArgb(249, 252, 255) &&
                    popupClose.Text.Length == 0 && popupClose.Bounds == new Rectangle(431, 10, 20, 20) && titleBar.Height == 40 && dialog.Region != null,
                    "Outputting dialog uses Figma colors, rounded outline and an icon-only close button");
                Check((GetClassLongPtr(dialog.Handle, -26).ToInt64() & 0x00020000) != 0,
                    "Outputting dialog enables the Windows drop shadow");
                int descenderHeight = TextRenderer.MeasureText("Compressing gyp... 60%", progressMessage.Font,
                    Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Height;
                Check(progressMessage.Height >= descenderHeight && progressDestination.Height >= descenderHeight &&
                    progressMessage.TextAlign == ContentAlignment.MiddleLeft && progressDestination.TextAlign == ContentAlignment.MiddleLeft,
                    "Outputting text boxes preserve Roboto descenders");
                var progressSource = Field<ProgressBar>(app, "progress");
                progressSource.Style = ProgressBarStyle.Continuous; progressSource.Value = 55;
                Field<Label>(app, "status").Text = "Processing video...55%";
                typeof(System.Windows.Forms.Timer).GetMethod("OnTick", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(Field<System.Windows.Forms.Timer>(dialog, "timer"), new object[] { EventArgs.Empty });
                using (var progressImage = new Bitmap(track.Width, track.Height))
                {
                    track.DrawToBitmap(progressImage, new Rectangle(Point.Empty, progressImage.Size));
                    Check(progressImage.GetPixel(100, 8).ToArgb() == Color.FromArgb(8, 122, 255).ToArgb() &&
                        progressImage.GetPixel(350, 8).ToArgb() == Color.FromArgb(209, 213, 219).ToArgb(),
                        "progress track paints the design's blue fill and rounded gray rail");
                }
                using (var popupImage = new Bitmap(dialog.Width, dialog.Height))
                { dialog.DrawToBitmap(popupImage, new Rectangle(Point.Empty, popupImage.Size)); popupImage.Save(Path.Combine(args[0], "outputting.png")); }
                typeof(Control).GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(popupClose, new object[] { EventArgs.Empty }); Application.DoEvents();
                Check(Field<bool>(app, "cancelRequested") && !dialog.IsDisposed, "progress close requests cancellation");
                Call(app, "EndWork"); Check(Field<Form>(app, "exportDialog") == null, "progress dialog cleaned up");
                var doneType = typeof(SocialVideoCoverHelperApp).Assembly.GetType("ExportDialog");
                using (var donePopup = (Form)Activator.CreateInstance(doneType,
                    new object[] { app, null, null, @"C:\Demo\Exports\sample-rendered-video.mp4", null, false, true }))
                {
                    donePopup.Show(app); Application.DoEvents();
                    Check(donePopup.Region != null && Field<Panel>(donePopup, "titleBar").BackColor == Color.FromArgb(230, 243, 255) &&
                        Field<Control>(donePopup, "closeButton").Text.Length == 0 &&
                        Field<Control>(donePopup, "progressTrack").Parent == null &&
                        Field<Label>(donePopup, "destination").Text.StartsWith("Done - "),
                        "Done dialog follows the same rounded design and has no progress rail");
                    var doneMessage = Field<Label>(donePopup, "message");
                    var doneDestination = Field<Label>(donePopup, "destination");
                    Check(doneMessage.Height >= descenderHeight && doneDestination.Height >= descenderHeight,
                        "Done dialog text boxes preserve Roboto descenders");
                    using (var doneImage = new Bitmap(donePopup.Width, donePopup.Height))
                    { donePopup.DrawToBitmap(doneImage, new Rectangle(Point.Empty, doneImage.Size)); doneImage.Save(Path.Combine(args[0], "done.png")); }
                    Field<Button>(donePopup, "action").PerformClick();
                    Check(donePopup.IsDisposed, "Done dialog closes through its OK button");
                }
                Field<Button>(app, "cancel").PerformClick(); Check(app.IsDisposed, "idle Cancel closes app");
            }
            // Windows can enlarge text without enlarging the client area. Reproduce
            // the laptop case at the same 1440px-wide viewport.
            using (var laptop = new SocialVideoCoverHelperApp())
            {
                laptop.ShowInTaskbar = false; laptop.StartPosition = FormStartPosition.Manual;
                laptop.Location = new Point(-3000, 0); laptop.Show(); laptop.ClientSize = new Size(1440, 808);
                var fonts = Field<System.Collections.Generic.Dictionary<Control, Font>>(laptop, "baseFonts");
                foreach (var control in fonts.Keys.ToArray())
                {
                    Font original = fonts[control];
                    fonts[control] = new Font(original.FontFamily, original.SizeInPoints * 1.25f, original.Style);
                }
                Call(laptop, "ApplyTextScale"); Application.DoEvents();
                Check(Field<Label>(laptop, "coverDescription").Bottom <= Field<TextBox>(laptop, "coverTime").Parent.Top &&
                    Field<Label>(laptop, "fontLabel").Bottom <= Field<Control>(laptop, "fontSelector").Top,
                    "input upper borders remain clear with enlarged system text");
                var source = Field<Panel>(laptop, "sourceCard");
                var prompt = Field<Label>(laptop, "modePrompt");
                var modes = new[] { Field<RadioButton>(laptop, "coverVideoMode"), Field<RadioButton>(laptop, "imageMode"), Field<RadioButton>(laptop, "compressMode") };
                Check(modes.All(m => m.Top == modes[0].Top && m.Right <= source.Width && m.Bottom <= source.Height),
                    "three mode buttons stay on one complete row with enlarged system text");
                Check(!prompt.Bounds.IntersectsWith(modes[0].Bounds) &&
                    TextRenderer.MeasureText(prompt.Text, prompt.Font, Size.Empty, TextFormatFlags.NoPadding).Width <= prompt.Width,
                    "mode prompt remains legible without covering the buttons");
                foreach (var browse in source.Controls.OfType<Button>().Where(b => (string)b.Tag == "browse"))
                    Check(TextRenderer.MeasureText(browse.Text, browse.Font, Size.Empty, TextFormatFlags.NoPadding).Width + 44 <= browse.Width,
                        "Browse label and icon fit the button with enlarged system text");
                var cover = Field<Panel>(laptop, "coverCard");
                var durationLabel = Field<Label>(laptop, "holdLabel");
                Check(TextRenderer.MeasureText(durationLabel.Text, durationLabel.Font, Size.Empty, TextFormatFlags.NoPadding).Width <= durationLabel.Width &&
                    durationLabel.Right <= Field<TextBox>(laptop, "hold").Parent.Left,
                    "Cover duration label remains whole and clear of its input");
                var coverNote = Field<Label>(laptop, "coverNote");
                Check(coverNote.Bottom <= cover.Height && coverNote.Top >= Field<TextBox>(laptop, "hold").Parent.Bottom,
                    "Cover hint stays within its card below the duration field");
                Check(TextRenderer.MeasureText(coverNote.Text, coverNote.Font,
                    new Size(coverNote.Width - coverNote.Padding.Horizontal, int.MaxValue),
                    TextFormatFlags.WordBreak | TextFormatFlags.NoPadding).Height <= coverNote.Height,
                    "Cover hint text fits vertically with enlarged system text");
                var outputField = Field<TextBox>(laptop, "output").Parent;
                var stableModeBounds = modes.Select(m => m.Bounds).ToArray();
                var stableOutputBounds = outputField.Bounds;
                foreach (var mode in modes)
                {
                    mode.Checked = true; Application.DoEvents();
                    Check(modes.Select((m, i) => m.Bounds == stableModeBounds[i]).All(unchanged => unchanged) &&
                        outputField.Bounds == stableOutputBounds,
                        "mode and file controls keep their positions with enlarged system text: " + mode.Text);
                }
                modes[0].Checked = true; Application.DoEvents();
                var instagram = Field<Label>(laptop, "instagramTitle");
                var estimate = Field<Label>(laptop, "estimate");
                Check(TextRenderer.MeasureText(instagram.Text, instagram.Font, Size.Empty, TextFormatFlags.NoPadding).Height <= instagram.Height &&
                    instagram.Bottom < estimate.Top && estimate.Bottom <= Field<Panel>(laptop, "footer").Height,
                    "footer title and description show their full lines with enlarged system text");
                using (var bmp = new Bitmap(laptop.Width, laptop.Height))
                { laptop.DrawToBitmap(bmp, new Rectangle(Point.Empty, bmp.Size)); bmp.Save(Path.Combine(args[0], "1440-enlarged-system-text.png")); }
                laptop.Close();
            }
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }
}
