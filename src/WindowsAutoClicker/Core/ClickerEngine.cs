using System.Diagnostics;
using System.Threading;
using System.Windows.Forms;
using WindowsAutoClicker.Models;

namespace WindowsAutoClicker.Core;

/// <summary>
/// Runs the click/hold loop for a single clicker tab on a dedicated background thread.
/// A WinForms Timer is not used here: its ~15.6ms resolution and jitter are inadequate
/// against the 0.01s (10ms) interval floor the UI allows.
/// </summary>
internal sealed class ClickerEngine : IDisposable
{
    private readonly ClickerSettings _settings;
    private Thread? _thread;
    private CancellationTokenSource? _cts;

    public bool IsRunning { get; private set; }

    /// <summary>Always raised on the UI thread: Start/Stop are only ever called from
    /// button clicks or the WM_HOTKEY handler, both of which run on the UI thread.</summary>
    public event Action<bool>? RunningStateChanged;

    public ClickerEngine(ClickerSettings settings)
    {
        _settings = settings;
    }

    public void Start(int delayMs = 0)
    {
        if (IsRunning) return;

        _cts = new CancellationTokenSource();
        var token = _cts.Token;
        _thread = new Thread(() => RunLoop(token, delayMs)) { IsBackground = true };
        IsRunning = true;
        _thread.Start();
        RunningStateChanged?.Invoke(true);
    }

    public void Stop()
    {
        if (!IsRunning) return;

        _cts?.Cancel();
        _thread?.Join(500);
        _cts?.Dispose();
        _cts = null;
        _thread = null;
        IsRunning = false;
        RunningStateChanged?.Invoke(false);
    }

    private void RunLoop(CancellationToken token, int delayMs)
    {
        if (delayMs > 0 && token.WaitHandle.WaitOne(delayMs)) return;

        if (_settings.ActionType == ActionType.Hold)
        {
            PressDown();
            token.WaitHandle.WaitOne();
            ReleaseUp();
            return;
        }

        var sw = Stopwatch.StartNew();
        long intervalTicks = (long)(Math.Max(_settings.IntervalSeconds, 0.01) * Stopwatch.Frequency);
        long nextTick = 0;

        while (!token.IsCancellationRequested)
        {
            PerformAction();

            nextTick += intervalTicks;
            long waitTicks = nextTick - sw.ElapsedTicks;
            if (waitTicks > 0)
            {
                double waitMs = waitTicks * 1000.0 / Stopwatch.Frequency;
                if (waitMs > 2 && token.WaitHandle.WaitOne((int)(waitMs - 1)))
                    break;
                while (sw.ElapsedTicks < nextTick && !token.IsCancellationRequested)
                {
                    Thread.SpinWait(50);
                }
            }
            else
            {
                // Fell behind (system busy): resync to "now" instead of bursting queued clicks.
                nextTick = sw.ElapsedTicks;
            }
        }
    }

    private void PerformAction()
    {
        if (_settings.Mode == ClickerMode.Mouse)
        {
            if (_settings.ClickType == ClickKind.Double)
                InputSimulator.ClickDouble(_settings.MouseButton);
            else
                InputSimulator.ClickOnce(_settings.MouseButton);
        }
        else if (_settings.KeyboardKey != Keys.None)
        {
            InputSimulator.KeyPress(_settings.KeyboardKey);
        }
    }

    private void PressDown()
    {
        if (_settings.Mode == ClickerMode.Mouse)
            InputSimulator.MouseDown(_settings.MouseButton);
        else if (_settings.KeyboardKey != Keys.None)
            InputSimulator.KeyDown(_settings.KeyboardKey);
    }

    private void ReleaseUp()
    {
        if (_settings.Mode == ClickerMode.Mouse)
            InputSimulator.MouseUp(_settings.MouseButton);
        else if (_settings.KeyboardKey != Keys.None)
            InputSimulator.KeyUp(_settings.KeyboardKey);
    }

    public void Dispose() => Stop();
}
