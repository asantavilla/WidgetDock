using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using WidgetDock.Interop;
using WidgetDock.Services;
using WidgetDock.Settings;
using WidgetDock.Shell;
using WidgetDock.Theme;
using WidgetDock.Widgets;
using static WidgetDock.Interop.NativeMethods;

namespace WidgetDock;

/// <summary>
/// The bar itself: a borderless, always-on-top window pinned to one edge of a
/// monitor, holding three zones of widget cards.
/// </summary>
public sealed class DockWindow : Window
{
    private readonly DockSettings _settings;
    private readonly AppBarHost _appBar = new();
    private readonly TaskbarController _taskbar = new();
    private readonly WindowTracker _windows = new();
    private readonly Ticker _ticker = new();
    private readonly SystemStats _stats = new();
    private readonly AudioService _audio = new();
    private readonly MediaService _media = new();
    private readonly WeatherService _weather = new();
    private readonly ScreenTimeService _screenTime = new();

    private FullscreenWatcher _fullscreen = null!;
    private WidgetContext? _context;
    private StackPanel _left = null!, _centre = null!, _right = null!;
    private Border _bar = null!;
    private IntPtr _hwnd;
    private uint _taskbarCreatedMessage;
    private bool _steppedAside;
    private bool _closing;

    public DockWindow(DockSettings settings)
    {
        _settings = settings;

        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        // Not Brushes.Transparent: a layered window ignores the mouse wherever
        // alpha is 0, which would make the bar background unclickable.
        Background = new SolidColorBrush(Color.FromArgb(0x01, 0, 0, 0));
        Topmost = true;
        ShowInTaskbar = false;
        ShowActivated = false;
        Title = "WidgetDock";
        UseLayoutRounding = true;

        BuildLayout();
    }

    // ------------------------------------------------------------- layout

    private void BuildLayout()
    {
        _left = NewZone(HorizontalAlignment.Left);
        _centre = NewZone(HorizontalAlignment.Center);
        _right = NewZone(HorizontalAlignment.Right);

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        Grid.SetColumn(_left, 0);
        Grid.SetColumn(_centre, 1);
        Grid.SetColumn(_right, 2);
        grid.Children.Add(_left);
        grid.Children.Add(_centre);
        grid.Children.Add(_right);

        _bar = new Border
        {
            Padding = new Thickness(8, 4, 8, 4),
            Child = grid
        };

        Content = _bar;
        ContextMenu = BuildContextMenu();

        // Dragging the bar vertically flips which edge it lives on.
        MouseLeftButtonDown += OnBarDrag;
    }

    private static StackPanel NewZone(HorizontalAlignment alignment) => new()
    {
        Orientation = Orientation.Horizontal,
        HorizontalAlignment = alignment,
        VerticalAlignment = VerticalAlignment.Stretch
    };

    /// <summary>The services every widget is built against, dock or preview.</summary>
    private WidgetContext Context => _context ??= new WidgetContext
    {
        Settings = _settings,
        Ticker = _ticker,
        Stats = _stats,
        Audio = _audio,
        Media = _media,
        Weather = _weather,
        ScreenTime = _screenTime,
        Windows = _windows,
        RequestRebuild = RebuildWidgets
    };

    /// <summary>Tear down the widgets and build them again from settings.</summary>
    public void RebuildWidgets()
    {
        var context = Context;

        Fill(_left, DockZone.Left, context);
        Fill(_centre, DockZone.Center, context);
        Fill(_right, DockZone.Right, context);

        PaintBar();
    }

    /// <summary>
    /// The bar surface. In Glass it is all but invisible, but never fully
    /// transparent, or the mouse would fall through it to the desktop.
    /// </summary>
    private void PaintBar()
    {
        bool compact = _settings.WidthPercent < 100;
        Background = compact ? Brushes.Transparent : new SolidColorBrush(Color.FromArgb(1, 0, 0, 0));
        _bar.CornerRadius = new CornerRadius(compact ? _settings.Height / 2 : 0);
        _bar.Padding = new Thickness(compact ? 18 : 8, 4, compact ? 18 : 8, 4);
        _bar.Background = compact && _settings.Theme == DockTheme.Glass
            ? new SolidColorBrush(Color.FromRgb(28,31,36))
            : ThemeManager.IsOpaque
        ? ThemeManager.Brush(ThemeManager.CardBackground)
        : ThemeManager.Brush(ThemeManager.BarBackground);
    }

