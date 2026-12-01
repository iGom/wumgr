using System.Collections.Immutable;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using WuMgr.Core.Management;

namespace WuMgr.Core;

public sealed class UpdateManager
{
    private static readonly HttpClient Http = new();
    private readonly OperationGate gate = new();
    private readonly string clientName;
    private readonly InventoryCache cache;
    private readonly PackageTransfer transfer = new(Http);
    private readonly ManualPackages manual;
    private Inventory snapshot = Inventory.Empty;
    private WuaSession? session;
    private ImmutableList<UpdateSource> sources = [];
    private volatile bool hasLiveInventory;
    private (bool Readable, string? Hash, string? Error) liveCacheVersion;
    public string DownloadDirectory { get; }
    public Inventory Snapshot => Volatile.Read(ref snapshot);
    public IReadOnlyList<UpdateSource> Sources => Volatile.Read(ref sources);
    public bool Active => Volatile.Read(ref session) != null;
    public bool HasLiveInventory => hasLiveInventory;
    public bool Busy => gate.Busy;

    private readonly string? cacheSid;
    public string InventoryDirectory { get; }
    public UpdateManager(string workingDirectory, string clientName, string? cacheSid = null)
    {
        this.clientName = clientName;
        DownloadDirectory = Path.Combine(Path.GetFullPath(workingDirectory), "Updates");
        if (cacheSid != null && !SessionIdentity.ValidSid(cacheSid)) throw new ArgumentException("Invalid cache owner SID.");
        this.cacheSid = cacheSid;
        InventoryDirectory = cacheSid == null ? DownloadDirectory : Path.Combine(DownloadDirectory, "Accounts", cacheSid);
        cache = new(InventoryDirectory);
        manual = new(DownloadDirectory, transfer);
    }

    [DllImport("kernel32.dll")] private static extern uint GetACP();

