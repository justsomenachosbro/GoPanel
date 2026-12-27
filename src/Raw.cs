using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Windows RAWINPUT prepends a report ID to the Legion controller payload.
// The two Legion keys are in payload byte 0 and Y1/Y2 in byte 2.
public sealed class LegionButtons
{
    public int Front { get; private set; }
    public int Rear { get; private set; }
    public bool Active { get; private set; }
    public bool HasRear { get; private set; }

    public void Reset()
    {
        Front = Rear = 0;
        Active = HasRear = false;
    }

    public void Update(int front, int rear, Action<int> press)
    {
        front &= 3;
        int frontEdge = Active ? front & ~Front : 0;
        Front = front;
        Active = true;
        int rearEdge = 0;
        if (rear >= 0)
        {
            rear &= 3;
            rearEdge = HasRear ? rear & ~Rear : 0;
            Rear = rear;
            HasRear = true;
        }

        if (press == null)
            return;
        if (frontEdge == 1)
            press(1);
        if (frontEdge == 2)
            press(2);
        // Do not validate or fire either paddle if the two are squeezed together.
        if (Rear == 1 && rearEdge == 1)
            press(5);
        if (Rear == 2 && rearEdge == 2)
            press(6);
    }
}

public class Raw : NativeWindow
{
    [StructLayout(LayoutKind.Sequential)]
    struct RID
    {
        public ushort page, usage;
        public int flags;
        public IntPtr hwnd;
    }

    [DllImport("user32.dll", SetLastError = true)]
    static extern bool RegisterRawInputDevices(RID[] r, int count, int size);
    [DllImport("user32.dll")]
    static extern uint GetRawInputData(IntPtr h, uint cmd, IntPtr data, ref uint size, int header);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern uint GetRawInputDeviceInfoW(IntPtr d, uint cmd, [Out] int[] info, ref uint size);
    [DllImport("user32.dll")]
    static extern bool RegisterHotKey(IntPtr h, int id, int mod, int key);
    [DllImport("user32.dll")]
    static extern bool UnregisterHotKey(IntPtr h, int id);
    public readonly LegionButtons buttons = new LegionButtons();
    public bool live
    {
        get
        {
            return buttons.Active;
        }
    }

    public Action<int> Press;
    public string error = "";
    string baseError;
    public bool[] rearHotkeys = new bool[2];
    public Raw()
    {
        CreateHandle(new CreateParams());
        RID r = new RID
        {
            page = 0xffa0,
            usage = 1,
            flags = 256,
            hwnd = Handle
        };
        if (!RegisterRawInputDevices(new RID[] { r }, 1, Marshal.SizeOf(r)))
            error = "HID registration failed";
        if (!RegisterHotKey(Handle, 100, 0x4003, 0x79))
            error += " Ctrl+Alt+F10 busy";
        baseError = error;
    }

    public void Route(bool on)
    {
        error = baseError;
        for (int i = 0; i < 4; i++)
        {
            UnregisterHotKey(Handle, 10 + i);
            if (on && !RegisterHotKey(Handle, 10 + i, 0x4003, 0x74 + i))
                error += " F" + (5 + i) + " busy";
        }

        RearKeys(false, false);
    }

    public void RearKeys(bool y1, bool y2)
    {
        for (int i = 0; i < 2; i++)
        {
            bool request = i == 0 ? y1 : y2;
            if (rearHotkeys[i] == request)
                continue;
            if (request)
                rearHotkeys[i] = RegisterHotKey(Handle, 14 + i, 0x4003, i == 0 ? 0x78 : 0x7a);
            else
            {
                UnregisterHotKey(Handle, 14 + i);
                rearHotkeys[i] = false;
            }
        }
    }

    IntPtr mem = Marshal.AllocHGlobal(8192), device;
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 786 && Press != null)
            Press(m.WParam.ToInt32());
        if (m.Msg == 255)
        {
            int h = 8 + IntPtr.Size * 2;
            uint len = 8192;
            if (GetRawInputData(m.LParam, 0x10000003, mem, ref len, h) != uint.MaxValue && len >= h + 10)
            {
                IntPtr d = Marshal.ReadIntPtr(mem, 8);
                if (device != d)
                {
                    int[] inf = new int[8];
                    inf[0] = 32;
                    uint bytes = 32;
                    if (GetRawInputDeviceInfoW(d, 0x2000000b, inf, ref bytes) != uint.MaxValue && inf[2] == 0x1a86 && inf[3] == 0xe310)
                    {
                        device = d;
                        buttons.Reset();
                    }
                }

                if (device == d && d != IntPtr.Zero)
                {
                    int size = Marshal.ReadInt32(mem, h), count = Marshal.ReadInt32(mem, h + 4);
                    for (int i = 0; size >= 2 && i < count && h + 8 + (long)(i + 1) * size <= len; i++)
                    {
                        int offset = h + 8 + i * size;
                        buttons.Update(Marshal.ReadByte(mem, offset + 1), size >= 4 ? Marshal.ReadByte(mem, offset + 3) : -1, Press);
                    }
                }
            }
        }

        base.WndProc(ref m);
    }
}
