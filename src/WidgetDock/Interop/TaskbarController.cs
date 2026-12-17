using static WidgetDock.Interop.NativeMethods;

namespace WidgetDock.Interop;

public enum TaskbarMode
{
    /// <summary>Leave the Windows taskbar exactly as the user had it.</summary>
    Leave,
    /// <summary>Flip the taskbar into auto-hide while the dock is running.</summary>
    AutoHide,
    /// <summary>Hide the taskbar window outright while the dock is running.</summary>
    Hide
}

/// <summary>
/// Puts the Windows taskbar out of the way and — importantly — always puts it
/// back. Nothing here writes to the registry, so a restore is just a call away.
///
/// A sentinel file is written while the taskbar is hidden. If the app is killed
/// without unwinding, the next launch sees the sentinel and restores first.
/// </summary>
public sealed class TaskbarController : IDisposable
{
    private const string TrayClass = "Shell_TrayWnd";
    private const string SecondaryTrayClass = "Shell_SecondaryTrayWnd";

    private static string SentinelPath =>
        Path.Combine(AppPaths.DataDirectory, "taskbar-state.flag");

    private int _originalState;
    private TaskbarMode _applied = TaskbarMode.Leave;
    private bool _disposed;
    private IntPtr _showHook;
    private readonly WinEventCallback _onShow;

    private delegate void WinEventCallback(IntPtr hook, uint evt, IntPtr hwnd, int objectId,
        int childId, uint thread, uint time);

    [DllImport("user32.dll")]
    private static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr module,
        WinEventCallback callback, uint process, uint thread, uint flags);
    [DllImport("user32.dll")]
    private static extern bool UnhookWinEvent(IntPtr hook);

    public TaskbarController() => _onShow = OnShow;

    private void OnShow(IntPtr hook, uint evt, IntPtr hwnd, int objectId, int childId, uint thread, uint time)
    {
        if (_applied != TaskbarMode.Hide || objectId != 0 || childId != 0 || hwnd == IntPtr.Zero) return;
        if (GetClassName(hwnd) is TrayClass or SecondaryTrayClass) ShowWindowAsync(hwnd, SW_HIDE);
    }

    public void MaintainHidden()
    {
        if (_applied != TaskbarMode.Hide) return;
        foreach (var hwnd in EnumerateTaskbars())
            if (IsWindowVisible(hwnd)) ShowWindowAsync(hwnd, SW_HIDE);
    }

    /// <summary>
    /// Undoes a change a crash left behind. Safe to call at any time: with no
    /// sentinel on disk it does nothing.
    /// </summary>
    public static void RecoverFromCrash()
    {
        if (!File.Exists(SentinelPath)) return;

        int state = ABS_ALWAYSONTOP;
        try
        {
            if (int.TryParse(File.ReadAllText(SentinelPath).Trim(), out int saved)) state = saved;
        }
        catch (IOException) { }

        foreach (var h in EnumerateTaskbars()) ShowWindow(h, SW_SHOW);
        SetState(state);
        TryDelete(SentinelPath);
    }

    public void Apply(TaskbarMode mode)
    {
        if (mode == _applied) return;

        Restore();
        if (mode == TaskbarMode.Leave) { _applied = mode; return; }

        _originalState = GetState();

        // Record what to put back before touching anything, so a hard kill
        // between here and Restore() is still recoverable on next launch.
        try { File.WriteAllText(SentinelPath, _originalState.ToString()); }
        catch (IOException ex) { AppPaths.Log($"Could not write taskbar sentinel: {ex.Message}"); }

        SetState(ABS_AUTOHIDE | ABS_ALWAYSONTOP);

        if (mode == TaskbarMode.Hide)
            _showHook = SetWinEventHook(0x8002, 0x8002, IntPtr.Zero, _onShow, 0, 0, 2); // OBJECT_SHOW, skip own process
        if (mode == TaskbarMode.Hide)
            foreach (var h in EnumerateTaskbars()) ShowWindow(h, SW_HIDE);

        _applied = mode;
    }

    /// <summary>Re-hides after an Explorer restart repainted the taskbar.</summary>
    public void Reapply()
    {
        if (_applied == TaskbarMode.Leave) return;
        SetState(ABS_AUTOHIDE | ABS_ALWAYSONTOP);
        MaintainHidden();
    }

    public void Restore()
    {
        if (_applied == TaskbarMode.Leave) return;
        _applied = TaskbarMode.Leave;
        if (_showHook != IntPtr.Zero) { UnhookWinEvent(_showHook); _showHook = IntPtr.Zero; }

        foreach (var h in EnumerateTaskbars()) ShowWindow(h, SW_SHOW);
        SetState(_originalState);
        TryDelete(SentinelPath);
        _applied = TaskbarMode.Leave;
    }

    private static IEnumerable<IntPtr> EnumerateTaskbars()
    {
        IntPtr primary = FindWindow(TrayClass, null);
        if (primary != IntPtr.Zero) yield return primary;

        IntPtr next = IntPtr.Zero;
        while ((next = FindWindowEx(IntPtr.Zero, next, SecondaryTrayClass, null)) != IntPtr.Zero)
            yield return next;
    }

    private static int GetState()
    {
        var data = new APPBARDATA { cbSize = Marshal.SizeOf<APPBARDATA>() };
        return SHAppBarMessage(ABM_GETSTATE, ref data).ToInt32();
    }

    private static void SetState(int state)
    {
        var data = new APPBARDATA
        {
            cbSize = Marshal.SizeOf<APPBARDATA>(),
            hWnd = FindWindow(TrayClass, null),
            lParam = new IntPtr(state)
        };
        SHAppBarMessage(ABM_SETSTATE, ref data);
    }

    private static void TryDelete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); } catch (IOException) { }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Restore();
    }
}
