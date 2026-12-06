using WuMgr.Core.Applications;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace WuMgr.Core.Management;
public sealed class ManagementSession : IAsyncDisposable
{
    public Workspace Workspace { get; }

    private readonly UpdateManager updates;
    private readonly BackgroundJobs jobs;
    private Inventory saved = Inventory.Empty;
    private bool cacheLoaded;
    private bool searched;
    private readonly SemaphoreSlim serial = new(1, 1);
    private readonly Dictionary<SearchAudience,ApplicationReader> applications = [];
    public SessionIdentity Context { get; }
    private string? lastScan;
    private bool historyNeedsRefresh;
    public ManagementSession(string? workspace, string? initiatingSid = null)
    {
        if (initiatingSid != null && !SessionIdentity.ValidSid(initiatingSid)) throw new ArgumentException("Invalid initiating SID.");
        Context = SessionIdentity.Read(initiatingSid);
        Workspace = new(workspace);
        updates = new(Workspace.Root, "WuMgr", Context.ActorSid);
        jobs = new(Workspace);
    }

    public static bool IsUpdateAction(ActionId action) => action is ActionId.Download or ActionId.Install or ActionId.Uninstall or ActionId.Hide or ActionId.Unhide;
    public static bool IsChange(Request r) => IsUpdateAction(r.Action) || r.Action is ActionId.CbsRemove or ActionId.Export or ActionId.Renew or ActionId.DeployPackage || r.RefreshCab || r.Action is ActionId.SetPolicy or ActionId.RestorePolicy or ActionId.SetSetting or ActionId.RegisterSource or ActionId.RemoveSource or ActionId.EnableService or ActionId.DisableService or ActionId.Schedule or ActionId.CancelSchedule or ActionId.RunTool or ActionId.RunHook or ActionId.Elevate;
    private static bool NeedsAdmin(Request r) => !PayloadCommands.Handles(r) && (r.Action is ActionId.CbsRemove or ActionId.CbsList or ActionId.CbsShow or ActionId.Install or ActionId.Uninstall or ActionId.Hide or ActionId.Unhide or ActionId.RegisterSource or ActionId.RemoveSource or ActionId.SetPolicy or ActionId.EnableService or ActionId.DisableService || (r.Action == ActionId.Download && !r.Manual));
    public static Reply? Check(Request r)
    {
        if (r.Market!=null || r.Locale!=null || r.WithoutCatalog || r.Action==ActionId.AppUpdates)
        {
            if (r.Action!=ActionId.AppUpdates || r.Section!=Section.Applications || r.Audience is not (null or SearchAudience.CurrentUserOnly)
                || r.Apps.HasSelector || r.Ids.Length!=0 || r.Payload.HasOptions || r.Raw || r.Manual || r.Superseded || r.ExcludeSuperseded ||
                r.TargetUser!=null || r.AcceptEula || r.Source!=null || r.Offline || r.RefreshCab) return Reply.Invalid("Catalog updates require the current user and a metadata scan.");
            try { CatalogRegion.Resolve(r.Market,r.Locale); } catch(ArgumentException e) { return Reply.Invalid(e.Message); }
        }
        if (r.Action is ActionId.CbsList or ActionId.CbsShow or ActionId.CbsRemove &&
            (r.Action != ActionId.CbsList && !CbsPackages.ValidIdentity(r.Name) || r.Ids.Length!=0 ||
             r.Cached || r.Manual || r.AcceptEula || r.Local || r.Source!=null || r.Superseded || r.Offline))
            return Reply.Invalid("Select a complete CBS package identity from cbs list.");
        if (r.ExcludeSuperseded && (r.Section != Section.Applications || r.Action != ActionId.Search || r.Superseded))
            return Reply.Invalid("--no-superseded applies only to a DCAT search and conflicts with --superseded.");
        if (r.ExpectedUser != null && !SessionIdentity.ValidSid(r.ExpectedUser) ||
            r.TargetUser != null && (r.Action != ActionId.PackageStates || !SessionIdentity.ValidSid(r.TargetUser)))
            return Reply.Invalid("Expected a canonical user SID on a supported command.");
        if (PayloadCommands.Handles(r)) return PayloadCommands.Check(r);
        if (r.Payload.HasOptions && !(r.Action == ActionId.Download && !r.Manual && r.Payload.ValidLimits && !(r.Payload with { Force = false, NoProgressSeconds = null, DownloadTimeoutSeconds = null }).HasOptions)) return Reply.Invalid("Payload options require a supported transfer or local package operation.");
        if (r.Audience.HasValue && r.Action is not (ActionId.Search or ActionId.AppGraph or ActionId.AppUpdates))
            return Reply.Invalid("--scope applies to search and apps graph.");
        if (r.Action == ActionId.AppGraph && r.Audience == SearchAudience.Both)
            return Reply.Invalid("Choose a single scope for the graph.");
        if (r.Action == ActionId.PackageStates && (r.Section != Section.Applications || r.TargetUser != null && r.PackageView == PackageView.Provisioned ||
            r.Raw || r.Cached || r.Apps.HasSelector || r.Apps.Revision.HasValue || r.Source != null || r.Local || r.Offline || r.Superseded || r.RefreshCab))
            return Reply.Invalid("Choose registered [--user SID], users [--user SID] or provisioned.");
        if (r.Raw && (r.Section != Section.Applications || r.Action is not (ActionId.AppGraph or ActionId.Show)))
            return Reply.Invalid("--raw applies to apps graph and apps show.");
        if (r.Family != null && !PolicyControls.Handles(r.Action)) return Reply.Invalid("A policy PFN requires a family policy operation.");
        if (PolicyControls.Handles(r.Action) && PolicyControls.Check(r) is {} policyError) return policyError;
        if (r.Section == Section.Applications)
        {
            if (r.Raw && r.Action == ActionId.Show && r.Ids.Any(id => id.StartsWith("appx/", StringComparison.Ordinal)))
                return Reply.Invalid("--raw selects the complete WUA graph for DCAT offers.");
            if (r.Action is not (ActionId.List or ActionId.Search or ActionId.Show or ActionId.AppGraph or ActionId.PackageStates or ActionId.AppUpdates))
                return Reply.Unavailable("app_action_unavailable", "Application discovery is read-only in this stage.");
            if (r.Source != null || r.Offline || r.RefreshCab || r.Manual || r.AcceptEula ||
                (r.Local || r.Superseded) && r.Action is not (ActionId.Search or ActionId.AppUpdates) ||
                (r.Apps.HasSelector || r.Apps.Revision != null) && r.Action is not (ActionId.Search or ActionId.AppGraph or ActionId.AppUpdates) ||
                r.Cached && r.Action == ActionId.Search)
                return Reply.Invalid("Application search uses the native DCAT service; --local selects its local WUA metadata.");
            if (r.Action is ActionId.AppGraph or ActionId.Show && (r.Filter.Length != 0 || r.Sort != "title" || r.Descending || r.Group))
                return Reply.Invalid("Row filters and sorting apply to apps list and apps search.");
            try { ApplicationCatalog.Plan(r.Apps,r.Local,r.Superseded,r.ExcludeSuperseded); }
            catch (UnknownProductException e) { return Reply.Unavailable("product_mapping_unknown", e.Message); }
            catch (ArgumentException e) { return Reply.Invalid(e.Message); }
        }
        else if (r.Apps.HasSelector || r.Apps.Revision.HasValue || r.Action == ActionId.AppGraph)
            return Reply.Invalid("DCAT selectors apply to apps search.");
        if (IsUpdateAction(r.Action))
        {
            if (r.Ids.Length == 0)
                return Reply.Invalid("Select at least one full offer ID.");
            var keys = new List<UpdateIdentity>();
            foreach (string id in r.Ids)
            {
                if (!OfferKey.TryRead(id, out var key))
                    return Reply.Invalid("Invalid offer ID: " + id);
                keys.Add(key);
            }

            if (keys.Any(k => ApplicationCatalog.Equal(k.Service, ApplicationCatalog.Service)))
                return Reply.Invalid("Unsupported application operation.");
            if (keys.Select(x => x.Service).Distinct().Count() != 1 || keys.Select(x => x.UserSid).Distinct().Count() != 1 || keys.Select(x => x.Scope).Distinct().Count() != 1)
                return Reply.Invalid("All selected revisions must use one source and user scope.");
        }

        if (r.Section == Section.History && r.Action is not (ActionId.List or ActionId.Show))
            return Reply.Invalid("History is read-only. Use history list or show.");
        if (r.Action == ActionId.Show && r.Ids.Length != 1)
            return Reply.Invalid("Show requires exactly one ID.");
        if (r.Action is ActionId.RegisterSource or ActionId.RemoveSource && !Guid.TryParse(r.Name, out _))
            return Reply.Invalid("A service GUID is required.");
        if (r.Action == ActionId.SetSetting)
        {
            try
            {
                Workspace.Validate(r.Name ?? "", r.Value ?? "");
            }
            catch (ArgumentException e)
            {
                return Reply.Invalid(e.Message);
            }
        }

        if (r.Action is ActionId.RunTool or ActionId.RunHook && string.IsNullOrWhiteSpace(r.Name))
            return Reply.Invalid("A name or path is required.");
        if (r.Action == ActionId.Schedule && r.Name is not ("daily" or "weekly" or "monthly" or "logon"))
            return Reply.Invalid("Choose daily, weekly, monthly or logon.");
        if (r.Offline && (r.Source != null || r.Local))
            return Reply.Invalid("Choose a registered source, local metadata, or a CAB.");
        if (!InventoryView.SortKeys.Contains(r.Sort, StringComparer.OrdinalIgnoreCase))
            return Reply.Invalid("Unknown sort field: " + r.Sort);
        return null;
    }

