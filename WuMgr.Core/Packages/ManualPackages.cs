using System.Collections.Immutable;
using System.Diagnostics;
using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

namespace WuMgr.Core;

internal sealed class ManualPackages(string root, PackageTransfer transfer)
{
    private readonly Dictionary<UpdateIdentity,ImmutableArray<string>> ready = [];
    private static readonly string[] Extensions = [".msu",".msi",".cab",".exe"];

    internal void Clear() => ready.Clear();
    internal bool IsReady(UpdateIdentity id) => ready.ContainsKey(id);

    internal async Task<ItemResult> Download(MsUpdate offer, Action<int> report, CancellationToken token)
    {
        var id = offer.Identity!;
        ready.Remove(id);
        if (offer.Downloads.IsDefaultOrEmpty) return new(id, Outcome.Skipped, Detail: "No package URLs.");
        string context = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(id.Service + "|" + id.UserSid + "|" + id.Scope)));
        var dir = Path.Combine(root, "packages", context, $"{id.UpdateId:N}-{id.Revision}");
        var files = ImmutableArray.CreateBuilder<string>();
        for (int i = 0; i < offer.Downloads.Length; i++)
        {
            int index = i;
            files.Add(await transfer.Get(new Uri(offer.Downloads[i]), Path.Combine(dir, i.ToString(CultureInfo.InvariantCulture)),
                null, p => report((index * 100 + Math.Max(p, 0)) / offer.Downloads.Length), token).ConfigureAwait(false));
        }
        ready[id] = files.ToImmutable();
        return new(id, Outcome.Succeeded);
    }

    internal async Task<ItemResult> Install(MsUpdate offer, CancellationToken token)
    {
        var id = offer.Identity!;
        if (!IsReady(id))
            return new(id, Outcome.Skipped, Detail: "This revision has no completed download in this session.");
        var files = ready[id];
        bool reboot = false;
        int? lastExit = null;
        foreach (var file in files)
        {
            if (token.IsCancellationRequested) return new(id, Outcome.Canceled, Reboot: reboot, ExitCode: lastExit);
            ItemResult result;
            try { result = await InstallFile(file, id, token).ConfigureAwait(false); }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { return new(id, Outcome.Canceled, Reboot: reboot, ExitCode: lastExit); }
            catch (System.ComponentModel.Win32Exception e)
            {
                return new(id,Outcome.Failed,e.HResult,e.Message,reboot,lastExit,e.NativeErrorCode);
            }
            catch (Exception e) { return new(id, Outcome.Failed, e.HResult, e.Message, reboot, lastExit); }
            reboot |= result.Reboot;
            if (result.Status != Outcome.Succeeded) return result with { Reboot = reboot };
            lastExit = result.ExitCode;
            if (lastExit == 1641 && file != files[^1])
                return new(id, Outcome.Partial, Detail: "Restart initiated before all payloads were installed.", Reboot: true, ExitCode: lastExit);
        }
        return new(id, Outcome.Succeeded, Reboot: reboot, ExitCode: lastExit);
    }

    private static async Task<ItemResult> InstallFile(string file, UpdateIdentity id, CancellationToken token)
    {
        if (!File.Exists(file)) throw new FileNotFoundException("Downloaded file is missing.", file);
        string? unpack = null;
        try
        {
            if (Path.GetExtension(file).Equals(".zip", StringComparison.OrdinalIgnoreCase))
            {
                unpack = Directory.CreateTempSubdirectory("wumgr-").FullName;
                ZipFile.ExtractToDirectory(file, unpack);
                file = Directory.EnumerateFiles(unpack, "*", SearchOption.AllDirectories)
                    .Order(StringComparer.OrdinalIgnoreCase)
                    .FirstOrDefault(p => Extensions.Contains(Path.GetExtension(p), StringComparer.OrdinalIgnoreCase))
                    ?? throw new InvalidDataException("ZIP contains no supported installer.");
            }
            int exit;
            switch (Path.GetExtension(file).ToLowerInvariant())
            {
                case ".msi": exit = await Run(SystemTool("msiexec.exe"), ["/i",file,"/qn","/norestart"], token); break;
                case ".msu": exit = await Run(SystemTool("wusa.exe"), [file,"/quiet","/norestart"], token); break;
                case ".cab":
                    var info = new StringBuilder();
                    int check = await Run(SystemTool("dism.exe"), ["/Online","/Get-PackageInfo","/PackagePath:" + file,"/English"], token, info);
                    if (check != 0) return new(id, Outcome.Failed, Detail: "DISM Get-PackageInfo failed.", ExitCode: check);
                    if (!info.ToString().Split('\n').Any(line => {
                        var fields = line.Split(':', 2, StringSplitOptions.TrimEntries);
                        return fields.Length == 2 && fields[0].Equals("Applicable", StringComparison.OrdinalIgnoreCase)
                            && fields[1].Equals("Yes", StringComparison.OrdinalIgnoreCase); }))
                        return new(id, Outcome.Skipped, Detail: "CAB is not applicable.");
                    exit = await Run(SystemTool("dism.exe"), ["/Online","/Quiet","/NoRestart","/Add-Package","/PackagePath:" + file], token); break;
                case ".exe":
                    string name = Path.GetFileNameWithoutExtension(file);
                    bool known = new[] { "ndp","OFV","2553065" }.Any(p => name.StartsWith(p,StringComparison.OrdinalIgnoreCase));
                    using (var lease = new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read))
                    {
                        string digest = Convert.ToHexStringLower(SHA256.HashData(lease));
                        try { exit = await InstallerProcess.Run(file,["/q", known ? "/norestart" : "/z"],token); }
                        catch (System.ComponentModel.Win32Exception e)
                        {
                            return new(id,Outcome.Failed,e.HResult,$"CreateProcessW {Path.GetFileName(file)}, pathLength={file.Length}, sha256={digest}: {e.Message}",NativeErrorCode:e.NativeErrorCode);
                        }
                    }
                    break;
                default: return new(id, Outcome.Skipped, Detail: "Unsupported installer format.");
            }
            return ProcessResult(id, exit);
        }
        finally { if (unpack != null) Directory.Delete(unpack, recursive: true); }
    }

    internal static async Task<ItemResult> Uninstall(MsUpdate offer, CancellationToken token, bool nonInteractive)
    {
        if ((offer.Attributes & (int)MsUpdate.UpdateAttr.Uninstallable) == 0 || !offer.KB.StartsWith("KB",StringComparison.OrdinalIgnoreCase)
            || !uint.TryParse(offer.KB.AsSpan(2),NumberStyles.None,CultureInfo.InvariantCulture,out var kb))
            return new(offer.Identity, Outcome.Skipped, Detail: "WUSA requires an uninstallable update with a numeric KB.");
        return ProcessResult(offer.Identity!, await Run(SystemTool("wusa.exe"), UninstallArguments(kb, nonInteractive), token));
    }

    internal static string[] UninstallArguments(uint kb, bool nonInteractive) => nonInteractive
        ? ["/uninstall", "/kb:" + kb, "/quiet", "/norestart"]
        : ["/uninstall", "/kb:" + kb, "/norestart"];

    private static string SystemTool(string name) => Path.Combine(Environment.SystemDirectory, name);
    internal static ItemResult ProcessResult(UpdateIdentity id, int code) =>
        new(id, code is 0 or 3010 or 1641 ? Outcome.Succeeded : Outcome.Failed,
            Reboot: code is 3010 or 1641, ExitCode: code);

    private static async Task<int> Run(string exe, string[] args, CancellationToken token, StringBuilder? stdout = null)
    {
        var start = new ProcessStartInfo(exe)
        {
            UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true, RedirectStandardInput = true
        };
        foreach (var arg in args) start.ArgumentList.Add(arg);
        token.ThrowIfCancellationRequested();
        using var process = Process.Start(start) ?? throw new IOException("Installer did not start.");
        process.StandardInput.Close();
        var drainErrors = process.StandardError.BaseStream.CopyToAsync(Stream.Null);
        if (stdout == null)
            await process.StandardOutput.BaseStream.CopyToAsync(Stream.Null).ConfigureAwait(false);
        else
            stdout.Append(await process.StandardOutput.ReadToEndAsync().ConfigureAwait(false));
        await drainErrors.ConfigureAwait(false);
        // The installer may have committed changes. Finish observing this package before honoring cancellation for the next.
        await process.WaitForExitAsync().ConfigureAwait(false);
        return process.ExitCode;
    }
}
