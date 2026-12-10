using System.Collections.ObjectModel;
using System.Text.Json;
using Terminal.Gui.App;
using Terminal.Gui.Configuration;
using System.Text;
using Terminal.Gui.Drivers;
using Terminal.Gui.Drawing;
using Terminal.Gui.Input;
using Terminal.Gui.ViewBase;
using Terminal.Gui.Views;
using WuMgr.Core;
using WuMgr.Core.Management;
using WuMgr.Core.Applications;

namespace WuMgr.Tui;
public static class TerminalUi
{
    public static int Run(string? initiatingSid = null,string? workspace = null,bool openJobs = false)
        => Run(initiatingSid, workspace, openJobs, null);

    internal static int RunOwnerInputTrace(string workspace, Action<string, string> record)
        => Run(null, workspace, false, record);

    private static int Run(string? initiatingSid, string? workspace, bool openJobs, Action<string, string>? record)
    {
        using var app = Application.Create();
        bool vt = TerminalInputHost.WindowsTerminal;
        app.Init(vt ? DriverRegistry.Names.ANSI : DriverRegistry.Names.WINDOWS);
        if (app.Driver is {} driver && (driver.IsLegacyConsole || !vt))
            driver.Force16Colors = true;
        if (!vt)
        {
            GlyphSettings.Current = GlyphSettings.Current with {
                LeftBracket=new Rune('['),RightBracket=new Rune(']'),LeftDefaultIndicator=new Rune('>'),RightDefaultIndicator=new Rune('<')
            };
            ButtonSettings.Current = ButtonSettings.Current with { DefaultShadow=ShadowStyles.None };
            DialogSettings.Current = DialogSettings.Current with { DefaultShadow=ShadowStyles.None };
        }
        using var window = new Window
        {
            Title = "WuMgr"
        };
        var palette = new Scheme
        {
            Normal = new(ColorName16.White, ColorName16.Black),
            Focus = new(ColorName16.Black, ColorName16.BrightCyan),
            HotNormal = new(ColorName16.BrightCyan, ColorName16.Black),
            HotFocus = new(ColorName16.Black, ColorName16.White),
            Active = new(ColorName16.Black, ColorName16.White),
            HotActive = new(ColorName16.Black, ColorName16.BrightCyan),
            Highlight = new(ColorName16.Black, ColorName16.BrightCyan),
            Editable = new(ColorName16.White, ColorName16.Blue),
            ReadOnly = new(ColorName16.Gray, ColorName16.Black),
            Disabled = new(ColorName16.Gray, ColorName16.Black)
        };
        window.SetScheme(palette);
        var backend = new ManagementSession(workspace ?? (initiatingSid == null ? null : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WuMgr")), initiatingSid);
        window.Title = $"WuMgr · {backend.Context.Role} · {backend.Context.ActorSid}" + (backend.Context.DifferentAccount ? $" · initiated by {initiatingSid}" : "");
        try
        {
            using var trace = record == null ? null : new OwnerSortTrace(app, record);
            using var screen = new ManagerScreen(app, window, backend,openJobs,trace);
            app.Run(window);
        }
        finally
        {
            backend.DisposeAsync().AsTask().GetAwaiter().GetResult();
        }

        return 0;
    }
}

internal sealed partial class ManagerScreen : IDisposable
{
    private static readonly (Section Id, string Name)[] Sections = [(Section.Overview, "Overview"), (Section.Updates, "Windows Updates"), (Section.Drivers, "Drivers"), (Section.Applications, "Applications"), (Section.Installed, "Installed"), (Section.Hidden, "Hidden"), (Section.History, "History"), (Section.Policies, "Policies"), (Section.Settings, "Settings")];
    private readonly OwnerSortTrace? inputTrace;
    private readonly IApplication app;
    private readonly Window window;
    private readonly ManagementSession backend;
    private readonly ListView navigation = new();
    private readonly TextField filter = new();
    private readonly GroupTable table = new()
    {
        FullRowSelect = true
    };
    private readonly Label heading = new(), status = new(), searchLabel = new(), badge = new();
    private readonly ProgressBar total = new(), item = new();
    private readonly Dictionary<Section, IReadOnlyList<ViewRow>> pages = [];
    private readonly OfferSelection selected = new();
    private readonly OfferSelection appSelection = new();
    private readonly OfferSelection appUpdateSelection = new();
    private readonly Dictionary<Section,OfferSelection> displaySelections = [];
    private OfferSelection ActiveSelection
    {
        get
        {
            if (HasRows) return selected;
            if (section == Section.Applications && appPage.Action == ActionId.AppUpdates) return appUpdateSelection;
            if (section == Section.Applications && appPage.Action != ActionId.PackageStates) return appSelection;
            if (!displaySelections.TryGetValue(section,out var view)) displaySelections[section] = view = new(displayOnly:true);
            return view;
        }
    }
    private ViewRow[] DisplayedRecords() => lines.Select(line => line.Record).OfType<ViewRow>().ToArray();
    private SearchAudience? updateScope;
    private Request appPage = new(ActionId.List, Section.Applications);
    private readonly HashSet<string> rulesApplied = [];
    private IReadOnlyList<ViewRow> visible = [];
    private IReadOnlyList<TableLine> lines = [];
    private string[] columns = [];
    private readonly Dictionary<Section,string?> groupFields = [];
    private readonly Dictionary<Section,string> activeIds = [];
    private bool updatingTable;
    private readonly TableRangeGesture rangeGesture = new();
    private Section section = Section.Overview;
    private string sort = "title", source = "", lastMessage = "";
    private bool descending, narrow, medium, queued, grouped;
    private readonly bool historyActivation;
    private volatile bool closing;
    private CancellationTokenSource? cancel;
    private Task<Reply>? work;
    private Reply? lastResult;
    private bool HasRows => section is Section.Updates or Section.Drivers or Section.Installed or Section.Hidden;
    private ViewRow? Current => table.Value?.SelectedCell.Y is int y && y >= 0 && y < lines.Count ? lines[y].Record : null;

    private static string Safe(string s) => new(s.Select(c => char.IsControl(c) ? ' ' : c).ToArray());
    internal ManagerScreen(IApplication app, Window window, ManagementSession backend,bool openJobs,OwnerSortTrace? inputTrace)
    {
        this.inputTrace = inputTrace;
        this.app = app;
        this.window = window;
        this.backend = backend;
        historyActivation = openJobs;
        grouped = backend.Workspace.Get("group") == "1";
        foreach (View view in new View[] { navigation, filter, table, heading, status, searchLabel, badge, total, item })
            view.SetScheme(window.GetScheme());
        navigation.Title = "Sections";
        navigation.X = 0;
        navigation.Y = 0;
        navigation.Width = 19;
        navigation.Height = Dim.Fill(2);
        navigation.SetSource(new ObservableCollection<string>(Sections.Select(s => SectionName(s.Id, s.Name))));
        navigation.ValueChanged += (_, _) =>
        {
            if (navigation.SelectedItem is int i && i >= 0 && i < Sections.Length)
                Navigate(Sections[i].Id);
        };
        heading.Y = 0;
        heading.Height = 1;
        heading.Width = Dim.Fill();
        searchLabel.Y = 1;
        searchLabel.Text = "Filter";
        filter.Y = 1;
        filter.Height = 1;
        filter.Width = Dim.Fill();
        filter.TextChanged += (_, _) => Render();
        table.Y = 3;
        table.Width = Dim.Fill();
        table.Height = Dim.Fill(4);
        table.Style.RowColorGetter = args =>
        {
            if (args.RowIndex < 0 || args.RowIndex >= lines.Count)
                return null;
            string? value = lines[args.RowIndex].Record?.Rule?.Split(", ").FirstOrDefault(x => x.StartsWith("Color=", StringComparison.Ordinal))?[6..];
            if (string.IsNullOrEmpty(value))
                return null;
            if (value.Length == 4 && value[0] == '#')
                value = $"#{value[1]}{value[1]}{value[2]}{value[2]}{value[3]}{value[3]}";
            if (!Color.TryParse(value, null, out var color))
                return null;
            var scheme = table.GetScheme();
            return scheme with
            {
                Normal = scheme.Normal with
                {
                    Background = color
                }
            };
        };
        table.ValueChanged += (_,change) =>
        {
            if (updatingTable || change.NewValue?.SelectedCell.Y is not int y || y < 0 || y >= lines.Count) return;
            if (lines[y].Record is {} active) { activeIds[section] = active.Id; return; }
            int step = y < (change.OldValue?.SelectedCell.Y ?? -1) ? -1 : 1;
            int nearest = y+step;
            if (nearest < 0 || nearest >= lines.Count) nearest = y-step;
            if (nearest >= 0 && nearest < lines.Count && lines[nearest].Record != null)
                table.SetSelection(1,nearest,false);
        };
        table.Input = mouse =>
        {
            if (mouse.Position is not {} pos) return;
            var flags = mouse.Flags;
            inputTrace?.MouseAt("table-mouse",mouse);
            var cell = table.ScreenToCell(pos,out int? header);
            var row = cell is {} hit && hit.Y >= 0 && hit.Y < lines.Count ? lines[hit.Y].Record : null;
            bool shift = flags.HasFlag(MouseFlags.Shift), ctrl = flags.HasFlag(MouseFlags.Ctrl);
            if (flags.HasFlag(MouseFlags.RightButtonClicked) && row!=null && cell is {} contextCell)
            {
                table.SetSelection(1,contextCell.Y,false);
                table.SetFocus();
                mouse.Handled=true;
                RowActions(row);
                return;
            }
            if (flags.HasFlag(MouseFlags.LeftButtonPressed) && !flags.HasFlag(MouseFlags.PositionReport))
            {
                rangeGesture.Press(row?.Id,shift,ctrl);
                if (rangeGesture.Tracking) { table.SetFocus(); mouse.Handled = true; }
                return;
            }
            if (flags.HasFlag(MouseFlags.LeftButtonReleased) && rangeGesture.Tracking)
            {
                bool commit = rangeGesture.Release(row?.Id,out bool additive);
                if (commit && row != null && cell is {} target) SelectMouseRange(row,target.Y,additive);
                mouse.Handled = true;
                return;
            }
            if (!flags.HasFlag(MouseFlags.LeftButtonClicked) && !flags.HasFlag(MouseFlags.LeftButtonDoubleClicked)
                && !flags.HasFlag(MouseFlags.LeftButtonTripleClicked)) return;
            if (rangeGesture.ConsumeClick(row?.Id)) { mouse.Handled = true; return; }
            if (flags.HasFlag(MouseFlags.LeftButtonDoubleClicked) && row!=null && cell is {} detailCell)
            {
                table.SetSelection(1,detailCell.Y,false);
                table.SetFocus();
                mouse.Handled=true;
                if (section==Section.Policies) EditPolicy(row);
                else if (section==Section.Settings) EditSetting(row);
                else RowDetails(row);
                return;
            }
            if (!flags.HasFlag(MouseFlags.LeftButtonClicked)) return;
            if (header is > 0 && header <= columns.Length)
            {
                SetSort(columns[header.Value-1]);
                mouse.Handled = true;
            }
            else if (cell is {} clicked)
            {
                if (row == null) { mouse.Handled = true; return; }
                if (shift) { SelectMouseRange(row,clicked.Y,ctrl); mouse.Handled = true; }
                else if (ctrl || clicked.X==0)
                {
                    ActiveSelection.Toggle(row);
                    table.SetFocus();
                    table.SetSelection(1,clicked.Y,false);
                    Render();
                    mouse.Handled = true;
                }
                else { ActiveSelection.AnchorAt(row); table.SetSelection(1,clicked.Y,false); table.SetFocus(); mouse.Handled=true; }
            }
        };
        table.VerticalScrollBar.VisibilityMode=ScrollBarVisibilityMode.Auto;
        table.HorizontalScrollBar.VisibilityMode=ScrollBarVisibilityMode.Auto;
        navigation.VerticalScrollBar.VisibilityMode=ScrollBarVisibilityMode.Auto;
        table.Style.ShowVerticalCellLines = false;
        table.Style.ShowVerticalHeaderLines = false;
        table.Style.ShowHorizontalHeaderOverline = false;
        table.Style.AlwaysShowHeaders = true;
        status.X = 0;
        status.Y = Pos.AnchorEnd(3);
        status.Width = Dim.Fill();
        status.Height = 1;
        total.X = 0;
        total.Y = Pos.AnchorEnd(2);
        total.Width = Dim.Percent(66);
        total.Height = 1;
        item.X = Pos.Right(total) + 1;
        item.Y = Pos.AnchorEnd(2);
        item.Width = Dim.Fill();
        item.Height = 1;
        total.Visible = item.Visible = false;
        badge.X = 0;
        badge.Y = Pos.AnchorEnd(2);
        badge.Width = Dim.Fill();
        window.Add(navigation, heading, searchLabel, filter, table, status, total, item, badge);
        BuildCommands();
        window.ViewportChanged += (_, _) => Resize();
        app.Keyboard.KeyDown += OnKey;
        Resize();
        navigation.SelectedItem = 0;
        app.AddTimeout(TimeSpan.Zero, () =>
        {
            table.SetFocus();
            if (openJobs) Run(new(ActionId.Jobs),r => Note("Scheduled job history",JsonSerializer.Serialize(r.Data,OutputFormat.Pretty)),false);
            else Open();
            return false;
        });
    }

    private string SectionName(Section area,string fallback) =>
        backend.Workspace.Text("section."+area.ToString().ToLowerInvariant(),fallback);

    private void Open()
    {
        if (!historyActivation && backend.Workspace.Get("hooks") == "1")
        {
            var configured = backend.ExecuteAsync(new(ActionId.Tools)).GetAwaiter().GetResult();
            if (configured.Data is IReadOnlyList<ViewRow> tools && tools.Any(t => t.Id == "hook/OnStart"))
            {
                Run(new(ActionId.RunHook) { Name = "OnStart", Confirmed = true }, _ => Load());
                return;
            }
        }

        Load();
    }

    private void Resize()
    {
        narrow = window.Viewport.Width < 88;
        medium = window.Viewport.Width < 116;
        navigation.Visible = !narrow;
        int left = narrow ? 0 : 20;
        heading.X = searchLabel.X = table.X = left;
        filter.X = left + 7;
        Render();
    }

    private void Navigate(Section next)
    {
        if (next == section)
            return;
        if (Current is {} active) activeIds[section] = active.Id;
        rangeGesture.Press(null,false,false);
        lines = [];
        section = next;
        filter.Text = "";
        sort = next == Section.History ? "date" : "title";
        descending = next == Section.History;
        lastMessage = "";
        Render();
        Load();
    }

    private void Load(bool refresh = false)
    {
        if (closing)
            return;
        if (work != null)
        {
            queued = true;
            return;
        }

        var desired = section;
        var req = new Request(refresh && HasRows ? ActionId.Search : ActionId.List, section)
        {
            Audience = refresh && HasRows ? updateScope : null,
            Source = HasRows && source.Length > 0 ? source : null
        };
        if (desired == Section.Applications)
        {
            if (!refresh && pages.ContainsKey(desired)) { Render(); return; }
            req = appPage;
        }
        Run(req, reply =>
        {
            pages[desired] = reply.Data is IReadOnlyList<ViewRow> rows ? rows : [];
            foreach (var row in pages[desired])
                if (row.Update?.Identity != null && rulesApplied.Add(row.Id) && row.Rule?.Split(", ").Any(r => r is "Select" or "Remove") == true)
                    selected.Add(row);
            if (refresh && desired != Section.Applications && reply.ExitCode is 0 or 5)
                foreach (var key in new[]
                {
                    Section.Updates,
                    Section.Drivers,
                    Section.Installed,
                    Section.Hidden
                }.Where(s => s != desired))
                    pages.Remove(key);
            if (desired == section)
            {
                lastMessage = reply.Message;
                Render();
            }
        }, operation: refresh);
    }

    private void CheckApplications()=>SetAppPage(new(ActionId.AppUpdates,Section.Applications));

    private void Render()
    {
        SizeCommands();
        var rows = pages.GetValueOrDefault(section) ?? [];
        visible = InventoryView.Arrange(rows,filter.Text ?? "",sort,descending);
        var group = groupFields.TryGetValue(section,out var field) ? field : grouped ? TableLayout.Groups(section).FirstOrDefault() : null;
        lines = TableLayout.Lines(visible,group);
        string[] keysForView=section==Section.Applications && appPage.Action==ActionId.AppUpdates ?
            ["title","native state","confidence","current","available","state","role","source","context"] : TableLayout.Columns(section);
        columns = keysForView.Take(narrow ? 3 : medium ? 6 : keysForView.Length).ToArray();
        updatingTable = true;
        table.Table = new Grid(lines,ActiveSelection,columns,sort,descending);
        table.Style.GetOrCreateColumnStyle(0).MaxWidth = 3;
        table.Style.GetOrCreateColumnStyle(1).MaxWidth = Math.Max(15,window.Viewport.Width/(narrow ? 2 : 3));
        int index = lines.ToList().FindIndex(line => line.Record != null && line.Record.Id == activeIds.GetValueOrDefault(section));
        if (index < 0) index = lines.ToList().FindIndex(line => line.Record != null);
        if (index >= 0) table.SetSelection(1,index,false);
        updatingTable = false;
        string headingName=section==Section.Applications ? appPage.Action switch {
            ActionId.List=>"Registered applications", ActionId.PackageStates=>"Package states",
            ActionId.AppUpdates=>"Application update observations",_=>"DCAT offers"
        } : SectionName(section, Sections.First(s => s.Id == section).Name);
        heading.Text = $"{headingName}   {visible.Count}/{rows.Count}   {sort} {(descending ? "↓" : "↑")}  {group}";
        if (work == null)
            status.Text = lastMessage.Length == 0 ? "Ready" : Safe(lastMessage);
        string provider = section == Section.Applications ? (appPage.Action is ActionId.List or ActionId.PackageStates ? "PackageManager" : "DCAT · " + (appPage.Audience ?? SearchAudience.CurrentUserOnly))
            : source.Length == 0 ? backend.Workspace.Get("source") : source;
        badge.Text = $"{ActiveSelection.Count} selected   Source: {provider}   Space selects · Right-click actions · Enter technical details";
    }

    private void SelectMouseRange(ViewRow row,int index,bool additive)
    {
        inputTrace?.Record("table-range",additive ? "add" : "replace");
        ActiveSelection.Range(DisplayedRecords(),Current?.Id,row,additive);
        table.SetSelection(1,index,false);
        Render();
    }

    private void ChooseSortColumn()
    {
        var fields = TableLayout.Columns(section);
        inputTrace?.Record("sort-chooser", "opened");
        int index = Choose("Sort by column", fields);
        inputTrace?.Record("sort-chooser", index < 0 ? "canceled" : "selected");
        if (index >= 0) SetSort(fields[index]);
    }

    private void SetSort(string field)
    {
        descending = field == sort ? !descending : field == "date";
        sort = field;
        lastMessage = $"Sorted by {field} {(descending ? "descending" : "ascending")}";
        Render();
    }

    private void Toggle()
    {
        if (Current is not {} row || !ActiveSelection.Eligible(row))
            return;
        ActiveSelection.Toggle(row);
        Render();
    }

    private void OnKey(object? sender, Key key)
    {
        inputTrace?.KeyAt(closing ? "manager-closing" : app.TopRunnable != window ? "manager-modal" :
            table.HasFocus ? "manager-table" : "manager-main", key);
        if (closing || app.TopRunnable != window)
            return;
        if (key == Key.F1)
            Note("Keyboard", "Tab / Shift+Tab: move focus\nF2: sections    Ctrl+F: filter    F3: reverse current sort    Ctrl+F3: choose column    click a header: sort    Ctrl+G: choose grouping\nShift+click / Shift+Up/Down: range    Ctrl+Shift+click: add range    Ctrl+click / Space: toggle    Ctrl+A: select visible    Ctrl+D: clear selection\nEnter: full package or policy details    Ctrl+C: copy record ID\nF4: choose source or application query    F5: refresh this section    F6: operations\nF7: copy filtered or selected records (TSV/JSON)    F8: last result and log    F9: cancel    F10: quit");
        else if (key == Key.F2)
        {
            inputTrace?.Record("sections-opened","F2");
            int i = Choose("Sections", Sections.Select(s => SectionName(s.Id, s.Name)).ToArray());
            if (i >= 0)
            {
                navigation.SelectedItem = i;
                Navigate(Sections[i].Id);
                table.SetFocus();
            }
        }
        else if (key == Key.F3)
        {
            key.Handled = true;
            SetSort(sort);
            inputTrace?.Record("f3-rendered", $"{sort}/{(descending ? "descending" : "ascending")}");
            return;
        }
        else if (key == Key.F3.WithCtrl)
            ChooseSortColumn();
        else if (key == Key.G.WithCtrl)
        {
            string[] groups = ["Off",..TableLayout.Groups(section)];
            int i = Choose("Group records",groups);
            if (i >= 0) { groupFields[section] = i == 0 ? null : groups[i]; Render(); }
        }
        else if (table.HasFocus && (key == Key.CursorUp || key == Key.CursorDown || key == Key.CursorUp.WithShift ||
            key == Key.CursorDown.WithShift) && table.Value?.SelectedCell.Y is int y)
        {
            bool shift = key == Key.CursorDown.WithShift || key == Key.CursorUp.WithShift;
            int delta = key == Key.CursorDown || key == Key.CursorDown.WithShift ? 1 : -1;
            int next = y+delta;
            while (next >= 0 && next < lines.Count && lines[next].Record == null) next += delta;
            if (next >= 0 && next < lines.Count && lines[next].Record is {} target)
            {
                if (shift) ActiveSelection.Range(DisplayedRecords(),Current?.Id,target,false);
                else ActiveSelection.AnchorAt(target);
                table.SetSelection(1,next,false);
                if (shift) Render();
            }
        }
        else if (key == Key.F4 && section == Section.Applications)
            ChooseCatalogSearch();
        else if (key == Key.F4)
            PickSource();
        else if (key == Key.F5)
            Load(true);
        else if (key == Key.F6)
            Actions();
        else if (key == Key.F7) CopyTable();
        else if (key == Key.F8)
            Note("Last operation", (lastResult == null ? "No operation yet" : JsonSerializer.Serialize(lastResult, OutputFormat.Pretty)) + "\n\n" + string.Join('\n', AppLog.GetLog().TakeLast(30)));
        else if (key == Key.F9)
        {
            cancel?.Cancel();
            if (work != null)
                status.Text = "Canceling… " + status.Text;
        }
        else if (key == Key.F10 || key == Key.Q.WithCtrl)
            Quit();
        else if (key == Key.F.WithCtrl)
            filter.SetFocus();
        else if (key == Key.Enter && filter.HasFocus)
            table.SetFocus();
        else if (key == Key.Space && table.HasFocus)
            Toggle();
        else if (key == Key.A.WithCtrl && table.HasFocus)
        {
            foreach (var r in visible.Where(ActiveSelection.Eligible))
                ActiveSelection.Add(r);
            Render();
        }
        else if (key == Key.D.WithCtrl && table.HasFocus)
        {
            ActiveSelection.Clear();
            Render();
        }
        else if (key == Key.C.WithCtrl && table.HasFocus && Current != null)
            Copy(Current.Id);
        else if (key == Key.Enter && table.HasFocus && section == Section.Applications && Current is {} app)
        {
            if (app.AppUpdate!=null) Note(app.Title,JsonSerializer.Serialize(app.AppUpdate,OutputFormat.Pretty));
            else if (appPage.Action == ActionId.PackageStates) Note(app.Title, JsonSerializer.Serialize(new { row = app, identity = app.AppDetail }, OutputFormat.Pretty));
            else Run(new Request(ActionId.Show, section) { Ids = [app.Id] }, result =>
                Note(app.Title, JsonSerializer.Serialize(result, OutputFormat.Pretty)), operation: false);
        }
        else if (key == Key.Enter && table.HasFocus && Current is { } row)
            Note(row.Title, JsonSerializer.Serialize(new { row, details = row.Update }, OutputFormat.Pretty));
        else
            return;
        key.Handled = true;
    }

    private void CopyTable()
    {
        int scope = Choose("Copy records",["Filtered table (all rows)","Selected records in this section"]);
        if (scope < 0) return;
        int format = Choose("Clipboard format",["TSV with headers","JSON"]);
        if (format < 0) return;
        var rows = DisplayedRecords();
        if (scope == 1)
        {
            var group = groupFields.TryGetValue(section,out var g) ? g : grouped ? TableLayout.Groups(section).FirstOrDefault() : null;
            rows = TableLayout.Lines(TableLayout.Sort((pages.GetValueOrDefault(section) ?? []).Where(row=>ActiveSelection.Contains(row.Id)),sort,descending),group)
                .Select(line=>line.Record).OfType<ViewRow>().ToArray();
        }
        Copy(TableLayout.Export(section,rows,format==1));
    }

    private void Copy(string value)
    {
        try
        {
            lastMessage = app.Clipboard?.TrySetClipboardData(value) == true ? "Copied" : "Clipboard unavailable";
            Render();
        }
        catch (Exception e)
        {
            Note("Clipboard", e.Message);
        }
    }

    private void PickSource()
    {
        Run(new(ActionId.Sources), r =>
        {
            if (r.Data is not IReadOnlyList<ViewRow> rows)
            {
                Note("Sources", r.Message);
                return;
            }

            int i = Choose("Update source", ["Configured default", ..rows.Select(x => x.Title + " · " + x.Id)]);
            if (i >= 0)
            {
                source = i == 0 ? "" : rows[i - 1].Id;
                Render();
            }
        }, operation: false);
    }

    private void Quit()
    {
        if (work != null && !Confirm("Quit WuMgr", "Cancel the current operation and exit after cleanup?"))
            return;
        cancel?.Cancel();
        app.RequestStop(window);
    }

    private int Choose(string title, IReadOnlyList<string> options,int initial=0,bool searchable=false)
    {
        if (options.Count == 0)
        {
            Note(title, "No entries.");
            return -1;
        }

        using var d = new Dialog
        {
            Title = title,
            Width = Dim.Percent(85),
            Height = Dim.Percent(75),
            Buttons = [new Button
            {
                Title = "Cancel"
            }, new Button
            {
                Title = "Select",
                IsDefault = true
            }

            ]
        };
        var list = new ListView
        {
            Width = Dim.Fill(),
            Height = Dim.Fill(1)
        };
        int[] indexes=Enumerable.Range(0,options.Count).ToArray();
        list.SetSource(new ObservableCollection<string>(options));
        list.SelectedItem = Math.Clamp(initial,0,options.Count-1);
        list.VerticalScrollBar.VisibilityMode=ScrollBarVisibilityMode.Auto;
        if (searchable) {
            var search=new TextField { X=0,Y=0,Width=Dim.Fill(),Height=1,Title="Filter" };
            search.SetScheme(filter.GetScheme());
            list.Y=1;
            search.TextChanged+=(_,_)=>{
                indexes=Enumerable.Range(0,options.Count).Where(i=>options[i].Contains(search.Text??"",StringComparison.OrdinalIgnoreCase)).ToArray();
                list.SetSource(new ObservableCollection<string>(indexes.Select(i=>options[i])));
                if (indexes.Length>0) list.SelectedItem=0;
            };
            d.Add(search);
        }
        bool entered = false;
        list.KeyDown += (_, k) =>
        {
            if (k == Key.Enter)
            {
                entered = true;
                k.Handled = true;
                app.RequestStop(d);
            }
        };
        list.Accepting+=(_,e)=>{ e.Handled=true; entered=true; app.RequestStop(d); };
        d.Add(list);
        list.SetFocus();
        app.Run(d);
        return (entered || d.Result==1) && list.SelectedItem is int i && i>=0 && i<indexes.Length ? indexes[i] : -1;
    }

    private string? Input(string title, string initial = "")
    {
        using var d = new Dialog
        {
            Title = title,
            Width = Dim.Percent(86),
            Height = 9,
            Buttons = [new Button
            {
                Title = "Cancel"
            }, new Button
            {
                Title = "OK",
                IsDefault = true
            }

            ]
        };
        var input = new TextField
        {
            Text = initial,
            X = 0, Y = 0, Width = Dim.Fill(), Height = 1, CanFocus = true
        };
        input.SetScheme(window.GetScheme() with
        {
            Normal = new(ColorName16.White, ColorName16.Blue),
            Editable = new(ColorName16.White, ColorName16.Blue),
            Focus = new(ColorName16.Black, ColorName16.BrightCyan),
            Active = new(ColorName16.Black, ColorName16.BrightCyan)
        });
        d.Add(input);
        d.Initialized += (_, _) => input.SetFocus();
        input.SetFocus();
        app.Run(d);
        return d.Result == 1 ? input.Text : null;
    }

    private int ReadDocument(string title, string text, params string[] buttons)
    {
        using var d = new Dialog
        {
            Title = Safe(title),
            Width = Dim.Percent(94),
            Height = Dim.Percent(88)
        };
        d.Buttons = buttons.Select((label,index)=>new Button { Title=label,IsDefault=index==0 }).ToArray();
        // Keep read-only, keyboard-scrollable details inside the existing Terminal.Gui dependency.
#pragma warning disable CS0618
        var body = new TextView
        {
            ReadOnly = true,
            WordWrap = true,
            Text = text,
            Width = Dim.Fill(),
            Height = Dim.Fill(1)
        };
#pragma warning restore CS0618
        d.Add(body);
        body.SetFocus();
        app.Run(d);
        return d.Result ?? -1;
    }

    private void Note(string title, string text) => ReadDocument(title,text,"Close");
    private bool Confirm(string title, string text) => ReadDocument(title,text,"Cancel","Apply")==1;
    private void Run(Request req, Action<Reply> done, bool operation = true)
    {
        if (work != null)
        {
            lastMessage = "An operation is already running.";
            return;
        }

        var owner = new CancellationTokenSource();
        cancel = owner;
        total.Visible = item.Visible = true;
        badge.Visible = false;
        total.Fraction = item.Fraction = 0;
        status.Text = req.Action + "…";
        var progress = new Reporter(p =>
        {
            if (!closing)
                app.Invoke(() =>
                {
                    if (cancel != owner || closing)
                        return;
                    status.Text = $"{p.Index}/{p.Count}  {(owner.IsCancellationRequested ? "Canceling" : p.Phase)}  {p.UpdateId}{(p.Revision is int revision ? $".r{revision}" : "")}  {Safe(p.Title)}";
                    if (p.Percent >= 0)
                        total.Fraction = Math.Clamp(p.Percent / 100f, 0, 1);
                    else
                        total.Pulse();
                    if (p.ItemPercent >= 0)
                        item.Fraction = Math.Clamp(p.ItemPercent / 100f, 0, 1);
                    else
                        item.Pulse();
                });
        });
        work = Task.Run(() => backend.ExecuteAsync(req, progress, owner.Token));
        var current = work;
        app.AddTimeout(TimeSpan.FromMilliseconds(180), () =>
        {
            if (closing || work != current)
                return false;
            if (!current.IsCompleted && req.Action is ActionId.Search or ActionId.List or ActionId.BackgroundScan)
                total.Pulse();
            return !current.IsCompleted;
        });
        _ = current.ContinueWith(t =>
        {
            if (closing)
                return;
            app.Invoke(() =>
            {
                if (closing)
                    return;
                work = null;
                cancel = null;
                owner.Dispose();
                total.Visible = item.Visible = false;
                badge.Visible = true;
                var reply = t.IsCompletedSuccessfully ? t.Result : Reply.Error(t.Exception?.GetBaseException() ?? new OperationCanceledException());
                if (operation)
                    lastResult = reply;
                lastMessage = reply.Message;
                status.Text = Safe(lastMessage);
                done(reply);
                if (queued && work == null)
                {
                    queued = false;
                    Load();
                }
            });
        }, System.Threading.Tasks.TaskScheduler.Default);
    }

    private sealed class Reporter(Action<UpdateProgress> write) : IProgress<UpdateProgress>
    {
        public void Report(UpdateProgress progress) => write(progress);
    }

    private void Apply(Request request)
    {
        var r = backend.Effective(request);
        var plan = backend.Describe(r);
        if (plan.ExitCode != 0)
        {
            Note("Unavailable", plan.Message);
            return;
        }

        if (ManagementSession.IsChange(r))
        {
            string names = string.Join('\n', r.Ids.Select(id => r.SelectedTitles?.GetValueOrDefault(id) ?? ActiveSelection.Title(id)));
            if (!Confirm("Confirm " + r.Action, names + "\n" + JsonSerializer.Serialize(plan.Data, OutputFormat.Pretty)))
                return;
        }

        Run(r with { Confirmed = true }, reply =>
        {
            if (r.Action==ActionId.CbsRemove) ServicingReceipt(reply);
            else Note(r.Action.ToString(), JsonSerializer.Serialize(reply, OutputFormat.Pretty));
            if (reply.ExitCode is 0 or 5)
            {
                pages.Clear();
                Load();
            }
        });
    }

    private void FamilyPolicy(string? selected)
    {
        if (selected==null) {
            Run(new(ActionId.List,Section.Applications),reply=>{
                if (reply.Data is not IReadOnlyList<ViewRow> rows) { Note("Registered families",reply.Message); return; }
                string[] families=rows.Select(x=>x.Family).OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase).Order().ToArray();
                int choice=Choose("Package family",[..families,"Enter another PFN…"],0,true);
                if (choice<0) return;
                var picked=choice==families.Length ? Input("Package family name") : families[choice];
                if (!string.IsNullOrWhiteSpace(picked)) FamilyPolicy(picked);
            },false);
            return;
        }
        var family=selected;
        int i = Choose("Device CSP · " + family, ["Read configured state", "Block automatic updates", "Allow automatic updates"]);
        if (i >= 0) Apply(new(i == 0 ? ActionId.PolicyRead : ActionId.SetPolicy,Section.Policies) { Name = "pfn", Family = family, Value = i == 0 ? null : i == 1 ? "block" : "allow" });
    }

    private void Actions()
    {
        if (work != null)
        {
            Note("Operation in progress", "F9 cancels the operation. Navigation and filtering remain available.");
            return;
        }

        var options = new List<(string Name, Action Run)>();
        void Add(string name, Action action) => options.Add((name, action));
        Add("Choose sort column (Ctrl+F3)",ChooseSortColumn);
        Add("Copy table or selected records (F7)",CopyTable);
        void Selected(ActionId op, bool manual = false)
        {
            string[] ids = selected.Count > 0 ? [..selected.Ids] : Current?.Update?.Identity != null ? [Current.Id] : [];
            bool eula = op is ActionId.Download or ActionId.Install && !manual && MessageBox.Query(app, "EULA", "Allow WUA to accept required license terms for this selection?", "No", "Yes") == 1;
            Apply(new(op, section) { Ids = ids, Manual = manual, AcceptEula = eula });
        }

        if (section is Section.Installed or Section.Updates)
            Add("CBS servicing packages / removal",()=>CbsBrowser());
        if (HasRows)
        {
            foreach (var op in new[]
            {
                ActionId.Download,
                ActionId.Install,
                ActionId.Hide,
                ActionId.Unhide
            }

            )
                Add(op.ToString(), () => Selected(op));
            Add("Force WUA download", () => {
                string[] ids = selected.Count > 0 ? [..selected.Ids] : Current == null ? [] : [Current.Id];
                Apply(new(ActionId.Download, section) { Ids = ids, Payload = new() { Force = true },
                    AcceptEula = MessageBox.Query(app,"EULA","Allow WUA to accept required terms?", "No","Yes") == 1 });
            });
            Add("Manual download", () => Selected(ActionId.Download, true));
            Add("Manual install", () => Selected(ActionId.Install, true));
            Add("Copy package URLs", () =>
            {
                if (Current?.Update is { } offer)
                    Copy(string.Join(Environment.NewLine, offer.Downloads));
            });
            Add("Choose WUA search scope", () => { if (ChooseScope() is {} scope) { updateScope = scope; lastMessage = $"Next WUA scan: {scope}"; Render(); } });
            Add("Scan local WUA metadata", () => Apply(new(ActionId.Search, section) { Local = true, Audience = updateScope, Source = source.Length > 0 ? source : null }));
            Add("Scan existing offline CAB", () => Apply(new(ActionId.Search, section) { Offline = true, Audience = updateScope }));
            Add("Refresh CAB and scan", () => Apply(new(ActionId.Search, section) { Offline = true, RefreshCab = true, Audience = updateScope }));
        }

        if (section == Section.Applications)
        {
            Add("Registered AppX/MSIX packages", () => SetAppPage(new(ActionId.List, section)));
            Add("Package states and user SIDs", ChoosePackageStates);
            Add("Search DCAT by scope", ChooseCatalogSearch);
            Add("Browse selected DCAT graph", () => BrowseCatalog());
            Add("Browse all WUA roots (raw graph)", () => BrowseCatalog(true));
            Add("Saved package inventory", () => SetAppPage(new Request(ActionId.List, section) { Cached = true }));
            Add("Download selected content", () => CatalogAction(ActionId.Download));
            Add("Force download selected content", () => CatalogAction(ActionId.Download, true));
            Add("Read installation status for an exact root", () => {
                if (Input("Current-user installation root ID",Current?.AppUpdate?.InstallOfferId ?? "") is { Length: >0 } root)
                    Apply(new(ActionId.InstallStatus,section){Ids=[root]});
            });
            Add("Read current CDN resources", () => CatalogAction(ActionId.ResourceUrls));
            Add("Renew CDN resources", () => CatalogAction(ActionId.Renew));
            Add("Export original packages from cache", () => CatalogAction(ActionId.Export));
            Add("Hide selected WUA revisions", () => CatalogAction(ActionId.Hide));
            Add("Unhide selected WUA revisions", () => CatalogAction(ActionId.Unhide));
            Add("Check for application updates",()=>SetAppPage(new(ActionId.AppUpdates,Section.Applications)));
            Add("Last application update observations",()=>SetAppPage(new(ActionId.AppUpdates,Section.Applications) { Cached=true }));
            Add("Family auto-update policy", () => FamilyPolicy(Current?.Family));
            Add("Prepare selected installation roots",()=>CatalogAction(ActionId.Download,installRoot:true));
            Add("Install selected cached WUA offers", () => CatalogAction(ActionId.Install));
            Add("Verify a local package", () => LocalPackage(ActionId.VerifyPackage));
            Add("Deploy a verified local package", () => LocalPackage(ActionId.DeployPackage));
            Add("Selected application records", () => Note("Selection",
                string.Join(Environment.NewLine, ActiveSelection.Ids.Select(id => ActiveSelection.Title(id) + "  " + id))));
        }
        Add("Executing token and initiating SID", () => Note("Session context", JsonSerializer.Serialize(backend.Context, OutputFormat.Pretty)));
        if (section == Section.Policies)
        {
            Add("Read configured and effective policy", () =>
            {
                if (Current?.Id == "pfn") FamilyPolicy(null);
                else if (Current is {} row) Apply(new(ActionId.PolicyRead,section) { Name = row.Id });
            });
            Add("Edit selected policy", () =>
            {
                if (Current is {} row) EditPolicy(row);
            });
            Add("Device auto-update policy for a PFN", () => FamilyPolicy(null));
            Add("Policy change history", () => Apply(new(ActionId.PolicyHistory,section)));
            Add("Restore a recorded change", () => Run(new(ActionId.PolicyHistory,section), reply =>
            {
                if (reply.Data is not IReadOnlyList<PolicyChange> history || history.Count == 0) { Note("Policy history",reply.ExitCode == 0 ? "No recorded changes." : reply.Message); return; }
                int i = Choose("Restore a recorded change",history.Select(h => $"{h.Created:u}  {h.Policy}  {h.Family}  {h.Status}  {h.Id}").ToArray());
                if (i >= 0) Apply(new(ActionId.RestorePolicy,section) { Name = history[i].Id.ToString("D") });
            },false));
        }
        if (section == Section.Settings)
        {
            Add("Edit selected setting", () =>
            {
                if (Current is {} row) EditSetting(row);
            });

        }

        Add("Choose update source", PickSource);
        Add("Register WUA source", () =>
        {
            if (Input("Service GUID")is { Length: > 0 } v)
                Apply(new(ActionId.RegisterSource) { Name = v });
        });
        Add("Remove WUA source", () =>
        {
            SourceChoice("Remove a registered service",source,row=>Apply(new(ActionId.RemoveSource) { Name=row.Id }));
        });
        Add("Windows Update service", () =>
        {
            int i = Choose("wuauserv", ["Status", "Enable", "Disable"]);
            if (i >= 0)
                Apply(new(new[] { ActionId.ServiceStatus, ActionId.EnableService, ActionId.DisableService }[i]));
        });
        Add("Background jobs", () => Apply(new(ActionId.Jobs)));
        Add("Run background check once", () => Apply(new(ActionId.BackgroundScan)));
        Add("Schedule checks", () =>
        {
            string[] f = ["daily", "weekly", "monthly", "logon", "off"];
            int i = Choose("Schedule for current user", f);
            if (i >= 0)
                Apply(i == 4 ? new(ActionId.CancelSchedule) : new Request(ActionId.Schedule) { Name = f[i] });
        });
        Add("Tools and hooks", () => Run(new(ActionId.Tools), r =>
        {
            if (r.Data is not IReadOnlyList<ViewRow> tools)
            {
                Note("Tools", r.Message);
                return;
            }

            int i = Choose("Configured tools", tools.Select(t => t.Title).ToArray());
            if (i >= 0)
                Apply(new(ActionId.RunTool) { Name = tools[i].Id });
        }, operation: false));
        Add("Open administrator session", () => Apply(new(ActionId.Elevate)));
        int choice = Choose("Operations", options.Select(x => x.Name).ToArray());
        if (choice >= 0)
            options[choice].Run();
    }

    public void Dispose()
    {
        closing = true;
        app.Keyboard.KeyDown -= OnKey;
        cancel?.Cancel();
        try
        {
            work?.GetAwaiter().GetResult();
        }
        finally
        {
            cancel?.Dispose();
        }

        if (!historyActivation && backend.Workspace.Get("hooks") == "1")
        {
            var tools = backend.ExecuteAsync(new(ActionId.Tools)).GetAwaiter().GetResult();
            if (tools.Data is IReadOnlyList<ViewRow> list && list.Any(t => t.Id == "hook/OnClose"))
            {
                var reply = backend.ExecuteAsync(new Request(ActionId.RunHook) { Name = "OnClose", Confirmed = true }).GetAwaiter().GetResult();
                if (reply.ExitCode != 0)
                    Console.Error.WriteLine(reply.Message);
            }
        }
    }

    private sealed class GroupTable : TableView
    {
        internal Action<Mouse>? Input { get; set; }
        protected override bool OnMouseEvent(Mouse mouse)
        {
            Input?.Invoke(mouse);
            return mouse.Handled || base.OnMouseEvent(mouse);
        }
        protected override bool OnDrawingContent(DrawContext? context)
        {
            bool result = base.OnDrawingContent(context);
            if (Table is not Grid grid || Viewport.Width < 2) return result;
            for (int y=0; y<Viewport.Height; y++)
            {
                if (ScreenToCell(1,y) is not {} cell || cell.Y < 0 || cell.Y >= grid.Rows ||
                    grid.Lines[cell.Y] is not { Record: null } line) continue;
                string title = Safe($"─ {line.Group} ({line.Count}) ");
                Move(0,y);
                SetAttribute(GetScheme().HotNormal);
                AddStr(title.Length >= Viewport.Width ? title[..Viewport.Width] : title.PadRight(Viewport.Width,'─'));
            }
            return result;
        }
    }

    private sealed class Grid(IReadOnlyList<TableLine> lines,OfferSelection selected,string[] fields,string sort,bool descending) : ITableSource
    {
        internal IReadOnlyList<TableLine> Lines => lines;
        public string[] ColumnNames { get; } = ["✓",..fields.Select(f => char.ToUpperInvariant(f[0])+f[1..]+
            (f == sort ? descending ? " ↓" : " ↑" : ""))];
        public int Columns => ColumnNames.Length;
        public int Rows => lines.Count;
        public object this[int row,int col]
        {
            get
            {
                if (lines[row].Record is not {} record) return "";
                if (col == 0) return selected.Contains(record.Id) ? "●" : " ";
                string field = fields[col-1];
                string text = TableLayout.Value(record,field) ?? "—";
                if (field == "state" && record.Downloaded != false) text += record.Downloaded == true ? " · downloaded" : " · download unknown";
                return Safe(text);
            }
        }
    }
}