    public static Reply Plan(Request r)
    {
        var problem = Check(r);
        if (problem != null)
            return problem;
        if (PayloadCommands.Handles(r)) return PayloadCommands.Plan(r);
        if (r.Action==ActionId.AppUpdates) return Reply.Ok(new { provider="WUA/DCAT + PackageManager",localOnly=r.Local || r.Cached,readsCatalog=!r.WithoutCatalog,region=CatalogRegion.Resolve(r.Market,r.Locale),transfersPayloads=false,installs=false },"Plan");
        if (r.Section == Section.Applications)
        {
            if (r.Action == ActionId.PackageStates) return Reply.Ok(new { view = r.PackageView, targetUser = r.TargetUser, readsPackageManager = true }, "Plan");
            var scopes = SearchAudiences.Expand(r.Audience, true);
            var plans = r.Action == ActionId.Search ? scopes.Select(s => ApplicationCatalog.Plan(r.Apps,r.Local,r.Superseded,r.ExcludeSuperseded) with { Scope = s.ToString() }).ToArray() : [];
            var search = plans.Length == 1 ? plans[0] : null;
            return Reply.Ok(new {action = r.Action, section = r.Section, scope = r.Audience?.ToString() ?? ApplicationCatalog.Scope, scopes, search, plans, r.Raw, selector = r.Apps,
                readsPackages = r.Action == ActionId.List && !r.Cached || plans.Any(p => p.Scope == ApplicationCatalog.Scope), transfersPayloads = false}, "Plan");
        }
        string[] steps = r.Action switch
        {
            ActionId.Install => ["Resolve the exact revisions in the caller's context", r.Manual ? "Download all manual payloads" : "Require selected WUA payloads in cache", r.Manual ? "Run the original package installers" : "Install selected revisions"],
            ActionId.Download => ["Resolve the exact revisions", r.Manual ? "Download manual payloads only" : "Download through WUA only"],
            ActionId.Hide or ActionId.Unhide or ActionId.Uninstall => ["Resolve the exact revisions", r.Action.ToString()],
            ActionId.SetPolicy or ActionId.RestorePolicy => ["Read native values and journal", "Compare, write and read back each selected value"],
            ActionId.RegisterSource => ["Register the service with WUA and Automatic Updates"],
            ActionId.RemoveSource => ["Remove the WUA service registration"],
            ActionId.Search when r.RefreshCab => ["Download wsusscn2.cab", "Register the offline catalogue and scan"],
            ActionId.Search => ["Search the selected WUA source", "Persist the resulting inventory"],
            ActionId.Elevate => ["Request Windows elevation for a new interactive terminal session"],
            _ => [r.Action.ToString()]
        };
        return Reply.Ok(new { action = r.Action, section = r.Section, name = r.Name, value = r.Value, ids = r.Ids.Distinct(), scopes = SearchAudiences.Expand(r.Audience, false), r.Source, r.Local, r.Offline, r.RefreshCab, r.Superseded, r.Manual, r.Payload.Force, r.AcceptEula, r.NonInteractive, requiresAdministrator = NeedsAdmin(r), steps }, "Plan");
    }

