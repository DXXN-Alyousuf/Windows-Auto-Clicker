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
    private int _tabCounter;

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

        Controls.Add(_tabControl);
        Controls.Add(toolbar);

        // Accessing Handle forces window creation now, so RegisterHotKey has a valid target
        // as soon as the user sets the first hotkey (no need to wait for OnLoad/Shown).
        _hotkeyManager = new HotkeyManager(Handle);
        _hotkeyManager.HotkeyPressed += OnHotkeyPressed;
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);

        // Raises Windows' global timer resolution from ~15.6ms to ~1ms so ClickerEngine's
        // Thread.Sleep calls can hit the 0.01s interval floor accurately.
        NativeMethods.TimeBeginPeriod(1);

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
        _tabCounter++;
        if (!isRestoring)
            settings.TabName = $"Clicker {_tabCounter}";

        var page = new ClickerTabPage(settings, _hotkeyManager, _keyCapture);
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
                // Combo is now owned by another application since last run; drop it
                // rather than block startup.
                settings.Hotkey = null;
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
        var engines = tabIds
            .Where(_tabsById.ContainsKey)
            .Select(id => _tabsById[id].Engine)
            .ToList();
        if (engines.Count == 0) return;

        bool turnOn = engines.Any(e => !e.IsRunning);
        foreach (var engine in engines)
        {
            if (turnOn && !engine.IsRunning) engine.Start();
            else if (!turnOn && engine.IsRunning) engine.Stop();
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
        var config = new AppConfig();
        foreach (var page in _tabsById.Values)
        {
            page.Engine.Stop();
            config.Clickers.Add(page.Settings);
        }
        ConfigStore.Save(config);

        _hotkeyManager.Dispose();
        NativeMethods.TimeEndPeriod(1);

        base.OnFormClosing(e);
    }
}
