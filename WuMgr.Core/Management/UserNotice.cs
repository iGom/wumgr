using Microsoft.Win32;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using Windows.Data.Xml.Dom;
using Windows.UI.Notifications;

namespace WuMgr.Core.Management;

internal sealed record NoticePhase(string Name,string Outcome,string? Detail = null,string? HResult = null);
internal sealed record NoticeResult(string Status, string? Reason = null, string? HResult = null,
    string? Phase = null, NoticePhase[]? Phases = null, string? ActivationId = null);
internal sealed class NoticeAttempt
{
    private readonly List<NoticePhase> phases = [];
    private string current = "starting";

    public T Step<T>(string name,Func<T> operation,Func<T,string?>? detail = null)
    {
        current = name;
        T result = operation();
        phases.Add(new(name,"completed",detail?.Invoke(result)));
        return result;
    }

    public void Step(string name,Action operation) => Step(name,() => { operation(); return true; });
    internal NoticeResult Deliver<TSetting,TToast>(Guid id, Func<TSetting> read, TSetting enabled,
        Func<TToast> create, Action<TToast> show) where TSetting : struct, Enum
    {
        current = "Setting";
        TSetting? setting = null;
        try { setting = read(); }
        catch (Exception e) when (e.HResult == unchecked((int)0x80070490))
        {
            phases.Add(new(current,"recoverable","Setting unknown before first Show.","0x80070490"));
        }
        if (setting is {} known)
        {
            phases.Add(new(current,"completed",known.ToString()));
            if (!EqualityComparer<TSetting>.Default.Equals(known,enabled)) return Unavailable(known.ToString());
        }
        var toast = Step("toast.create",create);
        Step("Show",() => show(toast));
        if (setting == null)
        {
            try { phases.Add(new("Setting.afterShow","completed",read().ToString())); }
            catch (Exception e) { phases.Add(new("Setting.afterShow","unavailable",e.GetType().Name,$"0x{e.HResult:X8}")); }
        }
        return Submitted(id);
    }