    public Reply Describe(Request r)
    {
        if (Context.ExportAccess(r) is {} exportAccess) return exportAccess;
        var plan = Plan(r);
        if (plan.ExitCode != 0)
            return plan;
        if (r.Action==ActionId.SetSetting)
            return Reply.Ok(new { name=r.Name, current=Workspace.Get(r.Name!), proposed=r.Value, scope="workspace",workspace=Workspace.Root },"Plan");
        if (r.Action==ActionId.CbsRemove)
        {
            if (!Context.Administrator) return new(3,"elevation_required","Reading the online CBS servicing image requires an administrator.");
            try { return CbsPackages.Execute(r with { DryRun=true },null,CancellationToken.None); }
            catch (Exception e) { return Reply.Error(e); }
        }
        if (PolicyControls.Handles(r.Action) && r.Action is not (ActionId.PolicyHistory or ActionId.PolicyRead))
            return PolicyControls.Execute(r,Context,Workspace.Root,true,CancellationToken.None) with { Context = Context };
        var config = r.Section != Section.Applications && r.Action is (ActionId.Search or ActionId.BackgroundScan) ? Workspace.Scan(r) : null;
        return plan with
        {
            Context = Context,
            Data = new
            {
                operation = plan.Data,
                workspace = Workspace.Root,
                scan = config,
                requiresAdministrator = NeedsAdmin(r) || config?.OfflineCab == true
            }
        };
    }

