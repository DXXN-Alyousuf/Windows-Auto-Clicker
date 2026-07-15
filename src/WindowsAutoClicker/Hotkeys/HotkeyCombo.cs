using System.Text;
using System.Windows.Forms;

namespace WindowsAutoClicker.Hotkeys;

/// <summary>
/// Values deliberately match the Win32 MOD_ALT/MOD_CONTROL/MOD_SHIFT/MOD_WIN constants exactly,
/// so a ModifierKeys value can be passed straight into RegisterHotKey's fsModifiers parameter.
/// </summary>
[Flags]
public enum ModifierKeys
{
    None = 0,
    Alt = 0x0001,
    Control = 0x0002,
    Shift = 0x0004,
    Win = 0x0008
}

public sealed record HotkeyCombo(Keys Key, ModifierKeys Modifiers)
{
    public override string ToString()
    {
        var sb = new StringBuilder();
        if (Modifiers.HasFlag(ModifierKeys.Control)) sb.Append("Ctrl+");
        if (Modifiers.HasFlag(ModifierKeys.Alt)) sb.Append("Alt+");
        if (Modifiers.HasFlag(ModifierKeys.Shift)) sb.Append("Shift+");
        if (Modifiers.HasFlag(ModifierKeys.Win)) sb.Append("Win+");
        sb.Append(Key);
        return sb.ToString();
    }
}
