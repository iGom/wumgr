using System.Runtime.InteropServices;
using System.ServiceProcess;
using Microsoft.Win32;
using WUApiLib;
using WuMgr.Core.Applications;

namespace WuMgr.Core.Management;

internal sealed record PolicyObservation(string Status, object? Value = null, string? HResult = null, string? Message = null, int ExitCode = 0);
internal sealed record PolicyReading(PolicyTarget Target, PolicyObservation Configured, PolicyObservation? ProjectedHKLM = null,
    string? Relationship = null, PolicyObservation? Rsop = null, PolicyObservation? MdmResult = null, string? Address = null)
{
    public string Effect => "PENDING_MANUAL_VALIDATION";
}
internal sealed class NativePolicies(SessionIdentity context, string workspace, CancellationToken cancel, bool preview) : IPolicyAccess, IDisposable
{
    private WuaSession? classic;
    private readonly Dictionary<PolicyTarget,IUpdate> offers = [];
    private bool IsSystem => context.ActorSid == "S-1-5-18";

    internal static PolicyObservation Observe(Func<object> read)
    {
        try { return new("available",read()); }
        catch (Exception e) { var error = PolicyControls.Error(e); return new(error.Code,null,$"0x{PolicyErrors.Decode(e).HResult:X8}",e.Message,error.ExitCode); }
    }
    internal PolicyReading Inspect(PolicyTarget target)
    {
        var configured = Observe(() => Read(target));
        if (target.Provider != "LocalGPO")
            return new(target,configured,Address:target.Provider == "DeviceCSP" ? PolicyBridge.Address(target.Name) : null);
        var registry = Observe(() => Projected(target));
        var source = Observe(() => PolicyBridge.Origin(target));
        var mdm = target.Path == PolicyCatalog.Store ? IsSystem ? Observe(PolicyBridge.StoreResult) :
            new PolicyObservation("system_required") : null;
        var local = configured.Value as PolicyValue;
        var live = registry.Value as PolicyValue;
        string relationship = local == null || live == null ? "unknown" : local == PolicyValue.Missing && live != local ? "projection_without_local_gpo" :
            local == PolicyValue.Missing && local == live ? "unconfigured" : local == live ? "matches_local_gpo" : "different_from_local_gpo";
        return new(target,configured,registry,relationship,source,mdm);
    }
    public PolicyValue? Projection(PolicyTarget target) => target.Provider == "LocalGPO" ? Projected(target) : null;
    internal static PolicyValue Projected(PolicyTarget target)
    {
        using var key = Registry.LocalMachine.OpenSubKey(target.Path);
        return PolicyValue.Read(key,target.Name);
    }
    private void CheckDevice()
    {
        if (!IsSystem) throw new UnauthorizedAccessException("The device WMI Bridge requires a LocalSystem session (S-1-5-18).");
    }
    public PolicyValue Read(PolicyTarget target)
    {
        cancel.ThrowIfCancellationRequested();
        switch (target.Provider)
        {
            case "DISM" when target == new PolicyTarget("DISM","Online","ReservedStorage"): return ReservedStorage.Read();
            case "LocalGPO": using (var local = new LocalMachinePolicy(false)) return local.Read(target);
            case "DeviceCSP": CheckDevice(); return PolicyBridge.Family(target.Name);
            case "WUA": return PolicyValue.Number(Offer(target).IsHidden ? 1 : 0);
            case "SCM":
                using (var svc = new ServiceController(target.Path))
                {
                    if (target.Name == "StartType") return PolicyValue.Number((int)svc.StartType);
                    if (svc.Status is not (ServiceControllerStatus.Running or ServiceControllerStatus.Stopped))
                        throw new InvalidOperationException("Service is not in a stable running/stopped state: " + svc.Status);
                    return PolicyValue.Text(svc.Status.ToString());
                }
            default: throw new InvalidDataException("Unknown policy provider.");
        }
    }
    public void WriteChecked(PolicyTarget target, PolicyValue expected, PolicyValue? projection, PolicyValue value)
    {
        cancel.ThrowIfCancellationRequested();
        if (target.Provider == "LocalGPO")
        {
            using var local = new LocalMachinePolicy(true);
            if (local.Read(target) != expected || Projected(target) != projection) throw new PolicyConflictException();
            local.Write(target,value);
            return;
        }
        if (Read(target) != expected) throw new PolicyConflictException();
        Write(target,value);
    }
    public void Write(PolicyTarget target, PolicyValue value)
    {
        cancel.ThrowIfCancellationRequested();
        switch (target.Provider)
        {
            case "DISM" when target == new PolicyTarget("DISM","Online","ReservedStorage"): ReservedStorage.Write(value); break;
            case "LocalGPO": using (var local = new LocalMachinePolicy(true)) local.Write(target,value); break;
            case "DeviceCSP": CheckDevice(); PolicyBridge.Family(target.Name,value); break;
            case "WUA": Offer(target).IsHidden = value == PolicyValue.Number(1); break;
            case "SCM":
                using (var svc = new ServiceController(target.Path))
                {
                    if (target.Name == "StartType") ServiceHelper.ChangeStartMode(svc,(ServiceStartMode)(int)value.RegistryData());
                    else
                    {
                        var status = Enum.Parse<ServiceControllerStatus>(value.Data!);
                        if (status == ServiceControllerStatus.Stopped) svc.Stop(false); else svc.Start();
                        svc.WaitForStatus(status,TimeSpan.FromSeconds(30));
                    }
                }
                break;
            default: throw new InvalidDataException("Unknown policy provider.");
        }
    }

