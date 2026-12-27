using System.Drawing;
using System.Windows.Forms;
using WindowsAutoClicker.Config;
using WindowsAutoClicker.Core;
using WindowsAutoClicker.Hotkeys;
using WindowsAutoClicker.Input;
using WindowsAutoClicker.Models;

namespace WindowsAutoClicker;

internal sealed class MainForm : Form
{
    private readonly TabControl _tabControl;
    private readonly HotkeyManager _hotkeyManager;
    private readonly KeyCapture _keyCapture = new();
    private readonly Dictionary<string, ClickerTabPage> _tabsById = new();

    public MainForm()
    {
        Text = "Windows Auto Clicker";
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(520, 480);
        Size = new Size(540, 520);

        var toolbar = new Panel { Dock = DockStyle.Top, Height = 40 };
        var btnAdd = new Button { Text = "Add Clicker", Location = new Point(8, 6), Width = 110 };
        var btnRemove = new Button { Text = "Remove Clicker", Location = new Point(126, 6), Width = 120 };
        btnAdd.Click += (_, _) => AddTab(new ClickerSettings());
        btnRemove.Click += (_, _) => RemoveCurrentTab();
        toolbar.Controls.AddRange(new Control[] { btnAdd, btnRemove });

        _tabControl = new TabControl { Dock = DockStyle.Fill };
        _tabControl.SelectedIndexChanged += (_, _) => _keyCapture.Cancel();

        Controls.Add(_tabControl);
        Controls.Add(toolbar);

        // Accessing Handle forces window creation now, so RegisterHotKey has a valid target
        // as soon as the user sets the first hotkey (no need to wait for OnLoad/Shown).
        _hotkeyManager = new HotkeyManager(Handle);
        _hotkeyManager.HotkeyPressed += OnHotkeyPressed;
        _keyCapture.Started += _hotkeyManager.Suspend;
        _keyCapture.Ended += _hotkeyManager.Resume;

        // Layout coordinates above are for 96 DPI; scale them for 125%, 150% and so on.
        float scale = DeviceDpi / 96f;
        toolbar.Scale(new SizeF(scale, scale));
        MinimumSize = new Size((int)(520 * scale), (int)(480 * scale));
        Size = new Size((int)(540 * scale), (int)(520 * scale));
    }

    /// <summary>Hotkeys are off during a capture, so never leave one pending in the background.</summary>
    protected override void OnDeactivate(EventArgs e)
    {
        _keyCapture.Cancel();
        base.OnDeactivate(e);
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);

        // Raises Windows' global timer resolution from ~15.6ms to ~1ms so ClickerEngine's
        // Thread.Sleep calls can hit the 0.01s interval floor accurately.
        NativeMethods.TimeBeginPeriod(1);
        // Windows 11 otherwise ignores that request while the window is minimized.
        NativeMethods.KeepTimerResolutionWhenMinimized();

        var config = ConfigStore.Load();
        if (config.Clickers.Count == 0)
        {
            AddTab(new ClickerSettings { TabName = "Clicker 1" });
        }
        else
        {
            foreach (var settings in config.Clickers)
                AddTab(settings, isRestoring: true);
        }
    }

    private void AddTab(ClickerSettings settings, bool isRestoring = false)
    {
        if (!isRestoring)
        {
            // Lowest unused number, so names never repeat after a removal and relaunch.
            int number = 1;
            while (_tabsById.Values.Any(p => p.Settings.TabName == $"Clicker {number}")) number++;
            settings.TabName = $"Clicker {number}";
        }

        var page = new ClickerTabPage(settings, _hotkeyManager, _keyCapture);
        float scale = DeviceDpi / 96f;
        page.Scale(new SizeF(scale, scale));
        _tabsById[settings.TabId] = page;
        _tabControl.TabPages.Add(page);
        _tabControl.SelectedTab = page;

        if (isRestoring && settings.Hotkey is { } combo)
        {
            try
            {
                _hotkeyManager.Bind(settings.TabId, combo);
            }
            catch (InvalidOperationException)
            {
                // Another application owns the combo right now; don't block startup.
                page.ShowHotkeyUnavailable();
            }
        }
    }

    private void RemoveCurrentTab()
    {
        if (_tabControl.SelectedTab is not ClickerTabPage page) return;
        if (_tabControl.TabPages.Count <= 1)
        {
            MessageBox.Show("At least one clicker tab is required.", "Cannot remove",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        _keyCapture.Cancel();
        page.Detach();
        _tabsById.Remove(page.Settings.TabId);
        _tabControl.TabPages.Remove(page);
        page.Dispose();
    }

    /// <summary>Implements the shared-hotkey group toggle: if any tab bound to this combo
    /// is currently off, turn the whole group on; only turn the whole group off once every
    /// bound tab is already on. Tabs never toggle independently of their hotkey group.</summary>
    private void OnHotkeyPressed(HotkeyCombo combo, IReadOnlyList<string> tabIds)
    {
        var pages = tabIds
            .Where(_tabsById.ContainsKey)
            .Select(id => _tabsById[id])
            .ToList();
        if (pages.Count == 0) return;

        bool turnOn = pages.Any(p => !p.Engine.IsRunning);
        foreach (var page in pages)
        {
            if (turnOn && !page.Engine.IsRunning) page.Start();
            else if (!turnOn && page.Engine.IsRunning) page.Engine.Stop();
        }
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == NativeMethods.WM_HOTKEY)
            _hotkeyManager.HandleMessage(m.WParam.ToInt32());

        base.WndProc(ref m);
    }

    /// <summary>Earliest WinForms key-routing hook: catches every key (letters, digits,
    /// function keys, arrows, Tab, Alt combos) before dialog/control navigation can
    /// intercept it, so key/hotkey capture works no matter which control has focus.</summary>
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (_keyCapture.TryHandleCmdKey(keyData)) return true;
        return base.ProcessCmdKey(ref msg, keyData);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        _keyCapture.Cancel();
        var config = new AppConfig();
        foreach (var page in _tabControl.TabPages.OfType<ClickerTabPage>())
        {
            page.Engine.Stop();
            page.CommitEdits();
            config.Clickers.Add(page.Settings);
        }
        ConfigStore.Save(config);

        _hotkeyManager.Dispose();
        NativeMethods.TimeEndPeriod(1);

        base.OnFormClosing(e);
    }
}
