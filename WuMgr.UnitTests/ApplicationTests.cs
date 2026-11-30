using System.Runtime.InteropServices;
using System.Text.Json;
using WuMgr.Cli;
using WuMgr.Core.Applications;
using WuMgr.Core.Management;

namespace WuMgr.UnitTests;

internal static class ApplicationTests
{
    private const string Sid = "S-1-5-21-1-2-3-1001";
    private static readonly DcatPlan Local = ApplicationCatalog.Plan(DcatOptions.All, true, false);
    private static readonly DateTimeOffset Time = DateTimeOffset.UnixEpoch;
    private sealed record Item(RevisionId Id, OfferMetadata Metadata) { internal List<Item> Children { get; } = []; }
    private sealed record Reference(string Family, string Product, Guid Category, string Version, int Revision, Guid Install,
        Guid Bundle, Guid Content, string[] Frameworks, string ArchiveResource, string BlockMapResource);
    private static Reference R1() => JsonSerializer.Deserialize<Reference>(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", "gaming-services-r1.json")), OutputFormat.Json)!;
    private static OfferMetadata Metadata(string title) => new(title, null, null, null, null, [], []);
    private static Item Sample(string title = "") => new(new(Guid.NewGuid(), 1), Metadata(title));
    private static DcatGraph Walk(Item[] roots, Func<Item,IEnumerable<Item>>? children = null, CancellationToken token = default) =>
        BundleGraph.Read(roots, x => x.Id, (x, _) => x.Metadata, children ?? (x => x.Children), Sid, Local, [], token);
    private static Request Parse(params string[] args) => Arguments.Parse(args).Request!;
    private static int ValidationExit(string[] args)
    {
        try { return ManagementSession.Check(Parse(args))?.ExitCode ?? 0; }
        catch (ArgumentException error) { return Reply.Error(error).ExitCode; }
    }
    private static void Check(bool ok) { if (!ok) throw new InvalidDataException("Unexpected application catalog result."); }
    private static void Throws<T>(Action run) where T : Exception
    {
        try { run(); } catch (T) { return; }
        throw new InvalidDataException("Expected " + typeof(T).Name);
    }
    private static RegisteredPackage Package(string full, string kind = "Main") =>
        new(ApplicationCatalog.FullNameIn(full)!, "fixture", kind, []);
    private static PackageInventory Inventory(params RegisteredPackage[] packages) => new(Sid, Time, packages, []);
    private static (string, Func<Task>) Case(string name, Action run) => (name, () => { run(); return Task.CompletedTask; });
    private static void Temporary(Action<string> run)
    {
        var dir = Directory.CreateTempSubdirectory();
        try { run(dir.FullName); } finally { dir.Delete(true); }
    }

    internal static IEnumerable<(string Name, Func<Task> Run)> Cases()
    {
        yield return Case("DCAT queries bind the fixed service, current user, exact revision and local or online mode", () =>
        {
            var r = R1();
            var req = Parse("apps","search","--update-id",r.Install.ToString(),"--revision","1","--local");
            var p = ApplicationCatalog.Plan(req.Apps, req.Local, req.Superseded);
            Check(!p.Online && p.Scope == "CurrentUserOnly" && p.IncludeSuperseded && p.Service == "855e8a7c-ecb4-4ca3-b045-1dfa50104289"
                && p.Criteria == $"UpdateID='{r.Install:D}' and RevisionNumber=1");
            var all = ApplicationCatalog.Plan(DcatOptions.All, false, false);
            Check(all.Online && !all.IncludeSuperseded && all.Criteria.Contains("IsInstalled=0") && all.Criteria.Contains("IsInstalled=1"));
            var dry = ManagementSession.Plan(req);
            Check(!JsonSerializer.SerializeToElement(dry.Data,OutputFormat.Json).GetProperty("transfersPayloads").GetBoolean());
        });
        yield return Case("Documented AppCategory aliases, known family and Product ID select the R1 category", () =>
        {
            var r = R1();
            foreach (var arg in new[] { ("--pfn",r.Family), ("--product-id",r.Product), ("--app-category",r.Category.ToString()) })
                Check(ApplicationCatalog.Plan(Parse("apps","search",arg.Item1,arg.Item2).Apps,true,false).Criteria == $"CategoryIDs contains '{r.Category:D}'");
            var extra = Guid.NewGuid();
            var query = ApplicationCatalog.Plan(Parse("apps","search","--category",extra.ToString(),"--app-category",r.Category.ToString(),"--category",extra.ToString()).Apps,false,false);
            Check(query.Criteria.Split(" or ").Length == 2 && query.Selector.Categories.Length == 2);
        });
        yield return Case("Conflicting selectors, invalid revisions and unmapped Store products report separate errors", () =>
        {
            var id = Guid.NewGuid().ToString();
            foreach (var args in new[] {new[]{"apps","search","--revision","1"}, ["apps","search","--category",id,"--update-id",id],
                ["apps","search","--pfn","bad' or IsInstalled=1"], ["apps","search","--cached"], ["apps","graph","--category",id,"--local"], ["apps","list","--cab"]})
                Check(ValidationExit(args) == 2);
            Throws<ArgumentException>(() => Parse("apps","search","--revision","-1"));
            Check(ManagementSession.Check(Parse("apps","search","--product-id","0UNKNOWN"))?.Code == "product_mapping_unknown");
        });
        yield return Case("Captured R1 install, bundle, content and three named framework dependencies project with evidence", () =>
        {
            var r = R1();
            Item Ref(Guid guid, string name) => new(new(guid,r.Revision), Metadata(name) with { Installed = true, Downloaded = true });
            var root = Ref(r.Install,"Gaming Services");
            var bundle = Ref(r.Bundle,"Gaming Services");
            var leaf = Ref(r.Content,"Gaming Services");
            root.Children.Add(bundle); bundle.Children.Add(leaf);
            // R1 records framework names but does not supply their update GUIDs.
            bundle.Children.AddRange(r.Frameworks.Select(n => Sample(n)));
            var packages = r.Frameworks.Select(n => Package(n + "_1.0.0.0_x64__8wekyb3d8bbwe","Framework")).ToArray();
            var graph = new ApplicationView(Sid,Inventory(packages),Walk([root])).Catalog!;
            Check(graph.Roots.Length == 1 && graph.Nodes.Length == 6 && graph.Edges.Length == 5);
            Check(graph.Nodes.Single(n => n.Revision.UpdateId == r.Content) is { Role:"Content", RoleEvidence:"R1 exact DCAT UpdateID and revision" } content &&
                content.ProductId == r.Product && content.Family == r.Family && content.AvailableVersion == r.Version);
            Check(graph.Nodes.Single(n => n.Revision.UpdateId == r.Install).Role == "Install" && graph.Nodes.Single(n => n.Revision.UpdateId == r.Bundle).Role == "Bundle");
            Check(graph.Edges.Count(e => e.Relation == "Dependency") == 3 && graph.Nodes.Count(n => n.PackageKind == "Framework" && n.Family != null) == 3);
        });
        yield return Case("CDN resource matches require the R1 content revision and delivery host; signatures stay outside snapshots", () =>
        {
            var r = R1(); var id = new RevisionId(r.Content, r.Revision);
            const string host = "https://tlu.dl.delivery.mp.microsoft.com/files/";
            var archive = ApplicationCatalog.DescribeUrl(id, host + r.ArchiveResource + "?P1=1800000000&P4=private-signature",false)!;
            var map = ApplicationCatalog.DescribeUrl(id, host + r.BlockMapResource,null)!;
            Check(archive.Kind == "AppxBundle" && archive.Expires?.ToUnixTimeSeconds() == 1800000000 && map.Kind == "WUBlockMap" &&
                !JsonSerializer.Serialize(archive).Contains("private-signature"));
            Check(ApplicationCatalog.DescribeUrl(id with { Revision=2 },host+r.ArchiveResource,null)?.Kind=="Unknown" &&
                ApplicationCatalog.DescribeUrl(id,"https://example.test/"+r.ArchiveResource,null)?.Kind=="Unknown" &&
                ApplicationCatalog.DescribeUrl(id,"file:///tmp/test",null)==null);
        });
        yield return Case("Traversal retains parent content, all incoming edges, shared roots and revisions and reports cycles", () =>
        {
            var a = Sample("A"); var b = Sample("B"); var shared = Sample("Shared");
            var newer = new Item(shared.Id with {Revision=2},shared.Metadata);
            a = a with { Metadata = a.Metadata with { Contents = [new("example.test","abc","Unknown","fixture",null,null)] } };
            a.Children.AddRange([b,shared]); b.Children.AddRange([shared,newer]); shared.Children.Add(a);
            var result = Walk([a,shared]);
            Check(result.Roots.Length==2 && result.Nodes.Length==4 && result.Edges.Length==5 && result.Issues.Any(i => i.Message.Contains("Cycle")));
        });
        yield return Case("Unbounded managed graph depth, a failed branch and cancellation preserve their distinct outcomes", () =>
        {
            var a=Sample(); var current=a; for(int i=0;i<2048;i++) { var n=Sample(); current.Children.Add(n); current=n; }
            Check(Walk([a]).Nodes.Length==2049);
            var other=Sample(); var partial=Walk([a,other], x => x.Id==a.Id ? throw new COMException("fixture COM error",unchecked((int)0x80004005)) : x.Children);
            Check(partial.Nodes.Length==2 && partial.Issues.Single().Update==a.Id);
            Throws<OperationCanceledException>(()=> Walk([a],token:new CancellationToken(true)));
        });
        yield return Case("Generic role evidence needs package identity and topology; ambiguous titles retain unknown identity", () =>
        {
            const string full="Example.App_2.0.0.0_x64__ab12345678901";
            var root=Sample(full); root = root with { Metadata=root.Metadata with { Deployment="daInstallation" } };
            var bundle=Sample(full); var leaf=Sample(full);
            leaf = leaf with { Metadata=leaf.Metadata with { Contents=[new("example.test","file","Unknown","WUA",null,null)] } };
            var unknown=Sample(full+" "+full);
            root.Children.Add(bundle); bundle.Children.Add(leaf); bundle.Children.Add(unknown);
            var view = new ApplicationView(Sid,null,Walk([root])).Catalog!;
            Check(view.Nodes.Single(n=>n.Revision==root.Id).Role=="Install" && view.Nodes.Single(n=>n.Revision==bundle.Id).Role=="Bundle" &&
                view.Nodes.Single(n=>n.Revision==leaf.Id).Role=="Content" && view.Nodes.All(n=>n.ProductId==null));
            Check(view.Nodes.Single(n=>n.Revision==unknown.Id) is { Role:"Unknown",Family:null } &&
                ApplicationCatalog.FullNameIn("Example.App_65536.0.0.0_x64__ab12345678901")==null);
        });
        yield return Case("Unknown PFN projection retains ancestors and dependencies and excludes unrelated siblings", () =>
        {
            var root=Sample(); var found=Sample("Example.App_2.0.0.0_x64__ab12345678901"); var dep=Sample("Other.Framework_ab12345678901"); var unrelated=Sample();
            root.Children.AddRange([unrelated,found]); found.Children.Add(dep);
            var plan=ApplicationCatalog.Plan(new([],Pfn:"Example.App_ab12345678901"),true,false);
            var view=new ApplicationView(Sid,null,Walk([root]) with { Plan=plan }).Catalog!;
            Check(view.Nodes.Length==3 && view.Edges.Length==2 && view.Nodes.All(n=>n.Revision!=unrelated.Id) &&
                view.Nodes.Single(n=>n.Revision==dep.Id).Family=="Other.Framework_ab12345678901");
        });
        yield return Case("Package versions respect architecture, resource identity and ambiguity across registrations", () =>
        {
            const string tail="__ab12345678901";
            var x64=Package("Example.App_1.0.0.0_x64"+tail);
            var x86=Package("Example.App_3.0.0.0_x86"+tail);
            var graph=Walk([Sample("Example.App_2.0.0.0_x64"+tail),Sample("Example.App_9.0.0.0_neutral_fr_ab12345678901")]);
            var view=new ApplicationView(Sid,Inventory(x64,x86),graph);
            Check(view.PackageRow(x64).AvailableVersion=="2.0.0.0" && view.PackageRow(x86).AvailableVersion==null);
            var second=Package("Example.App_1.1.0.0_x64"+tail);
            var ambiguous=new ApplicationView(Sid,Inventory(x64,second),graph);
            Check(ambiguous.Catalog!.Nodes.All(n=>n.CurrentVersion==null));
        });
        yield return Case("Application snapshots preserve generations, caller boundaries, full graph and schema", () => Temporary(path =>
        {
            var store=new AppSnapshotStore<DcatGraph>(path,"dcat.v1.json",Sid);
            var graph=Walk([Sample()]); store.Save(graph,null); var saved=store.Read();
            Check(saved.Value!.Nodes.Single().Id==graph.Nodes.Single().Id && saved.Generation!=null);
            store.Save(graph,saved.Generation); Throws<IOException>(()=>store.Save(graph,saved.Generation));
            Throws<InvalidDataException>(()=>new AppSnapshotStore<DcatGraph>(path,"dcat.v1.json","S-1-5-18").Read());
            var file=Path.Combine(path,"dcat.v1.json");
            File.WriteAllText(file,"{}"); Throws<InvalidDataException>(()=>store.Read());
            Check(!Directory.EnumerateFiles(path,"*.tmp").Any());
        }));
        yield return Case("Reader uses only managed snapshots for cached registrations, details, graph and context errors", () => Temporary(path =>
        {
            var reader=new ApplicationReader(path,Sid);
            Reply Read(ActionId op, params string[] ids)=>reader.Execute(new(op,Section.Applications){Cached=true,Ids=ids},null,default);
            Check(Read(ActionId.AppGraph).Code=="snapshot_missing");
            var folder=Path.Combine(path,"Applications",Sid);
            var package=Package("Example.App_1.0.0.0_x64__ab12345678901");
            new AppSnapshotStore<PackageInventory>(folder,"packages.v1.json",Sid).Save(Inventory(package),null);
            var node=Sample(); var child=Sample(); node.Children.Add(child);
            new AppSnapshotStore<DcatGraph>(folder,"dcat.v1.json",Sid).Save(Walk([node]),null);
            var list=Read(ActionId.List);
            var row=((IReadOnlyList<ViewRow>)list.Data!).Single();
            Check(list.Applications is { FromSnapshot:true, Count:1 } && list.Applications.PackageObservedAt==Time && list.Applications.CatalogObservedAt!=null);
            Check(Read(ActionId.Show,row.Id).ExitCode==0 && row.Id=="appx/"+Sid+"/"+package.Identity.FullName);
            Check(Read(ActionId.Show,row.Id.Replace(Sid,"S-1-5-18")).ExitCode==3 && Read(ActionId.Show,"bad").ExitCode==2);
            var graph=(CatalogReport)Read(ActionId.AppGraph).Data!;
            var detail=JsonSerializer.SerializeToElement(Read(ActionId.Show,graph.Roots.Single()).Data,OutputFormat.Json);
            Check(detail.GetProperty("relations").GetArrayLength()==1 && graph.Nodes.Length==2);
            Check(ManagementSession.Check(Parse("download",graph.Roots.Single()))?.Code=="stage08");
        }));
    }
}
