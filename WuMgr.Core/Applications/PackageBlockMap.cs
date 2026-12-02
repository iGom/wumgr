using System.IO.Compression;
using System.Security.Cryptography;
using System.Xml.Linq;

namespace WuMgr.Core.Applications;

internal sealed record ArchiveIntegrity(int ZipEntries, int MappedFiles, int InternalBlocks);

internal static class PackageBlockMap
{
    private static readonly uint[] CrcTable = Enumerable.Range(0,256).Select(i =>
    {
        uint crc = (uint)i;
        for (int j=0;j<8;j++) crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xedb88320U : crc >> 1;
        return crc;
    }).ToArray();

    internal static string Canonical(string raw, bool zip)
    {
        var segments = raw.Replace('\\','/').Split('/');
        for (int i = 0; i < segments.Length; i++)
        {
            string part = segments[i];
            if (zip)
            {
                for (int j = 0; j < part.Length; j++)
                    if (part[j] == '%' && (j + 2 >= part.Length || !Uri.IsHexDigit(part[++j]) || !Uri.IsHexDigit(part[++j])))
                        throw new InvalidDataException("Invalid percent encoding in ZIP entry " + raw);
                part = Uri.UnescapeDataString(part);
            }
            if (part is "" or "." or ".." || part.IndexOfAny(['/', '\\', ':']) >= 0 || part.Any(char.IsControl))
                throw new InvalidDataException("Unsafe package path " + raw);
            segments[i] = part;
        }
        return string.Join('/',segments);
    }

    internal static ArchiveIntegrity Verify(Stream file, CancellationToken token)
    {
        file.Position = 0;
        using var zip = new ZipArchive(file,ZipArchiveMode.Read,true);
        var entries = new Dictionary<string, ZipArchiveEntry>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in zip.Entries)
        {
            string name = Canonical(entry.FullName,true);
            if (!entries.TryAdd(name,entry))
                throw new InvalidDataException($"Ambiguous ZIP entries {entries[name].FullName} and {entry.FullName} map to {name}.");
        }
        using var stream = entries["AppxBlockMap.xml"].Open();
        var root = PackageInspection.Xml(stream).Root ?? throw new InvalidDataException("Empty internal block map.");
        XNamespace ns = "http://schemas.microsoft.com/appx/2010/blockmap";
        if (root.Name != ns+"BlockMap") throw new InvalidDataException("Unrecognized internal block map.");
        var algorithm = (string?)root.Attribute("HashMethod") switch
        {
            "http://www.w3.org/2001/04/xmlenc#sha256" => HashAlgorithmName.SHA256,
            "http://www.w3.org/2001/04/xmldsig-more#sha384" => HashAlgorithmName.SHA384,
            "http://www.w3.org/2001/04/xmlenc#sha512" => HashAlgorithmName.SHA512,
            _ => throw new InvalidDataException("Unsupported internal block-map digest.")
        };
        var mapped = new Dictionary<string,XElement>(StringComparer.OrdinalIgnoreCase);
        foreach (var element in root.Elements(ns+"File"))
        {
            string raw = (string?)element.Attribute("Name") ?? "";
            string name = Canonical(raw,false);
            if (!entries.ContainsKey(name)) throw new InvalidDataException($"Missing ZIP entry for BlockMap file {raw} ({name}).");
            if (!mapped.TryAdd(name,element)) throw new InvalidDataException("Duplicate BlockMap file " + raw);
        }
        if (mapped.Count == 0) throw new InvalidDataException("Empty internal block map.");
        byte[] buffer = new byte[65536];
        int blocks = 0;
        foreach (var (name,entry) in entries)
        {
            token.ThrowIfCancellationRequested();
            mapped.TryGetValue(name,out var map);
            if (map != null && (!long.TryParse((string?)map.Attribute("Size"),out long size) || size != entry.Length))
                throw new InvalidDataException("Internal block-map size mismatch: " + name);
            var expected = map?.Elements(ns+"Block").ToArray() ?? [];
            var whole = map?.Elements().SingleOrDefault(e => e.Name.LocalName == "FileHash");
            using var wholeHash = whole == null ? null : IncrementalHash.CreateHash(algorithm);
            using var data = entry.Open();
            long length = 0;
            int index = 0;
            uint crc = uint.MaxValue;
            int read;
            while ((read = data.ReadAtLeast(buffer,buffer.Length,false)) != 0)
            {
                token.ThrowIfCancellationRequested();
                length += read;
                if (length > entry.Length) throw new InvalidDataException("ZIP length mismatch: " + name);
                foreach (byte b in buffer.AsSpan(0,read)) crc = CrcTable[(byte)(crc ^ b)] ^ (crc >> 8);
                wholeHash?.AppendData(buffer,0,read);
                if (map != null && (expected.Length != 0 || whole == null))
                {
                    if (index >= expected.Length || !CryptographicOperations.HashData(algorithm,buffer.AsSpan(0,read)).AsSpan()
                        .SequenceEqual(Convert.FromBase64String((string?)expected[index].Attribute("Hash") ?? "")))
                        throw new InvalidDataException($"Internal block mismatch: {name} block {index}.");
                    index++; blocks++;
                }
            }
            if (length != entry.Length || ~crc != entry.Crc32 || index != expected.Length)
                throw new InvalidDataException("ZIP CRC, length or internal block count mismatch: " + name);
            if (wholeHash != null && !wholeHash.GetHashAndReset().AsSpan().SequenceEqual(Convert.FromBase64String((string?)whole!.Attribute("Hash") ?? "")))
                throw new InvalidDataException("Internal whole file hash mismatch: " + name);
        }
        return new(entries.Count,mapped.Count,blocks);
    }
}
