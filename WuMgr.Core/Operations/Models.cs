using System.Collections.Immutable;

namespace WuMgr.Core;

public sealed record UpdateIdentity(string Service, Guid UpdateId, int Revision, string UserSid, string Scope);
public sealed record UpdateSource(string Name, string Id, bool Managed, bool Default);

public enum OfferKind { Unknown, Software, Driver }
public enum HistoryOperation { Installation = 1, Uninstallation = 2 }
public enum HistoryResult { NotStarted, InProgress, Succeeded, SucceededWithErrors, Failed, Aborted }

public sealed record MsUpdate
{
    public enum UpdateState { None, Pending, Installed, Hidden, History, Unknown }
    [Flags]
    public enum UpdateAttr { None = 0, Beta = 1, Downloaded = 2, Hidden = 4, Installed = 8, Mandatory = 16,
        Uninstallable = 32, Exclusive = 64, Reboot = 128, AutoSelect = 256 }

    public UpdateIdentity? Identity { get; init; }
    public string? CurrentDriverVersion { get; init; }
    public string? OfferedVersion { get; init; }
    public string? VersionSource { get; init; }
    public string? Classification { get; init; }
    public string? Product { get; init; }
    public string? DriverClass { get; init; }
    public string? HistoryKind { get; init; }
    public int? UnmappedResultCode { get; init; }
    public string? DriverManufacturer { get; init; }
    public string? DriverModel { get; init; }
    public string? HardwareId { get; init; }
    public DateTime? DriverDate { get; init; }
    public OfferKind Kind { get; init; }
    public string? HistoryServiceId { get; init; }
    public int? HistoryRevision { get; init; }
    public HistoryOperation? HistoryAction { get; init; }
    public string UUID { get; init; } = "";
    public string KB { get; init; } = "";
    public string Title { get; init; } = "";
    public string Description { get; init; } = "";
    public string Category { get; init; } = "";
    public DateTime Date { get; init; }
    public decimal Size { get; init; }
    public string SupportUrl { get; init; } = "";
    public string ApplicationID { get; init; } = "";
    public ImmutableArray<string> Downloads { get; init; } = [];
    public UpdateState State { get; init; }
    public int Attributes { get; init; }
    public int UnknownAttributes { get; init; }
    public ImmutableArray<WuaPropertyIssue> MetadataIssues { get; init; } = [];
    public bool? Flag(UpdateAttr flag) => (UnknownAttributes & (int)flag) != 0 ? null : (Attributes & (int)flag) != 0;
    public bool? Downloaded => Flag(UpdateAttr.Downloaded);
    public bool? Installed => Flag(UpdateAttr.Installed);
    public bool? Hidden => Flag(UpdateAttr.Hidden);
    public bool? Uninstallable => Flag(UpdateAttr.Uninstallable);
    internal UpdateState ObservedState() => Hidden switch {
        true => UpdateState.Hidden, false when Installed == true => UpdateState.Installed,
        false when Installed == false => UpdateState.Pending, _ => UpdateState.Unknown };
    internal bool CanAttempt(UpdateAction action) => action switch {
        UpdateAction.Install or UpdateAction.ManualInstall => Installed.HasValue && Hidden.HasValue &&
            Flag(UpdateAttr.Exclusive).HasValue && (action != UpdateAction.Install || Downloaded.HasValue),
        UpdateAction.Uninstall => false, // Read-only legacy value; CBS has its own authority and identity.
        UpdateAction.Hide or UpdateAction.Unhide => Hidden.HasValue,
        _ => true };
    public int ResultCode { get; init; }
    public int HResult { get; init; }
}

public sealed record Inventory(ImmutableArray<MsUpdate> Offers, ImmutableArray<MsUpdate> History)
{
    public ImmutableArray<WuaPropertyIssue> MetadataIssues { get; init; } = [];
    public static Inventory Empty { get; } = new([], []);
}

public enum UpdateAction { Download, Install, ManualDownload, ManualInstall, Uninstall, Hide, Unhide }
public enum Outcome { Succeeded, Partial, Failed, Canceled, Skipped, Busy }
public sealed record ItemResult(UpdateIdentity? Identity, Outcome Status, int? HResult = null,
    string? Detail = null, bool Reboot = false, int? ExitCode = null, int? NativeErrorCode = null);
public sealed record OperationResult(Outcome Status, ImmutableArray<ItemResult> Items,
    string? Detail = null, int? HResult = null, bool Reboot = false)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<Management.ScopeObservation>? Searches { get; init; }
    public IReadOnlyList<WuaPropertyIssue>? MetadataIssues { get; init; }
    internal static OperationResult FromItems(IEnumerable<ItemResult> items)
    {
        var rows = items.ToImmutableArray();
        var outcomes = rows.Select(r => r.Status).Distinct().ToArray();
        var overall = outcomes.Length switch { 0 => Outcome.Skipped, 1 => outcomes[0], _ => Outcome.Partial };
        return new(overall, rows, Reboot: rows.Any(r => r.Reboot));
    }

    public DownloadJobEvidence? DownloadJob { get; init; }
    internal static OperationResult Error(Exception error)
    {
        var detail = error is System.Runtime.InteropServices.COMException
            ? $"{error.Message} (0x{error.HResult:X8}, {UpdateErrors.GetErrorStr(unchecked((uint)error.HResult))})"
            : error.Message;
        return new(Outcome.Failed, [], detail, error.HResult);
    }
}

public sealed record UpdateProgress(int Count, int Percent, int Index, int ItemPercent, string Title, string? Phase = null, Guid? UpdateId = null, int? Revision = null, bool NativeJobStarted = false);
public sealed record SearchOptions(string? Source = null, bool OfflineCab = false, bool RefreshCab = false,
    bool IncludeSuperseded = false, string CabUrl = "https://go.microsoft.com/fwlink/p/?LinkID=74689", bool LocalMetadata = false, Management.SearchAudience Scope = Management.SearchAudience.Default);
