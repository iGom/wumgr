using WuMgr.Core;

namespace wumgr;

// Compatibility adapter for the existing form. The backend owns WUA, transfer and installation.
internal sealed class WuAgent
{
    internal enum AgentOperation { None, CheckingUpdates, PreparingCheck, DownloadingUpdates, InstallingUpdates, PreparingUpdates, RemoveingUpdates, CancelingOperation, ChangingVisibility }
    internal enum RetCodes { InProgress = 2, Success = 1, Undefined = 0, AccessError = -1, Busy = -2, DownloadFailed = -3,
        InstallFailed = -4, NoUpdated = -5, InternalError = -6, FileNotFound = -7, Partial = -8, Abborted = -99 }
    internal sealed record UpdatesArgs(bool Found);
    internal sealed record FinishedArgs(AgentOperation Op, RetCodes Ret, bool RebootNeeded);
    public const string MsUpdGUID = "7971f918-a847-4430-9279-4a52d1efe18d";

    private readonly UpdateManager manager;
    private CancellationTokenSource? cancel;
    private AgentOperation operation;
    private bool closing;

    internal WuAgent(string directory, string name) => manager = new(directory, name);
    internal IReadOnlyList<MsUpdate> mUpdateHistory => manager.Snapshot.History;
    internal IReadOnlyList<MsUpdate> mPendingUpdates => Offers(MsUpdate.UpdateState.Pending);
    internal IReadOnlyList<MsUpdate> mHiddenUpdates => Offers(MsUpdate.UpdateState.Hidden);
    internal IReadOnlyList<MsUpdate> mInstalledUpdates => Offers(MsUpdate.UpdateState.Installed);
    private MsUpdate[] Offers(MsUpdate.UpdateState state) => manager.Snapshot.Offers.Where(o => o.State == state).ToArray();
    internal IReadOnlyList<string> mServiceList => manager.Sources.Select(s => s.Name).ToArray();
    internal string dlPath => manager.DownloadDirectory;
    internal bool IsActive() => manager.Active;
    internal bool IsValid() => manager.HasLiveInventory;
    internal bool IsBusy() => operation != AgentOperation.None || manager.Busy;
    internal AgentOperation CurOperation() => operation;
    internal event EventHandler<UpdateProgress>? Progress;
    internal event EventHandler<UpdatesArgs>? UpdatesChaged;
    internal event EventHandler<FinishedArgs>? Finished;

    internal bool Init()
    {
        Check(manager.InitializeAsync(Program.IniReadValue("Options","LoadLists","0") != "0"));
        return manager.Active;
    }
    internal void UnInit() => Check(manager.CloseSessionAsync());
    internal void Shutdown()
    {
        closing = true;
        cancel?.Cancel();
        // Application.Run has returned. Complete WUA cleanup on a worker without posting to a closed form.
        var pending = activeWork;
        if (pending != null)
        {
            try { pending.GetAwaiter().GetResult(); } catch (Exception e) { AppLog.Line(e.Message); }
        }
        UnInit();
    }
    internal bool TestService(string id) => manager.Sources.Any(s => s.Id.Equals(id,StringComparison.OrdinalIgnoreCase));
    internal string GetServiceName(string id, bool add)
    {
        if (!TestService(id) && add) EnableService(id, true);
        return manager.Sources.FirstOrDefault(s => s.Id.Equals(id,StringComparison.OrdinalIgnoreCase))?.Name ?? "";
    }
    internal void EnableService(string id, bool enable)
    {
        if (Guid.TryParse(id, out var guid)) Check(manager.SetSourceRegisteredAsync(guid, enable));
    }
    internal void UpdateHistory() => Check(manager.RefreshHistoryAsync());
    internal bool TestWuAuServ()
    {
        try { return UpdateService.Running(); } catch (Exception e) { AppLog.Line(e.Message); return false; }
    }
    internal void EnableWuAuServ(bool enable = true)
    {
        try { UpdateService.SetEnabled(enable); } catch (Exception e) { AppLog.Line(e.Message); }
    }
    private static bool Check(Task<OperationResult> task)
    {
        var result = task.GetAwaiter().GetResult();
        if (result.Status == Outcome.Succeeded) return true;
        AppLog.Line(result.Detail ?? result.Status.ToString());
        return false;
    }

