using System;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

class SelectorSmoke
{
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessage(IntPtr window, uint message, IntPtr character, IntPtr unused);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr window);
    [DllImport("user32.dll")] static extern IntPtr GetFocus();
    static T Field<T>(object target, string name) { return (T)target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(target); }
    static void Choose(Control selector, ComboBox source, int index)
    {
        typeof(Control).GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(selector, new object[] { EventArgs.Empty });
        Application.DoEvents();
        var menu = (ContextMenuStrip)selector.GetType().GetField("ActiveMenu", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(selector);
        if (menu == null || menu.IsDisposed) throw new Exception("Selector menu did not open");
        if (menu.GetType().Name != "UiDropDownMenu" || menu.Region == null || menu.Width != selector.Width ||
            menu.Region.IsVisible(0, 0) || menu.Items.Cast<ToolStripItem>().Any(item => item.Font.FontFamily.Name != "Roboto"))
            throw new Exception("Selector menu must be rounded and match the input width: " + menu.Size + " / " + selector.Size);
        if (Math.Abs(menu.Height - (menu.Items.Count * 28 + 2)) > 2)
            throw new Exception("Color/Position option rows do not match Figma's 28px rows: " + menu.Size);
        menu.Items[index].Select(); Application.DoEvents();
        using (var painted = new Bitmap(menu.Width, menu.Height))
        {
            menu.DrawToBitmap(painted, new Rectangle(Point.Empty, painted.Size));
            var bounds = menu.Items[index].Bounds;
            Color hover = painted.GetPixel(bounds.Left + 3, bounds.Top + bounds.Height / 2);
            if (Math.Abs(hover.R - 233) > 5 || Math.Abs(hover.G - 237) > 5 || Math.Abs(hover.B - 242) > 5)
                throw new Exception("Hovered Color/Position item must use Figma #E9EDF2, got " + hover);
            int inkTop = bounds.Bottom, inkBottom = bounds.Top - 1;
            for (int y = bounds.Top; y < bounds.Bottom; y++)
                for (int x = bounds.Left + 8; x < Math.Min(bounds.Right - 5, bounds.Left + 49); x++)
                {
                    Color pixel = painted.GetPixel(x, y);
                    if (pixel.R < 95 && pixel.G < 95 && pixel.B < 95)
                    { inkTop = Math.Min(inkTop, y); inkBottom = Math.Max(inkBottom, y); }
                }
            if (inkBottom < inkTop || Math.Abs((inkTop + inkBottom) / 2.0 - (bounds.Top + bounds.Bottom - 1) / 2.0) > 2)
                throw new Exception("Option label is not vertically centered: ink=" + inkTop + ".." + inkBottom + " row=" + bounds);
        }
        menu.Items[index].PerformClick(); Application.DoEvents();
        if (source.SelectedIndex != index) throw new Exception("Selected item was not applied");
        if (!menu.IsDisposed) throw new Exception("Closed selector menu was not disposed");
    }
    static void ChooseFont(Control selector, ComboBox source, string query)
    {
        var watch = Stopwatch.StartNew();
        typeof(Control).GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(selector, new object[] { EventArgs.Empty });
        Application.DoEvents(); watch.Stop();
        if (watch.ElapsedMilliseconds > 2500) throw new Exception("Opening font search took " + watch.ElapsedMilliseconds + " ms");
        var type = selector.GetType();
        var popup = (ToolStripDropDown)type.GetField("ActiveFontPopup", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(selector);
        var search = (TextBox)type.GetField("FontSearch", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(selector);
        var list = (ListBox)type.GetField("FontList", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(selector);
        if (popup == null || !popup.Visible || !search.Focused || !ReferenceEquals(search.Parent, selector)) throw new Exception("Search must use the original font field");
        if (popup.GetType().Name != "UiFontDropDown" || popup.Size != new Size(Math.Max(selector.Width, 324), 242) ||
            popup.Region == null || popup.Region.IsVisible(0, 0) || list.ItemHeight != 28)
            throw new Exception("Font menu must use eight 28px design rows in a 242px rounded popup: " + popup.Size);
        var doubleBuffered = (bool)typeof(Control).GetProperty("DoubleBuffered", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(list, null);
        if (list.GetType().Name != "UiFontListBox" || !doubleBuffered)
            throw new Exception("Font list must use buffered row painting to prevent hover flashing");
        if (SendMessage(list.Handle, 0x0014, IntPtr.Zero, IntPtr.Zero) != (IntPtr)1)
            throw new Exception("Font list must suppress native background erasing between hover frames");
        var hoverMethod = list.GetType().GetMethod("SetHoveredIndex", BindingFlags.Instance | BindingFlags.NonPublic);
        int hoverIndex = Math.Min(list.TopIndex + 2, list.Items.Count - 1);
        hoverMethod.Invoke(list, new object[] { hoverIndex });
        Application.DoEvents();
        var hoveredRow = list.GetItemRectangle(hoverIndex);
        using (var firstHover = new Bitmap(list.Width, list.Height))
        using (var repeatedHover = new Bitmap(list.Width, list.Height))
        {
            list.DrawToBitmap(firstHover, new Rectangle(Point.Empty, firstHover.Size));
            for (int move = 0; move < 12; ++move)
                hoverMethod.Invoke(list, new object[] { hoverIndex });
            Application.DoEvents();
            list.DrawToBitmap(repeatedHover, new Rectangle(Point.Empty, repeatedHover.Size));
            Color first = firstHover.GetPixel(hoveredRow.Left + 3, hoveredRow.Top + hoveredRow.Height / 2);
            Color repeated = repeatedHover.GetPixel(hoveredRow.Left + 3, hoveredRow.Top + hoveredRow.Height / 2);
            if (Math.Abs(first.R - 239) > 5 || Math.Abs(first.G - 243) > 5 || Math.Abs(first.B - 246) > 5 || first.ToArgb() != repeated.ToArgb())
                throw new Exception("Font hover row must remain steadily painted without a white frame: " + first + " / " + repeated);
        }
        if (popup.Items.Count != 1 || ((ToolStripControlHost)popup.Items[0]).Control.Controls.Count != 1) throw new Exception("Dropdown contains an extra search field");
        search.Text = query; Application.DoEvents();
        if (list.Items.Count == 0 || list.Items.Count >= source.Items.Count) throw new Exception("Font search did not filter");
        object selected = list.Items[list.TopIndex];
        PostMessage(list.Handle, 0x0201, (IntPtr)1, (IntPtr)0x000A000A);
        PostMessage(list.Handle, 0x0202, IntPtr.Zero, (IntPtr)0x000A000A);
        Application.DoEvents();
        if (!ReferenceEquals(source.SelectedItem, selected) || !popup.IsDisposed || search.Text != source.Text) throw new Exception("Font selection did not apply and close: selected=" + source.SelectedItem + " expected=" + selected + " popup=" + popup.Visible + " list=" + list.SelectedItem + " focus=" + GetFocus());
        Console.WriteLine("PASS Font search '" + query + "' opened in " + watch.ElapsedMilliseconds + " ms, filtered and selected");
    }
    static void TypeFontName(Control selector)
    {
        typeof(Control).GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(selector, new object[] { EventArgs.Empty });
        Application.DoEvents();
        var type = selector.GetType();
        var search = (TextBox)type.GetField("FontSearch", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(selector);
        foreach (char character in "Arial")
        {
            SendMessage(search.Handle, 0x0102, (IntPtr)character, IntPtr.Zero);
            Application.DoEvents();
            if (!search.Focused || !"Arial".StartsWith(search.Text, StringComparison.Ordinal) || search.Text.Length == 0)
                throw new Exception("Font search lost typing focus or replaced the typed name: " + search.Text);
        }
        if (search.Text != "Arial") throw new Exception("Could not type full font name continuously: " + search.Text);
        var popup = (ToolStripDropDown)type.GetField("ActiveFontPopup", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(selector);
        popup.Close(); Application.DoEvents();
        Console.WriteLine("PASS Font name accepts continuous typing");
    }
    static void EditFontNameAtCaret(Control selector, ComboBox source)
    {
        var type = selector.GetType();
        var search = (TextBox)type.GetField("FontSearch", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(selector);
        typeof(Control).GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(search, new object[] { EventArgs.Empty });
        Application.DoEvents();
        search.Text = "Arial";
        search.Focus(); search.SelectionStart = 3; search.SelectionLength = 0;
        string original = search.Text;
        typeof(Control).GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(search, new object[] { EventArgs.Empty });
        Application.DoEvents();
        if (search.SelectionStart != 3 || search.SelectionLength != 0)
            throw new Exception("Clicking inside a font name unexpectedly selects or moves the caret");
        SendMessage(search.Handle, 0x0102, (IntPtr)'x', IntPtr.Zero); Application.DoEvents();
        if (search.Text != original.Insert(3, "x") || source.Text != original)
            throw new Exception("Typing in the middle of a font name must not reset or commit the search");
        var popup = (ToolStripDropDown)type.GetField("ActiveFontPopup", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(selector);
        popup.Close(); Application.DoEvents();
        Console.WriteLine("PASS Font name can be edited at the cursor without selecting all");
    }
    static void TypeAfterMouseClick(Form app, Control selector)
    {
        var search = (TextBox)selector.GetType().GetField("FontSearch", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(selector);
        SetForegroundWindow(app.Handle); app.Activate();
        IntPtr position = (IntPtr)((search.Height / 2 << 16) | 20);
        SendMessage(search.Handle, 0x0201, (IntPtr)1, position);
        SendMessage(search.Handle, 0x0202, IntPtr.Zero, position);
        Application.DoEvents();
        if (GetFocus() != search.Handle) throw new Exception("Font text field does not own keyboard focus after opening suggestions");
        var popup = (ToolStripDropDown)selector.GetType().GetField("ActiveFontPopup", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(selector);
        if (popup == null || !popup.Visible) throw new Exception("Font suggestions closed after clicking in the input");
        var source = Field<ComboBox>(app, "fontChoice");
        object previousFont = source.SelectedItem;
        if (search.Text != "" || previousFont == null) throw new Exception("Clicking Font must open an empty, independent search field");
        foreach (char character in "Arial")
        {
            SendMessage(GetFocus(), 0x0102, (IntPtr)character, IntPtr.Zero);
            Application.DoEvents();
            if (!popup.Visible) throw new Exception("Font suggestions closed while entering a search term");
        }
        var list = (ListBox)selector.GetType().GetField("FontList", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(selector);
        if (search.Text != "Arial" || !search.Focused || list.Items.Count == 0 || list.Items.Count >= source.Items.Count ||
            !ReferenceEquals(source.SelectedItem, previousFont))
            throw new Exception("Typing after clicking must filter font suggestions without changing the chosen font: " + search.Text);
        popup.Close(); Application.DoEvents();
        Console.WriteLine("PASS Mouse click and native character events search the font field");
    }
    static void CancelFromBlankArea(Form app, Control selector, ComboBox source)
    {
        typeof(Control).GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(selector, new object[] { EventArgs.Empty });
        Application.DoEvents();
        var type = selector.GetType();
        var popup = (ToolStripDropDown)type.GetField("ActiveFontPopup", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(selector);
        var search = (TextBox)type.GetField("FontSearch", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(selector);
        object original = source.SelectedItem;
        search.Text = "uncommitted query";
        Control blank = Field<Panel>(app, "sourceCard");
        PostMessage(blank.Handle, 0x0201, (IntPtr)1, (IntPtr)0x000A000A);
        PostMessage(blank.Handle, 0x0202, IntPtr.Zero, (IntPtr)0x000A000A);
        Application.DoEvents();
        if (popup.Visible || !ReferenceEquals(source.SelectedItem, original) || search.Text != source.Text)
            throw new Exception("Clicking a non-focusable blank area must cancel and restore the original font");
        Console.WriteLine("PASS Clicking blank space cancels font search and restores the original font");
    }
    static void CancelFromOutsideWindow(Form app, Control selector, ComboBox source)
    {
        typeof(Control).GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(selector, new object[] { EventArgs.Empty });
        Application.DoEvents();
        var type = selector.GetType();
        var popup = (ToolStripDropDown)type.GetField("ActiveFontPopup", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(selector);
        var search = (TextBox)type.GetField("FontSearch", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(selector);
        object original = source.SelectedItem;
        search.Text = "uncommitted query";
        using (var other = new Form { ShowInTaskbar = false })
        {
            other.Show(); other.Activate(); Application.DoEvents();
            other.Close(); app.Activate(); Application.DoEvents();
        }
        if (popup.Visible || !ReferenceEquals(source.SelectedItem, original) || search.Text != source.Text)
            throw new Exception("Leaving the application must cancel and restore the original font");
        Console.WriteLine("PASS Leaving the application restores the original font");
    }
    static void ChooseFontViaMouse(Control selector, ComboBox source)
    {
        typeof(Control).GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(selector, new object[] { EventArgs.Empty });
        Application.DoEvents();
        var type = selector.GetType();
        var popup = (ToolStripDropDown)type.GetField("ActiveFontPopup", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(selector);
        var search = (TextBox)type.GetField("FontSearch", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(selector);
        var list = (ListBox)type.GetField("FontList", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(selector);
        search.Text = "Segoe";
        if (list.Items.Count < 4) throw new Exception("Need several fonts to test selecting a lower row");
        int row = 3;
        object expected = list.Items[list.TopIndex + row];
        int y = row * list.ItemHeight + 10;
        IntPtr location = (IntPtr)((y << 16) | 10);
        PostMessage(list.Handle, 0x0201, (IntPtr)1, location);
        PostMessage(list.Handle, 0x0202, IntPtr.Zero, location);
        Application.DoEvents();
        if (!ReferenceEquals(source.SelectedItem, expected) || popup.Visible || search.Text != source.Text)
            throw new Exception("Clicking a font suggestion must commit it before the popup closes: expected=" + expected + ", selected=" + source.SelectedItem + ", visible=" + popup.Visible + ", search=" + search.Text);
        Console.WriteLine("PASS Clicking a suggestion selects the font and closes the popup");
    }
    static void ScrollAndChooseFont(Control selector, ComboBox source)
    {
        typeof(Control).GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(selector, new object[] { EventArgs.Empty });
        Application.DoEvents();
        var type = selector.GetType();
        var popup = (ToolStripDropDown)type.GetField("ActiveFontPopup", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(selector);
        var list = (ListBox)type.GetField("FontList", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(selector);
        list.Focus(); Application.DoEvents();
        if (!popup.Visible) throw new Exception("Popup closed when the user moved focus to the font list");
        list.TopIndex = Math.Min(30, list.Items.Count - 1); Application.DoEvents();
        if (!popup.Visible) throw new Exception("Popup closed while scrolling font choices");
        int beforeWheel = list.TopIndex;
        SendMessage(list.Handle, 0x020A, (IntPtr)(-120 << 16), IntPtr.Zero);
        Application.DoEvents();
        if (!popup.Visible || list.TopIndex == beforeWheel)
            throw new Exception("Mouse wheel must scroll font suggestions without closing them");
        object expected = list.Items[list.TopIndex + 1];
        IntPtr location = (IntPtr)((list.ItemHeight + 10 << 16) | 10);
        PostMessage(list.Handle, 0x0201, (IntPtr)1, location);
        PostMessage(list.Handle, 0x0202, IntPtr.Zero, location);
        Application.DoEvents();
        if (!ReferenceEquals(source.SelectedItem, expected) || popup.Visible)
            throw new Exception("A font selected after scrolling must be applied");
        Console.WriteLine("PASS Scroll, focus, and choose another font");
    }
    [STAThread] static int Main()
    {
        try
        {
            Application.EnableVisualStyles();
            using (var app = new SocialVideoCoverHelperApp())
            {
                app.ShowInTaskbar = false; app.Show(); Application.DoEvents();
                var font = Field<ComboBox>(app, "fontChoice");
                var selector = Field<Control>(app, "fontSelector");
                Console.WriteLine("Font items: " + font.Items.Count);
                ChooseFont(selector, font, "Segoe");
                ChooseFont(selector, font, "Arial");
                TypeFontName(selector);
                TypeAfterMouseClick(app, selector);
                EditFontNameAtCaret(selector, font);
                CancelFromBlankArea(app, selector, font);
                CancelFromOutsideWindow(app, selector, font);
                ChooseFontViaMouse(selector, font);
                ScrollAndChooseFont(selector, font);
                typeof(Control).GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(selector, new object[] { EventArgs.Empty });
                Application.DoEvents();
                var popup = (ToolStripDropDown)selector.GetType().GetField("ActiveFontPopup", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(selector);
                var search = (TextBox)selector.GetType().GetField("FontSearch", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(selector);
                var list = (ListBox)selector.GetType().GetField("FontList", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(selector);
                if (list.Items.Count != font.Items.Count) throw new Exception("Clicking selected font should show all choices");
                search.Text = "temporary query";
                Field<TextBox>(app, "caption").Focus(); Application.DoEvents();
                if (popup.Visible) throw new Exception("Font suggestions should close when editing another field");
                if (search.Text != font.Text) throw new Exception("Cancelling search should restore selected font");
                Console.WriteLine("PASS Original font field restores selected value after cancelling");
                Choose(Field<Control>(app, "colorSelector"), Field<ComboBox>(app, "color"), 1);
                Choose(Field<Control>(app, "positionSelector"), Field<ComboBox>(app, "position"), 2);
                Console.WriteLine("PASS Color and Position menus open, select, and close without crashing");
                app.Close();
            }
            return 0;
        }
        catch (Exception e) { Console.Error.WriteLine(e); return 1; }
    }
}
