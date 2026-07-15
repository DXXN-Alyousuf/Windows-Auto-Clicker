using System.Threading;
using System.Windows.Forms;
using WindowsAutoClicker.Models;
using static WindowsAutoClicker.Core.NativeMethods;

namespace WindowsAutoClicker.Core;

/// <summary>
/// Simulates mouse and keyboard input via SendInput so it behaves like real hardware
/// input (as opposed to Cursor.Position / SendKeys, which many games ignore).
/// Mouse events omit MOUSEEVENTF_MOVE and leave dx/dy at 0, so clicks always land
/// wherever the cursor currently is.
/// </summary>
internal static class InputSimulator
{
    public static void MouseDown(MouseButtonKind button) => SendMouse(DownFlag(button));

    public static void MouseUp(MouseButtonKind button) => SendMouse(UpFlag(button));

    public static void ClickOnce(MouseButtonKind button)
    {
        MouseDown(button);
        MouseUp(button);
    }

    public static void ClickDouble(MouseButtonKind button)
    {
        ClickOnce(button);
        Thread.Sleep(25);
        ClickOnce(button);
    }

    public static void KeyDown(Keys key) => SendKey(key, down: true);

    public static void KeyUp(Keys key) => SendKey(key, down: false);

    public static void KeyPress(Keys key)
    {
        KeyDown(key);
        KeyUp(key);
    }

    private static uint DownFlag(MouseButtonKind button) => button switch
    {
        MouseButtonKind.Left => MOUSEEVENTF_LEFTDOWN,
        MouseButtonKind.Right => MOUSEEVENTF_RIGHTDOWN,
        MouseButtonKind.Middle => MOUSEEVENTF_MIDDLEDOWN,
        _ => MOUSEEVENTF_LEFTDOWN
    };

    private static uint UpFlag(MouseButtonKind button) => button switch
    {
        MouseButtonKind.Left => MOUSEEVENTF_LEFTUP,
        MouseButtonKind.Right => MOUSEEVENTF_RIGHTUP,
        MouseButtonKind.Middle => MOUSEEVENTF_MIDDLEUP,
        _ => MOUSEEVENTF_LEFTUP
    };

    private static void SendMouse(uint flags)
    {
        var input = new INPUT
        {
            type = INPUT_MOUSE,
            U = new InputUnion
            {
                mi = new MOUSEINPUT
                {
                    dx = 0,
                    dy = 0,
                    mouseData = 0,
                    dwFlags = flags,
                    time = 0,
                    dwExtraInfo = IntPtr.Zero
                }
            }
        };
        SendInput(1, new[] { input }, System.Runtime.InteropServices.Marshal.SizeOf<INPUT>());
    }

    private static bool IsExtendedKey(Keys key) => key switch
    {
        Keys.Up or Keys.Down or Keys.Left or Keys.Right
            or Keys.Home or Keys.End or Keys.PageUp or Keys.PageDown
            or Keys.Insert or Keys.Delete
            or Keys.NumLock or Keys.Divide
            or Keys.RMenu or Keys.RControlKey => true,
        _ => false
    };

    private static void SendKey(Keys key, bool down)
    {
        uint flags = down ? 0u : KEYEVENTF_KEYUP;
        if (IsExtendedKey(key)) flags |= KEYEVENTF_EXTENDEDKEY;

        var input = new INPUT
        {
            type = INPUT_KEYBOARD,
            U = new InputUnion
            {
                ki = new KEYBDINPUT
                {
                    wVk = (ushort)key,
                    wScan = 0,
                    dwFlags = flags,
                    time = 0,
                    dwExtraInfo = IntPtr.Zero
                }
            }
        };
        SendInput(1, new[] { input }, System.Runtime.InteropServices.Marshal.SizeOf<INPUT>());
    }
}
