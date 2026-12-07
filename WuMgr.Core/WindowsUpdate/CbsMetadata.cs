using System.Text.RegularExpressions;
using System.Xml;
using Microsoft.Win32;

namespace WuMgr.Core.Management;

internal sealed record CbsNative(string Identity,int State,int Release,bool Applicable,string? Client,string? Product,
    string? Description,string? Support,string? InstalledName,int Restart,CbsProperty[] Properties);
public sealed record CbsProperty(string Name,string? Value,string? Path);
internal sealed record CbsFiles(string Format,CbsManifest? Manifest=null,string? Error=null);
internal sealed record CbsRegistration(int? CurrentState=null,int? Visibility=null,string? InstallName=null,string? Client=null,
    bool Protected=false,bool RebootPending=false,string? Error=null);

internal static partial class CbsMetadata
{
    private static readonly StringComparer Eq=StringComparer.OrdinalIgnoreCase;
    [GeneratedRegex(@"^(?:Fix for )?(KB[0-9]{4,10})$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant)]
    private static partial Regex DescriptionKb();
    [GeneratedRegex(@"^/(?:[a-z]{2}-[a-z]{2}/)?(?:help|kb)/([0-9]{4,10})/?$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant)]
    private static partial Regex SupportKb();
    internal static string Family(string identity)
    {
        string name=identity.Split('~')[0];
        if (name.Contains("ServicingStack",StringComparison.OrdinalIgnoreCase)) return "SSU";
        if (Eq.Equals(name,"Package_for_RollupFix")) return "LCU";
        return name.StartsWith("Package_for_DotNetRollup",StringComparison.OrdinalIgnoreCase) ? ".NET" : "Update";
    }
    private static bool IsSet(string? value)=>value!=null && !(Eq.Equals(value,"false") || value=="0" || Eq.Equals(value,"removable") || Eq.Equals(value,"no"));
    internal static bool Protection(string name,string? value) =>
        (Eq.Equals(name,"ExpressType") && (Eq.Equals(value,"Baseline") || Eq.Equals(value,"Checkpoint"))) ||
        ((Eq.Equals(name,"Baseline") || Eq.Equals(name,"IsBaseline") || Eq.Equals(name,"Checkpoint") || Eq.Equals(name,"IsCheckpoint") ||
          Eq.Equals(name,"Permanent") || Eq.Equals(name,"Permanence") || Eq.Equals(name,"Hidden") || Eq.Equals(name,"SelfServicingPackage")) && IsSet(value));
    internal static CbsRegistration RegistryFacts(string identity)
    {
        const string path=@"SOFTWARE\Microsoft\Windows\CurrentVersion\Component Based Servicing";
        try {
            using var root=Registry.LocalMachine.OpenSubKey(path,false);
            using var key=root?.OpenSubKey(@"Packages\"+identity,false);
            if (key==null) return new(Error:"Exact CBS registration unavailable.");
            using var pending=root!.OpenSubKey("RebootPending",false);
            string? Text(string name)=>key.GetValue(name,null,RegistryValueOptions.DoNotExpandEnvironmentNames)?.ToString();
            var protect=key.GetValueNames().Any(name=>Protection(name,Text(name)));
            return new(key.GetValue("CurrentState") as int?,key.GetValue("Visibility") as int?,Text("InstallName"),Text("InstallClient"),
                protect,pending!=null);
        } catch(Exception e) when(e is UnauthorizedAccessException or IOException or System.Security.SecurityException) { return new(Error:e.Message); }
    }
    internal static CbsFiles InspectFiles(string identity)
    {
        string servicing=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"servicing");
        try {
            try {
                using var file=File.OpenRead(Path.Combine(servicing,"Packages",identity+".mum"));
                return new("MUM",CbsPackages.Manifest(identity,file));
            } catch(FileNotFoundException) {} catch(DirectoryNotFoundException) {}
            foreach(var extension in new[]{".mumx.esd",".mumx"}) {
                try {
                    using var container=File.OpenRead(Path.Combine(servicing,"MumX",identity+extension));
                    return container.Length>0 ? new(extension==".mumx" ? "MumX" : "MumX/ESD") : new("invalid",Error:"Empty MumX container.");
                } catch(FileNotFoundException) {} catch(DirectoryNotFoundException) {}
            }
            return new("missing",Error:"Exact MUM and MumX containers absent.");
        } catch(Exception e) when(e is IOException or UnauthorizedAccessException or InvalidDataException or XmlException) { return new("unreadable",Error:e.Message); }
    }

    internal static CbsPackage Project(string identity,int state,int release,CbsNative n,CbsFiles files,CbsRegistration registry)
    {
        var family=Family(identity);
        var m=files.Manifest;
        var kbEvidence=new Dictionary<string,string>();
        if (m?.Kb is {} mk) kbEvidence["MUM"]=mk;
        if (DescriptionKb().Match(n.Description??"") is { Success:true } desc) kbEvidence["DISM.Description"]=desc.Groups[1].Value.ToUpperInvariant();
        if (Uri.TryCreate(n.Support,UriKind.Absolute,out var u) && u.Scheme is "https" or "http" && Eq.Equals(u.Host,"support.microsoft.com") &&
            SupportKb().Match(u.AbsolutePath) is { Success:true } link) kbEvidence["DISM.SupportInformation"]="KB"+link.Groups[1].Value;
        var kbs=kbEvidence.Values.Distinct(Eq).ToArray();
        var row=new CbsPackage(identity,CbsPackages.State(state),release,kbs.Length==1 ? kbs[0] : null,family,n.Client,n.Applicable,n.Restart,"unconfirmed") {
            Format=files.Format,ProductName=n.Product,Description=n.Description,SupportInformation=n.Support,Properties=n.Properties,
            KbSources=kbEvidence,Visibility=registry.Visibility,RegisteredState=registry.CurrentState,ManifestPermanent=m?.DeclaredPermanent,
            SystemRebootPending=registry.Error==null ? registry.RebootPending : null,RegistrationIssue=registry.Error
        };
        CbsPackage Result(string eligibility,string reason)=>row with { Eligibility=eligibility,Problem=reason };
        if (!Eq.Equals(identity,n.Identity) || n.State!=state || n.Release!=release || m is { ParentMatches:false } || kbs.Length>1)
            return Result("metadata_conflict","Identity, KB or state differs between observations.");
        if (family=="SSU" || m?.Family=="SSU" || m is { Permanent:true } or { Hidden:true } or { Baseline:true } || registry.Protected ||
            registry.Visibility is int visibility && visibility!=1 || n.Properties.Any(p=>Protection(p.Name,p.Value)))
            return Result("protected_or_component","Evidence of a servicing stack, baseline, checkpoint, hidden or protected package.");
        if (state!=4 || registry.RebootPending) return Result("not_installed_or_pending","Package is not installed or servicing has a pending restart.");
        if (files.Error!=null) return Result("unconfirmed",files.Error);
        if (release is not (0 or 3 or 4 or 5 or 6 or 7) || !n.Applicable || row.Kb==null || n.Client?.StartsWith("UpdateAgent",StringComparison.OrdinalIgnoreCase)!=true)
            return Result("unconfirmed","Unsupported release, applicability, KB or install client.");
        if (m!=null) return row with { Eligibility="candidate" };
        var parts=identity.Split('~');
        if (family!="LCU" || files.Format is not ("MumX" or "MumX/ESD") || !Eq.Equals(parts[1],"31bf3856ad364e35") ||
            !Eq.Equals(parts[2],"amd64") || parts[3]!="" || !Eq.Equals(n.Product,parts[0]) || !Eq.Equals(n.Client,"UpdateAgentLCU") ||
            !Eq.Equals(n.InstalledName,identity+".mum") || !n.Properties.Any(p=>Eq.Equals(p.Name,"PackageFormat") && Eq.Equals(p.Value,"PSFX")))
            return Result("unconfirmed","Exact Windows LCU parent, DISM install identity and PSFX evidence required for MumX.");
        if (registry.Error!=null || registry.Visibility!=1 || registry.CurrentState!=0x70 || !Eq.Equals(registry.InstallName,n.InstalledName) || !Eq.Equals(registry.Client,n.Client))
            return Result("unconfirmed","Visible installed CBS registration must agree with the native LCU identity and client.");
        return row with { Eligibility="candidate",Problem="CBS decides removability. Container present, internal permanence unobserved." };
    }
}