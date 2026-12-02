using Windows.Management.Deployment;
using WuMgr.Core.Management;

namespace WuMgr.Core.Applications;

internal static class LocalDeployment
{
    internal static bool Matches(ManifestIdentity expected, bool bundle, PackageIdentityInfo actual, string publisher, bool isBundle) =>
        bundle == isBundle && ApplicationCatalog.Equal(actual.Name,expected.Name) &&
        ApplicationCatalog.Equal(actual.Family,expected.Family) && ApplicationCatalog.Equal(publisher,expected.Publisher) &&
        actual.Version == expected.Version && (bundle || ApplicationCatalog.Equal(actual.Architecture,expected.Architecture ?? "neutral") &&
        ApplicationCatalog.Equal(actual.ResourceId,expected.ResourceId ?? ""));

    internal static async Task<Reply> Execute(Request r, IProgress<UpdateProgress>? progress, CancellationToken token)
    {
        var paths = new[] { r.Payload.File! }.Concat(r.Payload.Dependencies).Select(Path.GetFullPath).ToArray();
        if (paths.Distinct(StringComparer.OrdinalIgnoreCase).Count() != paths.Length)
            return Reply.Invalid("Supply each local file exactly once.");
        var handles = new List<FileStream>();
        var checks = new List<PackageCheck>();
        try
        {
            foreach (string path in paths)
            {
                token.ThrowIfCancellationRequested();
                FileStream stream;
                try { stream = PackageInspection.Open(path); }
                catch (IOException e) when (checks.Count > 0 && e is FileNotFoundException or DirectoryNotFoundException)
                { return new(4,"dependency_file_missing","A supplied dependency file is absent.",
                    new { path, phase = "open_dependency", deploymentStarted = false, hResult = $"0x{e.HResult:X8}" }); }
                handles.Add(stream); // Hold read leases until deployment and registration observation finish.
                checks.Add(PackageInspection.Verify(stream,checks.Count == 0 ? r.Payload : new(),null,null,token));
            }
            if (checks.Any(c => !c.Verified)) return new(1,"verification_failed","Package integrity or trust failed.",checks);
            if (r.Action == ActionId.VerifyPackage) return Reply.Ok(checks[0],"Package verified");
            var manager = new PackageManager();
            var op = manager.AddPackageAsync(new Uri(paths[0]),paths.Skip(1).Select(p => new Uri(p)),DeploymentOptions.None);
            DeploymentResult? result = null;
            Exception? failure = null;
            try
            {
                result = await op.AsTask(token,new Progress<DeploymentProgress>(p => progress?.Report(new(paths.Length,(int)p.percentage,1,
                    (int)p.percentage,p.state.ToString())))).ConfigureAwait(false);
            }
            catch (Exception e)
            {
                failure = e;
                try { result = op.GetResults(); }
                catch (Exception) { /* WinRT may expose only the HRESULT on error. */ }
            }
            var identity = checks[0].Structure.Identity!;
            var registered = new List<PackageIdentityInfo>();
            bool bundle = checks[0].Structure.Kind == "Bundle", observed = false;
            string? readError = null;
            try
            {
                var types = bundle ? PackageTypes.Bundle : PackageTypes.Main | PackageTypes.Framework | PackageTypes.Resource | PackageTypes.Optional;
                foreach (var package in manager.FindPackagesForUserWithPackageTypes("", types))
                {
                    if (!ApplicationCatalog.Equal(package.Id.FamilyName,identity.Family)) continue;
                    var candidate = NativeCatalog.PackageId(package.Id);
                    registered.Add(candidate);
                    observed |= Matches(identity,bundle,candidate,package.Id.Publisher,package.IsBundle);
                }
            }
            catch (Exception e) { readError = e.Message; }
            int? hr = result?.ExtendedErrorCode?.HResult;
            bool success = failure == null && result != null && hr is (null or 0);
            var data = new { checks, activityId = result?.ActivityId, extendedError = hr, errorText = result?.ErrorText,
                operationHResult = failure?.HResult, operationError = failure?.Message, registered, registrationReadError = readError, observed };
            return failure is OperationCanceledException ? new(130,"canceled","Deployment canceled.",data) :
                !success ? new(1,(hr == unchecked((int)0x80073CF3) || failure?.HResult == unchecked((int)0x80073CF3)) ? "deployment_resolution_failed" : "deployment_failed",
                    "PackageManager deployment failed.",data) :
                observed ? Reply.Ok(data,"Deployment and registration confirmed") :
                new(5,"partial","Deployment completed. Exact registration could not be confirmed.",data);
        }
        finally { foreach (var handle in handles) handle.Dispose(); }
    }
}
