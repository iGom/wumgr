using WuMgr.Core;
using WuMgr.Core.Management;
using WuMgr.Core.Applications;
using WuMgr.Tui;

namespace WuMgr.UnitTests;

internal static class InteractionTests
{
    internal static Task Run()
    {
        void Check(bool ok,string reason) { if (!ok) throw new InvalidDataException(reason); }
        var fields=new Dictionary<PolicyTarget,PolicyValue>();
        void Put(string name,PolicyValue value)=>fields[new("LocalGPO",PolicyCatalog.Au,name)]=value;
        Put("NoAutoUpdate",PolicyValue.Number(0));Put("AUOptions",PolicyValue.Number(2));
        Put("ScheduledInstallDay",PolicyValue.Number(0));Put("ScheduledInstallTime",PolicyValue.Number(3));
        var editor=PolicyEditor.Read("au",fields);
        Check(editor is {Current:"notify",Day:0,Hour:3},"Observed notify mode with dormant schedule");
        Put("AUOptions",PolicyValue.Text("2"));Check(PolicyEditor.Read("au",fields).Current==null,"String is not DWORD");
        Put("NoAutoUpdate",PolicyValue.Number(1));Check(PolicyEditor.Read("au",fields).Current=="disabled","Disable has precedence");
        Put("NoAutoUpdate",PolicyValue.Missing);Put("AUOptions",PolicyValue.Missing);
        Check(PolicyEditor.Read("au",fields).Current=="default","No configured policy");
        var installed=new ViewRow("revision","System update","Installed",KB:"KB5132057") {
            Update=new(){Identity=new("service",Guid.Empty,1,"sid","MachineOnly"),Kind=OfferKind.Software,Attributes=(int)MsUpdate.UpdateAttr.Installed}
        };
        var actions=RowCommands.For(Section.Installed,installed).ToArray();
        Check(actions.Contains(RowCommand.Cbs) && !actions.Contains(RowCommand.Install),"CBS lookup on installed software");
        Check(!RowCommands.For(Section.History,installed).Contains(RowCommand.Cbs),"History stays read-only");
        var reg=new ViewRow("appx/local","App","Registered"){Family="Some.Family_123"};
        var registration=RowCommands.For(Section.Applications,reg).ToArray();
        Check(registration.Contains(RowCommand.Family) && registration.All(command=>command is RowCommand.Details or RowCommand.Family or RowCommand.Copy or RowCommand.Raw) &&
            !registration.Contains(RowCommand.Prepare) && !registration.Contains(RowCommand.Download),"No transfer of a registration");
        var offer = new AppOffer("root",new(Guid.Empty,1),"Install","WUA",null,null,null,null,null,null,null,
            new OfferMetadata("Root","daInstallation",false,false,false,[],[]));
        RowCommand[] RootActions(AppOffer value) => RowCommands.For(Section.Applications,reg with { AppDetail=value }).ToArray();
        var uncached = RootActions(offer);
        Check(uncached.Count(c=>c==RowCommand.InstallStatus)==1 && uncached.Contains(RowCommand.Prepare) &&
            uncached.Contains(RowCommand.PlanInstall) && !uncached.Contains(RowCommand.Install),"Uncached exact root actions");
        var cached = RootActions(offer with { Metadata=offer.Metadata with { Downloaded=true } });
        Check(cached.Count(c=>c==RowCommand.InstallStatus)==1 && cached.Contains(RowCommand.Install) &&
            !cached.Contains(RowCommand.PlanInstall),"Cached exact root actions");
        var done = RootActions(offer with { Metadata=offer.Metadata with { Installed=true } });
        Check(done.Count(c=>c==RowCommand.InstallStatus)==1 && !done.Contains(RowCommand.Prepare) &&
            !done.Contains(RowCommand.Install),"Read-only installed root");
        var au=new ViewRow("au","Automatic Windows Update","value"){PolicyEditor=editor};
        Check(RowCommands.For(Section.Policies,au).Contains(RowCommand.Default),"Policy supports default");
        Check(!RowCommands.For(Section.Policies,au with {PolicyEditor=null}).Contains(RowCommand.Default),"No invented reset");
        foreach (var native in new[]{740,unchecked((int)0x800702E4)})
        {
            try { ReservedStorage.Check(native); throw new InvalidDataException("DISM elevation was accepted"); }
            catch (System.Runtime.InteropServices.COMException ex) { Check(Reply.Error(ex).Code=="elevation_required" && ex.Message.Contains("administrator"),"DISM elevation"); }
        }
        return Task.CompletedTask;
    }
}
