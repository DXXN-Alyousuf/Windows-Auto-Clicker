using System.Drawing;
using System.Windows.Forms;
using WindowsAutoClicker.Core;
using WindowsAutoClicker.Hotkeys;
using WindowsAutoClicker.Input;
using WindowsAutoClicker.Models;

namespace WindowsAutoClicker;

/// <summary>
/// A single clicker's full UI and behavior, built entirely in code (no designer file).
/// Owns its own ClickerEngine; MainForm only orchestrates cross-tab concerns (adding/
/// removing tabs, and the shared-hotkey group toggle).
/// </summary>
internal sealed class ClickerTabPage : TabPage
{
    // Clicking Start leaves the cursor on the button, which is now "Stop": without a delay the
    // first simulated click would stop the clicker again. Hotkey starts are instant.
    private const int ButtonStartDelayMs = 2000;

    public ClickerSettings Settings { get; }
    public ClickerEngine Engine { get; }

    private readonly HotkeyManager _hotkeyManager;
    private readonly KeyCapture _keyCapture;

    private readonly GroupBox _grpMode;
    private readonly GroupBox _grpAction;
    private readonly RadioButton _rbMouse;
    private readonly RadioButton _rbKeyboard;
    private readonly ComboBox _cmbMouseButton;
    private readonly ComboBox _cmbClickType;
    private readonly Label _lblKey;
    private readonly Button _btnSetKey;
    private readonly RadioButton _rbRepeat;
    private readonly RadioButton _rbHold;
    private readonly NumericUpDown _numInterval;
    private readonly Label _lblHotkey;
    private readonly Button _btnSetHotkey;
    private readonly Button _btnClearHotkey;
    private readonly Button _btnToggleStart;
    private readonly Label _lblStatus;

    public ClickerTabPage(ClickerSettings settings, HotkeyManager hotkeyManager, KeyCapture keyCapture)
    {
        Settings = settings;
        _hotkeyManager = hotkeyManager;
        _keyCapture = keyCapture;
        Engine = new ClickerEngine(settings);
        Engine.RunningStateChanged += OnEngineRunningStateChanged;

        Text = settings.TabName;
        Padding = new Padding(10);
        // Anchored controls keep their distance from the edge the page had when they were added,
        // so give it the design size first; the default 200px would push them off the window.
        Size = new Size(480, 380);

        _grpMode = new GroupBox
        {
            Text = "Mode",
            Location = new Point(10, 10),
            Size = new Size(460, 115),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
        };
        _rbMouse = new RadioButton { Text = "Mouse", Location = new Point(15, 25), AutoSize = true };
        _cmbMouseButton = new ComboBox { Location = new Point(110, 23), Width = 100, DropDownStyle = ComboBoxStyle.DropDownList };
        _cmbMouseButton.Items.AddRange(new object[] { "Left", "Right", "Middle" });
        _cmbClickType = new ComboBox { Location = new Point(220, 23), Width = 100, DropDownStyle = ComboBoxStyle.DropDownList };
        _cmbClickType.Items.AddRange(new object[] { "Single", "Double" });

        _rbKeyboard = new RadioButton { Text = "Keyboard", Location = new Point(15, 80), AutoSize = true };
        _lblKey = new Label { Text = "Key: None", Location = new Point(110, 83), AutoSize = true };
        _btnSetKey = new Button { Text = "Set Key", Location = new Point(220, 78), Width = 100 };

        _grpMode.Controls.AddRange(new Control[] { _rbMouse, _cmbMouseButton, _cmbClickType, _rbKeyboard, _lblKey, _btnSetKey });

        _grpAction = new GroupBox
        {
            Text = "Action",
            Location = new Point(10, 135),
            Size = new Size(460, 90),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
        };
        _rbRepeat = new RadioButton { Text = "Click repeatedly, every:", Location = new Point(15, 25), AutoSize = true };
        _numInterval = new NumericUpDown
        {
            Location = new Point(200, 23),
            Width = 80,
            DecimalPlaces = 2,
            Minimum = 0.01m,
            Maximum = 3600m,
            Increment = 0.01m
        };
        var lblSeconds = new Label { Text = "seconds", Location = new Point(285, 26), AutoSize = true };
        _rbHold = new RadioButton { Text = "Hold down (press and hold until stopped)", Location = new Point(15, 55), AutoSize = true };

        _grpAction.Controls.AddRange(new Control[] { _rbRepeat, _numInterval, lblSeconds, _rbHold });

        var grpHotkey = new GroupBox
        {
            Text = "Hotkey",
            Location = new Point(10, 235),
            Size = new Size(460, 70),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
        };
        _lblHotkey = new Label { Text = "Hotkey: None", Location = new Point(15, 30), AutoSize = true };
        _btnSetHotkey = new Button { Text = "Set Hotkey", Location = new Point(270, 25), Width = 100 };
        _btnClearHotkey = new Button { Text = "Clear", Location = new Point(380, 25), Width = 70 };

        grpHotkey.Controls.AddRange(new Control[] { _lblHotkey, _btnSetHotkey, _btnClearHotkey });

        _btnToggleStart = new Button { Text = "Start", Location = new Point(10, 315), Width = 120, Height = 32 };
        _lblStatus = new Label
        {
            Text = "Stopped",
            Location = new Point(145, 323),
            AutoSize = true,
            ForeColor = Color.Firebrick,
            Font = new Font(Font, FontStyle.Bold)
        };

        var lblDelayHint = new Label
        {
            Text = "The Start button waits 2 seconds so you can move the mouse. Hotkeys start at once.",
            Location = new Point(10, 355),
            AutoSize = true,
            ForeColor = SystemColors.GrayText
        };

        Controls.AddRange(new Control[] { _grpMode, _grpAction, grpHotkey, _btnToggleStart, _lblStatus, lblDelayHint });

        WireEvents();
        ApplySettingsToControls();
    }

