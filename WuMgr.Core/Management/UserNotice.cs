using Microsoft.Win32;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using Windows.Data.Xml.Dom;
using Windows.UI.Notifications;

namespace WuMgr.Core.Management;

internal sealed record NoticeResult(string Status, string? Reason = null, string? HResult = null);
internal static class UserNotice
{
    private const string Identity = "WuMgr.Desktop.UpdateManager";
    private const string Protocol = "wumgr-jobs";
    private const string Stub = "9ee6a9cf-6b5c-4f36-a2e5-002694ca24bf";
    private const string Registration = @"Software\Classes\wumgr-jobs";
    private static string Shortcut => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),"WuMgr Update Manager.lnk");
    private static string App => Path.Combine(AppContext.BaseDirectory,"wumgr.exe");

    internal static NoticeResult Decide(bool scheduled,bool notify,int? pending) =>
        !scheduled ? new("skipped","interactive check") : !notify ? new("skipped","notify disabled") :
        pending is null or <= 0 ? new("skipped","no confirmed pending updates") : new("attempted");

    internal static NoticeResult Submit(string workspace,int pending)
    {
        try
        {
            Register(workspace);
            var client = ToastNotificationManager.CreateToastNotifier(Identity);
            if (client.Setting != NotificationSetting.Enabled) return new("failed",client.Setting.ToString());
            var xml = new XmlDocument();
            xml.LoadXml($"<toast activationType=\"protocol\" launch=\"wumgr-jobs:history\"><visual><binding template=\"ToastGeneric\"><text>WuMgr</text><text>Pending updates: {pending}</text></binding></visual></toast>");
            client.Show(new ToastNotification(xml));
            return new("submitted");
        }
        catch (Exception e) { return new("failed",e.Message,$"0x{e.HResult:X8}"); }
    }

    internal static string? ActivationWorkspace(string uri)
    {
        if (uri != "wumgr-jobs:history") return null;
        using var key = Registry.CurrentUser.OpenSubKey(Registration);
        return string.Equals(key?.GetValue("Application") as string,App,StringComparison.OrdinalIgnoreCase) &&
            key?.GetValue("Workspace") is string path && Path.IsPathFullyQualified(path) ? path : null;
    }

    internal static void Remove()
    {
        using (var key = Registry.CurrentUser.OpenSubKey(Registration))
            if (!string.Equals(key?.GetValue("Application") as string,App,StringComparison.OrdinalIgnoreCase)) return;
        Registry.CurrentUser.DeleteSubKeyTree(Registration,false);
        File.Delete(Shortcut);
    }

    private static void Register(string workspace)
    {
        using var key = Registry.CurrentUser.CreateSubKey(Registration);
        key.SetValue("", "URL:WuMgr job history");
        key.SetValue("URL Protocol","");
        key.SetValue("Application",App);
        key.SetValue("Workspace",workspace);
        using (var open = key.CreateSubKey(@"shell\open\command")) open.SetValue("",$"\"{App}\" --notification-open \"%1\"");
        object shortcut = Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("00021401-0000-0000-c000-000000000046"),true)!)!;
        string temp = Path.Combine(Path.GetDirectoryName(Shortcut)!,Guid.NewGuid()+".lnk");
        try
        {
            ((IShellLink)shortcut).SetPath(App);
            var store = (IProperties)shortcut;
            SetProperty(store,5,31,Marshal.StringToCoTaskMemUni(Identity));
            IntPtr guid = Marshal.AllocCoTaskMem(16);
            Marshal.StructureToPtr(new Guid(Stub),guid,false);
            SetProperty(store,26,72,guid);
            store.Commit();
            ((IPersistFile)shortcut).Save(temp,true);
            File.Move(temp,Shortcut,true);
        }
        finally { Marshal.FinalReleaseComObject(shortcut); File.Delete(temp); }
    }

    private static void SetProperty(IProperties store,uint id,ushort type,IntPtr pointer)
    {
        try
        {
            var key = new PropertyKey { Format = new("9f4c2855-9f79-4b39-a8d0-e1d42de1d5f3"), Id = id };
            var value = new Variant { Type = type, Pointer = pointer };
            store.SetValue(ref key,ref value);
        }
        finally { Marshal.FreeCoTaskMem(pointer); }
    }
    [StructLayout(LayoutKind.Sequential,Pack=4)] private struct PropertyKey { public Guid Format; public uint Id; }
    [StructLayout(LayoutKind.Explicit,Size=24)] private struct Variant
    { [FieldOffset(0)] public ushort Type; [FieldOffset(8)] public IntPtr Pointer; }
    [ComImport, Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IProperties
    {
        void GetCount(out uint count); void GetAt(uint index,out PropertyKey key); void GetValue(ref PropertyKey key,out Variant value);
        void SetValue(ref PropertyKey key,ref Variant value); void Commit();
    }
    // IShellLinkW slots preceding SetPath. This code only calls SetPath.
    [ComImport, Guid("000214f9-0000-0000-c000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellLink
    {
        void GetPath(); void GetIDList(); void SetIDList(); void GetDescription(); void SetDescription();
        void GetWorkingDirectory(); void SetWorkingDirectory(); void GetArguments(); void SetArguments();
        void GetHotkey(); void SetHotkey(); void GetShowCmd(); void SetShowCmd(); void GetIconLocation();
        void SetIconLocation(); void SetRelativePath(); void Resolve(); void SetPath([MarshalAs(UnmanagedType.LPWStr)]string path);
    }
}
