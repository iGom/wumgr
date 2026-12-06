using System.Runtime.InteropServices;

namespace WuMgr.Core.Applications;

// The same walker handles the COM graph and the captured R1 topology in managed tests.
internal static class BundleGraph
{
    internal static DcatGraph Read<T>(IEnumerable<T> offers, Func<T, RevisionId> identity,
        Func<T, RevisionId, OfferMetadata> project, Func<T, IEnumerable<T>> children,
        string sid, DcatPlan plan, List<AppIssue> issues, CancellationToken token,
        IProgress<UpdateProgress>? progress = null)
    {
        var roots = new HashSet<RevisionId>();
        var edges = new HashSet<BundleEdge>();
        var nodes = new Dictionary<RevisionId, CatalogNode>();
        var active = new HashSet<RevisionId>();
        var stack = new Stack<(RevisionId? Parent, IEnumerator<T> Items)>();
        stack.Push((null, offers.GetEnumerator()));
        void Finish()
        {
            var frame = stack.Pop();
            frame.Items.Dispose();
            if (frame.Parent is {} parent) active.Remove(parent);
        }
        try
        {
            while (stack.TryPeek(out var frame))
            {
                token.ThrowIfCancellationRequested();
                T item;
                try
                {
                    if (!frame.Items.MoveNext()) { Finish(); continue; }
                    item = frame.Items.Current;
                }
                catch (Exception e) when (WuaProjection.ReadError(e)) { issues.Add(new("BundledUpdates", e.Message, e.HResult, frame.Parent)); Finish(); continue; }
                RevisionId id;
                try { id = identity(item); }
                catch (Exception e) when (WuaProjection.ReadError(e) || e is FormatException or InvalidDataException)
                { issues.Add(new("UpdateIdentity", e.Message, e.HResult, frame.Parent)); continue; }
                if (frame.Parent is {} parent) edges.Add(new(parent, id)); else roots.Add(id);
                if (active.Contains(id)) { issues.Add(new("BundledUpdates", "Cycle in the catalog graph.", Update: id)); continue; }
                if (nodes.ContainsKey(id)) continue;
                nodes.Add(id, new(id, project(item, id)));
                if (nodes.Count % 32 == 1) progress?.Report(new(0,-1,nodes.Count,-1,"DCAT · " + nodes[id].Metadata.Title));
                try
                {
                    var iterator = children(item).GetEnumerator();
                    active.Add(id);
                    stack.Push((id, iterator));
                }
                catch (Exception e) when (WuaProjection.ReadError(e)) { issues.Add(new("BundledUpdates",e.Message,e.HResult,id)); }
            }
        }
        finally { while (stack.Count > 0) Finish(); }
        return new(sid, DateTimeOffset.UtcNow, plan, [.. roots], [.. nodes.Values], [.. edges], [.. issues]);
    }
}
