namespace WuMgr.Core;

// Only one operation may change a session's live offers, source or installation state.
internal sealed class OperationGate
{
    private int active;
    internal bool Busy => Volatile.Read(ref active) != 0;

    internal async Task<OperationResult> Run(Func<Task<OperationResult>> operation, CancellationToken token, bool machineMutation = false)
    {
        if (Interlocked.CompareExchange(ref active, 1, 0) != 0) return new(Outcome.Busy, []);
        try
        {
            token.ThrowIfCancellationRequested();
            // WUA sessions and continuations use the process MTA regardless of the caller's UI context.
            if (!machineMutation) return await Task.Run(operation, token).ConfigureAwait(false);
            return await Task.Run(() =>
            {
                // A named mutex is thread-affine. Acquire and release on the same MTA worker.
                using var lease = new Mutex(false, @"Global\WuMgr.UpdateMutation");
                bool acquired;
                try { acquired = lease.WaitOne(0); }
                catch (AbandonedMutexException) { acquired = true; }
                if (!acquired) return new OperationResult(Outcome.Busy, []);
                try { return operation().GetAwaiter().GetResult(); }
                finally { lease.ReleaseMutex(); }
            }, token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { return new(Outcome.Canceled, []); }
        catch (Exception error) { return OperationResult.Error(error); }
        finally { Volatile.Write(ref active, 0); }
    }
}
