using System.Runtime.InteropServices;

namespace WuMgr.Core.Applications;

internal static class PackageTrust
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct FileInfo
    {
        public uint Size;
        [MarshalAs(UnmanagedType.LPWStr)] public string Path;
        public IntPtr Handle, KnownSubject;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct TrustData
    {
        public uint Size;
        public IntPtr Callback, Client;
        public uint Ui, Revocation, Choice;
        public IntPtr File;
        public uint StateAction;
        public IntPtr State, Url;
        public uint Flags, Context;
        public IntPtr SignatureSettings;
    }

    [DllImport("wintrust.dll", ExactSpelling = true)]
    private static extern int WinVerifyTrust(IntPtr owner, in Guid action, ref TrustData subject);

    internal static int Verify(FileStream file)
    {
        var info = new FileInfo { Size = (uint)Marshal.SizeOf<FileInfo>(), Path = file.Name, Handle = file.SafeFileHandle.DangerousGetHandle() };
        IntPtr ptr = Marshal.AllocHGlobal((int)info.Size);
        try
        {
            Marshal.StructureToPtr(info,ptr,false);
            var subject = new TrustData { Size = (uint)Marshal.SizeOf<TrustData>(), Ui = 2, Choice = 1, File = ptr,
                Flags = 0x1000, StateAction = 0 }; // WTD_CACHE_ONLY_URL_RETRIEVAL / WTD_STATEACTION_IGNORE.
            return WinVerifyTrust(new IntPtr(-1),new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE"),ref subject);
        }
        finally
        {
            Marshal.DestroyStructure<FileInfo>(ptr);
            Marshal.FreeHGlobal(ptr);
            GC.KeepAlive(file);
        }
    }
}
