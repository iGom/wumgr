using System.Diagnostics;

namespace WuMgr.Core.Management;
internal sealed record UserTool(string Id, string Name, string Command, string Directory, bool Silent, bool? UpdateService = null);
internal static class UserTools
{
    internal static IReadOnlyList<UserTool> Read(Workspace workspace)
    {
        var configured = Workspace.ReadConfig(workspace.Asset("tools.v1.json"),Array.Empty<UserTool>());
        if (configured.Select(t => t.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count() != configured.Length)
            throw new InvalidDataException("Duplicate tool ID.");
        return configured.Select(t => t with { Directory = Path.GetFullPath(t.Directory,workspace.Root) }).ToArray();
    }

    internal static async Task<Reply> Run(UserTool tool, CancellationToken token, bool nonInteractive)
    {
        if (nonInteractive && !tool.Silent)
            return new(2, "interaction_required", "This configured tool requires an interactive session.");
        if (Caller.Administrator)
            return new(3, "user_context_required", "Run user-defined tools and hooks from the standard user session.");
        token.ThrowIfCancellationRequested();
        if (tool.UpdateService is bool enable)
            UpdateService.SetEnabled(enable);
        if (tool.Command.Length == 0)
            return Reply.Ok(tool.Id);
        string command = Environment.ExpandEnvironmentVariables(tool.Command.Trim());
        bool quoted = command.StartsWith('"');
        int end = quoted ? command.IndexOf('"', 1) : command.IndexOf(' ');
        if (quoted && end < 0)
            return Reply.Invalid("Unclosed executable path in tools.v1.json.");
        string exe = quoted ? command[1..end] : end < 0 ? command : command[..end];
        string args = end < 0 ? "" : command[(end + 1)..].TrimStart();
        string local = Path.Combine(tool.Directory, exe);
        var start = new ProcessStartInfo(File.Exists(local) ? local : exe, args)
        {
            WorkingDirectory = tool.Directory,
            UseShellExecute = false,
            CreateNoWindow = tool.Silent,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = true
        };
        if (Path.GetExtension(start.FileName).ToLowerInvariant()is ".cmd" or ".bat")
        {
            // Execute only the owner's configured command under the existing standard token.
            start.Arguments = "/d /s /c \"\"" + start.FileName + "\" " + args + "\"";
            start.FileName = Path.Combine(Environment.SystemDirectory, "cmd.exe");
        }

        using var proc = Process.Start(start) ?? throw new IOException("Could not start the tool.");
        proc.StandardInput.Close();
        var stdout = proc.StandardOutput.ReadToEndAsync();
        var stderr = proc.StandardError.ReadToEndAsync();
        try
        {
            await proc.WaitForExitAsync(token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            if (!proc.HasExited)
                proc.Kill(entireProcessTree: true);
            await proc.WaitForExitAsync().ConfigureAwait(false);
            throw;
        }

        return new(proc.ExitCode == 0 ? 0 : 1, proc.ExitCode == 0 ? "ok" : "tool_failed", tool.Name, new { tool.Id, exitCode = proc.ExitCode, stdout = await stdout, stderr = await stderr });
    }
}
