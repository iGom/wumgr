using System.Text.Json;
using WuMgr.Core.Applications;
using WuMgr.Core.Management;

namespace WuMgr.UnitTests;

internal static class InstallGenerationTests
{
    internal static JsonElement Fixture() => JsonSerializer.Deserialize<JsonElement>(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"fixtures","catalog","ltsc-981c27d-registration.json")));

    internal static Task Run()
    {
        static void Check(bool ok,string detail) { if (!ok) throw new InvalidDataException(detail); }
        var fixture=Fixture();
        var full=fixture.GetProperty("legacy").Deserialize<InstallRecord>(OutputFormat.Json)!;
        var prior=full.Binding!;
        var stub=prior with { OldMain=fixture.GetProperty("oldStub").GetString()!,TargetMain=fixture.GetProperty("targetStub").GetString()!,Preference="Stub" };
        var now=full.Attempts.Max(a=>a.ObservedAt).AddSeconds(1);
        Check(full.GenerationId==Guid.Empty && full.Attempts.Length==2 && full.History.Length==0,"legacy v1");
        var current=InstallRegistration.ProjectBinding(full,stub,now);
        Check(current.GenerationId!=Guid.Empty && current.Binding==stub && current.Attempts.Length==0 && current.TotalAttempts==2,"Full → Stub");
        var archive=current.History.Single();
        Check(archive.Binding==prior && archive.Attempts.SequenceEqual(full.Attempts),"Full history");
        var again=InstallRegistration.ProjectBinding(current,stub,now.AddSeconds(1));
        Check(again.GenerationId==current.GenerationId && again.History.Length==1,"same observation");
        Check(ReferenceEquals(again,InstallRegistration.ProjectBinding(again,prior,now)),"stale projection");
        foreach(var foreign in new[]{stub with { Graph="changed" },stub with { Family="other" },
            stub with { Offer=prior.Offer with {Revision=2} },stub with { Offer=prior.Offer with { Scope="MachineOnly" } },
            stub with { Offer=prior.Offer with {UserSid="S-1-5-18"} }})
            Check(ReferenceEquals(current,InstallRegistration.ProjectBinding(current,foreign,now.AddHours(1))),"foreign projection");
        var unresolved=full with { Attempts=[full.Attempts[0] with { Operation="packages_in_use" }] };
        Check(ReferenceEquals(unresolved,InstallRegistration.ProjectBinding(unresolved,prior with {TargetMain=stub.TargetMain},now)),"unresolved active registration");
        var directory=Path.Combine(Path.GetTempPath(),"wumgr-generation-"+Guid.NewGuid().ToString("N"));
        try
        {
            var store=InstallRegistration.Store(directory,stub.Offer);
            store.Save(current,null);
            Check(!InstallRegistration.IsCurrent(full,current),"stale native submission");
            var late=full.Attempts[^1] with { ObservedAt=now.AddSeconds(3) };
            InstallRegistration.Append(store,full,late);
            var active=store.Read().Value!;
            Check(active.Binding==stub && active.Attempts.Length==0 && active.History[0].Attempts.Length==3,"late Full result");
            var after=InstallRegistration.Append(store,active,late);
            Check(after.Binding==stub && after.Attempts.Length==1 && after.History[0].Attempts.Length==3,"isolated attempts");
            var restored=InstallRegistration.ProjectBinding(after,prior,now.AddMinutes(2));
            Check(restored.GenerationId!=after.GenerationId && restored.History.Length==2 && restored.TotalAttempts==4,"A/B/A generations");
        }
        finally { if (Directory.Exists(directory)) Directory.Delete(directory,true); }
        return Task.CompletedTask;
    }
}
