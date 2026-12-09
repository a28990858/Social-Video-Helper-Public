using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

// Compile against the release EXE and run on Windows with a four-second H.264/AAC fixture.
class PreviewSmoke
{
    static T Field<T>(object app, string name) { return (T)app.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(app); }
    static object Call(object app, string name, params object[] args) { return app.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(app, args); }
    static void Wait(Func<bool> condition, string name, int milliseconds = 10000)
    {
        var watch = Stopwatch.StartNew();
        while (!condition() && watch.ElapsedMilliseconds < milliseconds) { Application.DoEvents(); Thread.Sleep(15); }
        if (!condition()) throw new Exception("FAIL: " + name);
        Console.WriteLine("PASS: " + name);
    }
    static void Pump(int milliseconds) { var watch = Stopwatch.StartNew(); while (watch.ElapsedMilliseconds < milliseconds) { Application.DoEvents(); Thread.Sleep(15); } }
    [STAThread] static int Main(string[] args)
    {
        try
        {
            Application.EnableVisualStyles();
            using (var app = new SocialVideoCoverHelperApp())
            {
                app.ShowInTaskbar = false; app.StartPosition = FormStartPosition.Manual; app.Left = -2000; app.Show(); app.ClientSize = new System.Drawing.Size(1440, 808); Application.DoEvents();
                var input = Field<TextBox>(app, "input"); var cover = Field<TextBox>(app, "coverTime");
                var preview = Field<MediaFoundationPreview>(app, "preview");
                var sourceCard = Field<Panel>(app, "sourceCard"); var previewCard = Field<Panel>(app, "previewCard"); var main = Field<Panel>(app, "main");
                if (previewCard.Left <= sourceCard.Right || preview.Width < 500 || preview.Height < 300) throw new Exception("Preview is not laid out as a large right-side panel");
                Console.WriteLine("PASS: large preview is positioned to the right of settings");
                if (cover.Text != "00:00:00.0") throw new Exception("Cover time does not default to zero with one decimal place");
                if (Field<Label>(app, "holdLabel").Text != "Cover duration *") throw new Exception("Cover duration label was not updated");
                var color = Field<ComboBox>(app, "color"); var position = Field<ComboBox>(app, "position"); var fontSize = Field<TextBox>(app, "fontSize");
                var colorLabel = Field<Label>(app, "colorLabel"); var positionLabel = Field<Label>(app, "positionLabel"); var sizeLabel = Field<Label>(app, "sizeLabel");
                var colorSelector = Field<Control>(app, "colorSelector"); var positionSelector = Field<Control>(app, "positionSelector");
                if (colorLabel.Left > colorSelector.Left || positionLabel.Left > positionSelector.Left || sizeLabel.Left >= fontSize.Parent.Left) throw new Exception("Text style labels are not aligned with their controls");
                if (colorLabel.Bottom > colorSelector.Top || positionLabel.Bottom > positionSelector.Top || sizeLabel.Bottom > fontSize.Parent.Top) throw new Exception("Text style labels overlap their controls");
                if (position.Items.Count != 3 || (string)position.Items[0] != "Top" || (string)position.Items[1] != "Center" || (string)position.Items[2] != "Bottom" || position.Text != "Top") throw new Exception("Position options are not ordered with Top as the default");
                var fontChoice = Field<ComboBox>(app, "fontChoice");
                if (!String.Equals(fontChoice.Text, "Poppins Bold", StringComparison.OrdinalIgnoreCase) ||
                    fontChoice.SelectedItem == null ||
                    !Path.GetFileName((string)fontChoice.SelectedItem.GetType().GetField("Path").GetValue(fontChoice.SelectedItem)).Equals("Poppins-Bold.ttf", StringComparison.OrdinalIgnoreCase))
                    throw new Exception("Poppins Bold is not the selected default cover font: " + fontChoice.Text);
                if (fontSize.Text != "72") throw new Exception("Text size does not default to 72 pixels");
                string captionText = "Tear down a PC build with a random guy timelapse";
                string wrappedCaption = (string)Call(app, "WrapCaption", captionText, 1080, 72, Call(app, "SelectedFontFile"));
                string chineseCaption = "這是一段沒有空格的中文封面文字用來確認超出畫面邊界時會自動換行";
                string wrappedChinese = (string)Call(app, "WrapCaption", chineseCaption, 500, 72, Call(app, "SelectedFontFile"));
                if (wrappedChinese.IndexOf('\n') < 0 || wrappedChinese.Replace("\n", "") != chineseCaption) throw new Exception("Unspaced Chinese caption did not wrap without losing text");
                string longWord = new string('W', 80);
                string wrappedLongWord = (string)Call(app, "WrapCaption", longWord, 500, 72, Call(app, "SelectedFontFile"));
                if (wrappedLongWord.IndexOf('\n') < 0 || wrappedLongWord.Replace("\n", "") != longWord) throw new Exception("Long word did not wrap without losing text");
                string[] sourceWords = captionText.Split(' '), wrappedWords = wrappedCaption.Replace('\n', ' ').Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (wrappedCaption.IndexOf('\n') < 0 || sourceWords.Length != wrappedWords.Length) throw new Exception("Caption did not wrap by words");
                for (int wordIndex = 0; wordIndex < sourceWords.Length; wordIndex++) if (sourceWords[wordIndex] != wrappedWords[wordIndex]) throw new Exception("Caption split a word across lines");
                string marginTest = (string)Call(app, "WrapCaption", "one two three four five six seven eight nine ten", 500, 72, "");
                using (var bitmap = new System.Drawing.Bitmap(1, 1)) using (var graphics = System.Drawing.Graphics.FromImage(bitmap)) using (var font = new System.Drawing.Font("Segoe UI", 72, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Pixel)) foreach (string line in marginTest.Split('\n')) if (graphics.MeasureString(line, font).Width > 380.5F) throw new Exception("Caption line exceeds the 60-pixel side margins");
                foreach (Control control in previewCard.Controls) if (control is Label && control.Text == "Video preview") throw new Exception("Redundant preview title is still visible");
                if (preview.Top < 90) throw new Exception("Preview overlaps the new panel heading");
                Console.WriteLine("PASS: zero-second default, Cover duration label, aligned text style, centered word wrapping, and preview heading");
                if (Field<Button>(app, "create").Parent != Field<Panel>(app, "footer")) throw new Exception("Output actions must stay in the fixed footer");
                string failure = null; preview.Failed += message => failure = message;
                preview.ShowLoading();
                Call(app, "SyncLoadingOverlay");
                var loadingWindow = Field<Form>(app, "previewLoadingWindow");
                if (!loadingWindow.Visible || loadingWindow.Bounds != new System.Drawing.Rectangle(preview.PointToScreen(System.Drawing.Point.Empty), preview.Size))
                    throw new Exception("Loading is not a separate overlay above the preview");
                float firstAngle = Field<float>(loadingWindow, "angle");
                Pump(120);
                if (Math.Abs(Field<float>(loadingWindow, "angle") - firstAngle) < 1)
                    throw new Exception("Loading SVG is not animated");
                preview.CompleteLoading();
                Call(app, "SyncLoadingOverlay");
                if (loadingWindow.Visible) throw new Exception("Loading overlay did not hide after completion");
                Console.WriteLine("PASS: preview uses the animated SVG loading state");
                var initialLoadWatch = Stopwatch.StartNew();
                input.Text = Path.GetFullPath(args[0]);
                if (!preview.Loading) throw new Exception("Preview does not show an immediate loading state");
                Console.WriteLine("PASS: importing a video immediately enters Loading");
                Wait(() => preview.HasPoster || preview.Ready || failure != null, "quick first-frame preview appears", 7000);
                Console.WriteLine("MEASURE: first visible frame " + initialLoadWatch.ElapsedMilliseconds + " ms");
                if (initialLoadWatch.ElapsedMilliseconds > 3000)
                    throw new Exception("First visible frame exceeded 3 seconds: " + initialLoadWatch.ElapsedMilliseconds + " ms");
                if (!preview.Ready && !preview.Loading)
                    throw new Exception("Loading overlay disappeared before playback became ready");
                Console.WriteLine("PASS: Loading remains above the extracted frame until playback is ready");
                Wait(() => preview.Ready || failure != null, "open completed");
                Console.WriteLine("MEASURE: media-open " + initialLoadWatch.ElapsedMilliseconds + " ms");
                if (failure != null) throw new Exception(failure);
                Wait(() => !preview.Seeking && !preview.Playing && !Field<bool>(app, "primingPreviewFrame") && !Field<bool>(app, "restoreVolumeAfterPrime"), "initial frame shown and paused");
                initialLoadWatch.Stop();
                Console.WriteLine("MEASURE: import-to-first-frame " + initialLoadWatch.ElapsedMilliseconds + " ms");
                // The Windows media pipeline varies by codec and machine; this
                // guard catches the old duplicate-decode regression (~10 s).
                if (initialLoadWatch.ElapsedMilliseconds > 7000)
                    throw new Exception("Preview startup exceeded 7 seconds: " + initialLoadWatch.ElapsedMilliseconds + " ms");
                if (preview.Loading) throw new Exception("Preview loading state did not clear after the first frame");
                if (cover.Text != "00:00:00.0" || !Field<Label>(app, "previewClock").Text.StartsWith("00:00:00.0 / ")) throw new Exception("Initial frame did not return to the synchronized Cover time");
                Console.WriteLine("PASS: initial frame matches exact Cover time");
                var controls = Field<Panel>(app, "previewCard").Controls;
                foreach (Control control in controls) if ((control.AccessibleName ?? "").IndexOf("volume", StringComparison.OrdinalIgnoreCase) >= 0 || control.Text.StartsWith("Preview volume", StringComparison.OrdinalIgnoreCase)) throw new Exception("Preview volume control is still visible");
                var play = Field<Button>(app, "previewPlay"); var loop = Field<CheckBox>(app, "previewLoop"); var clock = Field<Label>(app, "previewClock");
                if (Math.Abs(play.Top - loop.Top) > 10 || clock.Parent != preview || clock.Bottom > preview.Height || clock.Parent == play.Parent && clock.Bottom > play.Top) throw new Exception("Preview controls overlap");
                if (!loop.Checked) throw new Exception("Loop is not enabled by default");
                Console.WriteLine("PASS: volume control is removed and remaining controls share one row");
                if (Math.Abs(preview.Duration - 4) > 0.2) throw new Exception("Duration mismatch");
                cover.Text = "00:00:01.5";
                Wait(() => !preview.Seeking && Math.Abs(preview.Position - 1.5) < .12, "Cover time seeks to 1.5 seconds");
                Field<Button>(app, "previewPlay").PerformClick();
                Wait(() => preview.Playing && preview.Position > 1.8, "play advances");
                Field<Button>(app, "previewPlay").PerformClick();
                Wait(() => !preview.Playing && !preview.Seeking, "pause completes");
                double paused = preview.Position; Pump(350);
                if (Math.Abs(preview.Position - paused) > .05) throw new Exception("Pause drift");
                Console.WriteLine("PASS: paused position remains stable");
                preview.Seek(.6, false);
                play.PerformClick();
                if (!preview.PlaybackRequested) throw new Exception("Play click was lost during an active seek");
                Wait(() => !preview.Seeking && preview.Playing, "play requested during seek starts after seek completes");
                Call(app, "SkipPreview", .4);
                Call(app, "SkipPreview", -.2);
                Call(app, "SkipPreview", .3);
                if (!preview.PlaybackRequested) throw new Exception("Rapid Back/Forward cleared the requested playback state");
                Wait(() => !preview.Seeking && preview.Playing, "rapid Back/Forward preserves playback intent");
                play.PerformClick();
                Wait(() => !preview.PlaybackRequested && !preview.Playing && !preview.Seeking, "pause remains responsive after rapid Back/Forward");
                preview.Seek(.4, false); preview.Seek(2.1, false); preview.Seek(.9, false);
                Wait(() => !preview.Seeking && Math.Abs(preview.Position - .9) < .12, "rapid seeks select latest request");
                Field<CheckBox>(app, "previewLoop").Checked = true;
                int endings = 0; preview.Ended += delegate { endings++; };
                preview.Seek(3.7, true);
                Wait(() => endings > 0 && preview.Playing && !preview.Seeking && preview.Position < 1, "loop restarts at beginning");
                Field<CheckBox>(app, "previewLoop").Checked = false;
                preview.Seek(3.7, true);
                Wait(() => Field<bool>(app, "previewAtEnd"), "non-loop playback ends");
                Field<Button>(app, "previewPlay").PerformClick();
                Wait(() => preview.Playing && !preview.Seeking && preview.Position < 1, "play after end restarts");
                input.Text = "";
                Wait(() => !preview.Ready && !preview.Playing, "clear releases player");
                input.Text = Path.GetFullPath(args[0]);
                Wait(() => preview.Ready, "re-import works");
                Wait(() => !preview.Seeking && !Field<bool>(app, "primingPreviewFrame") && !Field<bool>(app, "restoreVolumeAfterPrime"), "re-import seek completes");
                if (args.Length > 3)
                {
                    bool retainedFrame = preview.HasPoster;
                    input.Text = Path.GetFullPath(args[3]);
                    if (!preview.Loading) throw new Exception("Switching videos did not re-enter Loading");
                    if (retainedFrame && !preview.HasPoster) throw new Exception("Switching videos removed the previous frame below Loading");
                    Console.WriteLine("PASS: switching videos re-enters Loading immediately");
                    if (retainedFrame) Console.WriteLine("PASS: Loading is layered above the previous preview while switching");
                    Wait(() => preview.Ready && !preview.Seeking && !preview.Playing &&
                        !Field<bool>(app, "primingPreviewFrame") && !Field<bool>(app, "restoreVolumeAfterPrime"),
                        "different video loads and pauses on its first decoded frame");
                    if (Math.Abs(preview.Duration - 2.6) > .25 ||
                        !Field<Label>(app, "previewClock").Text.StartsWith("00:00:00.0 / 00:00:02."))
                        throw new Exception("Preview still exposes the previous video's media state");
                    Console.WriteLine("PASS: switching files replaces the previous preview and duration");
                }
                cover.Text = "99:00:00"; Pump(700);
                if (cover.Text != "99:00:00") throw new Exception("Invalid manual time overwritten");
                Console.WriteLine("PASS: invalid manual time remains editable");
                Call(app, "SelectPreviewTime", 1.25);
                Wait(() => !preview.Seeking && cover.Text == "00:00:01.2", "timeline selection updates Cover time at 0.1-second precision");
                string clockText = Field<Label>(app, "previewClock").Text;
                if (!clockText.StartsWith("00:00:01.2 / ")) throw new Exception("Preview clock does not match the Figma hh:mm:ss.f format");
                Console.WriteLine("PASS: preview clock and Cover time retain tenths");
                if (args.Length > 2)
                {
                    string ffmpeg = Path.GetFullPath(args[2]);
                    var captionFileField = app.GetType().GetField("captionFile", BindingFlags.Instance | BindingFlags.NonPublic);
                    string captionPath = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(args[0])), "caption-position-test.txt");
                    File.WriteAllText(captionPath, wrappedCaption);
                    captionFileField.SetValue(app, captionPath);
                    position.SelectedItem = "Top";
                    string topFilter = (string)Call(app, "BuildFilter", 1.25, .1, true, 72, "");
                    if (!topFilter.Contains(":text_align=C+T:x=(w-text_w)/2:y=300:")) throw new Exception("Top text is not centered 300 pixels from the upper edge");
                    Call(app, "RenderCover", ffmpeg, topFilter, true, 4.1, Path.Combine(Path.GetDirectoryName(Path.GetFullPath(args[0])), "caption-centered.mp4"), false);
                    captionFileField.SetValue(app, null);
                    Console.WriteLine("PASS: centered caption renders at a 300-pixel Top offset");
                    string filter = (string)Call(app, "BuildFilter", 1.25, .1, true, 58, "");
                    Call(app, "RenderCover", ffmpeg, filter, true, 4.1, Path.Combine(Path.GetDirectoryName(Path.GetFullPath(args[0])), "audio-original.mp4"), false);
                    Console.WriteLine("PASS: export succeeds with source audio unchanged by preview controls");
                }
                string invalidFile = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(args[0])), "invalid-preview.mp4");
                File.WriteAllText(invalidFile, "not a video");
                input.Text = invalidFile;
                Wait(() => failure != null, "corrupt input reports preview error");
                failure = null; input.Text = Path.GetFullPath(args[0]);
                Wait(() => preview.Ready && !preview.Seeking, "valid input recovers after error");
                using (var bitmap = new System.Drawing.Bitmap(app.Width, app.Height))
                { app.DrawToBitmap(bitmap, new System.Drawing.Rectangle(0, 0, app.Width, app.Height)); bitmap.Save(args[1]); }
                app.Close();
                if (failure != null) throw new Exception(failure);
            }
            Console.WriteLine("PASS: close and dispose"); return 0;
        }
        catch (Exception ex) { Console.WriteLine(ex); return 1; }
    }
}
