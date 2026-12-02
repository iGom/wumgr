using Windows.Management.Deployment;
using WuMgr.Core.Management;

namespace WuMgr.Core.Applications;

internal static class PackageStates
{
    private const PackageTypes Types = PackageTypes.Main | PackageTypes.Framework | PackageTypes.Resource | PackageTypes.Bundle | PackageTypes.Optional;

    internal static string Subject(Request r, string actor) => r.PackageView switch
    {
        PackageView.Provisioned => "machine",
        PackageView.UserStates => r.TargetUser ?? "all",
        _ => r.TargetUser ?? actor
    };

    internal static ViewRow Row(PackageIdentityInfo id, string subject, string state, string api, string? nativeState, string? kind = null)
    {
        var scope = state == "Provisioned" ? "MachineOnly" : "UserRegistration";
        return new("state/" + subject + "/" + id.FullName, id.Name, state, kind ?? nativeState, api,
            CurrentVersion: id.Version, Context: subject, VersionSource: "Package.Id")
            { Family = id.Family, Scope = scope, NativeInstallState = nativeState, PackageIdentity = id, AppDetail = id };
    }

    internal static string InstallState(PackageInstallState state) => state == PackageInstallState.Installed ? "Registered" : state.ToString();

    internal static Reply Read(Request r, SessionIdentity context, CancellationToken token)
    {
        string target = Subject(r, context.ActorSid);
        string api = r.PackageView switch
        {
            PackageView.UserStates => "PackageManager.FindUsers",
            PackageView.Provisioned => "PackageManager.FindProvisionedPackages",
            _ => "PackageManager.FindPackagesForUserWithPackageTypes"
        };
        var issues = new List<AppIssue>();
        var rows = new List<ViewRow>();
        var started = DateTimeOffset.UtcNow;
        Reply Finish(Reply reply, int count) => reply with { Applications = new(api, context.ActorSid, target, started, false, count, [.. issues]) };
        if ((r.PackageView != PackageView.Registered || target != context.ActorSid) && !context.Administrator)
            return Finish(new(3, "elevation_required", "Reading device-wide package state or a different SID requires an administrator."), 0);
        try
        {
            var manager = new PackageManager();
            IEnumerable<Windows.ApplicationModel.Package> packages = r.PackageView switch
            {
                PackageView.Registered => manager.FindPackagesForUserWithPackageTypes(target == context.ActorSid ? "" : target, Types),
                PackageView.UserStates => manager.FindPackagesWithPackageTypes(Types),
                PackageView.Provisioned => manager.FindProvisionedPackages(),
                _ => throw new ArgumentOutOfRangeException(nameof(r))
            };
            foreach (var package in packages)
            {
                token.ThrowIfCancellationRequested();
                string? full = null;
                try
                {
                    var id = NativeCatalog.PackageId(package.Id);
                    full = id.FullName;
                    if (r.PackageView == PackageView.UserStates)
                    {
                        foreach (var user in manager.FindUsers(full))
                        {
                            token.ThrowIfCancellationRequested();
                            if (target == "all" || target == user.UserSecurityId)
                                rows.Add(Row(id, user.UserSecurityId, InstallState(user.InstallState), api, user.InstallState.ToString(),NativeCatalog.Kind(package)));
                        }
                    }
                    else rows.Add(Row(id, target, r.PackageView == PackageView.Provisioned ? "Provisioned" : "Registered", api, null,NativeCatalog.Kind(package)));
                }
                catch (Exception e) when (e is not OperationCanceledException)
                { issues.Add(new(api, (full ?? "Package identity") + ": " + e.Message, e.HResult)); }
            }
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            issues.Add(new(api, e.Message, e.HResult));
            if (rows.Count == 0) return Finish(Reply.Error(e), 0);
        }
        var ordered = InventoryView.Arrange(rows, r.Filter, r.Sort, r.Descending, r.Group);
        if (rows.Count == 0 && issues.Count != 0 && issues.All(i => i.HResult == unchecked((int)0x80070005)))
            return Finish(new(3, "access_denied", "Windows denied package state access."), 0);
        return Finish(new(issues.Count == 0 ? 0 : 5, issues.Count == 0 ? "ok" : "partial",
            $"{api} · {target} · {ordered.Count} rows · {issues.Count} issues", ordered), ordered.Count);
    }
}
