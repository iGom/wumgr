using WuMgr.Core;
using WuMgr.Core.Applications;
using WuMgr.Core.Management;

namespace WuMgr.UnitTests;

internal static class DeferredRegistrationTests
{
    internal static Task Run()
    {
        static void Check(bool condition, string name) { if (!condition) throw new InvalidDataException(name); }
        var key = new UpdateIdentity(ApplicationCatalog.Service, Guid.NewGuid(), 1, "S-1-5-21-1-2-3-1001", "CurrentUserOnly");
        var root = new RevisionId(key.UpdateId, 1);
        var child = new RevisionId(Guid.NewGuid(), 1);
        var edge = new BundleEdge(root, child);
        string fingerprint = InstallRegistration.Fingerprint(root, [edge]);
        Check(fingerprint == InstallRegistration.Fingerprint(root, [edge, edge, new(new(Guid.NewGuid(),2),child)]), "foreign roots");
        Check(fingerprint != InstallRegistration.Fingerprint(root, [new(root,child with { Revision=2 })]), "revision change");
        var native = new NativeOutcome("orcFailed",unchecked((int)0x80240022),"orcFailed",unchecked((int)0x80073D02),false);
        Check(InstallRegistration.Classify(native with { ItemHResult = -1 }) == "wua_failed", "overall alone");
        var attempt = new InstallAttempt(DateTimeOffset.UtcNow, native, InstallRegistration.Classify(native));
        var record = new InstallRecord(new(key,"old","target","family",fingerprint), [attempt]);
        var wua = new OfferReading("present",true,false,false,"daInstallation",fingerprint);
        var yes = new PendingReading(new(0,true),new(0,true));
        var no = new PendingReading(new(0,false),new(0,false));
        var old = new RegistrationReading("observed", ["old"],yes,no,new("verified",[new(123,456,key.UserSid,3,"old")],0));
        InstallReadback Read(OfferReading w, RegistrationReading r) => InstallRegistration.Evaluate(key, record, w, r);
        Check(Read(wua,old).State == "registration_pending" && attempt.Operation == "packages_in_use", "CU35");
        Check(Read(wua,old with { Processes = new("not_found",[],0) }).State == "registration_pending", "CU36 closed host");
        var completed = old with { CurrentMains=["target"],OldPending=no,Processes=new("unavailable",[],1) };
        var status = Read(wua with { Installed=true }, completed);
        Check(status.State == "installed_deferred" && status.Record.Attempts.Single().Native == native, "CU37 natural completion");
        Check(Read(wua,completed).State != "installed_deferred", "cache alone");
        foreach (var uncertain in new[]{new PendingReading(new(-1,false),new(0,false)), new(new(null,null,"missing"),new(0,false)), new(new(0,true),new(0,false))})
            Check(uncertain.Value == null && Read(wua with { Installed=true },completed with { OldPending=uncertain }).State != "installed_deferred", "unknown pending");
        foreach(var missing in new[]{"scan_error","previously_observed_now_absent","scan_incomplete"})
            Check(Read(wua with { State=missing,Installed=true },completed).State=="registration_unknown","root unavailable");
        Check(Read(wua with { Graph="different", Installed=true },completed).Wua.State=="graph_changed", "stale root");
        Check(InstallRegistration.Evaluate(key with {UserSid="S-1-5-18"},record,wua,completed).State=="registration_unknown","scope binding");
        Check(Reply.Error(new System.Runtime.InteropServices.COMException("scan",unchecked((int)0x8024802A))).Code=="catalog_scan_error","datastore error");
        string directory = Path.Combine(Path.GetTempPath(),"wumgr-fix22-"+Guid.NewGuid().ToString("N"));
        try
        {
            var store = InstallRegistration.Store(directory,key);
            var first = InstallRegistration.Append(store, new(record.Binding, []), attempt);
            var second = InstallRegistration.Append(store, new(null, []), attempt with { ObservedAt=attempt.ObservedAt.AddMinutes(1) });
            Check(first.Attempts.Length==1 && second.Attempts.Length==2 && store.Read().Value?.Binding==record.Binding, "receipt retains both attempts and exact original binding");
        }
        finally { Directory.Delete(directory,true); }
        return Task.CompletedTask;
    }
}