    private IUpdate Offer(PolicyTarget target)
    {
        if (!OfferKey.TryRead(target.Path,out var key) || key.UserSid != context.ActorSid ||
            context.DifferentAccount && key.Scope != "MachineOnly")
            throw new UnauthorizedAccessException("Use the original offer account and scope.");
        if (offers.TryGetValue(target,out var existing)) return existing;
        IUpdate? update;
        if (ApplicationCatalog.Equal(key.Service,ApplicationCatalog.Service))
            update = PayloadOperations.Exact(key,workspace,null,[],cancel,out _);
        else
        {
            bool cab = key.Service.StartsWith("cab-",StringComparison.Ordinal);
            if (cab && preview) throw new NotSupportedException("CAB rollback preview would require registration of a temporary scan service.");
            classic ??= new("WuMgr policy rollback");
            var options = new SearchOptions(key.Service == "default" || cab ? null : key.Service,OfflineCab:cab,
                IncludeSuperseded:true,LocalMetadata:true,Scope:Enum.Parse<SearchAudience>(key.Scope));
            var found = classic.Search(options,Path.Combine(workspace,"Updates"),cancel);
            if (found.Status != Outcome.Succeeded) throw new InvalidOperationException("Incomplete native WUA search: " + found.Status);
            update = classic.Lookup(key);
        }
        if (update == null) throw new KeyNotFoundException("The exact recorded WUA revision is unavailable.");
        return offers[target] = update;
    }
    public void Dispose() => classic?.ClearOffline();
}

internal sealed class HiddenRevision(IUpdate update) : IPolicyAccess
{
    public PolicyValue Read(PolicyTarget target) => PolicyValue.Number(update.IsHidden ? 1 : 0);
    public void Write(PolicyTarget target, PolicyValue value) => update.IsHidden = value == PolicyValue.Number(1);

    internal static Reply Change(IUpdate update, UpdateIdentity key, bool hide)
    {
        var tx = new PolicyTransaction(new HiddenRevision(update),new MachinePolicyJournal());
        var setting = new PolicySetting(new("WUA",OfferKey.Format(key),"IsHidden"),PolicyValue.Number(hide ? 1 : 0));
        return tx.Apply(tx.Plan("revision",null,key.UserSid,[setting]));
    }
}
