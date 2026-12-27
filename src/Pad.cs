using System.Runtime.InteropServices;

public static class Pad
{
    [DllImport("xinput1_4.dll")]
    static extern int XInputGetState(int i, [Out] byte[] state);
    public static int X
    {
        get
        {
            return System.BitConverter.ToInt16(buf, 8);
        }
    }

    public static int Y
    {
        get
        {
            return System.BitConverter.ToInt16(buf, 10);
        }
    }

    static byte[] buf = new byte[16];
    public static int Read(int slot)
    {
        return XInputGetState(slot, buf) == 0 ? System.BitConverter.ToUInt16(buf, 4) : -1;
    }
}
