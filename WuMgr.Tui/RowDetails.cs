using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using WuMgr.Core.Applications;
using WuMgr.Core.Management;

namespace WuMgr.Tui;

internal sealed partial class ManagerScreen
{
    private static string ChoiceLabel(string policy,string choice)=>policy!="au" ? choice : choice switch {
        "notify"=>"Notify before download", "download"=>"Download and notify before installation", "scheduled"=>"Scheduled installation",
        "disabled"=>"Disable automatic updates", "managed"=>"Local administrator selects mode", "default"=>"Not configured", _=>choice
    };

    private void RowActions(ViewRow row)
    {
        var entries=RowCommands.For(section,row).ToArray();
        int choice=Choose(row.Title,entries.Select(RowCommands.Caption).ToArray());
        if (choice<0) return;
        switch(entries[choice]) {
            case RowCommand.Details: RowDetails(row);break;
            case RowCommand.Raw: Note(row.Title,JsonSerializer.Serialize(new { row,row.AppDetail,row.Update },OutputFormat.Pretty));break;
            case RowCommand.CheckApps: CheckApplications();break;
            case RowCommand.Family: FamilyPolicy(row.Family);break;
            case RowCommand.Copy: Copy(row.Id);break;
            case RowCommand.Cbs: CbsBrowser(row.KB);break;
            case RowCommand.InstallStatus:
                Apply(new(ActionId.InstallStatus,section){ Ids=[row.AppUpdate?.InstallOfferId ?? row.Id] });
                break;
            case RowCommand.PlanInstall:
                var root=row.AppUpdate?.InstallOfferId ?? row.Id;
                var plan=backend.Describe(backend.Effective(new(ActionId.Install,section){Ids=[root],DryRun=true}));
                Note("Installation plan",JsonSerializer.Serialize(plan,OutputFormat.Pretty));
                break;
            case RowCommand.Edit: if(section==Section.Policies) EditPolicy(row); else EditSetting(row);break;
            case RowCommand.Default:
                Apply(section==Section.Policies ? new(ActionId.SetPolicy,section){Name=row.Id,Value="default"} :
                    new Request(ActionId.SetSetting,section){Name=row.Id,Value=Workspace.Find(row.Id).Fallback});
                break;
            default:
                if (work!=null) { Note("Operation in progress","Wait for this operation or cancel it with F9.");return; }
                var action=entries[choice] switch { RowCommand.Install=>ActionId.Install,RowCommand.Hide=>ActionId.Hide,
                    RowCommand.Unhide=>ActionId.Unhide,_=>ActionId.Download };
                if (section==Section.Applications) CatalogAction(action,installRoot:entries[choice]==RowCommand.Prepare,only:row);
                else {
                    int license=action is ActionId.Download or ActionId.Install ?
                        Choose("Required WUA licence terms",["Continue without accepting new terms","Accept terms for this revision"]) : 0;
                    if (license>=0) Apply(new(action,section){Ids=[row.Id],AcceptEula=license==1,SelectedTitles=new Dictionary<string,string>{{row.Id,row.Title}}});
                }
                break;
        }
    }

