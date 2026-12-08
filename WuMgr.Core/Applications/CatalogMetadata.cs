using System.Globalization;
using System.Text.Json;
using System.Xml;
using System.Xml.Linq;

namespace WuMgr.Core.Applications;

internal sealed record CatalogFile(Guid Root, Guid Category, PackageIdentityInfo Identity,string Format, string? Hash,
    long? Bytes,string? PackedVersion,PackageIdentityInfo[] Members)
{
    public string? ApplicabilityBlob { get; init; }
}
internal sealed record DisplayProduct(string ProductId,string? Title,string? Publisher,string? Notes,string? Publication,CatalogFile[] Files);
internal sealed record Fe3File(RevisionId Revision,string NumericId,PackageIdentityInfo Identity,long? Bytes,string? Sha256,bool Framework,bool Main)
{
    public string? ApplicabilityBlob { get; init; }
    public bool ApplicabilityConflict { get; init; }
}
internal sealed record MetadataObservation<T>(string Source,string Market,string Locale,DateTimeOffset ObservedAt,T Data)
{
    public string? Selector { get; init; }
}

internal sealed record Fe3Batch(Fe3File[] Files,int NewUpdates,int ExtendedUpdates,int FileElements,int Identifiers,int SecuredFragments,int AmbiguousIds);
internal static class CatalogMetadata
{
    internal static PackageIdentityInfo? Full(string? value) =>
        value!=null && ApplicationCatalog.FullNameIn(value) is {} identity && ApplicationCatalog.Equal(identity.FullName,value) ? identity : null;
    private static JsonElement Field(this JsonElement e,string n) => e.ValueKind==JsonValueKind.Object && e.TryGetProperty(n,out var v) ? v : default;
    private static IEnumerable<JsonElement> Items(this JsonElement e) => e.ValueKind==JsonValueKind.Array ? e.EnumerateArray() : [];
    private static string? Str(this JsonElement e,string n) => e.Field(n) is { ValueKind: JsonValueKind.String } v ? v.GetString() : null;
    private static JsonElement Nested(JsonElement json)
    {
        if (json.ValueKind!=JsonValueKind.String) return json;
        using var doc=JsonDocument.Parse(json.GetString()!);
        return doc.RootElement.Clone();
    }
    internal static string? Hash(string? base64)
    {
        if (string.IsNullOrEmpty(base64)) return null;
        Span<byte> bytes=stackalloc byte[32];
        return Convert.TryFromBase64String(base64,bytes,out int count) && count==32 ? Convert.ToHexStringLower(bytes) : null;
    }
    internal static DisplayProduct Display(string json,string product)
    {
        using var doc=JsonDocument.Parse(json);
        var p=doc.RootElement.Field("Product");
        if (!ApplicationCatalog.Equal(p.Str("ProductId"),product)) throw new InvalidDataException("DisplayCatalog product mismatch.");
        var info=p.Field("LocalizedProperties").Items().FirstOrDefault();
        var files=new List<CatalogFile>();
        string? notes=null;
        foreach(var skuEntry in p.Field("DisplaySkuAvailabilities").Items())
        {
            var sku=skuEntry.Field("Sku");
            if (sku.Str("SkuId")==p.Str("PreferredSkuId"))
                notes=sku.Field("LocalizedProperties").Items().FirstOrDefault().Str("ReleaseNotes");
            foreach(var pkg in sku.Field("Properties").Field("Packages").Items())
            {
                var fulfillment=Nested(pkg.Field("FulfillmentData"));
                if (Full(pkg.Str("PackageFullName")) is not {} id ||
                    !ApplicationCatalog.Equal(fulfillment.Str("ProductId"),product) ||
                    !ApplicationCatalog.Equal(fulfillment.Str("PackageFamilyName"),id.Family) ||
                    !ApplicationCatalog.Equal(pkg.Str("PackageFamilyName"),id.Family) ||
                    !Guid.TryParse(fulfillment.Str("WuBundleId"),out var root) ||
                    !Guid.TryParse(fulfillment.Str("WuCategoryId"),out var category)) continue;
                var applicability=Nested(pkg.Field("PlatformDependencyXmlBlob"));
                var members=applicability.Field("content.bundledPackages").Items()
                    .Where(x=>x.ValueKind==JsonValueKind.String).Select(x=>Full(x.GetString())).OfType<PackageIdentityInfo>().ToArray();
                string? hash=ApplicationCatalog.Equal(pkg.Str("HashAlgorithm"),"SHA256") ? Hash(pkg.Str("Hash")) : null;
                files.Add(new(root,category,id,pkg.Str("PackageFormat")??"",hash,
                    long.TryParse(pkg.Field("MaxDownloadSizeInBytes").ToString(),NumberStyles.None,CultureInfo.InvariantCulture,out var size) ? size : null,
                    pkg.Field("Version").ToString(),members) {
                    ApplicabilityBlob=applicability.ValueKind==JsonValueKind.Object ? applicability.GetRawText() : null
                });
            }
        }
        // Structural duplicates from trial/full SKUs collapse; disagreements are kept for conflict detection.
        return new(product,info.Str("ProductTitle"),info.Str("PublisherName"),notes,p.Field("ValidationData").Str("RevisionId"),
            files.DistinctBy(f=>JsonSerializer.Serialize(f)).ToArray());
    }
    internal static XDocument Xml(string text)
    {
        using var input=new StringReader(text);
        using var reader=XmlReader.Create(input,new XmlReaderSettings { DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=16*1024*1024 });
        return XDocument.Load(reader);
    }
    internal static IEnumerable<XElement> Named(XContainer x,string n)=>x.Descendants().Where(e=>e.Name.LocalName==n);
    private static string? Child(XElement x,string n)=>x.Elements().FirstOrDefault(e=>e.Name.LocalName==n)?.Value;
    internal static Fe3File[] Sync(string text) => ParseBatch(text).Files;
    internal static Fe3Batch ParseBatch(string text)
    {
        var soap=Xml(text);
        if (!Named(soap,"SyncUpdatesResult").Any() || Named(soap,"Fault").Any()) throw new InvalidDataException("Invalid FE3 SyncUpdates result.");
        var ids=new Dictionary<string,HashSet<RevisionId>>();
        var applicability=new Dictionary<string,List<(string? Moniker,string Blob)>>();
        int newCount=0,extended=0,elements=0,identifiers=0,secured=0;
        foreach(var info in Named(soap,"NewUpdates").SelectMany(n=>Named(n,"UpdateInfo")))
        {
            newCount++;
            if (Child(info,"ID") is not {} key || Child(info,"Xml") is not {} fragment) continue;
            var identityFragment=Xml("<r>"+fragment+"</r>");
            secured+=Named(identityFragment,"SecuredFragment").Count();
            foreach(var identity in identityFragment.Root!.Elements().Where(e=>e.Name.LocalName=="UpdateIdentity"))
            {
                if (!Guid.TryParse((string?)identity.Attribute("UpdateID"),out var guid) || guid==Guid.Empty ||
                    !int.TryParse((string?)identity.Attribute("RevisionNumber"),NumberStyles.None,CultureInfo.InvariantCulture,out var rev)) continue;
                if (!ids.TryGetValue(key,out var bucket)) ids[key]=bucket=[];
                bucket.Add(new(guid,rev));
                foreach(var metadata in Named(identityFragment,"AppxMetadata"))
                foreach(var blob in metadata.Elements().Where(e=>e.Name.LocalName=="ApplicabilityBlob")) {
                    if (!applicability.TryGetValue(key,out var values)) applicability[key]=values=[];
                    values.Add(((string?)metadata.Attribute("PackageMoniker"),blob.Value.Trim()));
                }
            }
        }
        var files=new List<Fe3File>();
        foreach(var update in Named(soap,"ExtendedUpdateInfo").SelectMany(n=>Named(n,"Update")))
        {
            extended++;
            if (Child(update,"Xml") is not {} textFragment) continue;
            var fragment=Xml("<r>"+textFragment+"</r>");
            var entries=Named(fragment,"File").ToArray();
            elements+=entries.Length;
            identifiers+=entries.Count(f=>f.Attribute("InstallerSpecificIdentifier")!=null);
            secured+=Named(fragment,"SecuredFragment").Count();
            if (Child(update,"ID") is not {} key || !ids.TryGetValue(key,out var bucket) || bucket.Count!=1) continue;
            bool Flag(string node,string property)=>Named(fragment,node).Any(e=>ApplicationCatalog.Equal((string?)e.Attribute(property),"true"));
            foreach(var file in entries)
            {
                if (Full((string?)file.Attribute("InstallerSpecificIdentifier")) is not {} package) continue;
                var sha=Named(file,"AdditionalDigest").FirstOrDefault(e=>ApplicationCatalog.Equal((string?)e.Attribute("Algorithm"),"SHA256"));
                var blobs=applicability.TryGetValue(key,out var candidates) ?
                    candidates.Where(c=>ApplicationCatalog.Equal(c.Moniker,package.FullName)).Select(c=>c.Blob).Distinct().ToArray() : [];
                bool contradictory=candidates!=null && candidates.Any(c=>!ApplicationCatalog.Equal(c.Moniker,package.FullName));
                bool conflict=contradictory || blobs.Skip(1).Any(b=>!BundleApplicability.Equivalent(blobs[0],b,package));
                files.Add(new(bucket.Single(),key,package,long.TryParse((string?)file.Attribute("Size"),NumberStyles.None,CultureInfo.InvariantCulture,out var size) ? size : null,
                    Hash(sha?.Value),Flag("ExtendedProperties","IsAppxFramework"),Flag("AppxPackageInstallData","MainPackage")) {
                    ApplicabilityBlob=conflict ? null : blobs.FirstOrDefault(), ApplicabilityConflict=conflict
                });
            }
        }
        return new(files.Distinct().ToArray(),newCount,extended,elements,identifiers,secured,ids.Values.Count(v=>v.Count>1));
    }
}
