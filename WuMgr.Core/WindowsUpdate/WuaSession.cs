using System.Collections.Immutable;
using System.Security.Principal;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.ComponentModel;
using WUApiLib;

namespace WuMgr.Core;

internal sealed class WuaSession
{
    private readonly UpdateSession session = new();
    private readonly UpdateServiceManager services = new();
    private readonly string sid;
    private const string CabServicePrefix = "Offline Sync Service (WuMgr:";
    private static string CabServiceName()
    {
        using var process = Process.GetCurrentProcess();
        return $"{CabServicePrefix}{process.Id}:{process.StartTime.ToUniversalTime().Ticks})";
    }
    private readonly Dictionary<UpdateIdentity,IUpdate> live = [];
    internal IUpdate? Lookup(UpdateIdentity key) => live.GetValueOrDefault(key);
    internal string ActorSid => sid;
    internal void ResetOffers() => live.Clear();
    private IUpdateService? offline;
    internal WuaSession(string clientName)
    {
        using var identity = WindowsIdentity.GetCurrent(TokenAccessLevels.Query);
        sid = identity.User?.Value ?? throw new InvalidOperationException("Missing caller SID.");
        session.ClientApplicationID = clientName;
        var info = new WindowsUpdateAgentInfo();
        AppLog.Line("Windows Update Agent Version: {0}.{1} ({2})", info.GetInfo("ApiMajorVersion"),
            info.GetInfo("ApiMinorVersion"), info.GetInfo("ProductVersionString"));
    }

    internal ImmutableArray<UpdateSource> Sources() =>
        [.. services.Services.Cast<IUpdateService2>().Where(s => s.Name != "Offline Sync Service" && !s.Name.StartsWith(CabServicePrefix, StringComparison.Ordinal))
            .Select(s => new UpdateSource(s.Name, s.ServiceID, s.IsManaged, s.IsDefaultAUService))];

    internal void Register(string id, bool enable)
    {
        if (enable)
            services.AddService2(id, (int)(tagAddServiceFlag.asfAllowOnlineRegistration |
                tagAddServiceFlag.asfAllowPendingRegistration | tagAddServiceFlag.asfRegisterServiceWithAU), "");
        else services.RemoveService(id);
    }

    internal ImmutableArray<MsUpdate> History()
    {
        var searcher = session.CreateUpdateSearcher();
        int count = searcher.GetTotalHistoryCount();
        if (count == 0) return [];
        return [.. searcher.QueryHistory(0, count).Cast<IUpdateHistoryEntry2>().Where(h => h.Title != null)
            .Select(h => new MsUpdate { UUID = h.UpdateIdentity.UpdateID, HistoryRevision = h.UpdateIdentity.RevisionNumber,
                HistoryAction = (HistoryOperation)h.Operation, HistoryServiceId = HistoryService(h),
                Title = h.Title, Description = h.Description, Category = Category(h.Categories), Date = h.Date,
                ApplicationID = h.ClientApplicationID, SupportUrl = h.SupportUrl, ResultCode = (int)h.ResultCode,
                HResult = h.HResult, UnmappedResultCode = h.UnmappedResultCode, HistoryKind = HistoryType(h.Categories),
                Classification = CategoryName(h.Categories,"UpdateClassification"), Product = CategoryName(h.Categories,"Product"), State = MsUpdate.UpdateState.History })];
    }

    // Run only for an explicitly requested CAB scan. Other sessions can own active scan services.
    private void RemoveAbandonedCabServices()
    {
        foreach (var service in services.Services.Cast<IUpdateService>().ToArray())
        {
            string name = service.Name;
            if (!name.StartsWith(CabServicePrefix, StringComparison.Ordinal) || !name.EndsWith(')')) continue;
            var owner = name[CabServicePrefix.Length..^1].Split(':');
            if (owner.Length != 2 || !int.TryParse(owner[0], out int pid) || !long.TryParse(owner[1], out long ticks)) continue;
            try
            {
                using var process = Process.GetProcessById(pid);
                if (process.StartTime.ToUniversalTime().Ticks == ticks) continue;
            }
            catch (ArgumentException) { /* Process exited. */ }
            catch (InvalidOperationException) { /* Process exited during lookup. */ }
            catch (Win32Exception) { continue; } // Ownership cannot be checked for this process.
            if (service.IsScanPackageService) services.RemoveService(service.ServiceID);
        }
    }

    internal void ClearOffline()
    {
        if (offline == null) return;
        live.Clear();
        services.RemoveService(offline.ServiceID);
        offline = null;
    }

