using WuMgr.Core.Management;

namespace WuMgr.Core.Applications;

public sealed record AppOffer(string Id, RevisionId Revision, string Role, string RoleEvidence, string? PackageKind,
    string? Family, string? ProductId, string? AvailableVersion, string? CurrentVersion, string? IdentityEvidence,
    PackageIdentityInfo? PackageIdentity, OfferMetadata Metadata)
{
    public string? PackageName { get; init; }
    public string? ProductEvidence { get; init; }
}
public sealed record AppRelation(string Parent, string Child, string Relation, string Evidence)
{
    public RegisteredDependency[] RegisteredDependencies { get; init; } = [];
}
public sealed record CatalogReport(string Sid, DateTimeOffset ObservedAt, DcatPlan Plan, string[] Roots,
    AppOffer[] Nodes, AppRelation[] Edges, AppIssue[] Issues, DcatOptions Selector, string[] DirectMatches, GraphCounts RawCounts)
{
    public GraphCounts Counts => new(Roots.Length, Nodes.Length, Edges.Length);
}
public sealed record ApplicationObservation(string Provider, string Sid, string Scope, DateTimeOffset ObservedAt,
    bool FromSnapshot, int Count, AppIssue[] Issues, DcatPlan? Search = null,
    DateTimeOffset? PackageObservedAt = null, DateTimeOffset? CatalogObservedAt = null,
    GraphCounts? RawCounts = null, GraphCounts? FocusedCounts = null, int? DirectMatchCount = null, bool Raw = false, DcatOptions? Selector = null);

internal sealed class ApplicationView
{
    private readonly RegistrationIndex registrations;
    private readonly string sid;
    private readonly string scope;
    internal CatalogReport? RawCatalog { get; }
    internal CatalogReport? Catalog { get; }
    private readonly ILookup<string,AppOffer> offersByFamily;

    internal ApplicationView(string sid, PackageInventory? packages, DcatGraph? graph, DcatOptions? selector = null, SearchAudience audience = SearchAudience.CurrentUserOnly)
    {
        this.sid = sid;
        scope = audience.ToString();
        if (packages != null && packages.Sid != sid || graph != null &&
            (graph.Sid != sid || graph.Plan.Service != ApplicationCatalog.Service || graph.Plan.Scope != scope))
            throw new InvalidDataException("Application data belongs to a different subject, service or scope.");
        registrations = new(audience == SearchAudience.CurrentUserOnly ? packages : null);
        RawCatalog = graph == null ? null : Project(graph, selector ?? graph.Plan.Selector);
        Catalog = RawCatalog == null ? null : CatalogSelection.Focus(RawCatalog);
        offersByFamily = (RawCatalog?.Nodes ?? []).Where(o => o.Family != null)
            .ToLookup(o => o.Family!, StringComparer.OrdinalIgnoreCase);
    }

    internal IEnumerable<AppOffer> DirectOffers()
    {
        if (Catalog == null) return [];
        var keys = Catalog.DirectMatches.ToHashSet();
        return Catalog.Nodes.Where(n => keys.Contains(n.Id));
    }

    private string Key(RevisionId id) => OfferKey.Format(new(ApplicationCatalog.Service, id.UpdateId, id.Revision, sid, scope));

    private AppOffer Identify(CatalogNode node, DcatIdentity label, bool uniqueProductName)
    {
        string? family = label.Family, name = label.Name, version = label.Full?.Version, evidence = label.Evidence;
        string? role = ApplicationCatalog.ReferenceRole(node.Id);
        string? product = label.Product, productEvidence = product == null ? null : label.Evidence;
        if (role != null && (label.Conflict || product != null && !ApplicationCatalog.Equal(product, ApplicationCatalog.Product) ||
            family != null && !ApplicationCatalog.Equal(family, ApplicationCatalog.Family))) role = null;
        if (role != null)
        {
            family ??= ApplicationCatalog.Family;
            version ??= ApplicationCatalog.R1Version;
            name ??= "Microsoft.GamingServices";
            product ??= ApplicationCatalog.Product;
            productEvidence ??= "R1 verified product and revision";
            evidence = "R1 verified package and revision";
        }
        if (!label.Conflict && uniqueProductName && family == null && node.Metadata.Installed == true && registrations.UniqueFamily(name) is {} localFamily)
        {
            family = localFamily;
            evidence = "Exact package name matched one family in PackageManager registrations or declared dependencies";
        }
        if (family == null && ApplicationCatalog.Equal(name,"Microsoft.GamingServices") &&
            node.Metadata.Categories.Any(c => c.Id == ApplicationCatalog.Category))
        { family = ApplicationCatalog.Family; evidence = "R1 application category and matching package name"; }
        if (product == null && ApplicationCatalog.ProductFor(family) is {} known)
        { product = known; productEvidence = "R1 verified product and family"; }
        return registrations.Apply(new AppOffer(Key(node.Id), node.Id, role ?? "Unknown",
            role == null ? "Insufficient role metadata" : "R1 exact DCAT UpdateID and revision", null, family, product,
            version, null, evidence, label.Full, node.Metadata) { PackageName = name, ProductEvidence = productEvidence });
    }

