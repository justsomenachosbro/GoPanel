using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

partial class Deck
{
    // Keep the original four-button profile and the two independent input modes separate.
    const int Off = 11;
    static readonly Lazy<string[]> rearLabels = new Lazy<string[]>(() => names.Concat(new[] { "Volume down", "Volume up", "Mute audio", "Play / pause", "Previous track", "Next track" }).ToArray());
    static string[] rearNames
    {
        get
        {
            return rearLabels.Value;
        }
    }

    int[] rear =
    {
        Off,
        Off
    };
    readonly long[] pulses =
    {
        -1000,
        -1000
    };
    int seen, editingRear = -1, draft = Off;
    bool awaitingRear;
    string rearStatus = "";
    string RearFile
    {
        get
        {
            return Path.Combine(folder, routed ? "rear-routed.ini" : "rear.ini");
        }
    }

    static bool IsRearSignal(int code)
    {
        return code == 5 || code == 6 || code == 14 || code == 15;
    }

    static int[] ParseRear(string text)
    {
        string[] parts = text.Trim().Split(',');
        int a, b;
        if (parts.Length == 2 && int.TryParse(parts[0], out a) && int.TryParse(parts[1], out b) && a >= 0 && b >= 0 && a < rearNames.Length && b < rearNames.Length)
            return new[]
            {
                a,
                b
            };
        return new[]
        {
            Off,
            Off
        };
    }

    void LoadRear()
    {
        rear = new[]
        {
            Off,
            Off
        };
        try
        {
            if (File.Exists(RearFile))
                rear = ParseRear(File.ReadAllText(RearFile));
        }
        catch (IOException)
        {
            Notice("Could not read the rear button settings.");
        }
        catch (UnauthorizedAccessException)
        {
            Notice("Could not access the rear button settings.");
        }

        ResetRear();
        BindRearKeys(false);
    }

    void BindRearKeys(bool testing)
    {
        if (raw != null)
            raw.RearKeys(armed && routed && (testing || rear[0] != Off), armed && routed && (testing || rear[1] != Off));
    }

    void ResetRear()
    {
        seen = 0;
        editingRear = -1;
        awaitingRear = false;
        rearStatus = "";
        pulses[0] = pulses[1] = -1000;
    }

    void SaveRear()
    {
        int i = editingRear;
        if (i < 0)
            return;
        if (draft != Off && (seen & (1 << i)) == 0)
        {
            awaitingRear = true;
            rearStatus = "Press Y" + (i + 1) + " to verify and save.";
            return;
        }

        int[] next = (int[])rear.Clone();
        next[i] = draft;
        if (!demo)
        {
            string tmp = null;
            try
            {
                Directory.CreateDirectory(folder);
                tmp = RearFile + "." + Guid.NewGuid().ToString("N") + ".tmp";
                File.WriteAllText(tmp, string.Join(",", next));
                if (File.Exists(RearFile))
                    File.Replace(tmp, RearFile, null);
                else
                    File.Move(tmp, RearFile);
            }
            catch (Exception)
            {
                awaitingRear = false;
                rearStatus = "Save failed. Try again.";
                return;
            }
            finally
            {
                if (tmp != null)
                    try
                    {
                        File.Delete(tmp);
                    }
                    catch (IOException)
                    {
                    }
                    catch (UnauthorizedAccessException)
                    {
                    }
            }
        }

        rear = next;
        editingRear = -1;
        awaitingRear = false;
        rearStatus = "Y" + (i + 1) + " saved";
    }

    void RearPress(int code)
    {
        if (!IsRearSignal(code) || settings != null || closing || !armed || routed != (code >= 10))
            return;
        int i = code - (routed ? 14 : 5);
        if (Visible || demo)
        {
            if (tab == 2)
            {
                lastActivity = Now;
                seen |= 1 << i;
                pulses[i] = Now;
                if (awaitingRear && editingRear == i)
                    SaveRear();
                else if (awaitingRear)
                    rearStatus = "Press Y" + (editingRear + 1) + " to save.";
                else
                    rearStatus = "Y" + (i + 1) + " detected";
                Invalidate();
                if (!demo)
                    After(360, delegate
                    {
                        if (Visible && tab == 2)
                            Invalidate();
                    });
                return;
            }

            if (rear[i] == 10 && !demo)
                Toggle();
            return;
        }

        if (rear[i] != Off)
            RunMapping(rear[i]);
    }

