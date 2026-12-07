using System.Text.Json;
using WuMgr.Core.Management;

namespace WuMgr.UnitTests;

internal static class MumxTests
{
    private sealed record Row(CbsNative Native,CbsRegistration Registration,string Format,string Expected);
    private sealed record Fixture(Row[] Rollups,CbsPackage Classic);
    internal static Task Run()
    {
        var f=JsonSerializer.Deserialize<Fixture>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"fixtures","cbs","owner-dec7.json")),OutputFormat.Json)!;
        foreach(var sample in f.Rollups)
        {
            var n=sample.Native;
            var manifest=sample.Format=="MUM" ? new CbsManifest(null,"LCU",true,false,false) : null;
            CbsPackage Read(CbsNative current,CbsFiles files,CbsRegistration registration)=>CbsMetadata.Project(n.Identity,n.State,n.Release,current,files,registration);
            var data=new CbsFiles(sample.Format,manifest);
            var result=Read(n,data,sample.Registration);
            if(result.Eligibility!=sample.Expected || result.Kb==null || result.InstallClient!=n.Client || result.RestartHint!=n.Restart)
                throw new Exception("Owner LCU metadata: "+result.Eligibility+" "+result.Problem);
            if(result.Eligibility!="candidate") continue;
            var unavailable=Read(n,new("unreadable",Error:"fixture access error"),sample.Registration);
            if(unavailable.Kb!=result.Kb || unavailable.Applicable!=true || unavailable.Eligibility=="candidate") throw new Exception("Lost native fields");
            if(Read(n with { Description="Fix for KB9999999" },data,sample.Registration).Eligibility!="metadata_conflict" ||
               Read(n with { Identity=n.Identity+"x" },data,sample.Registration).Eligibility!="metadata_conflict" ||
               Read(n with { Applicable=false },data,sample.Registration).Eligibility=="candidate" ||
               Read(n,data,sample.Registration with { Visibility=2 }).Eligibility=="candidate" ||
               Read(n,data,sample.Registration with { RebootPending=true }).Eligibility=="candidate" ||
               Read(n,data,sample.Registration with { CurrentState=null }).Eligibility=="candidate" ||
               Read(n with { Properties=[..n.Properties,new("Permanence","permanent",null)] },data,sample.Registration).Eligibility=="candidate" ||
               CbsPackages.SameCandidate(result,unavailable)) throw new Exception("CBS mutation guards");
        }
        var c=f.Classic;
        var classic=CbsMetadata.Project(c.Identity,4,c.ReleaseType,new(c.Identity,4,c.ReleaseType,true,c.InstallClient,null,null,null,null,1,[]),
            new("MUM",new(c.Kb,c.Family,true,false,false)),new());
        if(classic.Eligibility!="candidate" || classic.Kb!=c.Kb) throw new Exception("Owner classic .NET regression");
        return Task.CompletedTask;
    }
}
