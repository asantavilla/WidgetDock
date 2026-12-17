using System.Windows;
using System.Windows.Media;
using WidgetDock.Settings;

namespace WidgetDock.Theme;

/// <summary>
/// Design tokens as application resources. Widgets only ever reference these
/// keys with DynamicResource, so switching theme repaints the whole dock
/// without rebuilding a single control.
/// </summary>
public static class ThemeManager
{
    public const string CardBackground = "Dock.CardBackground";
    public const string CardBorder = "Dock.CardBorder";
    public const string BarBackground = "Dock.BarBackground";
    public const string Foreground = "Dock.Foreground";
    public const string ForegroundMuted = "Dock.ForegroundMuted";
    public const string ForegroundFaint = "Dock.ForegroundFaint";
    public const string Accent = "Dock.Accent";
    public const string AccentMuted = "Dock.AccentMuted";
    public const string Positive = "Dock.Positive";
    public const string Warning = "Dock.Warning";
    public const string Danger = "Dock.Danger";
    public const string HoverBackground = "Dock.HoverBackground";

    /// <summary>True when the dock paints its own opaque surface instead of blur.</summary>
    public static bool IsOpaque { get; private set; }

    public static void Apply(DockTheme theme)
    {
        var r = Application.Current.Resources;
        IsOpaque = theme != DockTheme.Glass;

        switch (theme)
        {
            case DockTheme.Glass:
                // Alpha 1, never 0. A layered window passes clicks straight
                // through any fully transparent pixel, which would make the
                // whole bar background dead to the mouse.
                Set(r, BarBackground, Color.FromArgb(0x01, 0, 0, 0));
                Set(r, CardBackground, Color.FromArgb(0x30, 0x10, 0x14, 0x1C));
                Set(r, CardBorder, Color.FromArgb(0x26, 0xFF, 0xFF, 0xFF));
                Set(r, HoverBackground, Color.FromArgb(0x33, 0xFF, 0xFF, 0xFF));
                Set(r, Foreground, Color.FromRgb(0xF2, 0xF5, 0xF9));
                Set(r, ForegroundMuted, Color.FromArgb(0xB3, 0xF2, 0xF5, 0xF9));
                Set(r, ForegroundFaint, Color.FromArgb(0x70, 0xF2, 0xF5, 0xF9));
                break;

            case DockTheme.Dark:
                Set(r, BarBackground, Color.FromArgb(0x01, 0, 0, 0));
                Set(r, CardBackground, Color.FromArgb(0xE6, 0x12, 0x14, 0x17));
                Set(r, CardBorder, Color.FromArgb(0x1F, 0xFF, 0xFF, 0xFF));
                Set(r, HoverBackground, Color.FromArgb(0x2E, 0xFF, 0xFF, 0xFF));
                Set(r, Foreground, Color.FromRgb(0xF4, 0xF4, 0xF5));
                Set(r, ForegroundMuted, Color.FromArgb(0xB8, 0xF4, 0xF4, 0xF5));
                Set(r, ForegroundFaint, Color.FromArgb(0x75, 0xF4, 0xF4, 0xF5));
                break;

            case DockTheme.Light:
                Set(r, BarBackground, Color.FromArgb(0x01, 0, 0, 0));
                Set(r, CardBackground, Color.FromArgb(0xE8, 0xFA, 0xFA, 0xFB));
                Set(r, CardBorder, Color.FromArgb(0x1A, 0x00, 0x00, 0x00));
                Set(r, HoverBackground, Color.FromArgb(0x14, 0x00, 0x00, 0x00));
                Set(r, Foreground, Color.FromRgb(0x18, 0x1B, 0x20));
                Set(r, ForegroundMuted, Color.FromArgb(0xB8, 0x18, 0x1B, 0x20));
                Set(r, ForegroundFaint, Color.FromArgb(0x78, 0x18, 0x1B, 0x20));
                break;
        }

        // Accents stay constant so a widget reads the same in every theme.
        Set(r, Accent, Color.FromRgb(0x38, 0xBD, 0xF8));
        Set(r, AccentMuted, Color.FromArgb(0x5C, 0x38, 0xBD, 0xF8));
        Set(r, Positive, Color.FromRgb(0x34, 0xD3, 0x99));
        Set(r, Warning, Color.FromRgb(0xFB, 0xBF, 0x24));
        Set(r, Danger, Color.FromRgb(0xF8, 0x71, 0x71));
    }

    private static void Set(ResourceDictionary resources, string key, Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        resources[key] = brush;
    }

    public static Brush Brush(string key) => (Brush)Application.Current.Resources[key];
    public static Color Colour(string key) => ((SolidColorBrush)Application.Current.Resources[key]).Color;
}
