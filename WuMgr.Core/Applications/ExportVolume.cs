using System.Runtime.InteropServices;
using System.Text;

namespace WuMgr.Core.Applications;

internal sealed record VolumeReport(bool Available, string? Mount = null, string? FileSystem = null, ulong? AvailableBytes = null, int? Win32 = null, string? Error = null);

internal static class ExportVolume
{
    // Resolve mounted volumes as well as drive roots. Failure of supplementary diagnostics cannot mask the provider error.
    internal static VolumeReport Read(string path)
    {
        try
        {
            var mount = new StringBuilder(32768);
            if (!GetVolumePathName(Path.GetFullPath(path),mount,mount.Capacity))
                return new(false,Win32:Marshal.GetLastWin32Error());
            var fs = new StringBuilder(64);
            if (!GetVolumeInformation(mount.ToString(),IntPtr.Zero,0,out _,out _,out _,fs,fs.Capacity))
                return new(false,mount.ToString(),Win32:Marshal.GetLastWin32Error());
            bool space = GetDiskFreeSpaceEx(Path.GetFullPath(path),out ulong free,out _,out _);
            return new(true,mount.ToString(),fs.ToString(),space ? free : null,space ? null : Marshal.GetLastWin32Error());
        }
        catch (Exception e) { return new(false,Error:e.Message); }
    }
    [DllImport("kernel32.dll",CharSet = CharSet.Unicode,SetLastError = true)]
    private static extern bool GetVolumePathName(string path,StringBuilder mount,int count);
    [DllImport("kernel32.dll",CharSet = CharSet.Unicode,SetLastError = true)]
    private static extern bool GetVolumeInformation(string root,IntPtr name,int n,out uint serial,out uint length,out uint flags,StringBuilder fs,int count);
    [DllImport("kernel32.dll",CharSet = CharSet.Unicode,SetLastError = true)]
    private static extern bool GetDiskFreeSpaceEx(string root,out ulong available,out ulong total,out ulong free);
}
