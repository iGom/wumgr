using System.Globalization;
using System.Text.Json;
using WuMgr.Core.Applications;
using WuMgr.Core.Management;

namespace WuMgr.Tui;

internal sealed partial class ManagerScreen
{
    private void SetAppPage(Request request)
    {
        if (work != null) { Note("Applications", "Wait for the current operation or cancel it with F9."); return; }
        appPage = request;
        pages.Remove(Section.Applications);
        filter.Text = "";
        Load(true);
    }

    private SearchAudience? ChooseScope(bool combined = true)
    {
        string[] choices = combined ? ["Current user", "Machine", "Machine and current user"] : ["Current user", "Machine"];
        return Choose("Search scope", choices) switch { 0 => SearchAudience.CurrentUserOnly, 1 => SearchAudience.MachineOnly,
            2 => SearchAudience.Both, _ => null };
    }

    private void ChoosePackageStates()
    {
        int mode = Choose("PackageManager", ["Registrations for current or specified SID", "Native user states across the device", "Machine provisioning"]);
        if (mode < 0) return;
        string? user = mode == 2 ? "" : Input(mode == 0 ? "User SID · empty for current account" : "User SID · empty for all accounts");
        if (user == null) return;
        SetAppPage(new Request(ActionId.PackageStates, Section.Applications) { TargetUser = user.Length == 0 ? null : user,
            PackageView = mode switch { 0 => PackageView.Registered, 1 => PackageView.UserStates, _ => PackageView.Provisioned } });
    }

    private PayloadOptions? VerificationOptions(PayloadOptions options)
    {
        int mode = Choose("Verification references", ["Use manifest, Windows trust and known revision evidence", "Supply independent measurements"]);
        if (mode < 0) return null;
        if (mode == 0) return options;
        string? sha = Input("Expected SHA-256 · blank if unavailable");
        if (sha == null) return null;
        string? bytes = Input("Expected bytes · blank if unavailable");
        if (bytes == null) return null;
        long? length = null;
        if (bytes.Length != 0)
        {
            if (!long.TryParse(bytes, NumberStyles.None,CultureInfo.InvariantCulture,out long size))
            { Note("Verification","Expected a nonnegative byte length."); return null; }
            length = size;
        }
        int pick=Choose("External block map",["No external reference","Choose XML or ZIP…"]);
        if (pick<0) return null;
        string? map=pick==0 ? "" : Browse("External block map");
        return map == null ? null : options with { Sha256 = sha.Length == 0 ? null : sha, Size = length, BlockMap = map.Length == 0 ? null : map };
    }

    private void CatalogAction(ActionId action, bool force = false,bool installRoot=false,ViewRow? only=null)
    {
        var selection=ActiveSelection;
        string[] ids=only!=null ? [only.Id] : selection.Count>0 ? [..selection.Ids] : Current==null ? [] : [Current.Id];
        var titles=new Dictionary<string,string>(StringComparer.Ordinal);
        if (appPage.Action==ActionId.AppUpdates) {
            var rows=pages.GetValueOrDefault(Section.Applications)?.ToDictionary(row=>row.Id,StringComparer.Ordinal);
            foreach(var id in ids) {
                var row=rows?.GetValueOrDefault(id);
                if (row?.AppUpdate?.TargetFor(installRoot ? ActionId.Install : action,id) is not {} target) {
                    Note("Application updates","The current observations do not identify a unique target for this action. Refresh the list or inspect the raw graph.");
                    return;
                }
                titles[target]=row.Title;
            }
            ids=[..titles.Keys];
        } else {
            foreach(var id in ids) titles[id]=only?.Title ?? (selection.Contains(id) ? selection.Title(id) : Current?.Title ?? id);
        }
        if (ids.Length==0) { Note("Applications","Select an application offer first."); return; }
        var options = new PayloadOptions { Force=force,InstallRoot=installRoot };
        if (action == ActionId.Export)
        {
            if (Browse("Archive directory",true) is not { Length: >0 } directory) return;
            if (VerificationOptions(options with { Directory = directory, NoNetwork = true }) is not {} export) return;
            options = export;
        }
        if (action is ActionId.Renew or ActionId.ResourceUrls)
        {
            int mode = Choose("CDN resources", ["Show resource IDs and expiry", "Also reveal signed URLs for this request"]);
            if (mode < 0) return;
            options = options with { ShowUrls = mode == 1 };
        }
        int license=action is ActionId.Download or ActionId.Renew or ActionId.Install ?
            Choose("Required WUA licence terms", ["Continue without accepting new terms", "Accept terms for these revisions"]) : 0;
        if (license<0) return;
        bool eula=license==1;
        Apply(new(action,Section.Applications) { Ids = ids, SelectedTitles = titles, Payload = options, AcceptEula = eula });
    }

