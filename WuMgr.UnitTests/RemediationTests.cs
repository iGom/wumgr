using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using WuMgr.Core;
using WuMgr.Core.Applications;
using WuMgr.Core.Management;

namespace WuMgr.UnitTests;

internal static class RemediationTests
{
    private const string Sid = "S-1-5-21-1-2-3-1001";
    private static readonly UpdateIdentity Key = new(ApplicationCatalog.Service,ApplicationCatalog.Content.UpdateId,1,Sid,"CurrentUserOnly");
    private static void Check(bool value) { if (!value) throw new InvalidDataException("Unexpected regression result."); }
    private static (string Name,Func<Task> Run) Test(string name,Action run) => (name,() => { run(); return Task.CompletedTask; });
    private static void Temp(Action<string> run)
    {
        var dir = Directory.CreateTempSubdirectory();
        try { run(dir.FullName); } finally { dir.Delete(true); }
    }
    private sealed class Recorder : IProgress<UpdateProgress>
    {
        internal List<UpdateProgress> Events = [];
        public void Report(UpdateProgress update) => Events.Add(update);
    }
    internal static IEnumerable<(string Name,Func<Task> Run)> Cases()
    {
        yield return Test("13-r1-resource-metadata historical WUA capture through apps urls and snapshot serialization",() => Temp(directory =>
        {
            var bytes = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory,"fixtures","gaming-services-r1-captured-resources.json"));
            Check(Convert.ToHexStringLower(SHA256.HashData(bytes)) == "b48a62759ff3db32b3a9c49028c13bf8872e1fb320b8b3db38b4710c04c94ea3");
            using var doc = JsonDocument.Parse(bytes);
            var capture = doc.RootElement;
            var id = new RevisionId(capture.GetProperty("updateId").GetGuid(),capture.GetProperty("revision").GetInt32());
            Check(id == ApplicationCatalog.Content && capture.GetProperty("service").GetString() == ApplicationCatalog.Service);
            var readings = new List<ResourceReading>();
            foreach (var data in capture.GetProperty("downloadContents").EnumerateArray())
            {
                string url = data.GetProperty("url").GetString()!;
                var uri = new Uri(url);
                Check(data.GetProperty("isDeltaCompressedContent").ValueKind == JsonValueKind.Null);
                var reading = PayloadOperations.ProjectResource(id,url,null)!;
                var resource = reading.Resource;
                Check(reading.Url == null && resource.Delta == null && resource.Host == uri.Host &&
                    resource.PathFingerprint == Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(uri.AbsolutePath))) &&
                    resource.Kind == data.GetProperty("expectedKind").GetString() && resource.Resource == data.GetProperty("expectedResource").GetString());
                long? expiry = data.GetProperty("expectedExpiryUnix").ValueKind == JsonValueKind.Null ? null : data.GetProperty("expectedExpiryUnix").GetInt64();
                Check(resource.Expires?.ToUnixTimeSeconds() == expiry);
                foreach (var other in new[]{id with { Revision = 2 },id with { UpdateId = Guid.Empty }})
                    Check(PayloadOperations.ProjectResource(other,url,null)!.Resource.Kind == "Unknown");
                Check(PayloadOperations.ProjectResource(id,url.Replace(uri.Host,"unrelated.example"),null)!.Resource.Kind == "Unknown");
                readings.Add(reading);
            }
            static bool Complete(IEnumerable<ResourceReading> rows) => rows.Select(x=>x.Resource.Kind).Order().SequenceEqual(["AppxBundle","WUBlockMap"]);
            Check(Complete(readings) && !Complete(readings.Skip(1)));
            var snapshot = new AppSnapshotStore<ContentResource[]>(directory,"resources.json",Sid);
            snapshot.Save(readings.Select(x=>x.Resource).ToArray(),null);
            Check(snapshot.Read().Value!.SequenceEqual(readings.Select(x=>x.Resource)));
            string surfaces = JsonSerializer.Serialize(Reply.Ok(readings),OutputFormat.Pretty)+File.ReadAllText(Path.Combine(directory,"resources.json"))+string.Join('\n',AppLog.GetLog());
            foreach (string forbidden in new[]{"fixture-signature-not-valid","P4=","?P1=","/filestreamingservice/files/"}) Check(!surfaces.Contains(forbidden));
        }));
        yield return Test("FIX-02 bundle and main identities have independent versions",() =>
        {
            var expected = new ManifestIdentity("Terminal","Publisher","Terminal_p","3001.26.3133.0",null,null);
            var bundle = new PackageIdentityInfo("Terminal","Terminal_p","bundle","3001.26.3133.0","neutral","~","p");
            var main = bundle with { Version = "1.26.3133.0",Architecture = "x64",ResourceId = "" };
            Check(LocalDeployment.Matches(expected,true,bundle,"Publisher",true));
            Check(!LocalDeployment.Matches(expected,true,main,"Publisher",false) && !LocalDeployment.Matches(expected,true,bundle,"Other",true));
            Check(!LocalDeployment.Matches(expected,true,bundle with { Version=main.Version },"Publisher",true));
            Check(LocalDeployment.Matches(expected with {Version=main.Version,Architecture="x64"},false,main,"Publisher",false));
        });
        yield return Test("FIX-03 OPC ZIP segment decoding, path rejection and collision detection",() =>
        {
            Check(PackageBlockMap.Canonical("Assets/Notepad%2B%2B%20C++%25.ico",true) == "Assets/Notepad++ C++%.ico");
            Check(PackageBlockMap.Canonical("a%252B",true) == "a%2B" && PackageBlockMap.Canonical("a%2B",false) == "a%2B");
            foreach (string path in new[]{"%2f","%5c","%2e%2e/file","/root","bad%2","C:file"})
                try { PackageBlockMap.Canonical(path,true); throw new Exception("Accepted "+path); } catch (InvalidDataException) { }
            using var memory = new MemoryStream();
            using (var zip = new ZipArchive(memory,ZipArchiveMode.Create,true))
                foreach (var path in new[]{"a%2B","A+"}) zip.CreateEntry(path);
            try { PackageBlockMap.Verify(memory,default); throw new Exception("Expected ambiguous entry."); }
            catch (InvalidDataException e) { Check(e.Message.Contains("a%2B") && e.Message.Contains("A+")); }
        });
        yield return Test("FIX-04/05 global DCAT ordinals, two percentages and canceled native phase",() =>
        {
            var second = Key with { Revision = 2 };
            var progress = new Recorder();
            var result = PayloadOperations.RunSelection([Key,second],(key,step) =>
            {
                step.Move("Downloading","selected leaf",true);
                step.Report(new(1,50,1,50,"selected leaf"));
                if (key == Key) { step.Move("Reading metadata"); return Reply.Ok(key); }
                step.Move("Canceling"); return new Reply(130,"canceled","fixture");
            },default,progress,new Dictionary<string,string> { [OfferKey.Format(Key)] = "Selected row" });
            Check(progress.Events[0].Title == "Selected row" && progress.Events.Any(e=>e.Phase=="Resolving" && e.Revision==2 && e.Title.Contains(second.UpdateId.ToString())));
            var items = (List<PayloadItem>)result.Data!;
            Check(items.Count == 2 && items[0].Result.ExitCode == 0 && items[1].Phase == "Canceling" && items[1].NativeJobStarted && result.ExitCode == 130);
            Check(progress.Events.Any(p=>p.Revision==2 && p.Count==2 && p.Index==2 && p.Percent==75 && p.ItemPercent==50));
            Check(progress.Events[^1].Phase=="Canceled" && progress.Events[0].Phase=="Resolving");
            using var cancel = new CancellationTokenSource(); cancel.Cancel();
            var before = PayloadOperations.RunSelection([Key],(_,_)=>throw new Exception("unexpected native job"),cancel.Token,null);
            Check(before.ExitCode == 130 && !((List<PayloadItem>)before.Data!)[0].NativeJobStarted);
        });
        yield return Test("FIX-06/07/08 grouped layout preserves identities, typed order, missing values and History duplicates",() =>
        {
            ViewRow[] rows = [new("b","a","Installed",CurrentVersion:"10.0",Kind:"Bundle"),new("a","a","Installed",CurrentVersion:"2.0",Kind:"Bundle"),new("c","a","Installed")];
            var ordered = TableLayout.Sort(rows,"current",false).ToArray();
            Check(ordered.Select(r=>r.Id).SequenceEqual(["a","b","c"]) && TableLayout.Sort(rows,"current",true).First().Id=="b");
            var lines = TableLayout.Lines(ordered,"kind");
            Check(lines.Count==5 && lines[0].Record==null && lines[0].Count==2);
            var h = new MsUpdate { Title="Duplicate",State=MsUpdate.UpdateState.History,HResult=unchecked((int)0x80240034),UnmappedResultCode=0 };
            var history = InventoryView.Rows(new([],[h,h]),Section.History);
            Check(history.Count==2 && history[0].Id!=history[1].Id && history[0].Kind=="Unknown" && history[0].History!.UnmappedHex=="0x00000000" && history[0].History!.UnmappedDescription==null);
            Check(TableLayout.Columns(Section.History).Contains("date") && !TableLayout.Columns(Section.History).Contains("current"));
        });
        yield return Test("FIX-09 DISM explicit states and durable plan target",() =>
        {
            Check(ReservedStorage.State(0)=="disabled" && ReservedStorage.State(1)=="enabled");
            try { ReservedStorage.State(8); throw new Exception("Invalid state accepted"); } catch (InvalidDataException) { }
            var setting = PolicyCatalog.Settings("reserved-storage","enabled",null).Single();
            Check(setting.Target.Provider=="DISM" && setting.Desired==PolicyValue.Text("enabled") && PolicyCatalog.Validate("reserved-storage","default",null)!=null);
        });
        yield return Test("FIX-10 DO no network distinguished from aggregate WUA and neighboring restrictions",() =>
        {
            string Code(uint hr)=>Reply.Error(new COMException("test",unchecked((int)hr))).Code;
            Check(Code(0x80D03805)=="network_error" && Code(0x80240022)!="network_error" && Code(0x80D03804)!="network_error" && Code(0x80070005)=="access_denied");
        });
        yield return Test("FIX-11 quota preflight, real probe, native disk-full race and staging cleanup",() => Temp(dir =>
        {
            bool copied=false;
            var empty = new ExportPreparation();
            try { PackageArchive.Export(Key,new(){Directory=dir},null,[],_=>copied=true,default,empty,_=>new(true,AvailableBytes:0)); throw new Exception("Missing quota rejection"); }
            catch (DestinationException e) { Check(e.InnerException is NoDestinationSpace && !copied && empty.ProbeBytes==0 && empty.CleanupCompleted); }
            var low = new ExportPreparation();
            try { PackageArchive.Export(Key,new(){Directory=dir},null,[],_=>throw new COMException("race",unchecked((int)0x80070070)),
                default,low,_=>new(true,AvailableBytes:8192)); throw new Exception("Missing provider failure"); }
            catch (CacheCopyException e) { Check(Reply.Error(e.InnerException!).Code=="disk_full" && low.ProbeBytes==8192 && low.CleanupCompleted && !Directory.EnumerateFileSystemEntries(dir).Any()); }
        }));
        yield return Test("FIX-13 job notification skip and attempt are independent from scan exit",() =>
        {
            Check(UserNotice.Decide(true,false,3).Status=="skipped" && UserNotice.Decide(true,true,0).Status=="skipped" &&
                UserNotice.Decide(false,true,1).Status=="skipped" && UserNotice.Decide(true,true,1).Status=="attempted");
        });
        yield return Test("FIX-13 preserve the failing native phase and bind protocol activation to its workspace",() =>
        {
            var trace = new NoticeAttempt();
            trace.Step("protocol",() => { });
            try { trace.Step("Setting",() => { throw new COMException("Element not found",unchecked((int)0x80070490)); }); }
            catch (COMException ex)
            {
                var failed = trace.Failed(ex);
                Check(failed.Status=="failed" && failed.HResult=="0x80070490" && failed.Phase=="Setting" &&
                    failed.Phases!.Select(x=>x.Outcome).SequenceEqual(["completed","failed"]));
            }
            string route = UserNotice.WorkspaceKey("workspace A");
            Guid id = Guid.NewGuid();
            Check(route==UserNotice.WorkspaceKey("Workspace A") && route!=UserNotice.WorkspaceKey("workspace B"));
            Check(UserNotice.ParseRoute($"wumgr-jobs:history/{route}/{id:N}",out var key,out var nonce) && key==route && nonce==id);
            Check(!UserNotice.ParseRoute("wumgr-jobs:history/../other",out _,out _) && trace.Submitted(id).ActivationId==id.ToString("N"));
        });
        yield return Test("FIX-15 CopyFromCache active memberships, indeterminate role, and SID mismatch",() =>
        {
            var req = new Request(ActionId.Export,Section.Applications){Ids=[OfferKey.Format(Key)]};
            var user = SessionIdentity.FromToken(Sid,null,1,1,false,false) with { PowerUser=false };
            Check(user.ExportAccess(req)?.Code=="elevation_required" && (user with {ElevationType="Limited",Role="FilteredAdministrator"}).ExportAccess(req)?.ExitCode==3);
            Check((user with {PowerUser=true}).ExportAccess(req)==null && (user with {Administrator=true}).ExportAccess(req)==null &&
                (user with {PowerUser=null}).ExportAccess(req)==null && (user with {Administrator=true,InitiatingSid="S-1-5-18"}).ExportAccess(req)?.Code=="context_mismatch");
            Check(user.ExportAccess(req with {Action=ActionId.Download})==null);
        });
        yield return Test("FIX-16 clipboard serializes all ordered rows, multi-line TSV, JSON, full IDs and values",() =>
        {
            ViewRow[] rows=[new("b","hidden","Pending"),new("a","quoted\t\"value\"\nnext","Pending"),new("c","third","Pending")];
            var selection = new OfferSelection(displayOnly:true); selection.Add(rows[1]); selection.Add(rows[2]);
            var shown = TableLayout.Sort(rows.Where(r=>r.Id!="b"),"title",true).ToArray();
            string tsv = TableLayout.Export(Section.History,shown,false);
            Check(tsv.StartsWith("id\ttitle", StringComparison.Ordinal) && tsv.Contains("quoted\t\"\"value\"\"\nnext") && !tsv.Contains("hidden"));
            using var json = JsonDocument.Parse(TableLayout.Export(Section.History,shown.Where(r=>selection.Contains(r.Id)),true));
            Check(json.RootElement.EnumerateArray().Select(e=>e.GetProperty("id").GetString()).SequenceEqual(shown.Select(r=>r.Id)) && selection.Count==2);
        });
        yield return Test("FIX-07/17 reverse active field and consume modified mouse release only once",() =>
        {
            ViewRow[] rows = [new("b","B","done"),new("a","A","done")];
            var ascending = InventoryView.Arrange(rows,"","title",false);
            Check(ascending.Select(r=>r.Id).SequenceEqual(["a","b"]) &&
                InventoryView.Arrange(ascending,"","title",true).Select(r=>r.Id).SequenceEqual(["b","a"]));
            var click = new WuMgr.Tui.TableRangeGesture();
            click.Press("b",true,true);
            Check(click.Tracking && click.Release("b",out bool add) && add && click.ConsumeClick("b") && !click.ConsumeClick("b"));
            click.Press("b",true,false);
            Check(!click.Release("a",out _) && !click.ConsumeClick("a"));
            click.Press(null,true,false); Check(!click.Tracking);
            click.Press("a",false,true); Check(!click.Tracking);
        });
        yield return Test("FIX-17 stable ID anchor, sorted and filtered ranges, additive selection and non-selectable rows",() =>
        {
            ViewRow[] rows=[new("a","A",""),new("b","B",""),new("c","C",""),new("d","D","")];
            var selection=new OfferSelection(displayOnly:true); selection.Toggle(rows[0]);
            selection.Range(rows,"b",rows[2],false); Check(selection.Ids.ToHashSet().SetEquals(["a","b","c"]));
            selection.Range(rows.Reverse().ToArray(),"c",rows[1],false); Check(selection.Anchor=="a" && selection.Count==2);
            selection.Range(rows[2..],"c",rows[3],true); Check(selection.Anchor=="c" && selection.Count==4);
            var offers=new OfferSelection(); offers.Range(rows,null,rows[0],false); Check(offers.Count==0);
        });
        yield return Test("DCAT comparison independently controls exact selector, online and superseded flags",() =>
        {
            var selector = new DcatOptions([],Key.UpdateId,Key.Revision);
            var inherited = ApplicationCatalog.Plan(selector,true,false);
            var exclude = ApplicationCatalog.Plan(selector,true,false,true);
            Check(inherited.IncludeSuperseded && !exclude.IncludeSuperseded && exclude.Criteria == inherited.Criteria && !exclude.Online);
            Check(ApplicationCatalog.Plan(DcatOptions.All,false,true).IncludeSuperseded && !ApplicationCatalog.Plan(DcatOptions.All,false,false).IncludeSuperseded);
            Check(ManagementSession.Check(new(ActionId.Search,Section.Applications){Superseded=true,ExcludeSuperseded=true})?.ExitCode==2);
        });
        yield return Test("Native JSON settings, workspace translation, KB priorities and tool/hook definitions",() => Temp(dir =>
        {
            var w=new Workspace(dir); w.Set("group","1"); w.Set("language","fixture");
            File.WriteAllText(Path.Combine(dir,"translations.v1.json"),"""{"schemaVersion":1,"entries":{"fixture":{"section.updates":"Updates fixture"}}}""");
            File.WriteAllText(Path.Combine(dir,"kb-rules.v1.json"),"""{"schemaVersion":1,"entries":{"KB1":{"select":true,"blackList":true,"color":"Red"}}}""");
            File.WriteAllText(Path.Combine(dir,"tools.v1.json"),"""{"schemaVersion":1,"entries":[{"id":"hook/OnStart","name":"Start","directory":"Tools","command":"echo","silent":true}]}""");
            Check(w.Get("group")=="1" && w.Text("section.updates","fallback")=="Updates fixture" && w.Rules([new("r","t","Pending",KB:"KB1")])[0].Rule=="BlackList, Color=Red");
            Check(UserTools.Read(w).Single().Directory==Path.Combine(dir,"Tools"));
        }));
    }
}
