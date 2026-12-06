using System.Diagnostics;
using ManagedScheduler = System.Threading.Tasks.TaskScheduler;

namespace WuMgr.Core;

public sealed record DownloadLimits(int NoProgressSeconds = 300, int TotalSeconds = 1800)
{
    public const int CleanupSeconds = 20;
    public static bool Valid(int n) => n is >= 1 and <= 86400;
}
public sealed record DownloadJobEvidence(Guid Correlation, string Client, DateTimeOffset StartedUtc, long ElapsedMs,
    DownloadLimits Limits, decimal BytesDownloaded, long ProgressCallbacks, string? StopReason, string Abort,
    bool CompletionObserved, string End, string Cleanup, int? AbortHResult, int? EndHResult, int? CleanupHResult)
{
    public string? LocalCode => StopReason switch {
        "user_cancel" => "canceled", "no_progress_timeout" => "download_no_progress",
        "total_timeout" => "download_timeout", _ when Cleanup != "confirmed" => "download_cleanup_unconfirmed",
        _ when End != "confirmed" => "download_end_failed", _ => null
    };
}
internal sealed record DownloadCompletion<T>(T? Value, DownloadJobEvidence Job) where T : class;

// All tasks below belong to one IDownloadJob. No global WUA/DO cancellation.
internal static class DownloadJob
{
    internal static DownloadCompletion<T> Run<T>(Guid correlation, string client, DateTimeOffset started,
        DownloadLimits limits, Task completed, Func<(decimal Bytes,long Callbacks)> progress,
        CancellationToken token, Action abort, Func<T> end, Action cleanup) where T : class
    {
        var timer=Stopwatch.StartNew();
        // CleanUp waits for the provider; only schedule it after the completion callback and EndDownload.
        var final = completed.ContinueWith(_=>end(), CancellationToken.None, TaskContinuationOptions.None, ManagedScheduler.Default);
        var released = final.ContinueWith(t=> { _=t.Exception; cleanup(); }, CancellationToken.None, TaskContinuationOptions.None, ManagedScheduler.Default);
        _ = released.ContinueWith(t=> { _=t.Exception; }, CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted, ManagedScheduler.Default);
        Task<bool> Abort() => Task.Run(() => {
            if (completed.IsCompleted) return false;
            abort();
            return true;
        });
        return Observe(correlation,client,started,limits,completed,final,released,progress,token,Abort,
            () => timer.Elapsed, () => Thread.Sleep(100));
    }

    // Fake clock and provider tasks exercise the same wait, race and result logic without COM.
    internal static DownloadCompletion<T> Observe<T>(Guid id, string client, DateTimeOffset started, DownloadLimits limits,
        Task completed, Task<T> final, Task released, Func<(decimal Bytes,long Callbacks)> progress, CancellationToken token,
        Func<Task<bool>> requestAbort, Func<TimeSpan> elapsed, Action wait) where T : class
    {
        Task<bool>? abort = null;
        TimeSpan lastAdvance=TimeSpan.Zero;
        TimeSpan? finishing=null;
        string? reason=null;
        decimal bytes=0;
        long callbacks=0;
        while (true)
        {
            var now=elapsed();
            var sample=progress();
            callbacks=sample.Callbacks;
            if (sample.Bytes > bytes) { bytes=sample.Bytes; lastAdvance=now; }
            if (completed.IsCompleted) finishing ??= now;
            else if (abort == null)
            {
                reason = token.IsCancellationRequested ? "user_cancel" :
                    now.TotalSeconds >= limits.TotalSeconds ? "total_timeout" :
                    (now-lastAdvance).TotalSeconds >= limits.NoProgressSeconds ? "no_progress_timeout" : null;
                if (reason != null)
                {
                    finishing=now;
                    abort=requestAbort();
                    _ = abort.ContinueWith(t=> { _=t.Exception; }, CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted, ManagedScheduler.Default);
                }
            }
            if (released.IsCompleted && (abort?.IsCompleted ?? true)) break;
            if (finishing is {} since && (now-since).TotalSeconds >= DownloadLimits.CleanupSeconds) break;
            wait();
        }
        bool completionWon = abort?.IsCompletedSuccessfully == true && !abort.Result;
        string abortState = abort == null ? "not_requested" : completionWon ? "completion_won" :
            abort.IsFaulted ? "failed" : abort.IsCompletedSuccessfully ? "requested" : "unconfirmed";
        string State(Task task) => task.IsCompletedSuccessfully ? "confirmed" : task.IsFaulted ? "failed" : "unconfirmed";
        return new(final.IsCompletedSuccessfully ? final.Result : null,
            new(id,client,started,(long)elapsed().TotalMilliseconds,limits,bytes,callbacks,completionWon ? null : reason,
                abortState,completed.IsCompleted,State(final),State(released),abort?.Exception?.GetBaseException().HResult,
                final.Exception?.GetBaseException().HResult,released.Exception?.GetBaseException().HResult));
    }
}
