using static WidgetDock.Interop.NativeMethods;

namespace WidgetDock.Interop;

public enum DockEdge { Top, Bottom }

/// <summary>
/// Registers the dock window as a Windows AppBar so maximised windows stop at
/// its edge, exactly like the real taskbar does.
/// </summary>
public sealed class AppBarHost : IDisposable
{
    private IntPtr _hwnd;
    private bool _registered;

    /// <summary>Message Windows sends us for ABN_* notifications.</summary>
    public uint CallbackMessage { get; private set; }

    public DockEdge Edge { get; private set; } = DockEdge.Bottom;

    public event EventHandler? PositionChanged;
    public event EventHandler<bool>? FullScreenAppChanged;

    public void Register(IntPtr hwnd)
    {
        if (_registered) return;
        _hwnd = hwnd;
        CallbackMessage = RegisterWindowMessageW("WidgetDock_AppBar_" + Environment.ProcessId);

        var data = new APPBARDATA
        {
            cbSize = Marshal.SizeOf<APPBARDATA>(),
            hWnd = hwnd,
            uCallbackMessage = CallbackMessage
        };

        _registered = SHAppBarMessage(ABM_NEW, ref data) != IntPtr.Zero;
    }

    /// <summary>
    /// Claims a strip of the given monitor. All values are physical pixels.
    /// Returns the rectangle Windows actually granted.
    /// </summary>
    public RECT Reserve(DockEdge edge, RECT monitor, int thicknessPx)
    {
        Edge = edge;

        var data = new APPBARDATA
        {
            cbSize = Marshal.SizeOf<APPBARDATA>(),
            hWnd = _hwnd,
            uEdge = (uint)(edge == DockEdge.Top ? ABE_TOP : ABE_BOTTOM),
            rc = new RECT
            {
                Left = monitor.Left,
                Right = monitor.Right,
                Top = edge == DockEdge.Top ? monitor.Top : monitor.Bottom - thicknessPx,
                Bottom = edge == DockEdge.Top ? monitor.Top + thicknessPx : monitor.Bottom
            }
        };

        if (!_registered) return data.rc;

        // Windows may move us if another appbar already owns this edge.
        SHAppBarMessage(ABM_QUERYPOS, ref data);

        if (edge == DockEdge.Top) data.rc.Bottom = data.rc.Top + thicknessPx;
        else data.rc.Top = data.rc.Bottom - thicknessPx;

        SHAppBarMessage(ABM_SETPOS, ref data);
        return data.rc;
    }

    /// <summary>Hand ABN_* notifications here from the window procedure.</summary>
    public void HandleCallback(IntPtr wParam, IntPtr lParam)
    {
        switch (wParam.ToInt32())
        {
            case ABN_POSCHANGED:
                PositionChanged?.Invoke(this, EventArgs.Empty);
                break;
            case ABN_FULLSCREENAPP:
                FullScreenAppChanged?.Invoke(this, lParam != IntPtr.Zero);
                break;
        }
    }

    public void Dispose()
    {
        if (!_registered) return;
        var data = new APPBARDATA { cbSize = Marshal.SizeOf<APPBARDATA>(), hWnd = _hwnd };
        SHAppBarMessage(ABM_REMOVE, ref data);
        _registered = false;
    }
}
