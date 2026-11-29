using System.Collections.Immutable;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace WuMgr.Core;

internal sealed record CacheRead(Inventory Inventory, string? Version);

internal sealed class InventoryCache(string directory)
{
    private readonly string path = Path.Combine(directory, "inventory.v1.json");
    private sealed record Document(int Version, Inventory Inventory);

    internal CacheRead Read(Encoding legacyEncoding, CultureInfo culture)
    {
        if (File.Exists(path))
        {
            using var stream = OpenInventory();
            using var buffer = new MemoryStream();
            stream.CopyTo(buffer);
            var bytes = buffer.ToArray();
            var doc = JsonSerializer.Deserialize<Document>(bytes);
            if (doc is not { Version: 1, Inventory: not null } || doc.Inventory.Offers.IsDefault || doc.Inventory.History.IsDefault)
                throw new InvalidDataException("Invalid inventory cache.");
            return new(doc.Inventory, Convert.ToHexString(SHA256.HashData(bytes)));
        }
        var oldPath = Path.Combine(directory, "updates.ini");
        if (!File.Exists(oldPath)) return new(Inventory.Empty, null);
        using var reader = new StreamReader(oldPath, legacyEncoding, detectEncodingFromByteOrderMarks: true);
        return new(Import(reader, culture), null);
    }

    private FileStream OpenInventory() => new(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);

    internal string? Version()
    {
        if (!File.Exists(path)) return null;
        using var stream = OpenInventory();
        return Convert.ToHexString(SHA256.HashData(stream));
    }

    internal string Write(Inventory snapshot, string? expectedVersion)
    {
        Directory.CreateDirectory(directory);
        using var lease = new FileStream(path + ".lock", FileMode.OpenOrCreate, FileAccess.Write, FileShare.None);
        if (Version() != expectedVersion) throw new IOException("Another writer changed the inventory cache.");
        var bytes = JsonSerializer.SerializeToUtf8Bytes(new Document(1, snapshot));
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                file.Write(bytes);
                file.Flush(flushToDisk: true);
            }
            File.Move(temp, path, overwrite: true);
        }
        finally { File.Delete(temp); }
        return Convert.ToHexString(SHA256.HashData(bytes));
    }

    internal static Inventory Import(TextReader reader, CultureInfo culture)
    {
        var offers = ImmutableArray.CreateBuilder<MsUpdate>();
        var history = ImmutableArray.CreateBuilder<MsUpdate>();
        var fields = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        string? section = null;
        void Add()
        {
            if (section == null) return;
            string Get(string key) => fields.GetValueOrDefault(key, "");
            int Number(string key) => int.TryParse(Get(key), out var n) ? n : 0;
            var state = (MsUpdate.UpdateState)Number("State");
            if (state is < MsUpdate.UpdateState.Pending or > MsUpdate.UpdateState.History) return;
            DateTime.TryParse(Get("Date"), culture, DateTimeStyles.AllowWhiteSpaces, out var date);
            if (!decimal.TryParse(Get("Size"), NumberStyles.Float, culture, out var size))
                decimal.TryParse(Get("Size"), NumberStyles.Float, CultureInfo.InvariantCulture, out size);
            var row = new MsUpdate { KB = section, UUID = Get("UUID"), Title = Get("Title"), Description = Get("Info"),
                State = state, Attributes = Number("Attributes"), Category = Get("Category"), Date = date, Size = size,
                ApplicationID = Get("ApplicationID"), SupportUrl = Get("SupportUrl"), ResultCode = Number("ResultCode"),
                HResult = Number("HResult"), Downloads = [.. Get("Downloads").Split('|', StringSplitOptions.RemoveEmptyEntries)] };
            (state == MsUpdate.UpdateState.History ? history : offers).Add(row);
        }
        while (reader.ReadLine() is { } line)
        {
            line = line.Trim();
            if (line.Length == 0 || line[0] is ';' or '#') continue;
            if (line[0] == '[' && line[^1] == ']') { Add(); section = line[1..^1].Trim(); fields.Clear(); continue; }
            int split = line.IndexOf('=');
            if (section != null && split > 0) fields[line[..split].Trim()] = line[(split+1)..].Trim();
        }
        Add();
        return new(offers.ToImmutable(), history.ToImmutable());
    }
}