    private void WireEvents()
    {
        _rbMouse.CheckedChanged += (_, _) =>
        {
            if (!_rbMouse.Checked) return;
            Settings.Mode = ClickerMode.Mouse;
            UpdateModeVisibility();
        };
        _rbKeyboard.CheckedChanged += (_, _) =>
        {
            if (!_rbKeyboard.Checked) return;
            Settings.Mode = ClickerMode.Keyboard;
            UpdateModeVisibility();
        };

        _cmbMouseButton.SelectedIndexChanged += (_, _) => Settings.MouseButton = (MouseButtonKind)_cmbMouseButton.SelectedIndex;
        _cmbClickType.SelectedIndexChanged += (_, _) => Settings.ClickType = (ClickKind)_cmbClickType.SelectedIndex;

        _btnSetKey.Click += (_, _) =>
        {
            _btnSetKey.Text = "Press a key...";
            _keyCapture.BeginCaptureSingleKey(
                key =>
                {
                    Settings.KeyboardKey = key;
                    _lblKey.Text = $"Key: {key}";
                },
                () => _btnSetKey.Text = "Set Key");
        };

        _rbRepeat.CheckedChanged += (_, _) =>
        {
            if (!_rbRepeat.Checked) return;
            Settings.ActionType = ActionType.Repeat;
            UpdateActionVisibility();
        };
        _rbHold.CheckedChanged += (_, _) =>
        {
            if (!_rbHold.Checked) return;
            Settings.ActionType = ActionType.Hold;
            UpdateActionVisibility();
        };

        // Accept a comma as the decimal separator too.
        _numInterval.KeyPress += (_, e) => { if (e.KeyChar == ',') e.KeyChar = '.'; };
        _numInterval.ValueChanged += (_, _) => Settings.IntervalSeconds = (double)_numInterval.Value;

        _btnSetHotkey.Click += (_, _) =>
        {
            _btnSetHotkey.Text = "Press keys...";
            _keyCapture.BeginCaptureCombo(
                combo =>
                {
                    try
                    {
                        _hotkeyManager.Rebind(Settings.TabId, Settings.Hotkey, combo);
                        Settings.Hotkey = combo;
                        _lblHotkey.Text = $"Hotkey: {combo}";
                    }
                    catch (InvalidOperationException ex)
                    {
                        MessageBox.Show(ex.Message, "Hotkey unavailable", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }
                },
                () => _btnSetHotkey.Text = "Set Hotkey");
        };

        _btnClearHotkey.Click += (_, _) =>
        {
            if (Settings.Hotkey is not { } combo) return;
            _hotkeyManager.Unbind(Settings.TabId, combo);
            Settings.Hotkey = null;
            _lblHotkey.Text = "Hotkey: None";
        };

        _btnToggleStart.Click += (_, _) =>
        {
            if (Engine.IsRunning) Engine.Stop();
            else Start(ButtonStartDelayMs);
        };
    }

    public void Start(int delayMs = 0)
    {
        CommitEdits();
        Engine.Start(delayMs);
    }

    /// <summary>A typed interval is only applied when the box loses focus; reading Value
    /// applies it now.</summary>
    public void CommitEdits() => Settings.IntervalSeconds = (double)_numInterval.Value;

    private void OnEngineRunningStateChanged(bool running)
    {
        if (IsDisposed) return;
        // Settings are read live by the click thread: changing them mid-hold would release a
        // different button than was pressed, leaving the original one stuck down.
        if (running) _keyCapture.Cancel();
        _grpMode.Enabled = !running;
        _grpAction.Enabled = !running;
        _btnToggleStart.Text = running ? "Stop" : "Start";
        _lblStatus.Text = running ? "Running" : "Stopped";
        _lblStatus.ForeColor = running ? Color.ForestGreen : Color.Firebrick;
    }

    private void UpdateModeVisibility()
    {
        bool mouse = Settings.Mode == ClickerMode.Mouse;
        _cmbMouseButton.Enabled = mouse;
        _btnSetKey.Enabled = !mouse;
        UpdateActionVisibility();
    }

    private void UpdateActionVisibility()
    {
        bool repeat = Settings.ActionType == ActionType.Repeat;
        _numInterval.Enabled = repeat;
        _cmbClickType.Enabled = repeat && Settings.Mode == ClickerMode.Mouse;
    }

    private void ApplySettingsToControls()
    {
        _rbMouse.Checked = Settings.Mode == ClickerMode.Mouse;
        _rbKeyboard.Checked = Settings.Mode == ClickerMode.Keyboard;
        _cmbMouseButton.SelectedIndex = (int)Settings.MouseButton;
        _cmbClickType.SelectedIndex = (int)Settings.ClickType;
        _lblKey.Text = Settings.KeyboardKey == Keys.None ? "Key: None" : $"Key: {Settings.KeyboardKey}";
        _rbRepeat.Checked = Settings.ActionType == ActionType.Repeat;
        _rbHold.Checked = Settings.ActionType == ActionType.Hold;
        _numInterval.Value = (decimal)Math.Clamp(Settings.IntervalSeconds, 0.01, 3600);
        _lblHotkey.Text = Settings.Hotkey is { } combo ? $"Hotkey: {combo}" : "Hotkey: None";

        UpdateModeVisibility();
    }

    /// <summary>The saved combo is kept, so it works again once the other app releases it.</summary>
    public void ShowHotkeyUnavailable() =>
        _lblHotkey.Text = $"Hotkey: {Settings.Hotkey} (in use)";

    /// <summary>Stops the engine and releases this tab's hotkey binding. Call before removing
    /// this tab from the TabControl.</summary>
    public void Detach()
    {
        Engine.Dispose();
        if (Settings.Hotkey is { } combo)
            _hotkeyManager.Unbind(Settings.TabId, combo);
    }
}
