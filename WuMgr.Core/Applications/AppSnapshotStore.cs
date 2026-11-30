using System.Text.Json;
using WuMgr.Core.Management;

namespace WuMgr.Core.Applications;

// One latest successful (possibly partial) observation per provider and caller. A failed search leaves the old graph intact.
internal sealed class AppSnapshotStore<T>(string directory, string name, string sid) where T : class
{
    private sealed record FileRecord(int Version, Guid Generation, string Sid, T Value);
    private string FilePath => Path.Combine(directory, name);
    internal (Guid? Generation, T? Value) Read()
    {
        try
        {
            using var f = new FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
            var record = JsonSerializer.Deserialize<FileRecord>(f, OutputFormat.Json);
            if (record is not { Version: 1, Value: not null } || record.Sid != sid || record.Generation == Guid.Empty)
                throw new InvalidDataException("Invalid application snapshot or caller SID.");
            return (record.Generation, record.Value);
        }
        catch (FileNotFoundException) { return (null, null); }
        catch (DirectoryNotFoundException) { return (null, null); }
    }

    internal void Save(T value, Guid? expected)
    {
        Directory.CreateDirectory(directory);
        using var lease = new FileStream(FilePath + ".lock", FileMode.OpenOrCreate, FileAccess.Write, FileShare.None);
        if (Read().Generation != expected) throw new IOException("A newer application snapshot was saved by another session.");
        string temp = FilePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var f = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(f, new FileRecord(1, Guid.NewGuid(), sid, value), OutputFormat.Json);
                f.Flush(true);
            }
            File.Move(temp, FilePath, true);
        }
        finally { File.Delete(temp); }
    }
}
