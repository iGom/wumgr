namespace WuMgr.Tui;

// The diagnostic retains only a prefix of a known function-key sequence.
internal sealed class OwnerSortKeySequence
{
    private static readonly (string Bytes, string Name)[] Patterns = [
        ("\u001bOQ", "SS3-Q"), ("\u001bOR", "SS3-R"), ("\u001b[12~", "CSI-12~"),
        ("\u001b[13~", "CSI-13~"), ("\u001b[1;5R", "CSI-1;5R"), ("\u001b[13;5~", "CSI-13;5~"),
        ("\u001bO1;5R", "SS3-1;5R"), ("\u001bO5R", "SS3-5R")
    ];
    private string prefix = "";

    internal static string? Identify(string sequence)
    {
        foreach (var pattern in Patterns)
            if (pattern.Bytes == sequence) return pattern.Name;
        return null;
    }

    internal string? Feed(char character)
    {
        if (character == '\u001b') { prefix = "\u001b"; return null; }
        if (prefix.Length == 0) return null;
        string candidate = prefix + character;
        prefix = "";
        foreach (var pattern in Patterns)
        {
            if (pattern.Bytes == candidate) return pattern.Name;
            if (pattern.Bytes.StartsWith(candidate, StringComparison.Ordinal)) prefix = candidate;
        }
        return null;
    }
}
