using System.Runtime.InteropServices;
using System.Text.Json;
using WuMgr.Core;
using WuMgr.Core.Management;

namespace WuMgr.UnitTests;

internal static class ProjectionTests
{
    // Synthetic identities. The owner observed the title and getter, not the Surface revision GUID.
    private static UpdateIdentity Key(int i) => new("WU", new Guid(i+1,0,0,new byte[8]),1,"fixture-user","Default");

    internal static Task Run()
    {
        foreach (string fault in new[] { "none","argument","com","identity","state" })
        {
            var issues = new List<WuaPropertyIssue>();
            var live = new Dictionary<UpdateIdentity,int>();
            var offers = WuaProjection.Collect(45,i=>i,i=>i == 12 && fault == "identity" ? throw new FormatException() : Key(i),
                (i,r) => {
                    r.Flag("IsDownloaded",MsUpdate.UpdateAttr.Downloaded,() => i != 12 ? false : fault switch {
                        "argument" => throw new ArgumentException("fixture"), "com" => throw new COMException("fixture", unchecked((int)0x80070057)), _ => false });
                    r.Flag("IsInstalled",MsUpdate.UpdateAttr.Installed,() => i == 12 && fault == "state" ? throw new ArgumentException() : false);
                    r.Flag("IsHidden",MsUpdate.UpdateAttr.Hidden,() => false);
                    r.Flag("IsUninstallable",MsUpdate.UpdateAttr.Uninstallable,() => i == 12 && fault == "state" ? throw new ArgumentException() : false);
                    return new MsUpdate { Kind=OfferKind.Driver, Title=i == 12 ? "Surface - System - 1.0.3.0" : "Synthetic driver" };
                },"WU","Default",issues,live,default);
            void Check(bool ok) { if (!ok) throw new InvalidDataException("Projection fixture: "+fault); }
            Check(offers.Length == (fault == "identity" ? 44 : 45) && live.Count == offers.Length);
            Check(offers.Count(x=>x.MetadataIssues.Length == 0) >= 44);
            if (fault == "identity") { Check(issues.Single().Property == "Identity" && issues[0].Index == 12 && issues[0].UpdateId == null); continue; }
            var inventory = new Inventory(offers,[]) { MetadataIssues=[..issues] };
            var cached = JsonSerializer.Deserialize<Inventory>(JsonSerializer.Serialize(inventory))!;
            var item = cached.Offers[12];
            var row = InventoryView.Rows(cached,Section.Drivers)[12];
            if (fault is "argument" or "com")
            {
                var issue=issues.Single();
                Check(issue.Property == "IsDownloaded" && issue.HResult == unchecked((int)0x80070057) && issue.UpdateId == Key(12).UpdateId);
                Check(row.Downloaded == null && item.State == MsUpdate.UpdateState.Pending && !item.CanAttempt(UpdateAction.Install));
                Check(JsonSerializer.Serialize(row).Contains("\"Downloaded\":null",StringComparison.Ordinal));
            }
            else if (fault == "state") Check(item.Installed == null && item.Uninstallable == null && item.State == MsUpdate.UpdateState.Unknown &&
                !item.CanAttempt(UpdateAction.ManualInstall) && !item.CanAttempt(UpdateAction.Uninstall));
            else Check(issues.Count == 0 && row.Downloaded == false && item.CanAttempt(UpdateAction.Install));
        }
        return Task.CompletedTask;
    }
}
