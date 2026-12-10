using System.Text.Json;
using WuMgr.Core.Applications;
using WuMgr.Core.Management;

namespace WuMgr.UnitTests;

internal static class InstallPostconditionTests
{
    internal static Task Run()
    {
        static void Check(bool ok,string why) { if (!ok) throw new InvalidDataException(why); }
        var fixture=InstallGenerationTests.Fixture();
        var full=fixture.GetProperty("legacy").Deserialize<InstallRecord>(OutputFormat.Json)!;
        var first=fixture.GetProperty("firstFull");
        var native=first.GetProperty("native").Deserialize<NativeOutcome>(OutputFormat.Json)!;
        var wua=first.GetProperty("wua").Deserialize<OfferReading>(OutputFormat.Json)!;
        var binding=full.Binding!;
        var no=new PendingReading(new(0,false),new(0,false));
        var registered=new RegistrationReading("observed",[binding.OldMain],no,no,null);
        Check(full.Attempts.All(a=>a.PostconditionState=="legacy_unknown"),"legacy outcome cannot establish readback");
        var attempt=new InstallAttempt(DateTimeOffset.UtcNow,native,InstallRegistration.Classify(native)){Id=Guid.NewGuid()};
        var working=full with {Attempts=[attempt]};
        var readback=InstallRegistration.Evaluate(binding.Offer,working,wua,registered);
        var verification=InstallRegistration.Verify(attempt,readback);
        Check(attempt.Operation=="succeeded" && verification is {State:"unconfirmed",Cached:true,Installed:false} &&
            verification.CurrentMains!.Single()==binding.OldMain && readback.NextAction!=null,"06A native success, unchanged Main");
        var completed=InstallRegistration.Evaluate(binding.Offer,working,wua with {Installed=true},registered with { CurrentMains=[binding.TargetMain] });
        var second=attempt with {Id=Guid.NewGuid()};
        var confirmed=InstallRegistration.Verify(second,completed);
        var directory=Path.Combine(Path.GetTempPath(),"wumgr-post-"+Guid.NewGuid().ToString("N"));
        try
        {
            var store=InstallRegistration.Store(directory,binding.Offer);
            store.Save(working,null);
            var kept=InstallRegistration.SaveVerification(store,working,attempt.Id,verification);
            kept=InstallRegistration.Append(store,kept,second);
            kept=InstallRegistration.SaveVerification(store,kept,second.Id,confirmed);
            kept=InstallRegistration.SaveVerification(store,kept,attempt.Id,confirmed);
            Check(kept.Attempts.Select(a=>a.PostconditionState).SequenceEqual(["unconfirmed","confirmed"]) && kept.Attempts.All(a=>a.Native==native),"immutable per-attempt readbacks");
            Check(InstallRegistration.Verify(second,null).State=="readback_canceled","canceled after native result");
        }
        finally { if (Directory.Exists(directory)) Directory.Delete(directory,true); }
        return Task.CompletedTask;
    }
}
