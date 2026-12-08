using System.Text.Json;
using System.Xml.Linq;
using WuMgr.Core.Applications;
using WuMgr.Core.Management;

namespace WuMgr.UnitTests;
internal static class CatalogApplicabilityTests
{
    internal static Task Run()
    {
        const string bundle="Microsoft.GamingApp_2701.1001.36.0_neutral_~_8wekyb3d8bbwe";
        const string main="Microsoft.GamingApp_2701.1001.36.0_x64__8wekyb3d8bbwe";
        const string other="Microsoft.Other_1.0.0.0_neutral_~_8wekyb3d8bbwe";
        var rev=new RevisionId(Guid.Parse("21c51c6b-bccf-4e62-bcca-65aefbf9ba05"),1);
        string Blob(string id)=>JsonSerializer.Serialize(new Dictionary<string,object> {
            ["content.packageId"]=id,["content.bundledPackages"]=new[]{main},["content.type"]=7
        });
        string Fragment(string moniker,string blob)=>new XElement("AppxMetadata",new XAttribute("PackageMoniker",moniker),
            new XAttribute("IsAppxBundle","false"),new XElement("ApplicabilityBlob",blob)).ToString(SaveOptions.DisableFormatting);
        string Response(string metadata,string numeric="337266698")=>new XElement("SyncUpdatesResult",
            new XElement("NewUpdates",new XElement("UpdateInfo",new XElement("ID","337266698"),
                new XElement("Xml",new XElement("UpdateIdentity",new XAttribute("UpdateID",rev.UpdateId),new XAttribute("RevisionNumber",rev.Revision)).ToString(SaveOptions.DisableFormatting)+metadata))),
            new XElement("ExtendedUpdateInfo",new XElement("Update",new XElement("ID",numeric),
                new XElement("Xml",new XElement("Files",new XElement("File",new XAttribute("InstallerSpecificIdentifier",bundle),
                    new XAttribute("Size",531715034),new XElement("AdditionalDigest",new XAttribute("Algorithm","SHA256"),Convert.ToBase64String(new byte[32])))).ToString(SaveOptions.DisableFormatting))))).ToString(SaveOptions.DisableFormatting);
        static void Check(bool value,string message) { if (!value) throw new Exception(message); }
        string blob=Blob(bundle);
        var found=CatalogMetadata.Sync(Response(Fragment(bundle,blob))).Single();
        Check(found.Revision==rev && found.ApplicabilityBlob==blob && !found.ApplicabilityConflict,"Exact numeric ID and moniker bind metadata even when IsAppxBundle=false");
        Check(CatalogMetadata.Sync(Response(Fragment(other,Blob(other)))).Single() is { ApplicabilityBlob:null,ApplicabilityConflict:true },"Different moniker not accepted");
        Check(CatalogMetadata.Sync(Response(Fragment(bundle,blob)+Fragment(bundle,Blob(other)))).Single() is { ApplicabilityBlob:null,ApplicabilityConflict:true },"Conflicting fragments not accepted");
        Check(CatalogMetadata.Sync(Response(Fragment(bundle,blob),"337266699")).Length==0,"Different numeric ID cannot bind a payload");
        Check(CatalogMetadata.Sync(Response("")).Single() is { ApplicabilityBlob:null,ApplicabilityConflict:false },"Legacy evidence remains readable");
        var local=new RegisteredPackage(CatalogMetadata.Full(main)!,"publisher","Main",[]) { IsStub=true,StubPreference="Full" };
        var roundtrip=JsonSerializer.Deserialize<RegisteredPackage>(JsonSerializer.Serialize(local,OutputFormat.Json),OutputFormat.Json);
        Check(roundtrip is { IsStub:true,StubPreference:"Full" },"Independent native preference fields survive snapshots");
        return Task.CompletedTask;
    }
}
