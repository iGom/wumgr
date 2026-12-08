using System.Runtime.InteropServices;
using Windows.ApplicationModel;
using Windows.Management.Deployment;
using WUApiLib;

namespace WuMgr.Core.Applications;

internal static class NativeCatalog
{
    internal static PackageInventory Packages(string sid, CancellationToken token)
    {
        const PackageTypes types = PackageTypes.Main | PackageTypes.Framework | PackageTypes.Resource |
                                   PackageTypes.Bundle | PackageTypes.Optional;
        var manager = new PackageManager();
        var packages = new Dictionary<string, RegisteredPackage>(StringComparer.OrdinalIgnoreCase);
        var issues = new List<AppIssue>();
        // Empty userSecurityId means the current user; this enumerates that user's registrations.
        foreach (var package in manager.FindPackagesForUserWithPackageTypes("", types))
        {
            token.ThrowIfCancellationRequested();
            try
            {
                var id = PackageId(package.Id);
                var dependencies = new List<PackageIdentityInfo>();
                try
                {
                    foreach (var dependency in package.Dependencies) dependencies.Add(PackageId(dependency.Id));
                }
                catch (Exception e) when (MetadataError(e))
                { issues.Add(new("Package.Dependencies", id.FullName + ": " + e.Message, e.HResult)); }
                string kind = Kind(package);
                var registered = new RegisteredPackage(id, package.Id.Publisher, kind, [.. dependencies]);
                if (kind == "Main")
                {
                    try { registered = registered with { IsStub = package.IsStub }; }
                    catch (Exception e) when (e is not OperationCanceledException)
                    { issues.Add(new("Package.IsStub", id.FullName + ": " + e.Message, e.HResult)); }
                    try
                    {
                        string preference = manager.GetPackageStubPreference(id.Family).ToString();
                        if (preference is "Full" or "Stub") registered = registered with { StubPreference = preference };
                        else issues.Add(new("PackageStubPreference", id.Family + ": unrecognized value."));
                    }
                    catch (Exception e) when (e is not OperationCanceledException)
                    { issues.Add(new("PackageStubPreference", id.Family + ": " + e.Message, e.HResult)); }
                }
                packages[id.FullName] = registered;
            }
            catch (Exception e) when (MetadataError(e)) { issues.Add(new("PackageManager", e.Message, e.HResult)); }
        }
        return new(sid, DateTimeOffset.UtcNow, [.. packages.Values], [.. issues]);
    }

    internal static string Kind(Package package) => package.IsBundle ? "Bundle" : package.IsFramework ? "Framework" :
        package.IsResourcePackage ? "Resource" : package.IsOptional ? "Optional" : "Main";

    internal static PackageIdentityInfo PackageId(Windows.ApplicationModel.PackageId id)
    {
        var v = id.Version;
        return new(id.Name, id.FamilyName, id.FullName, $"{v.Major}.{v.Minor}.{v.Build}.{v.Revision}",
            id.Architecture.ToString().ToLowerInvariant(), id.ResourceId, id.PublisherId);
    }

    private static bool MetadataError(Exception e) => e is COMException or UnauthorizedAccessException or
        InvalidOperationException or IOException or ArgumentException;

    internal static ISearchResult Query(DcatPlan plan, CancellationToken token, List<AppIssue> issues)
    {
        token.ThrowIfCancellationRequested();
        var services = new UpdateServiceManager().Services;
        if (!services.Cast<IUpdateService>().Any(s => ApplicationCatalog.Equal(s.ServiceID, plan.Service)))
            throw new DcatUnavailableException("The native DCAT service is not registered for this client.");
        var session = new UpdateSession { ClientApplicationID = "WuMgr.DCAT" };
        var searcher = session.CreateUpdateSearcher();
        searcher.ServerSelection = ServerSelection.ssOthers;
        searcher.ServiceID = plan.Service;
        Management.SearchAudiences.Apply(searcher, Management.SearchAudiences.Parse(plan.Scope));
        searcher.Online = plan.Online;
        searcher.IncludePotentiallySupersededUpdates = plan.IncludeSuperseded;
        AppLog.Line("DCAT {0} {1} online={2} criteria={3}", plan.Service, plan.Scope, plan.Online, plan.Criteria);
        using var callback = new WuaCallbacks(null);
        var job = searcher.BeginSearch(plan.Criteria, callback, null);
        var result = callback.End(token, job.RequestAbort, () => searcher.EndSearch(job), job.CleanUp);
        token.ThrowIfCancellationRequested();
        foreach (IUpdateException warning in result.Warnings)
            issues.Add(new("WUA search", warning.Message, warning.HResult));
        if (result.ResultCode == OperationResultCode.orcAborted) throw new OperationCanceledException("DCAT search aborted.");
        if (result.ResultCode is not (OperationResultCode.orcSucceeded or OperationResultCode.orcSucceededWithErrors))
            throw new COMException("DCAT search: " + result.ResultCode, issues.FirstOrDefault()?.HResult ?? unchecked((int)0x80004005));
        if (result.ResultCode == OperationResultCode.orcSucceededWithErrors && issues.Count == 0)
            issues.Add(new("WUA search", "WUA returned SucceededWithErrors."));

        return result;
    }

