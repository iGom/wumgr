using System.IO.Compression;
using WuMgr.Core.Applications;
using WuMgr.Core.Management;

namespace WuMgr.UnitTests;

internal static class CatalogRetest
{
    internal static Task Run()
    {
        foreach (var (control,bUpdates,bFiles,expected) in new[] {
            ("terminal",30,15,new[]{"1a6481c7-ee9d-449c-8f60-c84a68af178c","032c4ccb-e742-4016-b424-be1e43970121","bedee18b-003e-4bcb-85e5-647a55030bcd"}),
            ("runtime2",11,3,new[]{"13044ac6-5280-4bd0-bd65-5caea98bb77e","322167f9-fe60-473f-a9ac-2571a7edd70d"}) })
        {
            Fe3Batch Read(string variant)
            {
                using var file=File.OpenRead(Path.Combine(AppContext.BaseDirectory,"fixtures","catalog",control+"-"+variant+".xml.gz"));
                using var gzip=new GZipStream(file,CompressionMode.Decompress);
                using var reader=new StreamReader(gzip);
                return CatalogMetadata.ParseBatch(reader.ReadToEnd());
            }
            var a=Read("a");
            var b=Read("b");
            if(a.NewUpdates!=55 || a.ExtendedUpdates!=55 || a.SecuredFragments!=0 || a.Identifiers!=0 || a.FileElements!=0 || a.Files.Length!=0 ||
                b.NewUpdates!=bUpdates || b.ExtendedUpdates!=bUpdates || b.FileElements!=bFiles*2 || b.Identifiers!=bFiles ||
                b.SecuredFragments!=bFiles || b.Files.Length!=bFiles || b.Files.Any(f=>f.Bytes is null or <=0 || f.Sha256?.Length!=64) ||
                expected.Any(id=>b.Files.Count(f=>f.Revision==new RevisionId(Guid.Parse(id),1))!=1))
                throw new Exception("Owner FE3 controls differ for "+control);
        }
        var root=new Request(ActionId.Download,Section.Applications) {
            Ids=[OfferKey.Format(new(ApplicationCatalog.Service,Guid.NewGuid(),1,"S-1-5-18","CurrentUserOnly"))],Payload=new() { InstallRoot=true }
        };
        if (ManagementSession.Check(root)!=null || ManagementSession.Check(root with { Action=ActionId.Install })==null ||
            ManagementSession.Check(root with { Section=Section.Updates })==null) throw new Exception("Exact root preparation scope");
        var plan=System.Text.Json.JsonSerializer.SerializeToElement(PayloadCommands.Plan(root).Data,OutputFormat.Json);
        if (plan.GetProperty("installs").GetBoolean() || !plan.GetProperty("transfersPayloads").GetBoolean())
            throw new Exception("Preparing a native root is a separate download");
        return Task.CompletedTask;
    }
}
