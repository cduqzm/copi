using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("copi")]
[assembly: AssemblyProduct("copi")]
[assembly: AssemblyVersion("0.1.0")]

static class Native
{
    public delegate IntPtr KeyboardProc(int code, IntPtr message, IntPtr data);
    [DllImport("user32.dll")] public static extern IntPtr SetWindowsHookEx(int type, KeyboardProc proc, IntPtr module, int thread);
    [DllImport("user32.dll")] public static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr message, IntPtr data);
    [DllImport("user32.dll")] public static extern short GetAsyncKeyState(Keys key);
    [DllImport("user32.dll")] public static extern void keybd_event(byte key, byte scan, int flags, IntPtr extra);
    [DllImport("kernel32.dll")] public static extern IntPtr GetModuleHandle(string name);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int RegisterWindowMessage(string name);
    [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr window, int message, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] public static extern bool AllowSetForegroundWindow(int process);
    [DllImport("user32.dll")] public static extern int GetDpiForWindow(IntPtr window);
    [DllImport("dwmapi.dll")] public static extern int DwmFlush();
    [DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
}

class Copi : NativeWindow
{
    const int KeyboardHook = 13, WmKeyDown = 0x0100;
    const byte UnusedKey = 0xFF;
    static readonly int PickMessage = Native.RegisterWindowMessage("copi.pick");

    readonly Native.KeyboardProc onKey;
    bool held;

    [STAThread]
    static void Main(string[] args)
    {
        bool background = Array.IndexOf(args, "/background") >= 0;
        bool first;
        using (new Mutex(true, "copi", out first))
        {
            if (!first)
            {
                if (background) return;
                Native.AllowSetForegroundWindow(-1);
                Native.PostMessage((IntPtr)0xffff, PickMessage, IntPtr.Zero, IntPtr.Zero);
                return;
            }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            new Copi();
            if (!background) Pick();
            Application.Run();
        }
    }

    Copi()
    {
        CreateHandle(new CreateParams());

        var tray = new NotifyIcon();
        using (var icon = Assembly.GetExecutingAssembly().GetManifestResourceStream("app.ico"))
            tray.Icon = new Icon(icon, SystemInformation.SmallIconSize);
        tray.Text = "copi (Win+Shift+C)";
        tray.ContextMenu = new ContextMenu(new[]
        {
            new MenuItem("Pick color", delegate { Pick(); }),
            new MenuItem("Quit copi", delegate { tray.Visible = false; Application.Exit(); })
        });
        tray.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) Pick(); };
        tray.Visible = true;

        onKey = OnKey;
        if (Native.SetWindowsHookEx(KeyboardHook, onKey, Native.GetModuleHandle(null), 0) == IntPtr.Zero)
            tray.ShowBalloonTip(5000, "Win+Shift+C doesn't work", "Click the copi icon here to pick a color.", ToolTipIcon.Warning);
    }

    static bool Down(Keys key) { return Native.GetAsyncKeyState(key) < 0; }

    IntPtr OnKey(int code, IntPtr message, IntPtr data)
    {
        if (code == 0 && Marshal.ReadInt32(data) == (int)Keys.C)
        {
            if ((int)message != WmKeyDown) held = false;
            else if (held) return (IntPtr)1;
            else if ((Down(Keys.LWin) || Down(Keys.RWin)) && Down(Keys.ShiftKey) && !Down(Keys.ControlKey) && !Down(Keys.Menu))
            {
                held = true;
                TapUnusedKey();
                Native.PostMessage(Handle, PickMessage, IntPtr.Zero, IntPtr.Zero);
                return (IntPtr)1;
            }
        }
        return Native.CallNextHookEx(IntPtr.Zero, code, message, data);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == PickMessage) Pick();
        else base.WndProc(ref m);
    }

    static void Pick()
    {
        while (Application.OpenForms.Count > 0) Application.OpenForms[0].Dispose();
        Native.DwmFlush();
        var picker = new Picker();
        picker.Show();
        TapUnusedKey();
        picker.Activate();
    }

    static void TapUnusedKey()
    {
        Native.keybd_event(UnusedKey, 0, 0, IntPtr.Zero);
        Native.keybd_event(UnusedKey, 0, 2, IntPtr.Zero);
    }
}

class Picker : Form
{
    const int LensPixels = 13;

    readonly Bitmap screen;
    readonly int zoom;
    Point tip;

    public Picker()
    {
        Rectangle all = SystemInformation.VirtualScreen;
        screen = new Bitmap(all.Width, all.Height, PixelFormat.Format32bppRgb);
        using (var g = Graphics.FromImage(screen)) g.CopyFromScreen(all.Location, Point.Empty, all.Size);

        Text = "copi picker";
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        Bounds = all;
        ShowInTaskbar = false;
        TopMost = true;
        DoubleBuffered = true;
        Cursor = Cursors.Cross;
        zoom = 10 * Native.GetDpiForWindow(Handle) / 96;
        tip = PointToClient(Cursor.Position);
    }

