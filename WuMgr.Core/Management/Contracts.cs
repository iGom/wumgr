using System.ComponentModel;
using WuMgr.Core.Applications;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace WuMgr.Core.Management;
public enum Section
{
    Overview,
    Updates,
    Drivers,
    Applications,
    Installed,
    Hidden,
    History,
    Policies,
    Settings
}

public enum ActionId
{
    List,
    Search,
    Show,
    Download,
    Install,
    Uninstall,
    Hide,
    Unhide,
    Sources,
    RegisterSource,
    RemoveSource,
    SetPolicy,
    SetSetting,
    ServiceStatus,
    EnableService,
    DisableService,
    Jobs,
    Schedule,
    CancelSchedule,
    BackgroundScan,
    Tools,
    RunTool,
    RunHook,
    Elevate,
    Export,
    Renew,
    RestorePolicy,
    AppGraph,
    Context,
    PackageStates,
    VerifyPackage,
    DeployPackage,
    ResourceUrls,
    PolicyRead,
    PolicyHistory,
    CbsList, CbsShow, CbsRemove, AppUpdates, InstallStatus
}

public sealed record Request(ActionId Action, Section Section = Section.Overview)
{
    [JsonIgnore] public IReadOnlyDictionary<string,string>? SelectedTitles { get; init; }

    public SearchAudience? Audience { get; init; }
    public string? ExpectedUser { get; init; }
    public string? TargetUser { get; init; }
    public PackageView PackageView { get; init; }
    public PayloadOptions Payload { get; init; } = new();
    public string? Market { get; init; }
    public string? Locale { get; init; }
    public bool WithoutCatalog { get; init; }
    public DcatOptions Apps { get; init; } = DcatOptions.All;
    public string[] Ids { get; init; } = [];
    public string? Name { get; init; }
    public string? Family { get; init; }
    public string? Value { get; init; }
    public string? Source { get; init; }
    public bool Local { get; init; }
    public bool Offline { get; init; }
    public bool RefreshCab { get; init; }
    public bool Superseded { get; init; }
    public bool ExcludeSuperseded { get; init; }
    public bool Manual { get; init; }
    public bool NonInteractive { get; init; }
    public bool AcceptEula { get; init; }
    public bool Scheduled { get; init; }
    public bool Cached { get; init; }
    public bool Raw { get; init; }
    public string Filter { get; init; } = "";
    public string Sort { get; init; } = "title";
    public bool Descending { get; init; }
    public bool Group { get; init; }
    public bool DryRun { get; init; }
    public bool Confirmed { get; init; }
}

