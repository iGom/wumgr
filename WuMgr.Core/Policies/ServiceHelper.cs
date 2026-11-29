using System.ComponentModel;
using System.Runtime.InteropServices;
using System.ServiceProcess;
using Microsoft.Win32.SafeHandles;

namespace WuMgr.Core;

internal static class ServiceHelper
{
    private sealed class ServiceHandle : SafeHandleZeroOrMinusOneIsInvalid
    {
        public ServiceHandle() : base(true) { }
        protected override bool ReleaseHandle() => CloseServiceHandle(handle);
    }

    [DllImport("advapi32.dll", ExactSpelling = true)]
    private static extern bool CloseServiceHandle(IntPtr handle);

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern ServiceHandle OpenSCManager(string? machine, string? database, uint access);

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern ServiceHandle OpenService(ServiceHandle manager, string name, uint access);

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool ChangeServiceConfig(ServiceHandle service, uint type, uint startType, uint errorControl,
        string? binary, string? group, IntPtr tag, string? dependencies, string? account, string? password, string? display);

    internal static void ChangeStartMode(ServiceController svc, ServiceStartMode mode)
    {
        const uint connect = 1, changeConfig = 2, noChange = uint.MaxValue;
        using var manager = OpenSCManager(null, null, connect);
        if (manager.IsInvalid) throw new Win32Exception(Marshal.GetLastWin32Error());
        using var service = OpenService(manager, svc.ServiceName, changeConfig);
        if (service.IsInvalid) throw new Win32Exception(Marshal.GetLastWin32Error());
        if (!ChangeServiceConfig(service, noChange, (uint)mode, noChange, null, null, IntPtr.Zero, null, null, null, null))
            throw new Win32Exception(Marshal.GetLastWin32Error());
    }
}
