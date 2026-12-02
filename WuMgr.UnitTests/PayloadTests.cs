using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Xml.Linq;
using WuMgr.Cli;
using WuMgr.Core;
using WuMgr.Core.Applications;
using WuMgr.Core.Management;

namespace WuMgr.UnitTests;

internal static class PayloadTests
{
    private const string Sid = "S-1-5-21-10-20-30-1001";
    private static readonly UpdateIdentity Key = new(ApplicationCatalog.Service,ApplicationCatalog.Content.UpdateId,1,Sid,"CurrentUserOnly");
    private static readonly string Full = OfferKey.Format(Key);
    private static Request Parse(params string[] args) => Arguments.Parse(args).Request!;
    private static void Expect(bool value) { if (!value) throw new InvalidDataException("Payload assertion failed."); }
    private static void Refused(Action action)
    {
        try { action(); } catch (InvalidDataException) { return; }
        throw new Exception("Expected integrity failure.");
    }
    private static (string,Func<Task>) Case(string name, Action action) => (name,() => { action(); return Task.CompletedTask; });
    internal static IEnumerable<(string Name,Func<Task> Run)> Cases()
    {
        yield return Case("Unsupported WUA scope preserves the HRESULT through COM, operation and merged scopes",() =>
        {
            int hr = unchecked((int)0x80240045);
            var r = Reply.Error(new COMException("unsupported",hr));
            Expect(r.ExitCode == 4 && Reply.From(new(Outcome.Failed,[],HResult:hr)).Code == r.Code);
            var legs = new[]{ScopeObservation.Create(SearchAudience.MachineOnly,"S-1-5-18",Reply.Ok(null),0),
                ScopeObservation.Create(SearchAudience.CurrentUserOnly,"S-1-5-18",r,null,hr)};
            var both = ScopeObservation.Combined(legs,[]);
            Expect(both.ExitCode == 5 && both.Searches![1] is { Code:"unsupported_search_scope", Count:null, HResult:unchecked((int)0x80240045) });
        });
        yield return Case("Transfer, renewal, export and installation plans have independent effects",() =>
        {
            foreach (var (words,transfer,copy,force,install) in new (string[],bool,bool,bool,bool)[] {
                (["apps","download",Full],true,false,false,false), (["apps","download",Full,"--force"],true,false,true,false),
                (["apps","renew",Full,"--show-urls"],true,false,true,false), (["export",Full,"--out","archive","--no-network"],false,true,false,false),
                (["apps","install",Full],false,false,false,true), (["apps","install","--file","a.msix","--dependency","b.appx"],false,false,false,true) })
            {
                var req = Parse(words);
                var plan = ManagementSession.Plan(req);
                Expect(plan.ExitCode == 0);
                var data = JsonSerializer.SerializeToElement(plan.Data,OutputFormat.Json);
                Expect(data.GetProperty("transfersPayloads").GetBoolean()==transfer && data.GetProperty("copiesFromCache").GetBoolean()==copy &&
                    data.GetProperty("forcesDownload").GetBoolean()==force && data.GetProperty("installs").GetBoolean()==install);
            }
        });
        yield return Case("DCAT joint selection and offline rules reject ambiguous or network-dependent operations",() =>
        {
            foreach (var args in new string[][] {["renew",Full,"--no-network"],["apps","download",Full,"--no-network"],
                ["apps","export",Full],["apps","download",Full,"--show-urls"],
                ["download",Full,OfferKey.Format(Key with { Scope = "MachineOnly" })],
                ["apps","verify","--file","a.msix","--sha256","abc"],["apps","deploy","--file","a.msix","--no-network"]})
                Expect(ManagementSession.Check(Parse(args)) is { ExitCode:2 or 4 });
            var foreign = SessionIdentity.FromToken(Sid,"S-1-5-18",1,2,true,true);
            Expect(foreign.Guard(Parse("apps","deploy","--file","a.msix"))?.Code == "context_mismatch");
            Expect(foreign.Guard(Parse("renew",Full))?.ExitCode == 3);
            Expect(foreign.Guard(Parse("export",OfferKey.Format(Key with { Scope="MachineOnly" }),"--out","x")) == null);
        });
        yield return Case("Exact leaf resolution traverses cycles and ignores surplus products and revisions",() =>
        {
            var target = ApplicationCatalog.Content;
            var edges = new Dictionary<string,string[]> { ["extra"] = [], ["root"] = ["root","old","match"], ["old"]=[],["match"]=[] };
            RevisionId Id(string n) => n == "match" ? target : n == "old" ? target with { Revision=2 } :
                n == "root" ? ApplicationCatalog.Install : ApplicationCatalog.Bundle;
            Expect(PayloadOperations.FindExact(["extra","root"],target,Id,n=>edges[n],default) == "match");
            Expect(PayloadOperations.FindExact(["extra"],target,Id,n=>edges[n],default) == null);
            var plans = PayloadOperations.Plans(Key,null).ToArray();
            Expect(plans[0].Selector.Categories.Contains(ApplicationCatalog.Category) && plans.All(p=>!p.Online && p.Scope == Key.Scope));
        });
        yield return Case("Known R1 resources retain role and expiry while signed query material is discarded",() =>
        {
            var item = ApplicationCatalog.DescribeUrl(ApplicationCatalog.Content,"https://tlu.dl.delivery.mp.microsoft.com/files/b2b26bce-e375-489a-81dd-76bfd58c0357?P1=1795880349&P4=secret",false)!;
            Expect(item.Kind=="AppxBundle" && item.Expires?.ToUnixTimeSeconds()==1795880349 && !JsonSerializer.Serialize(item).Contains("secret"));
            Expect(ApplicationCatalog.DescribeUrl(ApplicationCatalog.Content,"https://dl.delivery.mp.microsoft.com/files/98a10cef-19fe-4791-b9d0-55a7b3937903",false)!.Kind=="WUBlockMap");
            Expect(ApplicationCatalog.DescribeUrl(ApplicationCatalog.Install,"https://example.invalid/opaque.phf",false)!.Kind=="PiecesHash");
        });
        yield return Case("Renewal compares the same resource and distinguishes fresh, shorter, expired and metadata-only responses",() =>
        {
            var now = DateTimeOffset.FromUnixTimeSeconds(1000);
            ResourceReading R(string id,long seconds,string kind="Unknown") =>
                new(new("cdn.invalid",id,kind,"unit fixture",now.AddSeconds(seconds),false),null);
            var before = new[]{R("a",10)};
            Expect(PayloadOperations.Renewal(before,[R("a",11)],now) == "extended_expiry");
            Expect(PayloadOperations.Renewal(before,[R("b",11)],now) == "new_signed_resource");
            Expect(PayloadOperations.Renewal(before,[R("a",10)],now) == "still_valid_same_expiry");
            Expect(PayloadOperations.Renewal(before,[R("a",5)],now) == "valid_shorter_expiry");
            Expect(PayloadOperations.Renewal(before,[R("a",-1),R("map",99,"WUBlockMap")],now) == "unconfirmed");
            var read = Parse("apps","urls",Full,"--show-urls","--no-network");
            Expect(ManagementSession.Check(read)==null && !ManagementSession.IsChange(read));
        });
        yield return Case("AppX manifest drives identity even with an opaque filename; known publisher yields Microsoft PFN",() =>
        {
            using var zip = Zip(new(){["AppxManifest.xml"]=Manifest,["AppxBlockMap.xml"]="<BlockMap/>"});
            var s = PackageInspection.Inspect(zip,"opaque");
            Expect(s is { Kind:"Package", SignaturePresent:false, Identity.Family:"Microsoft.GamingServices_8wekyb3d8bbwe" });
            Expect(s.Identity!.Version=="39.119.20001.0" && s.Identity.Architecture=="x64");
        });
        yield return Case("Bundle requires declared embedded members and rejects a missing or misleading manifest",() =>
        {
            const string bundle = """<Bundle xmlns="http://schemas.microsoft.com/appx/2013/bundle"><Identity Name="Test.App" Publisher="CN=Test" Version="1.2.3.4"/><Packages><Package FileName="app.appx"/></Packages></Bundle>""";
            using var valid = Zip(new(){["AppxMetadata/AppxBundleManifest.xml"]=bundle,["app.appx"]="member"});
            Expect(PackageInspection.Inspect(valid,"wrong.msix").Kind=="Bundle");
            using var missing = Zip(new(){["AppxMetadata/AppxBundleManifest.xml"]=bundle});
            Refused(()=>PackageInspection.Inspect(missing,"a.msixbundle"));
            using var traversal = Zip(new(){["../AppxManifest.xml"]=Manifest});
            Refused(()=>PackageInspection.Inspect(traversal,"package.appx"));
        });
        yield return Case("WU map verifies raw SHA-256 blocks, final partial block and FileId; metadata ZIP is never a package",() =>
        {
            byte[] data = [1,2,3,4,5];
            var map = External(data);
            using var raw = new MemoryStream(data);
            Expect(PackageInspection.VerifyBlocks(raw,map,default)==3);
            using var bad = new MemoryStream([1,2,9,4,5]); Refused(()=>PackageInspection.VerifyBlocks(bad,map,default));
            using var tail = new MemoryStream([..data,99]); Refused(()=>PackageInspection.VerifyBlocks(tail,map,default));
            map.Descendants(XName.Get("AppxBlockTable",PackageInspection.MapNamespace)).Single().SetAttributeValue("FileId","AAAA");
            Refused(()=>PackageInspection.VerifyBlocks(raw,map,default));
            using var zip = Zip(new(){["BlockMap.xml"]=map.ToString()});
            Expect(PackageInspection.Inspect(zip,"original.appxbundle").Kind=="WUBlockMapZip");
        });
        yield return Case("Internal block map and ZIP CRC cover uncompressed files and reject modified content",() =>
        {
            const string value = "original";
            string digest = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
            var map = $"""<BlockMap xmlns="http://schemas.microsoft.com/appx/2010/blockmap" HashMethod="http://www.w3.org/2001/04/xmlenc#sha256"><File Name="data" Size="8"><Block Hash="{digest}"/></File></BlockMap>""";
            using var good = Zip(new(){["data"]=value,["AppxBlockMap.xml"]=map});
            Expect(PackageBlockMap.Verify(good,default) == new ArchiveIntegrity(2,1,1));
            using var bad = Zip(new(){["data"]="tampered",["AppxBlockMap.xml"]=map});
            Refused(()=>PackageBlockMap.Verify(bad,default));
        });
        yield return Case("Cache export with only metadata or cancellation never publishes an archive",() =>
        {
            var root = Directory.CreateTempSubdirectory();
            try
            {
                var opts = new PayloadOptions { Directory = root.FullName };
                Refused(()=>PackageArchive.Export(Key,opts,null,[],d=>File.WriteAllText(Path.Combine(d,"BlockMap.xml"),External([1]).ToString()),default,readVolume:_=>new(true,AvailableBytes:65536)));
                Expect(!root.EnumerateFileSystemInfos().Any());
                using var cancel = new CancellationTokenSource();
                try { PackageArchive.Export(Key,opts,null,[],d=>cancel.Cancel(),cancel.Token,readVolume:_=>new(true,AvailableBytes:65536)); throw new Exception("Expected cancellation."); }
                catch (OperationCanceledException) { }
                Expect(!root.EnumerateFileSystemInfos().Any());
            }
            finally { root.Delete(true); }
        });
        yield return Case("Atomic archive publication deduplicates matching bytes and detects a corrupted earlier export",() =>
        {
            var root = Directory.CreateTempSubdirectory();
            try
            {
                byte[] bytes = [1,2,3]; string name="test.msix";
                var shape = new PackageShape("Package",new("Test","Example","Test_family","1.0.0.0","x64",""),true,true);
                var check = new PackageCheck(name,3,Convert.ToHexStringLower(SHA256.HashData(bytes)),shape,null,null,null,null,"unit fixture",0,[]);
                ArchiveResult Publish()
                {
                    string ready = root.CreateSubdirectory(Guid.NewGuid().ToString()).FullName;
                    File.WriteAllBytes(Path.Combine(ready,name),bytes);
                    return PackageArchive.Publish(ready,root.FullName,Key,[check],[],[],default);
                }
                var first = Publish(); Expect(!first.Reused && Publish().Reused);
                var changed = check with { Sha256 = new string('c',64) };
                try
                {
                    PackageArchive.Publish(root.CreateSubdirectory("alternative").FullName,root.FullName,Key,[changed],[],[],default);
                    throw new Exception("Expected conflict for another content hash at this revision.");
                }
                catch (ArchiveConflictException) { }
                File.WriteAllBytes(Path.Combine(first.Directory,name),[9,9,9]);
                try { Publish(); throw new Exception("Expected conflict."); } catch(IOException) { }
                Expect(File.ReadAllBytes(Path.Combine(first.Directory,name))[0]==9);
            }
            finally { root.Delete(true); }
        });
    }

