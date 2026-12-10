using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using WuMgr.Core.Management;

namespace WuMgr.Core.Applications;

public sealed record MatchedLeaf(RevisionId Revision,string OfferId,PackageIdentityInfo? Package,bool? Installed,bool? Cached,
    long? FileBytes,string? Sha256,decimal? WuaMaxBytes,string Evidence,bool Framework);
public sealed record Fe3QueryEvidence(Guid Category,string Profile,int NewUpdates,int ExtendedUpdates,int FileElements,int Identifiers,int SecuredFragments,int Resolved,int AmbiguousIds);
public sealed record AppUpdateDetails(string ProductId,string Market,string Locale,string? Publication,DateTimeOffset WuaObservedAt,
    DateTimeOffset? DisplayObservedAt,DateTimeOffset? Fe3ObservedAt,string? OfferedBundle,string? LatestCatalogBundle,
    string? ReleaseNotes,string? Publisher,string Confidence,string? Policy,RevisionId[] Roots,BundleEdge[] Edges,MatchedLeaf[] Leaves)
{
    public Guid[] Categories { get; init; } = [];
    public Fe3QueryEvidence[] Fe3Queries { get; init; } = [];
    public string? IdentitySource { get; init; }
    public string? SelectionReason { get; init; }
    public string[] StaleSources { get; init; } = [];
    public PackageIdentityInfo? TargetMain { get; init; }
    public string NativeState { get; init; } = "Unknown";
    public string? InstallOfferId { get; init; }
    public bool? InstallRootCached { get; init; }
    public PackageIdentityInfo[] Registrations { get; init; } = [];

    public string? TargetFor(ActionId action,string contentId)
    {
        if (Confidence!="confirmed" || !Leaves.Any(leaf=>leaf.OfferId==contentId && leaf.Evidence=="exact WUA/FE3" && !leaf.Framework)) return null;
        return action switch {
            ActionId.Install => InstallOfferId,
            ActionId.Download or ActionId.Export or ActionId.Renew or ActionId.ResourceUrls or ActionId.Hide or ActionId.Unhide => contentId,
            _ => null
        };
    }
}
internal sealed record CategoryObservation(Guid Category, MetadataObservation<Fe3File[]> Response,Fe3QueryEvidence? Evidence=null);
internal static class AppUpdates
{
    private static readonly TimeSpan Fresh=TimeSpan.FromHours(4);
    private static string CacheKey(string text)=>Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
    private static bool FreshAt(DateTimeOffset stamp,DateTimeOffset now)=>stamp<=now && now-stamp<=Fresh;