    private void LocalPackage(ActionId action)
    {
        if (Browse("Original APPX/MSIX package or bundle") is not { Length: >0 } file) return;
        var dependencies = new List<string>();
        if (action == ActionId.DeployPackage)
            while (true)
            {
                int mode=Choose("Dependencies",["Finish selection","Add a dependency…"]);
                if (mode<0) return;
                if (mode==0) break;
                string? path=Browse("Select dependency package");
                if (path==null) return;
                dependencies.Add(path);
            }
        if (VerificationOptions(new() { File = file, Dependencies = [..dependencies] }) is not {} options) return;
        Apply(new(action,Section.Applications) { Payload = options });
    }

    private void ChooseCatalogSearch()
    {
        if (work != null) { Note("Applications", "Wait for the current operation or cancel it with F9."); return; }
        if (ChooseScope() is not {} scope) return;
        int mode = Choose("DCAT · " + scope, ["Local WUA metadata", "Online WUA search"]);
        if (mode < 0) return;
        int kind = Choose("Find application offers", ["All offers", "Application category GUIDs", "Update ID and optional revision", "Package family name", "Store Product ID"]);
        if (kind < 0) return;
        var options = DcatOptions.All;
        switch (kind)
        {
            case 1:
                var categories = Input("Category GUIDs · separate multiple values with commas");
                if (categories == null) return;
                var ids = new List<Guid>();
                foreach (var value in categories.Split(',', StringSplitOptions.TrimEntries))
                {
                    if (!Guid.TryParse(value, out var id) || id == Guid.Empty) { Note("Applications", "Expected a category GUID."); return; }
                    ids.Add(id);
                }
                options = options with { Categories = [.. ids] };
                break;
            case 2:
                var text = Input("Update GUID");
                if (text == null) return;
                if (!Guid.TryParse(text, out var update) || update == Guid.Empty) { Note("Applications", "Expected an update GUID."); return; }
                var r = Input("Revision · leave empty for any revision");
                if (r == null) return;
                int? revision = null;
                if (r.Length != 0)
                {
                    if (!int.TryParse(r, NumberStyles.None, CultureInfo.InvariantCulture, out int n)) { Note("Applications", "Expected a nonnegative revision."); return; }
                    revision = n;
                }
                options = options with { UpdateId = update, Revision = revision };
                break;
            case 3:
                if (Input("Package family name") is not {} family) return;
                options = options with { Pfn = family };
                break;
            case 4:
                if (Input("Store Product ID", "9MWPM2CQNLHN") is not {} product) return;
                options = options with { ProductId = product };
                break;
        }
        int include = Choose("Superseded offers",["Default for this selector","Include potentially superseded","Exclude potentially superseded"]);
        if (include < 0) return;
        var request = new Request(ActionId.Search, Section.Applications) { Audience = scope, Apps = options, Local = mode == 0, Superseded = include == 1, ExcludeSuperseded = include == 2 };
        if (ManagementSession.Check(request) is {} invalid) { Note("Applications", invalid.Message); return; }
        SetAppPage(request);
    }

    private void BrowseCatalog(bool raw = false)
    {
        if (ChooseScope(false) is not {} scope) return;
        Run(new Request(ActionId.AppGraph, Section.Applications) { Raw = raw, Audience = scope }, result =>
        {
            if (result.Data is not CatalogReport graph) { Note("DCAT", result.Message); return; }
            if (graph.Roots.Length == 0) { Note("DCAT", "No roots in this observation. " + result.Message); return; }
            var byId = graph.Nodes.ToDictionary(n => n.Id);
            var edges = graph.Edges.ToLookup(e => e.Parent);
            string Label(string key) => byId[key].Role + " · " + byId[key].Metadata.Title + " · " + byId[key].Revision.UpdateId;
            var roots = graph.Roots.Where(byId.ContainsKey).ToArray();
            int selectedRoot = Choose((raw ? "All WUA roots · " : "Selected graph · ") + graph.Plan.Criteria, roots.Select(Label).ToArray());
            if (selectedRoot < 0) return;
            var path = new Stack<string>();
            path.Push(roots[selectedRoot]);
            while (path.TryPeek(out var current))
            {
                var links = edges[current].Where(e => byId.ContainsKey(e.Child)).ToArray();
                int choice = Choose(Label(current), ["Node details", appSelection.Contains(current) ? "Unselect this revision" : "Select this revision for operations", .. links.Select(e => e.Relation + " · " + Label(e.Child))]);
                if (choice < 0) { path.Pop(); continue; }
                if (choice == 0)
                {
                    Note(byId[current].Metadata.Title, JsonSerializer.Serialize(new { node = byId[current], incoming = graph.Edges.Where(e => e.Child == current), outgoing = edges[current] }, OutputFormat.Pretty));
                    continue;
                }
                if (choice == 1)
                {
                    appSelection.Toggle(new ViewRow(current,byId[current].Metadata.Title,"Offer") { AppDetail = byId[current] });
                    Render();
                    continue;
                }
                string child = links[choice - 2].Child;
                if (path.Contains(child)) { Note("DCAT", "This edge returns to a node already on this path."); continue; }
                path.Push(child);
            }
        }, operation: false);
    }
}
