using System.Text.Json;
using System.Xml;
using WuMgr.Core.Applications;
using WuMgr.Core.Management;

namespace WuMgr.UnitTests;
internal static class CatalogUpdateTests
{
    private sealed record Sample(RevisionId[] Roots,CatalogNode[] Nodes,BundleEdge[] Edges);
    internal static Task Run()
    {
        string Read(string name)=>File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"fixtures","catalog",name));
        var sample=JsonSerializer.Deserialize<Sample>(Read("graph.json"),OutputFormat.Json)!;
        var now=DateTimeOffset.UtcNow;
        var plan=ApplicationCatalog.Plan(DcatOptions.All,false,false);
        var graph=new DcatGraph("S-1-5-21-1-2-3-1001",now,plan,sample.Roots,sample.Nodes,sample.Edges,[]);
        var root=sample.Nodes.Single(n=>sample.Roots.Contains(n.Id));
        string product=DcatIdentity.Read(root.Metadata).Product!;
        var display=CatalogMetadata.Display(Read("display.json"),product);
        var files=CatalogMetadata.Sync(Read("sync.xml"));
        var region=new CatalogRegion("GB","en-GB");
        var before=CatalogMetadata.Full("Microsoft.WindowsTerminal_1.24.11911.0_x64__8wekyb3d8bbwe")!;
        RegisteredPackage local=new(before,"publisher","Main",[]);
        ViewRow? Join(Fe3File[] fs,DisplayProduct? p=null,DateTimeOffset? stamp=null,RegisteredPackage? pkg=null)=>
            AppUpdates.Project(graph,[root],[pkg??local],product,region,new("DisplayCatalog","GB","en-GB",now,p??display),
                [new("FE3","GB","en-GB",stamp??now,fs)],now);
        var row=Join(files)!;
        static void Check(bool valid,string name) { if (!valid) throw new Exception(name); }
        Check(display.Files.Length==7 && files.Length==15 && files.Count(f=>sample.Nodes.Any(n=>n.Id==f.Revision))==3,"Observed product and exact joins");
        Check(row.State=="Pending" && row.AvailableVersion=="1.25.3131.0" && row.AppUpdate!.OfferedBundle=="3001.25.3131.0" &&
            row.AppUpdate.Leaves.Count(l=>l.Evidence=="exact WUA/FE3")==3 && row.Size==23807681,"Terminal bundle and main");
        var exact=files.Single(f=>f.Identity.Version==row.AppUpdate!.OfferedBundle);
        Check(Join(files.Where(f=>f!=exact).ToArray())!.AvailableVersion==null,"Never promote a catalog maximum");
        Check(Join(files.Select(f=>f==exact ? f with { Revision=f.Revision with { Revision=9 } } : f).ToArray())!.State=="Unknown","Wrong revision");
        Check(Join([..files,exact with { Sha256="different" }])!.State=="Unknown","Conflicting exact payload");
        Check(Join(files.Select(f=>f==exact ? f with { Sha256="different" } : f).ToArray())!.State=="Unknown","Digest disagreement");
        Check(Join(files,stamp:now.AddDays(-1))!.AppUpdate!.Confidence=="stale","Stale evidence");
        Check(Join(files,pkg:local with { Identity=before with { Version="2.0.0.0" } })==null,"No downgrade");
        Check(Join(files,pkg:local with { Identity=before with { Family="Example.Other_8wekyb3d8bbwe" } })!.AvailableVersion==null,"PFN conflict");
        foreach (string invalid in new[] {"<bad", "<!DOCTYPE r [<!ENTITY x 'bad'>]><r>&x;</r>"}) {
            try { CatalogMetadata.Sync(invalid); throw new Exception("Unsafe XML accepted"); } catch(XmlException) {}
        }
        try { CatalogMetadata.Display("{",product); throw new Exception("Invalid JSON accepted"); } catch(JsonException) {}
        Check(display.Files.All(f=>ulong.TryParse(f.PackedVersion,out _)),"Packed versions remain exact decimal strings");
        Check(ManagementSession.Check(new(ActionId.AppUpdates,Section.Applications) { Market="GB",Locale="en-GB",Cached=true })==null &&
            ManagementSession.Check(new(ActionId.AppUpdates,Section.Applications) { Locale="en" })!=null,"Catalog validation");
        using var xboxDoc=JsonDocument.Parse(Read("xbox-graph.json"));
        var xb=JsonSerializer.Deserialize<Sample>(xboxDoc.RootElement,OutputFormat.Json)!;
        graph=graph with { Roots=xb.Roots,Nodes=xb.Nodes,Edges=xb.Edges };
        root=graph.Nodes.Single(n=>graph.Roots.Contains(n.Id));
        product=DcatIdentity.Read(root.Metadata).Product!;
        var xp=CatalogMetadata.Display(Read("xbox-display.json"),product);
        var xf=xboxDoc.RootElement.GetProperty("fe3").EnumerateArray().Select(e=>new Fe3File(
            new(e.GetProperty("UpdateId").GetGuid(),e.GetProperty("Revision").GetInt32()),"",CatalogMetadata.Full(e.GetProperty("Identity").GetString())!,
            e.GetProperty("Size").GetInt64(),CatalogMetadata.Hash(e.GetProperty("Sha256").GetString()),e.GetProperty("IsFramework").GetBoolean(),e.GetProperty("IsMainPackage").GetBoolean())).ToArray();
        var xbox=local with { Identity=CatalogMetadata.Full("Microsoft.XboxIdentityProvider_12.130.2510.6003_x64__8wekyb3d8bbwe")! };
        var observed=Join(xf,xp,pkg:xbox)!;
        Check(xf.Length==21 && observed.AppUpdate!.Leaves.Count(l=>l.Evidence=="exact WUA/FE3")==5 &&
            observed.AvailableVersion=="12.130.16001.0" && observed.AppUpdate.LatestCatalogBundle!.StartsWith("2017.") &&
            observed.State=="Unknown","Xbox pre-transfer exact identity with unreported native visibility");
        return Task.CompletedTask;
    }
}