    public Request Effective(Request r)
    {
        if (IsUpdateAction(r.Action) && !PayloadCommands.Handles(r))
            r=r with { Manual = r.Manual || (r.Action is ActionId.Install or ActionId.Download && !r.Payload.Force && !r.Payload.HasLimits && Workspace.Get("manual")=="1") };
        if (!r.Manual && r.Action is ActionId.Download or ActionId.Renew)
        {
            int Setting(string name) {
                var raw=Workspace.Get(name);
                Workspace.Validate(name,raw);
                return int.Parse(raw,System.Globalization.CultureInfo.InvariantCulture);
            }
            return r with { Payload=r.Payload with {
                NoProgressSeconds=r.Payload.NoProgressSeconds ?? Setting("download-no-progress-seconds"),
                DownloadTimeoutSeconds=r.Payload.DownloadTimeoutSeconds ?? Setting("download-timeout-seconds") } };
        }
        return r;
    }

    private Inventory Cached()
    {
        if (!cacheLoaded)
        {
            saved = updates.ReadSavedInventory();
            cacheLoaded = true;
        }

        return saved;
    }

    private Inventory Visible => searched ? updates.Snapshot : Workspace.Get("load-lists") == "1" ? Cached() : Inventory.Empty;

    private IReadOnlyList<ViewRow> Project(Request r, Inventory inventory)
    {
        var rows = InventoryView.Rows(inventory,r.Section);
        if (r.Section == Section.History && rows.Any(row => ApplicationCatalog.Equal(row.History?.Service,ApplicationCatalog.Service)))
        {
            var known = new HashSet<RevisionId>();
            string directory = Path.Combine(Workspace.Root,"Applications",Context.ActorSid);
            foreach (var name in new[]{"dcat.v1.json","dcat.machine.v1.json"})
            {
                try
                {
                    var graph = new AppSnapshotStore<DcatGraph>(directory,name,Context.ActorSid).Read().Value;
                    if (graph != null && graph.Sid == Context.ActorSid && ApplicationCatalog.Equal(graph.Plan.Service,ApplicationCatalog.Service))
                        known.UnionWith(graph.Nodes.Select(node => node.Id));
                }
                catch (Exception e) when (e is IOException or System.Text.Json.JsonException or UnauthorizedAccessException)
                { AppLog.Line("History DCAT correlation: "+e.Message); }
            }
            rows = rows.Select(row => row.History is { Revision: int revision } h && ApplicationCatalog.Equal(h.Service,ApplicationCatalog.Service) &&
                Guid.TryParse(h.UpdateId,out var id) && known.Contains(new(id,revision)) ? row with { Kind = "Applications" } : row).ToArray();
        }
        return InventoryView.Arrange(Workspace.Rules(rows),r.Filter,r.Sort,r.Descending,r.Group);
    }
    private async Task<Reply?> Connect(CancellationToken token)
    {
        if (updates.Active)
            return null;
        var result = await updates.InitializeAsync(false, token).ConfigureAwait(false);
        if (result.Status == Outcome.Partial && updates.Active)
        {
            historyNeedsRefresh = true;
            AppLog.Line(result.Detail ?? "Partial initialization");
            return null;
        }

        return result.Status == Outcome.Succeeded ? null : Reply.From(result);
    }

    public async Task<Reply> ExecuteAsync(Request original, IProgress<UpdateProgress>? progress = null, CancellationToken token = default)
    {
        var result = await ExecuteCore(original, progress, token).ConfigureAwait(false);
        return result with { Context = Context };
    }

