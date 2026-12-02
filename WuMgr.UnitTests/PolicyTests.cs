using System.Runtime.InteropServices;
using System.Text.Json;
using WuMgr.Cli;
using WuMgr.Core;
using WuMgr.Core.Applications;
using WuMgr.Core.Management;

namespace WuMgr.UnitTests;

internal static class PolicyTests
{
    private const string Family = "Microsoft.GamingServices_8wekyb3d8bbwe";
    private static void Expect(bool ok) { if (!ok) throw new InvalidDataException("Policy contract mismatch."); }
    private static (string,Func<Task>) Case(string name, Action run) => (name,() => { run(); return Task.CompletedTask; });
    private sealed class Memory : IPolicyAccess, IPolicyJournal
    {
        internal readonly Dictionary<PolicyTarget,PolicyValue> Values = [];
        internal readonly Dictionary<PolicyTarget,PolicyValue> Live = [];
        private readonly Dictionary<Guid,string> records = [];
        internal bool FailAfterWrite;
        internal int Writes;
        public PolicyValue Read(PolicyTarget t) => Values.GetValueOrDefault(t,PolicyValue.Missing);
        public PolicyValue? Projection(PolicyTarget t) => Live.GetValueOrDefault(t);
        public void Write(PolicyTarget t, PolicyValue v)
        {
            // The journal must be durable before the native provider is touched.
            Expect(List().Any(c => c.Steps.Any(s => s.Target == t && s.Status is "writing" or "restoring")));
            Values[t] = v;
            Writes++;
            if (FailAfterWrite) { FailAfterWrite = false; throw new UnauthorizedAccessException("Injected after-write failure."); }
        }
        public void Save(PolicyChange c) => records[c.Id] = JsonSerializer.Serialize(c);
        public PolicyChange Get(Guid id) => JsonSerializer.Deserialize<PolicyChange>(records[id])!;
        public IReadOnlyList<PolicyChange> List() => records.Keys.Select(Get).ToArray();
    }
    internal static IEnumerable<(string Name,Func<Task> Run)> Cases()
    {
        yield return Case("Device family plans validate exact PFNs and distinguish offer visibility",() =>
        {
            var r = Arguments.Parse(["policies","plan","pfn","block","--pfn",Family]).Request!;
            Expect(r.DryRun && r.Family == Family && !r.Apps.HasSelector && ManagementSession.Check(r) == null);
            Expect(ManagementSession.Check(r with { Family = Family + "' OR 1=1" })?.ExitCode == 2);
            Expect(ManagementSession.Check(r with { Family = null })?.ExitCode == 2);
            Expect(ManagementSession.Check(r with { Value = "39.119.20001.0" })?.ExitCode == 2);
            Expect(PolicyBridge.Address(Family) == "./Device/Vendor/MSFT/EnterpriseModernAppManagement/AppManagement/AppStore/" + Family + "/DoNotUpdate");
            var offer = new UpdateIdentity(ApplicationCatalog.Service,ApplicationCatalog.Content.UpdateId,1,"S-1-5-18","MachineOnly");
            var hide = Arguments.Parse(["apps","hide",OfferKey.Format(offer)]).Request!;
            Expect(PayloadCommands.Handles(hide) && ManagementSession.Check(hide) == null);
            Expect(ManagementSession.Check(hide with { Ids = [Family] })?.ExitCode == 2);
        });
        yield return Case("Store local GPO DWORDs, CSP integers and absence retain separate meanings",() =>
        {
            Expect(PolicyCatalog.Settings("store","allow",null)[0].Desired == PolicyValue.Number(4));
            Expect(PolicyCatalog.Settings("store","disable",null)[0].Desired == PolicyValue.Number(2));
            Expect(PolicyCatalog.Settings("store","default",null)[0].Desired == PolicyValue.Missing);
            Expect(PolicyCatalog.Settings("pfn","allow",Family)[0].Desired == PolicyValue.Number(0));
            Expect(PolicyCatalog.Settings("pfn","block",Family)[0].Desired == PolicyValue.Number(1));
        });
        yield return Case("Dry-run, write-ahead record, typed rollback and idempotent retry",() =>
        {
            var mem = new Memory();
            var tx = new PolicyTransaction(mem,mem);
            var settings = PolicyCatalog.Settings("au","scheduled/7/23",null);
            mem.Values[settings[0].Target] = new("ExpandString","%ORIGINAL%");
            var plan = tx.Plan("au",null,"A",settings);
            Expect(mem.Writes == 0 && mem.List().Count == 0);
            Expect(tx.Apply(plan).ExitCode == 0 && mem.Writes == 4);
            Expect(tx.Restore(mem.Get(plan.Id),"B",true).ExitCode == 0 && mem.Get(plan.Id).RestoreActor == null && mem.Writes == 4);
            Expect(tx.Restore(mem.Get(plan.Id),"B",false).ExitCode == 0 && mem.Writes == 8);
            Expect(mem.Read(settings[0].Target) == new PolicyValue("ExpandString","%ORIGINAL%") && mem.Read(settings[1].Target) == PolicyValue.Missing);
            Expect(tx.Restore(mem.Get(plan.Id),"B",false).ExitCode == 0 && mem.Writes == 8);
        });
        yield return Case("A write interrupted after native success remains recoverable across journal reload",() =>
        {
            var mem = new Memory { FailAfterWrite = true };
            var tx = new PolicyTransaction(mem,mem);
            var plan = tx.Plan("store",null,"A",PolicyCatalog.Settings("store","disable",null));
            Expect(tx.Apply(plan).ExitCode == 3 && mem.Get(plan.Id).Steps[0].Status == "writing");
            Expect(tx.Restore(mem.Get(plan.Id),"B",false).ExitCode == 0 && mem.Read(plan.Steps[0].Target) == PolicyValue.Missing);
        });
        yield return Case("External WSUS configuration or divergent HKLM projection blocks rollback",() =>
        {
            foreach (bool changeProjection in new[] { false,true })
            {
                var mem = new Memory();
                var tx = new PolicyTransaction(mem,mem);
                var plan = tx.Plan("wsus",null,"A",PolicyCatalog.Settings("wsus","https://wsus.example:8531/Path",null));
                var target = plan.Steps[0].Target;
                Expect(tx.Apply(plan).ExitCode == 0);
                var external = PolicyValue.Text("https://other.example");
                (changeProjection ? mem.Live : mem.Values)[target] = external;
                Expect(tx.Restore(mem.Get(plan.Id),"B",true).Code == "policy_conflict");
                Expect(tx.Restore(mem.Get(plan.Id),"B",false).Code == "policy_conflict");
                Expect((changeProjection ? mem.Live : mem.Values)[target] == external && mem.Writes == plan.Steps.Length);
            }
        });
        yield return Case("Page visibility edits retain unrelated hide and showonly entries",() =>
        {
            var hide = PolicyCatalog.Settings("hide-page","hide",null)[0];
            var show = PolicyCatalog.Settings("hide-page","default",null)[0];
            Expect(hide.Resolve(PolicyValue.Text("hide:bluetooth")) == PolicyValue.Text("hide:bluetooth;windowsupdate"));
            Expect(hide.Resolve(PolicyValue.Text("showonly:windowsupdate;bluetooth")) == PolicyValue.Text("showonly:bluetooth"));
            Expect(show.Resolve(PolicyValue.Text("hide:BLUETOOTH;WindowsUpdate")) == PolicyValue.Text("hide:BLUETOOTH"));
            var same = PolicyValue.Text("hide:WindowsUpdate;Other");
            Expect(hide.Resolve(same) == same);
        });
        yield return Case("SCM rollback restores start mode before restarting a stopped service",() =>
        {
            var mem = new Memory();
            var tx = new PolicyTransaction(mem,mem);
            var settings = PolicyCatalog.Settings("wu-service","disable",null);
            mem.Values[settings[0].Target] = PolicyValue.Text("Running");
            mem.Values[settings[1].Target] = PolicyValue.Number(2);
            var plan = tx.Plan("wu-service",null,"A",settings);
            Expect(plan.Steps.Select(s => s.Target.Name).SequenceEqual(new[] { "Status","StartType" }));
            Expect(tx.Apply(plan).ExitCode == 0 && tx.Restore(mem.Get(plan.Id),"A",false).ExitCode == 0);
            Expect(mem.Values[settings[0].Target].Data == "Running" && mem.Values[settings[1].Target].Data == "2");
        });
        yield return Case("No-op policy has no journal; provider failures preserve access and unavailable codes",() =>
        {
            var mem = new Memory();
            var tx = new PolicyTransaction(mem,mem);
            var plan = tx.Plan("store",null,"A",PolicyCatalog.Settings("store","default",null));
            Expect(tx.Apply(plan).ExitCode == 0 && mem.List().Count == 0 && mem.Writes == 0);
            Expect(PolicyControls.Error(new COMException("denied",unchecked((int)0x80041003))).ExitCode == 3);
            Expect(PolicyControls.Error(new COMException("missing class",unchecked((int)0x80041010))).ExitCode == 4);
        });
        yield return Case("Cache copy failure retains native HRESULT and leaves no published archive",() =>
        {
            var dir = Directory.CreateTempSubdirectory();
            try
            {
                var key = new UpdateIdentity(ApplicationCatalog.Service,ApplicationCatalog.Content.UpdateId,1,"S-1-5-18","CurrentUserOnly");
                try
                {
                    PackageArchive.Export(key,new() { Directory = dir.FullName },null,[],path =>
                    { Expect(Directory.Exists(path)); throw new UnauthorizedAccessException("Fixture"); },default,readVolume:_=>new(true,AvailableBytes:65536));
                    throw new InvalidDataException("Expected native copy failure.");
                }
                catch (CacheCopyException e) { Expect(e.InnerException?.HResult == unchecked((int)0x80070005)); }
                Expect(!dir.EnumerateFileSystemInfos().Any());
            }
            finally { dir.Delete(true); }
        });
    }
}
