using System.Globalization;
using Terminal.Gui.Input;
using Terminal.Gui.Views;
using Terminal.Gui.ViewBase;
using WuMgr.Core.Management;
using WuMgr.Core.Applications;

namespace WuMgr.Tui;

internal sealed partial class ManagerScreen
{
    private readonly Label commandBar = new() { Y=2, Height=1, Width=Dim.Fill() };
    private readonly List<(int Start,int End,Action Invoke)> commandHits = [];
    private (string Caption, Action Invoke) PrimaryCommand() => section switch
    {
        Section.Applications => ("Check for updates", CheckApplications),
        Section.Installed => ("CBS packages", () => CbsBrowser()),
        Section.Updates or Section.Drivers => ("Scan for updates", () => Load(true)),
        Section.Policies => ("Policy history", () => Apply(new(ActionId.PolicyHistory,section))),
        Section.Settings => ("Edit setting", () => { if (Current is {} row) EditSetting(row); }),
        Section.Overview => ("Background jobs", () => Apply(new(ActionId.Jobs))),
        Section.History => ("Refresh history", () => Load(true)),
        _ => ("Refresh hidden", () => Load(true))
    };

    private void BuildCommands()
    {
        commandBar.SetScheme(window.GetScheme() with { Normal=window.GetScheme().HotNormal });
        commandBar.MouseEvent += (_,mouse) =>
        {
            if (!mouse.Flags.HasFlag(MouseFlags.LeftButtonClicked) || mouse.Position is not {} position) return;
            foreach (var hit in commandHits.ToArray())
                if (position.X >= hit.Start && position.X < hit.End) { mouse.Handled=true; hit.Invoke(); return; }
        };
        window.Add(commandBar);
    }

    private void SizeCommands()
    {
        int left = narrow ? 0 : 20;
        commandBar.X = left;
        int width = Math.Max(0,window.Viewport.Width-left);
        var text = new System.Text.StringBuilder();
        commandHits.Clear();
        foreach (var (caption,run) in new (string,Action)[] { ("Menu", CommandMenu), PrimaryCommand(), ("F6 Actions",Actions),
            ("F5 Refresh",()=>Load(true)), ("F8 Result",()=>OnKey(null,Key.F8)), ("F1 Help",()=>OnKey(null,Key.F1)) })
        {
            var label = "["+caption+"]";
            if (text.Length+label.Length>width && text.Length!=0) continue;
            commandHits.Add((text.Length,text.Length+label.Length,run));
            text.Append(label).Append(' ');
        }
        commandBar.Text = text.ToString();
    }
    private void TableCommand(Key key) { table.SetFocus(); OnKey(null,key); }
    private void CommandMenu()
    {
        var entries=new List<(string Caption,Action Run)> {
            ("Sections",()=>OnKey(null,Key.F2)),("Operations",Actions),("Search / filter",()=>filter.SetFocus()),
            ("Choose sort column",ChooseSortColumn),("Reverse sort",()=>SetSort(sort)),("Group rows",()=>OnKey(null,Key.G.WithCtrl)),
            ("Refresh",()=>Load(true)),("Details",()=>{ if (Current is {} row) RowDetails(row); }),("Select all visible",()=>TableCommand(Key.A.WithCtrl)),
            ("Clear selection",()=>TableCommand(Key.D.WithCtrl)),("Copy",CopyTable),("Source / catalog query",()=>OnKey(null,Key.F4)),
            ("Last result / log",()=>OnKey(null,Key.F8)),("Cancel operation",()=>OnKey(null,Key.F9)),("Keyboard help",()=>OnKey(null,Key.F1)),("Quit",Quit)
        };
        entries.Insert(0,PrimaryCommand());
        int i=Choose(SectionName(section,section.ToString())+" commands",entries.Select(e=>e.Caption).ToArray());
        if (i>=0) entries[i].Run();
    }
    private string? Browse(string title,bool directory=false)
    {
        using var dialog=new OpenDialog { Title=title,OpenMode=directory?OpenMode.Directory:OpenMode.File,MustExist=true };
        app.Run(dialog);
        return dialog.Canceled ? null : dialog.Path;
    }
    private void SourceChoice(string title,string? current,Action<ViewRow> chosen)
    {
        Run(new(ActionId.Sources),reply=>{
            if (reply.Data is not IReadOnlyList<ViewRow> rows) { Note(title,reply.Message);return; }
            int initial=rows.ToList().FindIndex(s=>s.Id==current || s.Title==current);
            int i=Choose(title,rows.Select(x=>x.Title+" · "+x.Id).ToArray(),initial,true);
            if (i>=0) chosen(rows[i]);
        },false);
    }
    private void EditSetting(ViewRow row)
    {
        void Save(string? v) {
            if (v==null) return;
            try { Workspace.Validate(row.Id,v); }
            catch(ArgumentException e) { Note(row.Title,e.Message);return; }
            Apply(new(ActionId.SetSetting,section){ Name=row.Id,Value=v });
        }
        if (Workspace.Find(row.Id).Values=="0 or 1") {
            int i=Choose(row.Title,["Off","On"],row.State=="1" ? 1 : 0);
            if (i>=0) Save(i.ToString(CultureInfo.InvariantCulture));
        }
        else if (row.Id=="source") SourceChoice("Default update source",row.State,source=>Save(source.Id));
        else if (row.Id=="language") {
            var languages=backend.Workspace.Languages();
            int i=Choose("Language",languages,Array.IndexOf(languages,row.State),true);
            if (i>=0) Save(languages[i]);
        }
        else Save(Input(row.Title,row.State));
    }
    private void EditPolicy(ViewRow row)
    {
        if (row.Id=="pfn") { FamilyPolicy(null);return; }
        var editor=row.PolicyEditor;
        if (editor==null) return;
        var choices=editor.Choices.Select(choice=>ChoiceLabel(row.Id,choice)+(choice==editor.Current ? " (applied)" : "")).ToArray();
        int i=Choose(row.Title+" · applied: "+(editor.Current is {} current ? ChoiceLabel(row.Id,current) : "unknown"),choices,
            Math.Max(0,Array.IndexOf(editor.Choices,editor.Current)));
        if (i<0) return;
        string? value=editor.Choices[i];
        if (row.Id=="au" && value=="scheduled") {
            int how=Choose("Schedule",["Keep current day and hour","Choose day and hour"]);
            if (how<0) return;
            if (how==1) {
                int day=Choose("Installation day",["Every day","Sunday","Monday","Tuesday","Wednesday","Thursday","Friday","Saturday"],editor.Day??0);
                if (day<0) return;
                int hour=Choose("Installation hour",Enumerable.Range(0,24).Select(h=>$"{h:00}:00").ToArray(),editor.Hour??0);
                if (hour<0) return;
                value=$"scheduled/{day}/{hour}";
            }
        }
        if (row.Id=="wsus" && value!="default") value=Input("WSUS HTTP(S) server",editor.CurrentUrl??"");
        if (!string.IsNullOrWhiteSpace(value)) Apply(new(ActionId.SetPolicy,section){ Name=row.Id,Value=value });
    }
}
