using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

class PreviewUiSmoke
{
    static T Field<T>(object app, string name) { return (T)app.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(app); }
    static void Wait(Func<bool> condition, string label)
    {
        var watch = Stopwatch.StartNew();
        while (!condition() && watch.ElapsedMilliseconds < 15000) { Application.DoEvents(); Thread.Sleep(15); }
        if (!condition()) throw new Exception("FAIL " + label);
        Console.WriteLine("PASS " + label);
    }
    static void Mouse(Control target, string method, int x)
    {
        typeof(Control).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target,
            new object[] { new MouseEventArgs(MouseButtons.Left, 1, x, target.Height / 2, 0) });
    }
    [STAThread] static int Main(string[] args)
    {
        try
        {
            Application.EnableVisualStyles();
            using (var app = new SocialVideoCoverHelperApp())
            {
                app.ShowInTaskbar = false; app.StartPosition = FormStartPosition.Manual; app.Location = new Point(-3000, 0); app.Show();
                app.ClientSize = new Size(1440, 808); Application.DoEvents();
                var preview = Field<MediaFoundationPreview>(app, "preview");
                var timeline = Field<Control>(app, "timeline");
                var clock = Field<Label>(app, "previewClock");
                var timeWindow = Field<Form>(app, "previewTimeWindow");
                var back = Field<Button>(app, "skipBack"); var forward = Field<Button>(app, "skipForward");
                var play = Field<Button>(app, "previewPlay"); var loop = Field<CheckBox>(app, "previewLoop");
                var divider = Field<Control>(app, "previewDivider");
                if (loop.Enabled || loop.Cursor != Cursors.Default)
                    throw new Exception("Loop must use its disabled interaction state before a video is ready");
                Console.WriteLine("PASS Loop uses the disabled state before a video is ready");
                using (var disabledLoop = new Bitmap(loop.Width, loop.Height))
                {
                    loop.DrawToBitmap(disabledLoop, new Rectangle(Point.Empty, disabledLoop.Size));
                    int darkest = 255;
                    for (int y = 6; y < loop.Height - 6; y++) for (int x = 12; x < loop.Width - 8; x++)
                        darkest = Math.Min(darkest, disabledLoop.GetPixel(x, y).R);
                    if (darkest < 195) throw new Exception("Disabled Loop icon or text is darker than the Figma state: " + darkest);
                }
                int trailingGap = Field<Panel>(app, "previewCard").Width >= 544 ? 24 : 12;
                if (clock.Parent != preview || clock.Top < preview.Height - 40 || timeline.Top != preview.Bottom + 12 ||
                    Math.Abs((play.Left + play.Width / 2) - (preview.Left + preview.Width / 2)) > 1 ||
                    back.Right + 12 != play.Left || play.Right + 12 != forward.Left ||
                    forward.Right + trailingGap != divider.Left || divider.Right + trailingGap != loop.Left)
                    throw new Exception("Preview layout differs from Figma positions");
                Console.WriteLine("PASS clock overlay, timeline and transport order match the design");
                Field<TextBox>(app, "input").Text = Path.GetFullPath(args[0]);
                Wait(() => preview.Ready && !preview.Playing && !Field<bool>(app, "primingPreviewFrame") && !Field<bool>(app, "restoreVolumeAfterPrime"), "preview loads and pauses on first frame");
                if (!loop.Enabled || loop.Cursor != Cursors.Hand)
                    throw new Exception("Loop did not return to its default state after loading a video");
                Console.WriteLine("PASS Loop returns to the default state after loading a video");
                if (preview.Duration < 10) throw new Exception("Fixture must last at least ten seconds");
                var total = TimeSpan.FromMilliseconds(Math.Floor(preview.Duration * 10 + .0000001) * 100);
                string totalLabel = ((int)total.TotalHours).ToString("00") + total.ToString(@"\:mm\:ss\.f");
                if (clock.Text != "00:00:00.0 / " + totalLabel) throw new Exception("Clock does not use hh:mm:ss.f / hh:mm:ss.f");
                if (!timeWindow.Visible || clock.Visible || timeWindow.TransparencyKey != Color.Empty ||
                    (string)timeWindow.GetType().GetProperty("TimeText").GetValue(timeWindow) != clock.Text ||
                    timeWindow.Bounds != new Rectangle(preview.PointToScreen(clock.Location), clock.Size) ||
                    Math.Abs(timeWindow.Font.SizeInPoints - clock.Font.SizeInPoints) > .01F)
                    throw new Exception("Transparent time overlay is missing or misaligned over loaded video");
                Mouse(timeline, "OnMouseDown", timeline.Width / 2); Mouse(timeline, "OnMouseUp", timeline.Width / 2);
                double midpoint = preview.Duration / 2;
                Wait(() => !preview.Seeking && Math.Abs(preview.Position - midpoint) < .3, "timeline drag seeks to midpoint");
                string coverText = Field<TextBox>(app, "coverTime").Text;
                if (coverText == "00:00:00.0" || !clock.Text.StartsWith(coverText + " / "))
                    throw new Exception("Timeline does not sync video time and Cover time: " + coverText + " vs " + clock.Text);
                if ((string)timeWindow.GetType().GetProperty("TimeText").GetValue(timeWindow) != clock.Text)
                    throw new Exception("Visible time overlay did not update after seeking");
                if (args.Length > 1)
                    using (var frame = new Bitmap(app.Width, app.Height)) { app.DrawToBitmap(frame, new Rectangle(Point.Empty, frame.Size)); frame.Save(args[1]); }
                back.PerformClick(); Wait(() => !preview.Seeking && Math.Abs(preview.Position - Math.Max(0, midpoint - 10)) < .3, "back control moves ten seconds");
                forward.PerformClick(); Wait(() => !preview.Seeking && Math.Abs(preview.Position - midpoint) < .3, "forward control moves ten seconds");
                back.PerformClick(); back.PerformClick(); Wait(() => !preview.Seeking && preview.Position < .3, "back control clamps to start");
                play.PerformClick(); Wait(() => preview.Playing && play.AccessibleName.StartsWith("Playing"), "play button shows pause state while playing");
                foreach (string modeName in new[] { "compressMode", "imageMode", "coverVideoMode" })
                {
                    double beforeSwitch = preview.Position;
                    Field<RadioButton>(app, modeName).Checked = true;
                    Wait(() => preview.Playing && preview.PlaybackRequested && preview.Position > beforeSwitch + .15, modeName + " keeps preview playing");
                }
                play.PerformClick(); Wait(() => !preview.Playing && play.AccessibleName.StartsWith("Paused"), "pause button shows play state while paused");
                loop.Checked = false;
                if (loop.Checked || !loop.Enabled || loop.Cursor != Cursors.Hand || !loop.AccessibleName.StartsWith("Loop off"))
                    throw new Exception("Loop Off must use the gray Figma state without disabling interaction");
                using (var offLoop = new Bitmap(loop.Width, loop.Height))
                {
                    loop.DrawToBitmap(offLoop, new Rectangle(Point.Empty, offLoop.Size));
                    int darkest = 255;
                    for (int y = 6; y < loop.Height - 6; y++) for (int x = 12; x < loop.Width - 8; x++)
                        darkest = Math.Min(darkest, offLoop.GetPixel(x, y).R);
                    if (darkest < 195) throw new Exception("Loop Off did not paint the gray Disabled appearance: " + darkest);
                }
                loop.Checked = true;
                if (!loop.Checked || !loop.AccessibleName.StartsWith("Loop on")) throw new Exception("Loop cannot turn on");
                Console.WriteLine("PASS Loop toggles between interactive Default and Off/Disabled visual states");
            }
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }
}
