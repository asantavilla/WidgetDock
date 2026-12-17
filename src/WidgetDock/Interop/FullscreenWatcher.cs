using System.Windows.Threading;
using static WidgetDock.Interop.NativeMethods;

namespace WidgetDock.Interop;

/// <summary>
/// Raises <see cref="Changed"/> when a fullscreen game or video takes over the
/// monitor the dock lives on, so the dock can step aside.
/// </summary>
public sealed class FullscreenWatcher : IDisposable
{
    private readonly DispatcherTimer _timer;
    private readonly Func<IntPtr> _dockHandle;
    private bool _last;

    public event EventHandler<bool>? Changed;

    public FullscreenWatcher(Func<IntPtr> dockHandle)
    {
        _dockHandle = dockHandle;
        _timer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromMilliseconds(750)
        };
        _timer.Tick += (_, _) => Poll();
    }

    public void Start() => _timer.Start();
    public void Stop() => _timer.Stop();

    private void Poll()
    {
        bool now = IsFullscreenActive();
        if (now == _last) return;
        _last = now;
        Changed?.Invoke(this, now);
    }

    private bool IsFullscreenActive()
    {
        // Cheap, reliable signal for exclusive-fullscreen D3D and presentations.
        if (SHQueryUserNotificationState(out var state) == 0 &&
            (state == UserNotificationState.RunningDirect3dFullScreen ||
             state == UserNotificationState.PresentationMode))
            return true;

        // Borderless fullscreen: compare the foreground window with its monitor.
        IntPtr fg = GetForegroundWindow();
        if (fg == IntPtr.Zero || fg == _dockHandle()) return false;

        string cls = GetClassName(fg);
        if (cls is "Progman" or "WorkerW" or "Shell_TrayWnd") return false;

        if (!GetWindowRect(fg, out RECT win)) return false;

        IntPtr mon = MonitorFromWindow(fg, MONITOR_DEFAULTTONEAREST);
        var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
        if (!GetMonitorInfoW(mon, ref info)) return false;

        // Only matters if it covers the monitor the dock is on.
        IntPtr dockMon = MonitorFromWindow(_dockHandle(), MONITOR_DEFAULTTONEAREST);
        if (dockMon != mon) return false;

        return win.Left <= info.rcMonitor.Left && win.Top <= info.rcMonitor.Top &&
               win.Right >= info.rcMonitor.Right && win.Bottom >= info.rcMonitor.Bottom;
    }

    public void Dispose() => _timer.Stop();
}
