using System.Text.Json;
using WuMgr.Cli;
using WuMgr.Core.Applications;
using WuMgr.Core.Management;

namespace WuMgr.UnitTests;

internal static class CapturedCatalogTests
{
    private sealed record ExactRow(string Id, string Title);
    private sealed record ExactCapture(DcatPlan Plan, ExactRow[] Rows);
    private static T Load<T>(string name) => JsonSerializer.Deserialize<T>(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"fixtures","stage06-owner",name)),OutputFormat.Json)!;
    private static void Expect(bool condition, string message)
    {
        if (!condition) throw new InvalidDataException(message);
    }
    private static (string,Func<Task>) Case(string name, Action check) => (name, () => { check(); return Task.CompletedTask; });
    private static DcatGraph Local => Load<DcatGraph>("local.json");
    private static DcatGraph Online => Load<DcatGraph>("online.json");
    private static PackageInventory Packages => Load<PackageInventory>("packages.json");
    private static ApplicationView View(DcatGraph graph, DcatOptions? selector = null) => new(graph.Sid, Packages, graph, selector);
    private static string Id(DcatGraph graph, RevisionId key) =>
        OfferKey.Format(new(graph.Plan.Service,key.UpdateId,key.Revision,graph.Sid,graph.Plan.Scope));

    internal static IEnumerable<(string Name, Func<Task> Run)> Cases()
    {
        yield return Case("Owner capture: raw mode preserves every WUA title, revision, category, resource, root and edge", () =>
        {
            foreach (var graph in new[] { Local, Online })
            {
                var report = View(graph).RawCatalog!;
                var expected = graph.Plan.Online ? new GraphCounts(14,55,44) : new GraphCounts(1,12,11);
                Expect(report.RawCounts == expected && report.Counts == expected,"raw cardinality");
                Expect(report.Roots.SequenceEqual(graph.Roots.Select(k => Id(graph,k))),"raw roots");
                Expect(report.Edges.Select(e => (e.Parent,e.Child)).SequenceEqual(graph.Edges.Select(e => (Id(graph,e.Parent),Id(graph,e.Child)))),"raw edges");
                Expect(report.Nodes.Select(n => n.Revision).SequenceEqual(graph.Nodes.Select(n => n.Id)) &&
                    report.Nodes.Select(n => n.Metadata).SequenceEqual(graph.Nodes.Select(n => n.Metadata)), "original WUA metadata");
            }
        });
        yield return Case("Owner capture: three R1 framework edges carry exact declarations from the x64 Main registration", () =>
        {
            var graph = View(Local).Catalog!;
            var parent = graph.Nodes.Single(n => n.Revision == ApplicationCatalog.Bundle);
            var main = Packages.Packages.Single(p => p.Identity.Family == ApplicationCatalog.Family && p.Kind == "Main");
            string[] expected = ["Microsoft.NET.Native.Framework.2.2_2.2.29512.0_x64__8wekyb3d8bbwe",
                "Microsoft.NET.Native.Runtime.2.2_2.2.28604.0_x64__8wekyb3d8bbwe","Microsoft.VCLibs.140.00_14.0.33519.0_x64__8wekyb3d8bbwe"];
            var edges = graph.Edges.Where(e => e.Parent == parent.Id && e.Relation == "Dependency").ToArray();
            Expect(edges.Length == 3 && main.Identity.Architecture == "x64","three direct edges from the captured bundle");
            foreach (var edge in edges)
            {
                var n = graph.Nodes.Single(n => n.Id == edge.Child);
                var d = edge.RegisteredDependencies.Single();
                Expect(expected.Contains(d.Identity.FullName) && main.Dependencies.Contains(d.Identity) && d.ParentFullName == main.Identity.FullName, "native declaration");
                Expect(n.Metadata.Title == n.ProductId+"-"+d.Identity.Name && n.Family == d.Identity.Family &&
                    n.PackageKind == "Framework" && n.Role == "Bundle" && n.AvailableVersion == null && n.PackageIdentity == null, "catalog vs registration identity");
            }
            Expect(edges.Select(e => e.RegisteredDependencies[0].Identity.FullName).ToHashSet().SetEquals(expected),"distinct observed dependencies");
        });
        yield return Case("Owner capture: PFN, product and category isolate Gaming Services and preserve shared dependency branches", () =>
        {
            var raw = Online;
            var a = View(raw, new([],Pfn:ApplicationCatalog.Family));
            var b = View(raw, new([],ProductId:ApplicationCatalog.Product.ToLowerInvariant()));
            var c = View(raw, new([ApplicationCatalog.Category]));
            var refLocal = View(Local).Catalog!;
            foreach (var view in new[] {a,b,c})
            {
                var graph = view.Catalog!;
                Expect(graph.Counts == new GraphCounts(1,12,11) && graph.RawCounts == new GraphCounts(14,55,44),"focus counts");
                Expect(graph.Roots.Single() == Id(raw,ApplicationCatalog.Install) && graph.Nodes.Select(n => n.Id).ToHashSet().SetEquals(refLocal.Nodes.Select(n => n.Id)),"isolated roots and closure");
                Expect(view.RawCatalog!.Edges.Count(e => e.Child == graph.Edges.First(e => e.Relation=="Dependency").Child)==2,"source retains both incoming edges");
            }
            Expect(a.DirectOffers().Select(n => n.Revision).ToHashSet().SetEquals([ApplicationCatalog.Install,ApplicationCatalog.Bundle,ApplicationCatalog.Content]) &&
                a.Catalog!.DirectMatches.SequenceEqual(b.Catalog!.DirectMatches) && c.Catalog!.DirectMatches.Length==1,"three product matches, one category-bearing root");
        });
        yield return Case("Owner capture: unrelated products receive evidence-based roles without inventing an offered version or architecture", () =>
        {
            var all = View(Online).RawCatalog!;
            var locals = View(Local).RawCatalog!;
            Expect(all.Nodes.Count(n => n.Role == "Unknown")==3 && locals.Nodes.Count(n => n.Role=="Unknown")==1,"three and one inconclusive leaves");
            Expect(all.Nodes.All(n => n.Metadata.Title == n.ProductId+"-"+n.PackageName && n.Family!=null && n.ProductEvidence!=null),"observed product labels and family correlations");
            var other = View(Online,new([],ProductId:"9NBLGGH4SVJT"));
            Expect(other.Catalog!.Counts==new GraphCounts(1,4,3) && other.DirectOffers().All(n => n.PackageKind=="Framework" && n.Family=="Microsoft.VCLibs.110.00.UWPDesktop_8wekyb3d8bbwe"),"non-R1 product lookup");
            Expect(other.DirectOffers().Count(n=>n.Role=="Content")==2 && other.DirectOffers().Any(n=>n.Role=="Install") && other.DirectOffers().Any(n=>n.Role=="Bundle"),"generic topology");
            Expect(all.Nodes.Where(n => n.ProductId!=ApplicationCatalog.Product).All(n=>n.AvailableVersion==null && n.PackageIdentity==null),"offer version and architecture not in WUA");
            Expect(all.Nodes.Where(n=>n.ProductId=="9NSTH9KHZDLQ").All(n=>n.CurrentVersion==null),"x86/x64 Xaml versions differ");
            Expect(all.Nodes.Where(n=>n.Role=="Unknown").All(n=>n.Metadata.Contents.Length==0),"empty leaves stay unresolved");
            Expect(locals.Nodes.Single(n=>n.Revision==ApplicationCatalog.Content).Metadata.Contents.Length==0,"no recovered R1 resources");
        });
        yield return Case("Owner capture: exact search with 52 WUA rows from 13 products yields one match and preserves all 52 in raw mode", () =>
        {
            var capture = Load<ExactCapture>("exact.json");
            var previous = Online;
            var rows = capture.Rows.ToDictionary(n=>n.Id,n=>n.Title);
            bool Returned(RevisionId k)=>rows.ContainsKey(Id(previous,k));
            // The exact command logged flat rows. Topology for their matching revisions is supplied by the separate online graph.
            var replay = previous with { Plan=capture.Plan, Roots=previous.Roots.Where(Returned).ToArray(),
                Nodes=previous.Nodes.Where(n=>Returned(n.Id)).ToArray(), Edges=previous.Edges.Where(e=>Returned(e.Parent)&&Returned(e.Child)).ToArray() };
            var v=View(replay);
            Expect(v.RawCatalog!.Nodes.Length==52 && v.RawCatalog.Nodes.All(n=>rows[n.Id]==n.Metadata.Title) && v.RawCatalog.Nodes.Select(n=>n.ProductId).Distinct().Count()==13,"exact captured rows");
            var match=v.DirectOffers().Single();
            Expect(match.Revision.UpdateId==Guid.Parse("0ff1150e-2bfc-44b8-b792-0140d0f503c8") && match.Revision.Revision==1 &&
                v.Catalog!.DirectMatches.Single()==match.Id && v.Catalog.Counts==new GraphCounts(1,4,3),"one exact direct match plus three graph descendants");
            var mismatch=View(replay,capture.Plan.Selector with { Revision=2 });
            Expect(mismatch.Catalog!.Nodes.Length==0 && mismatch.RawCatalog!.Nodes.Length==52,"absent revision never falls back to extra offers");
            var nested=View(previous,new([],UpdateId:ApplicationCatalog.Content.UpdateId,Revision:1));
            Expect(nested.Catalog!.Roots.Single()==Id(previous,ApplicationCatalog.Content) && nested.Catalog.Nodes.Length==1,"exact leaf does not acquire unrelated parents");
        });
        yield return Case("Cached CLI graph selectors and raw inspection keep the original native snapshot and query intact", () =>
        {
            var g=Online; var temp=Directory.CreateTempSubdirectory();
            try
            {
                string folder=Path.Combine(temp.FullName,"Applications",g.Sid);
                var store=new AppSnapshotStore<DcatGraph>(folder,"dcat.v1.json",g.Sid); store.Save(g,null);
                new AppSnapshotStore<PackageInventory>(folder,"packages.v1.json",g.Sid).Save(Packages,null);
                var generation=store.Read().Generation;
                var reader=new ApplicationReader(temp.FullName,g.Sid);
                Reply Run(params string[] args)
                {
                    var request=Arguments.Parse(args).Request!;
                    Expect(ManagementSession.Check(request)==null,"valid cached graph request");
                    return reader.Execute(request,null,default);
                }
                var result=Run("apps","graph","--cached","--product-id","9NBLGGH4SVJT");
                var focused=(CatalogReport)result.Data!;
                Expect(result.Applications?.FromSnapshot==true && result.Applications.DirectMatchCount==4 &&
                    focused.Plan.Selector.Pfn==ApplicationCatalog.Family && focused.Selector.ProductId=="9NBLGGH4SVJT","view selector vs acquired query");
                var raw=(CatalogReport)Run("apps","graph","--raw","--cached").Data!;
                Expect(raw.Counts==new GraphCounts(14,55,44) && Run("apps","show",focused.Roots[0],"--raw","--cached").ExitCode==0 &&
                    Run("apps","show",focused.Roots[0],"--cached").Code=="identity_missing","raw details for an extra root");
                Expect(store.Read().Generation==generation,"cached selection is read only");
            } finally { temp.Delete(true); }
        });
        yield return Case("Conflicting labels, unavailable registrations and ambiguous names do not assert a PFN, version or architecture", () =>
        {
            var g=Online; var source=g.Nodes[0];
            var conflicting = DcatIdentity.Read(source.Metadata with {Title="9ABCDE123456-Other.Name"});
            Expect(conflicting.Conflict && conflicting.Family==null && conflicting.Product==null,"application category conflict");
            var full=DcatIdentity.Read(source.Metadata with { Title="9ABCDE123456-Company.My-App_1.2.3.4_x86__ab12345678901", Categories=[] });
            Expect(full.Product=="9ABCDE123456" && full.Name=="Company.My-App" && full.Full?.Architecture=="x86","prefix separated from real full identity");
            var noPackages=new ApplicationView(g.Sid,null,g).RawCatalog!.Nodes.Single(n=>n.Revision==source.Id);
            Expect(noPackages.ProductId=="9NBLGGH4SVJT" && noPackages.Family==null && noPackages.PackageIdentity==null && noPackages.CurrentVersion==null,"no publisher from product title");
            var otherProduct=new CatalogNode(new(Guid.NewGuid(),1),source.Metadata with { Title="9ABCDE123456-Microsoft.VCLibs.110.00.UWPDesktop", Categories=[] });
            var collision=g with { Nodes=[..g.Nodes,otherProduct], Roots=[..g.Roots,otherProduct.Id] };
            Expect(View(collision).RawCatalog!.Nodes.Where(n=>n.PackageName=="Microsoft.VCLibs.110.00.UWPDesktop").All(n=>n.Family==null),
                "two products with one name cannot borrow a registered publisher");
            var empty=View(g,new([],ProductId:"9ABCDE123456")).Catalog!;
            Expect(empty.Counts==new GraphCounts(0,0,0) && empty.RawCounts.Nodes==55,"unknown product has no unrelated matches");
        });
        yield return Case("A registered parent's dependency resolves a duplicate package name and conflicting parents keep the family unknown", () =>
        {
            var g=Local; var inv=Packages; var main=inv.Packages.Single(p=>p.Kind=="Main");
            var real=main.Dependencies[0];
            var other=ApplicationCatalog.FullNameIn(real.FullName.Replace(real.PublisherId,"aa12345678901"))!;
            var extra=new RegisteredPackage(other,"fixture","Framework",[]);
            var root=g.Nodes.Single(n=>n.Id==ApplicationCatalog.Bundle);
            var target=g.Nodes.Single(n=>n.Metadata.Title.EndsWith(real.Name) && g.Edges.Contains(new BundleEdge(root.Id,n.Id)));
            var pack=inv with {Packages=[..inv.Packages,extra]};
            var direct= new ApplicationView(g.Sid,pack,g).RawCatalog!.Nodes.Single(n=>n.Revision==target.Id);
            Expect(direct.Family==real.Family && direct.IdentityEvidence!.Contains("dependency identity") && direct.PackageIdentity==null,"parent disambiguates registered publishers");
            var alternate=ApplicationCatalog.FullNameIn("Other.Parent_1.0.0.0_x64__aa12345678901")!;
            var secondParent=new CatalogNode(new(Guid.NewGuid(),1),root.Metadata with {Title=alternate.FullName,Categories=[]});
            var clash=g with {Nodes=[..g.Nodes,secondParent],Roots=[..g.Roots,secondParent.Id],Edges=[..g.Edges,new(secondParent.Id,target.Id)]};
            var extraParent=new RegisteredPackage(alternate,"fixture","Main",[other]);
            var unresolved=new ApplicationView(g.Sid,pack with {Packages=[..pack.Packages,extraParent]},clash).RawCatalog!.Nodes.Single(n=>n.Revision==target.Id);
            Expect(unresolved.Family==null && unresolved.PackageIdentity==null && unresolved.CurrentVersion==null,"two conflicting native families remain unresolved");
        });
    }
}