    internal RetCodes SearchForUpdates(string source, bool old) => Search(new(source, IncludeSuperseded: old));
    internal RetCodes SearchForUpdates(bool refresh, bool old) => Search(new(null, true, refresh, old,
        Program.IniReadValue("Options", "OfflineCab", "https://go.microsoft.com/fwlink/p/?LinkID=74689")));
    private RetCodes Search(SearchOptions options) => Start(AgentOperation.CheckingUpdates,
        (p,t) => manager.SearchAsync(options, p, t), found: true);
    internal RetCodes DownloadUpdates(List<MsUpdate> rows, bool install = false) => Transfer(rows, false, install);
    internal RetCodes DownloadUpdatesManually(List<MsUpdate> rows, bool install = false) => Transfer(rows, true, install);
    private RetCodes Transfer(List<MsUpdate> rows, bool manual, bool install)
    {
        var keys = rows.Select(r => r.Identity).ToArray();
        IProgress<CancellationToken> phase = new Progress<CancellationToken>(token =>
        {
            if (cancel?.Token == token && !token.IsCancellationRequested)
            {
                operation = AgentOperation.InstallingUpdates;
                Progress?.Invoke(this, new(-1,0,0,0,""));
            }
        });
        return Start(install ? AgentOperation.PreparingUpdates : AgentOperation.DownloadingUpdates, async (p,t) =>
        {
            var result = await manager.ExecuteAsync(manual ? UpdateAction.ManualDownload : UpdateAction.Download, keys, p, t, acceptEula: true).ConfigureAwait(false);
            if (!install || result.Status != Outcome.Succeeded) return result;
            if (t.IsCancellationRequested) return result with { Status = Outcome.Canceled, Detail = "Download finished. Installation canceled." };
            phase.Report(t);
            // Only the Install button requests this second, explicit operation. Failed batches never reach it.
            return await manager.ExecuteAsync(manual ? UpdateAction.ManualInstall : UpdateAction.Install, keys, p, t, acceptEula: true).ConfigureAwait(false);
        }, install: install);
    }
    internal RetCodes UnInstallUpdatesManually(List<MsUpdate> rows) => Start(AgentOperation.RemoveingUpdates,
        (p,t) => manager.ExecuteAsync(UpdateAction.Uninstall, rows.Select(r => r.Identity), p, t));
    internal void HideUpdates(List<MsUpdate> rows, bool hide) => Start(AgentOperation.ChangingVisibility,
        (p,t) => manager.ExecuteAsync(hide ? UpdateAction.Hide : UpdateAction.Unhide, rows.Select(r => r.Identity), p, t));
    internal void CancelOperations()
    {
        if (cancel == null) return;
        operation = AgentOperation.CancelingOperation;
        cancel.Cancel();
    }

    private Task<OperationResult>? activeWork;
    private RetCodes Start(AgentOperation op, Func<IProgress<UpdateProgress>,CancellationToken,Task<OperationResult>> work,
        bool found = false, bool install = false)
    {
        if (IsBusy() || closing) return RetCodes.Busy;
        var source = new CancellationTokenSource();
        cancel = source;
        operation = op;
        var progress = new Progress<UpdateProgress>(p => { if (cancel == source) Progress?.Invoke(this,p); });
        Progress?.Invoke(this,new(-1,0,0,0,""));
        activeWork = work(progress,source.Token);
        _ = Finish(activeWork,source,op,found,install);
        return RetCodes.InProgress;
    }
    private async Task Finish(Task<OperationResult> work, CancellationTokenSource source, AgentOperation op, bool found, bool install)
    {
        OperationResult result;
        try { result = await work; }
        catch (Exception e) { result = new(Outcome.Failed, [], e.Message, e.HResult); }
        finally { cancel = null; activeWork = null; source.Dispose(); }
        if (closing) return;
        if (install) op = AgentOperation.InstallingUpdates;
        operation = op;
        if (result.Detail != null) AppLog.Line(result.Detail);
        foreach (var item in result.Items)
            AppLog.Line("{0} {1}: {2} {3} {4}", item.Identity?.UpdateId, item.Status, item.Detail,
                item.HResult is int hr ? $"HRESULT 0x{hr:X8}" : "", item.ExitCode is int exit ? $"exit {exit}" : "");
        if (!found || result.Status is Outcome.Succeeded or Outcome.Partial)
            UpdatesChaged?.Invoke(this,new(found));
        operation = AgentOperation.None;
        var code = result.Status switch {
            Outcome.Succeeded => RetCodes.Success, Outcome.Busy => RetCodes.Busy, Outcome.Canceled => RetCodes.Abborted,
            Outcome.Partial => RetCodes.Partial, Outcome.Skipped => RetCodes.NoUpdated,
            _ when result.HResult == unchecked((int)0x80070005) => RetCodes.AccessError,
            _ when op == AgentOperation.DownloadingUpdates => RetCodes.DownloadFailed,
            _ when op == AgentOperation.InstallingUpdates => RetCodes.InstallFailed, _ => RetCodes.InternalError
        };
        Finished?.Invoke(this,new(op,code,result.Reboot));
    }
}
