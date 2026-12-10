using System.Runtime.InteropServices;
using WUApiLib;
using WuMgr.Core.Management;

namespace WuMgr.Core.Applications;

internal sealed record NativeOutcome(string Overall, int OverallHResult, string Item, int ItemHResult, bool Reboot)
{
    public bool? OverallReboot { get; init; }
    public bool? ItemReboot { get; init; }
}
internal sealed record ResourceReading(ContentResource Resource, string? Url);
internal sealed record PayloadItem(UpdateIdentity Identity, Reply Result, string? Phase = null, bool NativeJobStarted = false);

internal sealed class SelectionProgress(int ordinal, int count, UpdateIdentity key, IProgress<UpdateProgress>? output) : IProgress<UpdateProgress>
{
    private readonly object sync = new();
    private int percent;
    private string title = "";
    internal string Phase { get; private set; } = "Resolving";
    internal bool MayStillRun { get; set; }
    internal bool Started { get; private set; }
    internal void Move(string phase, string? label = null, bool started = false)
    {
        lock (sync)
        {
            Phase = phase;
            Started |= started;
            if (!string.IsNullOrEmpty(label)) title = label;
            if (phase == "Completed") percent = 100;
            Emit(phase is "Downloading" or "Installing" or "Completed" ? percent : -1);
        }
    }
    public void Report(UpdateProgress progress)
    {
        lock (sync)
        {
            if (Phase is not ("Downloading" or "Installing")) return;
            percent = Math.Clamp(progress.ItemPercent,0,100);
            title = progress.Title;
            Emit(percent);
        }
    }
    private void Emit(int itemPercent) => output?.Report(new(count, ((ordinal-1)*100+percent)/count,
        ordinal,itemPercent,title,Phase,key.UpdateId,key.Revision,Started));
}

internal static class PayloadOperations
{
    internal static async Task<Reply> Execute(Request r, string workspace, SessionIdentity context,
        IProgress<UpdateProgress>? progress, CancellationToken token)
    {
        if (r.Action is ActionId.DeployPackage or ActionId.VerifyPackage)
            return await LocalDeployment.Execute(r,progress,token).ConfigureAwait(false);
        var selection = new List<UpdateIdentity>();
        foreach (string raw in r.Ids.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (!OfferKey.TryRead(raw,out var key) || key.UserSid != context.ActorSid)
                return new(3,"context_mismatch","Use the actor SID of the selected revision.");
            selection.Add(key);
        }
        return RunSelection(selection,(key,step) => One(r,key,workspace,context,step,token),token,progress,r.SelectedTitles);
    }

    internal static Reply RunSelection(IEnumerable<UpdateIdentity> selection, Func<UpdateIdentity,Reply> execute, CancellationToken token)
        => RunSelection(selection,(key,_) => execute(key),token,null);

    internal static Reply RunSelection(IEnumerable<UpdateIdentity> selection, Func<UpdateIdentity,SelectionProgress,Reply> execute,
        CancellationToken token, IProgress<UpdateProgress>? output, IReadOnlyDictionary<string,string>? titles = null)
    {
        var keys = selection.ToArray();
        var items = new List<PayloadItem>();
        foreach (var key in keys)
        {
            var step = new SelectionProgress(items.Count+1,keys.Length,key,output);
            step.Move("Resolving",titles?.GetValueOrDefault(OfferKey.Format(key)) ?? $"{key.UpdateId:D}.r{key.Revision}");
            Reply result;
            try
            {
                token.ThrowIfCancellationRequested();
                result = execute(key,step);
            }
            catch (DcatUnavailableException e) { result = Reply.Unavailable("dcat_unavailable",e.Message); }
            catch (Exception e) { result = Reply.Error(e); }
            string lastPhase = step.Phase;
            step.Move(result.ExitCode switch { 0 => "Completed", 130 => "Canceled", _ => "Failed" });
            items.Add(new(key,result,lastPhase,step.Started));
            if (step.MayStillRun || result.ExitCode == 130 || token.IsCancellationRequested) break;
        }
        if (items.Count == 0) return Reply.Invalid("Select at least one DCAT revision.");
        bool canceled = token.IsCancellationRequested || items.Any(i => i.Result.ExitCode == 130);
        var first = items[0].Result;
        var statuses = items.Select(i => (i.Result.ExitCode,i.Result.Code)).Distinct().Count();
        return new(canceled ? 130 : statuses == 1 ? first.ExitCode : 5,
            canceled ? "canceled" : statuses == 1 ? first.Code : "partial",
            canceled ? "Operation canceled. Completed item results are retained." : items.Count == 1 ? first.Message : "Results for selected DCAT revisions.",
            items,items.Any(i => i.Result.RebootRequired));
    }

