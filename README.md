# Windows Auto Clicker

A Windows desktop auto-clicker with mouse and keyboard modes, multiple independent
clickers (tabs), and global hotkeys — built with C# / .NET 8 WinForms.

## Features

- **Mouse mode**: Left / Right / Middle button, Single or Double click.
- **Keyboard mode**: bind any key by clicking "Set Key" then pressing it on your keyboard.
- **Click repeatedly**, at an interval specified in decimal seconds (e.g. `0.05`), or
  **Hold down** the button/key continuously until stopped.
- **Multiple clickers** in one window, each on its own tab with independent settings.
- **Global hotkeys** (with modifier combos, e.g. `Ctrl+Alt+F6`) that work even while the
  app isn't focused — set one the same way: click "Set Hotkey", then press the combo.
- **Shared hotkeys toggle as a group**: if two or more tabs are bound to the exact same
  hotkey, pressing it turns all of them on or off together (never independently) — if
  any bound tab is off, the hotkey turns the whole group on; only once every bound tab
  is on does it turn them all off.
- Settings (including hotkeys) are saved automatically and restored on next launch.

## Requirements

- Windows 10/11, 64-bit.
- No separate .NET install needed to *run* the app — the published executable is
  self-contained.

## Get the .exe

Every push to `main` and every tagged release (`v1.0.0`, etc.) is built automatically by
GitHub Actions on a Windows runner:

- **Tagged release**: push a tag like `v1.0.0` and the workflow attaches
  `WindowsAutoClicker.exe` to a GitHub Release for that tag.
- **Any build**: open the Actions tab → the latest "Build Windows Executable" run →
  download the `WindowsAutoClicker-win-x64` artifact.

## Build from source (on Windows, with the .NET 8 SDK installed)

```powershell
dotnet publish src/WindowsAutoClicker/WindowsAutoClicker.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
```

The executable is written to:

```
src/WindowsAutoClicker/bin/Release/net8.0-windows/win-x64/publish/WindowsAutoClicker.exe
```

To open the project in Visual Studio, open the `src/WindowsAutoClicker` folder directly,
or generate a solution file first: `dotnet new sln && dotnet sln add src/WindowsAutoClicker/WindowsAutoClicker.csproj`.

## Usage

1. Click **Add Clicker** to create a new tab, or use the default first one.
2. Choose **Mouse** (pick a button and Single/Double) or **Keyboard** (click **Set Key**,
   then press the key you want simulated).
3. Choose **Click repeatedly** (set the interval, in seconds) or **Hold down**.
4. Optionally click **Set Hotkey** and press a key combo to toggle that tab on/off from
   anywhere, even while another window (like a game) has focus.
5. Click **Start**, or press the hotkey, to begin. Click **Stop**, or press the hotkey
   again, to end.

Settings are stored at `%AppData%\WindowsAutoClicker\config.json` — delete this file to
reset the app to defaults.

## Known limitations

- Games protected by anti-cheat software may block simulated input (`SendInput`) by
  design; this is expected and not something this app can work around.
- If the target application (e.g. a game) is running elevated (as Administrator), this
  app must also be run as Administrator, or Windows' UIPI will silently block input from
  reaching it.
- The Windows key isn't reliably detectable as a hotkey modifier — the OS frequently
  intercepts `Win+key` combos before any application sees them.
- `Escape` is reserved to cancel an in-progress "Set Key"/"Set Hotkey" capture and can't
  be bound to either.
