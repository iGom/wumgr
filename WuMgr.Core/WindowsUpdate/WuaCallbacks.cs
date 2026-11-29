using System.Runtime.InteropServices;
using WUApiLib;

namespace WuMgr.Core;

[ComVisible(true), ClassInterface(ClassInterfaceType.None)]
public sealed class WuaCallbacks : ISearchCompletedCallback, IDownloadCompletedCallback, IDownloadProgressChangedCallback,
    IInstallationCompletedCallback, IInstallationProgressChangedCallback, IDisposable
{
    private readonly ManualResetEventSlim completed = new();
    private readonly IProgress<UpdateProgress>? progress;
    internal WuaCallbacks(IProgress<UpdateProgress>? progress) => this.progress = progress;

    internal T End<T>(CancellationToken token, Action abort, Func<T> end, Action cleanup)
    {
        try
        {
            // End, RequestAbort and CleanUp belong to the same MTA worker as Begin.
            if (token.CanBeCanceled && WaitHandle.WaitAny([completed.WaitHandle, token.WaitHandle]) == 1)
            {
                try { abort(); }
                catch (COMException e) { AppLog.Line("RequestAbort: {0} (0x{1:X8})", e.Message, e.HResult); }
            }
            completed.Wait();
            return end();
        }
        finally
        {
            try { cleanup(); }
            catch (COMException e) { AppLog.Line("WUA CleanUp: {0} (0x{1:X8})", e.Message, e.HResult); }
            GC.KeepAlive(this);
        }
    }

    public void Invoke(ISearchJob job, ISearchCompletedCallbackArgs args) => completed.Set();
    public void Invoke(IDownloadJob job, IDownloadCompletedCallbackArgs args) => completed.Set();
    public void Invoke(IInstallationJob job, IInstallationCompletedCallbackArgs args) => completed.Set();
    public void Invoke(IDownloadJob job, IDownloadProgressChangedCallbackArgs args) =>
        Report(job.Updates, args.Progress.CurrentUpdateIndex, args.Progress.PercentComplete, args.Progress.CurrentUpdatePercentComplete);
    public void Invoke(IInstallationJob job, IInstallationProgressChangedCallbackArgs args) =>
        Report(job.Updates, args.Progress.CurrentUpdateIndex, args.Progress.PercentComplete, args.Progress.CurrentUpdatePercentComplete);
    private void Report(IUpdateCollection updates, int index, int percent, int itemPercent)
    {
        if (progress != null && index >= 0 && index < updates.Count)
            progress.Report(new(updates.Count, percent, index + 1, itemPercent, updates[index].Title));
    }
    public void Dispose() => completed.Dispose();
}