    void RearNav(int d)
    {
        rearStatus = "";
        if (editingRear >= 0)
        {
            if (d == 2)
            {
                editingRear = -1;
                awaitingRear = false;
                rearStatus = "Change cancelled";
            }
            else if (d == 0)
                SaveRear();
            else if (d == 1 || d == -1 || d == 3 || d == -3)
            {
                awaitingRear = false;
                draft = Cycle(draft, d < 0 ? -1 : 1, rearNames.Length);
            }
        }
        else if (d == 2)
        {
            Page(1);
            selection = 4;
        }
        else if (d == 3 || d == -3)
            Page(Cycle(tab, Math.Sign(d), tabs.Length));
        else if (d == -1 || d == 1)
            selection = Cycle(selection, d, 3);
        else if (d == 0)
        {
            if (selection == 2)
            {
                if (!demo)
                    Dismiss(42, true);
            }
            else if (!armed && !demo)
                rearStatus = "Set up front buttons first.";
            else
            {
                editingRear = selection;
                draft = rear[selection];
            }
        }

        Invalidate();
    }

    void RearTouch(float x, float y)
    {
        if (editingRear >= 0)
        {
            if (y >= 345 && y < 405 && x > 624)
                Nav(x < 780 ? -3 : 3);
            else if (x < 620 && y >= 121 + editingRear * 54 && y < 171 + editingRear * 54)
                Nav(0);
            return;
        }

        if (x >= 26 && x < 609 && y >= 121 && y < 283)
        {
            selection = (int)((y - 121) / 54);
            Nav(0);
        }
    }

    void TestRear(string path)
    {
        armed = true;
        if (!ParseRear("11,0").SequenceEqual(new[] { 11, 0 }) || !ParseRear("-1,0").SequenceEqual(new[] { 11, 11 }) || !ParseRear("11,18").SequenceEqual(new[] { 11, 11 }) || !ParseRear("bad").SequenceEqual(new[] { 11, 11 }))
            Environment.Exit(30);
        var probe = new LegionButtons();
        var signals = new System.Collections.Generic.List<int>();
        Action<int> sample = signals.Add;
        probe.Update(3, 3, sample);
        probe.Update(0, 0, sample);
        probe.Update(1, 128, sample);
        probe.Update(0, 0, sample);
        probe.Update(2, 0, sample);
        probe.Update(0, 0, sample);
        probe.Update(0, 1, sample);
        probe.Update(0, 1, sample);
        probe.Update(0, 0, sample);
        probe.Update(0, 2, sample);
        probe.Update(0, 0, sample);
        probe.Update(0, 3, sample);
        probe.Update(0, 0, sample);
        if (!signals.SequenceEqual(new[] { 1, 2, 5, 6 }))
            Environment.Exit(31);
        Page(2);
        using (var img = Render())
            img.Save(Path.Combine(path, "page2.png"), System.Drawing.Imaging.ImageFormat.Png);
        ReadNavigation(0, 4096);
        Nav(3);
        Nav(0);
        if (!awaitingRear || draft != 12 || rear[0] != Off)
            Environment.Exit(32);
        Dispatch(6);
        Dispatch(14);
        if (!awaitingRear || rear[0] != Off)
            Environment.Exit(33);
        using (var img = Render())
            img.Save(Path.Combine(path, "verify.png"), System.Drawing.Imaging.ImageFormat.Png);
        Dispatch(5);
        if (awaitingRear || editingRear != -1 || rear[0] != 12 || rear[1] != Off)
            Environment.Exit(34);
        Nav(1);
        Nav(0);
        Nav(3);
        Nav(3);
        Nav(2);
        if (rear[1] != Off)
            Environment.Exit(35);
        Nav(0);
        Nav(3);
        Nav(3);
        Nav(0);
        if (rear[1] != 13 || rear[0] != 12)
            Environment.Exit(36);
        Nav(2);
        if (tab != 1 || selection != 4)
            Environment.Exit(37);
        Nav(0);
        if (tab != 2)
            Environment.Exit(38);
        OnMouseDown(new MouseEventArgs(MouseButtons.Left, 1, 200, 260, 0));
        OnMouseDown(new MouseEventArgs(MouseButtons.Left, 1, 300, 1140, 0));
        OnMouseDown(new MouseEventArgs(MouseButtons.Left, 1, 1200, 1140, 0));
        if (rear[0] != Off || rear[1] != 13)
            Environment.Exit(39);
        routed = true;
        Page(2);
        Nav(0);
        Nav(-3);
        Nav(0);
        Dispatch(5);
        if (!awaitingRear)
            Environment.Exit(40);
        Dispatch(14);
        if (rear[0] != 10)
            Environment.Exit(41);
        Nav(1);
        Nav(0);
        Nav(-3);
        Nav(0);
        Dispatch(15);
        if (rear[1] != 12)
            Environment.Exit(42);
        routed = false;
        Page(0);
        OnMouseDown(new MouseEventArgs(MouseButtons.Left, 1, 1640, 110, 0));
        if (tab != 2)
            Environment.Exit(43);
        rear = new[]
        {
            0,
            8
        };
        Nav(1);
        Nav(0);
        Dispatch(5);
        using (var img = Render())
            img.Save(Path.Combine(path, "choose.png"), System.Drawing.Imaging.ImageFormat.Png);
        rear = new[]
        {
            Off,
            Off
        };
        armed = false;
        Page(0);
    }

