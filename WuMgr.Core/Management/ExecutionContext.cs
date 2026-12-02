using System.ComponentModel;
using WuMgr.Core.Applications;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Security.Principal;
using Microsoft.Win32.SafeHandles;

namespace WuMgr.Core.Management;

public sealed record SessionIdentity(string ActorSid, string? InitiatingSid, int SessionId, string ElevationType,
    bool Elevated, bool Administrator, string Role)
{
    public string AdministratorMembership { get; init; } = "Unknown";
    public string PowerUserMembership { get; init; } = "Unknown";
    public int? MembershipReadError { get; init; }
    public bool? PowerUser { get; init; }
    internal Reply? ExportAccess(Request request)
    {
        if (request.Action != ActionId.Export) return null;
        if (DifferentAccount && request.Ids.Any(id => OfferKey.TryRead(id,out var key) && key.Scope == "CurrentUserOnly") ||
            request.Ids.Any(id => OfferKey.TryRead(id,out var offer) && offer.UserSid != ActorSid))
            return new(3,"context_mismatch","Open a session for the same offer owner.");
        return !Administrator && Role != "SYSTEM" && PowerUser == false
            ? new(3,"elevation_required","CopyFromCache requires an enabled Administrators or Power Users group in the same account.",new { Role, Administrator, PowerUser })
            : null;
    }

    public bool DifferentAccount => InitiatingSid != null && InitiatingSid != ActorSid;

    internal static SessionIdentity Read(string? initiatingSid, Func<TokenAccessLevels, WindowsIdentity>? openToken = null)
    {
        openToken ??= WindowsIdentity.GetCurrent;
        using var identity = openToken(Caller.MembershipAccess);
        string sid = identity.User?.Value ?? throw new InvalidOperationException("Missing token SID.");
        bool admin = Caller.IsAdministrator(identity);
        bool power = new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.PowerUser);
        var groups = ReadGroups(identity.AccessToken);
        return FromToken(sid, initiatingSid, TokenValue(identity.AccessToken, TokenField.SessionId),
            TokenValue(identity.AccessToken, TokenField.ElevationType), TokenValue(identity.AccessToken, TokenField.Elevation) != 0, admin,power,groups.Admin,groups.Power) with { MembershipReadError = groups.Error };
    }

    internal static SessionIdentity FromToken(string sid, string? initiator, int session, int elevationType, bool elevated, bool admin, bool? power = null,
        string adminGroup = "Unknown", string powerGroup = "Unknown")
    {
        var type = elevationType switch { 1 => "Default", 2 => "Full", 3 => "Limited", _ => "Unknown" };
        var role = sid == "S-1-5-18" ? "SYSTEM" : admin ? elevated ? "ElevatedAdministrator" : "Administrator" :
            type == "Limited" && adminGroup == "DenyOnly" ? "FilteredAdministrator" :
            power == true ? elevated ? "ElevatedPowerUser" : "PowerUser" :
            type == "Limited" && powerGroup == "DenyOnly" ? "FilteredPowerUser" :
            type == "Limited" ? "FilteredUser" : "StandardUser";
        return new(sid,initiator,session,type,elevated,admin,role)
        { PowerUser = power, AdministratorMembership = adminGroup, PowerUserMembership = powerGroup };
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SidAttributes { public IntPtr Sid; public uint Attributes; }

    private static (string Admin,string Power,int? Error) ReadGroups(SafeAccessTokenHandle token)
    {
        const int groupsClass = 2, insufficientBuffer = 122;
        GetTokenGroups(token,groupsClass,IntPtr.Zero,0,out int length);
        int error = Marshal.GetLastWin32Error();
        if (error != insufficientBuffer || length < IntPtr.Size) return ("Unknown","Unknown",error);
        IntPtr buffer = Marshal.AllocHGlobal(length);
        try
        {
            if (!GetTokenGroups(token,groupsClass,buffer,length,out int used))
                return ("Unknown","Unknown",Marshal.GetLastWin32Error());
            int count = Marshal.ReadInt32(buffer), stride = Marshal.SizeOf<SidAttributes>();
            if (count < 0 || used < IntPtr.Size || count > (used-IntPtr.Size)/stride) return ("Unknown","Unknown",13);
            string admin = "Absent", power = "Absent";
            for (int i=0; i<count; i++)
            {
                var group = Marshal.PtrToStructure<SidAttributes>(buffer+IntPtr.Size+i*stride);
                var sid = new SecurityIdentifier(group.Sid);
                string state = (group.Attributes & 0x10) != 0 ? "DenyOnly" : (group.Attributes & 4) != 0 ? "Enabled" : "Disabled";
                if (sid.IsWellKnown(WellKnownSidType.BuiltinAdministratorsSid)) admin=state;
                if (sid.IsWellKnown(WellKnownSidType.BuiltinPowerUsersSid)) power=state;
            }
            return (admin,power,null);
        }
        finally { Marshal.FreeHGlobal(buffer); }
    }
    [DllImport("advapi32.dll",EntryPoint="GetTokenInformation",SetLastError=true)]
    private static extern bool GetTokenGroups(SafeAccessTokenHandle token,int field,IntPtr data,int size,out int required);

    public static bool ValidSid(string? sid)
    {
        if (sid == null || !sid.StartsWith("S-1-", StringComparison.Ordinal) || sid.Length > 184) return false;
        string[] parts = sid[4..].Split('-');
        if (parts.Length is < 2 or > 16 || !ulong.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var authority) ||
            authority > 0xffffffffffff || parts.Any(p => p.Length > 1 && p[0] == '0')) return false;
        return parts.Skip(1).All(p => uint.TryParse(p, NumberStyles.None, CultureInfo.InvariantCulture, out _));
    }

    internal Reply? Guard(Request r)
    {
        bool userRead = r.Action == ActionId.PackageStates ? r.PackageView == PackageView.Registered &&
            (r.TargetUser == null || r.TargetUser == ActorSid) : r.Section == Section.Applications ?
            r.Action == ActionId.List || (r.Action == ActionId.Show ?
                !OfferKey.TryRead(r.Ids[0], out var app) || app.Scope != nameof(SearchAudience.MachineOnly) :
                r.Audience != SearchAudience.MachineOnly) :
            r.Action is ActionId.Search or ActionId.BackgroundScan ? r.Audience != SearchAudience.MachineOnly :
            ManagementSession.IsUpdateAction(r.Action) && r.Ids.Any(id => !OfferKey.TryRead(id, out var k) || k.Scope != nameof(SearchAudience.MachineOnly));
        if (PayloadCommands.Handles(r))
            userRead = r.Action == ActionId.DeployPackage || r.Ids.Any(id => OfferKey.TryRead(id, out var key) && key.Scope == nameof(SearchAudience.CurrentUserOnly));
        return (DifferentAccount && userRead) || (r.ExpectedUser != null && r.ExpectedUser != ActorSid)
            ? new Reply(3, "context_mismatch", "This user-scoped operation requires the initiating or expected account. Open its own session.") : null;
    }

    private enum TokenField { SessionId = 12, ElevationType = 18, Elevation = 20 }

    private static int TokenValue(SafeAccessTokenHandle token, TokenField field)
    {
        if (!GetTokenInformation(token, field, out int value, sizeof(int), out _))
            throw new Win32Exception(Marshal.GetLastWin32Error());
        return value;
    }

    [DllImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetTokenInformation(SafeAccessTokenHandle token, TokenField informationClass, out int value,
        int length, out int returnedLength);
}

