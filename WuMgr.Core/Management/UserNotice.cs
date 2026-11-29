using System.Runtime.InteropServices;

namespace WuMgr.Core.Management;
// A scheduled check can notify its own interactive desktop after the terminal has closed.
internal static class UserNotice
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct Notice
    {
        internal uint Size;
        internal IntPtr Window;
        internal uint Id, Flags, Callback;
        internal IntPtr Icon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        internal string Tip;
        internal uint State, Mask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
        internal string Text;
        internal uint Timeout;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
        internal string Title;
        internal uint InfoFlags;
        internal Guid Guid;
        internal IntPtr BalloonIcon;
    }

    [DllImport("user32", CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateWindowEx(int style, string cls, string name, uint flags, int x, int y, int w, int h, IntPtr parent, IntPtr menu, IntPtr instance, IntPtr param);
    [DllImport("user32")]
    private static extern bool DestroyWindow(IntPtr window);
    [DllImport("user32", EntryPoint = "LoadIconW")]
    private static extern IntPtr LoadIcon(IntPtr instance, IntPtr id);
    [DllImport("shell32", CharSet = CharSet.Unicode)]
    private static extern bool Shell_NotifyIcon(uint message, ref Notice notice);
    internal static Task Show(int count, CancellationToken token) => Task.Run(() =>
    {
        var window = CreateWindowEx(0, "STATIC", "WuMgr", 0, 0, 0, 0, 0, new(-3), IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
        if (window == IntPtr.Zero)
            return;
        var notice = new Notice
        {
            Size = (uint)Marshal.SizeOf<Notice>(),
            Window = window,
            Id = 1,
            Flags = 2 | 4,
            Icon = LoadIcon(IntPtr.Zero, new(32516)),
            Tip = "WuMgr",
            Title = "WuMgr updates",
            Text = $"{count} pending updates. Open WuMgr for details.",
            InfoFlags = 1
        };
        try
        {
            if (!Shell_NotifyIcon(0, ref notice))
                return;
            notice.Flags = 0x10;
            if (Shell_NotifyIcon(1, ref notice))
                token.WaitHandle.WaitOne(TimeSpan.FromSeconds(10));
            Shell_NotifyIcon(2, ref notice);
        }
        finally
        {
            DestroyWindow(window);
        }
    });
}
