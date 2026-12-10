using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.Win32;
using Spectre.Console;
using Terminal.Gui.App;
using Terminal.Gui.Drivers;
using WUApiLib;

namespace WuMgr.Tests;

internal static class Program
{
    private sealed record Step(string Call, bool Passed, object? Value, string? HResult, string? Error);

    private sealed class Probe(string journal)
    {
        internal List<Step> Steps { get; } = [];

        private void Trace(object entry) =>
            File.AppendAllText(journal, JsonSerializer.Serialize(entry) + Environment.NewLine);

        private void Record(Step step)
        {
            Steps.Add(step);
            Trace(step);
        }

        internal T Call<T>(string name, Func<T> action, Func<T, object?>? describe = null)
        {
            Trace(new { started = name });
            try
            {
                var value = action();
                Record(new(name, true, describe == null ? null : describe(value), null, null));
                return value;
            }
            catch (Exception ex)
            {
                Record(new(name, false, null, $"0x{ex.HResult:X8}", ex.Message));
                throw;
            }
        }

        internal void Group(Action action)
        {
            int first = Steps.Count;
            try { action(); }
            catch (Exception ex)
            {
                if (!Steps.Skip(first).Any(step => !step.Passed))
                    Record(new("Probe cleanup", false, null, $"0x{ex.HResult:X8}", ex.Message));
            }
        }
    }