    private void Fill(StackPanel zone, DockZone which, WidgetContext context)
    {
        zone.Children.Clear();

        foreach (string id in _settings.Zone(which))
        {
            var descriptor = WidgetCatalog.Find(id);
            if (descriptor is null)
            {
                AppPaths.Log($"Unknown widget id '{id}' in settings; skipped.");
                continue;
            }

            Widget widget;
            try
            {
                widget = descriptor.Create();
                widget.Initialise(context);
            }
            catch (Exception ex)
            {
                AppPaths.Log($"Widget '{id}' failed to build: {ex}");
                continue;
            }

            zone.Children.Add(Card(widget, zone.Children.Count > 0));
        }
    }

    /// <summary>Wraps a widget in the rounded card every widget sits in.</summary>
    private Border Card(Widget widget, bool spaced)
    {
        var card = new Border
        {
            CornerRadius = new CornerRadius(_settings.CardRadius),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(9, 3, 9, 3),
            Margin = new Thickness(spaced ? _settings.CardGap : 0, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Stretch,
            Child = widget
        };

        card.SetResourceReference(Border.BackgroundProperty, ThemeManager.CardBackground);
        card.SetResourceReference(Border.BorderBrushProperty, ThemeManager.CardBorder);
        return card;
    }

    // ------------------------------------------------------------ lifetime

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);

        _hwnd = new WindowInteropHelper(this).Handle;
        var source = HwndSource.FromHwnd(_hwnd)!;
        source.AddHook(WndProc);

        // Off by default: people want to screenshot their own dock. This exists
        // for the glass layer, which must not capture itself when it lands.
        if (_settings.ExcludeFromScreenCapture)
            SetWindowDisplayAffinity(_hwnd, WDA_EXCLUDEFROMCAPTURE);

        // The dock is furniture, not an app:
        //   WS_EX_TOOLWINDOW  keeps it out of Alt+Tab and the window switcher,
        //   WS_EX_NOACTIVATE  stops it ever taking focus from what you are using.
        long exStyle = GetWindowLongPtr(_hwnd, GWL_EXSTYLE);
        SetWindowLongPtr(_hwnd, GWL_EXSTYLE, exStyle | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE);

        _taskbarCreatedMessage = RegisterWindowMessageW("TaskbarCreated");

        _appBar.Register(_hwnd);
        _appBar.PositionChanged += (_, _) => Reposition();
        _appBar.FullScreenAppChanged += (_, full) => StepAside(full);

        _windows.Attach(_hwnd);

        _fullscreen = new FullscreenWatcher(() => _hwnd);
        _fullscreen.Changed += (_, full) => StepAside(full);

        ApplyTheme();
        Reposition();
        RebuildWidgets();

        _taskbar.Apply(_settings.TaskbarMode);
        if (_settings.HideOnFullscreen) _fullscreen.Start();

        _ticker.Fast += (_, _) => _stats.SampleCpuAndMemory();
        _ticker.Normal += (_, _) => { _stats.SampleOther(); _windows.PruneInactiveWindows(); };
        _ticker.Fast += (_, _) => _taskbar.MaintainHidden();
        _ticker.Fast += (_, _) => _ = _media.RefreshAsync();

        _stats.Sample();
        _screenTime.Start();
        _ticker.Start();

