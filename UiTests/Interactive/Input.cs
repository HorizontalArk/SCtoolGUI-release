using System.ComponentModel;
using System.Runtime.InteropServices;

namespace SCtoolGui.UiTests.Interactive;

/// <summary>本物のマウスとキーボードの入力を送る。</summary>
internal static class Input
{
    [StructLayout(LayoutKind.Sequential)]
    internal struct Point { public int X, Y; }

    [StructLayout(LayoutKind.Sequential)]
    private struct MouseInput { public int X, Y; public uint Data, Flags, Time; public IntPtr Extra; }

    [StructLayout(LayoutKind.Sequential)]
    private struct KeyInput { public ushort Key, Scan; public uint Flags, Time; public IntPtr Extra; }

    [StructLayout(LayoutKind.Explicit)]
    private struct InputData { [FieldOffset(0)] public MouseInput Mouse; [FieldOffset(0)] public KeyInput Key; }

    [StructLayout(LayoutKind.Sequential)]
    private struct Item { public uint Type; public InputData Data; }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint count, Item[] items, int size);

    [DllImport("user32.dll")]
    private static extern bool SetCursorPos(int x, int y);

    [DllImport("user32.dll")]
    internal static extern bool GetCursorPos(out Point point);

    private const uint TypeMouse = 0, TypeKey = 1;
    private const uint LeftDown = 0x0002, LeftUp = 0x0004, KeyUp = 0x0002;

    /// <summary>キーを順に押し、逆の順に離す。途中で失敗しても、押したままにしない。</summary>
    public static void Press(params ushort[] keys)
    {
        try { foreach (ushort key in keys) Send(Key(key, 0)); }
        finally { foreach (ushort key in keys.Reverse()) Send(Key(key, KeyUp)); }
    }

    public static void Drag(Point from, Point to)
    {
        SetCursorPos(from.X, from.Y);
        Thread.Sleep(100);
        Send(Mouse(LeftDown));
        try
        {
            const int steps = 10;
            for (int i = 1; i <= steps; i++)
            {
                SetCursorPos(from.X + (to.X - from.X) * i / steps, from.Y + (to.Y - from.Y) * i / steps);
                Thread.Sleep(20);
            }
        }
        finally { Send(Mouse(LeftUp)); }
        Thread.Sleep(200);
    }

    public static void MoveTo(Point point) => SetCursorPos(point.X, point.Y);

    private static Item Key(ushort key, uint flags) => new() { Type = TypeKey, Data = new InputData { Key = new KeyInput { Key = key, Flags = flags } } };
    private static Item Mouse(uint flags) => new() { Type = TypeMouse, Data = new InputData { Mouse = new MouseInput { Flags = flags } } };

    private static void Send(Item item)
    {
        if (SendInput(1, [item], Marshal.SizeOf<Item>()) != 1) throw new Win32Exception();
    }
}
