using System.Runtime.InteropServices;

namespace WuMgr.Tui;

internal static class TerminalInputHost
{
    [DllImport("kernel32.dll")] private static extern nint GetConsoleWindow();
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(nint window);
    internal static bool UsesVt(string? session,bool hasVisibleConsole) =>
        !string.IsNullOrWhiteSpace(session) && !hasVisibleConsole;
    internal static bool WindowsTerminal => UsesVt(Environment.GetEnvironmentVariable("WT_SESSION"),IsWindowVisible(GetConsoleWindow()));
}