    [MTAThread]
    private static int Main(string[] args)
    {
        if (args is ["--owner-stage10-notice", var noticeWorkspace, "--confirmed"] && Path.IsPathFullyQualified(noticeWorkspace) &&
            File.Exists(Path.Combine(AppContext.BaseDirectory,"wumgr.exe")))
        {
            var noticeReport = WuMgr.Core.Management.UserNotice.Submit(noticeWorkspace,1);
            Console.WriteLine(JsonSerializer.Serialize(noticeReport,WuMgr.Core.Management.OutputFormat.Json));
            return noticeReport.Status == "submitted" ? 0 : 1;
        }
        if (args is ["--owner-stage10-host-input", var keyboardDirectory, var keyboardWorkspace, "--keyboard-only"])
            return HostInputProbe.Run(keyboardDirectory, keyboardWorkspace, false);
        if (args is ["--owner-stage10-host-input", var directory, var workspace]) return HostInputProbe.Run(directory, workspace);
        if (args is ["--owner-stage10-installer-paths"]) return InstallerPathProbe.Run();
        if (args.Length > 0 && args[0] == "--owner-stage10-policy-fault") return PolicyFaultProbe.Run(args);
        if (args is ["--stage04", var output]) return BackendValidation.Run(output).GetAwaiter().GetResult();
        if (args.Length != 1)
        {
            Console.Error.WriteLine("Usage: WuMgr.Tests.exe <result.json>");
            return 2;
        }

        var probe = new Probe(args[0] + ".jsonl");
        probe.Group(() => probe.Call("x64 process and operating system", () =>
        {
            if (RuntimeInformation.ProcessArchitecture != Architecture.X64 ||
                RuntimeInformation.OSArchitecture != Architecture.X64 ||
                !OperatingSystem.IsWindowsVersionAtLeast(10, 0, 26100))
                throw new PlatformNotSupportedException("Requires Windows build 26100+ on x64.");
            return RuntimeInformation.ProcessArchitecture.ToString();
        }, value => value));

        probe.Group(() =>
        {
            var app = probe.Call("Terminal.Gui Application.Create", () => Application.Create());
            try
            {
                probe.Call("Terminal.Gui Init (Windows console)", () =>
                {
                    app.Init(DriverRegistry.Names.WINDOWS);
                    if (!app.Initialized || app.Driver == null) throw new InvalidOperationException("No initialized driver.");
                    return app.Driver.GetType().FullName;
                }, value => value);
            }
            finally
            {
                probe.Call("Terminal.Gui Dispose", () => { app.Dispose(); return true; });
            }
        });
        probe.Group(() => probe.Call("Spectre.Console render", () =>
        {
            AnsiConsole.MarkupLine("[green]WuMgr[/] Windows x64");
            return typeof(AnsiConsole).Assembly.GetName().Version?.ToString();
        }, value => value));

        probe.Group(() => CheckWindowsUpdate(probe));
        probe.Group(() =>
        {
            var scheduler = probe.Call("Schedule.Service activation", () => new TaskScheduler.TaskScheduler());
            probe.Call("ITaskService.Connect", () => { scheduler.Connect(); return scheduler.Connected ? true : throw new InvalidOperationException("Disconnected."); },
                connected => connected);
            probe.Call("ITaskService.GetFolder", () =>
            {
                var root = scheduler.GetFolder(@"\").Path;
                return root == @"\" ? root : throw new InvalidDataException("Unexpected scheduler root: " + root);
            }, value => value);
        });

        using var windows = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
        var report = new
        {
            edition = windows?.GetValue("EditionID"), build = Environment.OSVersion.Version.Build,
            ubr = windows?.GetValue("UBR"), os = RuntimeInformation.OSArchitecture.ToString(),
            process = RuntimeInformation.ProcessArchitecture.ToString(), framework = RuntimeInformation.FrameworkDescription,
            apartment = Thread.CurrentThread.GetApartmentState().ToString(),
            terminalGui = typeof(Application).Assembly.GetName().Version?.ToString(),
            steps = probe.Steps, passed = probe.Steps.All(step => step.Passed)
        };
        File.WriteAllText(args[0], JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
        return report.passed ? 0 : 1;
    }

    private static void CheckWindowsUpdate(Probe probe)
    {
        var session = probe.Call("Microsoft.Update.Session activation", () => new UpdateSession());
        var original = probe.Call("CreateUpdateSearcher", () => session.CreateUpdateSearcher());
        var searcher = probe.Call("QI IUpdateSearcher3", () => (IUpdateSearcher3)original);
        probe.Call("IUpdateSearcher3.SearchScope", () => searcher.SearchScope, scope => scope.ToString());
        probe.Call("IUpdateSearcher.Online", () => { searcher.Online = false; return !searcher.Online ? true : throw new InvalidOperationException("Searcher is still online."); }, value => value);

        using var completed = new ManualResetEventSlim();
        var callback = new SearchCompleted(completed);
        const string state = "WuMgr.Stage03";
        var job = probe.Call("BeginSearch (local metadata)", () => searcher.BeginSearch("IsInstalled=0", callback, state));
        try
        {
            probe.Call("ISearchCompletedCallback.Invoke", () =>
            {
                if (!completed.Wait(TimeSpan.FromMinutes(3)))
                {
                    job.RequestAbort();
                    throw new TimeoutException("WUA callback timed out after 3 minutes.");
                }
                return callback.ThreadId;
            }, id => id);
            var result = probe.Call("EndSearch", () => searcher.EndSearch(job));
            probe.Call("ISearchJob.AsyncState (VARIANT)", () => (string)job.AsyncState == state
                ? state : throw new InvalidDataException("AsyncState mismatch."), value => value);
            probe.Call("ISearchResult.ResultCode", () => result.ResultCode == OperationResultCode.orcSucceeded
                ? result.ResultCode.ToString() : throw new InvalidOperationException(result.ResultCode.ToString()), value => value);
            probe.Call("IUpdateCollection.Count", () => result.Updates.Count, count => count);
        }
        finally
        {
            probe.Call("ISearchJob.CleanUp", () => { job.CleanUp(); return true; });
            GC.KeepAlive(callback);
        }
    }
}

[ComVisible(true), ClassInterface(ClassInterfaceType.None)]
public sealed class SearchCompleted(ManualResetEventSlim completed) : ISearchCompletedCallback
{
    public int ThreadId { get; private set; }
    public void Invoke(ISearchJob job, ISearchCompletedCallbackArgs args)
    {
        ThreadId = Environment.CurrentManagedThreadId;
        completed.Set();
    }
}