    internal static IEnumerable<DcatPlan> Plans(UpdateIdentity key, DcatGraph? snapshot)
    {
        var revision = new RevisionId(key.UpdateId,key.Revision);
        var selectors = new List<DcatOptions>();
        if (snapshot != null && snapshot.Sid == key.UserSid && snapshot.Plan.Scope == key.Scope &&
            ApplicationCatalog.Equal(snapshot.Plan.Service,ApplicationCatalog.Service) && snapshot.Nodes.Any(n => n.Id == revision))
            selectors.Add(snapshot.Plan.Selector);
        if (ApplicationCatalog.ReferenceRole(revision) != null) selectors.Add(new([ApplicationCatalog.Category]));
        selectors.Add(new([],key.UpdateId,key.Revision));
        selectors.Add(DcatOptions.All);
        return selectors.Select(selector => ApplicationCatalog.Plan(selector,true,true) with { Scope = key.Scope })
            .DistinctBy(p => p.Criteria);
    }

    internal static T? FindExact<T>(IEnumerable<T> roots, RevisionId target, Func<T,RevisionId> identity,
        Func<T,IEnumerable<T>> children, CancellationToken token) where T : class
    {
        var stack = new Stack<T>(roots.Reverse());
        var expanded = new HashSet<RevisionId>();
        while (stack.TryPop(out var node))
        {
            token.ThrowIfCancellationRequested();
            var key = identity(node);
            if (key == target) return node;
            if (expanded.Add(key)) foreach (var child in children(node).Reverse()) stack.Push(child);
        }
        return null;
    }

    private static IUpdate? Resolve(DcatPlan plan, RevisionId id, List<AppIssue> issues, CancellationToken token)
    {
        var result = NativeCatalog.Query(plan,token,issues);
        return FindExact(result.Updates.Cast<IUpdate>(),id,NativeCatalog.Identity,
            u => u.BundledUpdates?.Cast<IUpdate>() ?? [],token);
    }

    internal static ResourceReading? ProjectResource(RevisionId id, string url, bool? delta, bool expose = false) =>
        ApplicationCatalog.DescribeUrl(id,url,delta) is {} resource ? new(resource,expose ? url : null) : null;

    private static ResourceReading[] ReadResources(IUpdate update, RevisionId id, bool expose, List<AppIssue> issues)
    {
        var readings = new List<ResourceReading>();
        try
        {
            foreach (IUpdateDownloadContent resource in update.DownloadContents)
            {
                string url = resource.DownloadUrl;
                bool? delta = resource is IUpdateDownloadContent2 v ? v.IsDeltaCompressedContent : null;
                if (ProjectResource(id,url,delta,expose) is {} item) readings.Add(item);
                else issues.Add(new("DownloadContents","Missing or unrecognized URI.",Update:id));
            }
        }
        catch (Exception e) when (e is COMException or UnauthorizedAccessException)
        { issues.Add(new("DownloadContents","Unable to read native resource metadata.",e.HResult,id)); }
        return [..readings];
    }

