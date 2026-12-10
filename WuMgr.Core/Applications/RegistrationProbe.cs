using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using Microsoft.Win32.SafeHandles;
using Windows.Management.Deployment;
using WuMgr.Core.Management;

namespace WuMgr.Core.Applications;

internal static class RegistrationProbe
{
    internal static RegistrationReading Read(InstallBinding? binding, SessionIdentity context)
    {
        if (binding == null || binding.Offer.Scope != "CurrentUserOnly" || binding.Offer.UserSid != context.ActorSid || context.DifferentAccount)
            return new("identity_unavailable", [], null, null, null);
        var old = Pending(binding.OldMain, context.ActorSid);
        var target = Pending(binding.TargetMain, context.ActorSid);
        ProcessReading processes;
        try { processes = Processes(binding.OldMain, context); }
        catch (Exception) { processes = new("unavailable", [], 1); }
        try
        {
            var manager = new PackageManager();
            var mains = manager.FindPackagesForUser("", binding.Family)
                .Where(p => NativeCatalog.Kind(p) == "Main").Select(p => p.Id.FullName).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            string? preference = null;
            if (binding.Preference != null)
            {
                try { preference = manager.GetPackageStubPreference(binding.Family).ToString(); }
                catch (Exception) { /* unknown blocks submission for a preference-dependent projection */ }
            }
            return new("observed", mains, old, target, processes) { StubPreference=preference };
        }
        catch (Exception ex) { return new("unavailable", [], old, target, processes, ex.HResult); }
    }

    private static PendingReading Pending(string fullName, string sid)
    {
        PendingSample Call(string? user)
        {
            try
            {
                int hr = MsixIsPackageRegistrationPending(user, fullName, out var pending);
                return new(hr, hr == 0 && pending is 0 or 1 ? pending != 0 : null);
            }
            catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException)
            { return new(null, null, ex.GetType().Name); }
        }
        return new(Call(sid), Call(null));
    }

    private static ProcessReading Processes(string expected, SessionIdentity context)
    {
        var matches = new List<ProcessWitness>();
        int unreadable = 0;
        foreach (var process in Process.GetProcesses())
        using (process)
        {
            try
            {
                if (process.SessionId != context.SessionId) continue;
                using var handle = OpenProcess(0x1000, false, process.Id);
                if (handle.IsInvalid) { unreadable++; continue; }
                uint length = 0;
                int error = GetPackageFullName(handle, ref length, null);
                if (error == 15700) continue; // APPMODEL_ERROR_NO_PACKAGE
                if (error != 122 || length is 0 or > 4096) { unreadable++; continue; }
                var name = new StringBuilder((int)length);
                if (GetPackageFullName(handle, ref length, name) != 0) { unreadable++; continue; }
                if (!ApplicationCatalog.Equal(name.ToString(), expected)) continue;
                if (!GetProcessTimes(handle, out var created, out _, out _, out _) ||
                    !OpenProcessToken(handle, 8, out var token)) { unreadable++; continue; }
                using (token)
                using (var identity = new WindowsIdentity(token.DangerousGetHandle()))
                {
                    var sid = identity.User?.Value;
                    if (sid == null) { unreadable++; continue; }
                    if (sid == context.ActorSid && ProcessIdToSessionId(process.Id, out var session) && session == context.SessionId)
                        matches.Add(new(process.Id, created, sid, session, name.ToString()));
                }
            }
            catch (InvalidOperationException) { /* process exited during enumeration */ }
            catch (Exception) { unreadable++; }
        }
        return new(matches.Count != 0 ? "verified" : unreadable == 0 ? "not_found" : "unavailable", [.. matches], unreadable);
    }

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("AppXDeploymentClient.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int MsixIsPackageRegistrationPending(string? userSid, string packageFullName, out int pending);
    [DllImport("kernel32.dll", ExactSpelling = true)]
    private static extern SafeProcessHandle OpenProcess(uint access, [MarshalAs(UnmanagedType.Bool)] bool inherit, int pid);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int GetPackageFullName(SafeProcessHandle handle, ref uint length, StringBuilder? name);
    [DllImport("kernel32.dll", ExactSpelling = true)]
    private static extern bool GetProcessTimes(SafeProcessHandle handle, out long created, out long exited, out long kernel, out long user);
    [DllImport("kernel32.dll", ExactSpelling = true)]
    private static extern bool ProcessIdToSessionId(int pid, out int session);
    [DllImport("advapi32.dll", ExactSpelling = true)]
    private static extern bool OpenProcessToken(SafeProcessHandle handle, uint access, out SafeAccessTokenHandle token);
}
