using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Xml.Linq;

namespace WuMgr.Core.Applications;

internal static class CabinetBlockMap
{
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    private struct CabinetEntry
    {
        public IntPtr Name;
        public uint Size, Error;
        public ushort Date, Time, Attributes;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)] public string Target;
    }
    private delegate uint Callback(IntPtr context, uint notification, IntPtr first, IntPtr second);

    [DllImport("setupapi.dll",CharSet=CharSet.Unicode,SetLastError=true,ExactSpelling=true)]
    [return:MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetupIterateCabinetW(string cabinet, uint reserved, Callback notify, IntPtr context);

    internal static XDocument? Read(string cabinet)
    {
        var temp = Directory.CreateTempSubdirectory("wumgr-map-");
        string target = Path.Combine(temp.FullName,"map.xml");
        bool selected = false;
        string? problem = null;
        uint Notify(IntPtr context,uint message,IntPtr first,IntPtr second)
        {
            const int fileInCabinet=0x11, needNewCabinet=0x12, extracted=0x13;
            if (message == needNewCabinet) return 1223; // No second cabinet or external lookup.
            if (message == extracted) return 0;
            if (message != fileInCabinet) return 0;
            var entry = Marshal.PtrToStructure<CabinetEntry>(first);
            if (!string.Equals(Marshal.PtrToStringUni(entry.Name),"BlockMap.xml",StringComparison.OrdinalIgnoreCase)) return 2;
            if (selected || entry.Size is 0 or >32*1024*1024 || target.Length >= 260)
            { problem = "Ambiguous, oversized or unsupported cabinet block map."; return 2; }
            selected = true;
            entry.Target = target;
            Marshal.StructureToPtr(entry,first,false);
            return 1;
        }
        try
        {
            if (!SetupIterateCabinetW(cabinet,0,Notify,IntPtr.Zero)) throw new IOException("Cannot read block-map cabinet.",new Win32Exception(Marshal.GetLastWin32Error()));
            if (problem != null) throw new InvalidDataException(problem);
            if (!selected) return null;
            using var stream = PackageInspection.Open(target);
            var doc = PackageInspection.Xml(stream);
            return doc.Root?.Name.NamespaceName == PackageInspection.MapNamespace ? doc : null;
        }
        finally { temp.Delete(true); }
    }
}