public enum SearchAudience { Default, MachineOnly, CurrentUserOnly, Both }
public enum PackageView { Registered, UserStates, Provisioned }

public static class SearchAudiences
{
    public static SearchAudience[] Expand(SearchAudience? value, bool application) => value switch
    {
        SearchAudience.Both => [SearchAudience.MachineOnly, SearchAudience.CurrentUserOnly],
        null or SearchAudience.Default => [application ? SearchAudience.CurrentUserOnly : SearchAudience.Default],
        SearchAudience.MachineOnly or SearchAudience.CurrentUserOnly => [value.Value],
        _ => throw new ArgumentOutOfRangeException(nameof(value))
    };

    public static SearchAudience Parse(string value) => value.ToLowerInvariant() switch
    {
        "machine" or "machineonly" => SearchAudience.MachineOnly,
        "current" or "currentuseronly" => SearchAudience.CurrentUserOnly,
        "both" => SearchAudience.Both,
        _ => throw new ArgumentException("Choose machine, current or both.")
    };

    internal static void Apply(WUApiLib.IUpdateSearcher searcher, SearchAudience scope)
    {
        if (scope == SearchAudience.Default) return;
        if (searcher is not WUApiLib.IUpdateSearcher3 scoped) throw new NotSupportedException("IUpdateSearcher3 is unavailable.");
        scoped.SearchScope = scope switch
        {
            SearchAudience.MachineOnly => WUApiLib.SearchScope.searchScopeMachineOnly,
            SearchAudience.CurrentUserOnly => WUApiLib.SearchScope.searchScopeCurrentUserOnly,
            _ => throw new ArgumentException("Expected one native search scope.")
        };
    }
}

public sealed record ScopeObservation(SearchAudience Scope, string ActorSid, string Subject, int ExitCode, string Code,
    int? Count, string Message, int? HResult = null)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public Applications.ApplicationObservation? Catalog { get; init; }
    internal static Reply Combined(IReadOnlyList<ScopeObservation> legs, IReadOnlyList<ViewRow> rows)
    {
        var first = legs[0];
        bool allOk = legs.All(l => l.ExitCode == 0);
        bool anyResult = legs.Any(l => l.Count.HasValue);
        int exit = allOk ? 0 : anyResult ? 5 : first.ExitCode;
        string code = allOk ? "ok" : anyResult ? "partial" : first.Code;
        return new Reply(exit, code, string.Join(" · ", legs.Select(l => $"{l.Scope}: {l.Code} ({l.Count?.ToString() ?? "—"})")), rows)
            { Searches = legs };
    }

    internal static ScopeObservation Create(SearchAudience scope, string actor, Reply reply, int? count, int? hr = null)
        => new(scope, actor, scope == SearchAudience.CurrentUserOnly ? actor : scope == SearchAudience.MachineOnly ? "machine" : "WUA default",
            reply.ExitCode, reply.Code, count, reply.Message, hr) { Catalog = reply.Applications };
}
