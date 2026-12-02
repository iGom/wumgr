using System.Text.Json;
using System.Security.Principal;
using WuMgr.Cli;
using WuMgr.Core;
using WuMgr.Core.Applications;
using WuMgr.Core.Management;
using Windows.Management.Deployment;

namespace WuMgr.UnitTests;

internal static class ScopeTests
{
    private const string Actor = "S-1-5-21-10-20-30-1001";
    private const string Other = "S-1-5-21-10-20-30-1002";
    private static Request Parse(params string[] args) => Arguments.Parse(args).Request!;
    private static void Check(bool correct) { if (!correct) throw new InvalidDataException("Scope contract mismatch."); }
    private static (string, Func<Task>) Case(string name, Action check) => (name, () => { check(); return Task.CompletedTask; });

    internal static IEnumerable<(string Name, Func<Task> Run)> Cases()
    {
        yield return Case("Scope defaults preserve existing WUA and current DCAT behaviour", () =>
        {
            Check(SearchAudiences.Expand(null, false).Single() == SearchAudience.Default);
            Check(SearchAudiences.Expand(null, true).Single() == SearchAudience.CurrentUserOnly);
            Check(Parse("context").Action == ActionId.Context);
        });
        yield return Case("Both expands to two independent requests with one native value each", () =>
        {
            var r = Parse("apps", "search", "--scope", "both", "--local", "--dry-run");
            var plans = JsonSerializer.SerializeToElement(ManagementSession.Plan(r).Data, OutputFormat.Json).GetProperty("plans");
            Check(plans.GetArrayLength() == 2 && plans[0].GetProperty("scope").GetString() == "MachineOnly" &&
                plans[1].GetProperty("scope").GetString() == "CurrentUserOnly" && !plans[1].GetProperty("online").GetBoolean());
            Check(SearchAudiences.Expand(Parse("updates","search","--scope","both").Audience,false)
                .SequenceEqual([SearchAudience.MachineOnly,SearchAudience.CurrentUserOnly]));
        });
        yield return Case("Session initialization requests Query and Duplicate on the token used for role checks", () =>
        {
            // Stop at the native boundary. The supplied opener never obtains an OS handle.
            TokenAccessLevels? requested = null;
            var stop = new InvalidOperationException("Token open intercepted by the unit test.");
            try
            {
                SessionIdentity.Read(null, access => { requested = access; throw stop; });
            }
            catch (InvalidOperationException e) when (ReferenceEquals(e, stop)) { }
            Check(requested == (TokenAccessLevels.Query | TokenAccessLevels.Duplicate));
        });
        yield return Case("Default elevation type preserves the independent elevation and membership flags", () =>
        {
            var admin = SessionIdentity.FromToken(Actor, Actor, 3, 1, true, true);
            var standard = SessionIdentity.FromToken(Actor, null, 2, 1, false, false);
            Check(admin is { ElevationType: "Default", Elevated: true, Administrator: true, Role: "ElevatedAdministrator", DifferentAccount: false } &&
                standard is { ElevationType: "Default", Elevated: false, Administrator: false, Role: "StandardUser" });
        });
        yield return Case("Token roles distinguish filtered admin, full admin, standard and SYSTEM", () =>
        {
            Check(SessionIdentity.FromToken(Actor,null,2,3,false,false,false,"DenyOnly","Absent").Role == "FilteredAdministrator");
            Check(SessionIdentity.FromToken(Actor,Actor,2,2,true,true).Role == "ElevatedAdministrator");
            Check(SessionIdentity.FromToken(Actor,null,2,1,false,false).Role == "StandardUser");
            Check(SessionIdentity.FromToken("S-1-5-18",null,0,1,true,true).Role == "SYSTEM");
        });
        yield return Case("FIX-15 Windows Power Users role follows enabled and deny-only groups independently of UAC type",() =>
        {
            var filtered = SessionIdentity.FromToken(Actor,null,2,3,false,false,false,"Absent","DenyOnly");
            var full = SessionIdentity.FromToken(Actor,Actor,2,2,true,false,true,"Absent","Enabled");
            Check(filtered.Role=="FilteredPowerUser" && filtered.PowerUser==false && !filtered.Administrator);
            Check(full.Role=="ElevatedPowerUser" && full.PowerUser==true && !full.Administrator && full.Elevated);
            Check(SessionIdentity.FromToken(Actor,null,2,3,false,false,false,"Unknown","Unknown").Role=="FilteredUser");
        });
        yield return Case("Changed credentials block user scans and combined scans before native calls", () =>
        {
            var changed = SessionIdentity.FromToken(Actor,Other,2,2,true,true);
            Check(changed.DifferentAccount && changed.Guard(Parse("apps","search"))?.ExitCode == 3);
            Check(changed.Guard(Parse("updates","search","--scope","both"))?.Code == "context_mismatch");
            Check(changed.Guard(Parse("apps","search","--scope","machine")) == null);
            Check(changed.Guard(Parse("apps","registered"))?.ExitCode == 3);
            Check(changed.Guard(Parse("apps","registered","--user",Other)) == null);
            Check(changed.Guard(Parse("apps","provisioned")) == null);
        });
        yield return Case("Explicit expected SID is a guard and never supplies a token", () =>
        {
            var direct = SessionIdentity.FromToken(Actor,null,1,1,false,false);
            Check(direct.InitiatingSid == null && !direct.DifferentAccount);
            Check(direct.Guard(Parse("apps","search","--expect-user",Other))?.ExitCode == 3);
            Check(direct.Guard(Parse("apps","search","--expect-user",Actor)) == null);
            Check(direct.Guard(Parse("context","--expect-user",Other))?.ExitCode == 3);
        });
        yield return Case("Reject invalid SIDs, WUA SID targeting, combined graphs and provisioning user filters", () =>
        {
            Check(!SessionIdentity.ValidSid("S-1-5-4294967296") && !SessionIdentity.ValidSid("S-1-5-1/1") &&
                !SessionIdentity.ValidSid("S-1-5-01") && SessionIdentity.ValidSid("S-1-5-18"));
            Check(ManagementSession.Check(Parse("updates","search","--user",Other))?.ExitCode == 2);
            Check(ManagementSession.Check(Parse("apps","graph","--scope","both"))?.ExitCode == 2);
            Check(ManagementSession.Check(Parse("apps","provisioned","--user",Actor))?.ExitCode == 2);
        });
        yield return Case("Package user states and machine provisioning preserve native evidence", () =>
        {
            var id = new PackageIdentityInfo("A","A_pub","A_1.0.0.0_x64__pub","1.0.0.0","x64","","pub");
            Check(PackageStates.InstallState(PackageInstallState.Staged) == "Staged" &&
                PackageStates.InstallState(PackageInstallState.Installed) == "Registered" &&
                PackageStates.InstallState(PackageInstallState.Paused) == "Paused" &&
                PackageStates.InstallState(PackageInstallState.NotInstalled) == "NotInstalled");
            var staged = PackageStates.Row(id,Other,"Staged","PackageManager.FindUsers","Staged");
            var machine = PackageStates.Row(id,"machine","Provisioned","PackageManager.FindProvisionedPackages",null);
            Check(staged.Context == Other && machine.Context == "machine" && machine.Kind == null && staged.Id != machine.Id);
            Check(PackageStates.Subject(Parse("apps","registered","--user",Other),Actor) == Other &&
                PackageStates.Subject(Parse("apps","users"),Actor) == "all");
        });
        yield return Case("Per-account legacy migration omits another caller's rows and unattributed history", () =>
        {
            var identity = new UpdateIdentity("default",Guid.NewGuid(),1,Actor,"Default");
            var own = new MsUpdate { Identity = identity };
            var foreign = new MsUpdate { Identity = identity with { UserSid = Other } };
            var mixed = UpdateManager.ForAccount(new([own,foreign,new()],[new()]), Actor);
            Check(mixed.Offers.SequenceEqual([own]) && mixed.History.IsEmpty);
            Check(UpdateManager.ForAccount(new([own],[new()]),Actor).History.Length == 1);
        });
        yield return Case("Machine and user DCAT caches keep separate identities and graph provenance", () =>
        {
            var directory = Directory.CreateTempSubdirectory();
            try
            {
                string folder = Path.Combine(directory.FullName,"Applications",Actor);
                var revision = new RevisionId(Guid.Parse("11111111-2222-3333-4444-555555555555"),3);
                var plan = ApplicationCatalog.Plan(DcatOptions.All,true,false);
                var keys = new List<string>();
                foreach (var scope in new[] {SearchAudience.CurrentUserOnly,SearchAudience.MachineOnly})
                {
                    var graph = BundleGraph.Read(new[] { revision }, n => n, (_,_) => new OfferMetadata("Observed offer",null,null,null,null,[],[]),
                        _ => Array.Empty<RevisionId>(),Actor,plan with { Scope = scope.ToString() },[],default);
                    var store = new AppSnapshotStore<DcatGraph>(folder,scope == SearchAudience.MachineOnly ? "dcat.machine.v1.json" : "dcat.v1.json",Actor);
                    store.Save(graph,null);
                    var reader = new ApplicationReader(directory.FullName,Actor,scope);
                    var r = reader.Execute(new(ActionId.AppGraph,Section.Applications),null,default);
                    Check(r.ExitCode == 0 && r.Data is CatalogReport { Nodes.Length: 1 });
                    keys.Add(((CatalogReport)r.Data!).Roots.Single());
                    var otherReader = new ApplicationReader(directory.FullName,Other,scope);
                    Check(otherReader.Execute(new(ActionId.AppGraph,Section.Applications),null,default).Code == "snapshot_missing");
                }
                Check(keys.Distinct().Count() == 2 && ManagementSession.Check(Parse("download",keys[1])) == null);
            }
            finally { directory.Delete(true); }
        });
        yield return Case("Search failures remain distinguishable from a successful zero and identify the subject", () =>
        {
            var deny = ScopeObservation.Create(SearchAudience.CurrentUserOnly,Actor,new(3,"access_denied","denied"),null,unchecked((int)0x80070005));
            var empty = ScopeObservation.Create(SearchAudience.MachineOnly,Actor,Reply.Ok(null),0);
            Check(ScopeObservation.Combined([empty,deny],[]).ExitCode == 5 &&
                ScopeObservation.Combined([deny,deny],[]).ExitCode == 3 && ScopeObservation.Combined([empty,empty],[]).ExitCode == 0);
            Check(deny.Count == null && deny.Subject == Actor && empty.Subject == "machine" && empty.Count == 0 && empty.ActorSid == Actor);
        });
    }
}
