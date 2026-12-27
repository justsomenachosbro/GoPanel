using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Linq;

using System.Text;

[assembly: System.Reflection.AssemblyTitle("Go Panel")]
[assembly: System.Reflection.AssemblyCompany("Nachoguy")]
[assembly: System.Reflection.AssemblyProduct("Go Panel")]
[assembly: System.Reflection.AssemblyDescription("Windows controls for Legion Go S")]
[assembly: System.Reflection.AssemblyVersion("2.7.0.0")]
[assembly: System.Reflection.AssemblyFileVersion("2.7.0.0")]
partial class Deck : Form
{
    [DllImport("user32.dll")]
    static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")]
    static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")]
    static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")]
    static extern bool ShowWindowAsync(IntPtr h, int mode);
    [DllImport("user32.dll")]
    static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")]
    static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")]
    static extern IntPtr GetShellWindow();
    [DllImport("user32.dll")]
    static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern bool PostMessage(IntPtr h, int m, IntPtr w, IntPtr l);
    static readonly string[] names =
    {
        "Toggle fullscreen",
        "Maximize window",
        "Minimize window",
        "Close current app",
        "Task Manager",
        "Show desktop",
        "Start menu",
        "Touch keyboard",
        "Screenshot",
        "Display settings",
        "Control overlay",
        "Disabled"
    };
    static readonly string[] help =
    {
        "Press F11 once in the active app. Repeat to exit if the app supports F11.",
        "Expand the active window to fill the available desktop.",
        "Send the active window to the taskbar.",
        "Ask the active window to close. Confirm once more to continue.",
        "View running processes and system performance.",
        "Hide or restore desktop windows with Win + D.",
        "Open Windows Start to find apps and files.",
        "Show or hide the touch keyboard. Use the docked layout to type along the bottom edge.",
        "Save the screen using Win + Print Screen after this panel closes.",
        "Open Windows display settings for scaling, resolution and orientation."
    };
    static readonly string[] labels =
    {
        "Top left",
        "Bottom left",
        "Top right",
        "Bottom right"
    };
    static readonly string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GoPanel");
    static string file = Path.Combine(folder, "profile.txt");

    Raw raw;
    Timer poll = new Timer
    {
        Interval = 30
    };
    Form shade = new Form
    {
        FormBorderStyle = FormBorderStyle.None,
        ShowInTaskbar = false,
        BackColor = Color.Black,
        Opacity = .65,
        TopMost = true,
        StartPosition = FormStartPosition.Manual
    };
    NotifyIcon tray = new NotifyIcon
    {
        Text = "Go Panel",
        Icon = SystemIcons.Application
    };
    Form settings;
    ComboBox[] choices = new ComboBox[4];
    CheckBox route, start;
    Label prompt, info;
    Button save;
    int[] bindings = new int[4], actions =
    {
        6,
        7,
        10,
        4
    }, trial = new int[4];
    int step, previous = -1, selection, slot;
    bool routed, armed, checking, confirm, closing;
    long lastPress, opened;
    IntPtr target;
    uint pid;
    string title;
    static long Now
    {
        get
        {
            return clock.ElapsedMilliseconds;
        }
    }

    static Stopwatch clock = Stopwatch.StartNew();
    static bool Valid(int[] keys, bool bridge)
    {
        return keys.Length == 4 && keys.Distinct().Count() == 4 && keys.All(k => bridge ? k >= 10 && k <= 13 : k >= 1 && k <= 4);
    }

    bool LoadProfile()
    {
        try
        {
            var lines = File.ReadAllLines(file);
            routed = bool.Parse(lines[0]);
            bindings = lines[1].Split(',').Select(int.Parse).ToArray();
            actions = lines[2].Split(',').Select(int.Parse).ToArray();
            slot = int.Parse(lines[3]);
            if (Valid(bindings, routed) && actions.Length == 4 && actions.All(x => x >= 0 && x < 12) && slot >= 0 && slot < 4)
                return true;
        }
        catch
        {
        }

        bindings = new int[4];
        actions = new[]
        {
            6,
            7,
            10,
            4
        };
        slot = 0;
        return false;
    }

    public Deck(bool testing = false)
    {
        Text = "Go Panel";
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        DoubleBuffered = true;
        Opacity = .97;
        BackColor = Color.FromArgb(34, 38, 41);
        KeyPreview = true;
        InitBios(testing);
        if (testing)
            return;
        raw = new Raw();
        armed = LoadProfile();
        raw.Press = Signal;
        raw.Route(routed);
        LoadRear();
        try
        {
            tray.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath) ?? SystemIcons.Application;
        }
        catch
        {
        }

