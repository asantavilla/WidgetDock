using System.Collections.ObjectModel;
using System.Windows.Media;
using static WidgetDock.Interop.NativeMethods;

namespace WidgetDock.Shell;

public sealed class TaskWindow
{
    public IntPtr Handle { get; init; }
    public string Title { get; set; } = "";
    public string? ProcessPath { get; init; }
    public ImageSource? Icon { get; set; }
    public bool IsActive { get; set; }
    public bool IsFlashing { get; set; }

    public string ExeName => ProcessPath is null ? "" : Path.GetFileName(ProcessPath);
}

/// <summary>
/// The list of windows that belong on a taskbar. Seeded with EnumWindows, then
/// kept current by shell hook messages rather than polling.
/// </summary>
public sealed class WindowTracker : IDisposable
{
    private readonly ObservableCollection<TaskWindow> _windows = new();
    private IntPtr _hostHwnd;
    private bool _hooked;

    public ReadOnlyObservableCollection<TaskWindow> Windows { get; }

    /// <summary>Registered message id for shell hook notifications.</summary>
    public uint ShellHookMessage { get; private set; }

    public event EventHandler? Changed;

    public WindowTracker() => Windows = new ReadOnlyObservableCollection<TaskWindow>(_windows);

    public void Attach(IntPtr hostHwnd)
    {
        _hostHwnd = hostHwnd;
        ShellHookMessage = RegisterWindowMessageW("SHELLHOOK");
        _hooked = RegisterShellHookWindow(hostHwnd);
        if (!_hooked) AppPaths.Log("RegisterShellHookWindow failed; window list will not update live.");
        Refresh();
    }

    /// <summary>Feed shell hook messages here from the window procedure.</summary>
    public void HandleShellMessage(IntPtr wParam, IntPtr lParam)
    {
        switch (wParam.ToInt32())
        {
            case HSHELL_WINDOWCREATED:
                TryAdd(lParam);
                break;

            case HSHELL_WINDOWDESTROYED:
                Remove(lParam);
                break;

            case HSHELL_WINDOWACTIVATED:
            case HSHELL_RUDEAPPACTIVATED:
                SetActive(lParam);
                break;

            case HSHELL_FLASH:
                var flashing = Find(lParam);
                if (flashing is not null) { flashing.IsFlashing = true; Changed?.Invoke(this, EventArgs.Empty); }
                break;

            case HSHELL_REDRAW:
                var redrawn = Find(lParam);
                if (redrawn is not null) { redrawn.Title = GetWindowText(lParam); Changed?.Invoke(this, EventArgs.Empty); }
                break;
        }
    }

    /// <summary>Full rescan. Used at startup and after Explorer restarts.</summary>
    public void Refresh()
    {
        var live = new List<IntPtr>();
        EnumWindows((h, _) => { if (ShouldTrack(h)) live.Add(h); return true; }, IntPtr.Zero);

        for (int i = _windows.Count - 1; i >= 0; i--)
            if (!live.Contains(_windows[i].Handle)) _windows.RemoveAt(i);

        foreach (var h in live) TryAdd(h);

        IntPtr fg = GetForegroundWindow();
        foreach (var w in _windows) w.IsActive = w.Handle == fg;

        Changed?.Invoke(this, EventArgs.Empty);
    }

    // Toast hosts can hide or become cloaked without a WINDOWDESTROYED message.
    public void PruneInactiveWindows()
    {
        bool changed = false;
        for (int i = _windows.Count - 1; i >= 0; i--)
            if (!ShouldTrack(_windows[i].Handle)) { _windows.RemoveAt(i); changed = true; }
        if (changed) Changed?.Invoke(this, EventArgs.Empty);
    }

    private void TryAdd(IntPtr hwnd)
    {
        if (!ShouldTrack(hwnd) || Find(hwnd) is not null) return;

        _windows.Add(new TaskWindow
        {
            Handle = hwnd,
            Title = GetWindowText(hwnd),
            ProcessPath = GetProcessPath(hwnd),
            Icon = IconLoader.ForWindow(hwnd)
        });
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void Remove(IntPtr hwnd)
    {
        var existing = Find(hwnd);
        if (existing is null) return;
        _windows.Remove(existing);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void SetActive(IntPtr hwnd)
    {
        bool changed = false;
        foreach (var w in _windows)
        {
            bool active = w.Handle == hwnd;
            if (w.IsActive != active) { w.IsActive = active; changed = true; }
            if (active && w.IsFlashing) { w.IsFlashing = false; changed = true; }
        }

        // A window we have not seen can become foreground (e.g. restored from tray).
        if (hwnd != IntPtr.Zero && Find(hwnd) is null && ShouldTrack(hwnd))
        {
            TryAdd(hwnd);
            return;
        }

        if (changed) Changed?.Invoke(this, EventArgs.Empty);
    }

    private TaskWindow? Find(IntPtr hwnd) => _windows.FirstOrDefault(w => w.Handle == hwnd);

    /// <summary>
    /// The filter that separates real app windows from the shell's scaffolding.
    /// The cloak check is what removes the invisible UWP host windows.
    /// </summary>
    private bool ShouldTrack(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero || hwnd == _hostHwnd) return false;
        if (!IsWindow(hwnd) || !IsWindowVisible(hwnd)) return false;
        if (GetAncestor(hwnd, GA_ROOTOWNER) != hwnd) return false;

        long ex = GetWindowLongPtr(hwnd, GWL_EXSTYLE);
        if ((ex & WS_EX_TOOLWINDOW) != 0 && (ex & WS_EX_APPWINDOW) == 0) return false;

        if (IsCloaked(hwnd)) return false;
        if (string.IsNullOrWhiteSpace(GetWindowText(hwnd))) return false;

        string cls = GetClassName(hwnd);
        if (cls is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd"
            or "Windows.UI.NotificationWindow" or "ToastChildWindowClass") return false;

        if ((ex & WS_EX_NOACTIVATE) != 0 && (ex & WS_EX_APPWINDOW) == 0) return false;
        if (cls == "Windows.UI.Core.CoreWindow")
        {
            string? exe = Path.GetFileNameWithoutExtension(GetProcessPath(hwnd));
            if (string.Equals(exe, "ShellExperienceHost", StringComparison.OrdinalIgnoreCase)
                || string.Equals(exe, "ShellHost", StringComparison.OrdinalIgnoreCase)
                || string.Equals(exe, "StartMenuExperienceHost", StringComparison.OrdinalIgnoreCase))
                return false;
        }
        return true;
    }

    public static void Activate(IntPtr hwnd)
    {
        if (!IsWindow(hwnd)) return;

        if (GetForegroundWindow() == hwnd) { ShowWindowAsync(hwnd, SW_MINIMIZE); return; }
        if (IsIconic(hwnd)) ShowWindowAsync(hwnd, SW_RESTORE);
        SetForegroundWindow(hwnd);
    }

    public void Dispose()
    {
        if (_hooked) DeregisterShellHookWindow(_hostHwnd);
        _hooked = false;
    }
}
