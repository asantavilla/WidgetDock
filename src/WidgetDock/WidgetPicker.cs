using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using WidgetDock.Settings;
using WidgetDock.Widgets;

namespace WidgetDock;

/// <summary>
/// The Widgetsâ€¦ window. Every widget is shown as a live card â€” the preview is
/// the real widget, running â€” grouped the way the dock groups them. Click a
/// card to drop it into whichever zone is selected at the top.
/// </summary>
public sealed class WidgetPicker : Window
{
    // This window keeps its own dark palette rather than following the dock
    // theme, so the previews always sit on the same background.
    private static readonly Brush Page = Frozen(0x09, 0x09, 0x0B);
    private static readonly Brush Card = Frozen(0x0F, 0x0F, 0x11);
    private static readonly Brush CardHover = Frozen(0x17, 0x17, 0x1B);
    private static readonly Brush Well = Frozen(0x18, 0x18, 0x1B);
    private static readonly Brush Line = Frozen(0x23, 0x23, 0x28);
    private static readonly Brush Ink = Frozen(0xFA, 0xFA, 0xFA);
    private static readonly Brush Muted = Frozen(0x8A, 0x8A, 0x91);
    private static readonly Brush Accent = Frozen(0x38, 0xBD, 0xF8);

    private static readonly FontFamily Face = new("Segoe UI Variable Display, Segoe UI");
    private static readonly FontFamily Icons = new("Segoe Fluent Icons, Segoe MDL2 Assets");

    /// <summary>The one-line description under each group heading.</summary>
    private static readonly Dictionary<string, string> Blurbs = new()
    {
        [WidgetCatalog.Clocks] = "The time, the date, and anywhere else you need to know the hour.",
        [WidgetCatalog.Productivity] = "Screen time, focus timers, a stopwatch, tasks and notes.",
        [WidgetCatalog.System] = "What your PC is doing right now, and the switches you reach for most.",
        [WidgetCatalog.AppsAndFiles] = "Launch, search and open - the job the taskbar used to do.",
        [WidgetCatalog.MediaAndAudio] = "Whatever is playing, in any app that reports to Windows.",
        [WidgetCatalog.Ai] = "How much of your plan you have used, read from a file you keep.",
        [WidgetCatalog.Weather] = "Conditions where you are, found automatically.",
        [WidgetCatalog.OnlineAndMail] = "Whether you are online, and how fast the link replies."
    };

    private readonly DockSettings _settings;
    private readonly WidgetContext _context;
    private readonly Action _onChanged;
    private readonly Dictionary<DockZone, StackPanel> _zonePanels = new();
    private readonly List<ToggleButton> _zoneTabs = new();

    private DockZone _target = DockZone.Right;

