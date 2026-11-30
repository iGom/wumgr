using WuMgr.Core.Management;

namespace WuMgr.Core.Applications;

public sealed record AppOffer(string Id, RevisionId Revision, string Role, string RoleEvidence, string? PackageKind,
    string? Family, string? ProductId, string? AvailableVersion, string? CurrentVersion, string? IdentityEvidence,
    PackageIdentityInfo? PackageIdentity, OfferMetadata Metadata);
public sealed record AppRelation(string Parent, string Child, string Relation, string Evidence);
public sealed record CatalogReport(string Sid, DateTimeOffset ObservedAt, DcatPlan Plan, string[] Roots,
    AppOffer[] Nodes, AppRelation[] Edges, AppIssue[] Issues);
public sealed record ApplicationObservation(string Provider, string Sid, string Scope, DateTimeOffset ObservedAt,
    bool FromSnapshot, int Count, AppIssue[] Issues, DcatPlan? Search = null,
    DateTimeOffset? PackageObservedAt = null, DateTimeOffset? CatalogObservedAt = null);

internal sealed class ApplicationView
{
    private readonly Dictionary<string, RegisteredPackage[]> packagesByFamily;
    private readonly string sid;
    internal CatalogReport? Catalog { get; }
    private readonly Dictionary<string, AppOffer[]> offersByFamily;

    internal ApplicationView(string sid, PackageInventory? packages, DcatGraph? graph)
    {
        this.sid = sid;
        if (packages != null && packages.Sid != sid || graph != null &&
            (graph.Sid != sid || graph.Plan.Service != ApplicationCatalog.Service || graph.Plan.Scope != ApplicationCatalog.Scope))
            throw new InvalidDataException("Application data belongs to a different subject, service or scope.");
        packagesByFamily = (packages?.Packages ?? []).GroupBy(p => p.Identity.Family, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.ToArray(), StringComparer.OrdinalIgnoreCase);
        Catalog = graph == null ? null : Project(graph);
        offersByFamily = (Catalog?.Nodes ?? []).Where(o => o.Family != null).GroupBy(o => o.Family!, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.ToArray(), StringComparer.OrdinalIgnoreCase);
    }

    private string Key(RevisionId id) => OfferKey.Format(new(ApplicationCatalog.Service, id.UpdateId, id.Revision, sid, ApplicationCatalog.Scope));
    private RegisteredPackage[] FamilyPackages(string? family) =>
        family != null && packagesByFamily.TryGetValue(family, out var items) ? items : [];
    private static string? Only(IEnumerable<string> values)
    {
        var options = values.Distinct(StringComparer.OrdinalIgnoreCase).Take(2).ToArray();
        return options.Length == 1 ? options[0] : null;
    }
    private static bool SameTarget(PackageIdentityInfo local, PackageIdentityInfo offer) =>
        ApplicationCatalog.Equal(local.Architecture, offer.Architecture) && ApplicationCatalog.Equal(local.ResourceId, offer.ResourceId);

    private static bool R1Target(RegisteredPackage p) => p.Kind == "Main" && p.Identity.Architecture is "x64" or "arm64" ||
        p.Kind == "Bundle" && p.Identity.Architecture == "neutral";

    private CatalogReport Project(DcatGraph graph)
    {
        var children = graph.Edges.ToLookup(e => e.Parent, e => e.Child);
        var parents = graph.Edges.ToLookup(e => e.Child, e => e.Parent);
        var nodes = new Dictionary<RevisionId, AppOffer>();
        foreach (var node in graph.Nodes)
        {
            var m = node.Metadata;
            var full = ApplicationCatalog.FullNameIn(m.Title);
            string? family = full?.Family, version = full?.Version, evidence = full == null ? null : "Package full name in WUA title";
            string? role = ApplicationCatalog.ReferenceRole(node.Id);
            string roleEvidence = role == null ? "Insufficient role metadata" : "R1 exact DCAT UpdateID and revision";
            if (family == null && role != null)
            {
                family = ApplicationCatalog.Family;
                version = ApplicationCatalog.R1Version;
                evidence = "R1 verified package and revision";
            }
            if (family == null && ApplicationCatalog.FamilyInTitle(m.Title) is {} exactFamily)
            { family = exactFamily; evidence = "Exact package family name in WUA title"; }
            if (family == null && m.Categories.Any(c => c.Id == ApplicationCatalog.Category) &&
                ApplicationCatalog.Equal(m.Title, "Microsoft.GamingServices"))
            { family = ApplicationCatalog.Family; evidence = "R1 application category and matching package name"; }
            bool r1Framework = parents[node.Id].Contains(ApplicationCatalog.Bundle) && KnownFramework(m.Title, full) != null;
            if (family == null && r1Framework)
            {
                var name = KnownFramework(m.Title, full);
                family = Only(packagesByFamily.Values.SelectMany(group => group)
                    .Where(p => p.Kind == "Framework" && ApplicationCatalog.Equal(p.Identity.Name, name)).Select(p => p.Identity.Family));
                if (family != null) evidence = "R1 dependency matched to one registered framework family";
            }
            var candidates = FamilyPackages(family);
            var matching = full != null ? candidates.Where(p => SameTarget(p.Identity, full)).ToArray() :
                role != null ? candidates.Where(R1Target).ToArray() : candidates;
            string? current = Only(matching.Select(p => p.Identity.Version));
            string? kind = Only(matching.Select(p => p.Kind));
            if (r1Framework)
                kind = "Framework";
            if (role == null && full != null && !children[node.Id].Any() && m.Contents.Any(c => c.Kind != "WUBlockMap"))
            { role = "Content"; roleEvidence = "Package full name, leaf and WUA download content"; }
            nodes[node.Id] = new(Key(node.Id), node.Id, role ?? "Unknown", roleEvidence, kind, family,
                ApplicationCatalog.ProductFor(family), version, current, evidence, full, m);
        }

        // Roles inferred from matching identities/child roles never depend on depth or the title alone.
        foreach (var node in nodes.Values.ToArray())
        {
            if (node.Role != "Unknown" || node.Family == null) continue;
            if (children[node.Revision].Any(c => nodes.TryGetValue(c, out var child) && child.Role == "Content" &&
                ApplicationCatalog.Equal(child.Family, node.Family)))
                nodes[node.Revision] = node with { Role = "Bundle", RoleEvidence = "Contains content for the same package family" };
        }
        foreach (var id in graph.Roots)
        {
            if (!nodes.TryGetValue(id, out var node) || node.Role != "Unknown" || node.Family == null ||
                node.Metadata.Deployment is not ("daInstallation" or "daOptionalInstallation")) continue;
            if (children[id].Any(c => nodes.TryGetValue(c, out var child) && child.Role == "Bundle" &&
                ApplicationCatalog.Equal(child.Family, node.Family)))
                nodes[id] = node with { Role = "Install", RoleEvidence = "Installation deployment containing a same-family bundle" };
        }

        AppRelation Relation(BundleEdge edge)
        {
            var parent = nodes[edge.Parent];
            var child = nodes[edge.Child];
            string kind = "Bundled", why = "WUA BundledUpdates";
            if (edge.Parent == ApplicationCatalog.Bundle && KnownFramework(child.Metadata.Title, child.PackageIdentity) != null)
            { kind = "Dependency"; why = "R1 bundle and matching reported framework"; }
            else if (child.Family != null && FamilyPackages(parent.Family).Any(p =>
                p.Dependencies.Any(d => ApplicationCatalog.Equal(d.Family, child.Family))))
            { kind = "Dependency"; why = "WUA edge and registered package dependency family"; }
            return new(parent.Id, child.Id, kind, why);
        }
        var report = new CatalogReport(graph.Sid, graph.ObservedAt, graph.Plan, [.. graph.Roots.Select(Key)],
            [.. nodes.Values], [.. graph.Edges.Select(Relation)], graph.Issues);
        string? filter = graph.Plan.Selector.Pfn;
        return filter == null || ApplicationCatalog.Equal(filter, ApplicationCatalog.Family) ? report : Restrict(report, filter);
    }

