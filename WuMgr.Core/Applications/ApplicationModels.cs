using System.Globalization;
using System.Text.RegularExpressions;

namespace WuMgr.Core.Applications;

public readonly record struct RevisionId(Guid UpdateId, int Revision);
public sealed record PackageIdentityInfo(string Name, string Family, string FullName, string Version,
    string Architecture, string ResourceId, string PublisherId);
public sealed record RegisteredPackage(PackageIdentityInfo Identity, string Publisher, string Kind,
    PackageIdentityInfo[] Dependencies)
{
    public bool? IsStub { get; init; }
    public string? StubPreference { get; init; }
}
public sealed record AppIssue(string Component, string Message, int? HResult = null, RevisionId? Update = null);
public sealed record PackageInventory(string Sid, DateTimeOffset ObservedAt, RegisteredPackage[] Packages, AppIssue[] Issues);
public sealed record AppCategory(Guid Id, string Name, string Type);
public sealed record ContentResource(string Host, string Resource, string Kind, string Evidence, DateTimeOffset? Expires, bool? Delta)
{
    public string? PathFingerprint { get; init; }
}
public sealed record OfferMetadata(string Title, string? Deployment, bool? Installed, bool? Downloaded, bool? Hidden,
    AppCategory[] Categories, ContentResource[] Contents)
{
    public string? Description { get; init; }
    public decimal? MinDownloadSize { get; init; }
    public decimal? MaxDownloadSize { get; init; }
}
public sealed record CatalogNode(RevisionId Id, OfferMetadata Metadata);
public sealed record BundleEdge(RevisionId Parent, RevisionId Child);
public sealed record DcatGraph(string Sid, DateTimeOffset ObservedAt, DcatPlan Plan, RevisionId[] Roots,
    CatalogNode[] Nodes, BundleEdge[] Edges, AppIssue[] Issues);
public sealed record DcatOptions(Guid[] Categories, Guid? UpdateId = null, int? Revision = null,
    string? Pfn = null, string? ProductId = null)
{
    public static DcatOptions All => new([]);
    public bool HasSelector => Categories.Length > 0 || UpdateId != null || Pfn != null || ProductId != null;
}
public sealed record DcatPlan(string Service, string Scope, bool Online, bool IncludeSuperseded, string Criteria,
    DcatOptions Selector);
public sealed class UnknownProductException(string id) : Exception($"No verified Product ID mapping for {id}.");