    internal static string Renewal(IEnumerable<ResourceReading> before, IEnumerable<ResourceReading> after, DateTimeOffset now)
    {
        var previous = before.Where(b => b.Resource.Delta != true && PayloadCandidate(b.Resource)).ToLookup(b => (b.Resource.Host,b.Resource.PathFingerprint ?? b.Resource.Resource), b => b.Resource.Expires);
        bool fresh = false, same = false, shorter = false;
        foreach (var reading in after)
        {
            var resource = reading.Resource;
            if (resource.Expires is not {} expiry || expiry <= now || resource.Delta == true ||
                !PayloadCandidate(resource)) continue;
            var old = previous[(resource.Host,resource.PathFingerprint ?? resource.Resource)].Max();
            if (old == null) fresh = true;
            else if (expiry > old) return "extended_expiry";
            else if (expiry == old) same = true;
            else shorter = true;
        }
        return fresh ? "new_signed_resource" : same ? "still_valid_same_expiry" : shorter ? "valid_shorter_expiry" : "unconfirmed";
    }

    private static bool PayloadCandidate(ContentResource resource) =>
        resource.Kind is "AppxBundle" or "PackageCandidate" or "BundleCandidate" or "Unknown";
    internal static IUpdate? Exact(UpdateIdentity key, string workspace, IProgress<UpdateProgress>? progress, List<AppIssue> issues, CancellationToken token, out DcatPlan? matched)
    {
        var snapshot = Snapshot(key,workspace);
        return Exact(key,snapshot,progress,issues,token,out matched);
    }

    private static DcatGraph? Snapshot(UpdateIdentity key,string workspace)
    {
        string folder = Path.Combine(workspace,"Applications",key.UserSid);
        string file = key.Scope == "MachineOnly" ? "dcat.machine.v1.json" : "dcat.v1.json";
        return new AppSnapshotStore<DcatGraph>(folder,file,key.UserSid).Read().Value;
    }

    private static IUpdate? Exact(UpdateIdentity key, DcatGraph? snapshot, IProgress<UpdateProgress>? progress, List<AppIssue> issues, CancellationToken token, out DcatPlan? matched)
    {
        var id = new RevisionId(key.UpdateId,key.Revision);
        IUpdate? update = null;
        matched = null;
        foreach (var plan in Plans(key,snapshot))
        {
            progress?.Report(new(1,-1,1,-1,"Resolving " + id.UpdateId));
            if ((update = Resolve(plan,id,issues,token)) != null) { matched = plan; break; }
        }
        return update;
    }

    private static OfferReading ReadOffer(IUpdate root, CancellationToken token)
    {
        var edges = new List<BundleEdge>();
        var expanded = new HashSet<RevisionId>();
        var pending = new Stack<IUpdate>();
        pending.Push(root);
        while (pending.TryPop(out var parent))
        {
            token.ThrowIfCancellationRequested();
            var id = NativeCatalog.Identity(parent);
            if (!expanded.Add(id)) continue;
            foreach (IUpdate child in parent.BundledUpdates)
            {
                edges.Add(new(id, NativeCatalog.Identity(child)));
                pending.Push(child);
            }
        }
        return new("present", root.IsDownloaded, root.IsInstalled, root.IsHidden, root.DeploymentAction.ToString(),
            InstallRegistration.Fingerprint(NativeCatalog.Identity(root), edges));
    }

    private static IUpdate? FindRoot(UpdateIdentity key, DcatGraph? snapshot, List<AppIssue> issues, CancellationToken token, out DcatPlan? matched)
    {
        var id = new RevisionId(key.UpdateId, key.Revision);
        foreach (var plan in Plans(key, snapshot))
        {
            var native = NativeCatalog.Query(plan, token, issues);
            var root = native.Updates.Cast<IUpdate>().FirstOrDefault(u => NativeCatalog.Identity(u) == id);
            if (root != null) { matched = plan; return root; }
        }
        matched = null;
        return null;
    }

