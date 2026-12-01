using System.Diagnostics;
using System.Runtime.InteropServices;
using Windows.Management.Deployment;
using WuMgr.Core.Management;

namespace WuMgr.Cli;

internal static class ElevatedTerminal
{
    // The asInvoker copy has already passed through ShellExecute(runas). Resolve the signed
    // package on this account, never an elevated executable from PATH or a user-writable alias.
    internal static bool TryOpen(string initiatingSid)
    {
        if (!SessionIdentity.ValidSid(initiatingSid)) return false;
        try
        {
            var manager = new PackageManager();
            var roots = manager.FindPackageVolumes().Where(v => !v.IsOffline).Select(v => Path.TrimEndingDirectorySeparator(v.PackageStorePath)).ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (string family in new[] { "Microsoft.WindowsTerminal_8wekyb3d8bbwe", "Microsoft.WindowsTerminalPreview_8wekyb3d8bbwe" })
            foreach (var package in manager.FindPackagesForUser("", family))
            {
                if (package.IsBundle || package.IsResourcePackage || package.IsDevelopmentMode || package.Id.FamilyName != family ||
                    package.SignatureKind is not (Windows.ApplicationModel.PackageSignatureKind.Store or Windows.ApplicationModel.PackageSignatureKind.System)) continue;
                string location = Path.GetFullPath(package.InstalledLocation.Path);
                if (Path.GetDirectoryName(location) is not {} parent || !roots.Contains(parent)) continue;
                string wt = Path.Combine(location, "WindowsTerminal.exe");
                if (!File.Exists(wt)) continue;
                var start = new ProcessStartInfo(wt) { UseShellExecute = false };
                foreach (string arg in new[] { "-w", "-1", "new-tab", Environment.ProcessPath!, "--elevated-tui", initiatingSid })
                    start.ArgumentList.Add(arg);
                using var terminal = Process.Start(start);
                if (terminal != null && (!terminal.WaitForExit(450) || terminal.ExitCode == 0)) return true;
            }
        }
        catch (Exception e) when (e is COMException or UnauthorizedAccessException or IOException or System.ComponentModel.Win32Exception or InvalidOperationException)
        { Console.Error.WriteLine("Windows Terminal unavailable. Opening the current console. " + e.Message); }
        return false;
    }
}
