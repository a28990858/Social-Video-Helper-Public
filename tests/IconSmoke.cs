using System;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;

class IconSmoke
{
    [STAThread] static int Main()
    {
        try
        {
            var assembly = typeof(SocialVideoCoverHelperApp).Assembly;
            var renderer = assembly.GetType("SvgIconRenderer").GetMethod("Load", BindingFlags.Static | BindingFlags.NonPublic);
            string[] names = { "check", "chevron-down", "chevron-up", "clock-cover-settings", "close", "cover-text", "dark",
                "folder-input-output", "font-size", "font", "Information-emblem", "light", "live-preview",
                "loop", "maximize", "minimize", "pause", "play", "position", "text-color-white",
                "turn-backward", "turn-forward", "video-file-emblem" };
            foreach (string name in names)
            {
                if (assembly.GetManifestResourceStream("icons." + name + ".svg") == null)
                    throw new Exception("Not embedded: " + name);
                using (var image = (Bitmap)renderer.Invoke(null, new object[] { name, null }))
                {
                    if (image == null) throw new Exception("Not rendered: " + name);
                    bool visible = false;
                    for (int y = 0; y < image.Height && !visible; ++y)
                        for (int x = 0; x < image.Width; ++x)
                            if (image.GetPixel(x, y).A > 0) { visible = true; break; }
                    if (!visible) throw new Exception("Empty SVG: " + name);
                }
            }
            using (var disabled = (Bitmap)renderer.Invoke(null, new object[] { "clock-cover-settings", Color.FromArgb(156, 163, 175) }))
                if (disabled == null) throw new Exception("Disabled icon missing");
            // The spinner uses the embedded chevron SVG at Figma's 12px slot.
            int[] inkCounts = new int[2];
            foreach (bool up in new[] { true, false })
            {
                using (var arrow = new Bitmap(16, 17))
                using (var g = Graphics.FromImage(arrow))
                {
                    g.Clear(Color.White);
                    var spinner = assembly.GetType("SpinnerArrow");
                    spinner.GetMethod("DrawChevron", BindingFlags.Static | BindingFlags.NonPublic)
                        .Invoke(null, new object[] { g, new Rectangle(0, 0, 16, 17), up, Color.FromArgb(34, 34, 36) });
                    int left = 16, right = -1, inkCount = 0;
                    for (int y = 0; y < 17; y++) for (int x = 0; x < 16; x++)
                        if (arrow.GetPixel(x, y).R < 200) { left = Math.Min(left, x); right = Math.Max(right, x); inkCount++; }
                    if (right < left || left < 2 || right > 13)
                        throw new Exception("Spinner chevron exceeds its centered 12px SVG slot (up=" + up + ", left=" + left + ", right=" + right + ")");
                    inkCounts[up ? 0 : 1] = inkCount;
                }
            }
            if (Math.Abs(inkCounts[0] - inkCounts[1]) > 3)
                throw new Exception("SVG up/down arrows differ in apparent size: " + inkCounts[0] + " / " + inkCounts[1]);
            // Figma's 32px measurement is the entire SVG frame, including its
            // transparent margins. Drawing the frame must preserve that space.
            var draw = assembly.GetType("SvgIconRenderer").GetMethod("Draw", BindingFlags.Static | BindingFlags.NonPublic);
            using (var fileGlyph = new Bitmap(32, 32))
            using (var g = Graphics.FromImage(fileGlyph))
            {
                draw.Invoke(null, new object[] { g, "video-file-emblem", new Rectangle(0, 0, 32, 32),
                    Color.FromArgb(8, 122, 255), 0f });
                int top = 32, bottom = -1, left = 32, right = -1;
                for (int y = 0; y < 32; ++y) for (int x = 0; x < 32; ++x)
                    if (fileGlyph.GetPixel(x, y).A > 40) { top = Math.Min(top, y); bottom = Math.Max(bottom, y); }
                for (int y = 0; y < 32; ++y) for (int x = 0; x < 32; ++x)
                    if (fileGlyph.GetPixel(x, y).A > 40) { left = Math.Min(left, x); right = Math.Max(right, x); }
                if (top < 2 || bottom > 29 || left < 2 || right > 29 || bottom - top + 1 < 20)
                    throw new Exception("Video SVG margins were lost when sizing its 32px frame");
            }
            // Figma uses a 60px circular button with a 36px SVG slot. Verify
            // both playback states stay within that slot instead of filling the button.
            var playbackType = assembly.GetType("PlaybackButton");
            using (var button = (Button)Activator.CreateInstance(playbackType))
            {
                button.Size = new Size(60, 60);
                foreach (bool playing in new[] { false, true })
                {
                    playbackType.GetField("Playing").SetValue(button, playing);
                    using (var frame = new Bitmap(60, 60))
                    {
                        button.DrawToBitmap(frame, new Rectangle(0, 0, 60, 60));
                        int minX = 60, maxX = -1, minY = 60, maxY = -1;
                        for (int y = 0; y < 60; y++) for (int x = 0; x < 60; x++)
                        {
                            Color c = frame.GetPixel(x, y);
                            if (c.R < 70 && c.G > 80 && c.B > 180)
                            { minX = Math.Min(minX, x); maxX = Math.Max(maxX, x); minY = Math.Min(minY, y); maxY = Math.Max(maxY, y); }
                        }
                        if (maxX < 0 || minX < 12 || maxX > 50 || minY < 12 || maxY > 47)
                            throw new Exception("Playback SVG exceeds its 36px design slot (playing=" + playing + ")");
                    }
                }
            }
            Console.WriteLine("PASS: " + names.Length + " embedded Figma SVGs render and support disabled colors");
            Console.WriteLine("PASS: file input SVG preserves transparent margins within its 32px frame");
            Console.WriteLine("PASS: play and pause SVGs fit the 36px icon slot in a 60px button");
            return 0;
        }
        catch (Exception e) { Console.Error.WriteLine(e); return 1; }
    }
}
