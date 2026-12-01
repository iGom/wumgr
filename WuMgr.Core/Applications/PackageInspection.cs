using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace WuMgr.Core.Applications;

internal sealed record ManifestIdentity(string Name, string Publisher, string Family, string Version, string? Architecture, string? ResourceId);
internal sealed record PackageShape(string Kind, ManifestIdentity? Identity = null, bool SignaturePresent = false,
    bool InternalBlockMap = false, string[]? Members = null);
internal sealed record PackageCheck(string FileName, long Bytes, string Sha256, PackageShape Structure,
    string? ExpectedSha256, long? ExpectedSize, string? ExpectedSource, int? VerifiedExternalBlocks,
    string TrustPolicy, int? TrustStatus, string[] Errors)
{
    public string? ExternalMapSha256 { get; init; }
    public ArchiveIntegrity? Integrity { get; init; }
    public bool Verified => Errors.Length == 0 && Structure.Identity != null && TrustStatus == 0;
}

internal static class PackageInspection
{
    internal const string R1Sha256 = "ecc8e19ea572a7b761712262c7e32bad0492c3576814fc6cfa8467257a3a41ab";
    internal const long R1Size = 205431552;
    private const string BundleManifest = "AppxMetadata/AppxBundleManifest.xml";
    private const string MainManifest = "AppxManifest.xml";
    internal const string MapNamespace = "http://schemas.microsoft.com/msus/2002/12/UpdateHandlers/AppxWUBlockTable";
    internal static FileStream Open(string path) => new(Path.GetFullPath(path), FileMode.Open, FileAccess.Read, FileShare.Read);

