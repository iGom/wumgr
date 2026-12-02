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
internal sealed class NoDestinationSpace() : IOException("Destination reports zero bytes available to this caller.");
internal sealed class ExportPreparation
{
    public VolumeReport? Volume { get; internal set; }
    public bool StagingCreated { get; internal set; }
    public int ProbeBytes { get; internal set; }
    public bool CleanupCompleted { get; internal set; }
    public string? CleanupError { get; internal set; }
    public string? RemainingStaging { get; internal set; }
}
internal sealed class DestinationException(Exception cause) : IOException("Cannot prepare a writable export staging directory.",cause);
internal sealed class ArchiveConflictException(string message) : IOException(message);

internal static class PackageArchive
{
    // CopyFromCache is injected at the filesystem boundary so publication can be tested without COM.
    internal static ArchiveResult Export(UpdateIdentity key, PayloadOptions options, PackageIdentityInfo? expected,
        ContentResource[] resources, Action<string> copyFromCache, CancellationToken token, ExportPreparation? preparation = null, Func<string,VolumeReport>? readVolume = null)
    {
        var revision = new RevisionId(key.UpdateId,key.Revision);
        string root = Path.GetFullPath(options.Directory!);
        string work = Path.Combine(root,".wumgr-" + Guid.NewGuid().ToString("N"));
        string cache = Path.Combine(work,"cache"), ready = Path.Combine(work,"ready");
        preparation ??= new();
        readVolume ??= ExportVolume.Read;
        try
        {
            try
            {
                Directory.CreateDirectory(root);
                preparation.Volume = readVolume(root);
                var free = preparation.Volume.AvailableBytes;
                if (free == 0) throw new NoDestinationSpace();
                Directory.CreateDirectory(cache);
                preparation.StagingCreated = true;
                Directory.CreateDirectory(ready);
                string probe = Path.Combine(cache,".write-test");
                using (var file = new FileStream(probe,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                {
                    int length = (int)Math.Min(free ?? 65536,65536UL);
                    file.Write(RandomNumberGenerator.GetBytes(length));
                    file.Flush(true);
                    preparation.ProbeBytes = length;
                }
                File.Delete(probe);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            { throw new DestinationException(e); }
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
            var result = Publish(ready,root,key,checks,files,resources,token);
            return result;
        }
        finally
        {
            try { if (Directory.Exists(work)) Directory.Delete(work,true); preparation.CleanupCompleted = true; }
            catch (Exception cleanup) when (cleanup is IOException or UnauthorizedAccessException)
            { preparation.CleanupError = cleanup.Message; preparation.RemainingStaging = work; }
        }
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
        using var revisionLock = new FileStream(Path.Combine(parent,".publish.lock"),FileMode.OpenOrCreate,FileAccess.Write,FileShare.None);
        foreach (string directory in Directory.EnumerateDirectories(parent))
            if (!string.Equals(directory,final,StringComparison.OrdinalIgnoreCase))
                throw new ArchiveConflictException("Another archive directory exists for this exact revision: " + Path.GetFileName(directory));
        var receipt = new ArchiveReceipt(1,OfferKey.Format(key),DateTimeOffset.UtcNow,payloads,[..files],resources);
        using (var f = new FileStream(Path.Combine(ready,recordName),FileMode.CreateNew,FileAccess.Write,FileShare.None))
        { JsonSerializer.Serialize(f,receipt,OutputFormat.Pretty); f.Flush(true); }
        token.ThrowIfCancellationRequested();
        try { Directory.Move(ready,final); }
        catch (IOException) when (Directory.Exists(final))
        {
            ArchiveReceipt? existing;
            try
            {
                using var manifest = PackageInspection.Open(Path.Combine(final,recordName));
                existing = JsonSerializer.Deserialize<ArchiveReceipt>(manifest,OutputFormat.Json);
            }
            catch (Exception e) when (e is FileNotFoundException or JsonException)
            { throw new ArchiveConflictException("Existing archive receipt is absent or invalid."); }
            if (existing == null || existing.SchemaVersion != 1 || existing.Offer != receipt.Offer || existing.Payloads == null ||
                !existing.Payloads.Select(p => (p.FileName,p.Sha256,p.Bytes,p.Verified)).SequenceEqual(payloads.Select(p => (p.FileName,p.Sha256,p.Bytes,p.Verified))))
                throw new ArchiveConflictException("Existing archive receipt conflicts with the verified export.");
            foreach (var p in payloads)
            {
                string stored = Path.Combine(final,p.FileName);
                if (!File.Exists(stored)) throw new ArchiveConflictException("Existing archive is missing a verified payload.");
                using var f = PackageInspection.Open(stored);
                if (f.Length != p.Bytes || PackageInspection.Digest(f,token) != p.Sha256)
                    throw new ArchiveConflictException("Existing archive bytes conflict with the verified export.");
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
