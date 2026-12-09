using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Reflection;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Xml;

// The exported Figma icons use paths, circles, fills and strokes. Keep their SVGs as
// the editable source; render the resources in memory so the EXE needs no icon files.
internal static class SvgIconRenderer
{
    static readonly Regex Tokens = new Regex(@"[MmLlHhVvCcZz]|[-+]?(?:\d*\.\d+|\d+\.?\d*)(?:[eE][-+]?\d+)?", RegexOptions.Compiled);
    static readonly Dictionary<string, XmlDocument> Documents = new Dictionary<string, XmlDocument>(StringComparer.Ordinal);
    static XmlElement Root(string filename)
    {
        lock (Documents)
        {
            XmlDocument doc;
            if (!Documents.TryGetValue(filename, out doc))
            {
                using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("icons." + filename + ".svg"))
                {
                    if (stream == null) return null;
                    doc = new XmlDocument { XmlResolver = null };
                    using (var reader = XmlReader.Create(stream, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null })) doc.Load(reader);
                }
                Documents.Add(filename, doc);
            }
            return doc.DocumentElement;
        }
    }
    // Draw at the final control size. Downscaling a pre-rendered bitmap causes
    // thin SVG strokes to disappear and WinForms Label.Image can crop it.
    internal static bool Draw(Graphics graphics, string filename, Rectangle bounds, Color? recolor = null, float minimumStrokePixels = 0, bool tintWhite = false)
    {
        var root = Root(filename);
        if (root == null || root.LocalName != "svg" || bounds.Width < 1 || bounds.Height < 1) return false;
        var view = root.GetAttribute("viewBox").Split(new[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries);
        if (view.Length != 4) return false;
        float width = Number(view[2]), height = Number(view[3]);
        if (width <= 0 || height <= 0) return false;
        float scale = Math.Min(bounds.Width / width, bounds.Height / height);
        var state = graphics.Save();
        try
        {
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
            graphics.TranslateTransform(bounds.Left + (bounds.Width - width * scale) / 2f,
                bounds.Top + (bounds.Height - height * scale) / 2f);
            graphics.ScaleTransform(scale, scale);
            graphics.TranslateTransform(-Number(view[0]), -Number(view[1]));
            Render(root, graphics, recolor, scale == 0 ? 0 : minimumStrokePixels / scale, tintWhite);
            return true;
        }
        finally { graphics.Restore(state); }
    }
    internal static Image Load(string filename, Color? recolor = null)
    {
        {
            var root = Root(filename);
            if (root == null || root.LocalName != "svg") return null;
            var view = root.GetAttribute("viewBox").Split(new[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries);
            if (view.Length != 4) return null;
            float width = Number(view[2]), height = Number(view[3]);
            if (width <= 0 || height <= 0 || width > 1024 || height > 1024) return null;
            const int pixelsPerUnit = 4;
            var image = new Bitmap((int)Math.Ceiling(width * pixelsPerUnit), (int)Math.Ceiling(height * pixelsPerUnit));
            try
            {
                using (var graphics = Graphics.FromImage(image))
                {
                    graphics.Clear(Color.Transparent);
                    graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    graphics.ScaleTransform(pixelsPerUnit, pixelsPerUnit);
                    graphics.TranslateTransform(-Number(view[0]), -Number(view[1]));
                    Render(root, graphics, recolor, 0);
                }
                return image;
            }
            catch { image.Dispose(); throw; }
        }
    }
    static float Number(string value) { return float.Parse(value, NumberStyles.Float, CultureInfo.InvariantCulture); }
    static string Attribute(XmlElement node, string name)
    {
        for (XmlElement current = node; current != null; current = current.ParentNode as XmlElement)
            if (current.HasAttribute(name)) return current.GetAttribute(name);
        return "";
    }
    static Color? Paint(XmlElement node, string name, Color? recolor, bool tintWhite)
    {
        string value = Attribute(node, name);
        if (value == "none" || value.Length == 0) return null;
        Color original = ColorTranslator.FromHtml(value);
        // Retain white negative space inside the icon when tinting its foreground.
        return recolor.HasValue && (tintWhite || original.ToArgb() != Color.White.ToArgb()) ? recolor : original;
    }
    static void Render(XmlElement node, Graphics graphics, Color? recolor, float minimumStroke, bool tintWhite = false)
    {
        if (node.LocalName == "defs" || node.LocalName == "clipPath") return;
        if (node.LocalName == "path" || node.LocalName == "circle")
        {
            using (var path = node.LocalName == "path" ? ParsePath(node.GetAttribute("d")) : Circle(node))
            {
                var fill = Paint(node, "fill", recolor, tintWhite);
                if (fill.HasValue) using (var brush = new SolidBrush(fill.Value)) graphics.FillPath(brush, path);
                var stroke = Paint(node, "stroke", recolor, tintWhite);
                if (stroke.HasValue)
                {
                    string weight = Attribute(node, "stroke-width");
                    using (var pen = new Pen(stroke.Value, Math.Max(minimumStroke, weight.Length == 0 ? 1 : Number(weight))))
                    {
                        if (Attribute(node, "stroke-linecap") == "round") pen.StartCap = pen.EndCap = LineCap.Round;
                        if (Attribute(node, "stroke-linejoin") == "round") pen.LineJoin = LineJoin.Round;
                        graphics.DrawPath(pen, path);
                    }
                }
            }
        }
        foreach (XmlNode child in node.ChildNodes)
            if (child is XmlElement) Render((XmlElement)child, graphics, recolor, minimumStroke, tintWhite);
    }
    static GraphicsPath Circle(XmlElement node)
    {
        var path = new GraphicsPath(FillMode.Winding);
        float radius = Number(node.GetAttribute("r"));
        path.AddEllipse(Number(node.GetAttribute("cx")) - radius, Number(node.GetAttribute("cy")) - radius, radius * 2, radius * 2);
        return path;
    }
    static GraphicsPath ParsePath(string data)
    {
        var values = Tokens.Matches(data);
        var path = new GraphicsPath(FillMode.Winding);
        int index = 0;
        char command = '\0';
        PointF point = new PointF(), start = new PointF();
        while (index < values.Count)
        {
            string token = values[index].Value;
            if (token.Length == 1 && char.IsLetter(token[0])) { command = token[0]; index++; }
            if (command == 'Z' || command == 'z') { path.CloseFigure(); point = start; command = '\0'; continue; }
            if (command == '\0') throw new FormatException("Invalid SVG path command");
            bool relative = char.IsLower(command);
            char kind = char.ToUpperInvariant(command);
            PointF next;
            switch (kind)
            {
                case 'M':
                case 'L':
                    next = new PointF(Number(values[index++].Value), Number(values[index++].Value));
                    if (relative) { next.X += point.X; next.Y += point.Y; }
                    if (kind == 'M') { path.StartFigure(); start = next; command = relative ? 'l' : 'L'; }
                    else path.AddLine(point, next);
                    point = next; break;
                case 'H':
                    next = new PointF(Number(values[index++].Value) + (relative ? point.X : 0), point.Y);
                    path.AddLine(point, next); point = next; break;
                case 'V':
                    next = new PointF(point.X, Number(values[index++].Value) + (relative ? point.Y : 0));
                    path.AddLine(point, next); point = next; break;
                case 'C':
                    var a = new PointF(Number(values[index++].Value), Number(values[index++].Value));
                    var b = new PointF(Number(values[index++].Value), Number(values[index++].Value));
                    next = new PointF(Number(values[index++].Value), Number(values[index++].Value));
                    if (relative)
                    {
                        a.X += point.X; a.Y += point.Y; b.X += point.X; b.Y += point.Y;
                        next.X += point.X; next.Y += point.Y;
                    }
                    path.AddBezier(point, a, b, next); point = next; break;
                default: throw new FormatException("Unsupported SVG path command: " + command);
            }
        }
        return path;
    }
}
