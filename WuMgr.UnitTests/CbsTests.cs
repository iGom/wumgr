using System.Text;
using WuMgr.Core.Management;

namespace WuMgr.UnitTests;
internal static class CbsTests
{
    public static Task Run()
    {
        const string id="Package_for_RollupFix~1234567890abcdef~amd64~~12.1.0.9";
        const string xml="""<assembly xmlns="urn:schemas-microsoft-com:asm.v3"><assemblyIdentity name="Package_for_RollupFix" version="12.1.0.9" processorArchitecture="amd64" publicKeyToken="1234567890abcdef" language="neutral"/><package identifier="KB12345"><update><package identifier="KB11111" integrate="hidden" /></update></package></assembly>""";
        using var file=new MemoryStream(Encoding.UTF8.GetBytes(xml));
        var m=CbsPackages.Manifest(id,file);
        string Candidate(CbsManifest x,int state=4)=>CbsMetadata.Project(id,state,4,new(id,state,4,true,"UpdateAgentLCU",null,null,null,null,1,[]),
            new("MUM",x),new()).Eligibility;
        if (!CbsPackages.ValidIdentity(id) || CbsPackages.ValidIdentity("../"+id) || m.Kb!="KB12345" || Candidate(m)!="candidate" ||
            Candidate(m with { Permanent=true })=="candidate" || Candidate(m with { ParentMatches=false })=="candidate" ||
            Candidate(m with { Family="SSU" })=="candidate" || Candidate(m with { Hidden=true })=="candidate" ||
            Enumerable.Range(0,8).Any(s=>s!=4 && Candidate(m,s)=="candidate") ||
            !CbsPackages.Restart(unchecked((int)0x80070BC2)) || !CbsPackages.Restart(3010) || CbsPackages.Restart(1))
            throw new Exception("CBS identity or state guard");
        var reboot=new Reply(0,"restart_required","Read CBS again after restart.",new { hResult=3010 },true);
        var ok=Reply.Ok(null);
        var offline=Reply.Unavailable("service_unavailable","Local WUA is offline");
        var partial=CbsPackages.WithInventoryReadback(reboot,ok,offline);
        var evidence=System.Text.Json.JsonSerializer.SerializeToElement(partial,OutputFormat.Json).GetProperty("data");
        if (partial.ExitCode!=5 || partial.Code!="servicing_inventory_partial" || !partial.RebootRequired ||
            evidence.GetProperty("servicing").GetProperty("hResult").GetInt32()!=3010 ||
            evidence.GetProperty("wuaLocalRefresh").GetProperty("code").GetString()!="service_unavailable" ||
            CbsPackages.WithInventoryReadback(reboot,ok,ok).Code!="restart_required" ||
            CbsPackages.WithInventoryReadback(new(5,"servicing_readback_failed","CBS readback incomplete"),offline,offline).Code!="servicing_readback_failed")
            throw new Exception("CBS outcome and post-servicing WUA evidence must remain independent");
        return Task.CompletedTask;
    }
}
