using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Windows' built-in MFPlay renderer. No player, codec pack or ActiveX dependency.
public sealed class MediaFoundationPreview : Control
{
    IMFPMediaPlayer player;
    PlayerCallback callback;
    Bitmap poster;
    int generation;
    bool seeking, pausing, desiredPlayback, endedWhilePausing;
    double? queuedSeek;
    public double Duration { get; private set; }
    public bool Ready { get; private set; }
    public bool Playing { get; private set; }
    // MFPlay pauses internally while seeking. Keep the user's requested state
    // separate from that temporary native state.
    public bool PlaybackRequested { get { return desiredPlayback; } }
    public bool Loading { get; private set; }
    public bool HasPoster { get { return poster != null; } }
    public bool Seeking { get { return seeking || pausing || queuedSeek.HasValue; } }
    public event EventHandler Opened, Changed, Ended;
    public event Action<string> Failed;

    public MediaFoundationPreview()
    {
        BackColor = Color.Black;
        // MFPlay renders directly into this HWND, so do not enable WinForms
        // double buffering here; it can repaint over a decoded video frame.
        SetStyle(ControlStyles.Opaque, true);
    }

    public void Open(string path)
    {
        CloseMediaCore(true);
        ShowLoading();
        int version = generation;
        callback = new PlayerCallback(delegate(int kind, int hr) {
            // Copy only scalar event data; native event pointers expire on return.
            if (IsDisposed || !IsHandleCreated) return;
            try { BeginInvoke((Action)delegate { if (version == generation) HandleEvent(kind, hr); }); }
            catch (InvalidOperationException) { }
        });
        try { Check(MFPCreateMediaPlayer(path, false, 0, callback, Handle, out player)); }
        catch (Exception ex) { Fail(ex); }
    }

    void HandleEvent(int kind, int hr)
    {
        if (player == null) return;
        try
        {
            // The file may end while an asynchronous Pause is in flight.
            if (!(kind == 1 && endedWhilePausing && hr == unchecked((int)0xC00D36FC))) Check(hr);
            if (kind == 6) // MEDIAITEM_SET: asynchronous open is complete.
            {
                Guid unit = Guid.Empty; PositionValue value;
                Check(player.GetDuration(ref unit, out value));
                Duration = value.Value / 10000000.0;
                if (Duration <= 0) throw new InvalidOperationException("The video has no seekable duration.");
                Ready = true;
                if (Opened != null) Opened(this, EventArgs.Empty);
            }
            else if (kind == 0) { Playing = true; if (!desiredPlayback) Pause(); }
            else if (kind == 1)
            {
                Playing = false; pausing = false; endedWhilePausing = false; SendSeek();
                if (!Seeking && desiredPlayback) Check(player.Play());
            }
            else if (kind == 3)
            {
                seeking = false; SendSeek();
                if (!Seeking && desiredPlayback) Check(player.Play());
                Invalidate();
            }
            else if (kind == 11)
            {
                if (pausing) { Playing = false; endedWhilePausing = true; return; }
                Playing = false; desiredPlayback = false;
                if (Ended != null) Ended(this, EventArgs.Empty);
            }
            if (Changed != null) Changed(this, EventArgs.Empty);
        }
        catch (Exception ex) { Fail(ex); }
    }

    public double Position
    {
        get
        {
            if (!Ready) return 0;
            Guid unit = Guid.Empty; PositionValue value;
            Check(player.GetPosition(ref unit, out value));
            return Math.Max(0, Math.Min(Duration, value.Value / 10000000.0));
        }
    }

    public void Seek(double seconds, bool resume)
    {
        if (!Ready || Double.IsNaN(seconds) || Double.IsInfinity(seconds)) return;
        desiredPlayback = resume;
        queuedSeek = Math.Max(0, Math.Min(Math.Max(0, Duration - 0.001), seconds));
        try
        {
            if (Playing && !pausing) { pausing = true; Check(player.Pause()); }
            SendSeek();
        }
        catch (Exception ex) { Fail(ex); }
    }

