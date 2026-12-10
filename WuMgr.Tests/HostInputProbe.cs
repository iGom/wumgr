using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using WuMgr.Tui;

namespace WuMgr.Tests;

// Foreground console input only. Never persist arbitrary characters, modifiers alone or pasted text.
internal static class HostInputProbe
{
    [StructLayout(LayoutKind.Explicit, Size = 20)]
    private struct InputRecord
    {
        [FieldOffset(0)] public ushort Type;
        [FieldOffset(4)] public int Down;
        [FieldOffset(10)] public ushort VirtualKey;
        [FieldOffset(12)] public ushort Scan;
        [FieldOffset(14)] public ushort Character;
        [FieldOffset(16)] public uint Modifiers;
        [FieldOffset(8)] public uint Buttons;
        [FieldOffset(12)] public uint MouseModifiers;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern nint GetStdHandle(int kind);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetConsoleMode(nint handle, out uint mode);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetConsoleMode(nint handle, uint mode);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern uint WaitForSingleObject(nint handle, uint milliseconds);
    [DllImport("kernel32.dll", SetLastError = true, ExactSpelling = true)]
    private static extern bool ReadConsoleInputW(nint handle, out InputRecord record, uint count, out uint read);

    internal static int Run(string directory, string workspace, bool includeMouse = true)
    {
        if (Console.IsInputRedirected || Console.IsOutputRedirected || !Path.IsPathFullyQualified(workspace) ||
            Directory.Exists(workspace) || File.Exists(workspace))
        {
            Console.Error.WriteLine("Use the foreground console and a new diagnostic workspace.");
            return 2;
        }

        try
        {
            using var file = new FileStream(Path.Combine(directory, "host-input.jsonl"), FileMode.CreateNew, FileAccess.Write, FileShare.Read);
            using var writer = new StreamWriter(file) { AutoFlush = true };
            void Write(object entry) => writer.WriteLine(JsonSerializer.Serialize(entry));
            var handle = GetStdHandle(-10);
            if (!GetConsoleMode(handle, out uint original)) throw new Win32Exception(Marshal.GetLastWin32Error());
            // Same console input flags as Terminal.Gui 2.6.0 WindowsInput. Restore before starting the actual TUI.
            uint requested = (original | 0x10u | 0x80u) & ~(0x40u | 0x01u);
            if (!SetConsoleMode(handle, requested)) throw new Win32Exception(Marshal.GetLastWin32Error());
            try
            {
                if (!GetConsoleMode(handle, out uint effective)) throw new Win32Exception(Marshal.GetLastWin32Error());
                Write(new { layer = "console-mode", original, requested, effective,
                    windowsTerminalSession=TerminalInputHost.WindowsTerminal, wtSessionPresent=!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("WT_SESSION")) });
                foreach (var gesture in new[] { "F2", "F3", "Ctrl+F3", "Click", "Ctrl+Click", "Shift+Click", "Ctrl+Shift+Click" })
                    if (includeMouse || !gesture.EndsWith("Click",StringComparison.Ordinal)) Capture(handle, gesture, Write);
            }
            finally
            {
                if (!SetConsoleMode(handle, original)) throw new Win32Exception(Marshal.GetLastWin32Error());
            }

            Console.WriteLine("WuMgr Overview: press F2 then Esc, F3 twice, Ctrl+F3 then Esc if the chooser opens. Quit with F10.");
            if (includeMouse) Console.WriteLine("Also click a row, Shift+click another and Ctrl+Shift+click a third.");
            var counts = new Dictionary<string,int>();
            bool dropped = false;
            var timer = Stopwatch.StartNew();
            Write(new { layer = "tui-start", utc = DateTimeOffset.UtcNow });
            int result = TerminalUi.RunOwnerInputTrace(workspace, (layer, value) =>
            {
                counts.TryGetValue(layer, out int count);
                if (count >= 32 || timer.Elapsed >= TimeSpan.FromMinutes(3)) { dropped = true; return; }
                counts[layer] = count + 1;
                Write(new { layer, value, utc = DateTimeOffset.UtcNow });
            });
            Write(new { layer = "tui-exit", result, capped = dropped });
            return result;
        }
        catch (Exception e)
        {
            Console.Error.WriteLine($"{e.GetType().Name} (0x{e.HResult:X8}): {e.Message}");
            return 1;
        }
    }

    private static void Capture(nint handle, string gesture, Action<object> write)
    {
        Console.WriteLine($"Console input: press {gesture} once now. The next prompt appears in six seconds.");
        var sequence = new OwnerSortKeySequence();
        int observations = 0;
        write(new { layer = "console-start", gesture, utc = DateTimeOffset.UtcNow });
        var timer = Stopwatch.StartNew();
        while (timer.Elapsed < TimeSpan.FromSeconds(6))
        {
            uint wait = WaitForSingleObject(handle, 100);
            if (wait == 258) continue; // WAIT_TIMEOUT
            if (wait != 0 || !ReadConsoleInputW(handle, out var record, 1, out uint read))
                throw new Win32Exception(Marshal.GetLastWin32Error());
            if (read!=0 && record.Type==2 && gesture.EndsWith("Click",StringComparison.Ordinal) &&
                record.Modifiers==0 && (record.Buttons&1)!=0 && observations++<12) {
                write(new { layer="console-mouse",gesture,shift=(record.MouseModifiers&16)!=0,ctrl=(record.MouseModifiers&12)!=0 });
            }
            if (read == 0 || record.Type != 1 || record.Down == 0) continue;
            string? label = sequence.Feed((char)record.Character);
            if (observations >= 24) continue;
            if (record.VirtualKey is 0x71 or 0x72)
            {
                var value = ((record.Modifiers & 12) != 0 ? "Ctrl+" : "") + ((record.Modifiers & 3) != 0 ? "Alt+" : "")
                    + ((record.Modifiers & 16) != 0 ? "Shift+" : "") + (record.VirtualKey == 0x72 ? "F3" : "F2");
                write(new { layer = "console-vk", gesture, value, scan = record.Scan, utc = DateTimeOffset.UtcNow });
                observations++;
            }
            else if (label != null)
            {
                write(new { layer = "console-vt", gesture, value = label, utc = DateTimeOffset.UtcNow });
                observations++;
            }
        }
        write(new { layer = "console-end", gesture, observations });
    }
}
