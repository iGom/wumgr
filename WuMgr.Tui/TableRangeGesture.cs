namespace WuMgr.Tui;

// Windows console input may attach modifiers to the press but clear them before the synthesized click.
internal sealed class TableRangeGesture
{
    private string? pressedId, completedId;
    private bool add;

    public void Press(string? id, bool shift, bool control)
    {
        pressedId = shift ? id : null;
        add = control;
        completedId = null;
    }

    public bool Tracking => pressedId != null;

    public bool Release(string? id, out bool additive)
    {
        additive = add;
        bool commit = id != null && id == pressedId;
        completedId = commit ? id : null;
        pressedId = null;
        return commit;
    }

    public bool ConsumeClick(string? id)
    {
        bool handled = id != null && completedId == id;
        completedId = null;
        return handled;
    }
}
