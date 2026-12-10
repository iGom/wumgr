using System.Net;
using System.Text;
using WuMgr.Core.Applications;

namespace WuMgr.UnitTests;
internal static class CatalogTransportTests
{
    private sealed class Handler(Func<HttpRequestMessage,CancellationToken,Task<HttpResponseMessage>> reply) : HttpMessageHandler
    {
        public int Calls;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token) {
            Calls++;
            return reply(request,token);
        }
    }
    internal static async Task Run()
    {
        var region=new CatalogRegion("GB","en-GB");
        var handler=new Handler(async (request,token)=>{
            var soap=await request.Content!.ReadAsStringAsync(token);
            if (request.RequestUri!.Scheme!="https" || request.RequestUri.AbsolutePath!="/ClientWebService/client.asmx" ||
                soap.Contains("GetExtendedUpdateInfo") || soap.Contains("/secured")) throw new Exception("Unexpected transfer endpoint");
            if (soap.Contains("SyncUpdates")) {
                var requestXml=CatalogMetadata.Xml(soap);
                foreach(var (name,count) in new[]{("InstalledNonLeafUpdateIDs",56),("OtherCachedUpdateIDs",556)})
                    if (CatalogMetadata.Named(requestXml,name).Single().Elements().Count(e=>e.Name.LocalName=="int")!=count) throw new Exception("Missing FE3 expansion IDs");
            }
            string xml=soap.Contains("GetCookie") ? "<GetCookieResult><Expiration>2030-01-01T00:00:00Z</Expiration><EncryptedData>fixture</EncryptedData></GetCookieResult>" :
                soap.Contains("SyncUpdates") && soap.Contains("OSArchitecture=AMD64") ? File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"fixtures","catalog","sync.xml")) :
                throw new Exception("Expected metadata-only SOAP");
            return new(HttpStatusCode.OK) { Content=new StringContent(xml,Encoding.UTF8,"application/xml") };
        });
        using var client=new HttpClient(handler);
        var category=new CatalogClient(client,region,"OSArchitecture=AMD64;");
        if ((await category.Category(Guid.NewGuid(),CancellationToken.None)).Files.Length!=15 || handler.Calls!=2) throw new Exception("Metadata query contract");
        var forbidden=new Handler((_,_)=>Task.FromResult(new HttpResponseMessage(HttpStatusCode.Forbidden)));
        using var denied=new HttpClient(forbidden);
        try { await new CatalogClient(denied,region,"").Product("ABCDEFGHIJKL",CancellationToken.None);throw new Exception("403 was accepted"); }
        catch(HttpRequestException e) when(e.StatusCode==HttpStatusCode.Forbidden && forbidden.Calls==1) {}
        var timeouts=new Handler((_,_)=>throw new TaskCanceledException("fixture timeout"));
        using var stalled=new HttpClient(timeouts);
        try { await new CatalogClient(stalled,region,"").Product("ABCDEFGHIJKL",CancellationToken.None); throw new Exception("Timeout was accepted"); }
        catch(TimeoutException) when(timeouts.Calls==2) {}
        using var stop=new CancellationTokenSource();
        stop.Cancel();
        try { await category.Category(Guid.NewGuid(),stop.Token);throw new Exception("Cancellation ignored"); } catch(OperationCanceledException) {}
        var now=DateTimeOffset.UtcNow;
        var packet=CatalogMetadata.Full("Example.Package_1.0.0.0_x64__abcdef1234567")!;
        var local=new PackageInventory("S-1-5-18",now,[new(packet,"Example","Main",[])],[]);
        var key=new RevisionId(Guid.NewGuid(),1);
        var graph=new DcatGraph(local.Sid,now,ApplicationCatalog.Plan(DcatOptions.All,true,false),[key],
            [new(key,new("ABCDEFGHIJKL-Example.Package",null,false,false,false,[],[]))],[],[]);
        var offline=await AppUpdates.Read(new(WuMgr.Core.Management.ActionId.AppUpdates) { Cached=true,Market="GB",Locale="en-GB" },
            Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString()),local,graph,[],CancellationToken.None,denied,"fixture");
        if (forbidden.Calls!=1 || offline.ExitCode!=5) throw new Exception("Offline lookup must report unavailable metadata without I/O to endpoints");
        var mismatch=await AppUpdates.Read(new(WuMgr.Core.Management.ActionId.AppUpdates) { Cached=true,Market="GB",Locale="en-GB" },
            Path.GetTempPath(),local,graph with { Sid="S-1-5-19" },[],CancellationToken.None,denied,"fixture");
        if (mismatch.Code!="snapshot_context_mismatch") throw new Exception("Cross-account snapshot accepted");
        var directory=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString());
        try {
            const string product="ABCDEFGHIJKL";
            string name=Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes("DisplayCatalog|applicable-v3|"+product+"|GB|en-GB")))+".json";
            var store=new AppSnapshotStore<MetadataObservation<DisplayProduct>>(directory,name,local.Sid);
            store.Save(new("DisplayCatalog","US","en-US",now,new(product,"untrusted title",null,null,null,[])) { Selector=product },null);
            var result=await AppUpdates.Read(new(WuMgr.Core.Management.ActionId.AppUpdates) { Cached=true,Market="GB",Locale="en-GB" },
                directory,local,graph,[],CancellationToken.None,denied,"fixture");
            if (result.ExitCode!=5 || result.Applications!.Issues.All(i=>!i.Message.Contains("Discarded")) ||
                ((IReadOnlyList<WuMgr.Core.Management.ViewRow>)result.Data!).Any(row=>row.Title=="untrusted title") || forbidden.Calls!=1)
                throw new Exception("Different-market evidence leaked into offline projection");
        } finally { if (Directory.Exists(directory)) Directory.Delete(directory,true); }
    }
}
