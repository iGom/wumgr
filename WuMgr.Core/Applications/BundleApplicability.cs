using System.Globalization;
using System.Text.Json;

namespace WuMgr.Core.Applications;

internal sealed record PlatformRequirement(string Family,Version Minimum,Version? MaximumTested);
internal sealed record BundleMember(PackageIdentityInfo Package,bool? Stub,PlatformRequirement[] Targets);
internal sealed record MainChoice(PackageIdentityInfo? Package,string Reason,bool Conflict=false);

internal sealed record BundleApplicability(string? PackageId,string? ProductGuid,BundleMember[] Members,PlatformRequirement[] Platforms)
{
    private static readonly StringComparer Ids=StringComparer.OrdinalIgnoreCase;

    internal static Version? Packed(JsonElement value)
    {
        if (value.ValueKind is not (JsonValueKind.String or JsonValueKind.Number) ||
            !ulong.TryParse(value.ToString(),NumberStyles.None,CultureInfo.InvariantCulture,out var bits)) return null;
        return new((ushort)(bits>>48),(ushort)(bits>>32),(ushort)(bits>>16),(ushort)bits);
    }

    private static PlatformRequirement[] Targets(JsonElement parent,string key,bool numeric)
    {
        if (!parent.TryGetProperty(key,out var list)) return [];
        var result=new List<PlatformRequirement>();
        foreach(var target in list.EnumerateArray()) {
            string kind=target.GetProperty(numeric ? "platform.target" : "name").ToString();
            if (numeric) kind=kind switch { "0"=>"Windows.Universal","3"=>"Windows.Desktop",_=>"platform."+kind };
            var min=Packed(target.GetProperty(numeric ? "platform.minVersion" : "vmin")) ?? throw new FormatException("Invalid minimum version.");
            Version? max=null;
            if (target.TryGetProperty(numeric ? "platform.maxVersionTested" : "vmax",out var raw))
                max=Packed(raw) ?? throw new FormatException("Invalid maximum tested version.");
            result.Add(new(kind,min,max));
        }
        if(result.Count==0) throw new FormatException("Empty platform restrictions.");
        return result.Distinct().OrderBy(t=>t.Family,StringComparer.OrdinalIgnoreCase).ThenBy(t=>t.Minimum).ThenBy(t=>t.MaximumTested).ToArray();
    }

    internal static BundleApplicability? Parse(string? json,PackageIdentityInfo file)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try {
            using var doc=JsonDocument.Parse(json);
            var root=doc.RootElement;
            string? id=root.TryGetProperty("content.packageId",out var rawId) ? rawId.GetString() : null;
            if (id!=null && !Ids.Equals(id,file.FullName)) return null;
            var members=new Dictionary<string,BundleMember>(Ids);
            if (root.TryGetProperty("content.bundledPackages",out var parts)) {
                foreach(var part in parts.EnumerateArray()) {
                    var p=CatalogMetadata.Full(part.GetString());
                    if (p==null || !Ids.Equals(p.Family,file.Family)) return null;
                    members.TryAdd(p.FullName,new(p,null,[]));
                }
            } else if (file.ResourceId!="~") members.Add(file.FullName,new(file,null,[]));
            if (members.Count==0) return null;
            if (root.TryGetProperty("pkgs",out var variants)) {
                var listed=new HashSet<string>(Ids);
                foreach(var variant in variants.EnumerateArray()) {
                    string name=variant.GetProperty("pfun").GetString()!;
                    if (!members.TryGetValue(name,out var member) || !listed.Add(name)) return null;
                    bool stub=variant.TryGetProperty("stub",out var mark) && mark.GetBoolean();
                    members[name]=member with { Stub=stub,Targets=Targets(variant,"tdfs",false) };
                }
            }
            return new(id,root.TryGetProperty("content.productId",out var product) ? product.GetString() : null,
                members.Values.OrderBy(m=>m.Package.FullName,Ids).ToArray(),Targets(root,"content.targetPlatforms",true));
        }
        catch(Exception e) when(e is JsonException or FormatException or KeyNotFoundException or InvalidOperationException or ArgumentException) { return null; }
    }

    internal bool Agrees(BundleApplicability other) =>
        (PackageId==null || other.PackageId==null || Ids.Equals(PackageId,other.PackageId)) &&
        (ProductGuid==null || other.ProductGuid==null || Ids.Equals(ProductGuid,other.ProductGuid)) &&
        Platforms.SequenceEqual(other.Platforms) && Members.Length==other.Members.Length &&
        Members.Zip(other.Members).All(p=>Ids.Equals(p.First.Package.FullName,p.Second.Package.FullName) &&
            p.First.Stub==p.Second.Stub && p.First.Targets.SequenceEqual(p.Second.Targets));

    internal static bool Equivalent(string a,string b,PackageIdentityInfo file) => a==b ||
        Parse(a,file) is {} left && Parse(b,file) is {} right && left.Agrees(right);

    private static bool? Applies(PlatformRequirement[] rules,Version? os)
    {
        if(rules.Length==0) return true;
        var desktop=rules.Where(r=>Ids.Equals(r.Family,"Windows.Desktop") || Ids.Equals(r.Family,"Windows.Universal")).ToArray();
        return desktop.Length==0 ? false : os==null ? null : desktop.Any(r=>r.Minimum<=os);
    }

    internal MainChoice Select(RegisteredPackage installed,Version? os)
    {
        if(Applies(Platforms,os)!=true) return new(null,"platform_unavailable_or_inapplicable");
        var variants=Members.Where(m=>Ids.Equals(m.Package.Family,installed.Identity.Family) && RegistrationIndex.SameTarget(installed.Identity,m.Package)).ToArray();
        if(variants.Length==0) return new(null,"no_matching_architecture_or_resource");
        if(variants.Any(v=>Applies(v.Targets,os)==null)) return new(null,"platform_version_unavailable");
        var applicable=variants.Where(v=>Applies(v.Targets,os)==true).ToArray();
        if(applicable.Length==0) return new(null,"no_applicable_member");
        if (applicable.Length==1 && (applicable[0].Stub==null || variants.Length==1 && !Members.Any(m=>m.Stub==true))) return new(applicable[0].Package,"unique_applicable_member");
        bool? stub=installed.StubPreference switch { "Stub"=>true,"Full"=>false,_=>null };
        if(stub==null || applicable.Any(v=>v.Stub==null)) return new(null,"variant_preference_or_evidence_unknown");
        var selected=applicable.Where(v=>v.Stub==stub).ToArray();
        return selected.Length switch { 1=>new(selected[0].Package,stub.Value ? "native_preference_stub" : "native_preference_full"),
            0=>new(null,"preferred_variant_inapplicable"),_=>new(null,"ambiguous_preferred_variant",true) };
    }
}
