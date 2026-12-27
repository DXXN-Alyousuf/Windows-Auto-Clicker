using WindowsAutoClicker.Core;

namespace WindowsAutoClicker.Hotkeys;

/// <summary>
/// Registers global hotkeys via RegisterHotKey/WM_HOTKEY. Deduplicates by combo: a combo
/// shared by 2+ tabs results in exactly one OS-level registration mapped to a set of tab
/// ids, so a single key press notifies every tab bound to that combo at once. The actual
/// "turn them all on/off together" decision is made by the listener (see MainForm), not
/// here - this class only tracks registrations and delivers the tab id group.
/// </summary>
internal sealed class HotkeyManager : IDisposable
{
    private readonly IntPtr _windowHandle;
    private readonly Dictionary<HotkeyCombo, int> _comboToId = new();
    private readonly Dictionary<int, HotkeyCombo> _idToCombo = new();
    private readonly Dictionary<HotkeyCombo, HashSet<string>> _comboToTabIds = new();
    private int _nextId = 1;
    private bool _suspended;

    public event Action<HotkeyCombo, IReadOnlyList<string>>? HotkeyPressed;

    public HotkeyManager(IntPtr windowHandle)
    {
        _windowHandle = windowHandle;
    }

    /// <summary>Registers (if needed) and binds tabId to combo. Throws InvalidOperationException
    /// if combo is not yet registered by anyone and the OS refuses the registration (e.g. another
    /// application already owns it).</summary>
    public void Bind(string tabId, HotkeyCombo combo)
    {
        EnsureRegistered(combo);
        _comboToTabIds[combo].Add(tabId);
    }

    public void Unbind(string tabId, HotkeyCombo combo)
    {
        if (!_comboToTabIds.TryGetValue(combo, out var tabIds)) return;

        tabIds.Remove(tabId);
        if (tabIds.Count == 0)
        {
            if (_comboToId.TryGetValue(combo, out int id))
            {
                NativeMethods.UnregisterHotKey(_windowHandle, id);
                _idToCombo.Remove(id);
            }
            _comboToId.Remove(combo);
            _comboToTabIds.Remove(combo);
        }
    }

    /// <summary>Releases every OS registration but keeps the tab bindings. Windows delivers a
    /// registered combo as WM_HOTKEY instead of a key press, so without this a combo already
    /// bound to one tab could never be captured for a second tab.</summary>
    public void Suspend()
    {
        if (_suspended) return;
        _suspended = true;
        foreach (var id in _idToCombo.Keys)
            NativeMethods.UnregisterHotKey(_windowHandle, id);
    }

    public void Resume()
    {
        if (!_suspended) return;
        _suspended = false;
        foreach (var (id, combo) in _idToCombo)
            Register(id, combo);
    }

    private bool Register(int id, HotkeyCombo combo) => NativeMethods.RegisterHotKey(
        _windowHandle, id, (uint)combo.Modifiers | NativeMethods.MOD_NOREPEAT, (uint)combo.Key);

    /// <summary>Registers the new combo before releasing the old one, so a failed rebind
    /// (OS-level conflict) never destroys a tab's previously-working hotkey.</summary>
    public void Rebind(string tabId, HotkeyCombo? oldCombo, HotkeyCombo newCombo)
    {
        Bind(tabId, newCombo);
        if (oldCombo is { } old && old != newCombo) Unbind(tabId, old);
    }

    private void EnsureRegistered(HotkeyCombo combo)
    {
        if (_comboToId.ContainsKey(combo)) return;

        int id = _nextId++;
        if (!Register(id, combo))
        {
            throw new InvalidOperationException(
                $"Could not register hotkey \"{combo}\". It may already be in use by another application.");
        }

        _comboToId[combo] = id;
        _idToCombo[id] = combo;
        _comboToTabIds[combo] = new HashSet<string>();
    }

    /// <summary>Call from MainForm.WndProc when WM_HOTKEY arrives, passing wParam as an int id.</summary>
    public void HandleMessage(int hotkeyId)
    {
        if (!_idToCombo.TryGetValue(hotkeyId, out var combo)) return;
        if (!_comboToTabIds.TryGetValue(combo, out var tabIds) || tabIds.Count == 0) return;

        HotkeyPressed?.Invoke(combo, tabIds.ToList());
    }

    public void Dispose()
    {
        foreach (var id in _idToCombo.Keys)
            NativeMethods.UnregisterHotKey(_windowHandle, id);

        _idToCombo.Clear();
        _comboToId.Clear();
        _comboToTabIds.Clear();
    }
}
