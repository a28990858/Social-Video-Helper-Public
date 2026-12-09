using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

// MFPlay owns the video HWND, so draw the clock in a click-through layered
// window. Per-pixel alpha keeps both the background and the glyph edges free
// of the magenta fringe produced by TransparencyKey/ColorKey rendering.
internal sealed class PreviewTimeWindow : Form
{
    const int WsExNoActivate = 0x08000000, WsExTransparent = 0x00000020, WsExToolWindow = 0x00000080, WsExLayered = 0x00080000;
    const byte BlendSourceOver = 0, AlphaFromSource = 1;
    const uint UlwAlpha = 2;
    string timeText = "00:00:00.0 / 00:00:00.0";
    public string TimeText { get { return timeText; } set { if (timeText == value) return; timeText = value; UpdateOverlay(); } }
    [StructLayout(LayoutKind.Sequential)] struct NativePoint { public int X, Y; public NativePoint(int x, int y) { X = x; Y = y; } }
    [StructLayout(LayoutKind.Sequential)] struct NativeSize { public int Width, Height; public NativeSize(int width, int height) { Width = width; Height = height; } }
    [StructLayout(LayoutKind.Sequential, Pack = 1)] struct BlendFunction { public byte Operation, Flags, ConstantAlpha, AlphaFormat; }
    [StructLayout(LayoutKind.Sequential)] struct BitmapInfoHeader
    {
        public uint Size; public int Width, Height; public ushort Planes, BitCount;
        public uint Compression, SizeImage; public int XPelsPerMeter, YPelsPerMeter; public uint ClrUsed, ClrImportant;
    }
    [StructLayout(LayoutKind.Sequential)] struct BitmapInfo { public BitmapInfoHeader Header; public uint Color; }
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr window);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr window, IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr dc, ref BitmapInfo info, uint usage, out IntPtr bits, IntPtr section, uint offset);
    [DllImport("user32.dll", SetLastError = true)] static extern bool UpdateLayeredWindow(IntPtr window, IntPtr screenDc,
        ref NativePoint destination, ref NativeSize size, IntPtr sourceDc, ref NativePoint origin,
        uint colorKey, ref BlendFunction blend, uint flags);
    public PreviewTimeWindow()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None;
    }
    protected override bool ShowWithoutActivation { get { return true; } }
    protected override CreateParams CreateParams
    {
        get { var p = base.CreateParams; p.ExStyle |= WsExNoActivate | WsExTransparent | WsExToolWindow | WsExLayered; return p; }
    }
    protected override void OnShown(EventArgs e) { base.OnShown(e); UpdateOverlay(); }
    protected override void OnSizeChanged(EventArgs e) { base.OnSizeChanged(e); UpdateOverlay(); }
    protected override void OnLocationChanged(EventArgs e) { base.OnLocationChanged(e); UpdateOverlay(); }
    protected override void OnFontChanged(EventArgs e) { base.OnFontChanged(e); UpdateOverlay(); }

    internal Bitmap DrawTime()
    {
        var image = new Bitmap(Math.Max(1, Width), Math.Max(1, Height), PixelFormat.Format32bppPArgb);
        using (Graphics graphics = Graphics.FromImage(image))
        using (var brush = new SolidBrush(Color.FromArgb(255, 255, 255)))
        using (var format = new StringFormat(StringFormat.GenericTypographic))
        {
            graphics.Clear(Color.Transparent);
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            format.Alignment = StringAlignment.Near;
            format.LineAlignment = StringAlignment.Center;
            format.FormatFlags |= StringFormatFlags.NoWrap;
            graphics.DrawString(TimeText, Font, brush, new RectangleF(0, 0, image.Width, image.Height), format);
        }
        return image;
    }
    void UpdateOverlay()
    {
        if (IsDisposed || !IsHandleCreated || Width <= 0 || Height <= 0) return;
        using (Bitmap image = DrawTime())
        {
            var info = new BitmapInfo { Header = new BitmapInfoHeader {
                Size = (uint)Marshal.SizeOf(typeof(BitmapInfoHeader)), Width = image.Width, Height = -image.Height,
                Planes = 1, BitCount = 32
            } };
            IntPtr screen = GetDC(IntPtr.Zero), memory = IntPtr.Zero, dib = IntPtr.Zero, old = IntPtr.Zero;
            try
            {
                memory = CreateCompatibleDC(screen);
                IntPtr pixels;
                dib = CreateDIBSection(screen, ref info, 0, out pixels, IntPtr.Zero, 0);
                if (memory == IntPtr.Zero || dib == IntPtr.Zero) return;
                var data = image.LockBits(new Rectangle(0, 0, image.Width, image.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
                try
                {
                    byte[] bytes = new byte[Math.Abs(data.Stride) * image.Height];
                    Marshal.Copy(data.Scan0, bytes, 0, bytes.Length);
                    Marshal.Copy(bytes, 0, pixels, bytes.Length);
                }
                finally { image.UnlockBits(data); }
                old = SelectObject(memory, dib);
                var destination = new NativePoint(Left, Top);
                var size = new NativeSize(image.Width, image.Height);
                var origin = new NativePoint(0, 0);
                var blend = new BlendFunction { Operation = BlendSourceOver, ConstantAlpha = 255, AlphaFormat = AlphaFromSource };
                if (!UpdateLayeredWindow(Handle, screen, ref destination, ref size, memory, ref origin, 0, ref blend, UlwAlpha))
                    throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
            }
            finally
            {
                if (old != IntPtr.Zero) SelectObject(memory, old);
                if (dib != IntPtr.Zero) DeleteObject(dib);
                if (memory != IntPtr.Zero) DeleteDC(memory);
                if (screen != IntPtr.Zero) ReleaseDC(IntPtr.Zero, screen);
            }
        }
    }
}

// MFPlay paints directly into its HWND and can overwrite child controls between
// animation ticks. Keep Loading in a separate per-pixel-alpha owned window so
// the native video renderer can never erase an animation frame.
internal sealed class PreviewLoadingWindow : Form
{
    const int WsExNoActivate = 0x08000000, WsExTransparent = 0x00000020, WsExToolWindow = 0x00000080, WsExLayered = 0x00080000;
    const byte BlendSourceOver = 0, AlphaFromSource = 1;
    const uint UlwAlpha = 2;
    readonly System.Windows.Forms.Timer animation = new System.Windows.Forms.Timer { Interval = 50 };
    readonly Font loadingFont = EmbeddedUiFont.Create(15F);
    float angle;
    internal float AnimationAngle { get { return angle; } }
    [StructLayout(LayoutKind.Sequential)] struct NativePoint { public int X, Y; public NativePoint(int x, int y) { X = x; Y = y; } }
    [StructLayout(LayoutKind.Sequential)] struct NativeSize { public int Width, Height; public NativeSize(int width, int height) { Width = width; Height = height; } }
    [StructLayout(LayoutKind.Sequential, Pack = 1)] struct BlendFunction { public byte Operation, Flags, ConstantAlpha, AlphaFormat; }
    [StructLayout(LayoutKind.Sequential)] struct BitmapInfoHeader
    {
        public uint Size; public int Width, Height; public ushort Planes, BitCount;
        public uint Compression, SizeImage; public int XPelsPerMeter, YPelsPerMeter; public uint ClrUsed, ClrImportant;
    }
    [StructLayout(LayoutKind.Sequential)] struct BitmapInfo { public BitmapInfoHeader Header; public uint Color; }
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr window);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr window, IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr dc, ref BitmapInfo info, uint usage, out IntPtr bits, IntPtr section, uint offset);
    [DllImport("user32.dll", SetLastError = true)] static extern bool UpdateLayeredWindow(IntPtr window, IntPtr screenDc,
        ref NativePoint destination, ref NativeSize size, IntPtr sourceDc, ref NativePoint origin,
        uint colorKey, ref BlendFunction blend, uint flags);
    internal PreviewLoadingWindow()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None;
        animation.Tick += delegate { angle = (angle + 18F) % 360F; UpdateOverlay(); };
    }
    protected override bool ShowWithoutActivation { get { return true; } }
    protected override CreateParams CreateParams
    {
        get { var p = base.CreateParams; p.ExStyle |= WsExNoActivate | WsExTransparent | WsExToolWindow | WsExLayered; return p; }
    }
    internal void StartAnimation()
    {
        if (!animation.Enabled) { angle = 0; animation.Start(); }
        UpdateOverlay();
    }
    internal void StopAnimation()
    {
        animation.Stop();
        if (Visible) Hide();
    }
    protected override void OnShown(EventArgs e) { base.OnShown(e); UpdateOverlay(); }
    protected override void OnSizeChanged(EventArgs e) { base.OnSizeChanged(e); UpdateOverlay(); }
    protected override void OnLocationChanged(EventArgs e) { base.OnLocationChanged(e); UpdateOverlay(); }
    internal Bitmap DrawLoading()
    {
        var image = new Bitmap(Math.Max(1, Width), Math.Max(1, Height), PixelFormat.Format32bppPArgb);
        using (Graphics graphics = Graphics.FromImage(image))
        {
            graphics.Clear(Color.Transparent);
            float scale = Math.Max(.5F, Math.Min(Width / 566F, Height / 332F));
            int groupWidth = (int)Math.Round(92 * scale), groupHeight = (int)Math.Round(108 * scale);
            int iconSize = (int)Math.Round(80 * scale);
            int left = (Width - groupWidth) / 2, top = (Height - groupHeight) / 2;
            var state = graphics.Save();
            try
            {
                graphics.TranslateTransform(left + iconSize / 2F, top + iconSize / 2F);
                graphics.RotateTransform(angle);
                SvgIconRenderer.Draw(graphics, "loading",
                    new Rectangle(-iconSize / 2, -iconSize / 2, iconSize, iconSize), Color.White);
            }
            finally { graphics.Restore(state); }
            TextRenderer.DrawText(graphics, "Loading...", loadingFont,
                new Rectangle(left + (int)Math.Round(4 * scale), top + (int)Math.Round(88 * scale),
                    (int)Math.Round(88 * scale), (int)Math.Round(20 * scale)), Color.White,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
        }
        return image;
    }
    void UpdateOverlay()
    {
        if (IsDisposed || !IsHandleCreated || Width <= 0 || Height <= 0) return;
        using (Bitmap image = DrawLoading())
        {
            var info = new BitmapInfo { Header = new BitmapInfoHeader {
                Size = (uint)Marshal.SizeOf(typeof(BitmapInfoHeader)), Width = image.Width, Height = -image.Height,
                Planes = 1, BitCount = 32
            } };
            IntPtr screen = GetDC(IntPtr.Zero), memory = IntPtr.Zero, dib = IntPtr.Zero, old = IntPtr.Zero;
            try
            {
                memory = CreateCompatibleDC(screen);
                IntPtr pixels;
                dib = CreateDIBSection(screen, ref info, 0, out pixels, IntPtr.Zero, 0);
                if (memory == IntPtr.Zero || dib == IntPtr.Zero) return;
                var data = image.LockBits(new Rectangle(0, 0, image.Width, image.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
                try
                {
                    byte[] bytes = new byte[Math.Abs(data.Stride) * image.Height];
                    Marshal.Copy(data.Scan0, bytes, 0, bytes.Length);
                    Marshal.Copy(bytes, 0, pixels, bytes.Length);
                }
                finally { image.UnlockBits(data); }
                old = SelectObject(memory, dib);
                var destination = new NativePoint(Left, Top);
                var size = new NativeSize(image.Width, image.Height);
                var origin = new NativePoint(0, 0);
                var blend = new BlendFunction { Operation = BlendSourceOver, ConstantAlpha = 255, AlphaFormat = AlphaFromSource };
                if (!UpdateLayeredWindow(Handle, screen, ref destination, ref size, memory, ref origin, 0, ref blend, UlwAlpha))
                    throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
            }
            finally
            {
                if (old != IntPtr.Zero) SelectObject(memory, old);
                if (dib != IntPtr.Zero) DeleteObject(dib);
                if (memory != IntPtr.Zero) DeleteDC(memory);
                if (screen != IntPtr.Zero) ReleaseDC(IntPtr.Zero, screen);
            }
        }
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing) { animation.Dispose(); loadingFont.Dispose(); }
        base.Dispose(disposing);
    }
}

public sealed partial class SocialVideoCoverHelperApp
{
    Panel previewCard;
    readonly MediaFoundationPreview preview = new MediaFoundationPreview();
    readonly PreviewTimeline timeline = new PreviewTimeline();
    readonly Button previewPlay = new PlaybackButton();
    readonly CheckBox previewLoop = new PreviewLoopButton { Text = "Loop", AutoSize = false, Checked = true };
    readonly Label previewClock = new Label { Text = "00:00:00.0 / 00:00:00.0", TextAlign = ContentAlignment.MiddleLeft };
    readonly PreviewTimeWindow previewTimeWindow = new PreviewTimeWindow();
    readonly PreviewLoadingWindow previewLoadingWindow = new PreviewLoadingWindow();
    readonly Label previewHint = new Label { Text = "See how your video", Tag = "muted" };
    readonly System.Windows.Forms.Timer previewTimer = new System.Windows.Forms.Timer { Interval = 100 };
    readonly System.Windows.Forms.Timer coverSeekTimer = new System.Windows.Forms.Timer { Interval = 450 };
    bool syncingCover, draggingTimeline, previewAtEnd, primingPreviewFrame, restoreVolumeAfterPrime;
    DateTime previewLoadStarted;
    bool previewLoading;
    double primedPreviewSeconds;
    int previewRequestGeneration;

    void InitializePreview()
    {
        previewCard = NewCard();
        previewCard.Controls.AddRange(new Control[] { preview, timeline, previewPlay, previewLoop, previewHint });
        preview.Controls.Add(previewClock);
        previewClock.Visible = false; // State only: MFPlay obscures child controls painted over its video HWND.
        previewClock.TextChanged += delegate { previewTimeWindow.TimeText = previewClock.Text; };
        previewLoop.CheckedChanged += delegate {
            previewLoop.AccessibleName = previewLoop.Checked ? "Loop on — click to turn off" : "Loop off — click to turn on";
            uiTips.SetToolTip(previewLoop, previewLoop.AccessibleName);
            previewLoop.Invalidate();
        };
        previewLoop.AccessibleName = "Loop on — click to turn off";
        uiTips.SetToolTip(previewLoop, previewLoop.AccessibleName);
        SetPreviewEnabled(false);
        preview.Opened += delegate {
            // Keep the transport locked until MFPlay has completed its first
            // position request.  SetPosition renders the requested frame; it
            // does not need the old muted Play -> Pause priming round-trip.
            previewHint.Text = "Preparing first frame...";
            double seconds = IsValidTime(coverTime.Text) ? TenthSeconds(ParseTime(coverTime.Text)) : 0;
            bool resetCoverTime = seconds >= preview.Duration || Double.IsInfinity(seconds);
            if (resetCoverTime) seconds = 0;
            primedPreviewSeconds = seconds;
            primingPreviewFrame = true;
            // MFPlay does not always decode a new surface when a newly opened
            // file is only positioned at 0.  Start it muted, then pause on the
            // first decoded frame so switching files cannot retain the old image.
            preview.SetVolume(0);
            preview.Seek(seconds, true);
            UpdatePreviewPosition(seconds, resetCoverTime);
        };
        preview.Failed += delegate(string message) {
            previewLoading = false; SetPreviewEnabled(false); previewHint.Text = message;
            previewClock.Text = "00:00:00.0 / 00:00:00.0"; timeline.Value = 0;
            SyncLoadingOverlay();
        };
        preview.Changed += delegate {
            if (primingPreviewFrame && preview.Playing) {
                primingPreviewFrame = false;
                restoreVolumeAfterPrime = true;
                preview.Pause();
            }
            else if (restoreVolumeAfterPrime && !preview.Playing && !preview.Seeking) {
                restoreVolumeAfterPrime = false;
                preview.SetVolume(100);
                UpdatePreviewPosition(primedPreviewSeconds, false);
                preview.CompleteLoading();
                preview.Invalidate();
                previewLoading = false;
                SetPreviewEnabled(true);
                previewHint.Text = "See how your video";
                SyncLoadingOverlay();
            }
            UpdatePlaybackVisual();
        };
        preview.Ended += delegate {
            if (previewLoop.Checked && !working && !draggingTimeline) { preview.Seek(0, true); previewAtEnd = false; }
            else { previewAtEnd = true; UpdatePreviewPosition(Math.Max(0, preview.Duration - 0.001), true); }
        };
        previewPlay.Click += delegate {
            if (previewAtEnd && !preview.PlaybackRequested) { previewAtEnd = false; preview.Seek(0, true); }
            else preview.TogglePlayback();
            UpdatePlaybackVisual(); UpdatePreviewTick();
        };
        timeline.MouseDown += delegate(object sender, MouseEventArgs e) {
            if (e.Button != MouseButtons.Left || !preview.Ready) return;
            draggingTimeline = true; preview.Pause(); ScrubAt(e.X);
        };
        timeline.MouseMove += delegate(object sender, MouseEventArgs e) { if (draggingTimeline) ScrubAt(e.X); };
        timeline.MouseUp += delegate(object sender, MouseEventArgs e) {
            if (draggingTimeline) { ScrubAt(e.X); draggingTimeline = false; }
        };
        timeline.MouseCaptureChanged += delegate { if (!timeline.Capture) draggingTimeline = false; };
        timeline.Scroll += delegate { if (!draggingTimeline) SelectPreviewTime(TimelineSeconds()); };
        coverTime.Enter += delegate { preview.Pause(); };
        coverTime.Validated += delegate { if (coverSeekTimer.Enabled) { coverSeekTimer.Stop(); SeekFromCover(); } };
        coverSeekTimer.Tick += delegate { coverSeekTimer.Stop(); SeekFromCover(); };
        previewTimer.Tick += delegate { UpdatePreviewTick(); SyncTimeOverlay(); SyncLoadingOverlay(); };
        previewTimer.Start();
        FormClosed += delegate {
            previewRequestGeneration++;
            previewTimer.Dispose(); coverSeekTimer.Dispose(); previewLoadingWindow.Dispose(); previewTimeWindow.Dispose(); preview.CloseMedia();
        };
    }

    void LayoutPreview(int x, int y, int width, int height)
    {
        previewCard.SetBounds(x, y, width, height);
        previewHeading.SetBounds(Sc(80), Sc(16), width - Sc(96), Sc(28));
        previewHint.SetBounds(Sc(80), Sc(44), width - Sc(96), Sc(24));
        PlaceIcon(previewCard, Sc(24), Sc(16), Sc(40));
        int videoHeight = Math.Max(Sc(160), height - Sc(208));
        preview.SetBounds(Sc(16), Sc(92), width - Sc(32), videoHeight);
        previewClock.SetBounds(Sc(20), preview.Height - Sc(32), Sc(220), Sc(20));
        SyncTimeOverlay(); SyncLoadingOverlay();
        timeline.SetBounds(Sc(16), preview.Bottom + Sc(12), width - Sc(32), Sc(16));
        int top = height - Sc(76);
        int playX = preview.Left + (preview.Width - Sc(60)) / 2;
        previewPlay.SetBounds(playX, top, Sc(60), Sc(60));
        skipBack.SetBounds(previewPlay.Left - Sc(48), top + Sc(12), Sc(36), Sc(36));
        skipForward.SetBounds(previewPlay.Right + Sc(12), top + Sc(12), Sc(36), Sc(36));
        int trailingGap = width >= Sc(544) ? Sc(24) : Sc(12);
        previewDivider.SetBounds(skipForward.Right + trailingGap, top + Sc(16), Sc(4), Sc(28));
        previewLoop.SetBounds(previewDivider.Right + trailingGap, top + Sc(10), Sc(112), Sc(40));
    }
    void SyncTimeOverlay()
    {
        if (previewTimeWindow.IsDisposed) return;
        if (!Visible || WindowState == FormWindowState.Minimized || !preview.IsHandleCreated || !preview.Visible)
        {
            if (previewTimeWindow.Visible) previewTimeWindow.Hide();
            return;
        }
        Point location = preview.PointToScreen(previewClock.Location);
        Rectangle bounds = new Rectangle(location, previewClock.Size);
        if (previewTimeWindow.Bounds != bounds) previewTimeWindow.Bounds = bounds;
        if (!ReferenceEquals(previewTimeWindow.Font, previewClock.Font)) previewTimeWindow.Font = previewClock.Font;
        if (!previewTimeWindow.Visible) previewTimeWindow.Show(this);
    }
    void SyncLoadingOverlay()
    {
        if (previewLoadingWindow.IsDisposed) return;
        if (!preview.Loading || !Visible || WindowState == FormWindowState.Minimized ||
            !preview.IsHandleCreated || !preview.Visible)
        {
            previewLoadingWindow.StopAnimation();
            return;
        }
        Rectangle bounds = preview.RectangleToScreen(preview.ClientRectangle);
        if (previewLoadingWindow.Bounds != bounds) previewLoadingWindow.Bounds = bounds;
        if (!previewLoadingWindow.Visible) previewLoadingWindow.Show(this);
        previewLoadingWindow.StartAnimation();
    }
    void SetPreviewEnabled(bool enabled)
    {
        timeline.Enabled = previewPlay.Enabled = previewLoop.Enabled = enabled;
        skipBack.Enabled = skipForward.Enabled = enabled; UpdatePlaybackVisual();
    }

    void QueuePreview()
    {
        if (previewCard == null) return;
        int request = ++previewRequestGeneration;
        // Every newly imported video starts with looping on (Figma Default).
        // The user can still click the enabled button to switch to the gray Off state.
        previewLoop.Checked = true;
        coverSeekTimer.Stop();
        previewLoading = false; previewAtEnd = false; draggingTimeline = false; primingPreviewFrame = restoreVolumeAfterPrime = false;
        // A newly selected file starts at zero, rather than priming a frame near
        // the previous video's end (which can end before the first-frame pause).
        syncingCover = true;
        try { coverTime.Text = "00:00:00.0"; } finally { syncingCover = false; }
        SetPreviewEnabled(false); timeline.Value = 0;
        previewClock.Text = "00:00:00.0 / 00:00:00.0";
        if (File.Exists(input.Text))
        {
            string path = Path.GetFullPath(input.Text);
            previewHint.Text = "Loading video preview...";
            preview.BeginReplacement();
            SyncLoadingOverlay();
            previewLoading = true; previewLoadStarted = DateTime.UtcNow;
            preview.Open(path);
            LoadPreviewPosterAsync(path, request);
        }
        else { preview.CloseMedia(); previewHint.Text = "Import a video to preview."; SyncLoadingOverlay(); }
    }

    async void LoadPreviewPosterAsync(string path, int request)
    {
        Bitmap frame = null;
        try { frame = await Task.Run(() => ExtractPreviewPoster(path)); }
        catch { /* MFPlay remains the fallback when quick extraction is unavailable. */ }
        string current = File.Exists(input.Text) ? Path.GetFullPath(input.Text) : "";
        if (IsDisposed || request != previewRequestGeneration ||
            !String.Equals(path, current, StringComparison.OrdinalIgnoreCase))
        { if (frame != null) frame.Dispose(); return; }
        if (!previewLoading) { if (frame != null) frame.Dispose(); return; }
        if (frame != null)
        {
            preview.ShowPoster(frame);
            previewHint.Text = preview.Ready ? "Preparing first frame..." : "Preparing playback...";
        }
    }

    static Bitmap ExtractPreviewPoster(string path)
    {
        string directory = Path.Combine(Path.GetTempPath(), "SocialVideoCoverHelper-preview-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            // Keep the verified executable open without write or delete sharing until it exits.
            using (ExtractTool("ffmpeg.exe", directory))
            using (var process = new Process())
            using (var bytes = new MemoryStream())
            {
                process.StartInfo.FileName = Path.Combine(directory, "ffmpeg.exe");
                process.StartInfo.Arguments = "-hide_banner -loglevel error -ss 0 -i " + Quote(path) +
                    " -map 0:v:0 -frames:v 1 -vf \"scale=960:540:force_original_aspect_ratio=decrease\" -f image2pipe -vcodec png pipe:1";
                process.StartInfo.UseShellExecute = false;
                process.StartInfo.CreateNoWindow = true;
                process.StartInfo.RedirectStandardOutput = true;
                process.StartInfo.RedirectStandardError = true;
                process.Start();
                var errorRead = process.StandardError.ReadToEndAsync();
                process.StandardOutput.BaseStream.CopyTo(bytes);
                string error = errorRead.GetAwaiter().GetResult();
                process.WaitForExit();
                if (process.ExitCode != 0 || bytes.Length == 0) throw new InvalidOperationException(error);
                bytes.Position = 0;
                using (var decoded = Image.FromStream(bytes)) return new Bitmap(decoded);
            }
        }
        finally { CleanupTools(directory); }
    }

    void QueueCoverSeek()
    {
        if (syncingCover || previewCard == null || working) return;
        coverSeekTimer.Stop();
        if (preview.Ready) { preview.Pause(); coverSeekTimer.Start(); }
    }

    void SeekFromCover()
    {
        if (syncingCover || working || !preview.Ready || !IsValidTime(coverTime.Text)) return;
        double seconds = TenthSeconds(ParseTime(coverTime.Text));
        if (seconds >= preview.Duration) { previewHint.Text = "Cover time must be earlier than the end of the video."; return; }
        syncingCover = true;
        try { coverTime.Text = PreviewTime(seconds); } finally { syncingCover = false; }
        previewAtEnd = false; preview.Seek(seconds, false); UpdatePreviewPosition(seconds, false);
        previewHint.Text = "Drag to choose Cover time.";
    }

    double TimelineSeconds() { return timeline.Value / (double)timeline.Maximum * Math.Max(0, preview.Duration - 0.001); }
    void ScrubAt(int x)
    {
        // TrackBar's thumb has a small inset at each end.
        timeline.Value = timeline.ValueAt(x);
        SelectPreviewTime(TimelineSeconds());
    }

    void SelectPreviewTime(double seconds)
    {
        if (!preview.Ready || working) return;
        seconds = TenthSeconds(seconds);
        coverSeekTimer.Stop(); previewAtEnd = false;
        preview.Seek(seconds, false); UpdatePreviewPosition(seconds, true);
    }

    void UpdatePreviewTick()
    {
        if (previewLoading && (DateTime.UtcNow - previewLoadStarted).TotalSeconds > 30)
        {
            previewLoading = false; preview.CloseMedia(); SetPreviewEnabled(false);
            previewHint.Text = "Preview took too long to load. Re-import to retry, or enter Cover time and export.";
            SyncLoadingOverlay();
        }
        if (working || !preview.Ready || !preview.Playing || draggingTimeline || preview.Seeking || coverSeekTimer.Enabled || previewAtEnd) return;
        try { UpdatePreviewPosition(preview.Position, preview.Playing && !coverTime.Focused); }
        catch (System.Runtime.InteropServices.COMException) { /* A state transition may temporarily have no position. */ }
    }

    void UpdatePreviewPosition(double seconds, bool updateCover)
    {
        seconds = Math.Max(0, Math.Min(Math.Max(0, preview.Duration - 0.001), seconds));
        previewClock.Text = DisplayTime(seconds) + " / " + DisplayTime(preview.Duration);
        timeline.Value = preview.Duration <= 0.001 ? 0 : Math.Max(0, Math.Min(timeline.Maximum,
            (int)Math.Round(seconds / (preview.Duration - 0.001) * timeline.Maximum)));
        if (updateCover && coverTime.Enabled)
        {
            syncingCover = true;
            try { coverTime.Text = PreviewTime(seconds); } finally { syncingCover = false; }
        }
    }

    static string PreviewTime(double seconds)
    {
        var time = TimeSpan.FromMilliseconds(TenthSeconds(seconds) * 1000);
        return ((int)time.TotalHours).ToString("00", CultureInfo.InvariantCulture) + time.ToString(@"\:mm\:ss\.f", CultureInfo.InvariantCulture);
    }

    static string DisplayTime(double seconds)
    {
        return PreviewTime(seconds);
    }

    static double TenthSeconds(double seconds) { return Math.Floor(Math.Max(0, seconds) * 10 + 0.0000001) / 10.0; }
}