    private async Task<Reply> ExecuteCore(Request original, IProgress<UpdateProgress>? progress, CancellationToken token)
    {
        if (!await serial.WaitAsync(0).ConfigureAwait(false))
            return new(6, "busy", "Another command is running.");
        try
        {
            token.ThrowIfCancellationRequested();
            var r = Effective(original);
            var error = Check(r);
            if (error != null)
                return error;
            if (Context.Guard(r) is {} mismatch) return mismatch;
            if (Context.ExportAccess(r) is {} exportAccess) return exportAccess;
            if (PayloadCommands.Handles(r) && r.Ids.Any(raw => OfferKey.TryRead(raw, out var key) && key.UserSid != Context.ActorSid))
                return new(3, "context_mismatch", "Use the account that produced the exact offer IDs.");
            if (PolicyControls.Handles(r.Action))
                return await Task.Run(() => PolicyControls.Execute(r,Context,Workspace.Root,r.DryRun,token),token).ConfigureAwait(false);
            if (r.DryRun)
                return Describe(r);
            if (PayloadCommands.Handles(r))
            {
                if (r.Action is ActionId.Hide or ActionId.Unhide && !Context.Administrator) return new(3,"elevation_required","WUA visibility changes require an active administrator token.");
                if (IsChange(r) && !r.Confirmed)
                    return new(2, "confirmation_required", "Confirm the complete operation.", Describe(r).Data);
                if (r.Action is ActionId.Download or ActionId.Install or ActionId.Renew) applications.Clear();
                return await Task.Run(() => r.Action is ActionId.VerifyPackage or ActionId.ResourceUrls
                    ? PayloadOperations.Execute(r, Workspace.Root, Context, progress, token).GetAwaiter().GetResult()
                    : OperationGate.WithMutationLease(() => PayloadOperations.Execute(r, Workspace.Root, Context, progress, token).GetAwaiter().GetResult(),
                        new Reply(6,"busy","Another WuMgr transfer or installation is in progress.")), token).ConfigureAwait(false);
            }
            if (r.Section == Section.Applications)
            {
                if (r.Action == ActionId.PackageStates)
                    return await Task.Run(() => PackageStates.Read(r, Context, token), token).ConfigureAwait(false);
                return await Task.Run(() => ReadApplications(r, progress, token), token).ConfigureAwait(false);
            }
            if (IsChange(r) && !r.Confirmed)
                return new(2, "confirmation_required", "Confirm the complete operation.", Describe(r).Data);
            if ((NeedsAdmin(r) || (r.Action is (ActionId.Search or ActionId.BackgroundScan) && Workspace.Scan(r).OfflineCab)) && !Caller.Administrator)
                return new(3, "elevation_required", "This machine operation requires an administrator session.", Describe(r).Data);
            switch (r.Action)
            {
                case ActionId.CbsList: case ActionId.CbsShow: case ActionId.CbsRemove:
                    var servicing = await Task.Run(() => r.Action==ActionId.CbsRemove ?
                        OperationGate.WithMutationLease(()=>CbsPackages.Execute(r,progress,token),new Reply(6,"busy","Another servicing operation is running.")) :
                        CbsPackages.Execute(r,progress,token),token).ConfigureAwait(false);
                    if (r.Action!=ActionId.CbsRemove || servicing.Code is not ("ok" or "restart_required" or "servicing_state_unconfirmed" or "servicing_readback_failed")) return servicing;
                    var invalidated=Reply.From(await updates.InvalidateServicedOffersAsync().ConfigureAwait(false));
                    Reply reread;
                    try {
                        var connection=await Connect(CancellationToken.None).ConfigureAwait(false);
                        reread=connection ?? Reply.From(await updates.SearchAsync(new(LocalMetadata:true),null,CancellationToken.None).ConfigureAwait(false));
                    } catch(Exception readbackError) { reread=Reply.Error(readbackError); }
                    saved=updates.Snapshot; cacheLoaded=true; searched=updates.HasLiveInventory; historyNeedsRefresh=true;
                    return CbsPackages.WithInventoryReadback(servicing,invalidated,reread);
                case ActionId.Context:
                    return Reply.Ok(Context, "Windows token");
                case ActionId.List:
                case ActionId.Show:
                    return await Read(r, token).ConfigureAwait(false);
                case ActionId.Search:
                    return await Search(r, progress, token).ConfigureAwait(false);
                case ActionId.BackgroundScan:
                    var scan = await Search(r with { Section = Section.Updates }, progress, token).ConfigureAwait(false);
                    var job = new JobReport(DateTimeOffset.UtcNow, Workspace.Scan(r).Source ?? "default", scan.ExitCode, scan.Message, scan.ExitCode is 0 or 5 ? updates.Snapshot.Offers.Count(o => o.State == MsUpdate.UpdateState.Pending) : null);
                    job = job with { Notification = UserNotice.Decide(r.Scheduled,Workspace.Get("notify")=="1",job.Pending) };
                    string report = jobs.Record(job);
                    if (job.Notification.Status == "attempted")
                    {
                        job = job with { Notification = UserNotice.Submit(Workspace.Root,job.Pending!.Value) };
                        jobs.Record(job,report);
                    }
                    return scan with
                    {
                        Data = job
                    };
                case ActionId.Sources:
                case ActionId.RegisterSource:
                case ActionId.RemoveSource:
                    var failed = await Connect(token).ConfigureAwait(false);
                    if (failed != null)
                        return failed;
                    if (r.Action != ActionId.Sources)
                    {
                        var change = await updates.SetSourceRegisteredAsync(Guid.Parse(r.Name!), r.Action == ActionId.RegisterSource, token).ConfigureAwait(false);
                        if (change.Status != Outcome.Succeeded)
                            return Reply.From(change);
                    }

                    return Reply.Ok(updates.Sources.Select(s => new ViewRow(s.Id, s.Name, s.Default ? "default" : "registered", s.Managed ? "managed" : "WUA", s.Id)).ToArray());
                case ActionId.SetSetting:
                    Workspace.Set(r.Name!, r.Value!);
                    return Reply.Ok(new { r.Name, r.Value }, "Setting saved");
                case ActionId.Jobs:
                    return Reply.Ok(jobs.List());
                case ActionId.Schedule:
                case ActionId.CancelSchedule:
                    jobs.Set(r.Action == ActionId.CancelSchedule ? "off" : r.Name!);
                    return Reply.Ok(jobs.List(), "Schedule updated");
                case ActionId.Tools:
                    return Reply.Ok(UserTools.Read(Workspace).Select(t => new ViewRow(t.Id, t.Name, t.Silent ? "silent" : "interactive", Source: t.Directory)).ToArray());
                case ActionId.RunTool:
                case ActionId.RunHook:
                    string id = r.Action == ActionId.RunHook ? "hook/" + r.Name : r.Name!;
                    var tool = UserTools.Read(Workspace).FirstOrDefault(t => t.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
                    return tool == null ? Reply.Unavailable("unknown_tool", "No configured tool or hook with that name.") : await UserTools.Run(tool, token, r.NonInteractive).ConfigureAwait(false);
                case ActionId.ServiceStatus:
                    var service = UpdateService.Describe();
                    return Reply.Ok(new { service = "wuauserv", status = service.Status, startMode = service.StartMode });
                case ActionId.Elevate:
                    var launch = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = true, Verb = "runas" };
                    launch.ArgumentList.Add("--elevated-from");
                    launch.ArgumentList.Add(Context.InitiatingSid ?? Context.ActorSid);
                    using (Process.Start(launch)) { }

                    return Reply.Ok(null, "Windows elevation requested for a separate TUI session.");
                default:
                    return await Mutate(r, progress, token).ConfigureAwait(false);
            }
        }
        catch (Exception e)
        {
            return Reply.Error(e);
        }
        finally
        {
            serial.Release();
        }
    }

