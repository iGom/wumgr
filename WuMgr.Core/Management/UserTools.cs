using System.Diagnostics;

namespace WuMgr.Core.Management;
internal sealed record UserTool(string Id, string Name, string Command, string Directory, bool Silent, bool? UpdateService = null);
internal static class UserTools
{
    internal static IReadOnlyList<UserTool> Read(Workspace workspace)
    {
        string root = workspace.Asset("Tools");
        var found = new List<UserTool>();
        if (!Directory.Exists(root))
            return found;
        foreach (var dir in Directory.EnumerateDirectories(root).Order(StringComparer.OrdinalIgnoreCase))
        {
            string group = Path.GetFileName(dir), file = Path.Combine(dir, group + ".ini");
            if (!File.Exists(file))
                continue;
            string Get(string section, string key, string fallback = "") => ProfileSettings.Get(file, section, key, fallback);
            string name = Get("Root", "Name", group);
            if (Get("Root", "Exec")is { Length: > 0 } cmd)
                found.Add(new(group, name, cmd, dir, Get("Root", "Silent") == "1"));
            else
            {
                bool explicitCount = int.TryParse(Get("Root", "Entries"), out int count);
                for (int i = 1; i <= (explicitCount ? count : 99); i++)
                {
                    string section = "Entry" + i, title = Get(section, "Name");
                    if (title.Length == 0)
                    {
                        if (!explicitCount)
                            break;
                        continue;
                    }

                    if (Get(section, "Exec")is { Length: > 0 } command)
                        found.Add(new(group + "/" + i, name + " / " + title, command, dir, Get(section, "Silent") == "1"));
                }
            }
        }

        string ini = Path.Combine(root, "Tools.ini");
        if (File.Exists(ini))
            foreach (string name in new[]
            {
                "OnStart",
                "OnClose"
            }

            )
            {
                string cmd = ProfileSettings.Get(ini, name, "Exec");
                bool start = name == "OnStart";
                bool change = ProfileSettings.Get(ini, name, start ? "EnableWuAuServ" : "DisableWuAuServ", "0") == "1";
                if (cmd.Length > 0 || change)
                    found.Add(new("hook/" + name, name, cmd, root, ProfileSettings.Get(ini, name, "Silent", "1") == "1", change ? start : null));
            }

        return found;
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
            return Reply.Invalid("Unclosed executable path in Tools.ini.");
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