    Rectangle Lens()
    {
        int size = LensPixels * zoom, gap = 2 * zoom;
        Rectangle area = RectangleToClient(Screen.FromPoint(PointToScreen(tip)).Bounds);
        return new Rectangle(
            tip.X + gap + size >= area.Right ? tip.X - gap - size : tip.X + gap,
            tip.Y + gap + size >= area.Bottom ? tip.Y - gap - size : tip.Y + gap,
            size, size);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (e.Location == tip) return;
        Invalidate(Rectangle.Inflate(Lens(), 2, 2));
        tip = e.Location;
        Invalidate(Rectangle.Inflate(Lens(), 2, 2));
        Update();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Rectangle lens = Lens();
        int half = LensPixels / 2;
        var g = e.Graphics;
        g.InterpolationMode = InterpolationMode.NearestNeighbor;
        g.PixelOffsetMode = PixelOffsetMode.Half;
        g.FillRectangle(Brushes.Black, lens);
        g.DrawImage(screen, lens, new Rectangle(tip.X - half, tip.Y - half, LensPixels, LensPixels), GraphicsUnit.Pixel);
        g.PixelOffsetMode = PixelOffsetMode.Default;
        Outline(g, lens);
        Outline(g, new Rectangle(lens.X + half * zoom, lens.Y + half * zoom, zoom, zoom));
    }

    static void Outline(Graphics g, Rectangle r)
    {
        g.DrawRectangle(Pens.White, r.X - 1, r.Y - 1, r.Width + 1, r.Height + 1);
        g.DrawRectangle(Pens.Black, r.X - 2, r.Y - 2, r.Width + 3, r.Height + 3);
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        e.Graphics.DrawImage(screen, e.ClipRectangle, e.ClipRectangle, GraphicsUnit.Pixel);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
        {
            var chip = new Chip(screen.GetPixel(e.X, e.Y), PointToScreen(e.Location));
            chip.Show();
            chip.Activate();
        }
        Close();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Escape) Close();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) screen.Dispose();
        base.Dispose(disposing);
    }
}

class Chip : Form
{
    static readonly Color Surface = ColorTranslator.FromHtml("#19191b");
    static readonly Color Raised = ColorTranslator.FromHtml("#232325");
    static readonly Color Pressed = ColorTranslator.FromHtml("#2d2d30");
    static readonly Color Hairline = ColorTranslator.FromHtml("#39393c");
    static readonly Color Primary = ColorTranslator.FromHtml("#ededed");
    static readonly Color Secondary = ColorTranslator.FromHtml("#a1a1a6");

    readonly float scale;
    readonly Button copy;

    public Chip(Color color, Point at)
    {
        string hex = string.Format("#{0:X2}{1:X2}{2:X2}", color.R, color.G, color.B);
        string rgb = string.Format("rgb({0}, {1}, {2})", color.R, color.G, color.B);

        Text = "copi " + hex;
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        KeyPreview = true;
        BackColor = Surface;
        Location = at;
        scale = Native.GetDpiForWindow(Handle) / 96f;

        int round = 2, border = ColorTranslator.ToWin32(Hairline);
        Native.DwmSetWindowAttribute(Handle, 33, ref round, 4);
        Native.DwmSetWindowAttribute(Handle, 34, ref border, 4);

        copy = Row("Copy color", hex, 184, 44, "Segoe UI Semibold", 14, Primary);
        copy.TextAlign = ContentAlignment.MiddleCenter;
        copy.Padding = Padding.Empty;
        copy.BackColor = Raised;
        copy.FlatAppearance.MouseOverBackColor = Pressed;
        copy.FlatAppearance.MouseDownBackColor = Hairline;
        Row(hex, hex, 104, 40, "Segoe UI Semibold", 20, Primary);
        Row(rgb, rgb, 144, 32, "Segoe UI", 14, Secondary);
        Block(color, 0, 96);
        Block(Hairline, 96, 1);
        Block(Hairline, 183, 1);

        Size = new Size(Px(208), Px(228));
        Rectangle area = Screen.FromPoint(at).WorkingArea;
        int gap = Px(12);
        Location = new Point(
            at.X + gap + Width > area.Right ? at.X - gap - Width : at.X + gap,
            at.Y + gap + Height > area.Bottom ? at.Y - gap - Height : at.Y + gap);
    }

    int Px(int value) { return (int)Math.Round(value * scale); }

    void Block(Color color, int top, int height)
    {
        Controls.Add(new Panel { BackColor = color, Bounds = new Rectangle(0, Px(top), Px(208), Math.Max(1, Px(height))) });
    }

    Button Row(string text, string value, int top, int height, string font, int size, Color color)
    {
        var row = new Button
        {
            Text = text,
            AccessibleName = "Copy " + value,
            Bounds = new Rectangle(0, Px(top), Px(208), Px(height)),
            Font = new Font(font, Px(size), GraphicsUnit.Pixel),
            ForeColor = color,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(Px(12), 0, 0, 0),
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand
        };
        row.FlatAppearance.BorderSize = 0;
        row.FlatAppearance.MouseOverBackColor = Raised;
        row.FlatAppearance.MouseDownBackColor = Pressed;
        row.Click += delegate { Copy(value); };
        Controls.Add(row);
        return row;
    }

    void Copy(string value)
    {
        try { Clipboard.SetText(value); }
        catch (ExternalException)
        {
            copy.Text = "Clipboard busy, try again";
            return;
        }
        copy.Text = "Copied";
        var timer = new System.Windows.Forms.Timer { Interval = 700 };
        timer.Tick += delegate { timer.Dispose(); Close(); };
        timer.Start();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Escape) Close();
    }

    protected override void OnDeactivate(EventArgs e)
    {
        base.OnDeactivate(e);
        if (!Disposing && !IsDisposed) BeginInvoke((Action)Close);
    }
}