    public NoticeResult Failed(Exception error) => new("failed",error.Message,$"0x{error.HResult:X8}",current,
        [..phases,new(current,"failed",error.Message,$"0x{error.HResult:X8}")]);
    public NoticeResult Unavailable(string setting) => new("failed",setting,null,current,[..phases]);
    public NoticeResult Submitted(Guid id) => new("submitted",Phase:"Show",Phases:[..phases],ActivationId:id.ToString("N"));
}
internal static class UserNotice
{
    private const string Identity = "WuMgr.Desktop.UpdateManager";
    private const string Protocol = "wumgr-jobs";
    private const string Stub = "9ee6a9cf-6b5c-4f36-a2e5-002694ca24bf";
    private const string AumidKey = @"Software\Classes\AppUserModelId\" + Identity;
    private const string HistoryUri = Protocol + ":history";
    private const string Registration = @"Software\Classes\wumgr-jobs";
    private static string Shortcut => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),"WuMgr Update Manager.lnk");
    private static string App => Path.Combine(AppContext.BaseDirectory,"wumgr.exe");

    internal static NoticeResult Decide(bool scheduled,bool notify,int? pending) =>
        !scheduled ? new("skipped","interactive check") : !notify ? new("skipped","notify disabled") :
        pending is null or <= 0 ? new("skipped","no confirmed pending updates") : new("attempted");

    internal static NoticeResult Submit(string workspace,int pending)
    {
        var trace = new NoticeAttempt();
        try
        {
            string route = WorkspaceKey(workspace);
            Guid activation = Guid.NewGuid();
            trace.Step("protocol",() => RegisterProtocol(workspace,route));
            trace.Step("process-aumid",() => Marshal.ThrowExceptionForHR(SetCurrentProcessExplicitAppUserModelID(Identity)));
            trace.Step("app-identity",RegisterIdentity);
            trace.Step("shortcut-aumid",EnsureShortcut,value=>value);
            var client = trace.Step("CreateToastNotifier",() => ToastNotificationManager.CreateToastNotifier(Identity));
            return trace.Deliver(activation,() => client.Setting,NotificationSetting.Enabled,() =>
            {
                var xml = new XmlDocument();
                xml.LoadXml($"<toast activationType=\"protocol\" launch=\"{HistoryUri}/{route}/{activation:N}\"><visual><binding template=\"ToastGeneric\"><text>WuMgr</text><text>Pending updates: {pending}</text></binding></visual></toast>");
                return new ToastNotification(xml);
            },client.Show);
        }
        catch (Exception e) { return trace.Failed(e); }
    }

    internal static string WorkspaceKey(string workspace) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(workspace.ToUpperInvariant())).AsSpan(0,16)).ToLowerInvariant();

    internal static bool ParseRoute(string uri,out string route,out Guid activation)
    {
        string[] parts = uri.Split('/');
        route = "";
        activation = default;
        if (parts.Length != 3 || parts[0] != HistoryUri || !Guid.TryParseExact(parts[1],"N",out _) ||
            !Guid.TryParseExact(parts[2],"N",out activation)) return false;
        route = parts[1];
        return true;
    }

    internal static string? ActivationWorkspace(string uri)
    {
        using var key = Registry.CurrentUser.OpenSubKey(Registration);
        if (!Owned(key,"Application")) return null;
        if (uri == HistoryUri)
            return key!.GetValue("Workspace") is string previous && Path.IsPathFullyQualified(previous) ? previous : null;
        if (!ParseRoute(uri,out string route,out Guid activation)) return null;
        using var routes = key!.OpenSubKey("Workspaces");
        if (routes?.GetValue(route) is not string path || !Path.IsPathFullyQualified(path) ||
            !string.Equals(WorkspaceKey(path),route,StringComparison.OrdinalIgnoreCase)) return null;
        // Receipt proves that the shell invoked this route. The owner independently observes the Jobs view.
        string directory = Path.Combine(path,"Jobs","Activations");
        try
        {
            Directory.CreateDirectory(directory);
            File.WriteAllText(Path.Combine(directory,activation.ToString("N")+".json"),
                JsonSerializer.Serialize(new { phase="protocol_received", activationId=activation, at=DateTimeOffset.UtcNow },OutputFormat.Json));
        }
        catch (IOException) { } // A read-only workspace can still display history.
        catch (UnauthorizedAccessException) { }
        return path;
    }

    private static bool Owned(RegistryKey? key,string value) =>
        string.Equals(key?.GetValue(value) as string,App,StringComparison.OrdinalIgnoreCase);

    internal static void Remove()
    {
        using (var key = Registry.CurrentUser.OpenSubKey(AumidKey))
            if (Owned(key,"WuMgrApplication")) Registry.CurrentUser.DeleteSubKeyTree(AumidKey,false);
        using (var key = Registry.CurrentUser.OpenSubKey(Registration))
            if (!Owned(key,"Application")) return;
        Registry.CurrentUser.DeleteSubKeyTree(Registration,false);
        File.Delete(Shortcut);
    }

    private static void RegisterProtocol(string workspace,string route)
    {
        using var key = Registry.CurrentUser.CreateSubKey(Registration);
        key.SetValue("", "URL:WuMgr job history");
        key.SetValue("URL Protocol","");
        key.SetValue("Application",App);
        key.SetValue("Workspace",workspace);
        using (var routes = key.CreateSubKey("Workspaces")) routes.SetValue(route,workspace);
        using var open = key.CreateSubKey(@"shell\open\command");
        open.SetValue("",$"\"{App}\" --notification-open \"%1\"");
    }

    private static void RegisterIdentity()
    {
        using var key = Registry.CurrentUser.CreateSubKey(AumidKey);
        key.SetValue("DisplayName","WuMgr Update Manager");
        key.SetValue("CustomActivator",new Guid(Stub).ToString("B"));
        key.SetValue("WuMgrApplication",App);
    }

    private static string EnsureShortcut()
    {
        object shortcut = Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("00021401-0000-0000-c000-000000000046"),true)!)!;
        string temp = Path.Combine(Path.GetDirectoryName(Shortcut)!,Guid.NewGuid()+".lnk");
        try
        {
            var link = (IShellLink)shortcut;
            var store = (IProperties)shortcut;
            var file = (IPersistFile)shortcut;
            if (File.Exists(Shortcut))
            {
                file.Load(Shortcut,0);
                var target = new StringBuilder(32768);
                link.GetPath(target,target.Capacity,IntPtr.Zero,4);
                if (string.Equals(target.ToString(),App,StringComparison.OrdinalIgnoreCase) &&
                    ReadProperty(store,5) == Identity && Guid.TryParse(ReadProperty(store,26),out Guid id) && id == new Guid(Stub))
                    return "reused";
            }
            link.SetPath(App);
            SetProperty(store,5,31,Marshal.StringToCoTaskMemUni(Identity));
            IntPtr guid = Marshal.AllocCoTaskMem(16);
            Marshal.StructureToPtr(new Guid(Stub),guid,false);
            SetProperty(store,26,72,guid);
            store.Commit();
            file.Save(temp,true);
            bool existed = File.Exists(Shortcut);
            File.Move(temp,Shortcut,true);
            SHChangeNotify(existed ? 0x2000 : 2,5,Shortcut,IntPtr.Zero);
            return existed ? "updated" : "created";
        }
        finally { Marshal.FinalReleaseComObject(shortcut); File.Delete(temp); }
    }

    private static string? ReadProperty(IProperties store,uint id)
    {
        var key = new PropertyKey { Format = new("9f4c2855-9f79-4b39-a8d0-e1d42de1d5f3"), Id = id };
        store.GetValue(ref key,out Variant value);
        try
        {
            return value.Pointer == IntPtr.Zero ? null : value.Type switch
            {
                31 => Marshal.PtrToStringUni(value.Pointer), 72 => Marshal.PtrToStructure<Guid>(value.Pointer).ToString("B"), _ => null
            };
        }
        finally { PropVariantClear(ref value); }
    }

    [DllImport("shell32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    private static extern int SetCurrentProcessExplicitAppUserModelID(string id);
    [DllImport("shell32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    private static extern void SHChangeNotify(int change,uint flags,string path,IntPtr other);
    [DllImport("ole32.dll")] private static extern int PropVariantClear(ref Variant value);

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
    // IShellLinkW slots through SetPath. GetPath uses a Unicode buffer and optional WIN32_FIND_DATA.
    [ComImport, Guid("000214f9-0000-0000-c000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellLink
    {
        void GetPath([Out,MarshalAs(UnmanagedType.LPWStr)] StringBuilder buffer,int capacity,IntPtr findData,uint flags);
        void GetIDList(); void SetIDList(); void GetDescription(); void SetDescription();
        void GetWorkingDirectory(); void SetWorkingDirectory(); void GetArguments(); void SetArguments();
        void GetHotkey(); void SetHotkey(); void GetShowCmd(); void SetShowCmd(); void GetIconLocation();
        void SetIconLocation(); void SetRelativePath(); void Resolve(); void SetPath([MarshalAs(UnmanagedType.LPWStr)]string path);
    }
}
