using System.Text.Json;
using WuMgr.Core.Applications;
using WuMgr.Core.Management;

namespace WuMgr.UnitTests;

internal static class BundleVariantTests
{
    internal static Task Run()
    {
        static void Check(bool ok,string description) { if(!ok) throw new InvalidDataException(description); }
        static JsonElement Rows(string file)=>JsonSerializer.Deserialize<JsonElement>(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"fixtures","catalog",file)));
        var os=new Version(10,0,26300,9974);
        foreach(var sample in Rows("cu01-variants.json").EnumerateArray()) {
            string id=sample.GetProperty("product").GetString()!;
            var file=CatalogMetadata.Full(sample.GetProperty("payload").GetString())!;
            var rules=BundleApplicability.Parse(sample.GetProperty("blob").GetRawText(),file)!;
            var main=rules.Members.First(m=>m.Package.Architecture=="x64" && m.Package.ResourceId=="").Package;
            var preference=id=="9NMPJ99VJBWV" ? "Full" : "Stub";
            var local=new RegisteredPackage(main,"publisher","Main",[]){IsStub=true,StubPreference=preference};
            var chosen=rules.Select(local,os);
            Check(chosen.Package?.Version==sample.GetProperty("expected").GetString(),id+" native variant");
            Check(rules.Select(local with {StubPreference=null},os).Package==null,id+" unknown native preference");
            Check(rules.Select(local,new Version(10,0,1000,0)).Package==null,id+" minimum platform");
        }
        foreach(var sample in Rows("cu04-applicability.json").EnumerateArray()) {
            T Get<T>(string key)=>sample.GetProperty(key).Deserialize<T>(OutputFormat.Json)!;
            var file=CatalogMetadata.Full(Get<string>("bundle"))!;
            var local=new RegisteredPackage(CatalogMetadata.Full(Get<string>("current"))!,"publisher","Main",[]){StubPreference="Full"};
            var category=new AppCategory(Get<Guid[]>("categories")[0],Get<string>("product")+"-"+file.Name,"Application");
            var root=new CatalogNode(Get<RevisionId>("root"),new(category.Name,"daInstallation",Get<string>("nativeState")=="Installed",false,false,[category],[]));
            var leaf=new CatalogNode(Get<RevisionId>("leaf"),root.Metadata with {Deployment="daNone"});
            var now=DateTimeOffset.UtcNow;
            var graph=new DcatGraph("S-1-5-21-1-2-3-1001",now,ApplicationCatalog.Plan(DcatOptions.All,false,false),[root.Id],[root,leaf],[new(root.Id,leaf.Id)],[]);
            var exact=new Fe3File(leaf.Id,Get<string>("numericId"),file,Get<long>("bytes"),Get<string>("sha256"),false,true) {
                ApplicabilityBlob=sample.GetProperty("blob").GetRawText()
            };
            ViewRow? Join(Fe3File f,Guid cat)=>AppUpdates.Project(graph,[root],[local],Get<string>("product"),new("GB","en-GB"),null,
                [new(cat,new("FE3","GB","en-GB",now,[f]))],now,now,os);
            var result=Join(exact,category.Id);
            if (local.Identity.Name=="Microsoft.GamingServices") Check(result==null,"Installed Gaming Services never becomes an upgrade");
            else Check(result?.AppUpdate is {IdentitySource:"exact_fe3",NativeState:"Offered",InstallOfferId:not null} && result.AvailableVersion==
                (local.Identity.Name=="Microsoft.GamingApp" ? "2701.1001.36.0" : "1.26102.184.0"),"Owner FE3 applicability "+file.Name);
            Check(Join(exact,Guid.NewGuid())?.AvailableVersion==null,"Foreign category");
            Check(Join(exact with {Revision=leaf.Id with {Revision=2}},category.Id)?.AvailableVersion==null,"Foreign revision");
            Check(Join(exact with {ApplicabilityBlob=null},category.Id)?.AvailableVersion==null,"Missing FE3 rules");
        }
        return Task.CompletedTask;
    }
}
