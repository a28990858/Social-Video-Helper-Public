using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

class UiMediaSmoke
{
    static T Field<T>(object app, string name) { return (T)app.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(app); }
    static void Call(object app, string name, params object[] args) { app.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(app, args); }
    static void Wait(Func<bool> predicate, string message) { var sw = Stopwatch.StartNew(); while (!predicate() && sw.ElapsedMilliseconds < 15000) { Application.DoEvents(); Thread.Sleep(20); } if (!predicate()) throw new Exception(message); Console.WriteLine("PASS " + message); }
    static string[] RenderTemps(string folder)
    {
        return Directory.GetFiles(folder, "social-video-helper.rendering.*").OrderBy(path => path).ToArray();
    }
    [STAThread] static int Main(string[] args)
    {
        try
        {
            Application.EnableVisualStyles();
            using (var app = new SocialVideoCoverHelperApp())
            {
                app.ShowInTaskbar = false; app.StartPosition = FormStartPosition.Manual; app.Left = -3000; app.Show();
                Field<TextBox>(app, "input").Text = Path.GetFullPath(args[0]); var preview = Field<MediaFoundationPreview>(app, "preview");
                Wait(() => preview.Ready && !preview.Playing && !Field<bool>(app,"primingPreviewFrame") && !Field<bool>(app,"restoreVolumeAfterPrime"), "video loaded and paused");
                Call(app, "SkipPreview", 10d); Wait(() => !preview.Seeking && Math.Abs(preview.Position - 10) < .3, "skip forward 10 seconds");
                Call(app, "SkipPreview", -10d); Wait(() => !preview.Seeking && preview.Position < .3, "skip back 10 seconds");
                Call(app, "SkipPreview", -10d); Wait(() => !preview.Seeking && preview.Position < .3, "skip clamps at start");
                Field<Button>(app,"previewPlay").PerformClick(); Wait(() => preview.Playing && Field<Button>(app,"previewPlay").AccessibleName.StartsWith("Playing"), "playing state visual");
                Field<Button>(app,"previewPlay").PerformClick(); Wait(() => !preview.Playing && Field<Button>(app,"previewPlay").AccessibleName.StartsWith("Paused"), "paused state visual");
                string folder = Path.GetDirectoryName(args[0]);
                string[] initialTemps = RenderTemps(folder);
                foreach (var mode in new[] { "imageMode", "compressMode", "coverVideoMode" })
                {
                    Field<RadioButton>(app,mode).Checked = true;
                    string path = Path.Combine(folder, mode + "-" + Guid.NewGuid().ToString("N") + (mode == "imageMode" ? ".png" : ".mp4"));
                    string legacyTemp = path + ".rendering" + Path.GetExtension(path);
                    File.WriteAllText(legacyTemp, "existing file");
                    Field<TextBox>(app,"output").Text = path; Field<TextBox>(app,"coverTime").Text = "00:00:00.0";
                    Field<TextBox>(app,"hold").Text = "0.1";
                    bool done = false;
                    using (var timer = new System.Windows.Forms.Timer { Interval = 100 })
                    {
                        timer.Tick += delegate {
                            foreach (Form f in Application.OpenForms.Cast<Form>().ToArray()) if (f != app && f.Text == "Done")
                            {
                                done = true; using (var bitmap = new Bitmap(f.Width, f.Height)) { f.DrawToBitmap(bitmap, new Rectangle(0,0,f.Width,f.Height)); bitmap.Save(Path.Combine(folder, "done.png")); } f.Close();
                            }
                        };
                        timer.Start(); Call(app,"CreateClick", app, EventArgs.Empty); timer.Stop();
                    }
                    if (!done || !File.Exists(path) || new FileInfo(path).Length == 0) throw new Exception("Export failed: " + mode);
                    if (File.ReadAllText(legacyTemp) != "existing file") throw new Exception("Existing file was overwritten");
                    File.Delete(legacyTemp);
                    if (!RenderTemps(folder).SequenceEqual(initialTemps)) throw new Exception("Temporary output remained");
                    Console.WriteLine("PASS export " + mode + " => " + path);
                }
                string cancelledPath = Path.Combine(folder, "cancelled-" + Guid.NewGuid().ToString("N") + ".mp4");
                string legacyCancelledTemp = cancelledPath + ".rendering.mp4";
                File.WriteAllText(legacyCancelledTemp, "existing file");
                Field<TextBox>(app,"output").Text = cancelledPath; Field<TextBox>(app,"hold").Text = "120";
                using (var timer = new System.Windows.Forms.Timer { Interval = 100 })
                {
                    timer.Tick += delegate { if (Field<Process>(app,"activeProcess") != null) { timer.Stop(); Call(app,"CancelClick",app,EventArgs.Empty); } };
                    timer.Start(); Call(app,"CreateClick",app,EventArgs.Empty); timer.Stop();
                }
                if (!Field<bool>(app,"cancelRequested") || File.Exists(cancelledPath) || Field<bool>(app,"working") ||
                    !RenderTemps(folder).SequenceEqual(initialTemps)) throw new Exception("Cancellation did not clean up export");
                if (File.ReadAllText(legacyCancelledTemp) != "existing file") throw new Exception("Cancellation changed an existing file");
                File.Delete(legacyCancelledTemp);
                Console.WriteLine("PASS active export cancellation cleans temporary files and restores UI");
            }
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }
}