    internal static async Task<Reply> Read(Request r,string folder,PackageInventory local,DcatGraph graph,List<AppIssue> issues,CancellationToken token,HttpClient? http=null,string? deviceProfile=null)
    {
        var region=CatalogRegion.Resolve(r.Market,r.Locale);
        bool offline=r.Cached || r.Local;
        string device=r.WithoutCatalog ? "" : deviceProfile ?? CatalogClient.Device(region.Locale);
        var osAttribute=device.Split(';').FirstOrDefault(a=>a.StartsWith("OSVersion=",StringComparison.OrdinalIgnoreCase));
        Version.TryParse(osAttribute?.Split('=',2)[1],out var platformVersion);
        var client=new CatalogClient(http ?? CatalogClient.Http,region,device);
        var diagnostics=new ConcurrentQueue<AppIssue>(issues.Concat(local.Issues).Concat(graph.Issues));
        if (local.Sid!=graph.Sid || !ApplicationCatalog.Equal(graph.Plan.Service,ApplicationCatalog.Service) ||
            graph.Plan.Scope!=SearchAudience.CurrentUserOnly.ToString())
            return Reply.Unavailable("snapshot_context_mismatch","The package inventory and DCAT observations require the same current-user context.");
        async Task<MetadataObservation<T>?> Observe<T>(string source,string key,Func<Task<T>> read)
        {
            if (r.WithoutCatalog) return null;
            var store=new AppSnapshotStore<MetadataObservation<T>>(folder,CacheKey(source+"|applicable-v3|"+key+"|"+region.Market+"|"+region.Locale)+".json",local.Sid);
            Guid? generation=null;
            MetadataObservation<T>? prior=null;
            bool writable=true;
            try { (generation,prior)=store.Read(); }
            catch (Exception e) when(e is IOException or InvalidDataException or System.Text.Json.JsonException or UnauthorizedAccessException) {
                diagnostics.Enqueue(new(source,"Invalid cached observation: "+e.Message,e.HResult));
                writable=false;
            }
            if (prior is { Data: Fe3Batch { Files.Length:0 } }) prior=null;
            if (prior!=null && (prior.Data is null || prior.Source!=source || prior.Locale!=region.Locale || prior.Market!=region.Market || prior.Selector!=key ||
                prior.Data is DisplayProduct p && !ApplicationCatalog.Equal(p.ProductId,key))) {
                diagnostics.Enqueue(new(source,"Discarded cached observation with a different product, market, locale or selector."));
                prior=null;
            }
            try {
                if (prior!=null && FreshAt(prior.ObservedAt,DateTimeOffset.UtcNow)) return prior;
                if (offline) { diagnostics.Enqueue(new(source,prior==null ? "Metadata missing offline." : "Metadata expired offline.")); return prior; }
                var next=new MetadataObservation<T>(source,region.Market,region.Locale,DateTimeOffset.UtcNow,await read().ConfigureAwait(false)) { Selector=key };
                token.ThrowIfCancellationRequested();
                try { if (writable && next.Data is not Fe3Batch { Files.Length:0 }) store.Save(next,generation); }
                catch(Exception e) when(e is IOException or UnauthorizedAccessException or InvalidDataException or System.Text.Json.JsonException) { diagnostics.Enqueue(new(source,"Cache write failed: "+e.Message,e.HResult)); }
                return next;
            } catch(Exception e) when(e is not OperationCanceledException) {
                diagnostics.Enqueue(new(source,e.Message,e.HResult)); return prior;
            }
        }
        if (r.Cached && graph.Plan.Selector.HasSelector)
            diagnostics.Enqueue(new("WUA snapshot","Cached DCAT graph covers a previous selector. Its rows represent that subset."));
        var rootIds=graph.Roots.ToHashSet();
        var identities=graph.Nodes.Where(n=>rootIds.Contains(n.Id)).Select(n=>(Node:n,Id:DcatIdentity.Read(n.Metadata))).ToArray();
        foreach (var unknown in identities.Where(x=>x.Id.Conflict || x.Id.Product==null))
            diagnostics.Enqueue(new("WUA root",unknown.Id.Evidence ?? "Product identity unavailable.",Update:unknown.Node.Id));
        var groups=identities.Where(x=>!x.Id.Conflict && x.Id.Product!=null).GroupBy(x=>x.Id.Product!,StringComparer.OrdinalIgnoreCase);
        var categories=new ConcurrentDictionary<(Guid Category,string? Ring),Lazy<Task<MetadataObservation<Fe3Batch>?>>>();
        var products=new ConcurrentDictionary<string,Lazy<Task<MetadataObservation<DisplayProduct>?>>>(StringComparer.OrdinalIgnoreCase);
        Task<MetadataObservation<DisplayProduct>?> Product(string id) => products.GetOrAdd(id,k=>new(()=>Observe("DisplayCatalog",k,()=>client.Product(k,token)))).Value;
        var childEdges=graph.Edges.ToLookup(e=>e.Parent,e=>e.Child);
        var nodes=graph.Nodes.ToDictionary(n=>n.Id);
        var rows=new ConcurrentBag<ViewRow>();
        await Parallel.ForEachAsync(groups,new ParallelOptions { MaxDegreeOfParallelism=3,CancellationToken=token },async (group,ct)=>{
            string product=group.Key;
            var display=await Product(product).ConfigureAwait(false);
            var roots=group.Select(x=>x.Node).ToArray();
            var rootGuids=roots.Select(n=>n.Id.UpdateId).ToHashSet();
            var files=display?.Data.Files.Where(f=>rootGuids.Contains(f.Root)).ToArray() ?? [];
            var fe3=new List<CategoryObservation>();
            var wuaCategories=roots.SelectMany(root=>root.Metadata.Categories).Where(c=>ApplicationCatalog.Equal(c.Type,"Application") &&
                c.Name.StartsWith(product+"-",StringComparison.OrdinalIgnoreCase)).Select(c=>c.Id);
            var sourceCategories=files.Select(f=>f.Category).Concat(wuaCategories).Where(id=>id!=Guid.Empty).ToHashSet();
            var reachable=new HashSet<RevisionId>();
            var stack=new Stack<RevisionId>(roots.Select(root=>root.Id));
            while(stack.TryPop(out var id)) if (reachable.Add(id)) foreach(var child in childEdges[id]) stack.Push(child);
            var required=reachable.Where(id=>!childEdges.Contains(id) && nodes.ContainsKey(id)).ToHashSet();
            var missing=new HashSet<RevisionId>(required);
            async Task Query(Guid category,string? ring,bool missingOnly) {
                ct.ThrowIfCancellationRequested();
                string profile=ring??"device";
                var entry=await categories.GetOrAdd((category,ring),k=>new(()=>Observe("FE3 SyncUpdates",
                    k.Category+"|"+Fe3Expansion.Version+"|"+(k.Ring??"device")+"|"+device,
                    ()=>client.Category(k.Category,token,k.Ring)))).Value.ConfigureAwait(false);
                if (entry==null) return;
                var batch=entry.Data;
                var matched=missingOnly ? batch.Files.Where(f=>missing.Contains(f.Revision)).ToArray() : batch.Files;
                var observation=new MetadataObservation<Fe3File[]>(entry.Source,entry.Market,entry.Locale,entry.ObservedAt,matched) { Selector=entry.Selector };
                fe3.Add(new(category,observation,new(category,profile,batch.NewUpdates,batch.ExtendedUpdates,batch.FileElements,
                    batch.Identifiers,batch.SecuredFragments,batch.Files.Length,batch.AmbiguousIds)));
                if (batch.FileElements==0 || batch.AmbiguousIds>0)
                    diagnostics.Enqueue(new("FE3 "+category+" "+profile,batch.FileElements==0 ? "SyncUpdates returned no File elements." : "Conflicting numeric identity in SyncUpdates."));
                missing.ExceptWith(matched.Select(f=>f.Revision));
            }
            foreach(var category in sourceCategories.Order()) await Query(category,null,false).ConfigureAwait(false);
            if (missing.Count>0 && !r.WithoutCatalog) {
                var otherCategories=new HashSet<Guid>();
                foreach(var dep in missing.Select(id=>nodes[id]).ToArray()) {
                    var label=DcatIdentity.Read(dep.Metadata);
                    if (label.Conflict || label.Product==null || ApplicationCatalog.Equal(label.Product,product)) continue;
                    foreach(var cat in dep.Metadata.Categories.Where(c=>c.Id!=Guid.Empty && ApplicationCatalog.Equal(c.Type,"Application") &&
                        c.Name.StartsWith(label.Product+"-",StringComparison.OrdinalIgnoreCase))) otherCategories.Add(cat.Id);
                    var depProduct=await Product(label.Product).ConfigureAwait(false);
                    if (depProduct!=null) foreach(var file in depProduct.Data.Files.Where(f=>f.Category!=Guid.Empty &&
                        ApplicationCatalog.Equal(f.Identity.Name,label.Name) && (label.Family==null || ApplicationCatalog.Equal(f.Identity.Family,label.Family)))) otherCategories.Add(file.Category);
                }
                foreach(var category in otherCategories.Order()) if (missing.Count>0 && sourceCategories.Add(category)) await Query(category,null,true).ConfigureAwait(false);
                foreach(var ring in new[]{"Retail","WIS"}) foreach(var category in sourceCategories.Order())
                    if (missing.Count>0) await Query(category,ring,true).ConfigureAwait(false);
                foreach (var id in missing.OrderBy(id=>id.UpdateId).ThenBy(id=>id.Revision))
                    diagnostics.Enqueue(new("FE3 exact revision","The queried categories and profiles did not identify this WUA leaf.",Update:id));
            }
            var installed=local.Packages.Where(p=>p.Kind=="Main" &&
                (files.Any(f=>ApplicationCatalog.Equal(f.Identity.Family,p.Identity.Family)) ||
                 group.Any(x=>ApplicationCatalog.Equal(x.Id.Name,p.Identity.Name)))).GroupBy(p=>p.Identity.Family,StringComparer.OrdinalIgnoreCase);
            foreach(var app in installed) {
                var row=Project(graph,roots,app.ToArray(),product,region,display,fe3,DateTimeOffset.UtcNow,local.ObservedAt,platformVersion);
                if (row!=null) {
                    string policy="unobserved";
                    if (!offline && local.Sid=="S-1-5-18" && row.Family!=null) {
                        try { policy=PolicyBridge.Family(row.Family).Data switch { "1"=>"blocked","0"=>"allowed",_=>"unknown" }; }
                        catch(Exception) { policy="unavailable"; }
                    }
                    rows.Add(row with { AppUpdate=row.AppUpdate! with { Policy=policy } });
                }
            }
        }).ConfigureAwait(false);
        var result=new List<ViewRow>();
        foreach(var family in rows.GroupBy(x=>x.Family,StringComparer.OrdinalIgnoreCase)) {
            if (family.Count()==1) result.Add(family.Single());
            else {
                diagnostics.Enqueue(new("catalog join","Multiple product mappings for an installed family."));
                result.Add(family.First() with { State="Unknown",AvailableVersion=null,VersionSource="conflict",
                    AppUpdate=null,Role=null });
            }
        }
        if (result.Any(x=>x.State=="Unknown")) diagnostics.Enqueue(new("catalog join","One or more WUA offers have unresolved identity, freshness or applicability."));
        if (!r.Cached)
        {
            foreach (var row in result)
            {
                try { InstallRegistration.Remember(folder,row,graph,local.ObservedAt); }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
                { diagnostics.Enqueue(new("installation binding",e.Message,e.HResult)); }
            }
        }
        var sorted=InventoryView.Arrange(result,r.Filter,r.Sort,r.Descending,r.Group);
        return new Reply(diagnostics.IsEmpty ? 0 : 5,diagnostics.IsEmpty ? "ok":"partial","Installed application update observations.",sorted) {
            Applications=new("WUA/DCAT + PackageManager + DisplayCatalog/FE3",local.Sid,graph.Plan.Scope,graph.ObservedAt,offline,
                sorted.Count,diagnostics.ToArray(),graph.Plan,local.ObservedAt,graph.ObservedAt) };
    }

