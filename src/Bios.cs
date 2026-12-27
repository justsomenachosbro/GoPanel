using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.Diagnostics;
using System.Linq;
using System.Collections.Generic;
using Microsoft.Win32;

partial class Deck
{
    class Row
    {
        public string label, desc, tag;
        public int id;
    }

    readonly string[] tabs =
    {
        "Main",
        "Settings",
        "Buttons"
    };
    readonly string[] sections =
    {
        "Quick commands",
        "Settings and controls",
        "Button mappings"
    };
    List<Row>[] pages = Enumerable.Range(0, 2).Select(i => new List<Row>()).ToArray();
    Dictionary<int, string> links = new Dictionary<int, string>();
    int tab, held, edit = -1;
    long again, lastActivity;
    bool demo;
    string warning = "";
    static string optionsFile
    {
        get
        {
            return Path.Combine(folder, "bios.ini");
        }
    }

    static readonly int[] defaults =
    {
        0,
        2,
        2,
        0,
        1,
        1,
        1,
        1,
        0,
        1,
        1,
        0,
        1,
        0,
        0,
        1
    };
    int[] pref = (int[])defaults.Clone();
    readonly string[][] values = ("Mint|Apricot|Sage|Lilac|Rose;25%|45%|65%|80%|95%;80%|90%|96%|100%;Off|Light|Heavy;Off|On;Off|On;Off|On;Slow|Normal|Fast|Off;150 ms|225 ms|300 ms|450 ms;25%|40%|55%|70%;Off|On;Main|Last used|Window|Audio|Video|Devices|System|Input|Panel;Off|24-hour|12-hour;Never|15 sec|30 sec|60 sec|2 min;1 step|2 steps|5 steps;Off|On").Split(';').Select(x => x.Split('|')).ToArray();
    void Add(int t, string label, string desc, int id, string tag)
    {
        pages[t].Add(new Row { label = label, desc = desc, id = id, tag = tag });
    }

    void InitBios(bool testing)
    {
        demo = testing;
        if (!demo && File.Exists(optionsFile))
        {
            try
            {
                var data = File.ReadAllText(optionsFile).Trim().Split(',').Select(int.Parse).ToArray();
                if (data.Length == values.Length && data.Select((v, i) => v >= 0 && v < values[i].Length).All(x => x))
                    pref = data;
            }
            catch
            {
            }
        }

        for (int i = 0; i < 10; i++)
            Add(0, names[i], help[i], i, new[] { "Toggle", "Run", "Run", "Confirm", "Open", "Toggle", "Open", "Toggle", "Save PNG", "Setup" }[i]);
        string table = @"100|Color palette||Choose a muted color scheme for Go Panel.
102|Panel opacity||Adjust how much of the desktop shows through the panel.
108|F11 delay||Wait this long after closing the panel before pressing F11.
104|Left stick navigation||Use the left stick to move through Go Panel. The D-pad stays active.
42|Button mappings|Edit|Choose actions for Y1 and Y2 or change your four front buttons.
sound|Sound and microphone|Setup|Choose speakers, volume and microphone settings.
bluetooth|Bluetooth devices|Setup|Connect headphones or controllers.
network-wifi|Wi-Fi networks|Setup|View available networks and connection settings.
powersleep|Power and battery|Setup|Choose your power mode and sleep timers.
45|Exit Go Panel|Confirm|Stop button mappings until Go Panel starts again.";
        int index = 0;
        foreach (string line in table.Split('\n'))
        {
            var parts = line.Trim().Split('|');
            int id;
            if (!int.TryParse(parts[0], out id))
            {
                id = 200 + links.Count;
                links[id] = "ms-settings:" + parts[0];
            }

            Add(1 + index++ / 10, parts[1], parts[3], id, parts[2]);
        }

        var timer = new Timer
        {
            Interval = 1000
        };
        timer.Tick += delegate
        {
            if (!Visible || closing)
                return;
            var screen = Screen.FromHandle(Handle).Bounds;
            if (Bounds != screen)
            {
                shade.Bounds = screen;
                FitPanel(screen);
            }

            if (pref[13] != 0 && Now - lastActivity > new[]
            {
                0,
                15,
                30,
                60,
                120
            }[pref[13]] * 1000)
                Dismiss(-1, true);
            else
                Invalidate();
        };
        if (!demo)
            timer.Start();
    }

