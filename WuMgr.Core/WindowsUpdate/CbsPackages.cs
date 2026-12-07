using System.Runtime.InteropServices;
using System.Xml;
using System.Xml.Linq;

namespace WuMgr.Core.Management;

public sealed record CbsPackage(string Identity, string State, int ReleaseType, string? Kb, string Family,
    string? InstallClient, bool? Applicable, int? RestartHint, string Eligibility, string? Problem = null)
{
    public string? Format { get; init; }
    public string? ProductName { get; init; }
    public string? Description { get; init; }
    public string? SupportInformation { get; init; }
    public CbsProperty[] Properties { get; init; } = [];
    public IReadOnlyDictionary<string,string>? KbSources { get; init; }
    public int? Visibility { get; init; }
    public int? RegisteredState { get; init; }
    public bool? ManifestPermanent { get; init; }
    public bool? SystemRebootPending { get; init; }
    public string? RegistrationIssue { get; init; }
}
internal sealed record CbsManifest(string? Kb, string Family, bool ParentMatches, bool Permanent, bool Hidden,bool Baseline=false)
{
    internal bool? DeclaredPermanent { get; init; }
}

internal static class CbsPackages
{
    private const string Dll = "DismApi.dll";
    private static readonly string[] States = ["NotPresent","UninstallPending","Staged","Removed","Installed","InstallPending","Superseded","PartiallyInstalled"];
    private static readonly StringComparer Equal = StringComparer.OrdinalIgnoreCase;

