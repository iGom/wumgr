using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using WuMgr.Core.Management;

namespace WuMgr.Core.Applications;

internal sealed record CacheFile(string Name, string Kind, long Bytes, string Sha256);
internal sealed record ArchiveReceipt(int SchemaVersion, string Offer, DateTimeOffset ExportedAt, PackageCheck[] Payloads,
    CacheFile[] CacheFiles, ContentResource[] WuaResources);
internal sealed record ArchiveResult(string Directory, bool Reused, ArchiveReceipt Receipt, PackageCheck[] VerifiedPayloads);

internal sealed class CacheCopyException(Exception cause) : Exception("IUpdate.CopyFromCache failed.", cause);

internal static class PackageArchive
{
    // CopyFromCache is injected at the filesystem boundary so publication can be tested without COM.
    internal static ArchiveResult Export(UpdateIdentity key, PayloadOptions options, PackageIdentityInfo? expected,
        ContentResource[] resources, Action<string> copyFromCache, CancellationToken token)
    {
        var revision = new RevisionId(key.UpdateId,key.Revision);
        string root = Path.GetFullPath(options.Directory!);
        Directory.CreateDirectory(root);
        string work = Path.Combine(root,".wumgr-" + Guid.NewGuid().ToString("N"));
        string cache = Path.Combine(work,"cache"), ready = Path.Combine(work,"ready");
        Directory.CreateDirectory(cache);
        try
        {
            Directory.CreateDirectory(ready);
            token.ThrowIfCancellationRequested();
            try { copyFromCache(cache); }
            catch (Exception e) when (e is UnauthorizedAccessException or System.Runtime.InteropServices.COMException or IOException)
            { throw new CacheCopyException(e); }
            token.ThrowIfCancellationRequested();
            var files = new List<CacheFile>();
            var payloads = new List<string>();
            var maps = new List<string>();
            foreach (var path in Directory.EnumerateFiles(cache,"*",new EnumerationOptions { RecurseSubdirectories = true,
                IgnoreInaccessible = false, AttributesToSkip = FileAttributes.ReparsePoint }).Order(StringComparer.Ordinal))
            {
                token.ThrowIfCancellationRequested();
                string name = Path.GetFileName(path);
                PackageShape shape;
                using (var f = PackageInspection.Open(path))
                {
                    shape = PackageInspection.Inspect(f,name);
                    if (shape.Kind == "Cabinet" && CabinetBlockMap.Read(path) != null) shape = new("WUBlockMapCabinet");
                    files.Add(new(Path.GetRelativePath(cache,path),shape.Kind,f.Length,PackageInspection.Digest(f,token)));
                }
                if (shape.Kind is "WUBlockMap" or "WUBlockMapZip" or "WUBlockMapCabinet") { maps.Add(path); continue; }
                if (shape.Identity == null) continue;
                string ext = Path.GetExtension(name).ToLowerInvariant();
                if (!(shape.Kind == "Bundle" ? ext is ".appxbundle" or ".msixbundle" : ext is ".appx" or ".msix"))
                    name += shape.Kind == "Bundle" ? ".appxbundle" : ".appx";
                string destination = Path.Combine(ready,name);
                File.Move(path,destination);
                payloads.Add(destination);
            }
            if (payloads.Count == 0)
                throw new InvalidDataException("CopyFromCache yielded no complete package. Observed: " + string.Join(", ",files.Select(f => f.Kind)));
            if (payloads.Count > 1 && (options.BlockMap != null || options.Sha256 != null || options.Size != null))
                throw new InvalidDataException("The selected revision has multiple payloads. A single external reference is ambiguous.");
            var checks = new List<PackageCheck>();
            var usedMaps = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string path in payloads)
            {
                using var f = PackageInspection.Open(path);
                string? map = options.BlockMap;
                if (maps.Count != 0)
                {
                    // FileId is the original WU SHA-1 identity. Trust and archive identity use SHA-256 separately.
                    string fileId = Convert.ToBase64String(SHA1.HashData(f));
                    var matched = maps.Where(m => PackageInspection.ExternalMap(m).Descendants(
                        System.Xml.Linq.XName.Get("AppxBlockTable",PackageInspection.MapNamespace)).Any(t => (string?)t.Attribute("FileId") == fileId)).ToList();
                    foreach (string m in matched)
                    {
                        PackageInspection.VerifyBlocks(f,PackageInspection.ExternalMap(m),token);
                        usedMaps.Add(m);
                    }
                    map ??= matched.FirstOrDefault();
                }
                var check = PackageInspection.Verify(f,options with { BlockMap = map },revision,expected,token);
                if (!check.Verified) throw new InvalidDataException(check.FileName + ": " + string.Join(" ",check.Errors));
                checks.Add(check);
            }
            if (maps.Any(m => !usedMaps.Contains(m))) throw new InvalidDataException("Cache contains an external WU map with no verified payload.");
            return Publish(ready,root,key,checks,files,resources,token);
        }
        finally { if (Directory.Exists(work)) Directory.Delete(work,true); }
    }

    internal static ArchiveResult Publish(string ready, string root, UpdateIdentity key, List<PackageCheck> checks,
        List<CacheFile> files, ContentResource[] resources, CancellationToken token)
    {
        var payloads = checks.OrderBy(p => p.FileName, StringComparer.Ordinal).ToArray();
        if (payloads.Length == 0 || payloads.Any(p => !p.Verified)) throw new InvalidDataException("Only verified payloads may be published.");
        string content = payloads.Length == 1 ? payloads[0].Sha256 :
            Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(payloads.Select(p => new { p.FileName, p.Sha256 }))));
        string parent = Path.Combine(root,key.Scope,key.UserSid,key.UpdateId.ToString("D")+".r"+key.Revision);
        string final = Path.Combine(parent,content), recordName = "archive.v1.json";
        Directory.CreateDirectory(parent);
        var receipt = new ArchiveReceipt(1,OfferKey.Format(key),DateTimeOffset.UtcNow,payloads,[..files],resources);
        using (var f = new FileStream(Path.Combine(ready,recordName),FileMode.CreateNew,FileAccess.Write,FileShare.None))
        { JsonSerializer.Serialize(f,receipt,OutputFormat.Pretty); f.Flush(true); }
        token.ThrowIfCancellationRequested();
        try { Directory.Move(ready,final); }
        catch (IOException) when (Directory.Exists(final))
        {
            using var manifest = PackageInspection.Open(Path.Combine(final,recordName));
            var existing = JsonSerializer.Deserialize<ArchiveReceipt>(manifest,OutputFormat.Json);
            if (existing == null || existing.SchemaVersion != 1 || existing.Offer != receipt.Offer || existing.Payloads == null ||
                !existing.Payloads.Select(p => (p.FileName,p.Sha256,p.Bytes,p.Verified)).SequenceEqual(payloads.Select(p => (p.FileName,p.Sha256,p.Bytes,p.Verified))))
                throw new IOException("Existing archive receipt conflicts with the verified export.");
            foreach (var p in payloads)
            {
                using var f = PackageInspection.Open(Path.Combine(final,p.FileName));
                if (f.Length != p.Bytes || PackageInspection.Digest(f,token) != p.Sha256)
                    throw new IOException("Existing archive bytes conflict with the verified export.");
            }
            byte[] current = JsonSerializer.SerializeToUtf8Bytes(payloads,OutputFormat.Pretty);
            if (!current.AsSpan().SequenceEqual(JsonSerializer.SerializeToUtf8Bytes(existing.Payloads,OutputFormat.Pretty)))
            {
                // Keep the original receipt; a later independent block map can strengthen the verification.
                string evidence = Path.Combine(final,"verification-" + Convert.ToHexStringLower(SHA256.HashData(current)) + ".json");
                string pending = Path.Combine(ready,"verification.tmp");
                File.WriteAllBytes(pending,current);
                try { File.Move(pending,evidence); }
                catch (IOException) when (File.Exists(evidence) && File.ReadAllBytes(evidence).AsSpan().SequenceEqual(current)) { }
            }
            return new(final,true,existing,payloads);
        }
        return new(final,false,receipt,payloads);
    }
}
