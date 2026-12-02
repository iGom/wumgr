using System.Security.Cryptography;
using System.Text.Json;

namespace WuMgr.Core;

internal sealed record CacheRead(Inventory Inventory, string? Version);

internal sealed class InventoryCache(string directory)
{
    private readonly string path = Path.Combine(directory, "inventory.v1.json");
    private sealed record Document(int Version, Inventory Inventory);

    internal CacheRead Read()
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
        return new(Inventory.Empty,null);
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
}