    internal static XDocument Xml(Stream stream)
    {
        using var reader = XmlReader.Create(stream, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null, MaxCharactersInDocument = 32 * 1024 * 1024 });
        return XDocument.Load(reader);
    }

    // Package publisher ID: Windows' modified base32 of the first 64 SHA-256 bits of the UTF-16LE publisher.
    internal static string PublisherId(string publisher)
    {
        const string alphabet = "0123456789abcdefghjkmnpqrstvwxyz";
        byte[] bytes = SHA256.HashData(Encoding.Unicode.GetBytes(publisher));
        var chars = new char[13];
        for (int i = 0; i < chars.Length; i++)
        {
            int value = 0;
            for (int bit = i * 5; bit < i * 5 + 5; bit++)
                value = (value << 1) | (bit < 64 ? bytes[bit / 8] >> (7 - bit % 8) & 1 : 0);
            chars[i] = alphabet[value];
        }
        return new(chars);
    }

    internal static string Digest(Stream input, CancellationToken token)
    {
        input.Position = 0;
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        byte[] buffer = new byte[128 * 1024];
        int count;
        while ((count = input.Read(buffer)) != 0) { token.ThrowIfCancellationRequested(); hash.AppendData(buffer, 0, count); }
        input.Position = 0;
        return Convert.ToHexStringLower(hash.GetHashAndReset());
    }

    internal static PackageShape Inspect(Stream stream, string fileName)
    {
        stream.Position = 0;
        Span<byte> header = stackalloc byte[4];
        int read = stream.ReadAtLeast(header, 4, false);
        stream.Position = 0;
        if (read != 4 || !header[..2].SequenceEqual("PK"u8))
        {
            if (header.SequenceEqual("MSCF"u8)) return new("Cabinet");
            if (header.SequenceEqual("MSIX"u8) || Path.GetExtension(fileName).ToLowerInvariant() is ".eappx" or ".emsix" or ".eappxbundle" or ".emsixbundle")
                return new("EncryptedOrUnsupported");
            if (Path.GetExtension(fileName).Equals(".xml",StringComparison.OrdinalIgnoreCase) || header[0] == '<')
            {
                var xmlRoot = Xml(stream).Root;
                if (xmlRoot?.Name.NamespaceName == MapNamespace) return new("WUBlockMap");
                if (xmlRoot?.Name.LocalName == "BlockMap") return new("InternalBlockMap");
                return new("XmlMetadata");
            }
            string auxiliaryName = Path.GetFileName(fileName).ToLowerInvariant();
            return new(auxiliaryName.Contains("pieceshash") || auxiliaryName.EndsWith(".phf") ? "PiecesHash" :
                auxiliaryName.EndsWith(".psf") || auxiliaryName.EndsWith(".delta") ? "Delta" : "Unknown");
        }
        using var zip = new ZipArchive(stream, ZipArchiveMode.Read, true);
        var entries = new Dictionary<string,ZipArchiveEntry>(StringComparer.OrdinalIgnoreCase);
        foreach (var e in zip.Entries)
        {
            string key = e.FullName.Replace('\\','/');
            if (key.StartsWith('/') || key.Contains(':') || key.Split('/').Any(part => part is "." or "..") || !entries.TryAdd(key,e))
                throw new InvalidDataException("Ambiguous or unsafe ZIP member name.");
        }
        bool bundle = entries.TryGetValue(BundleManifest, out var manifest);
        bool main = entries.TryGetValue(MainManifest, out var simple);
        if (bundle && main) throw new InvalidDataException("Conflicting package and bundle manifests.");
        if (!bundle && !main)
        {
            if (entries.TryGetValue("BlockMap.xml",out var map))
            {
                using var part = map.Open();
                if (Xml(part).Root?.Name.NamespaceName == MapNamespace) return new("WUBlockMapZip");
            }
            return new("OtherZip");
        }
        using var xml = (manifest ?? simple)!.Open();
        var root = Xml(xml).Root ?? throw new InvalidDataException("Empty package manifest.");
        var ns = root.Name.Namespace;
        string uri = ns.NamespaceName;
        if (root.Name.LocalName != (bundle ? "Bundle" : "Package") || !(bundle ?
            uri.StartsWith("http://schemas.microsoft.com/appx/20",StringComparison.Ordinal) && uri.EndsWith("/bundle",StringComparison.Ordinal) :
            uri is "http://schemas.microsoft.com/appx/2010/manifest" or "http://schemas.microsoft.com/appx/manifest/foundation/windows10"))
            throw new InvalidDataException("Unrecognized AppX manifest namespace or root.");
        var id = root.Elements(ns+"Identity").SingleOrDefault() ?? throw new InvalidDataException("Missing manifest identity.");
        string Field(string name) => (string?)id.Attribute(name) is { Length: >0 } value ? value : throw new InvalidDataException("Missing " + name);
        string publisher = Field("Publisher"), name = Field("Name"), version = Field("Version");
        if (version.Split('.').Length != 4 || !version.Split('.').All(n => ushort.TryParse(n, System.Globalization.NumberStyles.None, null, out _)))
            throw new InvalidDataException("Invalid manifest version.");
        string[] members = bundle ? (root.Element(ns+"Packages")?.Elements(ns+"Package").Select(e => (string?)e.Attribute("FileName")
            ?? throw new InvalidDataException("Missing bundle member name.")).ToArray() ?? []) : [];
        if (bundle && (members.Length == 0 || members.Any(m => !entries.ContainsKey(m.Replace('\\','/')))))
            throw new InvalidDataException("Missing bundle payload; a partial or flat bundle cannot be archived as complete.");
        return new(bundle ? "Bundle" : "Package", new(name,publisher,name+"_"+PublisherId(publisher),version,
            (string?)id.Attribute("ProcessorArchitecture"),(string?)id.Attribute("ResourceId")),
            entries.TryGetValue("AppxSignature.p7x",out var signature) && signature.Length > 0,
            entries.TryGetValue("AppxBlockMap.xml",out var blocks) && blocks.Length > 0, members);
    }

    internal static XDocument ExternalMap(string path)
    {
        using var file = Open(path);
        Span<byte> magic = stackalloc byte[4];
        file.ReadExactly(magic); file.Position = 0;
        if (magic.SequenceEqual("MSCF"u8)) return CabinetBlockMap.Read(file.Name) ?? throw new InvalidDataException("No external WU map in cabinet.");
        if (!magic[..2].SequenceEqual("PK"u8)) return Xml(file);
        using var zip = new ZipArchive(file);
        var entry = zip.Entries.SingleOrDefault(e => e.FullName.Equals("BlockMap.xml",StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidDataException("Missing BlockMap.xml in the external ZIP.");
        using var xml = entry.Open(); return Xml(xml);
    }

    internal static int VerifyBlocks(Stream raw, XDocument doc, CancellationToken token)
    {
        XNamespace ns = MapNamespace;
        var table = doc.Descendants(ns+"AppxBlockTable").SingleOrDefault() ?? throw new InvalidDataException("Missing external WU block table.");
        if ((string?)table.Attribute("DigestAlgorithm") != "SHA256" || !int.TryParse((string?)table.Attribute("BlockSize"),out int size) ||
            size is <= 0 or > 16 * 1024 * 1024) throw new InvalidDataException("Unsupported WU block size or algorithm.");
        byte[] buffer = new byte[size];
        raw.Position = 0;
        using var fileId = IncrementalHash.CreateHash(HashAlgorithmName.SHA1); // Legacy WU FileId, independent of content SHA-256 and trust.
        int count = 0;
        foreach (var block in table.Elements(ns+"Block"))
        {
            token.ThrowIfCancellationRequested();
            int read = raw.ReadAtLeast(buffer, size, false);
            if (read == 0 || !SHA256.HashData(buffer.AsSpan(0,read)).AsSpan().SequenceEqual(Convert.FromBase64String((string?)block.Attribute("Hash") ?? "")))
                throw new InvalidDataException("External WU block mismatch at " + count);
            fileId.AppendData(buffer,0,read); count++;
        }
        if (count == 0 || raw.ReadByte() != -1 || !fileId.GetHashAndReset().AsSpan().SequenceEqual(Convert.FromBase64String((string?)table.Attribute("FileId") ?? "")))
            throw new InvalidDataException("External WU block count, file length or FileId mismatch.");
        raw.Position = 0; return count;
    }

    internal static PackageCheck Verify(FileStream file, PayloadOptions options, RevisionId? revision,
        PackageIdentityInfo? expected, CancellationToken token)
    {
        string hash = Digest(file,token);
        var shape = Inspect(file,file.Name);
        var errors = new List<string>();
        bool r1 = revision == ApplicationCatalog.Content;
        if (options.Sha256 != null && !ApplicationCatalog.Equal(options.Sha256,hash)) errors.Add("Owner-supplied SHA-256 mismatch.");
        if (options.Size != null && options.Size != file.Length) errors.Add("Owner-supplied byte length mismatch.");
        if (r1 && (hash != R1Sha256 || file.Length != R1Size || shape.Identity?.Family != ApplicationCatalog.Family ||
            shape.Identity.Version != ApplicationCatalog.R1Version || shape.Kind != "Bundle")) errors.Add("R1 identity, length or original archive SHA-256 mismatch.");
        if (expected != null && (!ApplicationCatalog.Equal(expected.Family,shape.Identity?.Family) || expected.Version != shape.Identity?.Version ||
            shape.Kind != "Bundle" && (!ApplicationCatalog.Equal(expected.Architecture,shape.Identity?.Architecture ?? "neutral") ||
            !ApplicationCatalog.Equal(expected.ResourceId,shape.Identity?.ResourceId ?? "")))) errors.Add("Manifest identity differs from the selected WUA package full name.");
        if (shape.Identity == null) errors.Add("This file is not a complete AppX/MSIX package or bundle: " + shape.Kind);
        if (!shape.InternalBlockMap) errors.Add("Missing internal AppxBlockMap.xml.");
        if (!shape.SignaturePresent) errors.Add("Missing AppxSignature.p7x.");
        ArchiveIntegrity? integrity = null;
        if (shape.InternalBlockMap)
        {
            try { integrity = PackageBlockMap.Verify(file,token); }
            catch (Exception e) when (e is InvalidDataException or IOException or FormatException or XmlException or ArgumentException)
            { errors.Add(e.Message); }
        }
        int? verifiedBlocks = null;
        string? mapDigest = null;
        if (options.BlockMap is {} map)
        {
            try
            {
                using var mapLease = Open(map);
                mapDigest = Digest(mapLease,token);
                verifiedBlocks = VerifyBlocks(file, ExternalMap(map), token);
            }
            catch (Exception e) when (e is IOException or InvalidDataException or FormatException or XmlException)
            { errors.Add(e.Message); }
        }
        file.Position = 0;
        int? trust = shape.SignaturePresent ? PackageTrust.Verify(file) : null;
        if (trust is not null and not 0) errors.Add($"Windows package trust failed (0x{trust:X8}).");
        return new(Path.GetFileName(file.Name),file.Length,hash,shape,options.Sha256 ?? (r1 ? R1Sha256 : null),
            options.Size ?? (r1 ? R1Size : null),r1 ? "R1 exact DCAT content revision" : options.Sha256 != null || options.Size != null ? "Caller" : null,
            verifiedBlocks, "WinVerifyTrust / Authenticode, cache-only chain retrieval",trust,[.. errors]) { Integrity = integrity, ExternalMapSha256 = mapDigest };
    }
}
