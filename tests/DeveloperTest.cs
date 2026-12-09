using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

// A lightweight development launcher for the same application assembly that is
// distributed to users. It writes diagnostic errors outside of the release folder.
internal static class DeveloperTest
{
    static readonly string LogPath = Path.Combine(Path.GetTempPath(), "SocialCoverHelper", "developer-test.log");
    static void Log(string message)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(LogPath));
            File.AppendAllText(LogPath, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " " + message + Environment.NewLine, Encoding.UTF8);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    [STAThread]
    static void Main()
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += delegate(object sender, ThreadExceptionEventArgs args) { Report(args.Exception); };
        AppDomain.CurrentDomain.UnhandledException += delegate(object sender, UnhandledExceptionEventArgs args) {
            Log("Unhandled exception: " + args.ExceptionObject);
        };
        Log("Developer test started (application version " + typeof(SocialVideoCoverHelperApp).Assembly.GetName().Version + ")");
        try { Application.Run(new SocialVideoCoverHelperApp()); }
        catch (Exception error) { Report(error); }
        Log("Developer test closed");
    }

    static void Report(Exception error)
    {
        Log("Error: " + error);
        MessageBox.Show("A development test error was recorded at:\n" + LogPath + "\n\n" + error.Message,
            "Social Video Cover Helper - Developer Test", MessageBoxButtons.OK, MessageBoxIcon.Error);
    }
}
