using static WidgetDock.Interop.NativeMethods;

namespace WidgetDock.Interop;

/// <summary>
/// Blur behind the dock. Windows 11 22H2 and newer get the system acrylic
/// backdrop; older builds fall back to the undocumented accent policy, which is
/// what every Windows 10 shell replacement has used for years.
///
/// This is deliberately *not* the refraction shader — that lands later as its
/// own render layer.
/// </summary>
public static class Backdrop
{
    private static readonly Version Win11_22H2 = new(10, 0, 22621);

    public static void Apply(IntPtr hwnd, bool blur, byte tintAlpha, uint tintRgb)
    {
        if (hwnd == IntPtr.Zero) return;

        if (!blur)
        {
            if (Environment.OSVersion.Version >= Win11_22H2)
            {
                int none = 1;
                DwmSetWindowAttribute(hwnd, DWMWA_SYSTEMBACKDROP_TYPE, ref none, sizeof(int));
            }
            ApplyAccent(hwnd, ACCENT_DISABLED, 0);
            return;
        }

        if (Environment.OSVersion.Version >= Win11_22H2 && TryNativeAcrylic(hwnd))
            return;

        // 0xAABBGGRR
        uint gradient = ((uint)tintAlpha << 24)
                      | ((tintRgb & 0x0000FF) << 16)
                      | (tintRgb & 0x00FF00)
                      | ((tintRgb & 0xFF0000) >> 16);

        ApplyAccent(hwnd, ACCENT_ENABLE_ACRYLICBLURBEHIND, unchecked((int)gradient));
    }

    private static bool TryNativeAcrylic(IntPtr hwnd)
    {
        try
        {
            int backdrop = 3; // DWMSBT_TRANSIENTWINDOW (acrylic)
            return DwmSetWindowAttribute(hwnd, DWMWA_SYSTEMBACKDROP_TYPE, ref backdrop, sizeof(int)) == 0;
        }
        catch (DllNotFoundException) { return false; }
        catch (EntryPointNotFoundException) { return false; }
    }

    private static void ApplyAccent(IntPtr hwnd, int state, int gradientColor)
    {
        var policy = new AccentPolicy
        {
            AccentState = state,
            AccentFlags = 2, // draw all borders
            GradientColor = gradientColor
        };

        int size = Marshal.SizeOf<AccentPolicy>();
        IntPtr ptr = Marshal.AllocHGlobal(size);
        try
        {
            Marshal.StructureToPtr(policy, ptr, false);
            var data = new WindowCompositionAttributeData
            {
                Attribute = WCA_ACCENT_POLICY,
                Data = ptr,
                SizeOfData = size
            };
            SetWindowCompositionAttribute(hwnd, ref data);
        }
        catch (EntryPointNotFoundException) { /* ancient build: no blur, still usable */ }
        finally { Marshal.FreeHGlobal(ptr); }
    }
}
