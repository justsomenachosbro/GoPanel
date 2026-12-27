using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

partial class Deck
{
    [DllImport("user32.dll", SetLastError = true)]
    static extern bool SetWindowPos(IntPtr h, IntPtr order, int x, int y, int w, int height, uint flags);
    [DllImport("user32.dll")]
    static extern bool IsHungAppWindow(IntPtr h);
    [DllImport("user32.dll")]
    static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")]
    static extern bool IsZoomed(IntPtr h);
    [DllImport("user32.dll")]
    static extern bool IsWindowEnabled(IntPtr h);
    [DllImport("user32.dll")]
    static extern bool ShowWindow(IntPtr h, int cmd);
    [DllImport("user32.dll")]
    static extern uint MapVirtualKey(uint key, uint mode);
    [DllImport("user32.dll", SetLastError = true)]
    static extern uint SendInput(uint count, KeyInput[] input, int size);
    [DllImport("user32.dll")]
    static extern bool SetProcessDpiAwarenessContext(IntPtr value);
    // Native 64-bit INPUT with KEYBDINPUT in the union at offset 8.
    [StructLayout(LayoutKind.Explicit, Size = 40)]
    struct KeyInput
    {
        [FieldOffset(0)]
        public uint type;
        [FieldOffset(8)]
        public ushort key;
        [FieldOffset(10)]
        public ushort scan;
        [FieldOffset(12)]
        public uint flags;
    }

    static void InitDpi()
    {
        try
        {
            if (SetProcessDpiAwarenessContext(new IntPtr(-4)))
                return;
        }
        catch (EntryPointNotFoundException)
        {
        }

        SetProcessDPIAware();
    }

    static void Chord(params byte[] keys)
    {
        var inputs = new KeyInput[keys.Length * 2];
        for (int i = 0; i < keys.Length; i++)
        {
            byte k = keys[i];
            bool extended = k == 91 || k == 44 || (k >= 37 && k <= 40) || k >= 173;
            inputs[i] = new KeyInput
            {
                type = 1,
                key = k,
                scan = (ushort)MapVirtualKey(k, 0),
                flags = extended ? 1u : 0u
            };
            var up = inputs[i];
            up.flags |= 2;
            inputs[inputs.Length - 1 - i] = up;
        }

        if (SendInput((uint)inputs.Length, inputs, Marshal.SizeOf(typeof(KeyInput))) != inputs.Length)
            throw new InvalidOperationException("Windows blocked that shortcut. Use an app running at normal permissions.");
    }

    static readonly string[] excluded =
    {
        "Progman",
        "WorkerW",
        "Shell_TrayWnd",
        "Shell_SecondaryTrayWnd",
        "NotifyIconOverflowWindow",
        "Windows.UI.Core.CoreWindow",
        "XamlExplorerHostIslandWindow",
        "tooltips_class32",
        "#32768",
        "MultitaskingViewFrame",
        "TaskListThumbnailWnd",
        "IPTip_Main_Window"
    };
    static readonly uint self = (uint)Process.GetCurrentProcess().Id;
    static string WindowClass(IntPtr h)
    {
        var name = new StringBuilder(256);
        GetClassName(h, name, name.Capacity);
        return name.ToString();
    }

    static string AppName(uint p)
    {
        try
        {
            using (var process = Process.GetProcessById((int)p))
                return process.ProcessName.ToLowerInvariant();
        }
        catch
        {
            return "";
        }
    }

    static bool Eligible(IntPtr h)
    {
        if (h == IntPtr.Zero || !IsWindow(h) || !IsWindowVisible(h) || IsIconic(h) || h == GetShellWindow() || h == GetDesktopWindow())
            return false;
        uint owner;
        if (GetWindowThreadProcessId(h, out owner) == 0 || owner == self || excluded.Contains(WindowClass(h)))
            return false;
        return true;
    }

    uint targetThread;
    string targetClass = "", appName = "";
    IntPtr recentlyFocused;
    int ticket;
    void TrackFocus()
    {
        if (Visible || closing || settings != null)
            return;
        var current = GetForegroundWindow();
        if (recentlyFocused != current && Eligible(current))
            recentlyFocused = current;
    }

    void CaptureTarget(bool trayLaunch = false)
    {
        IntPtr h = GetForegroundWindow();
        if (trayLaunch && !Eligible(h) && Eligible(recentlyFocused))
            h = recentlyFocused;
        target = Eligible(h) ? h : IntPtr.Zero;
        targetThread = 0;
        pid = 0;
        appName = targetClass = "";
        title = "Desktop";
        if (target == IntPtr.Zero)
            return;
        targetThread = GetWindowThreadProcessId(target, out pid);
        targetClass = WindowClass(target);
        appName = AppName(pid);
        var text = new StringBuilder(300);
        GetWindowText(target, text, text.Capacity);
        title = text.Length == 0 ? appName : text.ToString();
    }

    bool Alive()
    {
        uint p;
        return Eligible(target) && GetWindowThreadProcessId(target, out p) == targetThread && p == pid && WindowClass(target) == targetClass;
    }

    void After(int ms, Action work)
    {
        var t = new Timer
        {
            Interval = ms
        };
        t.Tick += delegate
        {
            t.Stop();
            t.Dispose();
            if (IsDisposed)
                return;
            try
            {
                work();
            }
            catch (Exception e)
            {
                Notice(e.Message);
            }
        };
        t.Start();
    }

    static readonly int[] F11Wait =
    {
        150,
        225,
        300,
        450
    };
    void Fullscreen()
    {
        if (!Alive() || GetForegroundWindow() != target)
            return;
        if (GetAsyncKeyState(16) < 0 || GetAsyncKeyState(17) < 0 || GetAsyncKeyState(18) < 0 || GetAsyncKeyState(91) < 0 || GetAsyncKeyState(92) < 0)
        {
            Notice("Release Shift, Ctrl, Alt or Windows, then try F11 again.");
            return;
        }

        Chord((byte)Keys.F11);
    }
}
