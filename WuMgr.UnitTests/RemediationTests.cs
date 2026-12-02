using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using WuMgr.Core;
using WuMgr.Core.Applications;
using WuMgr.Core.Management;

namespace WuMgr.UnitTests;

internal static class RemediationTests
{
    private const string Sid = "S-1-5-21-1-2-3-1001";
    private static readonly UpdateIdentity Key = new(ApplicationCatalog.Service,ApplicationCatalog.Content.UpdateId,1,Sid,"CurrentUserOnly");
    private static void Check(bool value) { if (!value) throw new InvalidDataException("Unexpected regression result."); }
    private static (string,Func<Task>) Test(string name,Action run) => (name,() => { run(); return Task.CompletedTask; });
    private static void Temp(Action<string> run)
    {
        var dir = Directory.CreateTempSubdirectory();
        try { run(dir.FullName); } finally { dir.Delete(true); }
    }
    private sealed class Recorder : IProgress<UpdateProgress>
    {
        internal List<UpdateProgress> Events = [];
        public void Report(UpdateProgress update) => Events.Add(update);
    }
    internal static IEnumerable<(string,Func<Task>)> Cases()
    {
        yield return Test("FIX-02 bundle and main identities have independent versions",() =>
        {
            var expected = new ManifestIdentity("Terminal","Publisher","Terminal_p","3001.26.3133.0",null,null);
            var bundle = new PackageIdentityInfo("Terminal","Terminal_p","bundle","3001.26.3133.0","neutral","~","p");
            var main = bundle with { Version = "1.26.3133.0",Architecture = "x64",ResourceId = "" };
            Check(LocalDeployment.Matches(expected,true,bundle,"Publisher",true));
            Check(!LocalDeployment.Matches(expected,true,main,"Publisher",false) && !LocalDeployment.Matches(expected,true,bundle,"Other",true));
            Check(!LocalDeployment.Matches(expected,true,bundle with { Version=main.Version },"Publisher",true));
            Check(LocalDeployment.Matches(expected with {Version=main.Version,Architecture="x64"},false,main,"Publisher",false));
        });
        yield return Test("FIX-03 OPC ZIP segment decoding, path rejection and collision detection",() =>
        {
            Check(PackageBlockMap.Canonical("Assets/Notepad%2B%2B%20C++%25.ico",true) == "Assets/Notepad++ C++%.ico");
            Check(PackageBlockMap.Canonical("a%252B",true) == "a%2B" && PackageBlockMap.Canonical("a%2B",false) == "a%2B");
            foreach (string path in new[]{"%2f","%5c","%2e%2e/file","/root","bad%2","C:file"})
                try { PackageBlockMap.Canonical(path,true); throw new Exception("Accepted "+path); } catch (InvalidDataException) { }
            using var memory = new MemoryStream();
            using (var zip = new ZipArchive(memory,ZipArchiveMode.Create,true))
                foreach (var path in new[]{"a%2B","A+"}) zip.CreateEntry(path);
            try { PackageBlockMap.Verify(memory,default); throw new Exception("Expected ambiguous entry."); }
            catch (InvalidDataException e) { Check(e.Message.Contains("a%2B") && e.Message.Contains("A+")); }
        });
    }
}