    public WidgetPicker(DockSettings settings, WidgetContext context, Action onChanged)
    {
        _settings = settings;
        _context = context;
        _onChanged = onChanged;

        SourceInitialized += (_, _) =>
        {
            var hwnd = new System.Windows.Interop.WindowInteropHelper(this).Handle;
            int dark = 1, caption = 0x0B0909;
            Interop.NativeMethods.DwmSetWindowAttribute(hwnd, 20, ref dark, sizeof(int));
            Interop.NativeMethods.DwmSetWindowAttribute(hwnd, 35, ref caption, sizeof(int));
        };
        Title = "WidgetDock - Widgets";
        Width = 1180;
        Height = 760;
        MinWidth = 880;
        MinHeight = 560;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = Page;
        Foreground = Ink;
        FontFamily = Face;
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(330) });

        var header = BuildHeader();
        Grid.SetRow(header, 0);
        Grid.SetColumnSpan(header, 2);
        root.Children.Add(header);

        var gallery = BuildGallery();
        Grid.SetRow(gallery, 1);
        Grid.SetColumn(gallery, 0);
        root.Children.Add(gallery);

        var rail = BuildRail();
        Grid.SetRow(rail, 1);
        Grid.SetColumn(rail, 1);
        root.Children.Add(rail);

        Content = root;
    }

    // -------------------------------------------------------------- header

    private UIElement BuildHeader()
    {
        var title = new TextBlock
        {
            Text = "Widgets",
            FontSize = 26,
            FontWeight = FontWeights.SemiBold,
            Foreground = Ink
        };

        var subtitle = new TextBlock
        {
            Text = "Pick a card to drop it on the dock. Previews are live.",
            FontSize = 12.5,
            Foreground = Muted,
            Margin = new Thickness(0, 3, 0, 0)
        };

        var left = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        left.Children.Add(title);
        left.Children.Add(subtitle);

        var segmented = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center
        };

        segmented.Children.Add(new TextBlock
        {
            Text = "ADD TO",
            FontSize = 10,
            FontWeight = FontWeights.SemiBold,
            Foreground = Muted,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 10, 0)
        });

        var group = new Border
        {
            CornerRadius = new CornerRadius(9),
            Background = Card,
            BorderBrush = Line,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(3)
        };

        var tabs = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (DockZone zone in Enum.GetValues<DockZone>())
            tabs.Children.Add(ZoneTab(zone));
        group.Child = tabs;
        segmented.Children.Add(group);

        var bar = new Grid { Margin = new Thickness(26, 22, 26, 18) };
        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(left, 0);
        Grid.SetColumn(segmented, 1);
        bar.Children.Add(left);
        bar.Children.Add(segmented);

        return bar;
    }

    private ToggleButton ZoneTab(DockZone zone)
    {
        var label = new TextBlock
        {
            Text = ZoneName(zone),
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(16, 5, 16, 6)
        };

        var skin = new Border { CornerRadius = new CornerRadius(7), Child = label };

        var tab = new ToggleButton
        {
            Content = skin,
            IsChecked = zone == _target,
            Cursor = Cursors.Hand,
            Template = BareButtonTemplate(),
            Tag = zone
        };

        tab.Checked += (_, _) =>
        {
            _target = zone;
            foreach (var other in _zoneTabs)
                if (!ReferenceEquals(other, tab)) other.IsChecked = false;
            PaintTabs();
        };

        // Clicking the selected tab again must not leave nothing selected.
        tab.Unchecked += (_, _) => { if (_target == zone) tab.IsChecked = true; };

        _zoneTabs.Add(tab);
        return tab;
    }

    private void PaintTabs()
    {
        foreach (var tab in _zoneTabs)
        {
            bool on = tab.IsChecked == true;
            var skin = (Border)tab.Content;
            skin.Background = on ? Accent : Brushes.Transparent;
            ((TextBlock)skin.Child).Foreground = on ? Brushes.Black : Muted;
        }
    }

    // ------------------------------------------------------------- gallery

    private UIElement BuildGallery()
    {
        var stack = new StackPanel { Margin = new Thickness(26, 0, 12, 26) };

        foreach (var group in WidgetCatalog.ByGroup())
        {
            stack.Children.Add(new TextBlock
            {
                Text = group.Key,
                FontSize = 19,
                FontWeight = FontWeights.SemiBold,
                Foreground = Ink,
                Margin = new Thickness(0, 18, 0, 2)
            });

            stack.Children.Add(new TextBlock
            {
                Text = Blurbs.TryGetValue(group.Key, out string? blurb) ? blurb : "",
                FontSize = 12,
                Foreground = Muted,
                Margin = new Thickness(0, 0, 0, 12)
            });

            var grid = new UniformGrid { Columns = 3 };
            foreach (var descriptor in group) grid.Children.Add(GalleryCard(descriptor));
            stack.Children.Add(grid);
        }

        var scroller = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = stack
        };

        PaintTabs();
        return scroller;
    }

    private UIElement GalleryCard(WidgetDescriptor descriptor)
    {
        var well = new Border
        {
            Background = Well,
            CornerRadius = new CornerRadius(10),
            Height = 104,
            ClipToBounds = true,
            Child = BuildPreview(descriptor)
        };

        var name = new TextBlock
        {
            Text = descriptor.Name,
            FontSize = 13,
            FontWeight = FontWeights.SemiBold,
            Foreground = Ink,
            Margin = new Thickness(0, 12, 0, 0)
        };

        var description = new TextBlock
        {
            Text = descriptor.Description,
            FontSize = 11.5,
            Foreground = Muted,
            TextWrapping = TextWrapping.Wrap,
            LineHeight = 16,
            MinHeight = 32,
            Margin = new Thickness(0, 3, 0, 0)
        };

        var body = new StackPanel();
        body.Children.Add(well);
        body.Children.Add(name);
        body.Children.Add(description);

        var card = new Border
        {
            Background = Card,
            BorderBrush = Brushes.Transparent,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(14),
            Margin = new Thickness(0, 0, 14, 14),
            Cursor = Cursors.Hand,
            Child = body,
            ToolTip = $"Add {descriptor.Name} to the {ZoneName(_target).ToLowerInvariant()} zone"
        };

        card.MouseEnter += (_, _) =>
        {
            card.Background = CardHover;
            card.BorderBrush = Line;
            card.ToolTip = $"Add {descriptor.Name} to the {ZoneName(_target).ToLowerInvariant()} zone";
        };
        card.MouseLeave += (_, _) =>
        {
            card.Background = Card;
            card.BorderBrush = Brushes.Transparent;
        };
        card.MouseLeftButtonUp += (_, _) =>
        {
            Add(descriptor.Id, _target);
            Flash(card);
        };

        return card;
    }

    /// <summary>
    /// The preview is the real widget, wired to the same services as the dock,
    /// so it ticks along with everything else while this window is open.
    /// </summary>
    private UIElement BuildPreview(WidgetDescriptor descriptor)
    {
        UIElement content;
        try
        {
            var widget = descriptor.Create();
            widget.Initialise(_context);
            content = widget;
        }
        catch (Exception ex)
        {
            AppPaths.Log($"Preview for '{descriptor.Id}' failed: {ex.Message}");
            content = new TextBlock
            {
                Text = "Preview unavailable",
                FontSize = 11,
                Foreground = Muted
            };
        }

        // Sit the widget on the same rounded card the dock gives it.
        var chip = new Border
        {
            Background = Frozen(0x23, 0x23, 0x28),
            CornerRadius = new CornerRadius(11),
            Padding = new Thickness(10, 5, 10, 5),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Child = content
        };

        return chip;
    }

    /// <summary>A brief accent outline, so a click is visibly acknowledged.</summary>
    private static void Flash(Border card)
    {
        card.BorderBrush = Accent;

        var timer = new System.Windows.Threading.DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(320)
        };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            card.BorderBrush = card.IsMouseOver ? Line : Brushes.Transparent;
        };
        timer.Start();
    }

    // ---------------------------------------------------------------- rail

    private UIElement BuildRail()
    {
        var stack = new StackPanel { Margin = new Thickness(12, 0, 26, 26) };

        stack.Children.Add(new TextBlock
        {
            Text = "ON THE DOCK",
            FontSize = 10,
            FontWeight = FontWeights.SemiBold,
            Foreground = Muted,
            Margin = new Thickness(0, 22, 0, 10)
        });

        foreach (DockZone zone in Enum.GetValues<DockZone>())
        {
            stack.Children.Add(new TextBlock
            {
                Text = ZoneName(zone),
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Foreground = Ink,
                Margin = new Thickness(0, 10, 0, 6)
            });

            var panel = new StackPanel();
            _zonePanels[zone] = panel;
            stack.Children.Add(panel);
            RefreshZone(zone);
        }

        return new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = stack
        };
    }

    private void RefreshZone(DockZone zone)
    {
        var panel = _zonePanels[zone];
        panel.Children.Clear();

        var items = _settings.Zone(zone);

        if (items.Count == 0)
        {
            panel.Children.Add(new TextBlock
            {
                Text = "Empty",
                FontSize = 11.5,
                Foreground = Muted,
                Margin = new Thickness(2, 2, 0, 4)
            });
            return;
        }

        for (int i = 0; i < items.Count; i++)
            panel.Children.Add(ZoneRow(zone, i, items[i]));
    }

    private UIElement ZoneRow(DockZone zone, int index, string id)
    {
        var label = new TextBlock
        {
            Text = WidgetCatalog.Find(id)?.Name ?? $"{id} (unknown)",
            FontSize = 12.5,
            Foreground = Ink,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis
        };

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center
        };
        buttons.Children.Add(GlyphButton("îœŽ", "Move earlier", () => Move(zone, index, -1)));
        buttons.Children.Add(GlyphButton("îœ", "Move later", () => Move(zone, index, +1)));
        buttons.Children.Add(GlyphButton("îœ‘", "Remove", () => Remove(zone, index)));

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(label, 0);
        Grid.SetColumn(buttons, 1);
        grid.Children.Add(label);
        grid.Children.Add(buttons);

        var row = new Border
        {
            Background = Card,
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(11, 6, 6, 6),
            Margin = new Thickness(0, 0, 0, 5),
            Child = grid
        };

        row.MouseEnter += (_, _) => row.Background = CardHover;
        row.MouseLeave += (_, _) => row.Background = Card;
        return row;
    }

    private static UIElement GlyphButton(string glyph, string tooltip, Action action)
    {
        var icon = new TextBlock
        {
            Text = glyph,
            FontFamily = Icons,
            FontSize = 10,
            Foreground = Muted,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };

        var button = new Border
        {
            Width = 24,
            Height = 24,
            CornerRadius = new CornerRadius(6),
            Background = Brushes.Transparent,
            Cursor = Cursors.Hand,
            ToolTip = tooltip,
            Child = icon
        };

        button.MouseEnter += (_, _) => { button.Background = Line; icon.Foreground = Ink; };
        button.MouseLeave += (_, _) => { button.Background = Brushes.Transparent; icon.Foreground = Muted; };
        button.MouseLeftButtonUp += (_, e) => { e.Handled = true; action(); };
        return button;
    }

    // ------------------------------------------------------------- actions

    private void Add(string id, DockZone zone)
    {
        _settings.Zone(zone).Add(id);
        Commit(zone);
    }

    private void Remove(DockZone zone, int index)
    {
        var items = _settings.Zone(zone);
        if (index < 0 || index >= items.Count) return;

        items.RemoveAt(index);
        Commit(zone);
    }

    private void Move(DockZone zone, int index, int delta)
    {
        var items = _settings.Zone(zone);
        int target = index + delta;
        if (index < 0 || index >= items.Count || target < 0 || target >= items.Count) return;

        (items[index], items[target]) = (items[target], items[index]);
        Commit(zone);
    }

    private void Commit(DockZone zone)
    {
        _settings.Save();
        RefreshZone(zone);
        _onChanged();
    }

    // ------------------------------------------------------------- helpers

    private static string ZoneName(DockZone zone) => zone == DockZone.Center ? "Centre" : zone.ToString();

    private static SolidColorBrush Frozen(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }

    /// <summary>A button template with no chrome at all, just its content.</summary>
    private static ControlTemplate BareButtonTemplate()
    {
        var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
        return new ControlTemplate(typeof(ToggleButton)) { VisualTree = presenter };
    }
}
