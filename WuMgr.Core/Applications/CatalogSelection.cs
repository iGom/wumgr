namespace WuMgr.Core.Applications;

public sealed record GraphCounts(int Roots, int Nodes, int Edges);

// Search lists direct matches. The graph also shows their reachable dependency branches.
internal static class CatalogSelection
{
    internal static CatalogReport Focus(CatalogReport raw)
    {
        if (!raw.Selector.HasSelector) return raw;
        var selector = raw.Selector;
        var byId = raw.Nodes.ToDictionary(n => n.Id);
        var children = raw.Edges.ToLookup(e => e.Parent, e => e.Child);
        var parents = raw.Edges.ToLookup(e => e.Child, e => e.Parent);
        var direct = raw.DirectMatches.ToHashSet();
        var keep = new HashSet<string>(direct);
        var stack = new Stack<string>(direct);
        while (stack.TryPop(out var id))
            foreach (var child in children[id]) if (keep.Add(child)) stack.Push(child);

        // Old/incomplete catalogs can have an unlabelled container above a PFN match. Include its
        // path but do not walk back from shared dependencies into another product's install root.
        var entryCandidates = new HashSet<string>(direct);
        if (selector.Pfn != null || selector.ProductId != null)
        {
            var visited = new HashSet<string>(direct);
            stack = new(direct);
            while (stack.TryPop(out var id))
                foreach (var up in parents[id])
                {
                    var parent = byId[up];
                    bool unidentified = parent.ProductId == null && parent.Family == null;
                    if (!visited.Add(up) || !unidentified && !direct.Contains(up)) continue;
                    entryCandidates.Add(up);
                    keep.Add(up);
                    stack.Push(up);
                }
        }
        var roots = selector.UpdateId != null ? raw.DirectMatches : raw.Roots.Where(entryCandidates.Contains)
            .Concat(raw.DirectMatches.Where(k => !parents[k].Any(keep.Contains))).Distinct().ToArray();
        // A selected cycle may have no WUA root or parentless node.
        if (roots.Length == 0 && direct.Count > 0) roots = raw.DirectMatches;
        return raw with { Roots = roots, Nodes = raw.Nodes.Where(n => keep.Contains(n.Id)).ToArray(),
            Edges = raw.Edges.Where(e => keep.Contains(e.Parent) && keep.Contains(e.Child)).ToArray() };
    }

    internal static bool Matches(AppOffer n, DcatOptions s)
    {
        if (s.UpdateId is {} id) return n.Revision.UpdateId == id && (s.Revision == null || n.Revision.Revision == s.Revision);
        if (s.Pfn != null) return ApplicationCatalog.Equal(n.Family, s.Pfn);
        if (s.ProductId != null) return ApplicationCatalog.Equal(n.ProductId, s.ProductId);
        return s.Categories.Length == 0 || n.Metadata.Categories.Any(c => s.Categories.Contains(c.Id));
    }
}