    private Reply ReadApplications(Request r, IProgress<UpdateProgress>? progress, CancellationToken token)
    {
        var audience = r.Audience;
        if (r.Action == ActionId.Show && OfferKey.TryRead(r.Ids[0], out var key))
        {
            if (key.Scope is not ("CurrentUserOnly" or "MachineOnly"))
                return new(3, "context_mismatch", "Unsupported catalog identity scope.");
            audience = SearchAudiences.Parse(key.Scope);
        }
        var scopes = SearchAudiences.Expand(audience, true);
        var legs = new List<ScopeObservation>();
        var rows = new List<ViewRow>();
        foreach (var scope in scopes)
        {
            if (!applications.TryGetValue(scope, out var reader))
                applications[scope] = reader = new(Workspace.Root, Context.ActorSid, scope);
            Reply reply;
            try { token.ThrowIfCancellationRequested(); reply = reader.Execute(r, progress, token); }
            catch (Exception e) { reply = Reply.Error(e); }
            if (r.Action != ActionId.Search) return reply;
            legs.Add(ScopeObservation.Create(scope, Context.ActorSid, reply, reply.ExitCode is 0 or 5 ? reply.Applications?.Count : null,
                reply.Applications?.Issues.FirstOrDefault()?.HResult));
            if (scopes.Length == 1 || reply.ExitCode == 130) return reply with { Searches = legs };
            if (reply.Data is IReadOnlyList<ViewRow> found) rows.AddRange(found);
        }
        return ScopeObservation.Combined(legs, InventoryView.Arrange(rows, r.Filter, r.Sort, r.Descending, r.Group));
    }