    internal (ImmutableArray<MsUpdate> Offers, Outcome Status, List<WuaPropertyIssue> Issues) Search(SearchOptions options, string directory, CancellationToken token)
    {
        var searcher = session.CreateUpdateSearcher();
        searcher.IncludePotentiallySupersededUpdates = options.IncludeSuperseded;
        if (options.LocalMetadata) searcher.Online = false;
        string source;
        if (options.OfflineCab)
        {
            if (offline == null)
            {
                RemoveAbandonedCabServices();
                AppLog.Line("Registering offline CAB scan service.");
                offline = services.AddScanPackageService(CabServiceName(), Path.Combine(directory,"wsusscn2.cab"));
            }
            searcher.ServerSelection = ServerSelection.ssOthers;
            searcher.ServiceID = offline.ServiceID;
            // WUA assigns a temporary service ID each time the same offline catalogue is registered.
            using var cab = File.OpenRead(Path.Combine(directory, "wsusscn2.cab"));
            source = "cab-" + Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(cab));
        }
        else
        {
            ClearOffline();
            var sources = Sources();
            var selected = string.IsNullOrWhiteSpace(options.Source) ? sources.FirstOrDefault(s => s.Default)
                : sources.FirstOrDefault(s => s.Id.Equals(options.Source, StringComparison.OrdinalIgnoreCase)
                    || s.Name.Equals(options.Source, StringComparison.OrdinalIgnoreCase))
                  ?? throw new InvalidOperationException("Unknown update source: " + options.Source);
            source = selected?.Id ?? "default";
            if (string.IsNullOrWhiteSpace(options.Source)) searcher.ServerSelection = ServerSelection.ssDefault;
            else if (selected!.Managed) searcher.ServerSelection = ServerSelection.ssManagedServer;
            else if (selected.Id.Equals("9482f4b4-e343-43b6-b170-9a65bc822c77", StringComparison.OrdinalIgnoreCase))
                searcher.ServerSelection = ServerSelection.ssWindowsUpdate;
            else { searcher.ServerSelection = ServerSelection.ssOthers; searcher.ServiceID = selected.Id; }
        }
        Management.SearchAudiences.Apply(searcher, options.Scope);
        const string query = "(IsInstalled = 0 and IsHidden = 0 and DeploymentAction=*) or (IsInstalled = 1 and IsHidden = 0 and DeploymentAction=*) or (IsHidden = 1 and DeploymentAction=*)";
        token.ThrowIfCancellationRequested();
        using var callback = new WuaCallbacks(null);
        var job = searcher.BeginSearch(query, callback, null);
        var result = callback.End(token,job.RequestAbort,() => searcher.EndSearch(job),job.CleanUp);
        var status = Status(result.ResultCode);
        if (status == Outcome.Failed && result.Warnings.Count > 0)
            throw new COMException(result.Warnings[0].Message, result.Warnings[0].HResult);
        var issues = new List<WuaPropertyIssue>();
        if (status is not (Outcome.Succeeded or Outcome.Partial)) return ([], status, issues);
        var updates = result.Updates;
        var offers = WuaProjection.Collect(updates.Count, i => updates[i], u => Identity(source, u.Identity, options.Scope),
            Project, source, options.Scope.ToString(), issues, live, token);
        return (DeviceVersions.Enrich(offers), issues.Count > 0 ? Outcome.Partial : status, issues);
    }

    private static string? HistoryService(IUpdateHistoryEntry2 history)
    {
        try { return Guid.TryParse(history.ServiceID, out var service) ? service.ToString() : null; }
        catch (COMException) { return null; }
    }

    private UpdateIdentity Identity(string source, IUpdateIdentity id, Management.SearchAudience scope) =>
        new(source.ToLowerInvariant(), Guid.Parse(id.UpdateID), id.RevisionNumber, sid, scope.ToString());

    private static string? CategoryName(ICategoryCollection categories,string type) =>
        categories.Cast<ICategory>().FirstOrDefault(c => c.Type == type)?.Name;

    private static string? HistoryType(ICategoryCollection categories)
    {
        foreach (ICategory category in categories)
            if (category.Type == "UpdateClassification" && Guid.TryParse(category.CategoryID,out var id))
                return id == new Guid("ebfc1fc5-71a4-4f7b-9aca-3b9a503104a0") ? "Drivers" : null;
        return null;
    }

    private static string Category(ICategoryCollection categories)
    {
        string product = "", classification = "";
        foreach (ICategory c in categories)
        {
            if (c.Type == "Product") product = c.Name;
            if (c.Type == "UpdateClassification") classification = c.Name;
        }
        return product.Length == 0 ? classification : product + "; " + classification;
    }

    private static MsUpdate Project(IUpdate u, WuaProjection reader)
    {
        var urls = ImmutableArray.CreateBuilder<string>();
        void Add(IUpdateDownloadContentCollection contents)
        {
            foreach (IUpdateDownloadContent2 content in contents)
            {
                bool? delta = reader.Get<bool?>("IsDeltaCompressedContent", () => content.IsDeltaCompressedContent, null);
                if (delta != false) continue;
                var url = reader.Get("DownloadUrl", () => content.DownloadUrl, "");
                if (!string.IsNullOrWhiteSpace(url)) urls.Add(url);
            }
        }
        reader.Get("DownloadContents", () => { Add(u.DownloadContents); return true; }, false);
        if (urls.Count == 0)
            reader.Get("BundledUpdates.DownloadContents", () => { foreach (IUpdate child in u.BundledUpdates) Add(child.DownloadContents); return true; }, false);
        reader.Flag("IsBeta", MsUpdate.UpdateAttr.Beta, () => u.IsBeta);
        reader.Flag("IsDownloaded", MsUpdate.UpdateAttr.Downloaded, () => u.IsDownloaded);
        reader.Flag("IsHidden", MsUpdate.UpdateAttr.Hidden, () => u.IsHidden);
        reader.Flag("IsInstalled", MsUpdate.UpdateAttr.Installed, () => u.IsInstalled);
        reader.Flag("IsMandatory", MsUpdate.UpdateAttr.Mandatory, () => u.IsMandatory);
        reader.Flag("IsUninstallable", MsUpdate.UpdateAttr.Uninstallable, () => u.IsUninstallable);
        reader.Flag("AutoSelectOnWebSites", MsUpdate.UpdateAttr.AutoSelect, () => u.AutoSelectOnWebSites);
        reader.Flag("InstallationBehavior.Impact", MsUpdate.UpdateAttr.Exclusive, () => u.InstallationBehavior.Impact == InstallationImpact.iiRequiresExclusiveHandling);
        reader.Flag("InstallationBehavior.RebootBehavior", MsUpdate.UpdateAttr.Reboot, () => u.InstallationBehavior.RebootBehavior == InstallationRebootBehavior.irbAlwaysRequiresReboot);
        var kind = reader.Get("Type", () => u.Type switch { UpdateType.utSoftware => OfferKind.Software, UpdateType.utDriver => OfferKind.Driver, _ => OfferKind.Unknown },OfferKind.Unknown);
        var key = reader.Key!;
        var offer = new MsUpdate { UUID=key.UpdateId.ToString(), Kind=kind, Title=reader.Get("Title", () => u.Title,key.UpdateId.ToString()),
            Description=reader.Get("Description", () => u.Description,""), KB=reader.Get("KBArticleIDs", () => u.KBArticleIDs.Count > 0 ? "KB"+u.KBArticleIDs[0] : "KBUnknown","KBUnknown"),
            Classification=reader.Get("Categories.UpdateClassification", () => CategoryName(u.Categories,"UpdateClassification"),null),
            Product=reader.Get("Categories.Product", () => CategoryName(u.Categories,"Product"),null), Category=reader.Get("Categories", () => Category(u.Categories),""),
            Date=reader.Get("LastDeploymentChangeTime", () => u.LastDeploymentChangeTime,default), Size=reader.Get("MaxDownloadSize", () => u.MaxDownloadSize,0m),
            SupportUrl=reader.Get("SupportUrl", () => u.SupportUrl,""), Downloads=urls.ToImmutable() };
        if (kind != OfferKind.Driver || u is not IWindowsDriverUpdate driver) return offer;
        var version = DeviceVersions.Offered(offer.Title);
        return offer with { OfferedVersion=version, VersionSource=version == null ? null : "WUA title",
            DriverClass=reader.Get<string?>("DriverClass", () => driver.DriverClass,null),
            DriverModel=reader.Get<string?>("DriverModel", () => driver.DriverModel,null),
            DriverManufacturer=reader.Get<string?>("DriverManufacturer", () => driver.DriverManufacturer,null),
            HardwareId=reader.Get<string?>("DriverHardwareID", () => driver.DriverHardwareID,null),
            DriverDate=reader.Get<DateTime?>("DriverVerDate", () => driver.DriverVerDate,null) };
    }

    internal bool Has(UpdateIdentity key) => live.ContainsKey(key);

    internal OperationResult Change(UpdateAction action, IReadOnlyList<MsUpdate> selection, IProgress<UpdateProgress>? progress, CancellationToken token, bool acceptEula, bool nonInteractive, bool forceDownload, DownloadLimits limits)
    {
        var rows = new List<ItemResult>();
        var submitted = new List<MsUpdate>();
        var updates = new UpdateCollection();
        foreach (var item in selection)
        {
            if (item.Identity is not { } key || !live.TryGetValue(key, out var u))
            { rows.Add(new(item.Identity, Outcome.Skipped, Detail: "Missing live revision.")); continue; }
            try
            {
                if (token.IsCancellationRequested) { rows.Add(new(key, Outcome.Canceled)); continue; }
                if (action is UpdateAction.Hide or UpdateAction.Unhide)
                {
                    var visibility = Management.HiddenRevision.Change(u,key,action == UpdateAction.Hide);
                    var detail = visibility.Data is Management.PolicyChange change ? $"{visibility.Message} Journal {change.Id:D}" : visibility.Message;
                    rows.Add(new(key,visibility.ExitCode == 0 ? Outcome.Succeeded : Outcome.Failed,
                        (visibility.Data as Management.PolicyChange)?.Steps.FirstOrDefault()?.HResult,detail));
                    continue;
                }
                if (!u.EulaAccepted)
                {
                    if (!acceptEula) { rows.Add(new(key, Outcome.Skipped, Detail: "EULA acceptance is required.")); continue; }
                    u.AcceptEula();
                }
                if (action == UpdateAction.Install && (item.Attributes & (int)MsUpdate.UpdateAttr.Downloaded) == 0 && !u.IsDownloaded)
                { rows.Add(new(key, Outcome.Skipped, Detail: "Download required.")); continue; }
                updates.Add(u);
                submitted.Add(item);
            }
            catch (Exception e) { rows.Add(new(key, Outcome.Failed, e.HResult, e.Message)); }
        }
        if (submitted.Count == 0) return OperationResult.FromItems(rows);
        using var callback = new WuaCallbacks(progress);
        OperationResultCode overall;
        int globalHr;
        DownloadJobEvidence? downloadJob = null;
        bool reboot = false;
        try
        {
            if (action == UpdateAction.Download)
            {
                var downloader = session.CreateUpdateDownloader();
                downloader.Updates = updates;
                downloader.IsForced = forceDownload;
                var id = Guid.NewGuid();
                var started = DateTimeOffset.UtcNow;
                var job = downloader.BeginDownload(callback,callback,id.ToString("D"));
                var finished = callback.FinishDownload(id,"WuMgr",started,limits,token,job.RequestAbort,() => downloader.EndDownload(job),job.CleanUp);
                downloadJob = finished.Job;
                if (finished.Value is not {} res)
                    return new OperationResult(downloadJob.StopReason == "user_cancel" ? Outcome.Canceled : Outcome.Failed,[..rows],
                        downloadJob.LocalCode,downloadJob.EndHResult) { DownloadJob = downloadJob };
                overall = res.ResultCode; globalHr = res.HResult;
                rows.AddRange(UpdateBatch.Results(submitted, i => {
                    var r = res.GetUpdateResult(i); return (Status(r.ResultCode), r.HResult, false);
                }));
            }
            else
            {
                var installer = session.CreateUpdateInstaller();
                if (nonInteractive)
                {
                    installer.AllowSourcePrompts = false;
                    ((IUpdateInstaller2)installer).ForceQuiet = true;
                }
                installer.Updates = updates;
                var job = installer.BeginInstall(callback, callback, null);
                var res = callback.End(token,job.RequestAbort,() => installer.EndInstall(job),job.CleanUp);
                overall = res.ResultCode; globalHr = res.HResult; reboot = res.RebootRequired;
                rows.AddRange(UpdateBatch.Results(submitted, i => {
                    var r = res.GetUpdateResult(i); return (Status(r.ResultCode), r.HResult, r.RebootRequired);
                }));
            }
        }
        catch (Exception e)
        {
            rows.AddRange(submitted.Select(i => new ItemResult(i.Identity, Outcome.Failed, e.HResult, e.Message)));
            return OperationResult.FromItems(rows) with { HResult = e.HResult, Detail = e.Message };
        }
        var summary = OperationResult.FromItems(rows);
        var status = Status(overall);
        return summary with { DownloadJob = downloadJob, Status = status == Outcome.Succeeded ? summary.Status : status, HResult = globalHr, Reboot = reboot || summary.Reboot };
    }

    private static Outcome Status(OperationResultCode code) => code switch
    {
        OperationResultCode.orcSucceeded => Outcome.Succeeded, OperationResultCode.orcSucceededWithErrors => Outcome.Partial,
        OperationResultCode.orcAborted => Outcome.Canceled, OperationResultCode.orcNotStarted => Outcome.Skipped, _ => Outcome.Failed
    };
}
