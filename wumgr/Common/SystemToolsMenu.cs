using System.ComponentModel;
using System.Runtime.InteropServices;

namespace wumgr;

// A ToolStrip uses managed drop-down windows. Mirror its commands into the
// system menu so the tray and Alt+Space invoke the same handlers.
internal sealed class SystemToolsMenu
{
    private const uint ByPosition = 0x400, Popup = 0x10, Separator = 0x800;
    private const int AboutId = 0x100;
    private nint toolsPopup;
    private ToolStripMenuItem? tools;
    private ToolStripMenuItem? about;
    private readonly Dictionary<int, ToolStripMenuItem> commands = new();

    internal void Attach(nint window, ToolStripMenuItem toolsItem, ToolStripMenuItem aboutItem)
    {
        tools = toolsItem;
        about = aboutItem;
        commands.Clear();
        nint menu = GetSystemMenu(window, false);
        toolsPopup = CreatePopupMenu();
        Check(toolsPopup != 0);
        Check(InsertMenuW(menu, 5, ByPosition | Separator, 0, null));
        Check(InsertMenuW(menu, 6, ByPosition | Popup, (nuint)toolsPopup, tools.Text));
        Check(InsertMenuW(menu, 7, ByPosition, AboutId, about.Text));
        // Windows owns the attached popup and destroys it with the window.
    }

    internal bool HandleMessage(Message message)
    {
        if (tools == null)
            return false;
        if (message.Msg == 0x117 && message.WParam == toolsPopup) // WM_INITMENUPOPUP
        {
            while (GetMenuItemCount(toolsPopup) > 0)
                Check(DeleteMenu(toolsPopup, 0, ByPosition));
            commands.Clear();
            AddItems(toolsPopup, tools.DropDownItems);
        }
        if (message.Msg != 0x112) // WM_SYSCOMMAND
            return false;
        int id = (int)(message.WParam & 0xfff0);
        if (id == AboutId)
            about!.PerformClick();
        else if (commands.TryGetValue(id, out var item))
            item.PerformClick();
        else
            return false;
        return true;
    }

    private void AddItems(nint parent, ToolStripItemCollection items)
    {
        foreach (ToolStripItem entry in items)
        {
            if (entry is not ToolStripMenuItem item)
            {
                Check(AppendMenuW(parent, Separator, 0, null));
                continue;
            }
            uint flags = (item.Checked ? 8u : 0u) | (item.Enabled ? 0u : 1u);
            if (item.HasDropDownItems)
            {
                nint child = CreatePopupMenu();
                Check(child != 0);
                Check(AppendMenuW(parent, flags | Popup, (nuint)child, item.Text));
                AddItems(child, item.DropDownItems);
                continue;
            }
            int id = AboutId + 16 * (commands.Count + 1);
            if (id >= 0xf000) // Remaining command IDs belong to Windows.
                continue;
            commands.Add(id, item);
            Check(AppendMenuW(parent, flags, (nuint)id, item.Text));
        }
    }

    private static void Check(bool success)
    {
        if (!success) throw new Win32Exception(Marshal.GetLastWin32Error());
    }

    [DllImport("user32.dll")] private static extern nint GetSystemMenu(nint window, bool revert);
    [DllImport("user32.dll", SetLastError = true)] private static extern nint CreatePopupMenu();
    [DllImport("user32.dll")] private static extern int GetMenuItemCount(nint menu);
    [DllImport("user32.dll", SetLastError = true)] private static extern bool DeleteMenu(nint menu, uint position, uint flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    private static extern bool InsertMenuW(nint menu, uint pos, uint flags, nuint idOrPopup, string? text);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    private static extern bool AppendMenuW(nint menu, uint flags, nuint idOrPopup, string? text);
}
