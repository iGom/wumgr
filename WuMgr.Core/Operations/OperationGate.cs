namespace WuMgr.Core;

// Only one operation may change a session's live offers, source or installation state.
internal sealed class OperationGate
{
    private int active;
    internal bool Busy => Volatile.Read(ref active) != 0;

    internal static T WithMutationLease<T>(Func<T> work, T busy)
    {
        // A named mutex is thread-affine. Both calls stay on the same worker.
        using var lease = new Mutex(false, @"Global\WuMgr.UpdateMutation");
        bool acquired;
        try { acquired = lease.WaitOne(0); }
        catch (AbandonedMutexException) { acquired = true; }
        if (!acquired) return busy;
        try { return work(); }
        finally { lease.ReleaseMutex(); }
    }

    internal async Task<OperationResult> Run(Func<Task<OperationResult>> operation, CancellationToken token, bool machineMutation = false)
    {
        if (Interlocked.CompareExchange(ref active, 1, 0) != 0) return new(Outcome.Busy, []);
        try
        {
            token.ThrowIfCancellationRequested();
            // WUA sessions and continuations use the process MTA regardless of the caller's UI context.
            if (!machineMutation) return await Task.Run(operation, token).ConfigureAwait(false);
            return await Task.Run(() => WithMutationLease(() => operation().GetAwaiter().GetResult(),
                new OperationResult(Outcome.Busy, [])), token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { return new(Outcome.Canceled, []); }
        catch (Exception error) { return OperationResult.Error(error); }
        finally { Volatile.Write(ref active, 0); }
    }
}
