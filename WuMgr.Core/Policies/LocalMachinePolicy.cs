using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace WuMgr.Core.Management;

internal sealed class LocalMachinePolicy : IDisposable
{
    // gpedit.h IGroupPolicyObject vtable; the methods before GetRegistryKey occupy native slots.
    [ComImport, Guid("EA502723-A23D-11D1-A7D3-0000F87571E3"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IGroupPolicyObject
    {
        void New([MarshalAs(UnmanagedType.LPWStr)] string path, [MarshalAs(UnmanagedType.LPWStr)] string name, uint flags);
        void OpenDSGPO([MarshalAs(UnmanagedType.LPWStr)] string path, uint flags);
        void OpenLocalMachineGPO(uint flags);
        void OpenRemoteMachineGPO([MarshalAs(UnmanagedType.LPWStr)] string computer, uint flags);
        void Save([MarshalAs(UnmanagedType.Bool)] bool machine, [MarshalAs(UnmanagedType.Bool)] bool add, in Guid extension, in Guid editor);
        void Delete();
        void GetName(IntPtr buffer, int length);
        void GetDisplayName(IntPtr buffer, int length);
        void SetDisplayName([MarshalAs(UnmanagedType.LPWStr)] string name);
        void GetPath(IntPtr buffer, int length);
        void GetDSPath(uint section, IntPtr buffer, int length);
        void GetFileSysPath(uint section, IntPtr buffer, int length);
        void GetRegistryKey(uint section, out IntPtr key);
    }

    private readonly IGroupPolicyObject gpo;
    private readonly RegistryKey root;
    private static readonly Guid RegistryExtension = new("35378EAC-683F-11D2-A89A-00C04FBBCFA2");
    private static readonly Guid Editor = new("0F6B957D-509E-11D1-A7CC-0000F87571E3");

    internal LocalMachinePolicy(bool writable)
    {
        var type = Type.GetTypeFromCLSID(new Guid("EA502722-A23D-11D1-A7D3-0000F87571E3"), true)!;
        gpo = (IGroupPolicyObject)Activator.CreateInstance(type)!;
        try
        {
            gpo.OpenLocalMachineGPO(writable ? 1u : 3u);
            gpo.GetRegistryKey(2, out var handle);
            root = RegistryKey.FromHandle(new SafeRegistryHandle(handle, ownsHandle:true), RegistryView.Registry64);
        }
        catch { Marshal.FinalReleaseComObject(gpo); throw; }
    }
    internal PolicyValue Read(PolicyTarget target)
    {
        using var key = root.OpenSubKey(target.Path);
        return PolicyValue.Read(key,target.Name);
    }
    internal void Write(PolicyTarget target, PolicyValue value)
    {
        using (var key = value == PolicyValue.Missing ? root.OpenSubKey(target.Path,true) : root.CreateSubKey(target.Path,true))
        {
            if (value == PolicyValue.Missing) key?.DeleteValue(target.Name,false);
            else key!.SetValue(target.Name,value.RegistryData(),Enum.Parse<RegistryValueKind>(value.Type));
        }
        gpo.Save(true,true,RegistryExtension,Editor);
        if (!RefreshPolicyEx(true,0)) throw new Win32Exception(Marshal.GetLastWin32Error(),"Local GPO saved; requesting policy refresh failed.");
    }
    [DllImport("userenv.dll", SetLastError = true)]
    private static extern bool RefreshPolicyEx(bool machine, uint options);
    public void Dispose()
    {
        root.Dispose();
        Marshal.FinalReleaseComObject(gpo);
    }
}