    private static InstallReadback ReadStatus(UpdateIdentity key, DcatGraph? snapshot, InstallRecord record,
        SessionIdentity context, List<AppIssue> issues, CancellationToken token)
    {
        OfferReading wua;
        var scanIssues = new List<AppIssue>();
        try
        {
            var root = FindRoot(key, snapshot, scanIssues, token, out _);
            wua = root != null ? ReadOffer(root, token) : new(record.Attempts.Length > 0 ? "previously_observed_now_absent" : "absent");
            if (scanIssues.Count != 0) wua = wua with { State = "scan_incomplete", HResult = scanIssues.FirstOrDefault(i => i.HResult != null)?.HResult };
            issues.AddRange(scanIssues);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            issues.Add(new("WUA installation readback", e.Message, e.HResult));
            wua = new("scan_error", HResult: e.HResult);
        }
        return InstallRegistration.Evaluate(key, record, wua, RegistrationProbe.Read(record.Binding, context));
    }

    private static bool ReceiptError(Exception e) => e is IOException or InvalidDataException or UnauthorizedAccessException or System.Text.Json.JsonException;

    private static Reply One(Request r, UpdateIdentity key, string workspace, SessionIdentity context, SelectionProgress progress, CancellationToken token)
    {
        var id = new RevisionId(key.UpdateId,key.Revision);
        var issues = new List<AppIssue>();
        var snapshot = Snapshot(key,workspace);
        bool observeInstall = (r.Action is ActionId.Install or ActionId.InstallStatus) && key.Scope == "CurrentUserOnly";
        var receipt = InstallRegistration.Store(Path.Combine(workspace, "Applications", key.UserSid), key);
        var record = (observeInstall ? receipt.Read().Value : null) ?? new InstallRecord(null, []);
        if (r.Action == ActionId.InstallStatus)
        {
            var status = ReadStatus(key, snapshot, record, context, issues, token);
            var code = status.Wua.State switch { "scan_error" => "catalog_scan_error", "scan_incomplete" => "catalog_incomplete",
                "graph_changed" => "graph_changed", "absent" or "previously_observed_now_absent" => "identity_missing", _ => "ok" };
            return new(code == "ok" ? 0 : code == "identity_missing" ? 4 : 5, code, "Current registration and exact local installation root.",
                new { status, issues });
        }
        DcatPlan? matched;
        var update = observeInstall ? FindRoot(key,snapshot,issues,token,out matched) : Exact(key,snapshot,progress,issues,token,out matched);
        if (update == null || matched == null)
            return issues.Count == 0 ? Reply.Unavailable("identity_missing","Exact revision absent from this account's local WUA metadata.") with { Data = issues }
                : new(5,"catalog_incomplete","Native searches reported warnings while resolving the revision. Its absence is unconfirmed.",issues);
        if (r.Action is ActionId.Hide or ActionId.Unhide)
            return HiddenRevision.Change(update,key,r.Action == ActionId.Hide);
        progress.Move("Reading metadata",update.Title);
        var before = ReadResources(update,id,r.Action == ActionId.ResourceUrls && r.Payload.ShowUrls,issues);
        bool installed = update.IsInstalled, cached = update.IsDownloaded;
        if (r.Action == ActionId.ResourceUrls)
            return new(issues.Count == 0 ? 0 : 5,issues.Count == 0 ? "ok" : "partial","Current local WUA resource metadata.",
                new { installed, cached, resources = before, issues });
        var expected = ApplicationCatalog.FullNameIn(update.Title);
        var role = ApplicationCatalog.ReferenceRole(id);
        if (snapshot != null && snapshot.Sid == key.UserSid && snapshot.Plan.Scope == key.Scope)
            role ??= new ApplicationView(key.UserSid,null,snapshot,audience:SearchAudiences.Parse(key.Scope)).RawCatalog?.Nodes.FirstOrDefault(n => n.Revision == id)?.Role;
        if (r.Action == ActionId.Install && (role is "Bundle" or "Content" ||
            role != "Install" && update.DeploymentAction.ToString() is not ("daInstallation" or "daOptionalInstallation")))
            return Reply.Invalid("Select an installation offer. Content and bundle nodes are for transfer and export.");
        if (r.Payload.InstallRoot && (snapshot==null || snapshot.Sid!=key.UserSid || snapshot.Plan.Scope!=key.Scope ||
            !ApplicationCatalog.Equal(snapshot.Plan.Service,key.Service) || !snapshot.Roots.Contains(id) ||
            role is "Bundle" or "Content" || update.DeploymentAction.ToString() is not ("daInstallation" or "daOptionalInstallation")))
            return Reply.Invalid("Preparing an installation requires its exact installation root in the current account's DCAT graph.");
        if (r.Action != ActionId.Install && !r.Payload.InstallRoot && (role is "Install" or "Bundle" || update.BundledUpdates is { Count: >0 }))
            return Reply.Invalid("Select the exact content leaf. Browse the graph to select each dependency explicitly.");
        if (r.Action == ActionId.Export)
        {
            token.ThrowIfCancellationRequested();
            ArchiveResult archive;
            var preparation = new ExportPreparation();
            try
            {
                archive = PackageArchive.Export(key,r.Payload,expected,[..before.Select(x => x.Resource)],
                    directory => update.CopyFromCache(directory,false),token,preparation);
            }
            catch (ArchiveConflictException e)
            { return new(5,"archive_conflict",e.Message,new { phase = "archive.publish",offer = key, preparation }); }
            catch (Exception e) when (e is CacheCopyException or DestinationException)
            {
                var nativeError = e.InnerException!;
                bool writable = e is CacheCopyException;
                var error = nativeError is NoDestinationSpace ? new Reply(1,"disk_full",nativeError.Message) : Reply.Error(nativeError);
                return error with { Data = new { phase = writable ? "IUpdate.CopyFromCache" : "destination.prepare",
                    preparation, hResult = nativeError is NoDestinationSpace ? null : $"0x{nativeError.HResult:X8}", offer = key, context.Role, context.ElevationType,
                    installedBefore = installed, cachedBefore = cached, stagingCreated = preparation.StagingCreated, destinationWriteProbe = preparation.ProbeBytes > 0,
                    destination = Path.GetFullPath(r.Payload.Directory!), volume = preparation.Volume,
                    toExtractCabFiles = false, cacheFileAccess = "not_observable", resources = before, issues } };
            }
            if (preparation.CleanupError != null) issues.Add(new("staging.cleanup",preparation.CleanupError));
            return new(issues.Count == 0 ? 0 : 5,issues.Count == 0 ? "ok" : "partial","Verified original cache export.",
                new { archive, preparation, issues, installedBefore = installed, cachedBefore = cached, offer = key, context.Role, context.ElevationType,
                    phase = "archive.published", stagingCreated = true, destinationWriteProbe = true, volume = preparation.Volume, resources = before });
        }
        if (r.Action == ActionId.Install && !cached)
            return Reply.Unavailable("download_required","Download the selected install offer's required content first.");
        if (observeInstall && record.Binding != null)
        {
            var readback = InstallRegistration.Evaluate(key, record, ReadOffer(update, token), RegistrationProbe.Read(record.Binding, context));
            if (issues.Count != 0 || readback.Wua.State != "present" || readback.Wua.Hidden == true ||
                record.Binding.Preference != null && record.Binding.Preference != readback.Registration.StubPreference ||
                readback.Registration.CurrentMains is not [var current] || !ApplicationCatalog.Equal(current, record.Binding.OldMain) || installed)
                return new(4, "offer_changed", "The installation root or current Main changed. Read installation status and refresh the offer.", readback);
            if (record.Attempts.LastOrDefault()?.Operation == "packages_in_use" &&
                (readback.State != "old_main_registered" || readback.Registration.Processes?.State != "not_found"))
                return new(4,"registration_unresolved","Save your work, close the app normally and read its registration status.",readback);
        }
        else if (observeInstall && (installed || record.Attempts.LastOrDefault()?.Operation == "packages_in_use"))
            return new(4, installed ? "already_installed" : "registration_unknown", "Recheck the exact installation and registration status before another attempt.", record);
        if (!update.EulaAccepted)
        {
            if (!r.AcceptEula) return new(2,"eula_required","The selected revision requires explicit EULA acceptance.");
            update.AcceptEula();
        }
        var session = new UpdateSession { ClientApplicationID = "WuMgr.DCAT" };
        var selected = new UpdateCollection(); selected.Add(update);
        bool forced = r.Payload.Force || r.Action == ActionId.Renew;
        DownloadJobEvidence? downloadJob = null;
        NativeOutcome native;
        using (var callback = new WuaCallbacks(progress))
        {
            token.ThrowIfCancellationRequested();
            if (r.Action == ActionId.Install)
            {
                var installer = session.CreateUpdateInstaller();
                installer.AllowSourcePrompts = false;
                ((IUpdateInstaller2)installer).ForceQuiet = true;
                installer.Updates = selected;
                progress.Move("Installing",update.Title);
                if (observeInstall && !InstallRegistration.IsCurrent(record,receipt.Read().Value))
                    return Reply.Unavailable("offer_changed","A newer binding generation was observed before submission. Refresh the exact root.");
                var job = installer.BeginInstall(callback,callback,null);
                progress.Move("Installing",update.Title,true);
                var result = callback.End(token,() => { progress.Move("Canceling"); job.RequestAbort(); },() => installer.EndInstall(job),job.CleanUp);
                var item = result.GetUpdateResult(0);
                native = new(result.ResultCode.ToString(),result.HResult,item.ResultCode.ToString(),item.HResult,result.RebootRequired || item.RebootRequired)
                    { OverallReboot=result.RebootRequired, ItemReboot=item.RebootRequired };
            }
            else
            {
                var downloader = session.CreateUpdateDownloader();
                downloader.Updates = selected;
                downloader.IsForced = forced;
                progress.Move("Downloading",update.Title);
                var correlation = Guid.NewGuid();
                var started = DateTimeOffset.UtcNow;
                var job = downloader.BeginDownload(callback,callback,correlation.ToString("D"));
                progress.Move("Downloading",update.Title,true);
                var completion = callback.FinishDownload(correlation,"WuMgr.DCAT",started,r.Payload.Limits,token,
                    () => { progress.Move("Canceling"); job.RequestAbort(); }, () => {
                        var result = downloader.EndDownload(job);
                        var item = result.GetUpdateResult(0);
                        return new NativeOutcome(result.ResultCode.ToString(),result.HResult,item.ResultCode.ToString(),item.HResult,false);
                    },job.CleanUp);
                downloadJob = completion.Job;
                progress.MayStillRun = downloadJob.Cleanup != "confirmed";
                if (downloadJob.LocalCode is {} reason)
                    return new(reason == "canceled" ? 130 : 1,reason,"WUA download lifecycle.",new { native = completion.Value, downloadJob, forced, installed, cached, before, issues });
                native = completion.Value!;
            }
        }
        InstallReadback? registration = null;
        if (observeInstall)
        {
            var attempt = new InstallAttempt(DateTimeOffset.UtcNow,native,InstallRegistration.Classify(native)) { Id=Guid.NewGuid() };
            bool persisted=true;
            try { record=InstallRegistration.Append(receipt,record,attempt); }
            catch (Exception e) when (ReceiptError(e))
            {
                persisted=false;
                record=record with { Attempts=[..record.Attempts,attempt] };
                issues.Add(new("installation receipt",e.Message,e.HResult));
            }
            if (!token.IsCancellationRequested)
            {
                try { registration=ReadStatus(key,snapshot,record,context,issues,token); }
                catch (OperationCanceledException) { issues.Add(new("installation readback","Canceled after native completion.")); }
            }
            var verification=InstallRegistration.Verify(attempt,registration);
            if (persisted)
            {
                try { record=InstallRegistration.SaveVerification(receipt,record,attempt.Id,verification); }
                catch (Exception e) when (ReceiptError(e)) { persisted=false; issues.Add(new("installation receipt",e.Message,e.HResult)); }
            }
            if (!persisted) record=record with { Attempts=InstallRegistration.AttachVerification(record.Attempts,attempt.Id,verification) };
            if (registration!=null) registration=registration with { Record=record };
            if (record.Binding!=null && attempt.Operation=="succeeded" && verification.State!="confirmed" && !native.Reboot)
                issues.Add(new("installation postcondition","Exact installation root and target Main registration were not jointly confirmed.",Update:id));
        }
        if (native.Item != "orcSucceeded" || native.Overall != "orcSucceeded" || native.ItemHResult < 0 || native.OverallHResult < 0)
        {
            bool abort = native.Item == "orcAborted" || native.Overall == "orcAborted";
            bool partial = native.Item is "orcSucceeded" or "orcSucceededWithErrors";
            var nativeError = Reply.Error(new COMException("WUA transfer",native.ItemHResult < 0 ? native.ItemHResult : native.OverallHResult));
            return new(abort ? 130 : partial ? 5 : nativeError.ExitCode,abort ? "canceled" : partial ? "partial" :
                observeInstall && InstallRegistration.Classify(native) == "packages_in_use" ? "packages_in_use" : nativeError.Code == "error" ? "wua_failed" : nativeError.Code,
                "Native WUA completion for the selected revision.",new { native, downloadJob, forced, installed, cached, before, registration, issues },native.Reboot);
        }
        // Obtain a fresh COM object from the same local query. Dynamic contents can change after Download.
        progress.Move("Reading metadata",update.Title);
        IUpdate? fresh;
        try { fresh = Resolve(matched,id,issues,token); }
        catch (OperationCanceledException)
        { return new(130,"canceled","Native operation completed before its metadata reread was canceled.",new { native, downloadJob, forced, before, issues },native.Reboot); }
        catch (Exception e)
        { fresh = null; issues.Add(new("WUA reread",e.Message,e.HResult,id)); }
        if (fresh == null) issues.Add(new("WUA reread","Exact revision unavailable after native completion.",Update:id));
        var after = fresh == null ? [] : ReadResources(fresh,id,r.Payload.ShowUrls,issues);
        var renewal = r.Action == ActionId.Renew ? Renewal(before, after, DateTimeOffset.UtcNow) : null;
        if (renewal == "unconfirmed") issues.Add(new("CDN renewal","No currently valid candidate URL with measurable expiry.",Update:id));
        bool? installedAfter = fresh?.IsInstalled, cachedAfter = fresh?.IsDownloaded;
        if (fresh!=null && snapshot!=null && snapshot.Nodes.Any(n=>n.Id==id))
        {
            var folder=Path.Combine(workspace,"Applications",key.UserSid);
            var store=new AppSnapshotStore<DcatGraph>(folder,key.Scope=="MachineOnly" ? "dcat.machine.v1.json" : "dcat.v1.json",key.UserSid);
            try {
                var (generation,current)=store.Read();
                if (current!=null && generation!=null && current.ObservedAt==snapshot.ObservedAt)
                    store.Save(current with { Nodes=current.Nodes.Select(n=>n.Id!=id ? n : n with { Metadata=n.Metadata with {
                        Downloaded=cachedAfter,Installed=installedAfter,Contents=after.Select(a=>a.Resource).ToArray() } }).ToArray() },generation);
            } catch(Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or System.Text.Json.JsonException)
            { issues.Add(new("Post-transfer metadata cache",e.Message,e.HResult,id)); }
        }
        if (r.Action == ActionId.Download && cachedAfter != true)
            issues.Add(new("WUA download","Post-download cache state is unconfirmed.",Update:id));
        if (r.Action == ActionId.Install && installedAfter != true && !native.Reboot)
            issues.Add(new("WUA installation","Post-installation state is unconfirmed.",Update:id));
        return new(issues.Count == 0 ? 0 : 5,issues.Count == 0 ? "ok" : "partial","Native completion and exact revision reread.",
            new { native, downloadJob, forced, installedBefore = installed, cachedBefore = cached, installedAfter, cachedAfter, before, after, renewal, registration, issues },native.Reboot);
    }
}