    private static CatalogReport Restrict(CatalogReport report, string pfn)
    {
        var matches = report.Nodes.Where(n => ApplicationCatalog.Equal(n.Family, pfn)).Select(n => n.Id).ToArray();
        var down = report.Edges.ToLookup(e => e.Parent, e => e.Child);
        var up = report.Edges.ToLookup(e => e.Child, e => e.Parent);
        HashSet<string> Reach(ILookup<string,string> links)
        {
            var found = new HashSet<string>(StringComparer.Ordinal);
            var todo = new Stack<string>(matches);
            while (todo.TryPop(out var key))
                if (found.Add(key)) foreach (var next in links[key]) todo.Push(next);
            return found;
        }
        var keep = Reach(down);
        keep.UnionWith(Reach(up));
        return report with { Roots = report.Roots.Where(keep.Contains).ToArray(), Nodes = report.Nodes.Where(n => keep.Contains(n.Id)).ToArray(),
            Edges = report.Edges.Where(e => keep.Contains(e.Parent) && keep.Contains(e.Child)).ToArray() };
    }

    private static string? KnownFramework(string title, PackageIdentityInfo? full) =>
        ApplicationCatalog.R1Dependencies.FirstOrDefault(n => ApplicationCatalog.Equal(n, title) ||
            ApplicationCatalog.Equal(n, full?.Name) || ApplicationCatalog.Equal(n + "_8wekyb3d8bbwe", title));

    internal ViewRow PackageRow(RegisteredPackage p)
    {
        var id = p.Identity;
        var offers = offersByFamily.GetValueOrDefault(id.Family) ?? [];
        // A mixed family can contain architecture slices and resources at different versions.
        var versions = offers.Where(o => o.AvailableVersion != null &&
            (o.PackageIdentity is {} target ? SameTarget(id, target) : ApplicationCatalog.ReferenceRole(o.Revision) != null && R1Target(p)))
            .Select(o => o.AvailableVersion!).Select(Version.Parse).ToArray();
        string? available = versions.Length == 0 ? null : versions.Max()?.ToString();
        return new("appx/" + sid + "/" + id.FullName, id.Name, "Registered", p.Kind, "PackageManager",
            CurrentVersion: id.Version, AvailableVersion: available, Context: sid, VersionSource: "PackageManager / last DCAT scan")
            { Family = id.Family, ProductId = ApplicationCatalog.ProductFor(id.Family), AppDetail = p };
    }

    internal static ViewRow OfferRow(AppOffer o, string sid) =>
        new(o.Id, string.IsNullOrEmpty(o.Metadata.Title) ? o.Revision.UpdateId.ToString() : o.Metadata.Title,
            o.Metadata.Hidden == true ? "Hidden" : o.Metadata.Installed switch { true => "Installed", false => "Offered", _ => "Unknown" },
            o.PackageKind ?? o.Role, ApplicationCatalog.Service, CurrentVersion:o.CurrentVersion, AvailableVersion:o.AvailableVersion,
            Context:sid, Downloaded:o.Metadata.Downloaded == true, VersionSource:o.IdentityEvidence)
            { Family = o.Family, ProductId = o.ProductId, Role = o.Role, AppDetail = o };
}
