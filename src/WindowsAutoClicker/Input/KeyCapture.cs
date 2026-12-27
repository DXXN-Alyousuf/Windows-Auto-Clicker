using System.Windows.Forms;
using WindowsAutoClicker.Core;
using WindowsAutoClicker.Hotkeys;

namespace WindowsAutoClicker.Input;

/// <summary>
/// Shared "click a button, then press a key" capture mechanism for both the keyboard-mode
/// target key and hotkey combos. Must be routed through MainForm.ProcessCmdKey (not
/// KeyDown) because ProcessCmdKey is the earliest WinForms key-routing hook - Tab, Alt
/// combinations, and arrow keys would otherwise be swallowed by dialog/control navigation
/// before ever reaching a KeyDown handler.
/// </summary>
internal sealed class KeyCapture
{
    private static readonly HashSet<Keys> ModifierOnlyKeys = new()
    {
        Keys.ShiftKey, Keys.ControlKey, Keys.Menu,
        Keys.LShiftKey, Keys.RShiftKey,
        Keys.LControlKey, Keys.RControlKey,
        Keys.LMenu, Keys.RMenu,
        Keys.LWin, Keys.RWin
    };

    private Action<Keys>? _singleKeyCallback;
    private Action<HotkeyCombo>? _comboCallback;
    private Action? _onEnded;

    public event Action? Started;
    public event Action? Ended;

    public bool IsCapturing => _singleKeyCallback != null || _comboCallback != null;

    /// <summary>Keyboard-mode "Set Key": accepts the very first key pressed, including bare
    /// modifier keys (e.g. binding a "sprint" clicker to hold Shift), since only Escape is
    /// reserved to cancel.</summary>
    public void BeginCaptureSingleKey(Action<Keys> onCaptured, Action onEnded)
    {
        Cancel();
        _singleKeyCallback = onCaptured;
        _onEnded = onEnded;
        Started?.Invoke();
    }

    /// <summary>Hotkey "Set Hotkey": filters out lone modifier presses and keeps waiting
    /// until a non-modifier anchor key arrives, since RegisterHotKey requires a real VK
    /// trigger key with modifiers as separate bits.</summary>
    public void BeginCaptureCombo(Action<HotkeyCombo> onCaptured, Action onEnded)
    {
        Cancel();
        _comboCallback = onCaptured;
        _onEnded = onEnded;
        Started?.Invoke();
    }

    /// <summary>Ends any active capture, whether or not a key arrived.</summary>
    public void Cancel()
    {
        if (!IsCapturing) return;
        _singleKeyCallback = null;
        _comboCallback = null;
        var onEnded = _onEnded;
        _onEnded = null;
        onEnded?.Invoke();
        Ended?.Invoke();
    }

    /// <summary>Returns true if the key was consumed by an active capture.</summary>
    public bool TryHandleCmdKey(Keys keyData)
    {
        Keys baseKey = keyData & Keys.KeyCode;

        if (_singleKeyCallback != null)
        {
            if (baseKey == Keys.Escape)
            {
                Cancel();
                return true;
            }

            var callback = _singleKeyCallback;
            Cancel();
            callback(baseKey);
            return true;
        }

        if (_comboCallback != null)
        {
            if (baseKey == Keys.Escape)
            {
                Cancel();
                return true;
            }

            if (ModifierOnlyKeys.Contains(baseKey))
            {
                // Still waiting for a non-modifier anchor key.
                return true;
            }

            var modifiers = ModifierKeys.None;
            if ((keyData & Keys.Control) == Keys.Control) modifiers |= ModifierKeys.Control;
            if ((keyData & Keys.Alt) == Keys.Alt) modifiers |= ModifierKeys.Alt;
            if ((keyData & Keys.Shift) == Keys.Shift) modifiers |= ModifierKeys.Shift;
            if (IsWindowsKeyDown()) modifiers |= ModifierKeys.Win;

            var callback = _comboCallback;
            Cancel();
            callback(new HotkeyCombo(baseKey, modifiers));
            return true;
        }

        return false;
    }

    // The Windows key doesn't surface as a Keys.Modifiers bit in ProcessCmdKey's keyData,
    // and the OS frequently intercepts Win+key combos before the app sees them at all;
    // this is a best-effort check, documented as a known limitation in the README.
    private static bool IsWindowsKeyDown()
    {
        return (NativeMethods.GetAsyncKeyState(NativeMethods.VK_LWIN) & 0x8000) != 0
            || (NativeMethods.GetAsyncKeyState(NativeMethods.VK_RWIN) & 0x8000) != 0;
    }
}
