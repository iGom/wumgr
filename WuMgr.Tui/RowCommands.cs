using WuMgr.Core;
using WuMgr.Core.Applications;
using WuMgr.Core.Management;

namespace WuMgr.Tui;

internal enum RowCommand { Details, CheckApps, Download, Prepare, PlanInstall, InstallStatus, Install, Hide, Unhide, Cbs, Edit, Default, Family, Copy, Raw }

internal static class RowCommands
{
    internal static IEnumerable<RowCommand> For(Section section, ViewRow row)
    {
        yield return RowCommand.Details;
        if (section is Section.Settings or Section.Policies) {
            yield return RowCommand.Edit;
            if (section==Section.Settings || row.PolicyEditor?.Choices.Contains("default")==true) yield return RowCommand.Default;
        }
        if (section==Section.Applications) {
            yield return RowCommand.CheckApps;
            if (row.AppUpdate is {} aggregate) {
                if (row.State=="Pending" && aggregate.TargetFor(ActionId.Download,row.Id)!=null) yield return RowCommand.Download;
                if (row.State=="Pending" && aggregate.InstallOfferId!=null) {
                    yield return RowCommand.InstallStatus;
                    yield return RowCommand.Prepare;
                    yield return aggregate.InstallRootCached==true ? RowCommand.Install : RowCommand.PlanInstall;
                }
            } else if (row.AppDetail is AppOffer offer) {
                if (offer.Role=="Install") yield return RowCommand.InstallStatus;
                if (offer.Role=="Content") yield return RowCommand.Download;
                if (offer.Role=="Install" && offer.Metadata is { Installed:false,Hidden:false }) {
                    yield return RowCommand.InstallStatus;
                    yield return RowCommand.Prepare;
                    yield return offer.Metadata.Downloaded==true ? RowCommand.Install : RowCommand.PlanInstall;
                }
                if (offer.Metadata.Hidden is bool hidden) yield return hidden ? RowCommand.Unhide : RowCommand.Hide;
            }
            if (!string.IsNullOrWhiteSpace(row.Family)) yield return RowCommand.Family;
        }
        if (section is Section.Updates or Section.Drivers or Section.Installed or Section.Hidden && row.Update is {} u) {
            if (u.Identity!=null) {
                if (u is { Installed:false,Hidden:false }) {
                    yield return RowCommand.Download;
                    if (u.Downloaded==true) yield return RowCommand.Install;
                }
                if (u.Hidden is bool hidden) yield return hidden ? RowCommand.Unhide : RowCommand.Hide;
            }
            if (u.Kind==OfferKind.Software && u.Installed==true && !string.IsNullOrWhiteSpace(row.KB))
                yield return RowCommand.Cbs;
        }
        yield return RowCommand.Copy;
        yield return RowCommand.Raw;
    }

    internal static string Caption(RowCommand command)=>command switch {
        RowCommand.CheckApps=>"Check for application updates", RowCommand.Download=>"Download this revision",
        RowCommand.InstallStatus=>"Read installation and registration status", RowCommand.Prepare=>"Prepare installation root", RowCommand.PlanInstall=>"Preview installation plan", RowCommand.Install=>"Install cached offer", RowCommand.Hide=>"Hide exact revision",
        RowCommand.Unhide=>"Unhide exact revision", RowCommand.Cbs=>"Inspect matching CBS packages", RowCommand.Default=>"Restore default…",
        RowCommand.Family=>"Family auto-update policy…", RowCommand.Copy=>"Copy identity", RowCommand.Raw=>"Technical details (JSON)", _=>command.ToString()
    };
}