internal static partial class ApplicationCatalog
{
    internal const string Service = "855e8a7c-ecb4-4ca3-b045-1dfa50104289";
    internal const string Scope = "CurrentUserOnly";
    internal const string Family = "Microsoft.GamingServices_8wekyb3d8bbwe";
    internal const string Product = "9MWPM2CQNLHN";
    internal const string R1Version = "39.119.20001.0";
    internal static readonly Guid Category = new("f2ea4abe-4e1e-48ff-9022-a8a758303181");
    internal static readonly RevisionId Install = new(new("2d428cd9-07b5-427c-9d5b-1afc7f932fa5"), 1);
    internal static readonly RevisionId Bundle = new(new("8a3c3a46-6e3f-43a3-b383-9e1aee056faf"), 1);
    internal static readonly RevisionId Content = new(new("cff62ecb-d462-49e8-b855-731da2cd6b0b"), 1);
    internal static readonly string[] R1Dependencies =
        ["Microsoft.NET.Native.Framework.2.2", "Microsoft.NET.Native.Runtime.2.2", "Microsoft.VCLibs.140.00"];
    internal static string? ReferenceRole(RevisionId id) =>
        id == Install ? "Install" : id == Bundle ? "Bundle" : id == Content ? "Content" : null;
    internal static bool Equal(string? a, string? b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    internal static string? ProductFor(string? family) => Equal(family, Family) ? Product : null;

    [GeneratedRegex(@"^[A-Za-z0-9.-]{3,50}_[a-z0-9]{13}$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex FamilyPattern();

    internal static string? FamilyInTitle(string title) =>
        FamilyPattern().IsMatch(title.Trim()) ? title.Trim() : null;

    internal static DcatPlan Plan(DcatOptions options, bool local, bool superseded, bool excludeSuperseded = false)
    {
        var categories = options.Categories.Distinct().Order().ToArray();
        int selectors = (categories.Length == 0 ? 0 : 1) + (options.UpdateId.HasValue ? 1 : 0) +
            (options.Pfn == null ? 0 : 1) + (options.ProductId == null ? 0 : 1);
        if (selectors > 1 || categories.Contains(Guid.Empty) || categories.Length > 32 || options.UpdateId == Guid.Empty ||
            options.Revision < 0 || options.Revision != null && options.UpdateId == null)
            throw new ArgumentException("Choose one selector: up to 32 category GUIDs, an update GUID with optional revision, a PFN, or a known Product ID.");
        if (options.Pfn != null && !FamilyPattern().IsMatch(options.Pfn))
            throw new ArgumentException("Expected a package family name including the publisher ID.");
        if (options.ProductId is {} product && (product.Length != 12 || !product.All(char.IsAsciiLetterOrDigit)))
            throw new UnknownProductException(product);
        if (Equal(options.ProductId, Product) || Equal(options.Pfn, Family)) categories = [Category];
        string criteria = categories.Length != 0
            ? string.Join(" or ", categories.Select(c => $"CategoryIDs contains '{c:D}'"))
            : options.UpdateId is Guid id ? $"UpdateID='{id:D}'" :
            "(IsInstalled=0 and DeploymentAction=*) or (IsInstalled=1 and DeploymentAction=*)";
        if (options.Revision is int revision) criteria += " and RevisionNumber=" + revision.ToString(CultureInfo.InvariantCulture);
        return new(Service, Scope, !local, !excludeSuperseded && (superseded || options.HasSelector), criteria,
            options with { Categories = options.Categories.Distinct().Order().ToArray() });
    }

    // A Windows package full name carries a name, four-part version, architecture, resource and publisher ID.
    [GeneratedRegex(@"(?<![A-Za-z0-9._-])(?<name>[A-Za-z0-9.-]{3,50})_(?<version>\d{1,5}(?:\.\d{1,5}){3})_(?<arch>x86|x64|arm|arm64|neutral|x86a64)_(?<resource>[A-Za-z0-9.~-]{0,30})_(?<publisher>[a-z0-9]{13})(?![A-Za-z0-9_-])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex FullNamePattern();
    internal static PackageIdentityInfo? FullNameIn(string title)
    {
        var matches = FullNamePattern().Matches(title);
        if (matches.Count != 1) return null;
        var m = matches[0];
        string Field(string key) => m.Groups[key].Value;
        string version = Field("version");
        if (!version.Split('.').All(v => ushort.TryParse(v, NumberStyles.None, CultureInfo.InvariantCulture, out _))) return null;
        return new(Field("name"), Field("name") + "_" + Field("publisher"), m.Value, version,
            Field("arch").ToLowerInvariant(), Field("resource"), Field("publisher"));
    }

    internal static ContentResource? DescribeUrl(RevisionId owner, string raw, bool? delta)
    {
        if (!Uri.TryCreate(raw, UriKind.Absolute, out var url) || url.Scheme is not ("http" or "https")) return null;
        string resource = url.AbsolutePath.Split('/').LastOrDefault() ?? "";
        string kind = "Unknown", evidence = "WUA download metadata";
        if (owner == Content && url.IdnHost.EndsWith(".delivery.mp.microsoft.com", StringComparison.OrdinalIgnoreCase))
        {
            if (Equal(resource,"b2b26bce-e375-489a-81dd-76bfd58c0357")) { kind = "AppxBundle"; evidence = "R1 verified archive"; }
            if (Equal(resource,"98a10cef-19fe-4791-b9d0-55a7b3937903")) { kind = "WUBlockMap"; evidence = "R1 verified external block map"; }
        }
        if (kind == "Unknown")
        {
            string name = Uri.UnescapeDataString(resource);
            string extension = Path.GetExtension(name).ToLowerInvariant();
            kind = delta == true ? "Delta" : extension switch
            {
                ".appx" or ".msix" => "PackageCandidate",
                ".appxbundle" or ".msixbundle" => "BundleCandidate",
                ".phf" or ".pieceshash" => "PiecesHash",
                ".psf" or ".delta" => "Delta",
                ".blockmap" => "BlockMapCandidate",
                _ when name.EndsWith(".blockmap.xml",StringComparison.OrdinalIgnoreCase) || Equal(name,"BlockMap.xml") => "BlockMapCandidate",
                _ when Equal(name,"AppxBlockMap.xml") => "InternalBlockMap",
                _ => "Unknown"
            };
            if (kind != "Unknown") evidence = delta == true ? "WUA delta flag" : "Resource name; bytes not inspected";
        }
        DateTimeOffset? expiry = null;
        foreach (var q in url.Query.TrimStart('?').Split('&'))
        {
            var kv = q.Split('=',2);
            if (kv.Length == 2 && Equal(kv[0],"P1") && long.TryParse(kv[1], NumberStyles.None, CultureInfo.InvariantCulture, out var t)
                && t <= 253402300799) { expiry = DateTimeOffset.FromUnixTimeSeconds(t); break; }
        }
        return new(url.IdnHost, resource, kind, evidence, expiry, delta) {
            PathFingerprint = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(url.AbsolutePath)))
        };
    }
}
