using System.Windows.Forms;
using WindowsAutoClicker.Hotkeys;

namespace WindowsAutoClicker.Models;

public enum ClickerMode
{
    Mouse,
    Keyboard
}

public enum MouseButtonKind
{
    Left,
    Right,
    Middle
}

public enum ClickKind
{
    Single,
    Double
}

public enum ActionType
{
    Repeat,
    Hold
}

public sealed class ClickerSettings
{
    public string TabId { get; set; } = Guid.NewGuid().ToString("N");
    public string TabName { get; set; } = "Clicker 1";
    public ClickerMode Mode { get; set; } = ClickerMode.Mouse;
    public MouseButtonKind MouseButton { get; set; } = MouseButtonKind.Left;
    public ClickKind ClickType { get; set; } = ClickKind.Single;
    public Keys KeyboardKey { get; set; } = Keys.None;
    public ActionType ActionType { get; set; } = ActionType.Repeat;
    public double IntervalSeconds { get; set; } = 0.1;
    public HotkeyCombo? Hotkey { get; set; }
}
