using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace WuMgr.Core.Management;

internal static class PolicyControls
{
    internal static bool Handles(ActionId action) => action is ActionId.PolicyRead or ActionId.PolicyHistory or ActionId.SetPolicy or ActionId.RestorePolicy or ActionId.EnableService or ActionId.DisableService;
    internal static Reply? Check(Request r)
    {
        if (r.Action is ActionId.SetPolicy or ActionId.PolicyRead && PolicyCatalog.Validate(r.Name,r.Value,r.Family,r.Action == ActionId.PolicyRead) is {} error)
            return Reply.Invalid(error);
        if (r.Family != null && r.Action is not (ActionId.SetPolicy or ActionId.PolicyRead)) return Reply.Invalid("--pfn applies to the family policy.");
        if (r.Action == ActionId.RestorePolicy && !Guid.TryParseExact(r.Name,"D",out _))
            return Reply.Invalid("Supply the full change GUID from policies history.");
        if (r.Action is ActionId.PolicyHistory or ActionId.RestorePolicy && r.Family != null)
            return Reply.Invalid("This command takes a journal ID or no arguments.");
        return null;
    }
    internal static Reply Error(Exception e) => e switch
    {
        _ when PolicyErrors.Decode(e).Win32 is int code => new(code == 5 ? 3 : 1,code == 5 ? "access_denied" : "native_error",
            e.Message,new { hResult = $"0x{PolicyErrors.Decode(e).HResult:X8}", reportedHResult = $"0x{e.HResult:X8}", nativeErrorCode = code }),
        System.Security.SecurityException => new(3,"access_denied",e.Message,new { hResult = $"0x{e.HResult:X8}" }),
        NotSupportedException when e.InnerException is EntryPointNotFoundException or DllNotFoundException => Reply.Unavailable("not_supported",e.Message),
        KeyNotFoundException or NotSupportedException => Reply.Unavailable("provider_unavailable",e.Message),
        COMException { HResult: unchecked((int)0x80041003) } => new(3,"access_denied",e.Message,new { hResult = "0x80041003" }),
        COMException { HResult: unchecked((int)0x80041010) or unchecked((int)0x8004100E) or unchecked((int)0x80041002) or unchecked((int)0x80040154) } =>
            new(4,"provider_unavailable",e.Message,new { hResult = $"0x{e.HResult:X8}" }),
        _ => Reply.Error(e)
    };

    internal static IReadOnlyList<ViewRow> Read()
    {
        return PolicyCatalog.Choices.Select(pair =>
        {
            var label = pair.Key switch { "reserved-storage" => "System reserved storage", "store" => "Automatic Store/DCAT updates", "pfn" => "Device DoNotUpdate by package family",
                "au" => "Automatic Windows Update", "wu-service" => "Windows Update service", "wsus" => "WSUS source",
                "drivers" => "Driver updates", "block-ms" => "Microsoft update endpoints", "disable-au-services" => "Update orchestration services",
                _ => "Windows Update settings page" };
            var observed=new Dictionary<PolicyTarget,PolicyValue>();
            string state = "Choose a PFN";
            if (pair.Key != "pfn")
                try
                {
                    var fields = PolicyCatalog.Settings(pair.Key,null,null);
                    state = string.Join(", ",fields.Select(s =>
                    {
                        PolicyValue value;
                        if (s.Target.Provider == "SCM")
                        {
                            using var service = new System.ServiceProcess.ServiceController(s.Target.Path);
                            observed[s.Target]=s.Target.Name=="StartType" ? PolicyValue.Number((int)service.StartType) : PolicyValue.Text(service.Status.ToString());
                            return s.Target.Path + "." + s.Target.Name + "=" + (s.Target.Name == "StartType" ? service.StartType.ToString() : service.Status.ToString());
                        }
                        value = s.Target.Provider == "DISM" ? ReservedStorage.Read() : NativePolicies.Projected(s.Target);
                        observed[s.Target]=value;
                        return s.Target.Name + "=" + (value.Data ?? "unconfigured");
                    }));
                }
                catch (Exception e) { state = Error(e).Code + ": " + e.Message; }
            return new ViewRow(pair.Key,label,state,string.Join(" | ",pair.Value) + (pair.Key == "au" ? " | scheduled/DAY/HOUR" : ""),
                pair.Key == "reserved-storage" ? "DISM" : pair.Key == "pfn" ? "Device CSP" : pair.Key is "wu-service" or "disable-au-services" ? "SCM" : "HKLM policy projection") { PolicyEditor=PolicyEditor.Read(pair.Key,observed) };
        }).ToArray();
    }

