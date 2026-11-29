using System.Runtime.InteropServices;

namespace WuMgr.Core;

// Windows profile APIs preserve existing ANSI and Unicode settings, tool and language files.
public static class ProfileSettings
{
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int GetPrivateProfileString(string? section, string? key, string? fallback,
        [Out] char[] output, int capacity, string path);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool WritePrivateProfileString(string section, string key, string? value, string path);

    private static string Read(string path, string? section, string? key, string? fallback)
    {
        for (int capacity = 512; ; capacity = checked(capacity * 2))
        {
            var buffer = new char[capacity];
            int count = GetPrivateProfileString(section, key, fallback, buffer, capacity, Path.GetFullPath(path));
            if (count < capacity - (key == null ? 2 : 1)) return new string(buffer, 0, count);
        }
    }

    public static string Get(string path, string section, string key, string fallback = "") => Read(path, section, key, fallback);
    public static string[] Sections(string path) => Read(path, null, null, null).Split('\0', StringSplitOptions.RemoveEmptyEntries);
    public static void Set(string path, string section, string key, string? value)
    {
        if (!WritePrivateProfileString(section, key, value, Path.GetFullPath(path)))
            throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
    }
}
