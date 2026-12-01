using System.Runtime.InteropServices;
using System.Text.Json;
using WuMgr.Core;
using WuMgr.Core.Management;

namespace WuMgr.Tests;

// This harness is shipped separately. Production hosts cannot select faults or arbitrary registry targets.
internal sealed class PolicyFaultProbe(string phase, Guid id, NativePolicies provider, MachinePolicyJournal durable)
    : IPolicyAccess, IPolicyJournal
{
    private bool written, triggered;
    private static void Output(object value)
    {
        Console.WriteLine(JsonSerializer.Serialize(value,OutputFormat.Json));
        Console.Out.Flush();
    }

    private void Barrier(string point)
    {
        if (phase != point || triggered) return;
        triggered = true;
        Output(new { ready = true, phase = point, id, pid = Environment.ProcessId });
        Thread.Sleep(TimeSpan.FromSeconds(90)); // Owner controller terminates this exact child from outside.
        throw new TimeoutException("No owner termination at the diagnostic barrier.");
    }

    public PolicyValue Read(PolicyTarget target)
    {
        var state = provider.Read(target);
        if (written) Barrier("readback");
        return state;
    }
    public PolicyValue? Projection(PolicyTarget target) => provider.Projection(target);
    public void Write(PolicyTarget target, PolicyValue value) => throw new NotSupportedException();
    public void WriteChecked(PolicyTarget target, PolicyValue expected, PolicyValue? projection, PolicyValue value)
    {
        if (phase == "sharing-before" && !triggered)
        { triggered = true; throw new COMException("Owner-injected before provider write.",PolicyErrors.SharingViolation); }
        provider.WriteChecked(target,expected,projection,value);
        written = true;
        Barrier("provider");
        if (phase == "sharing-after" && !triggered)
        { triggered = true; throw new COMException("Owner-injected after provider write.",PolicyErrors.SharingViolation); }
    }
    public void Save(PolicyChange c)
    {
        durable.Save(c);
        if (c.Steps.Any(s => s.Status is "writing" or "restoring")) Barrier("intent");
    }
    public PolicyChange Get(Guid key) => durable.Get(key);
    public IReadOnlyList<PolicyChange> List() => durable.List();

    internal static int Run(string[] args)
    {
        if (args is not [_,var guid,var action,var point] || !Guid.TryParseExact(guid,"D",out var run) || run == Guid.Empty ||
            action is not ("apply" or "restore" or "inspect") || point is not ("none" or "intent" or "provider" or "readback" or "sharing-before" or "sharing-after") ||
            action == "inspect" && point != "none") return 2;
        Reply? result = null;
        var worker = new Thread(() =>
        {
            try
            {
                var identity = SessionIdentity.Read(null);
                if (!identity.Administrator) { result = new(3,"access_denied","An owner administrator token is required."); return; }
                var key = new PolicyTarget("LocalGPO",@"Software\Policies\WuMgr\Stage10Diagnostics\" + guid,"Marker");
                using var provider = new NativePolicies(identity,AppContext.BaseDirectory,default,false);
                var probe = new PolicyFaultProbe(point,run,provider,new MachinePolicyJournal(run));
                var tx = new PolicyTransaction(probe,probe);
                if (action == "inspect")
                {
                    result = Reply.Ok(new { journal = probe.List().SingleOrDefault(), configured = probe.Read(key), projection = probe.Projection(key) });
                    return;
                }
                result = OperationGate.WithMutationLease(() =>
                {
                    if (action == "restore") return tx.Restore(probe.Get(run),identity.ActorSid,false);
                    if (probe.List().Count != 0 || probe.Read(key) != PolicyValue.Missing || probe.Projection(key) != PolicyValue.Missing)
                        return new Reply(5,"policy_conflict","Diagnostic GUID already used.");
                    var plan = tx.Plan("diagnostic-marker",null,identity.ActorSid,[new(key,PolicyValue.Number(1))]);
                    return tx.Apply(plan with { Id = run });
                },new Reply(6,"busy","Another mutation holds the lease."));
            }
            catch (Exception e) { result = PolicyControls.Error(e); }
        });
        worker.SetApartmentState(ApartmentState.STA);
        worker.Start();
        worker.Join();
        Output(result!);
        return result!.ExitCode;
    }
}
