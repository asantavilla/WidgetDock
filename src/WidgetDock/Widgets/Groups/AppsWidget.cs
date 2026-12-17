using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using WidgetDock.Shell;
using WidgetDock.Theme;

namespace WidgetDock.Widgets.Groups;

/// <summary>
/// The apps pinned to the Windows taskbar, plus every open window. Pinned apps
/// that are not running act as launchers; running ones switch and minimise.
/// </summary>
public sealed class AppsWidget : Widget
{
    private StackPanel _row = null!;
    private List<PinnedApp> _pinned = new();

    protected override TickRate Rate => TickRate.Normal;

    protected override UIElement Build()
    {
        _row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        _pinned = PinnedApps.Load();

        Context.Windows.Changed += OnWindowsChanged;
        Unloaded += (_, _) => Context.Windows.Changed -= OnWindowsChanged;

        return _row;
    }

    private void OnWindowsChanged(object? sender, EventArgs e) => Rebuild();

    protected override void Refresh() => Rebuild();

    private void Rebuild()
    {
        _row.Children.Clear();

        var windows = Context.Windows.Windows.ToList();
        var matchedPins = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // Pinned apps first, in the order Windows keeps them.
        foreach (var pin in _pinned)
        {
            var open = windows.Where(w =>
                !string.IsNullOrEmpty(pin.TargetExe) &&
                string.Equals(w.ExeName, pin.TargetExe, StringComparison.OrdinalIgnoreCase)).ToList();

            if (open.Count > 0) matchedPins.Add(pin.TargetExe);

            _row.Children.Add(open.Count > 0
                ? AppButton(open[0].Icon ?? pin.Icon, open[0].Title, open.Count,
                    open.Any(w => w.IsActive), open.Any(w => w.IsFlashing), () => WindowTracker.Activate(open[0].Handle))
                : AppButton(pin.Icon, pin.Name, 0, false, false, () => PinnedApps.Launch(pin)));
        }

        // Then anything open that is not pinned.
        foreach (var group in windows
                     .Where(w => !matchedPins.Contains(w.ExeName))
                     .GroupBy(w => w.ExeName, StringComparer.OrdinalIgnoreCase))
        {
            var first = group.First();
            _row.Children.Add(AppButton(first.Icon, first.Title, group.Count(),
                group.Any(w => w.IsActive), group.Any(w => w.IsFlashing),
                () => WindowTracker.Activate(first.Handle)));
        }

        if (_row.Children.Count == 0)
            _row.Children.Add(Label("No apps", UI.CaptionSize, ThemeManager.ForegroundFaint));
    }

    private UIElement AppButton(ImageSource? icon, string tooltip, int windowCount,
        bool isActive, bool isFlashing, Action onClick)
    {
        var image = new Image
        {
            Source = icon,
            Width = 22,
            Height = 22,
            Stretch = Stretch.Uniform,
            Opacity = windowCount == 0 ? 0.72 : 1,
            SnapsToDevicePixels = true
        };
        RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);

        // The running indicator: a short bar under the icon, wider when active.
        var indicator = new Border
        {
            Height = 2.5,
            Width = isActive ? 14 : 6,
            CornerRadius = new CornerRadius(2),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(0, 0, 0, 2),
            Visibility = windowCount == 0 ? Visibility.Hidden : Visibility.Visible,
            Background = ThemeManager.Brush(isFlashing ? ThemeManager.Warning
                                          : isActive ? ThemeManager.Accent
                                          : ThemeManager.ForegroundMuted)
        };

        var layers = new Grid();
        layers.Children.Add(image);
        layers.Children.Add(indicator);

        var button = new Border
        {
            Width = 36,
            Height = 36,
            CornerRadius = new CornerRadius(7),
            Background = Brushes.Transparent,
            Cursor = Cursors.Hand,
            ToolTip = windowCount > 1 ? $"{tooltip}  ({windowCount} windows)" : tooltip,
            Child = layers
        };

        if (isActive) button.SetResourceReference(Border.BackgroundProperty, ThemeManager.HoverBackground);

        button.MouseEnter += (_, _) => button.SetResourceReference(Border.BackgroundProperty, ThemeManager.HoverBackground);
        button.MouseLeave += (_, _) =>
        {
            if (isActive) button.SetResourceReference(Border.BackgroundProperty, ThemeManager.HoverBackground);
            else button.Background = Brushes.Transparent;
        };
        button.MouseLeftButtonUp += (_, _) => onClick();

        return button;
    }
}

/// <summary>The Start button, plus search and file explorer.</summary>
public sealed class StartWidget : Widget
{
    protected override UIElement Build() =>
        Row(2,
            Button("", "Start", () => SendWindowsKey()),
            Button("", "Search", () => Launcher.Open("search-ms:")),
            Button("", "File Explorer", () => Launcher.Open("explorer.exe")));

    protected override void Refresh() { }

    private static Border Button(string glyph, string tooltip, Action onClick)
    {
        var border = new Border
        {
            Width = 32,
            Height = 32,
            CornerRadius = new CornerRadius(7),
            Background = Brushes.Transparent,
            Cursor = Cursors.Hand,
            ToolTip = tooltip,
            Child = Glyph(glyph, 15, ThemeManager.Foreground)
        };

        border.MouseEnter += (_, _) => border.SetResourceReference(Border.BackgroundProperty, ThemeManager.HoverBackground);
        border.MouseLeave += (_, _) => border.Background = Brushes.Transparent;
        border.MouseLeftButtonUp += (_, _) => onClick();
        return border;
    }

    private static void SendWindowsKey()
    {
        // Ctrl+Esc opens Start without needing a low-level keyboard hook.
        try
        {
            var info = new INPUT[4];
            info[0] = KeyInput(0x11, false); // Ctrl down
            info[1] = KeyInput(0x1B, false); // Esc down
            info[2] = KeyInput(0x1B, true);
            info[3] = KeyInput(0x11, true);
            SendInput((uint)info.Length, info, Marshal.SizeOf<INPUT>());
        }
        catch (EntryPointNotFoundException ex) { AppPaths.Log($"Start key failed: {ex.Message}"); }
    }

    private static INPUT KeyInput(ushort key, bool up) => new()
    {
        type = 1,
        u = new InputUnion { ki = new KEYBDINPUT { wVk = key, dwFlags = up ? 2u : 0u } }
    };

    [StructLayout(LayoutKind.Sequential)]
    private struct INPUT { public uint type; public InputUnion u; }

    [StructLayout(LayoutKind.Explicit)]
    private struct InputUnion { [FieldOffset(0)] public KEYBDINPUT ki; }

    [StructLayout(LayoutKind.Sequential)]
    private struct KEYBDINPUT
    {
        public ushort wVk, wScan;
        public uint dwFlags, time;
        public IntPtr dwExtraInfo;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint count, INPUT[] inputs, int size);
}