    void OpenBios()
    {
        tab = 0;
        selection = held = 0;
        confirm = false;
        edit = -1;
        warning = "";
        opened = lastActivity = Now;
        ApplyLook();
    }

    void ApplyLook()
    {
        shade.Opacity = new[]
        {
            .25,
            .45,
            .65,
            .8,
            .95
        }[pref[1]];
        Opacity = new[]
        {
            .8,
            .9,
            .96,
            1.0
        }[pref[2]];
    }

    void FitPanel(Rectangle r)
    {
        Bounds = r;
    }

    void SavePrefs()
    {
        ApplyLook();
        if (demo)
            return;
        try
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(optionsFile, string.Join(",", pref));
        }
        catch
        {
            warning = "Cannot save settings.";
        }
    }

    void Extra(int n)
    {
        if (links.ContainsKey(n))
        {
            Process.Start(links[n]);
            return;
        }

        if (n == 42)
            Setup();
        else if (n == 45)
        {
            tray.Visible = false;
            Application.Exit();
        }
    }

    Row Current
    {
        get
        {
            return pages[tab][selection];
        }
    }

    static int Cycle(int value, int step, int size)
    {
        return (value + step + size) % size;
    }

    void ReadNavigation(int b, int down)
    {
        int dir = (b & 1) != 0 ? -1 : (b & 2) != 0 ? 1 : (b & 4) != 0 ? -3 : (b & 8) != 0 ? 3 : 0;
        if (b < 0)
        {
            held = 0;
            return;
        }

        if (pref[4] == 1 && dir == 0)
        {
            int x = Pad.X, y = Pad.Y, limit = new[]
            {
                8192,
                13107,
                18022,
                22937
            }[pref[9]];
            if (Math.Max(Math.Abs(x), Math.Abs(y)) > limit)
                dir = Math.Abs(x) > Math.Abs(y) ? 3 * Math.Sign(x) : -Math.Sign(y);
        }

        if ((down & 8192) != 0)
            Nav(2);
        else if ((down & 4096) != 0)
            Nav(0);
        else if ((down & 16384) != 0)
            Nav(4);
        else if (pref[6] == 1 && (down & 768) != 0)
            Nav((down & 256) != 0 ? -3 : 3);
        else if (dir != 0 && (dir != held || (pref[7] != 3 && Now >= again)))
        {
            again = Now + (held == dir ? new[]
            {
                245,
                150,
                85,
                0
            }[pref[7]] : 425);
            Nav(dir);
        }

        held = dir;
    }

    void Page(int t)
    {
        ResetRear();
        BindRearKeys(t == 2);
        tab = t;
        selection = 0;
        confirm = false;
        edit = -1;
        warning = "";
        lastActivity = Now;
        Invalidate();
    }

    void Nav(int d)
    {
        if (closing)
            return;
        lastActivity = Now;
        warning = "";
        if (tab == 2)
        {
            RearNav(d);
            return;
        }

        int n = Current.id;
        if (d == 2)
        {
            if (confirm)
                confirm = false;
            else if (edit >= 0)
            {
                pref[edit] = oldValue;
                edit = -1;
                ApplyLook();
            }
            else
                Dismiss(-1, true);
        }
        else if (edit >= 0)
        {
            if (d == 0)
            {
                edit = -1;
                SavePrefs();
            }
            else
            {
                pref[edit] = Cycle(pref[edit], d < 0 || d == 4 ? -1 : 1, values[edit].Length);
                ApplyLook();
            }
        }
        else if (d == 3 || d == -3)
            Page(Cycle(tab, Math.Sign(d), tabs.Length));
        else if (d == 1 || d == -1)
        {
            confirm = false;
            selection = pref[5] == 1 ? Cycle(selection, d, 10) : Math.Max(0, Math.Min(9, selection + d));
        }
        else if (n >= 100 && n < 200)
        {
            edit = n - 100;
            oldValue = pref[edit];
            if (d == 4)
            {
                pref[edit] = Cycle(oldValue, -1, values[edit].Length);
                ApplyLook();
            }
        }
        else if (d == 4)
            return;
        else if (n == 42)
            Page(2);
        else if (n < 4 && !demo && !Alive())
        {
            warning = "Open an app first.";
            confirm = false;
        }
        else if ((n == 3 || n == 45) && !confirm)
            confirm = true;
        else
            Dismiss(n, true);
        Invalidate();
    }

    int oldValue;
    void CancelEdit()
    {
        ResetRear();
        if (edit >= 0)
        {
            pref[edit] = oldValue;
            edit = -1;
            ApplyLook();
        }
    }

    protected override bool ProcessCmdKey(ref Message m, Keys key)
    {
        switch (key)
        {
            case Keys.Up:
                Nav(-1);
                return true;
            case Keys.Down:
                Nav(1);
                return true;
            case Keys.Left:
                Nav(-3);
                return true;
            case Keys.Right:
                Nav(3);
                return true;
            case Keys.Enter:
                if ((m.LParam.ToInt64() & 0x40000000) == 0)
                    Nav(0);
                return true;
            case Keys.Escape:
                Nav(2);
                return true;
        }

        return base.ProcessCmdKey(ref m, key);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (pref[10] == 0 || closing)
            return;
        float x = e.X * 960f / Width, y = e.Y * 600f / Height;
        if (y >= 550)
        {
            Nav(x < 240 ? -3 : x < 480 ? 3 : x < 720 ? 0 : 2);
            return;
        }

        if (edit < 0 && editingRear < 0 && y >= 38 && y < 79)
        {
            Page(Math.Min(tabs.Length - 1, (int)(x * tabs.Length / 960)));
            return;
        }

        if (tab == 2)
        {
            RearTouch(x, y);
            return;
        }

        if (edit >= 0)
        {
            if (y >= 345 && y < 404 && x > 624)
                Nav(x < 780 ? -3 : 3);
            else if (x < 620 && y >= 121 + selection * 38 && y < 159 + selection * 38)
                Nav(0);
            return;
        }

        if (x >= 26 && x < 609 && y >= 121 && y < 501)
        {
            int i = (int)((y - 121) / 38);
            if (selection != i)
                confirm = false;
            selection = i;
            Nav(0);
        }
    }

    static string Cut(string s, int len)
    {
        return s.Length <= len ? s : s.Substring(0, len - 3) + "...";
    }

    string Value(Row r)
    {
        if (r.id == 0)
            return "F11";
        if (r.id >= 100 && r.id < 200)
            return values[r.id - 100][pref[r.id - 100]];
        return r.tag;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        using (var b = Render())
        {
            e.Graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
            e.Graphics.PixelOffsetMode = PixelOffsetMode.Half;
            e.Graphics.DrawImage(b, new Rectangle(0, 0, Width, Height));
        }
    }

    Bitmap Render()
    {
        var img = new Bitmap(960, 600, PixelFormat.Format32bppRgb);
        int k = pref[0];
        var bg = new[]
        {
            "222629",
            "2D2624",
            "232D27",
            "292732",
            "30272C"
        };
        var hi = new[]
        {
            "94CFBA",
            "E5B18F",
            "B6CB92",
            "BFB0E1",
            "DEABB7"
        };
        var fg = new[]
        {
            "DADAD1",
            "E1D6C8",
            "D7D9C9",
            "DCD8E3",
            "E0D5D7"
        };
        Color back = ColorTranslator.FromHtml("#" + bg[k]), a = ColorTranslator.FromHtml("#" + hi[k]), f = ColorTranslator.FromHtml("#" + fg[k]);
        Color yellow = Color.FromArgb(220, 190, 143);
        using (var g = Graphics.FromImage(img))
        using (var ink = new SolidBrush(f))
        using (var dark = new SolidBrush(back))
        using (var cyan = new SolidBrush(a))
        using (var gold = new SolidBrush(yellow))
        using (var bar = new SolidBrush(Color.FromArgb(29, a)))
        using (var muted = new SolidBrush(Color.FromArgb(180, f)))
        using (var pen = new Pen(Color.FromArgb(140, a)))
        using (var font = new Font("Consolas", 19, FontStyle.Bold, GraphicsUnit.Pixel))
        using (var small = new Font("Consolas", 16, FontStyle.Bold, GraphicsUnit.Pixel))
        using (var format = new StringFormat(StringFormat.GenericTypographic))
        {
            g.Clear(back);
            g.TextRenderingHint = TextRenderingHint.SingleBitPerPixelGridFit;
            Action<string, int, int, Brush> put = (s, x, y, brush) => g.DrawString(s, font, brush, x, y, format);
            Action<string, int, int, Brush> mini = (s, x, y, brush) => g.DrawString(s, small, brush, x, y, format);
            Action<string, int, int, Brush> center = (s, x, y, brush) => put(s, x - (int)g.MeasureString(s, font, 960, format).Width / 2, y, brush);
            g.FillRectangle(bar, 0, 0, 960, 36);
            put(" GO PANEL", 9, 6, cyan);
            center("Legion Go S   Setup Utility", 480, 6, ink);
            put("Ver 2.70", 851, 6, muted);
            int tabWidth = 960 / tabs.Length;
            g.FillRectangle(bar, tab * tabWidth, 38, tabWidth, 38);
            g.FillRectangle(cyan, tab * tabWidth, 74, tabWidth, 2);
            for (int i = 0; i < tabs.Length; i++)
                center(tabs[i], tabWidth / 2 + i * tabWidth, 46, i == tab ? cyan : muted);
            g.DrawRectangle(pen, 14, 94, 931, 422);
            g.DrawRectangle(pen, 18, 98, 923, 414);
            g.DrawLine(pen, 618, 98, 618, 512);
            g.DrawLine(pen, 622, 98, 622, 512);
            string section = " " + sections[tab] + " ";
            g.FillRectangle(dark, 37, 85, g.MeasureString(section, font).Width, 24);
            put(section, 38, 84, cyan);
            g.FillRectangle(dark, 700, 85, 151, 24);
            center("Item Help", 775, 84, cyan);
            if (tab == 2)
                DrawRear(g, ink, dark, cyan, gold, muted, bar, pen, font, format, put, mini, center);
            else
            {
                for (int i = 0; i < 10; i++)
                {
                    int y = 121 + i * 38;
                    var r = pages[tab][i];
                    bool sel = i == selection;
                    Brush text = sel ? dark : ink;
                    Brush val = sel ? dark : cyan;
                    if (sel)
                        g.FillRectangle(confirm ? gold : cyan, 30, y, 575, 36);
                    if (sel)
                        put(">", 39, y + 6, text);
                    put(r.label, 64, y + 6, text);
                    string v = Value(r);
                    string marker = (sel && edit >= 0) ? "< " + v + " >" : "[ " + v + " ]";
                    put(marker, 583 - (int)g.MeasureString(marker, font, 960, format).Width, y + 6, val);
                }

                center(confirm ? "CONFIRM ACTION" : edit >= 0 ? "CHANGE VALUE" : Current.id >= 200 ? "WINDOWS SETTINGS" : Current.id >= 100 ? "PANEL SETTING" : "COMMAND", 782, 127, gold);
                string detail = Current.desc;
                if (Current.id < 4 && !demo && !Alive())
                    detail = "Open your app first, then press the top-right button to control it.";
                g.DrawString(detail, font, ink, new RectangleF(644, 169, 278, 152), format);
                g.DrawLine(pen, 638, 328, 922, 328);
                if (edit >= 0)
                {
                    center("<  Prev     Next  >", 782, 356, gold);
                    center("A Save   B Cancel", 782, 416, ink);
                }
                else if (confirm)
                {
                    center("Press A to confirm", 782, 366, gold);
                    center("B to cancel", 782, 409, ink);
                }
                else
                {
                    mini("ACTIVE WINDOW", 644, 358, cyan);
                    put(pref[15] == 0 ? "[ Hidden ]" : Cut(string.IsNullOrEmpty(title) ? "Desktop" : title, 25), 644, 382, ink);
                    mini("CONTROLLER", 644, 431, cyan);
                    put(routed ? "Companion routing" : demo ? "XInput 1" : previous < 0 ? "Offline" : "XInput " + (slot + 1) + (raw.live ? "  /  Legion HID" : ""), 644, 455, ink);
                }
            }

            var power = SystemInformation.PowerStatus;
            float p = power.BatteryLifePercent;
            string battery = p >= 0 && p <= 1 ? Math.Round(p * 100) + "%" : "N/A";
            string supply = power.PowerLineStatus == PowerLineStatus.Online ? "AC" : "BAT";
            bool changing = edit >= 0 || editingRear >= 0;
            if (tab != 2 || rearStatus.Length == 0)
                mini(warning.Length > 0 ? warning : " " + supply + " " + battery + "    " + Screen.PrimaryScreen.Bounds.Width + " x " + Screen.PrimaryScreen.Bounds.Height, 20, 524, cyan);
            mini(changing ? "LEFT / RIGHT   Change" : confirm ? "CONFIRMATION REQUIRED" : "UP / DOWN   Select item", 364, 524, gold);
            if (pref[12] != 0)
                mini(DateTime.Now.ToString(pref[12] == 1 ? "ddd  HH:mm:ss" : "ddd  hh:mm:ss tt").ToUpperInvariant(), 780, 524, cyan);
            g.FillRectangle(bar, 0, 550, 960, 50);
            center(editingRear >= 0 ? "<  Previous" : changing ? "<  Decrease" : "<  Prev tab", 120, 563, ink);
            center(editingRear >= 0 ? "Next  >" : changing ? "Increase  >" : "Next tab  >", 360, 563, ink);
            center(confirm ? "A  Confirm" : awaitingRear ? "Y" + (editingRear + 1) + "  Verify" : changing ? "A  Save" : "A  Select", 600, 563, ink);
            center(changing || confirm ? "B  Cancel" : "B  Back", 840, 563, ink);
            if (pref[3] != 0)
                using (var line = new Pen(Color.FromArgb(pref[3] == 1 ? 35 : 70, 0, 0, 0)))
                    for (int y = 1; y < 600; y += 3)
                        g.DrawLine(line, 0, y, 960, y);
        }

        return img;
    }

    void TestPages()
    {
        var display = new Rectangle(0, 0, 1920, 1200);
        FitPanel(display);
        if (Bounds != display)
            Environment.Exit(15);
        title = "Windows Desktop";
        var path = AppDomain.CurrentDomain.BaseDirectory;
        for (int t = 0; t < pages.Length; t++)
        {
            Page(t);
            if (pages[t].Count != 10)
                Environment.Exit(2);
            using (var img = Render())
                img.Save(Path.Combine(path, "page" + t + ".png"), ImageFormat.Png);
            for (int i = 0; i < 10; i++)
            {
                if (selection != i || string.IsNullOrEmpty(Value(Current)))
                    Environment.Exit(3);
                if (Current.id >= 100 && Current.id < 200)
                {
                    int id = Current.id - 100, was = pref[id];
                    Nav(0);
                    Nav(3);
                    if (was == pref[id])
                        Environment.Exit(4);
                    Nav(2);
                    if (was != pref[id])
                        Environment.Exit(5);
                }

                Nav(1);
            }
        }

        Page(0);
        Nav(-3);
        if (tab != 2)
            Environment.Exit(6);
        TestRear(path);
        Page(0);
        held = 0;
        ReadNavigation(2, 2);
        if (selection != 1)
            Environment.Exit(11);
        ReadNavigation(0, 0);
        ReadNavigation(8, 8);
        if (tab != 1)
            Environment.Exit(12);
        ReadNavigation(0, 0);
        ReadNavigation(256, 256);
        if (tab != 0)
            Environment.Exit(13);
        Page(1);
        Nav(0);
        Nav(3);
        Nav(0);
        if (edit != -1 || pref[0] != 1)
            Environment.Exit(14);
        pref[0] = 0;
        Page(0);
        selection = 3;
        Nav(0);
        if (!confirm)
            Environment.Exit(7);
        Nav(2);
        if (confirm)
            Environment.Exit(8);
        OnMouseDown(new MouseEventArgs(MouseButtons.Left, 1, 960, 110, 0));
        if (tab != 1)
            Environment.Exit(20);
        OnMouseDown(new MouseEventArgs(MouseButtons.Left, 1, 110, 110, 0));
        if (tab != 0)
            Environment.Exit(21);
        Page(1);
        for (int tone = 0; tone < 5; tone++)
        {
            pref[0] = tone;
            using (var im = Render())
                im.Save(Path.Combine(path, "tone" + tone + ".png"), ImageFormat.Png);
        }

        File.WriteAllText(Path.Combine(path, "verified.txt"), "1920x1200 bounds, 3 tabs, tab wrap, cancel, close confirmation, D-pad, LB, colors, rear mappings, verification, touch, direct and routed inputs.");
    }
}

