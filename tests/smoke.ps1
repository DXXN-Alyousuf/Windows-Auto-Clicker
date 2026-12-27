# End-to-end smoke test: drives the real .exe on a Windows desktop with UI Automation
# and synthetic key presses. Usage: pwsh tests/smoke.ps1 -Exe publish/WindowsAutoClicker.exe
param(
    [Parameter(Mandatory)] [string] $Exe,
    [string] $Screenshot = 'smoke.png'
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing, System.Windows.Forms
Add-Type -Namespace Smoke -Name Native -MemberDefinition @'
[DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
[DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
[DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
[DllImport("user32.dll")] public static extern void mouse_event(uint flags, int dx, int dy, uint data, UIntPtr extra);
'@

$configDir = Join-Path $env:APPDATA 'WindowsAutoClicker'
$configPath = Join-Path $configDir 'config.json'
New-Item -ItemType Directory -Force $configDir | Out-Null

# Two keyboard-mode tabs with no key bound: they can "run" without injecting any input.
@{
    Version  = 1
    Clickers = @(
        @{ TabId = 'a'; TabName = 'Clicker 1'; Mode = 'Keyboard'; ActionType = 'Repeat'; IntervalSeconds = 0.05 },
        @{ TabId = 'b'; TabName = 'Clicker 2'; Mode = 'Keyboard'; ActionType = 'Repeat'; IntervalSeconds = 60 }
    )
} | ConvertTo-Json -Depth 5 | Set-Content $configPath

$script:failures = @()
function Check($condition, $what) {
    if ($condition) { Write-Host "PASS: $what" }
    else { Write-Host "::error::FAIL: $what"; $script:failures += $what }
}

function Start-App {
    $p = Start-Process -FilePath (Resolve-Path $Exe) -PassThru
    foreach ($i in 1..120) {
        Start-Sleep -Milliseconds 500
        $p.Refresh()
        if ($p.HasExited) { throw "App exited early with code $($p.ExitCode)" }
        if ($p.MainWindowHandle -ne [IntPtr]::Zero) { break }
    }
    Start-Sleep -Seconds 1
    return $p
}

function Get-Window($p) {
    [System.Windows.Automation.AutomationElement]::FromHandle($p.MainWindowHandle)
}

function Get-Elements($window) {
    $window.FindAll([System.Windows.Automation.TreeScope]::Descendants,
        [System.Windows.Automation.Condition]::TrueCondition) |
        Where-Object { -not $_.Current.IsOffscreen }
}

function Find-Name($window, $pattern) {
    Get-Elements $window | Where-Object { $_.Current.Name -match $pattern } | Select-Object -First 1
}

function Select-Tab($window, $name) {
    $tab = $window.FindFirst([System.Windows.Automation.TreeScope]::Descendants,
        (New-Object System.Windows.Automation.AndCondition(
            (New-Object System.Windows.Automation.PropertyCondition(
                [System.Windows.Automation.AutomationElement]::NameProperty, $name)),
            (New-Object System.Windows.Automation.PropertyCondition(
                [System.Windows.Automation.AutomationElement]::ControlTypeProperty,
                [System.Windows.Automation.ControlType]::TabItem)))))
    $tab.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
    Start-Sleep -Milliseconds 500
}

function Click-Button($window, $name) {
    $button = Find-Name $window "^$([regex]::Escape($name))$"
    if (-not $button) { throw "Button '$name' not found" }
    $button.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
    Start-Sleep -Milliseconds 500
}

function Send-Hotkey {
    # Ctrl+Alt+F6
    foreach ($vk in 0x11, 0x12, 0x75) { [Smoke.Native]::keybd_event($vk, 0, 0, [UIntPtr]::Zero) }
    Start-Sleep -Milliseconds 50
    foreach ($vk in 0x75, 0x12, 0x11) { [Smoke.Native]::keybd_event($vk, 0, 2, [UIntPtr]::Zero) }
    Start-Sleep -Milliseconds 700
}

function Focus-App($p) {
    [Smoke.Native]::SetForegroundWindow($p.MainWindowHandle) | Out-Null
    Start-Sleep -Milliseconds 300
}

$app = Start-App
try {
    $window = Get-Window $app
    Focus-App $app

    $bounds = $window.Current.BoundingRectangle
    $bitmap = New-Object System.Drawing.Bitmap([int]$bounds.Width, [int]$bounds.Height)
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    $graphics.CopyFromScreen([int]$bounds.X, [int]$bounds.Y, 0, 0, $bitmap.Size)
    $bitmap.Save((Join-Path (Get-Location) $Screenshot))

    foreach ($group in 'Mode', 'Action', 'Hotkey') {
        $box = Find-Name $window "^$group$"
        Check ($box.Current.BoundingRectangle.Right -le $bounds.Right) "'$group' box fits inside the window"
    }

    foreach ($tab in 'Clicker 1', 'Clicker 2') {
        Select-Tab $window $tab
        Focus-App $app
        Click-Button $window 'Set Hotkey'
        Send-Hotkey
        Check ([bool](Find-Name $window '^Hotkey: Ctrl\+Alt\+F6$')) "$tab accepts hotkey Ctrl+Alt+F6"
    }

    Send-Hotkey
    foreach ($tab in 'Clicker 1', 'Clicker 2') {
        Select-Tab $window $tab
        Check ([bool](Find-Name $window '^Running$')) "shared hotkey starts $tab"
    }
    $setKey = Find-Name $window '^Set Key$'
    Check ($setKey -and -not $setKey.Current.IsEnabled) 'settings are locked while running'

    $timer = [System.Diagnostics.Stopwatch]::StartNew()
    Send-Hotkey
    foreach ($tab in 'Clicker 1', 'Clicker 2') {
        Select-Tab $window $tab
        Check ([bool](Find-Name $window '^Stopped$')) "shared hotkey stops $tab"
    }

    # A real mouse click on Start must not be undone by the clicker's own first click.
    Select-Tab $window 'Clicker 1'
    (Find-Name $window '^Mouse$').GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
    Focus-App $app
    $start = (Find-Name $window '^Start$').Current.BoundingRectangle
    [Smoke.Native]::SetCursorPos([int]($start.X + $start.Width / 2), [int]($start.Y + $start.Height / 2)) | Out-Null
    [Smoke.Native]::mouse_event(0x2, 0, 0, 0, [UIntPtr]::Zero)
    [Smoke.Native]::mouse_event(0x4, 0, 0, 0, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 300
    # Move to empty space inside the window while the start delay runs.
    [Smoke.Native]::SetCursorPos([int]($bounds.X + $bounds.Width / 2), [int]($bounds.Bottom - 30)) | Out-Null
    Start-Sleep -Seconds 3
    Check ([bool](Find-Name $window '^Running$')) 'Start button keeps a mouse clicker running'
    Click-Button $window 'Stop'
    Check ([bool](Find-Name $window '^Stopped$')) 'Stop button stops it'

    # A typed interval (with a comma) applies on a hotkey start without leaving the box.
    Focus-App $app
    $edit = Get-Elements $window |
        Where-Object { $_.Current.ControlType -eq [System.Windows.Automation.ControlType]::Edit } |
        Select-Object -Last 1
    $edit.SetFocus()
    [System.Windows.Forms.SendKeys]::SendWait('{HOME}+{END}0,25')
    Start-Sleep -Milliseconds 300
    Send-Hotkey
    Send-Hotkey

    $app.CloseMainWindow() | Out-Null
    Check ($app.WaitForExit(10000)) 'app closes'

    $saved = Get-Content $configPath -Raw | ConvertFrom-Json
    Check (@($saved.Clickers | Where-Object { $_.Hotkey }).Count -eq 2) 'both hotkeys are saved'
    Check ($saved.Clickers[0].IntervalSeconds -eq 0.25) "typed interval 0,25 is applied (got $($saved.Clickers[0].IntervalSeconds))"
    Check (($saved.Clickers.TabName -join ',') -eq 'Clicker 1,Clicker 2') 'tab order is saved'

    $app = Start-App
    $window = Get-Window $app
    Select-Tab $window 'Clicker 2'
    Check ([bool](Find-Name $window '^Hotkey: Ctrl\+Alt\+F6$')) 'hotkey is restored on relaunch'
    Send-Hotkey
    Check ([bool](Find-Name $window '^Running$')) 'restored hotkey works'
    Send-Hotkey
}
finally {
    if (-not $app.HasExited) { $app.Kill() }
    Remove-Item $configPath -ErrorAction SilentlyContinue
}

if ($script:failures.Count) { throw "$($script:failures.Count) check(s) failed" }
Write-Host 'All smoke checks passed.'