    public Inventory ReadSavedInventory()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        var encoding = Encoding.GetEncoding((int)GetACP());
        if (cacheSid == null || File.Exists(Path.Combine(InventoryDirectory, "inventory.v1.json")))
            return cache.Read(encoding, CultureInfo.CurrentCulture).Inventory;
        var old = new InventoryCache(DownloadDirectory).Read(encoding, CultureInfo.CurrentCulture).Inventory;
        return ForAccount(old, cacheSid);
    }

    internal static Inventory ForAccount(Inventory old, string sid)
    {
        bool foreign = old.Offers.Any(o => o.Identity is {} key && key.UserSid != sid);
        return new([.. old.Offers.Where(o => o.Identity?.UserSid == sid || o.Identity == null && !foreign)], foreign ? [] : old.History);
    }

    public Task<OperationResult> InitializeAsync(bool loadCache, CancellationToken token = default) => gate.Run(() =>
    {
        if (loadCache && session == null)
        {
            try
            {
                Volatile.Write(ref snapshot, ReadSavedInventory());
            }
            catch (Exception e) { AppLog.Line("Cannot read update cache: {0}", e.Message); }
        }
        var native = session ?? new WuaSession(clientName);
        var discovered = native.Sources();
        Volatile.Write(ref sources, discovered.ToImmutableList());
        Volatile.Write(ref session, native);
        foreach (var service in discovered) AppLog.Line("{0}: {1}", service.Name, service.Id);
        try { Volatile.Write(ref snapshot, Snapshot with { History = native.History() }); }
        catch (COMException e)
        {
            return Task.FromResult(new OperationResult(Outcome.Partial, [], "History: " + e.Message, e.HResult));
        }
        return Task.FromResult(new OperationResult(Outcome.Succeeded, []));
    }, token);

    private WuaSession Native => session ?? throw new InvalidOperationException("WUA session is inactive.");

    public Task<OperationResult> RefreshHistoryAsync(CancellationToken token = default) => gate.Run(() =>
    {
        var history = Native.History();
        Volatile.Write(ref snapshot, Snapshot with { History = history });
        return Task.FromResult(new OperationResult(Outcome.Succeeded, []));
    }, token);

    public Task<OperationResult> SetSourceRegisteredAsync(Guid id, bool registered, CancellationToken token = default) => gate.Run(() =>
    {
        Native.Register(id.ToString(), registered);
        Volatile.Write(ref sources, Native.Sources().ToImmutableList());
        return Task.FromResult(new OperationResult(Outcome.Succeeded, []));
    }, token, machineMutation: true);

    public Task<OperationResult> CloseSessionAsync() => gate.Run(() =>
    {
        hasLiveInventory = false;
        manual.Clear();
        try { session?.ClearOffline(); }
        finally { Volatile.Write(ref session, null); Volatile.Write(ref sources, []); }
        return Task.FromResult(new OperationResult(Outcome.Succeeded, []));
    }, default);

    public Task<OperationResult> SearchAsync(SearchOptions options, IProgress<UpdateProgress>? progress = null,
        CancellationToken token = default) => gate.Run(async () =>
    {
        var native = Native;
        var expected = CacheVersion();
        hasLiveInventory = false;
        if (options.OfflineCab && options.RefreshCab)
        {
            AppLog.Line("Downloading wsusscn2.cab");
            native.ClearOffline();
            await transfer.Get(new Uri(options.CabUrl), DownloadDirectory, "wsusscn2.cab",
                p => progress?.Report(new(1,p,1,p,"wsusscn2.cab")), token).ConfigureAwait(false);
        }
        AppLog.Line("Searching for updates");
        native.ResetOffers();
        var offers = ImmutableArray.CreateBuilder<MsUpdate>();
        var observations = new List<ScopeObservation>();
        OperationResult? failure = null;
        foreach (var scope in SearchAudiences.Expand(options.Scope, false))
        {
            OperationResult result;
            int? count = null;
            try
            {
                token.ThrowIfCancellationRequested();
                progress?.Report(new(0, -1, 0, -1, "WUA · " + scope));
                var batch = native.Search(options with { Scope = scope }, DownloadDirectory, token);
                result = new(batch.Status, []);
                if (batch.Status is Outcome.Succeeded or Outcome.Partial)
                {
                    count = batch.Offers.Length;
                    offers.AddRange(batch.Offers);
                }
            }
            catch (OperationCanceledException) { result = new(Outcome.Canceled, []); }
            catch (NotSupportedException e) { result = new(Outcome.Skipped, [], e.Message, e.HResult); }
            catch (Exception e) { result = OperationResult.Error(e); }
            observations.Add(ScopeObservation.Create(scope, native.ActorSid, Reply.From(result), count, result.HResult));
            if (result.Status == Outcome.Canceled) return result with { Searches = observations };
            if (result.Status != Outcome.Succeeded) failure ??= result;
        }
        if (!observations.Any(s => s.Count.HasValue)) return failure! with { Searches = observations };
        Volatile.Write(ref snapshot, new(offers.ToImmutable(), Snapshot.History));
        hasLiveInventory = true;
        AppLog.Line("Found {0} pending updates.", offers.Count(o => o.State == MsUpdate.UpdateState.Pending));
        return Persist(new OperationResult(failure == null ? Outcome.Succeeded : Outcome.Partial, [], failure?.Detail)
            { Searches = observations }, expected);
    }, token, machineMutation: options.OfflineCab);

    public Task<OperationResult> ExecuteAsync(UpdateAction action, IEnumerable<UpdateIdentity?> selection,
        IProgress<UpdateProgress>? progress = null, CancellationToken token = default, bool acceptEula = false, bool nonInteractive = false, bool forceDownload = false)
    {
        var keys = selection.Distinct().ToArray();
        return gate.Run(async () =>
        {
            var native = Native;
            var expected = liveCacheVersion;
            var active = hasLiveInventory ? Snapshot.Offers.Where(o => o.Identity != null).ToDictionary(o => o.Identity!) : new Dictionary<UpdateIdentity,MsUpdate>();
            var rows = new List<ItemResult>();
            var selected = new List<MsUpdate>();
            foreach (var key in keys)
            {
                if (!hasLiveInventory || key == null || !native.Has(key) || !active.TryGetValue(key, out var offer))
                    rows.Add(new(key, Outcome.Skipped, Detail: "A current scan of the same source, revision and user is required."));
                else selected.Add(offer);
            }

            OperationResult? batchFailure = null;
            bool reboot = false;
            if (action is UpdateAction.Download or UpdateAction.Install or UpdateAction.Hide or UpdateAction.Unhide)
            {
                IEnumerable<IReadOnlyList<MsUpdate>> groups = action == UpdateAction.Install
                    ? UpdateBatch.InstallationGroups(selected) : new[] { selected };
                foreach (var group in groups)
                {
                    if (token.IsCancellationRequested || reboot)
                    {
                        rows.AddRange(group.Select(o => new ItemResult(o.Identity, token.IsCancellationRequested ? Outcome.Canceled : Outcome.Skipped,
                            Detail: reboot ? "Restart required before the next installation batch." : null)));
                        continue;
                    }
                    OperationResult result;
                    try { result = native.Change(action, group, progress, token, acceptEula, nonInteractive, forceDownload); }
                    catch (Exception e)
                    {
                        result = OperationResult.Error(e) with { Items = [.. group.Select(o =>
                            new ItemResult(o.Identity, Outcome.Failed, e.HResult, e.Message))] };
                    }
                    rows.AddRange(result.Items);
                    if (result.Status != Outcome.Succeeded) batchFailure = result;
                    reboot |= result.Reboot;
                }
            }
            else
            {
                for (int i = 0; i < selected.Count; i++)
                {
                    var offer = selected[i];
                    if (reboot && action is UpdateAction.ManualInstall or UpdateAction.Uninstall)
                    {
                        rows.Add(new(offer.Identity, Outcome.Skipped, Detail: "Restart required before the next package."));
                        continue;
                    }
                    void Report(int p) => progress?.Report(new(selected.Count,(i * 100 + Math.Max(p,0)) / selected.Count,i + 1,p,offer.Title));
                    try
                    {
                        token.ThrowIfCancellationRequested();
                        Report(0);
                        var result = action switch {
                            UpdateAction.ManualDownload => await manual.Download(offer, Report, token).ConfigureAwait(false),
                            UpdateAction.ManualInstall => await manual.Install(offer, token).ConfigureAwait(false),
                            UpdateAction.Uninstall => await ManualPackages.Uninstall(offer, token, nonInteractive).ConfigureAwait(false),
                            _ => throw new ArgumentOutOfRangeException(nameof(action))
                        };
                        rows.Add(result);
                        reboot |= result.Reboot;
                    }
                    catch (OperationCanceledException) when (token.IsCancellationRequested) { rows.Add(new(offer.Identity, Outcome.Canceled)); }
                    catch (Exception e) { rows.Add(new(offer.Identity, Outcome.Failed, e.HResult, e.Message)); }
                }
            }
            var summary = OperationResult.FromItems(rows);
            if (batchFailure is { } failed)
                summary = summary with { Status = summary.Status == Outcome.Succeeded ? failed.Status : summary.Status, HResult = failed.HResult, Detail = failed.Detail };
            summary = summary with { Reboot = summary.Reboot || reboot };
            if (!hasLiveInventory || selected.Count == 0) return summary;
            Volatile.Write(ref snapshot, Snapshot with { Offers = UpdateBatch.Apply(Snapshot.Offers, action, summary) });
            // An external installer or a pending reboot requires a new WUA observation of applicability.
            if ((action is UpdateAction.ManualInstall or UpdateAction.Uninstall && rows.Any(r => r.ExitCode.HasValue))
                || (action == UpdateAction.Install && summary.Reboot))
            {
                hasLiveInventory = false;
                AppLog.Line("Rescan to refresh installation state.");
            }
            return Persist(summary, expected);
        }, token, machineMutation: true);
    }

    private (bool Readable, string? Hash, string? Error) CacheVersion()
    {
        try { return (true, cache.Version(), null); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return (false, null, e.Message); }
    }

    private OperationResult Persist(OperationResult result, (bool Readable, string? Hash, string? Error) version)
    {
        liveCacheVersion = version;
        try
        {
            if (!version.Readable) throw new IOException(version.Error);
            liveCacheVersion = (true, cache.Write(Snapshot, version.Hash), null);
            return result;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AppLog.Line("Inventory cache: {0}", ex.Message);
            return result with { Status = result.Status == Outcome.Succeeded ? Outcome.Partial : result.Status, Detail = ex.Message };
        }
    }
}