    // DISM uses packed wire structures. SYSTEMTIME contains eight 16-bit values.
    [StructLayout(LayoutKind.Sequential, Pack=1)]
    private struct SystemTime { public ushort Year,Month,DayOfWeek,Day,Hour,Minute,Second,Milliseconds; }
    [StructLayout(LayoutKind.Sequential, Pack=1)]
    private struct Entry { public nint Name; public int State,Release; public SystemTime Installed; }
    [StructLayout(LayoutKind.Sequential, Pack=1)]
    private struct Info {
        public nint Name; public int State,Release; public SystemTime Installed; public int Applicable;
        public nint Copyright,Company; public SystemTime Created; public nint Display,Description,Client,InstalledName;
        public SystemTime Updated; public nint Product,Version; public int Restart,FullyOffline; public nint Support,Properties; public uint PropertyCount; public nint Features; public uint FeatureCount;
    }
    [StructLayout(LayoutKind.Sequential,Pack=1)]
    private struct Property { public nint Name,Value,Path; }
    internal static string State(int value)=>value>=0 && value<States.Length ? States[value] : "Unknown";
    private delegate void ProgressCallback(uint current,uint total,nint data);
    [DllImport(Dll)] private static extern int DismGetPackages(uint session,out nint entries,out uint count);
    [DllImport(Dll,CharSet=CharSet.Unicode,ExactSpelling=true)]
    private static extern int DismGetPackageInfo(uint session,string identity,int kind,out nint info);
    [DllImport(Dll,CharSet=CharSet.Unicode,ExactSpelling=true)]
    private static extern int DismRemovePackage(uint session,string identity,int kind,nint cancel,ProgressCallback progress,nint data);
    [DllImport(Dll)] private static extern int DismDelete(nint data);
    internal static bool ValidIdentity(string? name) => name is { Length: >0 and <= 256 } &&
        name.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '~' or '-' or '_') &&
        name.Split('~') is [var family, var token, var arch, _, var version] &&
        family.Length != 0 && token.Length == 16 && token.All(Uri.IsHexDigit) && arch.Length != 0 && Version.TryParse(version,out _);

    internal static CbsManifest Manifest(string identity,Stream stream)
    {
        using var reader=XmlReader.Create(stream,new XmlReaderSettings { DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null, MaxCharactersInDocument=32_000_000 });
        var root=XDocument.Load(reader).Root ?? throw new InvalidDataException("Missing assembly");
        XNamespace ns="urn:schemas-microsoft-com:asm.v3";
        var a=root.Element(ns+"assemblyIdentity");
        var p=root.Element(ns+"package");
        string? Attr(XElement? e,string key)=>(string?)e?.Attribute(key);
        string? lang=Attr(a,"language");
        string constructed=string.Join("~",Attr(a,"name"),Attr(a,"publicKeyToken"),Attr(a,"processorArchitecture"),
            string.Equals(lang,"neutral",StringComparison.OrdinalIgnoreCase) ? "" : lang,Attr(a,"version"));
        var name=Attr(a,"name") ?? "";
        string family=name.Contains("ServicingStack",StringComparison.OrdinalIgnoreCase) ? "SSU" :
            name.Contains("DotNetRollup",StringComparison.OrdinalIgnoreCase) ? ".NET" :
            name.Contains("RollupFix",StringComparison.OrdinalIgnoreCase) ? "LCU" : "Update";
        string? kb=Attr(p,"identifier");
        if (kb is not { Length: >=3 } || !kb.StartsWith("KB",StringComparison.OrdinalIgnoreCase) || !kb[2..].All(char.IsAsciiDigit)) kb=null;
        var permanence=Attr(p,"permanence");
        var custom=p?.Elements(ns+"customInformation").Concat(root.Elements(ns+"customInformation")) ?? [];
        return new(kb,family,root.Name==ns+"assembly" && p!=null && Equal.Equals(constructed,identity),
            permanence != null && !Equal.Equals(permanence,"removable"),
            Equal.Equals(Attr(p,"visibility"),"hidden") || Equal.Equals(Attr(p,"integrate"),"hidden"),
            p?.Attributes().Any(attr=>CbsMetadata.Protection(attr.Name.LocalName,attr.Value))==true ||
            custom.Any(node=>node.Attributes().Any(attr=>CbsMetadata.Protection(attr.Name.LocalName,attr.Value)) ||
                node.Descendants().Any(prop=>CbsMetadata.Protection(Attr(prop,"name")??prop.Name.LocalName,Attr(prop,"value")??prop.Value)))) {
                DeclaredPermanent=permanence==null ? null : !Equal.Equals(permanence,"removable")
            };
    }

    private static CbsPackage Inspect(uint session,string name,int state,int release)
    {
        ReservedStorage.Check(DismGetPackageInfo(session,name,1,out var pointer));
        try {
            var info=Marshal.PtrToStructure<Info>(pointer);
            static string? Text(nint p)=>Marshal.PtrToStringUni(p);
            if(info.PropertyCount>8192 || info.PropertyCount>0 && info.Properties==0) throw new InvalidDataException("Invalid DISM property array.");
            var props=new List<CbsProperty>();
            for(int i=0;i<info.PropertyCount;i++) {
                var p=Marshal.PtrToStructure<Property>(info.Properties+checked(i*Marshal.SizeOf<Property>()));
                if(Text(p.Name) is {} key) props.Add(new(key,Text(p.Value),Text(p.Path)));
            }
            var native=new CbsNative(Text(info.Name)??"",info.State,info.Release,info.Applicable!=0,Text(info.Client),Text(info.Product),
                Text(info.Description),Text(info.Support),Text(info.InstalledName),info.Restart,[..props]);
            return CbsMetadata.Project(name,state,release,native,CbsMetadata.InspectFiles(name),CbsMetadata.RegistryFacts(name));
        } finally { DismDelete(pointer); }
    }

    internal static CbsPackage[] List(CancellationToken token,string? only=null) => ReservedStorage.WithSession(session => {
        ReservedStorage.Check(DismGetPackages(session,out var buffer,out var count));
        try {
            var rows=new List<CbsPackage>();
            for (int i=0;i<count;i++) {
                token.ThrowIfCancellationRequested();
                var row=Marshal.PtrToStructure<Entry>(buffer+checked(i*Marshal.SizeOf<Entry>()));
                var name=Marshal.PtrToStringUni(row.Name);
                if (!ValidIdentity(name) || only!=null && !Equal.Equals(name,only)) continue;
                string state=row.State>=0 && row.State<States.Length ? States[row.State] : "Unknown";
                if (only==null && row.Release is not (0 or 3 or 4 or 5 or 6 or 7)) continue;
                try {
                    rows.Add(Inspect(session,name!,row.State,row.Release));
                } catch (Exception e) when (e is IOException or UnauthorizedAccessException or COMException or XmlException or InvalidDataException) {
                    rows.Add(new(name!,state,row.Release,null,CbsMetadata.Family(name!),null,null,null,"unconfirmed",e.Message));
                }
            }
            return rows.ToArray();
        } finally { DismDelete(buffer); }
    });

    internal static Reply WithInventoryReadback(Reply servicing,Reply invalidation,Reply refresh)
    {
        bool partial=invalidation.ExitCode!=0 || refresh.ExitCode!=0;
        return servicing with {
            ExitCode=partial ? 5 : servicing.ExitCode,
            Code=partial && servicing.ExitCode==0 ? "servicing_inventory_partial" : servicing.Code,
            Data=new { servicing=servicing.Data,servicingResult=new { servicing.ExitCode,servicing.Code,servicing.Message },
                inventoryInvalidation=invalidation,wuaLocalRefresh=refresh }
        };
    }

    internal static bool SameCandidate(CbsPackage before,CbsPackage current)=>before.Eligibility=="candidate" && current.Eligibility=="candidate" &&
        Equal.Equals(before.Identity,current.Identity) && Equal.Equals(before.Kb,current.Kb) && before.ReleaseType==current.ReleaseType &&
        Equal.Equals(before.InstallClient,current.InstallClient) && before.Format==current.Format;
    internal static bool Restart(int hr) => hr is 3010 or unchecked((int)0x80070BC2);
    internal static Reply Execute(Request r,IProgress<UpdateProgress>? progress,CancellationToken token)
    {
        if (r.Action==ActionId.CbsList) return Reply.Ok(List(token),"CBS servicing packages");
        var name=r.Name!;
        var before=List(token,name).SingleOrDefault();
        if (before==null) return Reply.Unavailable("identity_missing","Exact CBS package is absent.");
        if (r.Action==ActionId.CbsShow) return Reply.Ok(before);
        if (before.Eligibility!="candidate") return new(4,"servicing_ineligible","CBS identity is protected, incomplete or in a different state.",before);
        if (r.DryRun) return Reply.Ok(new { provider="CBS/DISM", before, willRemove=name, restartPossible=true, finalDecision="servicing stack" },"Plan");
        if (!r.Confirmed) return new(2,"confirmation_required","Confirm this exact CBS package.",before);
        int hr=ReservedStorage.WithSession(session => {
            // A new provider observation under the mutation lease precedes the single remove call.
            token.ThrowIfCancellationRequested();
            var current=Inspect(session,name,4,before.ReleaseType);
            if (!SameCandidate(before,current)) throw new InvalidOperationException("CBS evidence changed after planning: "+current.Eligibility+" "+current.Problem);
            using var cancel=new EventWaitHandle(false,EventResetMode.ManualReset);
            using var registration=token.Register(()=>cancel.Set());
            ProgressCallback callback=(done,total,_) => {
                int percent=total==0 ? -1 : (int)Math.Min(100,100L*done/total);
                progress?.Report(new(1,percent,1,percent,name,"CBS removal"));
            };
            var code=DismRemovePackage(session,name,1,cancel.SafeWaitHandle.DangerousGetHandle(),callback,0);
            GC.KeepAlive(callback);
            return code;
        });
        bool reboot=Restart(hr);
        // A fresh session also honours DISMAPI_S_RELOAD_IMAGE_SESSION_REQUIRED; never reissue Remove.
        if (hr<0 && !reboot || hr>1 && !reboot) {
            var failure=Reply.Error(new COMException($"DismRemovePackage 0x{hr:X8}",hr));
            if (hr is unchecked((int)0x800704C7) or 1223) failure=new(130,"canceled","Servicing stack canceled the operation.");
            return failure with { Data=new { before,hResult=hr } };
        }
        try {
            var after=List(CancellationToken.None,name).SingleOrDefault();
            bool final=after==null || after.State is "Removed" or "NotPresent" or "Superseded";
            return new(final||reboot ? 0 : 5, reboot ? "restart_required" : final ? "ok" : "servicing_state_unconfirmed",
                reboot ? "Read CBS again after restart." : "CBS reread after removal.",
                new { before,after,hResult=hr,reopenedSession=true,finalStateConfirmed=final&&!reboot },reboot);
        } catch(Exception e) { return new(5,"servicing_readback_failed",e.Message,new { before,hResult=hr,readbackHResult=e.HResult },reboot); }
    }
}