    private const string Manifest = """<Package xmlns="http://schemas.microsoft.com/appx/manifest/foundation/windows10"><Identity Name="Microsoft.GamingServices" Publisher="CN=Microsoft Corporation, O=Microsoft Corporation, L=Redmond, S=Washington, C=US" Version="39.119.20001.0" ProcessorArchitecture="x64"/></Package>""";
    private static MemoryStream Zip(Dictionary<string,string> parts)
    {
        var result = new MemoryStream();
        using (var zip = new ZipArchive(result,ZipArchiveMode.Create,true))
        foreach (var (name,body) in parts)
        {
            using var s = zip.CreateEntry(name).Open(); s.Write(Encoding.UTF8.GetBytes(body));
        }
        result.Position=0; return result;
    }

    private static XDocument External(byte[] data)
    {
        XNamespace ns = PackageInspection.MapNamespace;
        return new(new XElement(ns+"Root",new XElement(ns+"AppxBlockTable",new XAttribute("DigestAlgorithm","SHA256"),
            new XAttribute("BlockSize",2),new XAttribute("FileId",Convert.ToBase64String(SHA1.HashData(data))),
            data.Chunk(2).Select(b=>new XElement(ns+"Block",new XAttribute("Hash",Convert.ToBase64String(SHA256.HashData(b))))))));
    }
}
