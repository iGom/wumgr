using System.Text.Json;
using Microsoft.Win32;

namespace WuMgr.Core.Management;

internal interface IPolicyAccess
{
    PolicyValue Read(PolicyTarget target);
    void Write(PolicyTarget target, PolicyValue value);
    PolicyValue? Projection(PolicyTarget target) => null;
    void WriteChecked(PolicyTarget target, PolicyValue expected, PolicyValue? projection, PolicyValue value)
    {
        if (Read(target) != expected || Projection(target) != projection) throw new PolicyConflictException();
        Write(target,value);
    }
}

internal sealed class PolicyConflictException() : Exception("Configured state or projection changed before the write.");

public sealed record PolicyFailure(DateTimeOffset At, string Operation, string Phase, string Code,
    int? HResult, int? ReportedHResult, int? Win32, string Message);

public sealed record PolicyStep(PolicyTarget Target, PolicyValue Before, PolicyValue Desired)
{
    public string Status { get; set; } = "planned";
    public PolicyValue? Observed { get; set; }
    public PolicyValue? ProjectionBefore { get; init; }
    public PolicyValue? ObservedProjection { get; set; }
    public PolicyValue? ProjectionAfterWrite { get; set; }
    public List<PolicyFailure> Failures { get; init; } = [];
    public string? LastOperation { get; set; }
    public string? LastOutcome { get; set; }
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

internal sealed class MachinePolicyJournal(Guid? diagnosticId = null) : IPolicyJournal
{
    // Use the machine registry's standard protected HKLM permissions across accounts and workspaces.
    private readonly string Path = diagnosticId is {} id ? @"SOFTWARE\WuMgr\Stage10Diagnostics\Journal\" + id.ToString("D") : @"SOFTWARE\WuMgr\PolicyJournal\v1";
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
        foreach (var step in change.Steps) ImportLegacy(step,change.Updated);
        return change;
    }
    internal static void ImportLegacy(PolicyStep step, DateTimeOffset updated)
    {
        if (step.LastOutcome != null || step.Failures.Count != 0 || step.Error == null && step.HResult == null) return;
        step.Failures.Add(new(updated,"legacy","unknown","historical",step.HResult,null,null,
            step.Error ?? "Earlier journal retained a historical HRESULT after recovery."));
        step.LastOutcome = step.Status == "restored" ? "restored" : "failed";
        if (step.Status == "restored") { step.HResult = null; step.Error = null; }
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