    internal static Reply Execute(Request request, SessionIdentity context, string workspace, bool dry, CancellationToken token)
    {
        var r = request.Action is ActionId.EnableService or ActionId.DisableService ?
            new Request(ActionId.SetPolicy,Section.Policies) { Name = "wu-service", Value = request.Action == ActionId.EnableService ? "enable" : "disable", Confirmed = request.Confirmed } : request;
        bool mutate = r.Action is ActionId.SetPolicy or ActionId.RestorePolicy;
        if (mutate && !dry && !r.Confirmed) return new(2,"confirmation_required","Confirm the policy change or rollback.");
        // Keep GPEdit and WMI in one STA, including the thread-affine global mutation lease.
        Reply? result = null;
        void Work()
        {
            try
            {
                using var native = new NativePolicies(context,workspace,token,dry);
                var journal = new MachinePolicyJournal();
                var tx = new PolicyTransaction(native,journal);
                Reply Run()
                {
                    token.ThrowIfCancellationRequested();
                    if (r.Action == ActionId.PolicyHistory) return Reply.Ok(journal.List(),"Machine policy history");
                    var record = r.Action == ActionId.RestorePolicy ? journal.Get(Guid.Parse(r.Name!)) : null;
                    string name = record?.Policy ?? r.Name!;
                    if (name == "pfn" && context.ActorSid != "S-1-5-18")
                        return new(3,"system_required","The device CSP requires the LocalSystem token.",new { address = PolicyBridge.Address(record?.Family ?? r.Family!), scope = "Device" });
                    if (mutate && !dry && !context.Administrator) return new(3,"elevation_required","Machine policy changes require an active administrator token.");
                    if (record != null)
                    {
                        if (record.Policy == "revision" && record.ActorSid != context.ActorSid)
                            return new(3,"context_mismatch","Restore the WUA revision from the original account.");
                        bool valid = name == "revision" ? record.Steps.Length == 1 && record.Steps[0].Target is { Provider: "WUA", Name: "IsHidden" } target &&
                            OfferKey.TryRead(target.Path,out var key) && key.UserSid == record.ActorSid :
                            PolicyCatalog.Validate(name,null,record.Family,read:true) == null && record.Steps.All(s => PolicyCatalog.Settings(name,null,record.Family).Any(allowed => allowed.Target == s.Target));
                        if (!valid) return Reply.Invalid("The journal contains a target outside its recorded policy.");
                        if (name == "revision" && dry && OfferKey.TryRead(record.Steps[0].Target.Path,out var cab) && cab.Service.StartsWith("cab-",StringComparison.Ordinal))
                        {
                            if (context.DifferentAccount && cab.Scope != "MachineOnly") return new(3,"context_mismatch","Use the original account.");
                            return Reply.Ok(new { record.Id, recordedSteps = record.Steps, liveReadDeferred = true,
                                reason = "Confirmed rollback registers the original CAB temporarily and compares the exact current revision before writing." },"CAB rollback plan");
                        }
                        return tx.Restore(record,context.ActorSid,dry);
                    }
                    var settings = PolicyCatalog.Settings(name,r.Value,r.Family);
                    if (r.Action == ActionId.PolicyRead)
                    {
                        var entries = settings.Select(s => native.Inspect(s.Target)).ToArray();
                        var required = entries.SelectMany(entry => entry.ProjectedHKLM == null ? new[] { entry.Configured } : new[] { entry.Configured,entry.ProjectedHKLM }).ToArray();
                        var failed = required.FirstOrDefault(s => s.ExitCode != 0);
                        var data = new { policy = name, family = r.Family, scope = "Device", entries };
                        if (failed == null) return Reply.Ok(data,"Native policy readings");
                        return required.Any(s => s.ExitCode == 0) ? new(5,"partial","Some native policy readings are unavailable.",data) :
                            new(failed.ExitCode,failed.Status,failed.Message ?? "Policy provider unavailable.",data);
                    }
                    if (name == "wu-service" && r.Value == "enable" && native.Read(settings[1].Target) == PolicyValue.Text("Running"))
                        settings[0] = settings[0] with { Desired = null };
                    var change = tx.Plan(name,r.Family,context.ActorSid,settings);
                    if (dry) return Reply.Ok(new { name, r.Family, scope = "Device", requires = name == "pfn" ? "LocalSystem" : "Administrator",
                        steps = change.Steps, sideEffects = settings[0].Target.Provider switch {
                            "LocalGPO" => "Save machine Registry.pol and request asynchronous policy refresh.",
                            "SCM" => "Change only listed service configuration/state via SCM.",
                            "DISM" => "Change reserved storage on the online image and verify through DISM.",
                            _ => "Update the existing device CSP family leaf; automatic-update effect requires observation." } },"Policy plan");
                    return tx.Apply(change);
                }
                result = mutate && !dry ? OperationGate.WithMutationLease(Run,new Reply(6,"busy","Another mutation is in progress.")) : Run();
            }
            catch (Exception e) { result = Error(e); }
        }
        var worker = new Thread(Work) { IsBackground = true };
        worker.SetApartmentState(ApartmentState.STA);
        worker.Start();
        worker.Join();
        return result!;
    }
}