    private async Task<Reply> Read(Request r, CancellationToken token)
    {
        IReadOnlyList<ViewRow> rows;
        switch (r.Section)
        {
            case Section.Overview:
                var info = new List<ViewRow>
                {
                    new("platform", "Windows", Environment.OSVersion.Version.ToString(), RuntimeInformation.ProcessArchitecture.ToString()),
                    new("user", "User context", Context.Role, Context: Context.ActorSid),
                    new("initiator", "Initiating account", Context.InitiatingSid ?? "External launch · unknown"),
                    new("token", "Token and session", Context.ElevationType + " · " + Context.SessionId),
                    new("workspace", "Workspace", Workspace.Root),
                    new("last-scan", "Last inventory", lastScan ?? (File.Exists(Path.Combine(updates.InventoryDirectory, "inventory.v1.json")) ? File.GetLastWriteTime(Path.Combine(updates.InventoryDirectory, "inventory.v1.json")).ToString("s") : "No saved scan"))
                };
                if (!r.Cached)
                {
                    var volume = ExportVolume.Read(Environment.SystemDirectory);
                    var reserved = NativePolicies.Observe(ReservedStorage.Read);
                    info.Add(new("system-volume","System volume",volume.FileSystem ?? "unknown",Source:volume.Mount,Size:volume.AvailableBytes));
                    info.Add(new("reserved-storage","Reserved storage",(reserved.Value as PolicyValue)?.Data ?? reserved.Status,Source:"DISM",Rule:reserved.HResult));
                }
                var cache = r.Cached ? Cached() : Visible;
                info.Add(new("offers", "Saved or live offers", cache.Offers.Length.ToString()));
                if (!r.Cached)
                {
                    var failure = await Connect(token).ConfigureAwait(false);
                    if (failure != null)
                        return failure with
                        {
                            Data = info
                        };
                    info.AddRange(updates.Sources.Select(s => new ViewRow(s.Id, s.Name, s.Default ? "default" : "registered", "WUA", s.Id)));
                    try
                    {
                        info.Add(new("restart", "WUA restart required", new WUApiLib.SystemInformation().RebootRequired.ToString()));
                    }
                    catch (COMException e)
                    {
                        info.Add(new("restart", "WUA restart required", $"Unavailable (0x{e.HResult:X8})"));
                    }

                    try
                    {
                        info.AddRange(jobs.List().Take(2));
                    }
                    catch (Exception e)
                    {
                        info.Add(new("jobs", "Scheduled check", e.Message));
                    }
                }

                rows = info;
                break;
            case Section.Settings:
                rows = Workspace.Options.Select(o => new ViewRow(o.Name, o.Name, Workspace.Get(o.Name), o.Values, Workspace.Root)).ToArray();
                break;
            case Section.Policies:
                rows = PolicyControls.Read();
                break;
            case Section.History when !r.Cached:
                bool alreadyConnected = updates.Active;
                var fail = await Connect(token).ConfigureAwait(false);
                if (fail != null)
                    return fail;
                var history = alreadyConnected || historyNeedsRefresh ? await updates.RefreshHistoryAsync(token).ConfigureAwait(false) : new OperationResult(Outcome.Succeeded, []);
                if (history.Status != Outcome.Succeeded)
                    return Reply.From(history);
                historyNeedsRefresh = false;
                rows = Project(r, updates.Snapshot);
                break;
            default:
                rows = Project(r, r.Cached ? Cached() : Visible);
                break;
        }

        if (r.Section is Section.Settings or Section.Overview or Section.Policies)
            rows = InventoryView.Arrange(rows, r.Filter, r.Sort, r.Descending);
        if (r.Action == ActionId.Show)
        {
            var item = rows.FirstOrDefault(x => x.Id == r.Ids[0]);
            return item == null ? Reply.Unavailable("identity_missing", "The selected record is absent.") : Reply.Ok(new { row = item, details = item.Update });
        }

        string mode = r.Section switch
        {
            Section.Updates or Section.Drivers or Section.Installed or Section.Hidden => !r.Cached && updates.HasLiveInventory ? "live inventory" : "saved inventory",
            Section.History => r.Cached ? "saved history" : "WUA history",
            _ => "rows"
        };
        var reply = Reply.Ok(rows, $"{rows.Count} · {mode}");
        if (r.Section is Section.Updates or Section.Drivers or Section.Installed or Section.Hidden)
        {
            var issues = (r.Cached ? Cached() : Visible).MetadataIssues;
            if (issues.Length > 0) return reply with { MetadataIssues=issues };
        }
        return reply;
    }

    private async Task<Reply> Search(Request r, IProgress<UpdateProgress>? progress, CancellationToken token)
    {
        var cfg = Workspace.Scan(r);
        var fail = await Connect(token).ConfigureAwait(false);
        if (fail != null)
            return fail with { Searches = SearchAudiences.Expand(cfg.Scope, false).Select(scope =>
                ScopeObservation.Create(scope, Context.ActorSid, fail with { Message = "Search could not start. " + fail.Message }, null)).ToArray() };
        if (!cfg.OfflineCab && cfg.Source != null && !updates.Sources.Any(s => s.Id.Equals(cfg.Source, StringComparison.OrdinalIgnoreCase) || s.Name.Equals(cfg.Source, StringComparison.OrdinalIgnoreCase)))
            return Reply.Unavailable("source_unavailable", "The requested WUA source is not registered: " + cfg.Source);
        var result = await updates.SearchAsync(cfg, progress, token).ConfigureAwait(false);
        if (!updates.HasLiveInventory)
        {
            searched = false;
            return Reply.From(result);
        }

        searched = true;
        lastScan = DateTimeOffset.Now.ToString("o");
        saved = updates.Snapshot;
        cacheLoaded = true;
        return Reply.From(result, Project(r, updates.Snapshot));
    }