        _ = _media.InitialiseAsync();
    }

    public void ApplyTheme()
    {
        ThemeManager.Apply(_settings.Theme);

        Backdrop.Apply(_hwnd,
            blur: _settings.Theme == DockTheme.Glass && _settings.WidthPercent >= 100,
            tintAlpha: 0x40,
            tintRgb: 0x0B0F14);

        if (_bar is not null) PaintBar();
    }

    /// <summary>Claim the strip of screen the dock sits on.</summary>
    public void Reposition()
    {
        if (_hwnd == IntPtr.Zero) return;

        var monitors = GetMonitors();
        if (monitors.Count == 0) return;

        var monitor = monitors[Math.Clamp(_settings.MonitorIndex, 0, monitors.Count - 1)];

        double scale = GetScale(_hwnd);
        int thickness = (int)Math.Round(_settings.Height * scale);

        var granted = _appBar.Reserve(_settings.Edge, monitor, thickness);

        int width = granted.Width * Math.Clamp(_settings.WidthPercent, 50, 100) / 100;
        SetWindowPos(_hwnd, HWND_TOPMOST,
            granted.Left + (granted.Width - width) / 2, granted.Top, width, granted.Height,
            SWP_NOACTIVATE | SWP_SHOWWINDOW);
    }

    /// <summary>Slide out of the way for a fullscreen game or video.</summary>
    private void StepAside(bool aside)
    {
        if (!_settings.HideOnFullscreen || _steppedAside == aside) return;

        _steppedAside = aside;
        Visibility = aside ? Visibility.Hidden : Visibility.Visible;
        if (!aside) Reposition();
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == _appBar.CallbackMessage)
        {
            _appBar.HandleCallback(wParam, lParam);
            handled = true;
        }
        else if (msg == _windows.ShellHookMessage)
        {
            _windows.HandleShellMessage(wParam, lParam);
            handled = true;
        }
        else if (msg == _taskbarCreatedMessage)
        {
            // Explorer restarted: our appbar and taskbar state are gone.
            AppPaths.Log("Explorer restarted; re-applying dock state.");
            Dispatcher.BeginInvoke(() =>
            {
                _taskbar.Reapply();
                Reposition();
                _windows.Refresh();
            });
        }
        else if (msg is 0x007E /* WM_DISPLAYCHANGE */ or 0x02E0 /* WM_DPICHANGED */)
        {
            Dispatcher.BeginInvoke(Reposition);
        }

        return IntPtr.Zero;
    }

    private void OnBarDrag(object sender, MouseButtonEventArgs e)
    {
        // Only the bar background drags, never a widget.
        if (e.OriginalSource is not (Border or Grid or StackPanel)) return;

        var start = PointToScreen(e.GetPosition(this));
        MouseEventHandler? move = null;
        MouseButtonEventHandler? up = null;

        move = (_, args) =>
        {
            var now = PointToScreen(args.GetPosition(this));
            double delta = now.Y - start.Y;
            if (Math.Abs(delta) < 60) return;

            var wanted = delta < 0 ? DockEdge.Top : DockEdge.Bottom;
            if (wanted != _settings.Edge) SetEdge(wanted);

            ReleaseMouseCapture();
            MouseMove -= move;
            MouseLeftButtonUp -= up;
        };

        up = (_, _) =>
        {
            ReleaseMouseCapture();
            MouseMove -= move;
            MouseLeftButtonUp -= up;
        };

        CaptureMouse();
        MouseMove += move;
        MouseLeftButtonUp += up;
    }

    // -------------------------------------------------------- context menu

    private ContextMenu BuildContextMenu()
    {
        var menu = new ContextMenu();

        menu.Items.Add(Item("Widgets…", OpenPicker));
        menu.Items.Add(new Separator());

        var edge = new MenuItem { Header = "Position" };
        Choice(edge, "Top", () => _settings.Edge == DockEdge.Top, () => SetEdge(DockEdge.Top));
        Choice(edge, "Bottom", () => _settings.Edge == DockEdge.Bottom, () => SetEdge(DockEdge.Bottom));
        menu.Items.Add(edge);
        var widthMenu = new MenuItem { Header = "Dock width" };
        foreach (int percent in new[] { 100, 95, 90, 85, 80 })
        {
            var option = Item(percent == 100 ? "Full width" : $"{percent}%", () =>
            {
                _settings.WidthPercent = percent;
                _settings.Save();
                ApplyTheme();
                Reposition();
            });
            option.IsCheckable = true;
            widthMenu.SubmenuOpened += (_, _) => option.IsChecked = _settings.WidthPercent == percent;
            widthMenu.Items.Add(option);
        }
        menu.Items.Add(widthMenu);

        var theme = new MenuItem { Header = "Theme" };
        foreach (DockTheme value in Enum.GetValues<DockTheme>())
            Choice(theme, value.ToString(), () => _settings.Theme == value, () => SetTheme(value));
        menu.Items.Add(theme);

        var taskbar = new MenuItem { Header = "Windows taskbar" };
        Choice(taskbar, "Leave it alone", () => _settings.TaskbarMode == TaskbarMode.Leave, () => SetTaskbar(TaskbarMode.Leave));
        Choice(taskbar, "Auto-hide", () => _settings.TaskbarMode == TaskbarMode.AutoHide, () => SetTaskbar(TaskbarMode.AutoHide));
        Choice(taskbar, "Hide completely", () => _settings.TaskbarMode == TaskbarMode.Hide, () => SetTaskbar(TaskbarMode.Hide));
        menu.Items.Add(taskbar);

        var startup = new MenuItem { Header = "Start at sign-in", IsCheckable = true };
        menu.Opened += (_, _) => startup.IsChecked = StartupShortcut.Enabled;
        startup.Click += (_, _) =>
        {
            try { StartupShortcut.SetEnabled(startup.IsChecked); }
            catch (Exception ex)
            {
                startup.IsChecked = StartupShortcut.Enabled;
                MessageBox.Show(ex.Message, "Could not update startup shortcut");
            }
        };
        menu.Items.Add(startup);

        menu.Items.Add(new Separator());
        menu.Items.Add(Item("Open settings file", () => Launcher.Open(AppPaths.SettingsFile)));
        menu.Items.Add(Item("Reload settings", ReloadSettings));
        menu.Items.Add(new Separator());
        menu.Items.Add(Item("Exit WidgetDock", Close));

        return menu;
    }

    private void OpenPicker()
    {
        // One at a time, and bring the open one forward instead of stacking.
        foreach (Window window in Application.Current.Windows)
        {
            if (window is not WidgetPicker open) continue;
            open.Activate();
            return;
        }

        new WidgetPicker(_settings, Context, RebuildWidgets).Show();
    }

    private static void Choice(MenuItem parent, string header, Func<bool> selected, Action apply)
    {
        var item = Item(header, apply);
        item.IsCheckable = true;
        parent.SubmenuOpened += (_, _) => item.IsChecked = selected();
        parent.Items.Add(item);
    }

    private static MenuItem Item(string header, Action action)
    {
        var item = new MenuItem { Header = header };
        item.Click += (_, _) => action();
        return item;
    }

    private void SetEdge(DockEdge edge)
    {
        _settings.Edge = edge;
        _settings.Save();
        Reposition();
    }

    private void SetTheme(DockTheme theme)
    {
        _settings.Theme = theme;
        _settings.Save();
        ApplyTheme();
    }

    private void SetTaskbar(TaskbarMode mode)
    {
        _settings.TaskbarMode = mode;
        _settings.Save();
        _taskbar.Apply(mode);
    }

    private void ReloadSettings()
    {
        var reloaded = DockSettings.Load();

        _settings.Left = reloaded.Left;
        _settings.Center = reloaded.Center;
        _settings.Right = reloaded.Right;
        _settings.Theme = reloaded.Theme;
        _settings.Edge = reloaded.Edge;
        _settings.TaskbarMode = reloaded.TaskbarMode;
        _taskbar.Apply(_settings.TaskbarMode);
        _settings.Height = reloaded.Height;
        _settings.WidthPercent = reloaded.WidthPercent;
        _settings.WorldClocks = reloaded.WorldClocks;
        _settings.Latitude = reloaded.Latitude;
        _settings.Longitude = reloaded.Longitude;
        _settings.LocationName = reloaded.LocationName;
        _settings.LocationResolvedUtc = reloaded.LocationResolvedUtc;
        _settings.AutoLocation = reloaded.AutoLocation;
        _settings.AllowIpLocation = reloaded.AllowIpLocation;
        _settings.Fahrenheit = reloaded.Fahrenheit;
        _settings.ShowSeconds = reloaded.ShowSeconds;
        _settings.TwentyFourHourClock = reloaded.TwentyFourHourClock;
        _settings.BatteryNumber = reloaded.BatteryNumber;

        ApplyTheme();
        Reposition();
        RebuildWidgets();
    }

    // ------------------------------------------------------------ shutdown

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        if (_closing) return;
        _closing = true;

        // Order matters: give the taskbar back before anything else can fail.
        _taskbar.Restore();
        _fullscreen?.Dispose();
        _appBar.Dispose();
        _windows.Dispose();
        _screenTime.Dispose();
        _ticker.Dispose();

        base.OnClosing(e);
    }
}
