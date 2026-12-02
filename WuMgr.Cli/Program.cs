using System.Text;
using System.Text.Json;
using Spectre.Console;
using WuMgr.Core;
using WuMgr.Core.Management;
using WuMgr.Tui;

namespace WuMgr.Cli;
internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        bool json = args.Any(s => s.Equals("--json", StringComparison.OrdinalIgnoreCase));
        try
        {
            if (string.Equals(Path.GetFileName(Environment.ProcessPath),"wumgr-jobs.exe",StringComparison.OrdinalIgnoreCase))
                return ScheduledEntry.Run(args).GetAwaiter().GetResult();
            if (args.FirstOrDefault() == "--notification-open")
                return args is [_,var uri] && ScheduledEntry.ActivationWorkspace(uri) is {} workspace
                    ? TerminalUi.Run(workspace:workspace,openJobs:true) : 2;
            Console.OutputEncoding = new UTF8Encoding(false);
            bool interactive = !Console.IsInputRedirected && !Console.IsOutputRedirected && Environment.UserInteractive;
            if (args.Length == 2 && args[0] is ("--elevated-from" or "--elevated-tui"))
            {
                if (!SessionIdentity.ValidSid(args[1])) return Write(Reply.Invalid("Invalid initiating SID."), json);
                if (!interactive) return Write(Reply.Invalid("A separate elevated session requires a terminal."), json);
                if (args[0] == "--elevated-from" && ElevatedTerminal.TryOpen(args[1])) return 0;
                return TerminalUi.Run(args[1]);
            }
            var mode = Arguments.Route(args.Length, interactive);
            if (mode == StartupMode.Tui)
                return TerminalUi.Run();
            if (mode == StartupMode.TerminalRequired)
                return Write(new(2, "terminal_required", "WuMgr TUI requires an interactive terminal. Use wumgr --help or wumgr overview --json."), false);
            var invocation = Arguments.Parse(args);
            if (invocation.Help)
                return Write(Reply.Ok(Arguments.Usage, "WuMgr commands"), invocation.Json);
            return Run(invocation, interactive).GetAwaiter().GetResult();
        }
        catch (Exception e)
        {
            return Write(Reply.Error(e), json);
        }
    }

    private static async Task<int> Run(Invocation invocation, bool interactive)
    {
        await using var session = new ManagementSession(invocation.Workspace);
        bool canPrompt = Arguments.CanPrompt(invocation, interactive);
        var req = session.Effective(invocation.Request! with { NonInteractive = !canPrompt });
        if (ManagementSession.Check(req)is { } invalid)
            return Write(invalid, invocation.Json);
        if (req.Action == ActionId.Elevate && !req.DryRun && !canPrompt)
            return Write(new(3, "interactive_elevation_required", "Request elevation from an interactive terminal."), invocation.Json);
        if (!req.DryRun && ManagementSession.IsChange(req) && !req.Confirmed && canPrompt)
        {
            var plan = session.Describe(req);
            if (plan.ExitCode != 0) return Write(plan,invocation.Json);
            Console.Error.WriteLine(JsonSerializer.Serialize(plan.Data, OutputFormat.Pretty));
            Console.Error.Write("Apply this operation? [y/N] ");
            if (!string.Equals(Console.ReadLine(), "y", StringComparison.OrdinalIgnoreCase))
                return Write(new(130, "canceled", "Canceled."), invocation.Json);
            req = req with
            {
                Confirmed = true
            };
        }

        using var cancel = new CancellationTokenSource();
        void Cancel(object? s, ConsoleCancelEventArgs e)
        {
            e.Cancel = true;
            cancel.Cancel();
        }

        void Log(object? s, AppLog.LogEventArgs e)
        {
            if (invocation.Verbose)
                Console.Error.WriteLine(Plain(e.line));
        }

        Console.CancelKeyPress += Cancel;
        AppLog.Logger += Log;
        try
        {
            var progress = new ProgressSink(p =>
            {
                if (invocation.Verbose || interactive && !invocation.NonInteractive)
                    Console.Error.WriteLine($"{p.Percent, 3}%  {p.Index}/{p.Count}  {Plain(p.Title)}");
            });
            return Write(await session.ExecuteAsync(req, progress, cancel.Token).ConfigureAwait(false), invocation.Json);
        }
        finally
        {
            Console.CancelKeyPress -= Cancel;
            AppLog.Logger -= Log;
        }
    }

    private sealed class ProgressSink(Action<UpdateProgress> callback) : IProgress<UpdateProgress>
    {
        public void Report(UpdateProgress p) => callback(p);
    }

    private static string Plain(string value) => new(value.Select(c => char.IsControl(c) ? ' ' : c).ToArray());
    private static int Write(Reply reply, bool json)
    {
        if (json)
        {
            Console.Out.WriteLine(JsonSerializer.Serialize(reply, OutputFormat.Json));
            return reply.ExitCode;
        }

        if (reply.Applications is {} observation)
            foreach (var issue in observation.Issues)
                Console.Error.WriteLine(Plain($"{issue.Component} {issue.Update?.UpdateId}: {issue.Message}"));
        if (reply.Searches is {} legs)
            foreach (var leg in legs) Console.Error.WriteLine(Plain($"{leg.Scope} · {leg.Subject} · {leg.Code} · {leg.Count} {leg.Message}"));
        var stream = reply.ExitCode == 0 ? Console.Out : Console.Error;
        if (reply.Data is IReadOnlyList<ViewRow> rows && (reply.ExitCode == 0 || (reply.Applications != null || reply.Searches != null) && reply.ExitCode == 5))
        {
            if (Console.IsOutputRedirected)
            {
                string[] header = ["ID", "Title", "State", "Source", "Current", "Available", "Subject", "Scope"];
                if (reply.Applications != null) header = [.. header, "Kind", "Role", "PFN", "ProductId"];
                Console.Out.WriteLine(string.Join('\t', header));
                foreach (var r in rows)
                {
                    string?[] cells = [r.Id, r.Title, r.State, r.Source, r.CurrentVersion, r.AvailableVersion, r.Context, r.Scope];
                    if (reply.Applications != null) cells = [.. cells, r.Kind, r.Role, r.Family, r.ProductId];
                    Console.Out.WriteLine(string.Join('\t', cells.Select(v => Plain(v ?? ""))));
                }
            }
            else
            {
                var table = new Table().Border(TableBorder.Rounded).AddColumn("Title").AddColumn("State").AddColumn("Current").AddColumn("Available");
                if (reply.Applications != null) table.AddColumn("Kind / role");
                table.AddColumn("ID");
                foreach (var r in rows)
                {
                    string[] cells = [r.Title, r.State, r.CurrentVersion ?? "—", r.AvailableVersion ?? "—"];
                    if (reply.Applications != null) cells = [.. cells, r.Role ?? r.Kind ?? "—"];
                    table.AddRow(cells.Append(r.Id).Select(v => Markup.Escape(Plain(v))).ToArray());
                }
                AnsiConsole.Write(table);
            }
        }
        else if (reply.Data is string[] lines)
        {
            stream.WriteLine(Plain(reply.Message));
            foreach (var line in lines)
                stream.WriteLine(line);
        }
        else
        {
            stream.WriteLine(Plain(reply.Message));
            if (reply.Data != null)
                stream.WriteLine(JsonSerializer.Serialize(reply.Data, OutputFormat.Pretty));
        }

        return reply.ExitCode;
    }
}
