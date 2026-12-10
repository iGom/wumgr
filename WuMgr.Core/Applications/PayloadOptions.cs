using WuMgr.Core.Management;

namespace WuMgr.Core.Applications;

public sealed record PayloadOptions
{
    public int? NoProgressSeconds { get; init; }
    public int? DownloadTimeoutSeconds { get; init; }
    internal bool HasLimits => NoProgressSeconds != null || DownloadTimeoutSeconds != null;
    internal DownloadLimits Limits => new(NoProgressSeconds ?? 300, DownloadTimeoutSeconds ?? 1800);
    internal bool ValidLimits => DownloadLimits.Valid(Limits.NoProgressSeconds) && DownloadLimits.Valid(Limits.TotalSeconds);
    public bool Force { get; init; }
    public bool InstallRoot { get; init; }
    public bool NoNetwork { get; init; }
    public bool ShowUrls { get; init; }
    public string? Directory { get; init; }
    public string? File { get; init; }
    public string? Sha256 { get; init; }
    public long? Size { get; init; }
    public string? BlockMap { get; init; }
    public string[] Dependencies { get; init; } = [];
    internal bool HasOptions => HasLimits || Force || InstallRoot || NoNetwork || ShowUrls || Directory != null || File != null ||
        Sha256 != null || Size != null || BlockMap != null || Dependencies.Length != 0;
}

internal static class PayloadCommands
{
    internal static bool Handles(Request r) => r.Action is ActionId.Export or ActionId.Renew or ActionId.DeployPackage or ActionId.VerifyPackage or ActionId.ResourceUrls or ActionId.InstallStatus ||
        r.Action is (ActionId.Download or ActionId.Install or ActionId.Hide or ActionId.Unhide) && (r.Section == Section.Applications ||
            r.Ids.Any(raw => OfferKey.TryRead(raw, out var key) && ApplicationCatalog.Equal(key.Service, ApplicationCatalog.Service)));

    internal static Reply? Check(Request r)
    {
        var p = r.Payload;
        bool local = r.Action is ActionId.DeployPackage or ActionId.VerifyPackage;
        bool export = r.Action == ActionId.Export;
        if (r.Section is not (Section.Applications or Section.Updates) || r.Audience != null || r.TargetUser != null ||
            r.Source != null || r.Cached || r.Raw || r.Manual || r.Offline || r.Local || r.Superseded || r.RefreshCab ||
            r.Apps.HasSelector || r.Apps.Revision != null || r.Filter.Length != 0 || r.Sort != "title" || r.Group || r.Descending)
            return Reply.Invalid("Payload operations use exact scoped IDs or local files. Use --no-network for cache-only work.");
        if (p.InstallRoot && (r.Action!=ActionId.Download || r.Section!=Section.Applications) || !p.ValidLimits || p.HasLimits && r.Action is not (ActionId.Download or ActionId.Renew) || p.Force && r.Action != ActionId.Download || p.ShowUrls && r.Action is not (ActionId.Renew or ActionId.ResourceUrls) ||
            p.Directory != null && !export || p.Dependencies.Length != 0 && r.Action != ActionId.DeployPackage ||
            (p.BlockMap != null || p.Sha256 != null || p.Size != null) && !local && !export ||
            r.AcceptEula && r.Action is not (ActionId.Download or ActionId.Renew or ActionId.Install))
            return Reply.Invalid("An option does not apply to this operation.");
        if (p.NoNetwork && !export && r.Action is not (ActionId.VerifyPackage or ActionId.ResourceUrls or ActionId.InstallStatus))
            return Reply.Unavailable("network_disabled", "This operation may access the network.");
        if (p.Size < 0 || p.Sha256 != null && (p.Sha256.Length != 64 || !p.Sha256.All(Uri.IsHexDigit)))
            return Reply.Invalid("Expected a nonnegative byte length and a 64-digit SHA-256.");
        if (local)
            return r.Ids.Length == 0 && !string.IsNullOrWhiteSpace(p.File) ? null : Reply.Invalid("Select one local package with --file.");
        if (p.File != null || r.Ids.Length == 0 || export && string.IsNullOrWhiteSpace(p.Directory))
            return Reply.Invalid("Select exact DCAT offer IDs. Export also requires --out DIRECTORY.");
        if (r.Ids.Length > 1 && (p.BlockMap != null || p.Sha256 != null || p.Size != null))
            return Reply.Invalid("A reference digest, size or external block map applies to a single selected revision.");
        var keys = new List<UpdateIdentity>();
        foreach (var raw in r.Ids)
        {
            if (!OfferKey.TryRead(raw, out var key) || !ApplicationCatalog.Equal(key.Service, ApplicationCatalog.Service) ||
                key.Scope is not ("CurrentUserOnly" or "MachineOnly") || !SessionIdentity.ValidSid(key.UserSid))
                return Reply.Invalid("Expected a full native DCAT identity with revision, scope and actor SID.");
            if (r.Action == ActionId.InstallStatus && (key.Scope != "CurrentUserOnly" || r.Ids.Length != 1))
                return Reply.Invalid("Installation status requires one exact current-user root.");
            keys.Add(key);
        }
        return keys.Select(k => (k.Scope,k.UserSid)).Distinct().Count() == 1 ? null :
            Reply.Invalid("All selected revisions must use the same scope and SID.");
    }

    internal static Reply Plan(Request r) => Reply.Ok(new
    {
        action = r.Action, ids = r.Ids, r.Payload, r.AcceptEula,
        downloadLimits = r.Action is ActionId.Download or ActionId.Renew ? r.Payload.Limits : null,
        resolvesLocalWuaMetadata = r.Ids.Length > 0,
        target = r.Payload.InstallRoot ? "exact installation root and its native dependencies" : null,
        forcesDownload = r.Action == ActionId.Renew || r.Payload.Force,
        transfersPayloads = r.Action is ActionId.Download or ActionId.Renew,
        writesPolicyJournal = r.Action is ActionId.Hide or ActionId.Unhide,
        revisionVisibility = r.Action is ActionId.Hide or ActionId.Unhide,
        nativeStagingPossible = r.Action is ActionId.Download or ActionId.Renew,
        copiesFromCache = r.Action == ActionId.Export,
        verifiesArchive = r.Action is ActionId.Export or ActionId.VerifyPackage or ActionId.DeployPackage,
        installs = r.Action is ActionId.Install or ActionId.DeployPackage,
        deployment = r.Action == ActionId.Install ? "WUA on the selected cached offer" :
            r.Action == ActionId.DeployPackage ? "PackageManager for the current user" : null
    }, "Plan");
}
