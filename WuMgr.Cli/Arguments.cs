using WuMgr.Core;
using WuMgr.Core.Management;
using WuMgr.Core.Applications;
using System.Globalization;

namespace WuMgr.Cli;
internal sealed record Invocation(Request? Request, string? Workspace, bool Json, bool Verbose, bool NonInteractive, bool Help);
internal enum StartupMode
{
    Cli,
    Tui,
    TerminalRequired
}

internal static class Arguments
{
    internal static bool CanPrompt(Invocation call, bool terminal) => terminal && !call.Json && !call.NonInteractive;

    internal static StartupMode Route(int count, bool terminal) => count > 0 ? StartupMode.Cli : terminal ? StartupMode.Tui : StartupMode.TerminalRequired;
    internal static readonly string[] Usage = ["apps urls ID... [--show-urls] | apps download ID... [--force] [--install-root] | apps renew ID... [--show-urls] | apps export ID... --out DIRECTORY | apps install ID... | apps install-status ROOT", "Native download/renew: --no-progress-seconds N --download-timeout-seconds N", "apps verify --file PACKAGE | apps deploy --file PACKAGE [--dependency FILE ...]", "verify/deploy/export: --sha256 HEX --size BYTES --block-map XML. Export/verify: --no-network. Mutations: --yes; WUA licence: --accept-eula.", "apps updates [--market GB --locale en-GB] [--local|--cached] [--no-catalog]", "cbs list | cbs show PACKAGE | cbs remove PACKAGE [--dry-run|--yes]", "context | apps registered [--user SID] | apps users [--user SID] | apps provisioned", "updates|drivers|apps search [--scope machine|current|both] | apps graph [--scope machine|current]", "--expect-user SID checks the executing token", "overview | diagnostics | sources list | sources register/remove GUID", "updates|drivers|installed|hidden|history|apps list | search | show ID", "apps list | apps show ID [--raw] | apps graph [--raw] [selector] | apps search [--local] [--superseded|--no-superseded] [--category GUID ... | --update-id GUID [--revision N] | --pfn PFN | --product-id ID]", "download|install|uninstall|hide|unhide ID [ID ...] [--id ID] [--manual] [--accept-eula]", "policies list | get NAME | plan/apply NAME VALUE | history | restore JOURNAL-GUID", "policies get pfn --pfn FAMILY | policies plan/apply pfn block|allow --pfn FAMILY", "settings get [NAME] | set NAME VALUE", "service status|enable|disable | jobs list | schedule daily|weekly|monthly|logon | clear | check", "tools list | run ID | hook OnStart|OnClose | session elevate", "--json --verbose --dry-run --non-interactive --yes --workspace PATH", "--source NAME_OR_GUID --local --cab --refresh-cab --superseded --cached", "--filter TEXT --sort title|date|size|kb|state|kind|source|current|available|category --desc --group", "No arguments open the TUI. A full offer ID includes source/update/revision/scope/SID."];
    internal static Invocation Parse(string[] args)
    {
        var words = new List<string>();
        var ids = new List<string>();
        var dependencies = new List<string>();
        var categories = new List<Guid>();
        var flags = new HashSet<string>(StringComparer.Ordinal);
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        bool positional = false;
        for (int i = 0; i < args.Length; i++)
        {
            string part = args[i];
            if (positional)
            {
                words.Add(part);
                continue;
            }

            if (part == "--")
            {
                positional = true;
                continue;
            }

            string flag = part.ToLowerInvariant();
            string Take()
            {
                if (i + 1 >= args.Length || args[i + 1].StartsWith("--", StringComparison.Ordinal))
                    throw new ArgumentException("Missing value for " + part);
                return args[++i];
            }

            switch (flag)
            {
                case "-h":
                case "/?":
                case "--help":
                    flags.Add("--help");
                    break;
                case "--dependency":
                    dependencies.Add(Take());
                    break;
                case "--id":
                    ids.Add(Take());
                    break;
                case "--app-category":
                case "--category":
                    categories.Add(ParseGuid(Take()));
                    break;
                case "--out":
                case "--file":
                case "--sha256":
                case "--no-progress-seconds":
                case "--download-timeout-seconds":
                case "--size":
                case "--block-map":
                case "--scope":
                case "--user":
                case "--expect-user":
                case "--pfn":
                case "--product-id":
                case "--update-id":
                case "--revision":
                case "--market":
                case "--locale":
                case "--workspace":
                case "--source":
                case "--filter":
                case "--sort":
                    if (!values.TryAdd(flag, Take()))
                        throw new ArgumentException("Duplicate option " + flag);
                    break;
                case "--install-root":
                case "--force":
                case "--show-urls":
                case "--no-catalog":
                case "--no-network":
                case "--json":
                case "--verbose":
                case "--yes":
                case "--non-interactive":
                case "--dry-run":
                case "--manual":
                case "--accept-eula":
                case "--local":
                case "--cab":
                case "--refresh-cab":
                case "--no-superseded":
                case "--superseded":
                case "--raw":
                case "--cached":
                case "--group":
                case "--desc":
                case "--scheduled":
                    flags.Add(flag);
                    break;
                default:
                    if (part.StartsWith('-'))
                        throw new ArgumentException("Unknown option " + part);
                    words.Add(part);
                    break;
            }
        }

        bool Has(string key) => flags.Contains(key);
        string? Val(string key) => values.GetValueOrDefault(key);
        Invocation Make(Request? request, bool help = false) => new(request, Val("--workspace"), Has("--json"), Has("--verbose"), Has("--non-interactive"), help);
        if (Has("--help") || words.SequenceEqual(["help"]))
            return Make(null, true);
        if (words.Count == 0)
            throw new ArgumentException("A CLI command is required. Try --help.");
        string command = words[0].ToLowerInvariant();
        string sub = words.ElementAtOrDefault(1)?.ToLowerInvariant() ?? "";
        var rest = words.Skip(2).ToArray();
        string? name = null, value = null;
        var area = Section.Overview;
        ActionId action;
        bool plan = false;
        void Arity(int min, int max)
        {
            if (rest.Length < min || rest.Length > max)
                throw new ArgumentException("Wrong number of arguments for " + command + " " + sub + ".");
        }

        ActionId UpdateAction(string verb) => verb switch
        {
            "download" => ActionId.Download,
            "install" => ActionId.Install,
            "uninstall" => ActionId.Uninstall,
            "hide" => ActionId.Hide,
            "unhide" => ActionId.Unhide,
            "export" => ActionId.Export,
            "renew" => ActionId.Renew,
            _ => throw new ArgumentException("Unknown action: " + verb)};
        switch (command)
        {
            case "context":
                if (words.Count != 1) throw new ArgumentException("context takes no arguments.");
                action = ActionId.Context;
                break;
            case "overview":
            case "diagnostics":
                if (words.Count != 1)
                    throw new ArgumentException("Unexpected argument.");
                action = ActionId.List;
                break;
            case "updates":
            case "drivers":
            case "apps":
            case "installed":
            case "hidden":
            case "history":
                area = command switch
                {
                    "updates" => Section.Updates,
                    "drivers" => Section.Drivers,
                    "apps" => Section.Applications,
                    "installed" => Section.Installed,
                    "hidden" => Section.Hidden,
                    _ => Section.History
                };
                action = sub switch
                {
                    "" or "list" => ActionId.List,
                    "updates" when area == Section.Applications => ActionId.AppUpdates,
                    "registered" or "users" or "provisioned" when area == Section.Applications => ActionId.PackageStates,
                    "install-status" when area == Section.Applications => ActionId.InstallStatus,
                    "urls" when area == Section.Applications => ActionId.ResourceUrls,
                    "verify" when area == Section.Applications => ActionId.VerifyPackage,
                    "deploy" when area == Section.Applications => ActionId.DeployPackage,
                    "install" when area == Section.Applications && Val("--file") != null => ActionId.DeployPackage,
                    "graph" when area == Section.Applications => ActionId.AppGraph,
                    "show" => ActionId.Show,
                    "search" => ActionId.Search,
                    _ => UpdateAction(sub)};
                if (action is ActionId.List or ActionId.Search or ActionId.AppGraph or ActionId.PackageStates or ActionId.AppUpdates)
                    Arity(0, 0);
                else
                    ids.AddRange(rest);
                break;
            case "download":
            case "install":
            case "uninstall":
            case "hide":
            case "unhide":
            case "export":
            case "renew":
                action = UpdateAction(command);
                ids.AddRange(words.Skip(1));
                area = Section.Updates;
                break;
            case "cbs":
                action = sub switch { "list"=>ActionId.CbsList, "show"=>ActionId.CbsShow, "remove"=>ActionId.CbsRemove, _=>throw Bad() };
                if (action == ActionId.CbsList) Arity(0,0);
                else { Arity(1,1); name=rest[0]; }
                area=Section.Installed;
                break;
            case "sources":
                action = sub switch
                {
                    "" or "list" => ActionId.Sources,
                    "register" => ActionId.RegisterSource,
                    "remove" => ActionId.RemoveSource,
                    _ => throw Bad()};
                if (action != ActionId.Sources)
                {
                    Arity(1, 1);
                    name = rest[0];
                }
                else
                    Arity(0, 0);
                break;
            case "policies":
                area = Section.Policies;
                action = sub switch
                {
                    "" or "list" => ActionId.List,
                    "get" => ActionId.PolicyRead,
                    "history" => ActionId.PolicyHistory,
                    "apply" or "plan" => ActionId.SetPolicy,
                    "restore" => ActionId.RestorePolicy,
                    _ => throw Bad()};
                plan = sub == "plan";
                if (action == ActionId.SetPolicy)
                {
                    Arity(2, 2);
                    name = rest[0].ToLowerInvariant();
                    value = name == "wsus" ? rest[1] : rest[1].ToLowerInvariant();
                }
                else if (action is ActionId.RestorePolicy or ActionId.PolicyRead)
                {
                    Arity(1, 1);
                    name = rest[0];
                }
                else
                    Arity(0, 0);
                break;
            case "settings":
                area = Section.Settings;
                action = sub switch
                {
                    "" or "get" or "list" => rest.Length == 0 ? ActionId.List : ActionId.Show,
                    "set" => ActionId.SetSetting,
                    _ => throw Bad()};
                if (action == ActionId.SetSetting)
                {
                    Arity(2, 2);
                    name = rest[0].ToLowerInvariant();
                    value = rest[1];
                }
                else if (action == ActionId.Show)
                {
                    Arity(1, 1);
                    ids.Add(rest[0]);
                }

                break;
            case "jobs":
                action = sub switch
                {
                    "" or "list" or "status" => ActionId.Jobs,
                    "check" => ActionId.BackgroundScan,
                    "schedule" => ActionId.Schedule,
                    "clear" => ActionId.CancelSchedule,
                    _ => throw Bad()};
                if (action == ActionId.Schedule)
                {
                    Arity(1, 1);
                    name = rest[0].ToLowerInvariant();
                }
                else
                    Arity(0, 0);
                break;
            case "tools":
                action = sub switch
                {
                    "" or "list" => ActionId.Tools,
                    "run" => ActionId.RunTool,
                    "hook" => ActionId.RunHook,
                    _ => throw Bad()};
                if (action != ActionId.Tools)
                {
                    Arity(1, 1);
                    name = rest[0];
                }
                else
                    Arity(0, 0);
                break;
            case "service":
                action = sub switch
                {
                    "" or "status" => ActionId.ServiceStatus,
                    "enable" => ActionId.EnableService,
                    "disable" => ActionId.DisableService,
                    _ => throw Bad()};
                Arity(0, 0);
                break;
            case "session" when sub == "elevate":
                action = ActionId.Elevate;
                Arity(0, 0);
                break;
            default:
                throw Bad();
        }

        ArgumentException Bad() => new("Unknown command: " + command + " " + sub);
        static Guid ParseGuid(string raw) => Guid.TryParse(raw, out var id) && id != Guid.Empty ? id :
            throw new ArgumentException("Expected a nonempty GUID.");
        int? revision = Val("--revision") is {} revisionText ? int.TryParse(revisionText, NumberStyles.None,
            CultureInfo.InvariantCulture, out int n) ? n : throw new ArgumentException("Expected a nonnegative revision.") : null;
        var selector = new DcatOptions([.. categories], Val("--update-id") is {} u ? ParseGuid(u) : null,
            revision, area == Section.Policies ? null : Val("--pfn"), Val("--product-id"));
        int? Seconds(string name) => Val(name) is {} raw ?
            int.TryParse(raw,NumberStyles.None,CultureInfo.InvariantCulture,out int seconds) && DownloadLimits.Valid(seconds)
                ? seconds : throw new ArgumentException(name + " expects 1..86400 seconds.") : null;
        var req = new Request(action, area)
        {
            Payload = new() { NoProgressSeconds = Seconds("--no-progress-seconds"), DownloadTimeoutSeconds = Seconds("--download-timeout-seconds"), Force = Has("--force"), InstallRoot=Has("--install-root"), ShowUrls = Has("--show-urls"), NoNetwork = Has("--no-network"),
                Directory = Val("--out"), File = Val("--file"), Sha256 = Val("--sha256"), BlockMap = Val("--block-map"),
                Size = Val("--size") is {} size ? long.TryParse(size, NumberStyles.None, CultureInfo.InvariantCulture, out long bytes) ? bytes :
                    throw new ArgumentException("Expected a nonnegative byte length.") : null,
                Dependencies = [.. dependencies] },
            Market = Val("--market"), Locale = Val("--locale"), WithoutCatalog=Has("--no-catalog"),
            Family = area == Section.Policies ? Val("--pfn") : null,
            Apps = selector,
            Ids = [..ids.Distinct()],
            Name = name,
            Value = value,
            Source = Val("--source"),
            Local = Has("--local"),
            Offline = Has("--cab") || Has("--refresh-cab"),
            RefreshCab = Has("--refresh-cab"),
            Superseded = Has("--superseded"), ExcludeSuperseded = Has("--no-superseded"),
            Cached = Has("--cached"),
            Raw = Has("--raw"),
            Manual = Has("--manual"),
            AcceptEula = Has("--accept-eula"),
            NonInteractive = Has("--non-interactive") || Has("--json"),
            Filter = Val("--filter") ?? "",
            Sort = Val("--sort")?.ToLowerInvariant() ?? "title",
            Descending = Has("--desc"),
            Group = Has("--group"),
            DryRun = plan || Has("--dry-run"),
            Confirmed = Has("--yes"),
            TargetUser = Val("--user"),
            ExpectedUser = Val("--expect-user"),
            Audience = Val("--scope") is {} scope ? SearchAudiences.Parse(scope) : null,
            PackageView = sub switch { "users" => PackageView.UserStates, "provisioned" => PackageView.Provisioned, _ => PackageView.Registered },
            Scheduled = Has("--scheduled")
        };
        bool mutation = ManagementSession.IsUpdateAction(action), scan = action is ActionId.Search or ActionId.BackgroundScan or ActionId.AppUpdates;
        if ((req.Ids.Length > 0 && !mutation && action is not (ActionId.Show or ActionId.Export or ActionId.Renew or ActionId.ResourceUrls or ActionId.InstallStatus)) || (req.RefreshCab && !scan) || (req.Manual || req.AcceptEula) && action is not (ActionId.Install or ActionId.Download or ActionId.Renew) || req.Scheduled && action != ActionId.BackgroundScan || (req.Source != null || req.Local || req.Offline || req.Superseded) && !scan && !mutation || req.Cached && action is not (ActionId.List or ActionId.Show or ActionId.AppGraph or ActionId.AppUpdates) || (req.Filter.Length > 0 || Val("--sort") != null || req.Descending || req.Group) && action is not (ActionId.List or ActionId.Search or ActionId.Show or ActionId.PackageStates or ActionId.AppUpdates))
            throw new ArgumentException("An option does not apply to this command.");
        return Make(req);
    }
}
