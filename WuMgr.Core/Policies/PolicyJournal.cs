using System.Text.Json;
using Microsoft.Win32;

namespace WuMgr.Core.Management;

internal interface IPolicyAccess
{
    PolicyValue Read(PolicyTarget target);
    void Write(PolicyTarget target, PolicyValue value);
    PolicyValue? Projection(PolicyTarget target) => null;
}

public sealed record PolicyStep(PolicyTarget Target, PolicyValue Before, PolicyValue Desired)
{
    public string Status { get; set; } = "planned";
    public PolicyValue? Observed { get; set; }
    public PolicyValue? ProjectionBefore { get; init; }
    public PolicyValue? ObservedProjection { get; set; }
    public PolicyValue? ProjectionAfterWrite { get; set; }
    public int? HResult { get; set; }
    public string? Error { get; set; }
}
public sealed record PolicyChange(Guid Id, string Policy, string? Family, string ActorSid, DateTimeOffset Created, PolicyStep[] Steps)
{
    public string Status { get; set; } = "prepared";
    public string? RestoreActor { get; set; }
    public DateTimeOffset Updated { get; set; } = Created;
}

internal interface IPolicyJournal
{
    void Save(PolicyChange change);
    PolicyChange Get(Guid id);
    IReadOnlyList<PolicyChange> List();
}

internal sealed class MachinePolicyJournal : IPolicyJournal
{
    // Use the machine registry's standard protected HKLM permissions across accounts and workspaces.
    private const string Path = @"SOFTWARE\WuMgr\PolicyJournal\v1";
    public void Save(PolicyChange change)
    {
        using var key = Registry.LocalMachine.CreateSubKey(Path, true);
        change.Updated = DateTimeOffset.UtcNow;
        key.SetValue(change.Id.ToString("D"), JsonSerializer.Serialize(change), RegistryValueKind.String);
        key.Flush();
    }

    private static PolicyChange Parse(RegistryKey? key, Guid id)
    {
        if (key?.GetValue(id.ToString("D")) is not string text) throw new KeyNotFoundException("Journal ID is absent.");
        var change = JsonSerializer.Deserialize<PolicyChange>(text);
        if (change?.Id != id || change.Steps == null) throw new InvalidDataException("Invalid policy journal record.");
        return change;
    }
    public PolicyChange Get(Guid id)
    {
        using var key = Registry.LocalMachine.OpenSubKey(Path);
        return Parse(key, id);
    }
    public IReadOnlyList<PolicyChange> List()
    {
        using var key = Registry.LocalMachine.OpenSubKey(Path);
        return key == null ? [] : key.GetValueNames().Select(name => Parse(key, Guid.ParseExact(name,"D")))
            .OrderByDescending(change => change.Created).ToArray();
    }
}

internal sealed class PolicyTransaction(IPolicyAccess native, IPolicyJournal journal)
{
    internal PolicyChange Plan(string name, string? family, string actor, IEnumerable<PolicySetting> settings) =>
        new(Guid.NewGuid(),name,family,actor,DateTimeOffset.UtcNow,settings.Select(s =>
        {
            var before = native.Read(s.Target);
            return new PolicyStep(s.Target,before,s.Resolve(before)) { ProjectionBefore = native.Projection(s.Target) };
        }).ToArray());

    internal Reply Apply(PolicyChange change)
    {
        if (change.Steps.All(s => s.Before == s.Desired))
            return Reply.Ok(new { journalId = (Guid?)null, steps = change.Steps }, "Already configured.");
        journal.Save(change);
        foreach (var step in change.Steps)
        {
            try
            {
                step.Observed = native.Read(step.Target);
                step.ObservedProjection = native.Projection(step.Target);
                if (step.ObservedProjection != step.ProjectionBefore) return Conflict(change,step,"The effective registry projection changed after planning.");
                if (step.Observed != step.Before) return Conflict(change,step,"State changed after planning.");
                if (step.Before == step.Desired) { step.Status = "unchanged"; continue; }
                step.Status = "writing";
                journal.Save(change);
                native.Write(step.Target,step.Desired);
                step.Observed = native.Read(step.Target);
                step.ProjectionAfterWrite = native.Projection(step.Target);
                if (step.Observed != step.Desired) throw new IOException("Native read-back differs from the requested value.");
                step.Status = "applied";
                journal.Save(change);
            }
            catch (Exception e) { return Failure(change,step,e); }
        }
        change.Status = "applied";
        journal.Save(change);
        return Reply.Ok(change,"Applied and read back from the configured provider.");
    }

    internal Reply Restore(PolicyChange change, string actor, bool dryRun)
    {
        var pending = change.Steps.Reverse().Where(s => s.Status is "writing" or "applied" or "restoring").ToArray();
        var plan = pending.Select(step =>
        {
            var current = native.Read(step.Target);
            var projection = native.Projection(step.Target);
            return new { step.Target, current, projection, expected = step.Desired, restore = step.Before, conflict = Conflicts(step,current,projection) };
        }).ToArray();
        var firstConflict = Array.FindIndex(plan,item => item.conflict);
        if (dryRun) return firstConflict < 0 ? Reply.Ok(new { change.Id, steps = plan },"Rollback plan") :
            new(5,"policy_conflict","A later change prevents restoration.",new { change.Id, steps = plan });
        change.RestoreActor = actor;
        if (firstConflict >= 0)
        {
            var step = pending[firstConflict];
            step.Observed = plan[firstConflict].current;
            step.ObservedProjection = plan[firstConflict].projection;
            return Conflict(change,step,"A later configured value or effective projection prevents restoration.");
        }
        journal.Save(change);
        foreach (var step in pending)
        {
            try
            {
                var current = native.Read(step.Target);
                var projection = native.Projection(step.Target);
                step.Observed = current;
                step.ObservedProjection = projection;
                if (Conflicts(step,current,projection)) return Conflict(change,step,"State changed during rollback.");
                if (current != step.Before)
                {
                    step.Status = "restoring";
                    journal.Save(change);
                    native.Write(step.Target,step.Before);
                    step.Observed = native.Read(step.Target);
                    step.ProjectionAfterWrite = native.Projection(step.Target);
                    if (step.Observed != step.Before) throw new IOException("Restoration read-back differs.");
                }
                step.Status = "restored";
                step.Error = null;
                journal.Save(change);
            }
            catch (Exception e) { return Failure(change,step,e); }
        }
        change.Status = "restored";
        journal.Save(change);
        return Reply.Ok(change,"Restored the recorded pre-change values.");
    }

    private static bool Conflicts(PolicyStep s, PolicyValue current, PolicyValue? live) =>
        current != s.Desired && current != s.Before || live != null && live != s.ProjectionBefore && live != s.Desired && live != s.Before;

    private Reply Conflict(PolicyChange change, PolicyStep step, string detail)
    {
        step.Error = detail;
        change.Status = "conflict";
        journal.Save(change);
        return new(5,"policy_conflict",detail,change);
    }
    private Reply Failure(PolicyChange change, PolicyStep step, Exception e)
    {
        var reason = PolicyControls.Error(e);
        step.HResult = e.HResult;
        step.Error = $"{reason.Code}: {e.Message} (0x{e.HResult:X8})";
        change.Status = "incomplete";
        journal.Save(change);
        // A failed provider call can have persisted a value. Keep the write-ahead marker for recovery.
        return new(change.Steps.Any(s => s.Status is "applied" or "restored") ? 5 : reason.ExitCode,
            change.Steps.Any(s => s.Status is "applied" or "restored") ? "partial" : reason.Code, step.Error, change);
    }
}
