using System.Text.Json;
using WuMgr.Core.Management;

namespace WuMgr.Core.Applications;

internal sealed class ApplicationReader(string workspace, string sid, SearchAudience audience = SearchAudience.CurrentUserOnly)
{
    private readonly string folder = Path.Combine(workspace, "Applications", sid);
    private string Scope => audience.ToString();
    private PackageInventory? recentPackages;
    private DcatGraph? recentCatalog;

    internal Reply Execute(Request r, IProgress<UpdateProgress>? progress, CancellationToken token)
    {
        if (r.Action == ActionId.Show)
        {
            string id = r.Ids.Single();
            string[] parts = id.Split('/');
            bool package = parts.Length == 3 && parts[0] == "appx" && parts[2].Length != 0;
            if (package && parts[1] != sid || OfferKey.TryRead(id, out var offer) &&
                (offer.UserSid != sid || offer.Scope != Scope || !ApplicationCatalog.Equal(offer.Service, ApplicationCatalog.Service)))
                return new(3, "context_mismatch", "Use the DCAT service, scope and account that produced the identity.");
            if (!package && !OfferKey.TryRead(id, out _)) return Reply.Invalid("Expected an exact AppX or DCAT record ID.");
        }
        var packages = new AppSnapshotStore<PackageInventory>(folder, "packages.v1.json", sid);
        var graphs = new AppSnapshotStore<DcatGraph>(folder, audience == SearchAudience.MachineOnly ? "dcat.machine.v1.json" : "dcat.v1.json", sid);
        var issues = new List<AppIssue>();
        bool aggregated = r.Action == ActionId.AppUpdates;
        bool scanning = r.Action == ActionId.Search || aggregated && !r.Cached;
        bool enumerate = audience == SearchAudience.CurrentUserOnly && !r.Cached && (r.Action == ActionId.List || scanning);
        (Guid? Generation, T? Value, bool Readable) Open<T>(AppSnapshotStore<T> store, string component) where T : class
        {
            try { var record = store.Read(); return (record.Generation, record.Value, true); }
            catch (Exception e) when (e is IOException or InvalidDataException or JsonException or UnauthorizedAccessException)
            { issues.Add(new(component, e.Message, e.HResult)); return (null, null, false); }
        }
        void Save<T>(AppSnapshotStore<T> store, T value, Guid? generation, string component) where T : class
        {
            try { store.Save(value, generation); }
            catch (Exception e) when (e is IOException or InvalidDataException or JsonException or UnauthorizedAccessException)
            { issues.Add(new(component, e.Message, e.HResult)); }
        }

        var p = audience == SearchAudience.CurrentUserOnly ? Open(packages, "Package inventory cache") : default;
        var g = Open(graphs, "DCAT cache");
        var local = r.Cached ? p.Value : recentPackages ?? p.Value;
        var graph = r.Cached ? g.Value : recentCatalog ?? g.Value;
        Reply Failed(string provider, Exception e, DcatPlan? plan)
        {
            var reply = e is DcatUnavailableException ? Reply.Unavailable("dcat_unavailable", e.Message) : Reply.Error(e);
            issues.Add(new(provider, e.Message, e is DcatUnavailableException ? null : e.HResult));
            return reply with { Applications = new(provider, sid, Scope, DateTimeOffset.UtcNow,
                false, 0, [.. issues], plan) };
        }
        if (enumerate)
        {
            try
            {
                progress?.Report(new(0,-1,0,-1,"Reading current-user AppX packages"));
                local = NativeCatalog.Packages(sid, token);
                token.ThrowIfCancellationRequested();
                recentPackages = local;
                if (p.Readable) Save(packages, local, p.Generation, "Save package inventory");
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                if (!scanning) return Failed("PackageManager", e, null);
                local = null;
                issues.Add(new("PackageManager",e.Message,e.HResult));
            }
        }
        if (scanning)
        {
            var plan = ApplicationCatalog.Plan(r.Apps,r.Local,r.Superseded,r.ExcludeSuperseded) with { Scope = Scope };
            progress?.Report(new(0,-1,0,-1,plan.Online ? "Searching DCAT online" : "Searching local DCAT metadata"));
            try { graph = NativeCatalog.Search(sid, plan, token, progress); }
            catch (Exception e) when (e is not OperationCanceledException) { return Failed("DCAT", e, plan); }
            token.ThrowIfCancellationRequested();
            recentCatalog = graph;
            if (g.Readable) Save(graphs, graph, g.Generation, "Save DCAT graph");
        }

        if (aggregated)
        {
            if (local==null || graph==null) return Reply.Unavailable("snapshot_missing","Current-user package inventory and DCAT graph are required.");
            return AppUpdates.Read(r,folder,local,graph,issues,token).GetAwaiter().GetResult();
        }
        var view = new ApplicationView(sid, local, graph, r.Action == ActionId.AppGraph && r.Apps.HasSelector ? r.Apps : null, audience);
        if (local != null) issues.AddRange(local.Issues);
        bool packageDetail = r.Action == ActionId.Show && r.Ids[0].StartsWith("appx/", StringComparison.Ordinal);
        bool packageRows = r.Action == ActionId.List || packageDetail;
        var catalog = r.Raw ? view.RawCatalog : view.Catalog;
        if (catalog != null && !packageRows) issues.AddRange(catalog.Issues);
        if (packageRows && local == null || !packageRows && catalog == null)
            return Reply.Unavailable("snapshot_missing", packageRows ? "Run apps list to capture the current user's registrations." :
                "Run apps search to capture a DCAT graph for the current user.") with { Data = issues };
        IEnumerable<ViewRow> data = packageRows ? local!.Packages.Select(view.PackageRow) :
            (scanning ? view.DirectOffers() : catalog!.Nodes).Select(node => ApplicationView.OfferRow(node, sid, Scope));
        var rows = InventoryView.Arrange(data, r.Filter, r.Sort, r.Descending, r.Group);
        bool saved = !enumerate && !scanning;
        var observation = new ApplicationObservation(packageRows ? "PackageManager" : "DCAT", sid, Scope,
            packageRows ? local!.ObservedAt : catalog!.ObservedAt, saved, rows.Count, [.. issues], packageRows ? null : catalog!.Plan, local?.ObservedAt, catalog?.ObservedAt,
            catalog?.RawCounts, view.Catalog?.Counts, catalog?.DirectMatches.Length, r.Raw, catalog?.Selector);
        if (scanning && catalog!.Selector.ProductId is {} product && !ApplicationCatalog.Equal(product, ApplicationCatalog.Product) &&
            catalog.DirectMatches.Length == 0 && issues.Count == 0)
            return Reply.Unavailable("product_mapping_unknown", "No matching product identity in this WUA observation.")
                with { Applications = observation };
        object result = rows;
        if (r.Action == ActionId.Show)
        {
            var row = rows.FirstOrDefault(x => x.Id.Equals(r.Ids[0],StringComparison.OrdinalIgnoreCase));
            if (row == null) return Reply.Unavailable("identity_missing","The selected record is absent from this user's observation.") with { Applications = observation };
            var relations = catalog?.Edges.Where(e => e.Child == row.Id || e.Parent == row.Id).ToArray() ?? [];
            result = new { row, details = row.AppDetail, relations };
        }
        else if (r.Action == ActionId.AppGraph) result = catalog!;
        string message = $"{observation.Provider} · {rows.Count} records · {(saved ? "snapshot" : "current observation")}";
        if (issues.Count > 0) message += $" · {issues.Count} issues";
        return new Reply(issues.Count == 0 ? 0 : 5, issues.Count == 0 ? "ok" : "partial", message, result) { Applications = observation };
    }
}