    void SendSeek()
    {
        // Coalesce fast dragging and wait for each native seek to finish.
        if (!queuedSeek.HasValue || seeking || pausing) return;
        var value = new PositionValue { Type = 20 /* VT_I8 */, Value = (long)(queuedSeek.Value * 10000000) };
        Guid unit = Guid.Empty;
        queuedSeek = null; seeking = true;
        Check(player.SetPosition(ref unit, ref value));
    }

    public void Play()
    {
        if (!Ready) return;
        desiredPlayback = true;
        try { if (!Seeking) Check(player.Play()); } catch (Exception ex) { Fail(ex); }
    }

    public void Pause()
    {
        desiredPlayback = false;
        if (!Ready) return;
        try { if (Playing && !pausing) { pausing = true; Check(player.Pause()); } }
        catch (Exception ex) { Fail(ex); }
    }

    public void TogglePlayback()
    {
        if (desiredPlayback) Pause(); else Play();
    }

    public void SetVolume(int percent)
    {
        if (!Ready) return;
        try { Check(player.SetVolume(Math.Max(0, Math.Min(100, percent)) / 100F)); }
        catch (Exception ex) { Fail(ex); }
    }

    public void ShowLoading()
    {
        Loading = true; Invalidate();
    }
    public void BeginReplacement()
    {
        CloseMediaCore(true);
        ShowLoading();
    }
    public void ShowPoster(Bitmap image)
    {
        if (image == null) return;
        // The extracted frame improves perceived speed, but it does not mean
        // MFPlay is interactive yet. Keep the animated Loading overlay until
        // the native player has decoded, paused and reported its first frame.
        ClearPoster(); poster = image; Invalidate();
    }
    public void CompleteLoading() { Loading = false; Invalidate(); }
    void ClearPoster() { var old = poster; poster = null; if (old != null) old.Dispose(); }

    void Fail(Exception ex)
    {
        CloseMedia();
        if (Failed != null) Failed("Preview unavailable for this file or Windows media components (0x" + ex.HResult.ToString("X8") + "). You can still enter Cover time and export.");
    }

    public void CloseMedia()
    {
        CloseMediaCore(false);
    }

    void CloseMediaCore(bool keepPoster)
    {
        generation++; Ready = false; Playing = false; Loading = false; Duration = 0;
        if (!keepPoster) ClearPoster();
        seeking = pausing = desiredPlayback = endedWhilePausing = false; queuedSeek = null;
        var old = player; player = null;
        if (old != null) { try { old.Shutdown(); } finally { Marshal.ReleaseComObject(old); } }
        callback = null; Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (Loading && poster != null)
        {
            e.Graphics.Clear(Color.Black);
            float imageScale = Math.Min(Width / (float)poster.Width, Height / (float)poster.Height);
            int imageWidth = Math.Max(1, (int)Math.Round(poster.Width * imageScale));
            int imageHeight = Math.Max(1, (int)Math.Round(poster.Height * imageScale));
            e.Graphics.DrawImage(poster, new Rectangle((Width - imageWidth) / 2, (Height - imageHeight) / 2, imageWidth, imageHeight));
        }
        else if (Ready && player != null) player.UpdateVideo();
        else if (poster != null)
        {
            e.Graphics.Clear(Color.Black);
            float imageScale = Math.Min(Width / (float)poster.Width, Height / (float)poster.Height);
            int imageWidth = Math.Max(1, (int)Math.Round(poster.Width * imageScale));
            int imageHeight = Math.Max(1, (int)Math.Round(poster.Height * imageScale));
            e.Graphics.DrawImage(poster, new Rectangle((Width - imageWidth) / 2, (Height - imageHeight) / 2, imageWidth, imageHeight));
        }
        else e.Graphics.Clear(Color.Black);
        base.OnPaint(e);
    }
    protected override void OnResize(EventArgs e) { base.OnResize(e); Invalidate(); }
    protected override void OnHandleDestroyed(EventArgs e) { CloseMedia(); base.OnHandleDestroyed(e); }
    protected override void Dispose(bool disposing)
    {
        if (disposing) CloseMedia();
        base.Dispose(disposing);
    }
    static void Check(int hr) { Marshal.ThrowExceptionForHR(hr); }