    private void RowDetails(ViewRow row)
    {
        var body=new StringBuilder();
        void Field(string label,object? value) { if(value!=null && value.ToString()!="") body.AppendLine(label+"  "+value); }
        Field("Status",row.State);Field("Source",row.Source);Field("Family",row.Family);Field("Product",row.ProductId);
        Field("Context",row.Context);Field("Scope",row.Scope);Field("Kind",row.Kind);Field("Role",row.Role);Field("KB",row.KB);
        Field("Current",row.CurrentVersion);Field("Available",row.AvailableVersion);Field("Version evidence",row.VersionSource);
        Field("Observed date",row.Date);Field("Size in bytes",row.Size);Field("Identity",row.Id);
        if (row.AppUpdate is {} appUpdate) {
            Field("Version source",appUpdate.IdentitySource);Field("Selection reason",appUpdate.SelectionReason);Field("Target Main",appUpdate.TargetMain?.FullName);
            Field("Native WUA state",appUpdate.NativeState);Field("Exact metadata confidence",appUpdate.Confidence);
            Field("WUA observed at",appUpdate.WuaObservedAt);Field("Publisher",appUpdate.Publisher);Field("Release notes",appUpdate.ReleaseNotes);
            foreach(var p in appUpdate.Registrations) Field("Registered package",p.FullName);
            foreach(var p in appUpdate.Leaves) Field(p.Framework ? "Framework" : "Content",p.Revision+"  "+(p.Package?.FullName??p.Evidence));
            Field("Installation root",appUpdate.InstallOfferId);Field("Root in native cache",appUpdate.InstallRootCached);
        }
        if (row.AppDetail is RegisteredPackage package) {
            Field("Package",package.Identity.FullName);Field("Publisher",package.Publisher);
            foreach(var dep in package.Dependencies) Field("Dependency",dep.FullName);
        }
        if (row.AppDetail is AppOffer offer) { Field("Role evidence",offer.RoleEvidence);Field("Description",offer.Metadata.Description); }
        if (row.Update is {} u) { Field("Description",u.Description);Field("Classification",u.Classification);Field("Manufacturer",u.DriverManufacturer);Field("Device",u.DriverModel); }
        if (row.History is {} h) { Field("Operation",h.Action);Field("Client",h.Client);Field("Revision",h.Revision);Field("HRESULT",h.HResultHex); }
        if (row.PolicyEditor is {} editor) { Field("Applied value",editor.Current??"unknown");Field("Scheduled day",editor.Day);Field("Scheduled hour",editor.Hour); }
        int next=ReadDocument(row.Title,body.ToString(),"Close","Actions","Raw JSON");
        if (next==1) RowActions(row);
        else if (next==2) Note(row.Title,JsonSerializer.Serialize(new {row,row.AppDetail,row.Update},OutputFormat.Pretty));
    }

    private void CbsBrowser(string? articles=null)
    {
        Run(new(ActionId.CbsList),reply=>{
            if(reply.Data is not CbsPackage[] packages) { Note("CBS",reply.Message); return; }
            if(articles!=null) {
                var kbs=Regex.Matches(articles,@"(?<![\w])(?:KB)?([0-9]{6,8})(?![\w])",RegexOptions.IgnoreCase)
                    .Select(m=>"KB"+m.Groups[1].Value).ToHashSet(StringComparer.OrdinalIgnoreCase);
                packages=packages.Where(p=>p.Kb!=null && kbs.Contains(p.Kb)).ToArray();
            }
            if(packages.Length==0) { Note("CBS","No matching CBS identity in the current inventory.");return; }
            int i=Choose("CBS packages",packages.Select(p=>$"{p.Kb}  {p.Identity}  {p.State}  {p.Eligibility}").ToArray(),0,true);
            if (i<0) return;
            var p=packages[i];
            var facts=$"{p.Identity}\n{p.Family}  {p.Kb}  {p.Format}\nState: {p.State}\nEligibility: {p.Eligibility}\n{p.Problem}\n"+
                $"Applicability: {p.Applicable}   Install client: {p.InstallClient}   Restart hint: {p.RestartHint}\n"+
                string.Join("\n",p.KbSources?.Select(x=>x.Key+"  "+x.Value)??[]);
            int next=ReadDocument("CBS servicing details",facts,p.Eligibility=="candidate" ? ["Close","Technical details","Plan removal"] : ["Close","Technical details"]);
            if (next==1) Note(p.Identity,JsonSerializer.Serialize(p,OutputFormat.Pretty));
            if (next==2 && p.Eligibility=="candidate") {
                var request=new Request(ActionId.CbsRemove,Section.Installed){Name=p.Identity};
                Apply(request);
            }
        },false);
    }

    private void ServicingReceipt(Reply reply)
    {
        var data=JsonSerializer.SerializeToElement(reply.Data,OutputFormat.Pretty);
        string Item(string name,string property)=>data.ValueKind==JsonValueKind.Object && data.TryGetProperty(name,out var item) &&
            item.ValueKind==JsonValueKind.Object && item.TryGetProperty(property,out var value) ? value.ToString() : "unavailable";
        string text=$"{reply.Message}\nServicing: {Item("servicingResult","code")} · HRESULT {Item("servicing","hResult")}\n"+
            $"Final state confirmed: {Item("servicing","finalStateConfirmed")}\nInventory invalidation: {Item("inventoryInvalidation","code")}\n"+
            $"WUA local refresh: {Item("wuaLocalRefresh","code")}\nRestart required: {reply.RebootRequired}";
        if(reply.RebootRequired) text+="\nRestart Windows and read the same CBS identity again.";
        if(ReadDocument("CBS removal result",text,"Close","Technical details")==1) Note("CBS receipt",JsonSerializer.Serialize(reply,OutputFormat.Pretty));
    }
}
