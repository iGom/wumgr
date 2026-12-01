using System.Runtime.InteropServices;
using System.Text;

namespace WuMgr.Core.Applications;

internal static class ExportVolume
{
    // Resolve mounted volumes as well as drive roots. Failure of supplementary diagnostics cannot mask the provider error.
    internal static object Read(string path)
    {
        try
        {
            var mount = new StringBuilder(32768);
            if (!GetVolumePathName(Path.GetFullPath(path),mount,mount.Capacity))
                return new { available = false, win32 = Marshal.GetLastWin32Error() };
            var fs = new StringBuilder(64);
            if (!GetVolumeInformation(mount.ToString(),IntPtr.Zero,0,out _,out _,out _,fs,fs.Capacity))
                return new { available = false, mount = mount.ToString(), win32 = Marshal.GetLastWin32Error() };
            bool space = GetDiskFreeSpaceEx(mount.ToString(),out ulong free,out _,out _);
            return new { available = true, mount = mount.ToString(), fileSystem = fs.ToString(), availableBytes = space ? (ulong?)free : null };
        }
        catch (Exception e) { return new { available = false, error = e.Message }; }
    }
    [DllImport("kernel32.dll",CharSet = CharSet.Unicode,SetLastError = true)]
    private static extern bool GetVolumePathName(string path,StringBuilder mount,int count);
    [DllImport("kernel32.dll",CharSet = CharSet.Unicode,SetLastError = true)]
    private static extern bool GetVolumeInformation(string root,IntPtr name,int n,out uint serial,out uint length,out uint flags,StringBuilder fs,int count);
    [DllImport("kernel32.dll",CharSet = CharSet.Unicode,SetLastError = true)]
    private static extern bool GetDiskFreeSpaceEx(string root,out ulong available,out ulong total,out ulong free);
}