    [DllImport("mfplay.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    static extern int MFPCreateMediaPlayer(string url, [MarshalAs(UnmanagedType.Bool)] bool start,
        uint options, IMFPMediaPlayerCallback callback, IntPtr window, out IMFPMediaPlayer player);

    // PROPVARIANT has a 16-byte union on x64 (24 bytes overall).
    [StructLayout(LayoutKind.Explicit, Size = 24)]
    struct PositionValue { [FieldOffset(0)] public ushort Type; [FieldOffset(8)] public long Value; }

    [ComVisible(true), Guid("766C8FFB-5FDB-4FEA-A28D-B912996F51BD"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IMFPMediaPlayerCallback { [PreserveSig] void OnMediaPlayerEvent(IntPtr header); }

    [ComVisible(true), ClassInterface(ClassInterfaceType.None)]
    public sealed class PlayerCallback : IMFPMediaPlayerCallback
    {
        readonly Action<int, int> action;
        public PlayerCallback(Action<int, int> action) { this.action = action; }
        public void OnMediaPlayerEvent(IntPtr header) { action(Marshal.ReadInt32(header), Marshal.ReadInt32(header, 4)); }
    }

    // Full native vtable order from the Windows SDK mfplay.h.
    [ComImport, Guid("A714590A-58AF-430A-85BF-44F5EC838D85"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMFPMediaPlayer
    {
        [PreserveSig] int Play();
        [PreserveSig] int Pause();
        [PreserveSig] int Stop();
        [PreserveSig] int FrameStep();
        [PreserveSig] int SetPosition(ref Guid unit, ref PositionValue value);
        [PreserveSig] int GetPosition(ref Guid unit, out PositionValue value);
        [PreserveSig] int GetDuration(ref Guid unit, out PositionValue value);
        [PreserveSig] int SetRate(float rate);
        [PreserveSig] int GetRate(out float rate);
        [PreserveSig] int GetSupportedRates([MarshalAs(UnmanagedType.Bool)] bool forward, out float slow, out float fast);
        [PreserveSig] int GetState(out int state);
        [PreserveSig] int CreateMediaItemFromURL([MarshalAs(UnmanagedType.LPWStr)] string url, [MarshalAs(UnmanagedType.Bool)] bool sync, UIntPtr data, out IntPtr item);
        [PreserveSig] int CreateMediaItemFromObject(IntPtr source, [MarshalAs(UnmanagedType.Bool)] bool sync, UIntPtr data, out IntPtr item);
        [PreserveSig] int SetMediaItem(IntPtr item);
        [PreserveSig] int ClearMediaItem();
        [PreserveSig] int GetMediaItem(out IntPtr item);
        [PreserveSig] int GetVolume(out float volume);
        [PreserveSig] int SetVolume(float volume);
        [PreserveSig] int GetBalance(out float balance);
        [PreserveSig] int SetBalance(float balance);
        [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
        [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool mute);
        [PreserveSig] int GetNativeVideoSize(IntPtr video, IntPtr aspect);
        [PreserveSig] int GetIdealVideoSize(IntPtr min, IntPtr max);
        [PreserveSig] int SetVideoSourceRect(IntPtr rect);
        [PreserveSig] int GetVideoSourceRect(IntPtr rect);
        [PreserveSig] int SetAspectRatioMode(uint mode);
        [PreserveSig] int GetAspectRatioMode(out uint mode);
        [PreserveSig] int GetVideoWindow(out IntPtr window);
        [PreserveSig] int UpdateVideo();
        [PreserveSig] int SetBorderColor(uint color);
        [PreserveSig] int GetBorderColor(out uint color);
        [PreserveSig] int InsertEffect(IntPtr effect, [MarshalAs(UnmanagedType.Bool)] bool optional);
        [PreserveSig] int RemoveEffect(IntPtr effect);
        [PreserveSig] int RemoveAllEffects();
        [PreserveSig] int Shutdown();
    }
}