public sealed record Reply(int ExitCode, string Code, string Message, object? Data = null, bool RebootRequired = false)
{
    public int SchemaVersion => 1;
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public SessionIdentity? Context { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<ScopeObservation>? Searches { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ApplicationObservation? Applications { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public IReadOnlyList<WuaPropertyIssue>? MetadataIssues { get; init; }
    public OperationResult? Operation { get; init; }

    public static Reply Ok(object? data, string message = "") => new(0, "ok", message, data);
    public static Reply Invalid(string message) => new(2, "invalid_arguments", message);
    public static Reply Unavailable(string code, string message) => new(4, code, message);
    public static Reply Error(Exception error)
    {
        if (error is InvalidOperationException { InnerException: Win32Exception native })
            return Error(native);
        int hr = error is Win32Exception win && win.NativeErrorCode is> 0 and <= 65535 ? unchecked((int)0x80070000) | win.NativeErrorCode : error.HResult;
        if (error is OperationCanceledException || hr == unchecked((int)0x800704C7))
            return new(130, "canceled", "Operation canceled.");
        if (error is UnauthorizedAccessException || hr == unchecked((int)0x80070005))
            return new(3, "access_denied", error.Message, new { hResult = $"0x{hr:X8}" });
        if (hr is unchecked((int)0x80070070) or unchecked((int)0x80070027))
            return new(1,"disk_full",error.Message,new { hResult = $"0x{hr:X8}" });
        if (hr is unchecked((int)0x80072EE2) or unchecked((int)0x80072EE7) or unchecked((int)0x80072EFD) or unchecked((int)0x8024402C) or unchecked((int)0x80D03805))
            return new(1,"network_error",error.Message,new { hResult = $"0x{hr:X8}" });
        if (hr == unchecked((int)0x800702E4))
            return new(3, "elevation_required", error.Message + " An elevated administrator session is required.", new { hResult = $"0x{hr:X8}", win32 = 740 });
        if (hr == unchecked((int)0x8024802A))
            return new(4, "catalog_scan_error", "WUA could not resolve the service in its local datastore. Refresh the application search online, then read locally.", new { hResult = $"0x{hr:X8}" });
        if (hr == UnsupportedScope)
            return new(4, "unsupported_search_scope", error.Message, new { hResult = $"0x{hr:X8}" });
        if (ServiceUnavailable(hr))
            return Unavailable("service_unavailable", error.Message)with
            {
                Data = new
                {
                    hResult = $"0x{hr:X8}"}
            };
        if (error is NotSupportedException) return Unavailable("unsupported", error.Message);
        if (error is ArgumentException or FormatException)
            return Invalid(error.Message);
        return new(1, "error", error.Message, new { hResult = $"0x{hr:X8}" });
    }

    private const int UnsupportedScope = unchecked((int)0x80240045);
    private static bool ServiceUnavailable(int? hr) => hr is unchecked((int)0x80070422) or unchecked((int)0x80040154) or unchecked((int)0x80070424);
    public static Reply From(OperationResult result, object? data = null)
    {
        var(exit, code) = result.Status switch
        {
            Outcome.Succeeded => (0, "ok"),
            Outcome.Partial => (5, "partial"),
            Outcome.Busy => (6, "busy"),
            Outcome.Canceled => (130, "canceled"),
            Outcome.Skipped when result.Items.Any(i => i.Detail == "EULA acceptance is required.") => (2, "eula_required"),
            Outcome.Skipped => (4, "unavailable"),
            _ when result.HResult == unchecked((int)0x80070005) || (result.Items.Length > 0 && result.Items.All(r => r.HResult == unchecked((int)0x80070005))) => (3, "access_denied"),
            _ when result.HResult == UnsupportedScope => (4, "unsupported_search_scope"),
            _ when ServiceUnavailable(result.HResult) => (4, "service_unavailable"),
            _ => (1, "operation_failed")};
        if (result.DownloadJob?.LocalCode is {} stop) (exit,code) = (stop == "canceled" ? 130 : 1,stop);
        return new Reply(exit, code, result.Detail ?? result.Status.ToString(), data ?? result, result.Reboot)
        {
            Searches = result.Searches, MetadataIssues = result.MetadataIssues,
            Operation = data == null ? null : result
        };
    }
}

public static class OutputFormat
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters =
        {
            new JsonStringEnumConverter()
        }
    };
    public static readonly JsonSerializerOptions Pretty = new(Json)
    {
        WriteIndented = true
    };
}

public static class OfferKey
{
    public static string Format(UpdateIdentity id) => string.Join('/', id.Service.ToLowerInvariant(), id.UpdateId.ToString("D"), id.Revision.ToString(CultureInfo.InvariantCulture), id.Scope, id.UserSid);
    private static bool Service(string value) => Guid.TryParseExact(value, "D", out var guid) && guid != Guid.Empty || value == "default" || value.StartsWith("cab-", StringComparison.Ordinal) && value.Length == 68 && value[4..].All(Uri.IsHexDigit);
    private static bool Sid(string value) => value.StartsWith("S-1-", StringComparison.Ordinal) && value[4..].Split('-').All(n => n.Length > 0 && n.All(char.IsAsciiDigit));
    public static bool TryRead(string raw, out UpdateIdentity identity)
    {
        identity = null!;
        var f = raw.Split('/');
        if (f.Length != 5 || f.Any(v => v.Length is 0 or > 200 || v.Any(char.IsControl)) || !Service(f[0]) || !Sid(f[4]) || !f[3].All(char.IsAsciiLetter) || !Guid.TryParseExact(f[1], "D", out var update) || update == Guid.Empty || !int.TryParse(f[2], NumberStyles.None, CultureInfo.InvariantCulture, out var revision))
            return false;
        identity = new(f[0].ToLowerInvariant(), update, revision, f[4], f[3]);
        return true;
    }
}

public sealed record HistoryEvidence(string? UpdateId, int? Revision, string? Service, HistoryOperation? Action,
    string? Client, int ResultCode, int HResult, int? UnmappedResultCode = null)
{
    public string HResultHex => $"0x{HResult:X8}";
    public string? UnmappedHex => UnmappedResultCode is int value ? $"0x{value:X8}" : null;
    public string? HResultDescription => DescribeCode(HResult);
    public string? UnmappedDescription => UnmappedResultCode is int value ? DescribeCode(value) : null;
    private static string? DescribeCode(int code)
    {
        if (code == 0) return null;
        string description = unchecked((uint)code) switch
        {
            0x80004005 => "Unspecified failure (E_FAIL)", 0x80070005 => "Access is denied", 0x80070070 => "The disk is full",
            0x80D03805 => "Delivery Optimization detected no network", _ => UpdateErrors.GetErrorStr(unchecked((uint)code))
        };
        return description.StartsWith("Unknown Error",StringComparison.Ordinal) ? null : description;
    }
}

public sealed record ViewRow(string Id, string Title, string State, string? Kind = null, string? Source = null, string? KB = null, DateTime? Date = null, decimal? Size = null, string? CurrentVersion = null, string? AvailableVersion = null, string? Context = null, string? Rule = null, bool? Downloaded = false, string? VersionSource = null)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Family { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public AppUpdateDetails? AppUpdate { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ProductId { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Role { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? Scope { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public PackageIdentityInfo? PackageIdentity { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? NativeInstallState { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public HistoryEvidence? History { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public IReadOnlyList<WuaPropertyIssue>? MetadataIssues { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public PolicyEditor? PolicyEditor { get; init; }
    [JsonIgnore] public object? AppDetail { get; init; }
    [JsonIgnore]
    public MsUpdate? Update { get; init; }
}

public static class InventoryView
{
    public static readonly string[] SortKeys = ["title", "date", "size", "kb", "state", "kind", "source", "current", "available", "category", "native state", "confidence", "operation", "client", "hresult", "unmapped", "rule", "family", "context", "role", "classification", "manufacturer", "device class"];
    public static IReadOnlyList<ViewRow> Rows(Inventory inventory, Section section)
    {
        IEnumerable<MsUpdate> offers = section switch
        {
            Section.Updates => inventory.Offers.Where(o => o.Kind != OfferKind.Driver),
            Section.Drivers => inventory.Offers.Where(o => o.Kind == OfferKind.Driver),
            Section.Installed => inventory.Offers.Where(o => o.State == MsUpdate.UpdateState.Installed),
            Section.Hidden => inventory.Offers.Where(o => o.State == MsUpdate.UpdateState.Hidden),
            Section.History => inventory.History,
            _ => []
        };
        var duplicates = new Dictionary<string, int>(StringComparer.Ordinal);
        return offers.Select(o =>
        {
            string id;
            if (o.Identity != null)
                id = OfferKey.Format(o.Identity);
            else
            {
                var key = $"{o.UUID}/{o.HistoryRevision}/{o.Date.Ticks}/{o.HistoryServiceId}/{o.HistoryAction}/{o.ResultCode}/{o.HResult}/{o.ApplicationID}/{o.Title}";
                var digest = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(key)));
                int n = duplicates.GetValueOrDefault(digest);
                duplicates[digest] = n + 1;
                id = (section == Section.History ? "history/" : "saved/") + digest + "/" + n;
            }

            string? historyKind = o.HistoryKind;
            if (section == Section.History && historyKind == null && o.HistoryServiceId != null && o.HistoryRevision is int rev && Guid.TryParse(o.UUID,out var guid))
            {
                var kinds = inventory.Offers.Where(item => item.Identity is {} key && key.UpdateId == guid && key.Revision == rev &&
                    string.Equals(key.Service,o.HistoryServiceId,StringComparison.OrdinalIgnoreCase)).Select(item => item.Kind).Distinct().ToArray();
                if (kinds.Length == 1) historyKind = kinds[0] switch { OfferKind.Driver => "Drivers", OfferKind.Software => "Windows Updates", _ => null };
            }
            var available = o.OfferedVersion ?? (o.Kind == OfferKind.Driver ? DeviceVersions.Offered(o.Title) : null);
            return new ViewRow(id, o.Title, section == Section.History ? ((HistoryResult)o.ResultCode).ToString() : o.State.ToString(), section == Section.History ? historyKind ?? "Unknown" : o.Kind.ToString(), o.Identity?.Service ?? o.HistoryServiceId, string.IsNullOrEmpty(o.KB) ? null : o.KB, o.MetadataIssues.Any(x => x.Property == "LastDeploymentChangeTime") ? null : o.Date, o.MetadataIssues.Any(x => x.Property == "MaxDownloadSize") ? null : o.Size, CurrentVersion: o.CurrentDriverVersion, AvailableVersion: available, Context: o.Identity?.Scope == "MachineOnly" ? "machine" : o.Identity?.UserSid, VersionSource: o.VersionSource ?? (available == null ? null : "WUA title"), Downloaded: o.Downloaded)
            {
                History = section == Section.History ? new(o.UUID,o.HistoryRevision,o.HistoryServiceId,o.HistoryAction,o.ApplicationID,o.ResultCode,o.HResult,o.UnmappedResultCode) : null,
                MetadataIssues=o.MetadataIssues.Length == 0 ? null : o.MetadataIssues,
                Scope = o.Identity?.Scope,
                Update = o
            };
        }).ToArray();
    }

    public static IReadOnlyList<ViewRow> Arrange(IEnumerable<ViewRow> rows, string filter, string sort, bool descending, bool group = false)
    {
        if (!SortKeys.Contains(sort, StringComparer.OrdinalIgnoreCase))
            throw new ArgumentException("Unknown sort field: " + sort);
        var terms = filter.Split(' ', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        rows = rows.Where(r => terms.All(t => new[] { r.Title, r.KB, r.State, r.Kind, r.Source, r.Context, r.Id, r.Family, r.ProductId, r.Role, r.CurrentVersion, r.AvailableVersion, r.Update?.Category, r.Rule, r.AppUpdate?.NativeState, r.AppUpdate?.Confidence }.Any(s => s?.Contains(t, StringComparison.OrdinalIgnoreCase) == true)));
        var ordered = TableLayout.Sort(rows,sort,descending);
        return group ? ordered.OrderBy(r => r.Update?.Category, StringComparer.OrdinalIgnoreCase).ToArray() : ordered.ToArray();
    }
}
