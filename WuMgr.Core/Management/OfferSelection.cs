namespace WuMgr.Core.Management;
// Selection follows complete offer identities when a table is filtered, sorted or switched.
public sealed class OfferSelection
{
    private readonly Dictionary<string, ViewRow> rows = new(StringComparer.Ordinal);
    public int Count => rows.Count;
    public IEnumerable<string> Ids => rows.Keys;

    public bool Contains(string id) => rows.ContainsKey(id);
    public string Title(string id) => rows.TryGetValue(id, out var row) ? row.Title : id;
    public void Add(ViewRow row)
    {
        if (row.Update?.Identity is { } key && row.Id == OfferKey.Format(key))
            rows[row.Id] = row;
    }

    public void Toggle(ViewRow row)
    {
        if (!rows.Remove(row.Id))
            Add(row);
    }

    public void Clear() => rows.Clear();
}