    void DrawRear(Graphics g, Brush ink, Brush dark, Brush cyan, Brush gold, Brush muted, Brush bar, Pen pen, Font font, StringFormat format, Action<string, int, int, Brush> put, Action<string, int, int, Brush> mini, Action<string, int, int, Brush> center)
    {
        bool picking = editingRear >= 0;
        for (int i = 0; i < 3; i++)
        {
            int y = 121 + i * 54;
            bool sel = selection == i;
            if (sel)
                g.FillRectangle(awaitingRear ? gold : cyan, 30, y, 575, 48);
            if (sel)
                put(">", 39, y + 12, dark);
            put(i == 0 ? "Y1   Left rear" : i == 1 ? "Y2   Right rear" : "Front button setup", 64, y + 12, sel ? dark : ink);
            string value = i == 2 ? "Edit" : rearNames[editingRear == i ? draft : rear[i]];
            string field = editingRear == i ? "< " + value + " >" : "[ " + value + " ]";
            put(field, 584 - (int)g.MeasureString(field, font, 960, format).Width, y + 12, sel ? dark : cyan);
        }

        g.DrawLine(pen, 34, 301, 598, 301);
        mini("LIVE BUTTON TEST", 44, 322, cyan);
        mini(routed ? "COMPANION" : "LEGION HID", 481, 322, muted);
        for (int i = 0; i < 2; i++)
        {
            int x = 42 + 284 * i;
            bool checkedOnce = (seen & (1 << i)) != 0;
            bool pressed = Now - pulses[i] < 330 || (!routed && raw != null && (raw.buttons.Rear & (1 << i)) != 0);
            bool busy = routed && raw != null && !raw.rearHotkeys[i];
            g.FillRectangle(pressed ? cyan : bar, x, 354, 263, 64);
            g.DrawRectangle(pen, x, 354, 263, 64);
            put("Y" + (i + 1), x + 18, 374, pressed ? dark : cyan);
            put(busy ? "Key busy" : pressed ? "Pressed" : checkedOnce ? "Verified" : "Waiting", x + 83, 374, pressed ? dark : busy ? gold : ink);
        }

        if (routed)
            mini("Y1  Ctrl + Alt + F9            Y2  Ctrl + Alt + F11", 45, 445, ink);
        else
            mini("Press each rear button here to test it.", 45, 445, ink);
        mini("Rear actions pause on this tab.", 45, 471, muted);
        string heading = awaitingRear ? "VERIFY BUTTON" : picking ? "CHOOSE ACTION" : selection == 2 ? "FRONT BUTTONS" : "REAR BUTTON";
        center(heading, 782, 127, gold);
        string button = selection == 0 ? "Y1" : "Y2";
        string desc;
        if (selection == 2)
            desc = "Change your four front buttons, controller slot, routing and sign-in preference.";
        else if (awaitingRear)
            desc = "Press " + button + " once to save. If another app also reacts, clear its mapping before using this button.";
        else if (picking)
            desc = draft == Off ? "Turn off this mapping. Other apps can still use " + button + "." : draft == 3 ? "Show a prompt. Press A to ask the active app to close or B to cancel." : draft == 8 ? "Save a screenshot with Windows + Print Screen." : draft < 10 ? help[draft] : draft == 10 ? "Open or close Go Panel. The Buttons tab is reserved for testing." : "Use " + button + " for the Windows media command shown on the left.";
        else
            desc = "Select " + button + " to choose an action. Use Left or Right to change it. Press A to save.";
        g.DrawString(desc, font, ink, new RectangleF(644, 169, 278, 152), format);
        g.DrawLine(pen, 638, 328, 922, 328);
        if (picking)
        {
            center("<  Prev     Next  >", 782, 356, gold);
            center(awaitingRear ? button + "  Save   B Cancel" : "A Save   B Cancel", 782, 413, ink);
        }
        else
        {
            mini("INPUT MODE", 644, 354, cyan);
            put(routed ? "Companion routing" : demo || raw != null && raw.buttons.HasRear ? "Legion HID active" : "Waiting for HID", 644, 380, ink);
            mini("SAVED PER BUTTON", 644, 431, cyan);
            put("B  Back to settings", 644, 457, ink);
        }

        if (rearStatus.Length > 0)
            mini(rearStatus, 20, 524, gold);
    }
}
