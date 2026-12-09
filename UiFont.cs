using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Text;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;

// Register the bundled Roboto faces only for this process. No system font
// installation is required, and the memory must stay alive while forms exist.
internal static class EmbeddedUiFont
{
    // The Figma layout is measured in physical pixels. A system-DPI-aware EXE
    // must request fewer font points when Windows is set to 125% or 150%.
    [DllImport("user32.dll")]
    static extern uint GetDpiForSystem();

    static float SystemDpi
    {
        get
        {
            try { return Math.Max(96, GetDpiForSystem()); }
            catch (EntryPointNotFoundException) { return 96; }
        }
    }
    internal static float PointScale { get { return 96f / SystemDpi; } }
    [DllImport("gdi32.dll", EntryPoint = "AddFontMemResourceEx")]
    static extern IntPtr AddFontMemResourceEx(IntPtr data, uint length, IntPtr reserved, ref uint faces);

    [DllImport("gdi32.dll", EntryPoint = "RemoveFontMemResourceEx")]
    static extern bool RemoveFontMemResourceEx(IntPtr handle);

    static readonly PrivateFontCollection fonts = new PrivateFontCollection();
    static readonly List<IntPtr> allocations = new List<IntPtr>();
    static readonly List<IntPtr> registered = new List<IntPtr>();
    static readonly FontFamily roboto;

    static EmbeddedUiFont()
    {
        AddFace("fonts.Roboto-Regular.ttf");
        AddFace("fonts.Roboto-Bold.ttf");
        foreach (FontFamily family in fonts.Families)
            if (String.Equals(family.Name, "Roboto", StringComparison.OrdinalIgnoreCase))
            { roboto = family; break; }
        AppDomain.CurrentDomain.ProcessExit += delegate {
            foreach (IntPtr handle in registered) RemoveFontMemResourceEx(handle);
            foreach (IntPtr data in allocations) Marshal.FreeHGlobal(data);
            fonts.Dispose();
        };
    }

    static void AddFace(string resourceName)
    {
        using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName))
        {
            if (stream == null) return;
            using (var buffer = new MemoryStream())
            {
                stream.CopyTo(buffer);
                byte[] bytes = buffer.ToArray();
                IntPtr data = Marshal.AllocHGlobal(bytes.Length);
                try
                {
                    Marshal.Copy(bytes, 0, data, bytes.Length);
                    fonts.AddMemoryFont(data, bytes.Length);
                    uint count = 0;
                    IntPtr handle = AddFontMemResourceEx(data, (uint)bytes.Length, IntPtr.Zero, ref count);
                    if (handle != IntPtr.Zero) registered.Add(handle);
                    allocations.Add(data);
                }
                catch
                {
                    Marshal.FreeHGlobal(data);
                    throw;
                }
            }
        }
    }

    internal static Font Create(float points, FontStyle style = FontStyle.Regular, GraphicsUnit unit = GraphicsUnit.Point)
    {
        float size = unit == GraphicsUnit.Point ? points * PointScale : points;
        if (roboto == null) return new Font("Segoe UI", size, style, unit);
        return new Font(roboto, size, roboto.IsStyleAvailable(style) ? style : FontStyle.Regular, unit);
    }
}
