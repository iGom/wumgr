using System.Globalization;
using Terminal.Gui.Input;
using Terminal.Gui.Views;
using Terminal.Gui.ViewBase;
using WuMgr.Core.Management;
using WuMgr.Core.Applications;

namespace WuMgr.Tui;

internal sealed partial class ManagerScreen
{
    private readonly List<(Button Button,int Width)> commands=[];
    private void BuildCommands()
    {
        void Add(string title,Action action)
        {
            var button=new Button { Title=title, Y=Pos.AnchorEnd(1), Height=1, Width=title.Length+4, ShadowStyle=ShadowStyles.None };
            button.SetScheme(window.GetScheme());
            button.Accepting+=(_,e)=> { e.Handled=true; action(); };
            window.Add(button);
            commands.Add((button,title.Length+4));
        }
        Add("Menu",CommandMenu);
        Add("F6 Actions",Actions);
        Add("F5 Refresh",()=>Load(true));
        Add("Details",()=>{ if (Current is {} target) RowDetails(target); });
        Add("F2 Sections",()=>OnKey(null,Key.F2));
        Add("F3 Sort",()=>SetSort(sort));
        Add("F8 Result",()=>OnKey(null,Key.F8));
        Add("F9 Cancel",()=>OnKey(null,Key.F9));
        Add("F10 Quit",Quit);
        Add("F4 Source",()=>OnKey(null,Key.F4));
        Add("F7 Copy",CopyTable);
        Add("F1 Help",()=>OnKey(null,Key.F1));
    }
    private void SizeCommands()
    {
        int x=0;
        foreach(var (button,width) in commands) {
            button.X=x;
            button.Visible=x==0 || x+width<=window.Viewport.Width;
            x+=width;
        }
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
        if (section==Section.Applications) entries.Insert(0,("Check for application updates",()=>SetAppPage(new(ActionId.AppUpdates,section))));
        int i=Choose("Commands",entries.Select(e=>e.Caption).ToArray());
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
