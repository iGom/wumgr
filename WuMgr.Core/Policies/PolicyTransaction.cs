using System.ComponentModel;

namespace WuMgr.Core.Management;

internal static class PolicyErrors
{
    internal const int SharingViolation = unchecked((int)0x80070020);

    internal static (int HResult, int? Win32) Decode(Exception error)
    {
        for (Exception? inner = error; inner != null; inner = inner.InnerException)
            if (inner is Win32Exception { NativeErrorCode: > 0 and <= 65535 } native)
                return (unchecked((int)0x80070000) | native.NativeErrorCode,native.NativeErrorCode);
        return (error.HResult,null);
    }

    internal static bool Retry(PolicyTarget target, Exception error, int attempt) =>
        target.Provider == "LocalGPO" && attempt < 3 && Decode(error).HResult == SharingViolation;
}

internal sealed class PolicyTransaction(IPolicyAccess native, IPolicyJournal journal, Action<int>? wait = null)
{
    private sealed record State(PolicyValue Value, PolicyValue? Projection);
    private State Read(PolicyTarget target) => new(native.Read(target),native.Projection(target));
    private void Delay(int attempt) => (wait ?? Thread.Sleep)(attempt == 1 ? 50 : 150);

    private State ReadWithRetry(PolicyTarget target, Action<Exception>? onRetry = null)
    {
        for (int attempt = 1; ; attempt++)
        {
            try { return Read(target); }
            catch (Exception e) when (PolicyErrors.Retry(target,e,attempt))
            { onRetry?.Invoke(e); Delay(attempt); }
        }
    }

    internal PolicyChange Plan(string name, string? family, string actor, IEnumerable<PolicySetting> settings) =>
        new(Guid.NewGuid(),name,family,actor,DateTimeOffset.UtcNow,settings.Select(s =>
        {
            var before = ReadWithRetry(s.Target);
            return new PolicyStep(s.Target,before.Value,s.Resolve(before.Value)) { ProjectionBefore = before.Projection };
        }).ToArray());

    internal Reply Apply(PolicyChange change)
    {
        if (change.Steps.All(s => s.Before == s.Desired))
            return Reply.Ok(new { journalId = (Guid?)null, steps = change.Steps },"Already configured.");
        journal.Save(change);
        foreach (var step in change.Steps)
            if (Transition(change,step,false) is {} error) return error;
        return Finish(change,"applied");
    }

    internal Reply Restore(PolicyChange change, string actor, bool dryRun)
    {
        var pending = change.Steps.Reverse().Where(s => s.Status is "writing" or "applied" or "restoring").ToArray();
        var plan = new List<object>();
        PolicyStep? conflict = null;
        if (!dryRun) change.RestoreActor = actor;
        foreach (var step in pending)
        {
            State state;
            try
            {
                state = ReadWithRetry(step.Target,dryRun ? null : e => Record(change,step,"restore","preflight",e));
            }
            catch (Exception e)
            {
                return dryRun ? PolicyControls.Error(e) : Fail(change,step,"restore","preflight",e);
            }
            bool blocked = Conflicts(step,state);
            plan.Add(new { step.Target,current = state.Value,projection = state.Projection,expected = step.Desired, restore = step.Before, conflict = blocked });
            if (!dryRun) Observe(step,state);
            if (blocked) conflict ??= step;
        }
        if (dryRun) return conflict == null ? Reply.Ok(new { change.Id, steps = plan },"Rollback plan") :
            new(5,"policy_conflict","A later change prevents restoration.",new { change.Id,steps = plan });
        if (conflict != null) return Fail(change,conflict,"restore","preflight",new PolicyConflictException());
        if (pending.Length == 0 && change.Status == "restored") return Reply.Ok(change,"Already restored.");
        journal.Save(change);
        foreach (var step in pending)
            if (Transition(change,step,true) is {} error) return error;
        return Finish(change,"restored");
    }

    private static void Observe(PolicyStep step, State state)
    { step.Observed = state.Value; step.ObservedProjection = state.Projection; }

    private static bool Conflicts(PolicyStep step, State state) =>
        state.Value != step.Before && state.Value != step.Desired ||
        state.Projection != null && state.Projection != step.ProjectionBefore &&
        state.Projection != step.Desired && state.Projection != step.Before;

    private Reply? Transition(PolicyChange change, PolicyStep step, bool restore)
    {
        string operation = restore ? "restore" : "apply";
        var goal = restore ? step.Before : step.Desired;
        for (int attempt = 1; ; attempt++)
        {
            string phase = "compare";
            try
            {
                var state = Read(step.Target);
                Observe(step,state);
                bool inFlight = step.Status == "writing";
                if (restore || inFlight)
                {
                    if (Conflicts(step,state)) throw new PolicyConflictException();
                }
                else if (state.Value != step.Before || state.Projection != step.ProjectionBefore)
                    throw new PolicyConflictException();
                if (state.Value != goal)
                {
                    step.Status = restore ? "restoring" : "writing";
                    phase = "intent";
                    journal.Save(change);
                    phase = "provider";
                    native.WriteChecked(step.Target,state.Value,state.Projection,goal);
                    phase = "readback";
                    state = Read(step.Target);
                    Observe(step,state);
                    if (state.Value != goal) throw new IOException("Native read-back differs from the requested value.");
                }
                if (!restore) step.ProjectionAfterWrite = state.Projection;
            }
            catch (Exception e) when (phase != "intent")
            {
                if (!PolicyErrors.Retry(step.Target,e,attempt)) return Fail(change,step,operation,phase,e);
                Record(change,step,operation,phase,e);
                Delay(attempt);
                continue;
            }
            step.LastOperation = operation;
            step.Status = restore ? "restored" : step.Before == step.Desired ? "unchanged" : "applied";
            step.LastOutcome = step.Status;
            step.Error = null;
            step.HResult = null;
            journal.Save(change);
            return null;
        }
    }

    private void Record(PolicyChange c, PolicyStep step, string operation, string phase, Exception error)
    {
        var (hr,nativeCode) = PolicyErrors.Decode(error);
        bool conflict = error is PolicyConflictException;
        step.LastOperation = operation;
        step.LastOutcome = conflict ? "policy_conflict" : "failed";
        step.Error = error.Message;
        step.HResult = conflict ? null : hr;
        step.Failures.Add(new(DateTimeOffset.UtcNow,operation,phase,conflict ? "policy_conflict" : PolicyControls.Error(error).Code,
            step.HResult,conflict ? null : error.HResult,nativeCode,error.Message));
        c.Status = conflict ? "conflict" : "incomplete";
        journal.Save(c);
    }

    private Reply Fail(PolicyChange c, PolicyStep step, string op, string phase, Exception error)
    {
        Record(c,step,op,phase,error);
        if (error is PolicyConflictException) return new(5,"policy_conflict",error.Message,c);
        var reason = PolicyControls.Error(error);
        bool partial = c.Steps.Any(s => s.Status is "applied" or "restored");
        return new(partial ? 5 : reason.ExitCode,partial ? "partial" : reason.Code,
            $"{reason.Code}: {error.Message} (0x{step.HResult:X8})",c);
    }

    private Reply Finish(PolicyChange change, string status)
    {
        change.Status = status;
        journal.Save(change);
        return Reply.Ok(change,status == "restored" ? "Restored the recorded pre-change values." : "Applied and read back.");
    }
}
