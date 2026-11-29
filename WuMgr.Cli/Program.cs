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
            Console.OutputEncoding = new UTF8Encoding(false);
            bool interactive = !Console.IsInputRedirected && !Console.IsOutputRedirected && Environment.UserInteractive;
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
            Console.Error.WriteLine(JsonSerializer.Serialize(session.Describe(req).Data, OutputFormat.Pretty));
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

        var stream = reply.ExitCode == 0 ? Console.Out : Console.Error;
        if (reply.Data is IReadOnlyList<ViewRow> rows && reply.ExitCode == 0)
        {
            if (Console.IsOutputRedirected)
            {
                stream.WriteLine("ID\tTitle\tState\tSource\tCurrent\tAvailable");
                foreach (var r in rows)
                    stream.WriteLine(string.Join('\t', new[] { r.Id, r.Title, r.State, r.Source, r.CurrentVersion, r.AvailableVersion }.Select(v => Plain(v ?? ""))));
            }
            else
            {
                var table = new Table().Border(TableBorder.Rounded).AddColumn("Title").AddColumn("State").AddColumn("Current").AddColumn("Available").AddColumn("ID");
                foreach (var r in rows)
                    table.AddRow(new[] { r.Title, r.State, r.CurrentVersion ?? "—", r.AvailableVersion ?? "—", r.Id }.Select(v => Markup.Escape(Plain(v))).ToArray());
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
