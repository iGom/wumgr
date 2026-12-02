using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace WuMgr.Core;

internal static class InstallerProcess
{
    // The application name is supplied separately. CreateProcess does not have to parse or search for a long executable path.
    internal static string Extended(string path)
    {
        string full = Path.GetFullPath(path);
        if (full.StartsWith(@"\\?\",StringComparison.Ordinal)) return full;
        return full.StartsWith(@"\\",StringComparison.Ordinal) ? @"\\?\UNC\"+full[2..] : @"\\?\"+full;
    }
    internal static Task<int> Run(string file,IReadOnlyList<string> switches,CancellationToken token)
    {
        var app = Extended(file);
        if (switches.Any(arg => arg.Length == 0 || arg.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '/')))
            throw new ArgumentException("Invalid executable installer switch.");
        var command = new StringBuilder("\""+app+"\" "+string.Join(' ',switches));
        var startup = new Startup { Size = Marshal.SizeOf<Startup>() };
        token.ThrowIfCancellationRequested();
        if (!CreateProcessW(app,command,0,0,false,0x08000000,0,null,ref startup,out var process))
            throw new Win32Exception(Marshal.GetLastWin32Error());
        using (new SafeFileHandle(process.Thread,true)) { }
        var handle = new SafeFileHandle(process.Process,true);
        return Task.Run(() =>
        {
            using (handle)
            {
                if (WaitForSingleObject(handle,uint.MaxValue) != 0 || !GetExitCodeProcess(handle,out int exitCode))
                    throw new Win32Exception(Marshal.GetLastWin32Error());
                return exitCode;
            }
        });
    }
    [StructLayout(LayoutKind.Sequential)] private struct Startup
    {
        internal int Size; internal nint Reserved, Desktop, Title; internal uint X,Y,XSize,YSize,Columns,Rows,Fill,Flags;
        internal ushort Show,ReservedBytes; internal nint ReservedBuffer,Input,Output,Error;
    }
    [StructLayout(LayoutKind.Sequential)] private struct Handles { internal nint Process,Thread; internal uint Pid,Tid; }
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true,SetLastError=true)]
    private static extern bool CreateProcessW(string application,StringBuilder command,nint processSecurity,nint threadSecurity,bool inherit,
        uint flags,nint environment,string? directory,ref Startup startup,out Handles handles);
    [DllImport("kernel32.dll",SetLastError=true)] private static extern uint WaitForSingleObject(SafeFileHandle handle,uint milliseconds);
    [DllImport("kernel32.dll",SetLastError=true)] private static extern bool GetExitCodeProcess(SafeFileHandle handle,out int result);
}