    internal static RevisionId Identity(IUpdate u)
    {
        var key = u.Identity;
        return new(Guid.Parse(key.UpdateID), key.RevisionNumber);
    }

    internal static DcatGraph Search(string sid, DcatPlan plan, CancellationToken token, IProgress<UpdateProgress>? progress)
    {
        var issues = new List<AppIssue>();
        var result = Query(plan, token, issues);
        OfferMetadata Inspect(IUpdate u, RevisionId id)
        {
            T Read<T>(string field, Func<T> get, T fallback)
            {
                try { return get(); }
                catch (Exception e) when (WuaProjection.ReadError(e))
                { issues.Add(new(field, e.GetType().Name, e.HResult, id)); return fallback; }
            }
            var categories = new List<AppCategory>();
            Read("Categories", () =>
            {
                foreach (ICategory c in u.Categories)
                    if (Guid.TryParse(c.CategoryID, out var guid)) categories.Add(new(guid, c.Name, c.Type));
                return true;
            }, false);
            var contents = new List<ContentResource>();
            Read("DownloadContents", () =>
            {
                foreach (IUpdateDownloadContent c in u.DownloadContents)
                {
                    token.ThrowIfCancellationRequested();
                    var url = Read("DownloadUrl", () => c.DownloadUrl, "");
                    bool? delta = c is IUpdateDownloadContent2 v ? Read<bool?>("IsDeltaCompressedContent", () => v.IsDeltaCompressedContent, null) : null;
                    if (ApplicationCatalog.DescribeUrl(id, url, delta) is {} resource) contents.Add(resource);
                    else issues.Add(new("DownloadContents", "Missing or unrecognized content URI.", Update:id));
                }
                return true;
            }, false);
            return new(Read("Title", () => u.Title, ""), Read<string?>("DeploymentAction", () => u.DeploymentAction.ToString(), null),
                Read<bool?>("IsInstalled", () => u.IsInstalled, null), Read<bool?>("IsDownloaded", () => u.IsDownloaded, null),
                Read<bool?>("IsHidden", () => u.IsHidden, null), [.. categories], [.. contents]) {
                    Description=Read<string?>("Description",()=>u.Description,null),
                    MinDownloadSize=Read<decimal?>("MinDownloadSize",()=>u.MinDownloadSize,null),
                    MaxDownloadSize=Read<decimal?>("MaxDownloadSize",()=>u.MaxDownloadSize,null)
                };
        }
        IEnumerable<IUpdate> Children(IUpdate update)
        {
            var nested = update.BundledUpdates;
            if (nested == null) yield break;
            int count = nested.Count;
            for (int i = 0; i < count; ++i)
            {
                token.ThrowIfCancellationRequested();
                IUpdate child;
                try { child = nested[i]; }
                catch (Exception e) when (WuaProjection.ReadError(e))
                { issues.Add(new("BundledUpdates[" + i + "]", e.GetType().Name, e.HResult)); continue; }
                yield return child;
            }
        }
        return BundleGraph.Read(result.Updates.Cast<IUpdate>(), Identity, Inspect, Children, sid, plan, issues, token, progress);
    }
}

internal sealed class DcatUnavailableException(string message) : Exception(message);