    private static bool SameProduct(AppOffer a, AppOffer b)
    {
        if (a.Family != null && b.Family != null && !ApplicationCatalog.Equal(a.Family, b.Family)) return false;
        if (a.ProductId != null && b.ProductId != null)
            return ApplicationCatalog.Equal(a.ProductId,b.ProductId) && ApplicationCatalog.Equal(a.PackageName,b.PackageName);
        return a.Family != null && ApplicationCatalog.Equal(a.Family,b.Family);
    }

    private CatalogReport Project(DcatGraph graph, DcatOptions selector)
    {
        var children = graph.Edges.ToLookup(e => e.Parent, e => e.Child);
        var parents = graph.Edges.ToLookup(e => e.Child, e => e.Parent);
        var labels = graph.Nodes.ToDictionary(n => n.Id, n => DcatIdentity.Read(n.Metadata));
        var ambiguousNames = labels.Values.Where(l => l.Name != null && l.Product != null)
            .GroupBy(l => l.Name!, StringComparer.OrdinalIgnoreCase)
            .Where(g => RegistrationIndex.Only(g.Select(l => l.Product!)) == null)
            .Select(g => g.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var nodes = graph.Nodes.ToDictionary(n => n.Id, n =>
        {
            var label = labels[n.Id];
            return Identify(n, label, label.Name == null || !ambiguousNames.Contains(label.Name));
        });

        var observedFamilies = nodes.Values.Where(n => n.ProductId != null && n.PackageName != null && n.Family != null)
            .ToLookup(n => n.ProductId + "/" + n.PackageName, n => n.Family!, StringComparer.OrdinalIgnoreCase);
        foreach (var n in nodes.Values.Where(n => n.Family == null && n.ProductId != null && n.PackageName != null).ToArray())
        {
            if (RegistrationIndex.Only(observedFamilies[n.ProductId + "/" + n.PackageName]) is {} family)
                nodes[n.Revision] = registrations.Apply(n with { Family = family, IdentityEvidence = "Same DCAT product and name as a corroborated package family" });
        }
        // A parent's declared dependencies can disambiguate publishers for a shared name.
        // Only use a single family when the incoming registrations agree.
        var unresolved = nodes.Values.Where(n => n.Family == null && n.PackageName != null).ToList();
        while (unresolved.Count > 0)
        {
            var resolved = new List<AppOffer>();
            foreach (var n in unresolved)
            {
                var incoming = parents[n.Revision].Select(p => nodes[p]).ToArray();
                var bindings = incoming.SelectMany(p => registrations.Dependencies(p,n));
                if (RegistrationIndex.Only(bindings.Select(d => d.Identity.Family)) is {} family &&
                    !incoming.Any(p => registrations.MayDeclareOtherFamily(p,n,family)))
                    resolved.Add(n with { Family = family, IdentityEvidence = "Family corroborated by the registered parent's dependency identity" });
                else if (parents[n.Revision].Contains(ApplicationCatalog.Bundle) &&
                    ApplicationCatalog.R1Dependencies.Contains(n.PackageName, StringComparer.OrdinalIgnoreCase) &&
                    registrations.UniqueFamily(n.PackageName) is {} observed &&
                    registrations.Matching(observed,null).Any(p => p.Kind == "Framework"))
                    resolved.Add(n with { Family = observed, IdentityEvidence = "R1 dependency name and registered framework family" });
            }
            if (resolved.Count == 0) break;
            foreach (var n in resolved) nodes[n.Revision] = registrations.Apply(n);
            unresolved.RemoveAll(n => nodes[n.Revision].Family != null);
        }
        foreach (var n in nodes.Values.ToArray())
        {
            if (n.Role != "Unknown" || children[n.Revision].Any() || !n.Metadata.Contents.Any(c => c.Kind != "WUBlockMap")) continue;
            if (n.PackageIdentity != null || n.ProductId != null && parents[n.Revision].Any(p => SameProduct(nodes[p],n)))
                nodes[n.Revision] = n with { Role = "Content", RoleEvidence = "Identified package leaf with WUA download metadata" };
        }
        foreach (var n in nodes.Values.ToArray())
            if (n.Role == "Unknown" && children[n.Revision].Any(k => nodes[k].Role == "Content" && SameProduct(n,nodes[k])))
                nodes[n.Revision] = n with { Role = "Bundle", RoleEvidence = "Contains WUA content for the same product or family" };
        foreach (var id in graph.Roots)
        {
            var n = nodes[id];
            if (n.Role == "Unknown" && n.Metadata.Deployment is "daInstallation" or "daOptionalInstallation" &&
                children[id].Any(k => nodes[k].Role == "Bundle" && SameProduct(n,nodes[k])))
                nodes[id] = n with { Role = "Install", RoleEvidence = "Installation deployment containing a same-product bundle" };
        }
        AppRelation Relation(BundleEdge edge)
        {
            var parent = nodes[edge.Parent];
            var child = nodes[edge.Child];
            if (child.Family != null && !ApplicationCatalog.Equal(parent.Family, child.Family))
            {
                var declared = registrations.Dependencies(parent,child).ToArray();
                if (declared.Length > 0)
                    return new(parent.Id, child.Id, "Dependency", "WUA edge and PackageManager dependency declared by a registered parent")
                        { RegisteredDependencies = declared };
            }
            if (parent.Revision == ApplicationCatalog.Bundle && child.PackageName != null &&
                ApplicationCatalog.R1Dependencies.Contains(child.PackageName, StringComparer.OrdinalIgnoreCase) &&
                (child.Family == null || ApplicationCatalog.Equal(child.Family, child.PackageName + "_8wekyb3d8bbwe")))
            {
                // R1 verified these three names against this exact parent revision.
                if (child.PackageKind == null) nodes[edge.Child] = child with { PackageKind = "Framework" };
                return new(parent.Id, child.Id, "Dependency", "R1 exact parent and documented framework name");
            }
            return new(parent.Id, child.Id, "Bundled", "WUA BundledUpdates");
        }
        var edges = graph.Edges.Select(Relation).ToArray();
        string[] direct = nodes.Values.Where(n => CatalogSelection.Matches(n,selector)).Select(n => n.Id).ToArray();
        return new(graph.Sid, graph.ObservedAt, graph.Plan, [.. graph.Roots.Select(Key)], [.. nodes.Values], edges, graph.Issues,
            selector, direct, new(graph.Roots.Length, graph.Nodes.Length, graph.Edges.Length));
    }

    internal ViewRow PackageRow(RegisteredPackage p)
    {
        var id = p.Identity;
        var offers = offersByFamily[id.Family];
        var versions = offers.Where(o => o.AvailableVersion != null && (o.PackageIdentity is {} target
                ? RegistrationIndex.SameTarget(id, target) : ApplicationCatalog.ReferenceRole(o.Revision) != null && RegistrationIndex.R1Target(p)))
            .Select(o => Version.Parse(o.AvailableVersion!)).ToArray();
        string? available = versions.Length == 0 ? null : versions.Max()?.ToString();
        string? product = RegistrationIndex.Only(offers.Select(o => o.ProductId).OfType<string>()) ?? ApplicationCatalog.ProductFor(id.Family);
        return new("appx/" + sid + "/" + id.FullName, id.Name, "Registered", p.Kind, "PackageManager",
            CurrentVersion: id.Version, AvailableVersion: available, Context: sid, VersionSource: "PackageManager / last DCAT scan")
            { Family = id.Family, ProductId = product, AppDetail = p };
    }

    internal static ViewRow OfferRow(AppOffer o, string sid, string scope = ApplicationCatalog.Scope) =>
        new(o.Id, string.IsNullOrEmpty(o.Metadata.Title) ? o.Revision.UpdateId.ToString() : o.Metadata.Title,
            o.Metadata.Hidden == true ? "Hidden" : o.Metadata.Installed switch { true => "Installed", false => "Offered", _ => "Unknown" },
            o.PackageKind ?? o.Role, ApplicationCatalog.Service, CurrentVersion:o.CurrentVersion, AvailableVersion:o.AvailableVersion,
            Context:scope == nameof(SearchAudience.MachineOnly) ? "machine" : sid, Downloaded:o.Metadata.Downloaded == true, VersionSource:o.IdentityEvidence)
            { Scope = scope, Family = o.Family, ProductId = o.ProductId, Role = o.Role, AppDetail = o };
}
