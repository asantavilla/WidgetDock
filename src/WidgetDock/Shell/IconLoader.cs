using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using static WidgetDock.Interop.NativeMethods;

namespace WidgetDock.Shell;

/// <summary>
/// Gets an icon for a window or a file, trying the cheap sources first.
/// Results are cached because the dock asks for the same icons constantly.
/// </summary>
public static class IconLoader
{
    private static readonly Dictionary<string, ImageSource?> Cache = new(StringComparer.OrdinalIgnoreCase);

    public static ImageSource? ForWindow(IntPtr hwnd)
    {
        // The window's own icon is the most accurate.
        IntPtr icon = SendIconMessage(hwnd, ICON_BIG);
        if (icon == IntPtr.Zero) icon = SendIconMessage(hwnd, ICON_SMALL2);
        if (icon == IntPtr.Zero) icon = SendIconMessage(hwnd, ICON_SMALL);
        if (icon == IntPtr.Zero) icon = GetClassLongPtrSafe(hwnd, GCLP_HICON);
        if (icon == IntPtr.Zero) icon = GetClassLongPtrSafe(hwnd, GCLP_HICONSM);

        if (icon != IntPtr.Zero)
        {
            var source = FromHIcon(icon, destroy: false);
            if (source != null) return source;
        }

        // Fall back to the executable on disk.
        string? path = GetProcessPath(hwnd);
        return path is null ? null : ForFile(path);
    }

    public static ImageSource? ForFile(string path)
    {
        if (Cache.TryGetValue(path, out var cached)) return cached;

        ImageSource? result = null;
        var info = new SHFILEINFO();
        IntPtr ok = SHGetFileInfo(path, 0, ref info, (uint)Marshal.SizeOf<SHFILEINFO>(),
            SHGFI_ICON | SHGFI_LARGEICON);

        if (ok != IntPtr.Zero && info.hIcon != IntPtr.Zero)
            result = FromHIcon(info.hIcon, destroy: true);

        Cache[path] = result;
        return result;
    }

    private static IntPtr SendIconMessage(IntPtr hwnd, int type)
    {
        // SendMessageTimeout, never SendMessage: a hung app must not hang the dock.
        SendMessageTimeoutW(hwnd, WM_GETICON, new IntPtr(type), IntPtr.Zero,
            0x0002 /* SMTO_ABORTIFHUNG */, 200, out IntPtr result);
        return result;
    }

    private static ImageSource? FromHIcon(IntPtr hIcon, bool destroy)
    {
        try
        {
            var source = Imaging.CreateBitmapSourceFromHIcon(
                hIcon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            source.Freeze();
            return source;
        }
        catch (ArgumentException) { return null; }
        catch (COMException) { return null; }
        finally { if (destroy) DestroyIcon(hIcon); }
    }
}