    internal static ViewRow? Project(DcatGraph graph,CatalogNode[] roots,RegisteredPackage[] installed,string product,CatalogRegion region,
        MetadataObservation<DisplayProduct>? display,IReadOnlyList<CategoryObservation> observations,DateTimeOffset now,DateTimeOffset? localObservedAt=null,Version? platformVersion=null)
    {
        var family=installed[0].Identity.Family;
        var current=installed.Select(x=>x.Identity).Distinct().ToArray();
        var edges=graph.Edges.ToLookup(e=>e.Parent);
        HashSet<RevisionId> Descendants(CatalogNode root)
        {
            var seen=new HashSet<RevisionId>();
            var pending=new Stack<RevisionId>();
            pending.Push(root.Id);
            while(pending.TryPop(out var id))
                if(seen.Add(id)) foreach(var edge in edges[id]) pending.Push(edge.Child);
            return seen;
        }
        var paths=roots.ToDictionary(n=>n.Id,Descendants);
        var reached=paths.Values.SelectMany(ids=>ids).ToHashSet();
        string Key(RevisionId rev)=>OfferKey.Format(new(ApplicationCatalog.Service,rev.UpdateId,rev.Revision,graph.Sid,graph.Plan.Scope));
        var leaves=new List<MatchedLeaf>();
        var choices=new List<(PackageIdentityInfo Main,Fe3File File,CatalogNode Leaf,string Source,string Reason)>();
        var reasons=new SortedSet<string>(StringComparer.Ordinal);
        var qualifyingRoots=new Dictionary<RevisionId,HashSet<RevisionId>>();
        bool conflict=false;
        var rootGuids=roots.Select(n=>n.Id.UpdateId).ToHashSet();
        var catalogFiles=display?.Data.Files.Where(f=>ApplicationCatalog.Equal(f.Identity.Family,family)).ToArray() ?? [];
        var mapped=catalogFiles.Where(f=>rootGuids.Contains(f.Root)).ToArray();
        var fe3=observations.SelectMany(o=>o.Response.Data.Select(file=>(o.Category,File:file))).ToLookup(entry=>entry.File.Revision);
        foreach(var node in graph.Nodes.Where(n=>reached.Contains(n.Id) && !edges.Contains(n.Id))) {
            var matches=fe3[node.Id].ToArray();
            var files=matches.Select(entry=>entry.File).ToArray();
            var payload=files.FirstOrDefault(f=>f.ApplicabilityBlob!=null) ?? files.FirstOrDefault();
            var label=DcatIdentity.Read(node.Metadata);
            bool mismatch=payload!=null && (label.Conflict || label.Name!=null && !ApplicationCatalog.Equal(label.Name,payload.Identity.Name) ||
                label.Family!=null && !ApplicationCatalog.Equal(label.Family,payload.Identity.Family) ||
                files.Any(f=>f.Identity!=payload.Identity || f.Bytes!=payload.Bytes || f.Sha256!=payload.Sha256 || f.Framework!=payload.Framework ||
                    f.ApplicabilityConflict || f.ApplicabilityBlob is {} blob && !BundleApplicability.Equivalent(blob,payload.ApplicabilityBlob!,payload.Identity)));
            string evidence=mismatch ? "conflict" : payload==null ? "unknown" : "exact WUA/FE3";
            leaves.Add(new(node.Id,Key(node.Id),mismatch ? null : payload?.Identity,node.Metadata.Installed,node.Metadata.Downloaded,
                payload?.Bytes,payload?.Sha256,node.Metadata.MaxDownloadSize,evidence,payload?.Framework==true));
            if (mismatch) { conflict=true;reasons.Add("contradictory_exact_revision");continue; }
            if (payload==null || payload.Framework || !ApplicationCatalog.Equal(payload.Identity.Family,family)) continue;
            if (payload.Sha256?.Length!=64 || payload.Bytes is null or <=0) { reasons.Add("payload_digest_or_size_missing");continue; }
            var exactDisplay=catalogFiles.Where(f=>ApplicationCatalog.Equal(f.Identity.FullName,payload.Identity.FullName)).ToArray();
            if(exactDisplay.Any(f=>f.Hash!=null && !ApplicationCatalog.Equal(f.Hash,payload.Sha256) || f.Bytes!=null && f.Bytes!=payload.Bytes)) {
                conflict=true;reasons.Add("exact_digest_or_size_conflict");continue;
            }
            var nativeRules=BundleApplicability.Parse(payload.ApplicabilityBlob,payload.Identity);
            if(payload.ApplicabilityBlob!=null && nativeRules==null) { conflict=true;reasons.Add("invalid_exact_applicability");continue; }
            void Add(BundleApplicability rules,IEnumerable<RevisionId> sourceRoots,string source) {
                foreach(var registration in installed) {
                    var chosen=rules.Select(registration,platformVersion);
                    reasons.Add(chosen.Reason);conflict|=chosen.Conflict;
                    if(chosen.Package==null) continue;
                    choices.Add((chosen.Package,payload,node,source,chosen.Reason));
                    if (!qualifyingRoots.TryGetValue(node.Id,out var origins)) qualifyingRoots[node.Id]=origins=[];
                    origins.UnionWith(sourceRoots);
                }
            }
            if(exactDisplay.Length!=0) {
                foreach(var file in exactDisplay) {
                    var ancestors=roots.Where(root=>root.Id.UpdateId==file.Root && paths[root.Id].Contains(node.Id)).Select(root=>root.Id).ToArray();
                    if (ancestors.Length==0 || !matches.Any(entry=>entry.Category==file.Category)) { reasons.Add("root_or_category_mismatch");continue; }
                    if (file.Hash==null || file.Bytes==null) { reasons.Add("display_digest_or_size_missing");continue; }
                    var catalogRules=BundleApplicability.Parse(file.ApplicabilityBlob,file.Identity);
                    if (file.ApplicabilityBlob!=null && catalogRules==null || nativeRules!=null && catalogRules!=null && !nativeRules.Agrees(catalogRules)) {
                        conflict=true;reasons.Add("applicability_conflict");continue;
                    }
                    var members=file.Format.EndsWith("Bundle",StringComparison.OrdinalIgnoreCase) ? file.Members : [file.Identity];
                    var rules=nativeRules ?? catalogRules ?? new BundleApplicability(null,null,members.Select(m=>new BundleMember(m,null,[])).ToArray(),[]);
                    Add(rules,ancestors,"exact_display_and_fe3");
                }
            } else if (nativeRules?.PackageId!=null && ApplicationCatalog.Equal(label.Product,product) && label.Name!=null) {
                bool SameCategory(AppCategory c)=>ApplicationCatalog.Equal(c.Type,"Application") && c.Name.StartsWith(product+"-",StringComparison.OrdinalIgnoreCase) &&
                    matches.Any(entry=>entry.Category==c.Id);
                var origins=roots.Where(root=>paths[root.Id].Contains(node.Id) && ApplicationCatalog.Equal(DcatIdentity.Read(root.Metadata).Product,product) &&
                    (root.Metadata.Categories.Any(SameCategory) || node.Metadata.Categories.Any(SameCategory))).Select(root=>root.Id).ToArray();
                if(origins.Length!=0) Add(nativeRules,origins,"exact_fe3");
                else reasons.Add("native_product_category_unconfirmed");
            } else reasons.Add("exact_bundle_rules_missing");
        }
        var unique=choices.DistinctBy(c=>(c.Main.FullName,c.Leaf.Id,c.File.Identity.FullName)).ToArray();
        var staleSources=new List<string>();
        if (!FreshAt(graph.ObservedAt,now)) staleSources.Add("WUA");
        if (localObservedAt.HasValue && !FreshAt(localObservedAt.Value,now)) staleSources.Add("PackageManager");
        if (display!=null && (choices.Count==0 || choices.Any(c=>c.Source=="exact_display_and_fe3")) && !FreshAt(display.ObservedAt,now))
            staleSources.Add("DisplayCatalog");
        if (observations.Any(o=>!FreshAt(o.Response.ObservedAt,now))) staleSources.Add("FE3");
        bool stale=staleSources.Count>0;
        bool confirmed=!conflict&&!stale&&unique.Length==1 && current.Length==1;
        var choice=confirmed ? unique[0] : default;
        var available=confirmed ? choice.Main.Version : null;
        string? localVersion=current.Length==1 ? current[0].Version : null;
        string nativeState=roots.All(n=>n.Metadata.Installed==true) ? "Installed" : roots.All(n=>n.Metadata.Hidden==true) ? "Hidden" :
            roots.Any(n=>n.Metadata.Hidden==false && n.Metadata.Installed==false) ? "Offered" : "Unknown";
        var sourceRoots=confirmed ? roots.Where(n=>qualifyingRoots[choice.Leaf.Id].Contains(n.Id)).ToArray() : [];
        var applicable=sourceRoots.Where(n=>n.Metadata.Installed==false && n.Metadata.Hidden==false).ToArray();
        bool offer=applicable.Length!=0;
        var installRoots=applicable.Where(n=>n.Metadata.Deployment is "daInstallation" or "daOptionalInstallation").ToArray();
        if (confirmed && (Version.Parse(available!)<=Version.Parse(localVersion!) || choice.Leaf.Metadata.Installed==true ||
            sourceRoots.All(n=>n.Metadata.Hidden==true) || choice.Leaf.Metadata.Hidden==true)) return null;
        string confidence=conflict||unique.Length>1||current.Length!=1 ? "conflict" : stale ? "stale" : confirmed ? "confirmed" : "unknown";
        var latest=catalogFiles.Select(f=>Version.Parse(f.Identity.Version)).OrderDescending().FirstOrDefault()?.ToString();
        var details=new AppUpdateDetails(product,region.Market,region.Locale,display?.Data.Publication,graph.ObservedAt,display?.ObservedAt,
            observations.Count==0 ? null : observations.Min(o=>o.Response.ObservedAt),confirmed && choice.File.Identity.ResourceId=="~" ? choice.File.Identity.Version : null,
            latest,display?.Data.Notes,display?.Data.Publisher,confidence,null,roots.Select(n=>n.Id).ToArray(),graph.Edges.Where(e=>reached.Contains(e.Parent)).ToArray(),[..leaves]) {
                TargetMain=confirmed ? choice.Main : null,IdentitySource=confirmed ? choice.Source : null,
                SelectionReason=confirmed ? choice.Reason : string.Join(", ",reasons),StaleSources=[..staleSources],
                NativeState=nativeState,Registrations=current,InstallRootCached=installRoots.Length==1 ? installRoots[0].Metadata.Downloaded : null,Fe3Queries=observations.Select(o=>o.Evidence).OfType<Fe3QueryEvidence>().ToArray(),
                Categories=mapped.Select(f=>f.Category).Concat(observations.Select(o=>o.Category)).Distinct().Order().ToArray(),
                InstallOfferId=installRoots.Length==1 && choice.Leaf.Metadata.Installed==false ? Key(installRoots[0].Id) : null
            };
        return new(Key(confirmed ? choice.Leaf.Id : roots[0].Id),display?.Data.Title??current[0].Name,
            confirmed && offer && choice.Leaf.Metadata.Installed==false ? "Pending" : nativeState is "Installed" or "Hidden" ? nativeState : "Unknown","Applications","WUA/DCAT",
            Size:confirmed ? choice.File.Bytes : null, CurrentVersion:localVersion,AvailableVersion:available,Context:graph.Sid,
            Downloaded:confirmed ? choice.Leaf.Metadata.Downloaded : null,VersionSource:confidence) {
            Family=family,ProductId=product,Scope=graph.Plan.Scope,Role=confirmed ? "Content" : null,AppUpdate=details };
    }
}
