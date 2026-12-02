using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text.Json;
using WuMgr.Core;
using WuMgr.Core.Applications;
using WuMgr.Core.Management;

namespace WuMgr.UnitTests;

internal static class HardeningTests
{
    private static void Check(bool ok) { if (!ok) throw new InvalidDataException("Unexpected Stage 10 result."); }
    private static (string,Func<Task>) Test(string name,Action test) => (name,() => { test(); return Task.CompletedTask; });
    private static Exception Sharing() => new COMException("controlled sharing violation",PolicyErrors.SharingViolation);
    private sealed class State : IPolicyAccess, IPolicyJournal
    {
        internal Dictionary<PolicyTarget,PolicyValue> Values = [];
        internal Dictionary<PolicyTarget,PolicyValue> Live = [];
        internal List<string> Changes = [];
        public string Saved = "";
        public Action? Before, After;
        public PolicyValue Read(PolicyTarget t) => Values.GetValueOrDefault(t,PolicyValue.Missing);
        public PolicyValue? Projection(PolicyTarget t) => Live.GetValueOrDefault(t);
        public void Write(PolicyTarget t,PolicyValue v)
        {
            Check(Get(Guid.Empty).Steps.Any(s => s.Target == t && s.Status is "writing" or "restoring"));
            Before?.Invoke(); Values[t] = v; Changes.Add(t.Name); After?.Invoke();
        }
        public void Save(PolicyChange change) => Saved = JsonSerializer.Serialize(change);
        public PolicyChange Get(Guid id) => JsonSerializer.Deserialize<PolicyChange>(Saved)!;
        public IReadOnlyList<PolicyChange> List() => Saved == "" ? [] : [Get(Guid.Empty)];
    }
    private static PolicyChange Store(PolicyTransaction tx) => tx.Plan("store",null,"owner",PolicyCatalog.Settings("store","disable",null));
    internal static IEnumerable<(string Name, Func<Task> Run)> Cases()
    {
        yield return Test("LocalGPO retries a before-write sharing error, retains history and clears last HRESULT",() =>
        {
            var s=new State(); int delays=0;
            var tx=new PolicyTransaction(s,s,_=>delays++);
            var plan=Store(tx);
            s.Before=()=> { s.Before=null; throw Sharing(); };
            Check(tx.Apply(plan).ExitCode==0 && s.Changes.Count==1 && delays==1);
            var step=s.Get(plan.Id).Steps.Single();
            Check(step.HResult==null && step.LastOutcome=="applied" && step.Failures.Single().HResult==PolicyErrors.SharingViolation);
        });
        yield return Test("After-write sharing is reconciled without a duplicate native write in either direction",() =>
        {
            var s=new State(); var tx=new PolicyTransaction(s,s,_=>{}); var plan=Store(tx);
            s.After=()=>throw Sharing();
            Check(tx.Apply(plan).ExitCode==0 && tx.Restore(s.Get(plan.Id),"owner",false).ExitCode==0);
            var step=s.Get(plan.Id).Steps[0];
            Check(step.Failures.Count==2 && s.Changes.Count==2 && step.LastOutcome=="restored" && step.HResult==null);
        });
        yield return Test("CAS after sharing protects external configured values and HKLM projections",() =>
        {
            foreach(bool restore in new[]{false,true}) foreach(bool live in new[]{false,true})
            {
                var s=new State(); var target=PolicyCatalog.Settings("store","disable",null)[0].Target;
                var tx=new PolicyTransaction(s,s,_=>(live?s.Live:s.Values)[target]=PolicyValue.Number(77)); var plan=Store(tx);
                if(restore) Check(tx.Apply(plan).ExitCode==0);
                s.Before=()=>throw Sharing();
                var r=restore ? tx.Restore(s.Get(plan.Id),"owner",false) : tx.Apply(plan);
                var step=s.Get(plan.Id).Steps[0];
                Check(r.Code=="policy_conflict" && (live?s.Live:s.Values)[target]==PolicyValue.Number(77));
                Check(step.Failures.Select(x=>x.Code).Last()=="policy_conflict" && step.Failures.First().HResult==PolicyErrors.SharingViolation);
            }
        });
        yield return Test("Three attempts only for LocalGPO sharing, one for SCM and other HRESULTs",() =>
        {
            foreach(var (provider,error,expected) in new[]{("LocalGPO",Sharing(),3),("SCM",Sharing(),1),("LocalGPO",(Exception)new UnauthorizedAccessException(),1)})
            {
                int calls=0; var s=new State(); var tx=new PolicyTransaction(s,s,_=>{});
                var p=tx.Plan("fixture",null,"A",[new(new(provider,"fixture","marker"),PolicyValue.Number(1))]);
                s.Before=()=>{ calls++; throw error; };
                Check(tx.Apply(p).ExitCode!=0 && calls==expected && s.Get(p.Id).Steps[0].Failures.Count==expected);
            }
        });
        yield return Test("Persisted writing and restoring recover on either side of the provider call",() =>
        {
            foreach(string status in new[]{"writing","restoring"}) foreach(bool desired in new[]{false,true})
            {
                var s=new State(); var tx=new PolicyTransaction(s,s); var p=Store(tx); var step=p.Steps[0];
                p.Status="incomplete"; step.Status=status; s.Values[step.Target]=desired?step.Desired:step.Before; s.Save(p);
                Check(tx.Restore(s.Get(p.Id),"B",true).ExitCode==0 && s.Get(p.Id).Status=="incomplete");
                Check(tx.Restore(s.Get(p.Id),"B",false).ExitCode==0 && tx.Restore(s.Get(p.Id),"B",false).ExitCode==0);
                Check(s.Changes.Count==(desired?1:0) && s.Read(step.Target)==step.Before && s.Get(p.Id).Status=="restored");
            }
        });
        yield return Test("WSUS reverse rollback resumes at WUStatusServer without redoing UseWUServer",() =>
        {
            var s=new State(); var tx=new PolicyTransaction(s,s,_=>{}); var p=tx.Plan("wsus",null,"A",PolicyCatalog.Settings("wsus","http://127.0.0.1:18530",null));
            Check(tx.Apply(p).ExitCode==0); s.Changes.Clear(); s.Before=()=>{ if(s.Changes.Count==1) throw Sharing(); };
            Check(tx.Restore(s.Get(p.Id),"B",false).Code=="partial" && s.Get(p.Id).Steps[1].Status=="restoring");
            s.Before=null;
            Check(tx.Restore(s.Get(p.Id),"B",false).ExitCode==0 && s.Changes.SequenceEqual(new[]{"UseWUServer","WUStatusServer","WUServer"}));
            Check(s.Get(p.Id).Steps[1].Failures.Count==3);
        });
        yield return Test("Nested SCM Win32 access denial and legacy stale HRESULT retain their provenance",() =>
        {
            var native=new Win32Exception(5); var e=new InvalidOperationException("SCM",native);
            Check(PolicyErrors.Decode(e)==(unchecked((int)0x80070005),5) && PolicyControls.Error(e).ExitCode==3);
            var s=new State(); var p=Store(new(s,s)); var step=p.Steps[0];
            step.Status="restored"; step.HResult=PolicyErrors.SharingViolation;
            MachinePolicyJournal.ImportLegacy(step,p.Updated); MachinePolicyJournal.ImportLegacy(step,p.Updated);
            Check(step.Failures.Single().Operation=="legacy" && step.HResult==null && step.LastOutcome=="restored");
        });
        yield return Test("A concurrent policy writer returns busy without entering its critical section",() =>
        {
            using var entered=new ManualResetEventSlim(); using var release=new ManualResetEventSlim();
            int result=0; var owner=new Thread(()=>result=OperationGate.WithMutationLease(()=>{ entered.Set(); return release.Wait(5000)?1:0; },-1));
            owner.Start();
            try { Check(entered.Wait(5000)); Check(OperationGate.WithMutationLease(()=>123,6)==6); }
            finally { release.Set(); owner.Join(); }
            Check(result==1 && OperationGate.WithMutationLease(()=>0,6)==0);
        });
        yield return Test("Canceling item two preserves the first completed result and skips item three",() =>
        {
            using var stop=new CancellationTokenSource(); var ids=Enumerable.Range(1,3).Select(n=>new UpdateIdentity(ApplicationCatalog.Service,Guid.Empty,n,"S-1-5-18","MachineOnly"));
            var r=PayloadOperations.RunSelection(ids,k=>{ if(k.Revision==1) return Reply.Ok(k); stop.Cancel(); throw new OperationCanceledException(stop.Token); },stop.Token);
            Check(r.ExitCode==130 && ((List<PayloadItem>)r.Data!).Select(x=>x.Result.ExitCode).SequenceEqual(new[]{0,130}));
        });
        yield return Test("Renew matches exact CDN paths and excludes metadata, delta and expired observations",() =>
        {
            var id=new RevisionId(Guid.Empty,1); var now=DateTimeOffset.FromUnixTimeSeconds(50);
            ResourceReading R(string path,int expiry)=>new(ApplicationCatalog.DescribeUrl(id,"https://example.org/"+path+"?P1="+expiry+"&P4=hidden",false)!,null);
            Check(R("x/a.MSIX",15).Resource.Kind=="PackageCandidate" && R("a.MSIXBUNDLE",10).Resource.Kind=="BundleCandidate");
            Check(R("a.msix.blockmap.xml",15).Resource.Kind=="BlockMapCandidate");
            Check(PayloadOperations.Renewal([R("x/a",10)],[R("y/a",100)],now)=="new_signed_resource");
            Check(PayloadOperations.Renewal([R("x/a",10)],[R("x/a",100)],now)=="extended_expiry");
            Check(PayloadOperations.Renewal([],[R("a.msix.blockmap",999),R("x/a",49)],now)=="unconfirmed");
        });
        yield return Test("Destination creation failure occurs before any cache copy",() =>
        {
            var file=Path.GetTempFileName(); bool copied=false;
            try
            {
                var key=new UpdateIdentity(ApplicationCatalog.Service,Guid.Empty,1,"S-1-5-18","MachineOnly");
                try { PackageArchive.Export(key,new(){Directory=file},null,[],_=>copied=true,default,readVolume:_=>new(true,AvailableBytes:65536)); throw new Exception("Expected destination failure."); }
                catch(DestinationException e) { Check(!copied && e.InnerException is IOException); }
            }
            finally { File.Delete(file); }
        });
        yield return Test("Disk, network and unavailable service failures retain the original HRESULT",() =>
        {
            foreach(var (hr,code) in new[]{(0x80070070u,"disk_full"),(0x80072ee7u,"network_error"),(0x80070422u,"service_unavailable")})
            {
                var r=Reply.Error(new COMException("fixture",unchecked((int)hr))); Check(r.Code==code && JsonSerializer.Serialize(r.Data).Contains($"{hr:X8}"));
            }
        });
    }
}
