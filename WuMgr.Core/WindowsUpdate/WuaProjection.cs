using System.Collections.Immutable;
using System.Runtime.InteropServices;

namespace WuMgr.Core;

public sealed record WuaPropertyIssue(string Property, string Service, string Scope, Guid? UpdateId, int? Revision,
    int Index, int HResult, string ExceptionType);

internal sealed class WuaProjection(string source, string scope, int index, List<WuaPropertyIssue> all)
{
    private readonly List<WuaPropertyIssue> issues = [];
    internal UpdateIdentity? Key { get; private set; }
    internal MsUpdate.UpdateAttr Flags { get; private set; }
    internal MsUpdate.UpdateAttr Unknown { get; private set; }

    // E_INVALIDARG is mapped to ArgumentException by CLR. Match only at a native getter boundary.
    internal static bool ReadError(Exception e) => e is COMException or UnauthorizedAccessException ||
        e is ArgumentException && e.HResult == unchecked((int)0x80070057);

    private void Issue(string property, Exception e)
    {
        var issue = new WuaPropertyIssue(property, source, scope, Key?.UpdateId, Key?.Revision, index, e.HResult, e.GetType().Name);
        issues.Add(issue);
        all.Add(issue);
    }

    internal T Get<T>(string property, Func<T> read, T fallback)
    {
        try { return read(); }
        catch (Exception e) when (ReadError(e)) { Issue(property, e); return fallback; }
    }

    internal void Flag(string property, MsUpdate.UpdateAttr flag, Func<bool> read)
    {
        bool? value = Get<bool?>(property, () => read(), null);
        if (value == true) Flags |= flag;
        if (value == null) Unknown |= flag;
    }

    internal static ImmutableArray<MsUpdate> Collect<T>(int count, Func<int,T> itemAt, Func<T,UpdateIdentity> identify,
        Func<T,WuaProjection,MsUpdate> project, string source, string scope, List<WuaPropertyIssue> issues,
        IDictionary<UpdateIdentity,T> live, CancellationToken token)
    {
        var offers = ImmutableArray.CreateBuilder<MsUpdate>();
        for (int i = 0; i < count; i++)
        {
            token.ThrowIfCancellationRequested();
            var reader = new WuaProjection(source,scope,i,issues);
            T item;
            try { item = itemAt(i); }
            catch (Exception e) when (ReadError(e)) { reader.Issue("Updates.Item",e); continue; }
            UpdateIdentity key;
            try
            {
                key = identify(item);
                if (key.UpdateId == Guid.Empty || key.Revision < 0) throw new FormatException("Invalid WUA revision identity.");
            }
            catch (Exception e) when (ReadError(e) || e is FormatException) { reader.Issue("Identity",e); continue; }
            if (live.ContainsKey(key)) continue;
            reader.Key = key;
            var offer = project(item,reader) with { Identity=key, Attributes=(int)reader.Flags, UnknownAttributes=(int)reader.Unknown,
                MetadataIssues=[..reader.issues] };
            live.Add(key,item);
            offers.Add(offer with { State=offer.ObservedState() });
        }
        return offers.ToImmutable();
    }
}