    private async Task<Reply> Mutate(Request r, IProgress<UpdateProgress>? progress, CancellationToken token)
    {
        var keys = r.Ids.Distinct().Select(t => OfferKey.TryRead(t, out var id) ? id : throw new ArgumentException("Invalid offer ID.")).ToArray();
        if (keys.Any(k => k.UserSid != Context.ActorSid || k.Scope is not ("Default" or "MachineOnly" or "CurrentUserOnly")))
            return new(3, "context_mismatch", "Use the account and scope that produced these IDs.");
        bool cab = keys[0].Service.StartsWith("cab-", StringComparison.Ordinal);
        if (r.Offline && !cab)
            return Reply.Invalid("A CAB scan requires offer IDs from that catalogue.");
        if (cab && !Caller.Administrator)
            return new(3, "elevation_required", "A CAB scan requires registration of a scan service.");
        var fail = await Connect(token).ConfigureAwait(false);
        if (fail != null)
            return fail;
        if (r.Source != null && !updates.Sources.Any(s => s.Id.Equals(keys[0].Service, StringComparison.OrdinalIgnoreCase) && (s.Id.Equals(r.Source, StringComparison.OrdinalIgnoreCase) || s.Name.Equals(r.Source, StringComparison.OrdinalIgnoreCase))))
            return Reply.Invalid("The requested source does not match the selected revisions.");
        if (!updates.HasLiveInventory || r.Source != null || !keys.All(k => updates.Snapshot.Offers.Any(o => o.Identity == k)))
        {
            var cfg = new SearchOptions(r.Source ?? (keys[0].Service == "default" || cab ? null : keys[0].Service), OfflineCab: cab, IncludeSuperseded: r.Superseded || Workspace.Get("superseded") == "1", LocalMetadata: r.Local, Scope: Enum.Parse<SearchAudience>(keys[0].Scope));
            var scan = await updates.SearchAsync(cfg, progress, token).ConfigureAwait(false);
            if (scan.Status != Outcome.Succeeded && !(scan.Status == Outcome.Partial && scan.MetadataIssues is { Count: > 0 } && keys.All(k => updates.Snapshot.Offers.Any(o => o.Identity == k))))
                return Reply.From(scan);
            searched = true;
        }

        if (r.Action==ActionId.Uninstall)
        {
            var packages=CbsPackages.List(token);
            var mappings=keys.Select(key=>{
                var offer=updates.Snapshot.Offers.SingleOrDefault(o=>o.Identity==key);
                return new { revision=key, kb=offer?.KB, packageCandidates=packages.Where(p=>p.Kb!=null &&
                    string.Equals(p.Kb,offer?.KB,StringComparison.OrdinalIgnoreCase)).ToArray() };
            }).ToArray();
            return new(4,"cbs_identity_required","Select an exact servicing package with cbs show/remove. A WUA revision and KB alone cannot authorize removal.",mappings);
        }
        var action = r.Action switch
        {
            ActionId.Download => r.Manual ? UpdateAction.ManualDownload : UpdateAction.Download,
            ActionId.Install => r.Manual ? UpdateAction.ManualInstall : UpdateAction.Install,
            ActionId.Hide => UpdateAction.Hide,
            ActionId.Unhide => UpdateAction.Unhide,
            _ => throw new ArgumentException("Unknown operation.")};
        if (r.Action == ActionId.Install && r.Manual)
        {
            var preparation = await updates.ExecuteAsync(UpdateAction.ManualDownload, keys, progress, token, r.AcceptEula, r.NonInteractive).ConfigureAwait(false);
            if (preparation.Status != Outcome.Succeeded || token.IsCancellationRequested)
                return token.IsCancellationRequested && preparation.Status == Outcome.Succeeded ? new(130, "canceled", "Download finished. Installation canceled.", preparation) : Reply.From(preparation);
        }

        var applied = await updates.ExecuteAsync(action, keys, progress, token, r.AcceptEula, r.NonInteractive, r.Payload.Force,r.Payload.Limits).ConfigureAwait(false);
        saved = updates.Snapshot;
        cacheLoaded = true;
        return Reply.From(applied);
    }

    public async ValueTask DisposeAsync()
    {
        await serial.WaitAsync().ConfigureAwait(false);
        try
        {
            if (updates.Active)
                await updates.CloseSessionAsync().ConfigureAwait(false);
        }
        finally
        {
            serial.Release();
            serial.Dispose();
        }
    }
}
