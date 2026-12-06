using WuMgr.Core;

namespace WuMgr.UnitTests;

internal static class DownloadDeadlineTests
{
    internal static Task Run()
    {
        foreach (string scenario in new[] { "idle", "total", "cancel", "recovery", "late", "abort_error", "end_error" })
        {
            using var cancel = new CancellationTokenSource();
            var completion = new TaskCompletionSource();
            var end = new TaskCompletionSource<string>();
            var cleanup = new TaskCompletionSource();
            int second=0, aborts=0;
            decimal bytes=0;
            void Finish()
            {
                completion.TrySetResult();
                if (scenario == "end_error") end.TrySetException(new IOException("end"));
                else end.TrySetResult("native result");
                cleanup.TrySetResult();
            }
            var result=DownloadJob.Observe(Guid.Empty,"fixture",DateTimeOffset.UnixEpoch,new(3,8),
                completion.Task,end.Task,cleanup.Task,()=> (bytes,second),cancel.Token,() => {
                    aborts++;
                    if (scenario == "abort_error") return Task.FromException<bool>(new IOException("abort"));
                    if (scenario != "late") Finish();
                    return Task.FromResult(true);
                },()=>TimeSpan.FromSeconds(second),() => {
                    second++;
                    if (scenario is "total" or "recovery") bytes++;
                    if (scenario == "cancel" && second == 1) cancel.Cancel();
                    if (scenario == "end_error" || scenario == "recovery" && second == 6) Finish();
                    if (second>30) throw new Exception("Unbounded job");
                });
            var job=result.Job;
            string? expected=scenario switch { "total"=>"download_timeout", "cancel"=>"canceled",
                "recovery"=>null, "end_error"=>"download_end_failed", _=>"download_no_progress" };
            if (job.LocalCode != expected || aborts != (scenario is "recovery" or "end_error" ? 0 : 1) ||
                scenario is "late" or "abort_error" && (job.Cleanup != "unconfirmed" || second != 23 || result.Value != null) ||
                scenario == "abort_error" && job.AbortHResult == null ||
                scenario == "end_error" && (job.EndHResult == null || job.Cleanup != "confirmed"))
                throw new Exception("Incorrect WUA deadline result: "+scenario);
        }
        return Task.CompletedTask;
    }
}