        var menu = new ContextMenuStrip();
        menu.Items.Add("Open panel", null, delegate
        {
            After(125, delegate
            {
                Toggle(true);
            });
        });
        menu.Items.Add("Rear buttons", null, delegate
        {
            After(125, delegate
            {
                if (settings == null && !closing)
                {
                    if (!Visible)
                        Toggle(true);
                    Page(2);
                }
            });
        });
        menu.Items.Add("Button setup", null, delegate
        {
            Setup();
        });
        menu.Items.Add("Exit", null, delegate
        {
            tray.Visible = false;
            Application.Exit();
        });
        tray.Text = "Go Panel 2.7 | Setup Utility";
        tray.ContextMenuStrip = menu;
        tray.DoubleClick += delegate
        {
            Setup();
        };
        tray.Visible = true;
        poll.Tick += delegate
        {
            TickPad();
        };
        poll.Start();
        Deactivate += delegate
        {
            OnFocusLost();
        };
        shade.MouseDown += delegate
        {
            Dismiss(-1, true);
        };
        FormClosing += delegate (object sender, FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                if (Visible)
                    Dismiss(-1, true);
            }
        };
        if (!armed)
            Setup();
    }

    void Setup()
    {
        if (Visible)
            Dismiss(-1, false);
        if (settings != null)
        {
            settings.Activate();
            return;
        }

        var f = settings = new Form
        {
            Text = "Go Panel   /   Button setup",
            StartPosition = FormStartPosition.CenterScreen,
            ClientSize = new Size(640, 540),
            BackColor = BackColor,
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 11),
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false
        };
        f.AutoScaleMode = AutoScaleMode.None;
        f.Controls.Add(new Label { Text = "GO PANEL   /   INPUT SETUP", Bounds = new Rectangle(24, 16, 580, 35), Font = new Font("Consolas", 16, FontStyle.Bold), ForeColor = Color.FromArgb(148, 207, 186) });
        route = new CheckBox
        {
            Text = "Handheld Companion routing",
            Checked = routed,
            Bounds = new Rectangle(24, 57, 290, 32)
        };
        f.Controls.Add(route);
        var slotBox = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Bounds = new Rectangle(370, 57, 240, 30)
        };
        for (int i = 0; i < 4; i++)
            slotBox.Items.Add("XInput controller " + (i + 1));
        slotBox.SelectedIndex = slot;
        f.Controls.Add(slotBox);
        info = new Label
        {
            Bounds = new Rectangle(24, 95, 600, 32)
        };
        f.Controls.Add(info);
        for (int i = 0; i < 4; i++)
        {
            f.Controls.Add(new Label { Text = labels[i], Bounds = new Rectangle(24, 136 + 40 * i, 165, 34) });
            var c = choices[i] = new ComboBox
            {
                Bounds = new Rectangle(202, 132 + 40 * i, 408, 32),
                DropDownStyle = ComboBoxStyle.DropDownList
            };
            c.Items.AddRange(names);
            c.SelectedIndex = actions[i];
            f.Controls.Add(c);
        }

        prompt = new Label
        {
            Bounds = new Rectangle(24, 300, 592, 87),
            ForeColor = Color.FromArgb(148, 207, 186)
        };
        f.Controls.Add(prompt);
        string scheduled = Startup.ScheduledPath();
        bool registered = Startup.RunEntry().Length > 0;
        start = new CheckBox
        {
            Text = scheduled == null ? "Start Go Panel when I sign in" : "Startup is managed by Windows Task Scheduler",
            Bounds = new Rectangle(24, 393, 520, 32),
            Enabled = scheduled == null,
            Checked = scheduled != null || registered
        };
        f.Controls.Add(start);
        var reset = new Button
        {
            Text = "Restart test",
            Bounds = new Rectangle(24, 455, 180, 52),
            BackColor = Color.FromArgb(55, 67, 64),
            FlatStyle = FlatStyle.Flat
        };
        save = new Button
        {
            Text = "Save and enable",
            Bounds = new Rectangle(324, 455, 286, 52),
            BackColor = Color.FromArgb(49, 96, 81),
            FlatStyle = FlatStyle.Flat
        };
        f.Controls.Add(reset);
        f.Controls.Add(save);
        reset.Click += delegate
        {
            BeginTest();
        };
        route.CheckedChanged += delegate
        {
            BeginTest();
        };
        slotBox.SelectedIndexChanged += delegate
        {
            BeginTest();
        };
        save.Click += delegate
        {
            try
            {
                int[] a = choices.Select(c => c.SelectedIndex).ToArray();
                if (!Valid(trial, route.Checked) || step != 8)
                    return;
                if (MessageBox.Show(f, "Did each button respond on its own without opening another menu? Direct mode cannot stop games from reading controller buttons. Use a routed profile for isolation.", "Confirm button test", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                    return;
                Directory.CreateDirectory(folder);
                File.WriteAllLines(file, new[] { route.Checked.ToString(), string.Join(",", trial), string.Join(",", a), slotBox.SelectedIndex.ToString() });
                if (start.Enabled && start.Checked != registered) Startup.SetRun(start.Checked);
                armed = LoadProfile();
                f.Close();
                Notice("Mappings enabled. Ctrl + Alt + F10 opens the panel.");
            }
            catch (Exception e)
            {
                prompt.Text = e.Message;
            }
        };
        f.FormClosed += delegate
        {
            settings = null;
            checking = false;
            raw.Route(routed);
            LoadRear();
            previous = -1;
            if (!armed)
                Notice("Mappings off. Double-click the tray icon to test again.");
        };
        f.Tag = slotBox;
        if (armed)
        {
            trial = (int[])bindings.Clone();
            step = 8;
            prompt.Text = "Verified profile loaded. Restart the test if your controller layout changed.";
        }
        else
            BeginTest();
        using (var gfx = f.CreateGraphics())
        {
            float factor = Math.Min(gfx.DpiX / 96f, Math.Min(Screen.PrimaryScreen.WorkingArea.Height / 610f, Screen.PrimaryScreen.WorkingArea.Width / 680f));
            if (factor > 1)
                f.Scale(new SizeF(factor, factor));
        }

        f.Show();
        f.Activate();
    }

    void BeginTest()
    {
        raw.Route(route.Checked);
        checking = true;
        step = 0;
        trial = new int[4];
        save.Enabled = false;
        previous = -1;
        lastPress = Now;
        Hint();
    }

    void Hint()
    {
        prompt.Text = step == 8 ? "Both passes matched. Check that no other app opened or responded before enabling." : ("Pass " + (step / 4 + 1) + " of 2   /   Press and release " + labels[step % 4].ToUpper() + "\n" + (route.Checked ? "Assign Ctrl + Alt + F5 through F8 to the four buttons in your mapper." : "Pause between presses. If Legion Space opens, resolve that conflict first."));
    }

    [DllImport("user32.dll")]
    static extern short GetAsyncKeyState(int key);
    void Signal(int key)
    {
        if (closing)
            return;
        if (IsRearSignal(key) && (settings != null || !armed || routed != (key >= 10)))
            return;
        if (key >= 10 && settings == null)
        {
            var wait = new Timer
            {
                Interval = 30
            };
            var time = Now;
            int startTicket = ticket;
            int startTab = tab;
            wait.Tick += delegate
            {
                if (Now - time < 1800 && (GetAsyncKeyState(17) < 0 || GetAsyncKeyState(18) < 0))
                    return;
                wait.Stop();
                wait.Dispose();
                if (IsRearSignal(key) && (ticket != startTicket || tab != startTab))
                    return;
                if (Now - time < 1800 && !closing && settings == null)
                    Dispatch(key);
            };
            wait.Start();
            return;
        }

        Dispatch(key);
    }

    void Dispatch(int key)
    {
        if (key == 100)
        {
            if (settings == null)
                Toggle();
            return;
        }

        if (IsRearSignal(key))
        {
            RearPress(key);
            return;
        }

        if (settings != null)
        {
            if (!checking || route.Checked != (key >= 10) || Now - lastPress < 300)
                return;
            lastPress = Now;
            if ((step < 4 && trial.Contains(key)) || (step >= 4 && trial[step % 4] != key))
            {
                prompt.Text = "Unexpected button. Try " + labels[step % 4] + " again or restart the test.";
                return;
            }

            trial[step % 4] = key;
            step++;
            Hint();
            if (step == 8)
            {
                checking = false;
                save.Enabled = Valid(trial, route.Checked);
            }

            return;
        }

        if (!armed || routed != (key >= 10) || Now - lastPress < 180)
            return;
        int idx = Array.IndexOf(bindings, key);
        if (idx < 0)
            return;
        lastPress = Now;
        RunMapping(actions[idx]);
    }

    void RunMapping(int act)
    {
        if (act == 10)
        {
            Toggle();
            return;
        }

        if (Visible || act == 11)
            return;
        if (act == 3)
        {
            Toggle();
            tab = 0;
            selection = 3;
            confirm = Alive();
            Invalidate();
            return;
        }

        ticket++;
        CaptureTarget();
        Execute(act);
    }

    void TickPad()
    {
        TrackFocus();
        int s = settings == null ? slot : ((ComboBox)settings.Tag).SelectedIndex;
        int b = Pad.Read(s), down = previous < 0 || b < 0 ? 0 : b & ~previous;
        previous = b;
        if (settings != null)
            info.Text = (b < 0 ? "XInput offline" : "XInput connected") + "    /    " + (raw.live ? "Legion HID active" : "Waiting for Legion HID") + "  " + raw.error;
        if ((settings != null ? route.Checked : routed))
            return;
        if ((down & 32) != 0)
            Signal(3);
        if ((down & 16) != 0)
            Signal(4);
        if (closing || !Visible || Now - opened < 160)
            return;
        if (!PanelContext() && target != IntPtr.Zero)
        {
            if ((down & 8192) != 0)
                Dismiss(-1, false);
            else if (!Alive())
            {
                target = IntPtr.Zero;
                title = "Desktop";
                Invalidate();
            }

            return;
        }

        ReadNavigation(b, down);
    }

    void Toggle(bool fromTray = false)
    {
        if (closing || settings != null)
            return;
        if (Visible)
        {
            Dismiss(-1, true);
            return;
        }

        ticket++;
        CaptureTarget(fromTray);
        OpenBios();
        Rectangle r = Screen.FromHandle(target == IntPtr.Zero ? GetForegroundWindow() : target).Bounds;
        shade.Bounds = r;
        shade.Show();
        FitPanel(r);
        Show(shade);
        SetWindowPos(Handle, new IntPtr(-1), r.X, r.Y, r.Width, r.Height, 0x40);
        Activate();
        SetForegroundWindow(Handle);
        Invalidate();
    }

    bool PanelContext()
    {
        var fg = GetForegroundWindow();
        return fg == Handle || fg == shade.Handle || (fg == target && fg != IntPtr.Zero);
    }

    void OnFocusLost()
    {
        if (!Visible || closing)
            return;
        int token = ticket;
        After(90, delegate
        {
            if (Visible && !closing && ticket == token && !PanelContext())
                Dismiss(-1, false);
        });
    }

    void Dismiss(int action, bool restore)
    {
        if (!Visible || closing)
            return;
        CancelEdit();
        closing = true;
        long since = Now;
        var t = new Timer
        {
            Interval = 24
        };
        t.Tick += delegate
        {
            if (!routed && previous >= 0 && (previous & 0x300f) != 0 && Now - since < 1200)
                return;
            if (action >= 0 && GetAsyncKeyState(13) < 0 && Now - since < 800)
                return;
            t.Stop();
            t.Dispose();
            var fg = GetForegroundWindow();
            bool accepted = fg == Handle || fg == shade.Handle || fg == target || (fg == IntPtr.Zero && action != 3);
            bool returnToApp = restore && accepted && Alive();
            // Transfer focus while we still own the foreground, before hiding the overlay.
            if (returnToApp && fg != target)
                SetForegroundWindow(target);
            Hide();
            shade.Hide();
            BindRearKeys(false);
            if (action < 0 || !accepted)
            {
                closing = false;
                if (action >= 0)
                    Notice("Another window took focus. Command cancelled.");
                return;
            }

            long startTime = Now;
            var ready = new Timer
            {
                Interval = 25
            };
            ready.Tick += delegate
            {
                long elapsed = Now - startTime;
                var active = GetForegroundWindow();
                if (action < 4 && returnToApp && active != target && elapsed < 480 && (active == IntPtr.Zero || active == Handle || active == shade.Handle))
                {
                    if (Alive())
                        SetForegroundWindow(target);
                    return;
                }

                if (elapsed < (action == 0 ? F11Wait[pref[8]] : action == 8 ? 220 : 75))
                    return;
                ready.Stop();
                ready.Dispose();
                closing = false;
                if (!Visible && settings == null)
                    Execute(action);
            };
            ready.Start();
        };
        t.Start();
    }

    void Notice(string s)
    {
        if (demo)
        {
            Console.WriteLine(s);
            return;
        }

        tray.ShowBalloonTip(3000, "Go Panel", s, ToolTipIcon.Info);
    }

    [DllImport("user32.dll")]
    static extern IntPtr GetDesktopWindow();
    [ComImport, Guid("4ce576fa-83dc-4f88-951c-9d0782b4e376")]
    class TouchHost
    {
    }

    [ComImport, Guid("37c994e7-432b-4834-a2f7-dce1f13b834b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ITipInvocation
    {
        void Toggle(IntPtr desktop);
    }

    [ComImport, Guid("d5120aa3-46ba-44c5-822d-ca8092c1fc72")]
    class InputPane
    {
    }

    [ComImport, Guid("5752238b-24f0-495a-82f1-2fd593056796"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPane
    {
        void Advise(IntPtr window, IntPtr handler, out int cookie);
        void AdviseWithHWND(IntPtr window, IntPtr handler, out int cookie);
        void Unadvise(int cookie);
        void Location(out PaneRect rect);
    }

    [StructLayout(LayoutKind.Sequential)]
    struct PaneRect
    {
        public int left, top, right, bottom;
    }

    static PaneRect KeyboardBounds()
    {
        var obj = new InputPane();
        try
        {
            PaneRect r;
            ((IPane)obj).Location(out r);
            return r;
        }
        finally
        {
            Marshal.ReleaseComObject(obj);
        }
    }

    static void ToggleTouch()
    {
        var obj = new TouchHost();
        try
        {
            ((ITipInvocation)obj).Toggle(GetDesktopWindow());
        }
        finally
        {
            Marshal.ReleaseComObject(obj);
        }
    }

    static bool TouchVisible()
    {
        try
        {
            var r = KeyboardBounds();
            return r.bottom > r.top && r.right > r.left;
        }
        catch
        {
            return false;
        }
    }

    bool switching;
    void TouchKeyboard()
    {
        if (switching)
            return;
        bool open = TouchVisible();
        try
        {
            ToggleTouch();
        }
        catch (COMException)
        {
            if (open)
                throw;
        }

        switching = true;
        var t = new Timer
        {
            Interval = 550
        };
        int phase = 0;
        t.Tick += delegate
        {
            try
            {
                if (!open && !TouchVisible())
                {
                    if (phase == 0)
                    {
                        var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonProgramFiles), @"Microsoft Shared\ink\TabTip.exe");
                        if (Process.GetProcessesByName("TabTip").Length == 0)
                            Process.Start(path);
                        phase++;
                        return;
                    }

                    if (phase == 1)
                    {
                        ToggleTouch();
                        phase++;
                        return;
                    }

                    Notice("Windows could not show the touch keyboard.");
                }
            }
            catch (Exception ex)
            {
                Notice(ex.Message);
            }

            t.Stop();
            t.Dispose();
            switching = false;
        };
        t.Start();
    }

    void Execute(int a)
    {
        try
        {
            if (a < 4)
            {
                if (!Alive())
                {
                    Notice("Open an app first, then press the top-right button.");
                    return;
                }

                if (GetForegroundWindow() != target)
                {
                    Notice("The active window changed. Reopen the panel over your app.");
                    return;
                }

                if (IsHungAppWindow(target) || !IsWindowEnabled(target))
                {
                    Notice("Close the app's dialog or wait for it to respond.");
                    return;
                }
            }

            switch (a)
            {
                case 0:
                    Fullscreen();
                    break;
                case 1:
                case 2:
                    if (!ShowWindowAsync(target, a == 1 ? 3 : 6))
                        Notice("Windows declined this window command.");
                    else
                    {
                        var h = target;
                        After(550, delegate
                        {
                            if (IsWindow(h) && !(a == 1 ? IsZoomed(h) : IsIconic(h)))
                                Notice(a == 1 ? "This window did not maximize." : "This window did not minimize.");
                        });
                    }

                    break;
                case 3:
                    if (!PostMessage(target, 16, IntPtr.Zero, IntPtr.Zero))
                        Notice("Windows blocked this close request.");
                    break;
                case 4:
                    Process.Start(Path.Combine(Environment.SystemDirectory, "Taskmgr.exe"));
                    break;
                case 5:
                    Chord(91, 68);
                    break;
                case 6:
                    Chord(17, 27);
                    break;
                case 7:
                    TouchKeyboard();
                    break;
                case 8:
                    Chord(91, 44);
                    break;
                case 9:
                    Process.Start("ms-settings:display");
                    break;
                case 12:
                    Chord(174);
                    break;
                case 13:
                    Chord(175);
                    break;
                case 14:
                    Chord(173);
                    break;
                case 15:
                    Chord(179);
                    break;
                case 16:
                    Chord(177);
                    break;
                case 17:
                    Chord(176);
                    break;
                default:
                    Extra(a);
                    break;
            }
        }
        catch (Exception e)
        {
            Notice(e.Message);
        }
    }

    [STAThread]
    static void Main(string[] args)
    {
        if (args.Length == 1 && (args[0] == "/setup-startup" || args[0] == "/remove-startup"))
        {
            Environment.Exit(Startup.Configure(args[0] == "/remove-startup"));
            return;
        }
        if (args.Contains("/preview"))
        {
            InitDpi();
            new Deck(true).TestPages();
            return;
        }

        if (args.Contains("/touchtest"))
        {
            InitDpi();
            bool was = TouchVisible();
            if (!was)
            {
                try
                {
                    ToggleTouch();
                }
                catch (COMException)
                {
                    Process.Start(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonProgramFiles), @"Microsoft Shared\ink\TabTip.exe"));
                    System.Threading.Thread.Sleep(650);
                    if (!TouchVisible())
                        ToggleTouch();
                }

                System.Threading.Thread.Sleep(1000);
            }

            var r = KeyboardBounds();
            var b = Screen.PrimaryScreen.Bounds;
            File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "touch-result.txt"), string.Format("pane {0},{1} to {2},{3} screen {4}", r.left, r.top, r.right, r.bottom, b));
            if (!was && TouchVisible())
                ToggleTouch();
            return;
        }

        if (args.Contains("/test"))
        {
            if (!Valid(new[] { 2, 3, 1, 4 }, false) || Valid(new[] { 1, 1, 3, 4 }, false) || Valid(new[] { 1, 2, 3, 4 }, true) || !Valid(new[] { 10, 11, 12, 13 }, true) || help.Length != 10)
                Environment.Exit(1);
            return;
        }

        InitDpi();
        Application.EnableVisualStyles();
        bool first;
        using (var m = new System.Threading.Mutex(true, @"Local\GoPanel_83N6", out first))
        {
            if (!first)
            {
                try
                {
                    if (!m.WaitOne(500))
                    {
                        using (var pending = new Form
                        {
                            Text = "Go Panel 2.7",
                            StartPosition = FormStartPosition.CenterScreen,
                            ClientSize = new Size(570, 152),
                            FormBorderStyle = FormBorderStyle.FixedDialog,
                            MaximizeBox = false,
                            BackColor = Color.FromArgb(34, 38, 41),
                            ForeColor = Color.White
                        }

                        )
                        {
                            pending.Controls.Add(new Label { Text = "WAITING FOR THE RUNNING COPY\r\n\r\nRight-click Go Panel in the tray and choose Exit.\r\nThis copy will then open. Close here to cancel.", Font = new Font("Consolas", 14, FontStyle.Bold, GraphicsUnit.Pixel), Bounds = new Rectangle(20, 20, 530, 120) });
                            using (var check = new Timer
                            {
                                Interval = 500
                            }

                            )
                            {
                                check.Tick += delegate
                                {
                                    bool ready = false;
                                    try
                                    {
                                        ready = m.WaitOne(0);
                                    }
                                    catch (System.Threading.AbandonedMutexException)
                                    {
                                        ready = true;
                                    }

                                    if (ready)
                                        pending.DialogResult = DialogResult.OK;
                                };
                                check.Start();
                                if (pending.ShowDialog() != DialogResult.OK)
                                    return;
                            }
                        }
                    }
                }
                catch (System.Threading.AbandonedMutexException)
                {
                }
            }

            var d = new Deck();
            bool firstBoot = !File.Exists(Path.Combine(folder, "v25.ready"));
            if (d.armed && firstBoot)
            {
                try
                {
                    File.WriteAllText(Path.Combine(folder, "v25.ready"), Application.ExecutablePath);
                }
                catch
                {
                }
            }

            if (d.armed && (firstBoot || args.Contains("/open") || args.Contains("/buttons")))
            {
                var show = new Timer
                {
                    Interval = 400
                };
                show.Tick += delegate
                {
                    show.Stop();
                    show.Dispose();
                    if (!d.Visible)
                        d.Toggle();
                    if (args.Contains("/buttons") && d.Visible)
                        d.Page(2);
                };
                show.Start();
            }

            Application.Run();
            d.tray.Dispose();
            GC.KeepAlive(d);
        }
    }
}

