using System.ComponentModel;
using System.Text.Json;
using WuMgr.Cli;
using WuMgr.Core;
using WuMgr.Core.Management;

namespace WuMgr.UnitTests;
internal static class TerminalContracts
{
    private const string Service = "9482f4b4-e343-43b6-b170-9a65bc822c77";
    private static readonly UpdateIdentity Id = new(Service, Guid.Parse("b0680ba1-e45a-4382-b48b-db9bdd09329a"), 7, "S-1-5-21-10-20-30-1001", "Default");
    private static string Key => OfferKey.Format(Id);

    private static void Check(bool condition)
    {
        if (!condition)
            throw new InvalidDataException("Terminal contract mismatch.");
    }

    private static Request Parse(params string[] args) => Arguments.Parse(args).Request!;
    private static bool Invalid(params string[] args)
    {
        try
        {
            var req = Parse(args);
            return ManagementSession.Check(req)?.ExitCode == 2;
        }
        catch (ArgumentException)
        {
            return true;
        }
    }

    private static (string, Func<Task>) Case(string name, Action test) => (name, () =>
    {
        test();
        return Task.CompletedTask;
    });
    internal static IEnumerable<(string Name, Func<Task> Run)> Cases()
    {
        yield return Case("Dispatch separates terminal, redirected empty invocation and all argument lists", () => Check(Arguments.Route(0, true) == StartupMode.Tui && Arguments.Route(0, false) == StartupMode.TerminalRequired && Arguments.Route(1, true) == StartupMode.Cli && Arguments.Route(3, false) == StartupMode.Cli));
        yield return Case("CLI help and global options preserve JSON verbosity and noninteractive intent", () =>
        {
            Check(Arguments.Parse(["--json", "--help"]).Help);
            var call = Arguments.Parse(["--json", "drivers", "list", "--filter", "Intel Display", "--verbose", "--non-interactive", "--workspace", "a b", "--desc", "--group"]);
            Check(call is { Json: true, Verbose: true, NonInteractive: true, Workspace: "a b", Request: { Section: Section.Drivers, Filter: "Intel Display", Descending: true, Group: true } });
        });
        yield return Case("Redirected, JSON and explicitly noninteractive requests propagate quiet installer intent", () =>
        {
            var json = Arguments.Parse(["uninstall", Key, "--json"]);
            var batch = Arguments.Parse(["uninstall", Key, "--non-interactive"]);
            var normal = Arguments.Parse(["uninstall", Key]);
            Check(!Arguments.CanPrompt(json, true) && !Arguments.CanPrompt(batch, true) && !Arguments.CanPrompt(normal, false));
            Check(Arguments.CanPrompt(normal, true) && json.Request!.NonInteractive && batch.Request!.NonInteractive);
            Check(ManualPackages.UninstallArguments(42, true).SequenceEqual(["/uninstall", "/kb:42", "/quiet", "/norestart"]));
            Check(!ManualPackages.UninstallArguments(42, false).Contains("/quiet"));
        });
        yield return Case("CLI rejects malformed and inapplicable options", () => Check(Invalid("updates", "list", "--source", "wrong") && Invalid("download", Key, "--cached") && Invalid("overview", "--workspace") && Invalid("jobs", "schedule", "hourly") && Invalid("updates", "search", "--local", "--cab") && Invalid("updates", "list", "--sort", "nonsense") && Invalid("unknown")));
        yield return Case("Offer keys round-trip service, CAB digest, revision, scope and SID", () =>
        {
            var cab = Id with
            {
                Service = "cab-" + new string ('a', 64)
            };
            Check(OfferKey.TryRead(Key, out var restored) && restored == Id && OfferKey.TryRead(OfferKey.Format(cab), out var other) && other == cab);
            Check(!OfferKey.TryRead("history/anything", out _) && !OfferKey.TryRead(Key.Replace(Service, "cab-z"), out _) && !OfferKey.TryRead(Key.Replace("S-1-", "other"), out _) && !OfferKey.TryRead(Key.Replace("/7/", "/-1/"), out _));
        });
        yield return Case("Multiple selections deduplicate and reject mixed source, scope or user", () =>
        {
            Check(Parse("install", Key, "--id", Key).Ids.Length == 1);
            foreach (var other in new[]
            {
                Id with
                {
                    Service = Guid.Empty.ToString()
                },
                Id with
                {
                    Scope = "CurrentUserOnly"
                },
                Id with
                {
                    UserSid = "S-1-5-18"
                }
            }

            )
                Check(Invalid("hide", Key, OfferKey.Format(other)));
        });
        yield return Case("Download-only and installation plans retain different phases and explicit EULA", () =>
        {
            var download = ManagementSession.Plan(Parse("download", Key, "--dry-run"));
            var install = ManagementSession.Plan(Parse("install", Key, "--dry-run", "--accept-eula", "--manual"));
            var first = JsonSerializer.SerializeToElement(download.Data, OutputFormat.Json);
            var second = JsonSerializer.SerializeToElement(install.Data, OutputFormat.Json);
            Check(download.ExitCode == 0 && install.ExitCode == 0 && first.GetProperty("steps").GetArrayLength() == 2 && !first.GetProperty("acceptEula").GetBoolean() && second.GetProperty("acceptEula").GetBoolean() && second.GetProperty("steps").GetArrayLength() == 3 && second.GetProperty("ids")[0].GetString() == Key);
        });
        yield return Case("Policy choices, scheduled day/hour and settings are checked before execution", () =>
        {
            var r = Parse("policies", "plan", "au", "scheduled/7/23");
            Check(r.DryRun && ManagementSession.Check(r) == null && Invalid("policies", "apply", "au", "scheduled/8/24") && Invalid("settings", "set", "idle-minutes", "-1") && Invalid("settings", "set", "cab-url", "file:///test"));
        });
        yield return Case("Application inventory is available, export requires DCAT and restoration requires a journal GUID", () => Check(ManagementSession.Check(Parse("apps", "list")) == null && ManagementSession.Check(Parse("export", Key))?.Code == "invalid_arguments" && ManagementSession.Check(Parse("policies", "restore", "store"))?.Code == "invalid_arguments"));
        yield return Case("History identities preserve repeated events and saved rows cannot become live selections", () =>
        {
            var h = new MsUpdate
            {
                Title = "old",
                State = MsUpdate.UpdateState.History,
                UUID = "d2090f44-1445-423f-b574-5fb25bee43e6", HistoryServiceId = "service", HistoryAction = HistoryOperation.Installation,
                ApplicationID = "owner", HistoryRevision = 8,
                ResultCode = 2
            };
            var history = new Inventory([], [h, h]);
            var a = InventoryView.Rows(history, Section.History);
            var b = InventoryView.Rows(history, Section.History);
            Check(a.Count == 2 && a[0].Id != a[1].Id && a.Select(r => r.Id).SequenceEqual(b.Select(r => r.Id)) && a[0].State == "Succeeded");
            Check(a.All(row => row.History == new HistoryEvidence(h.UUID,8,"service",HistoryOperation.Installation,"owner",2,0)));
            var selection = new OfferSelection();
            selection.Add(a[1]);
            Check(selection.Count == 0);
        });
        yield return Case("Driver version provenance uses only one unambiguous offered version from old caches", () =>
        {
            var d = new MsUpdate
            {
                Identity = Id,
                Title = "Vendor - Display - 31.0.101.3251",
                Kind = OfferKind.Driver
            };
            var rows = InventoryView.Rows(new([d, d with { Title = "1.2.3.4 or 2.3.4.5" }], []), Section.Drivers);
            Check(rows[0] is { AvailableVersion: "31.0.101.3251", CurrentVersion: null, VersionSource: "WUA title" } && rows[1].AvailableVersion == null);
        });
        yield return Case("Current driver version requires agreement across all matching device reads", () =>
            Check(DeviceVersions.KnownVersion(["1.2.3.4"]) == "1.2.3.4" &&
                DeviceVersions.KnownVersion(["1.2.3.4", null]) == null &&
                DeviceVersions.KnownVersion(["1.2.3.4", "1.3.0.0"]) == null &&
                DeviceVersions.KnownVersion([]) == null));
        yield return Case("Typed sort, token filters, category grouping and selection survive reordered rows", () =>
        {
            var a = new MsUpdate
            {
                Identity = Id,
                Title = "Driver 2.0.0.0",
                KB = "KB123",
                Kind = OfferKind.Driver,
                Category = "Z",
                Size = 32,
                State = MsUpdate.UpdateState.Hidden
            };
            var b = a with
            {
                Identity = Id with
                {
                    Revision = 8
                },
                Title = "Driver 11.0.0.0",
                Category = "A",
                Size = 8_589_934_592
            };
            var rows = InventoryView.Rows(new([a, b], []), Section.Hidden);
            var chosen = new OfferSelection();
            chosen.Add(rows[0]);
            chosen.Toggle(rows[1]);
            chosen.Add(rows[1]);
            Check(InventoryView.Arrange(rows, "hid KB123", "available", true)[0].Id == rows[1].Id && InventoryView.Arrange(rows, "Driver", "size", false)[0].Id == rows[0].Id && InventoryView.Arrange(rows, "", "size", false, true)[0].Id == rows[1].Id && InventoryView.Arrange(rows, "missing", "title", false).Count == 0);
            chosen.Toggle(rows[0]);
            Check(chosen.Count == 1 && chosen.Ids.Single() == rows[1].Id);
            chosen.Clear();
            Check(chosen.Count == 0);
        });
        yield return Case("Process contract distinguishes partial, busy, cancellation, denial and absent services", () =>
        {
            Check(Reply.From(new(Outcome.Partial, [], Reboot: true))is { ExitCode: 5, RebootRequired: true } && Reply.From(new(Outcome.Busy, [])).ExitCode == 6 && Reply.Error(new OperationCanceledException()).ExitCode == 130 && Reply.From(new(Outcome.Failed, [new(Id, Outcome.Failed, unchecked((int)0x80070005))])).ExitCode == 3 && Reply.Error(new Win32Exception(1060)).ExitCode == 4 && Reply.Error(new Win32Exception(1223)).ExitCode == 130 && Reply.From(new(Outcome.Skipped, [new(Id, Outcome.Skipped, Detail: "EULA acceptance is required.")])).Code == "eula_required");
        });
        yield return Case("Legacy source, CAB and hook aliases map to typed requests", () => Check(Parse("-online", "Windows Update")is { Action: ActionId.Search, Source: "Windows Update" } && Parse("-offline", "download")is { Action: ActionId.Search, Offline: true, RefreshCab: true } && Parse("-onclose")is { Action: ActionId.RunHook, Name: "OnClose" }));
        yield return Case("Confirmation policy covers all mutation families and leaves cached reads unprompted", () =>
        {
            foreach (var op in new[]
            {
                ActionId.Install,
                ActionId.Hide,
                ActionId.SetSetting,
                ActionId.SetPolicy,
                ActionId.Schedule,
                ActionId.RunTool,
                ActionId.EnableService,
                ActionId.Elevate
            }

            )
                Check(ManagementSession.IsChange(new(op)));
            Check(!ManagementSession.IsChange(Parse("history", "list", "--cached")) && ManagementSession.IsChange(Parse("updates", "search", "--refresh-cab")));
        });
    }
}
