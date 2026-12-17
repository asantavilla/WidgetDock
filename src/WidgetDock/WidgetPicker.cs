using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using WidgetDock.Settings;
using WidgetDock.Theme;
using WidgetDock.Widgets;

namespace WidgetDock;

/// <summary>
/// The Widgets… window: every widget on the left, the three dock zones on the
/// right. Add, remove and reorder, and the dock rebuilds as you go.
/// </summary>
public sealed class WidgetPicker : Window
{
    private readonly DockSettings _settings;
    private readonly Action _onChanged;
    private readonly Dictionary<DockZone, ListBox> _zoneLists = new();

    public WidgetPicker(DockSettings settings, Action onChanged)
    {
        _settings = settings;
        _onChanged = onChanged;

        Title = "WidgetDock - Widgets";
        Width = 880;
        Height = 560;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = new SolidColorBrush(Color.FromRgb(0x13, 0x15, 0x19));
        Foreground = ThemeManager.Brush(ThemeManager.Foreground);

        var layout = new Grid { Margin = new Thickness(18) };
        layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.35, GridUnitType.Star) });
        layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(18) });
        layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var catalogue = BuildCatalogue();
        var zones = BuildZones();

        Grid.SetColumn(catalogue, 0);
        Grid.SetColumn(zones, 2);
        layout.Children.Add(catalogue);
        layout.Children.Add(zones);

        Content = layout;
    }

    // ----------------------------------------------------------- catalogue

    private UIElement BuildCatalogue()
    {
        var panel = new StackPanel();

        foreach (var group in WidgetCatalog.ByGroup())
        {
            panel.Children.Add(new TextBlock
            {
                Text = group.Key.ToUpperInvariant(),
                FontSize = 10.5,
                FontWeight = FontWeights.SemiBold,
                Opacity = 0.5,
                Margin = new Thickness(0, 14, 0, 6),
                Foreground = Foreground
            });

            foreach (var descriptor in group)
                panel.Children.Add(CatalogueRow(descriptor));
        }

        return new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = panel
        };
    }

    private UIElement CatalogueRow(WidgetDescriptor descriptor)
    {
        var name = new TextBlock
        {
            Text = descriptor.Name,
            FontSize = 13,
            FontWeight = FontWeights.SemiBold,
            Foreground = Foreground
        };

        var description = new TextBlock
        {
            Text = descriptor.Description,
            FontSize = 11,
            Opacity = 0.6,
            TextWrapping = TextWrapping.Wrap,
            Foreground = Foreground,
            Margin = new Thickness(0, 1, 0, 0)
        };

        var text = new StackPanel();
        text.Children.Add(name);
        text.Children.Add(description);

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center
        };

        foreach (DockZone zone in Enum.GetValues<DockZone>())
        {
            var button = new Button
            {
                Content = zone.ToString(),
                Width = 62,
                Margin = new Thickness(4, 0, 0, 0),
                Padding = new Thickness(0, 3, 0, 3),
                ToolTip = $"Add {descriptor.Name} to the {zone.ToString().ToLowerInvariant()} of the dock"
            };
            var captured = zone;
            button.Click += (_, _) => Add(descriptor.Id, captured);
            buttons.Children.Add(button);
        }

        var row = new Grid { Margin = new Thickness(0, 5, 0, 5) };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(text, 0);
        Grid.SetColumn(buttons, 1);
        row.Children.Add(text);
        row.Children.Add(buttons);

        return new Border
        {
            Padding = new Thickness(10, 6, 10, 6),
            CornerRadius = new CornerRadius(8),
            Background = new SolidColorBrush(Color.FromArgb(0x14, 0xFF, 0xFF, 0xFF)),
            Margin = new Thickness(0, 0, 10, 4),
            Child = row
        };
    }

    // --------------------------------------------------------------- zones

    private UIElement BuildZones()
    {
        var panel = new StackPanel();

        panel.Children.Add(new TextBlock
        {
            Text = "ON THE DOCK",
            FontSize = 10.5,
            FontWeight = FontWeights.SemiBold,
            Opacity = 0.5,
            Margin = new Thickness(0, 14, 0, 6),
            Foreground = Foreground
        });

        foreach (DockZone zone in Enum.GetValues<DockZone>())
            panel.Children.Add(ZoneBlock(zone));

        return new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = panel
        };
    }

    private UIElement ZoneBlock(DockZone zone)
    {
        var list = new ListBox
        {
            Height = 118,
            Background = new SolidColorBrush(Color.FromArgb(0x14, 0xFF, 0xFF, 0xFF)),
            Foreground = Foreground,
            BorderThickness = new Thickness(0)
        };
        _zoneLists[zone] = list;

        var up = SmallButton("Up", () => Move(zone, -1));
        var down = SmallButton("Down", () => Move(zone, +1));
        var remove = SmallButton("Remove", () => Remove(zone));

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 5, 0, 0) };
        buttons.Children.Add(up);
        buttons.Children.Add(down);
        buttons.Children.Add(remove);

        var block = new StackPanel { Margin = new Thickness(0, 0, 0, 14) };
        block.Children.Add(new TextBlock
        {
            Text = zone.ToString(),
            FontSize = 12.5,
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 0, 0, 5),
            Foreground = Foreground
        });
        block.Children.Add(list);
        block.Children.Add(buttons);

        RefreshZone(zone);
        return block;
    }

    private Button SmallButton(string text, Action action)
    {
        var button = new Button
        {
            Content = text,
            Width = 72,
            Margin = new Thickness(0, 0, 5, 0),
            Padding = new Thickness(0, 3, 0, 3)
        };
        button.Click += (_, _) => action();
        return button;
    }

    private void RefreshZone(DockZone zone)
    {
        var list = _zoneLists[zone];
        int selected = list.SelectedIndex;

        list.Items.Clear();
        foreach (string id in _settings.Zone(zone))
            list.Items.Add(WidgetCatalog.Find(id)?.Name ?? $"{id}  (unknown)");

        if (selected >= 0 && selected < list.Items.Count) list.SelectedIndex = selected;
    }

    // ------------------------------------------------------------- actions

    private void Add(string id, DockZone zone)
    {
        _settings.Zone(zone).Add(id);
        Commit(zone);
    }

    private void Remove(DockZone zone)
    {
        int index = _zoneLists[zone].SelectedIndex;
        var items = _settings.Zone(zone);
        if (index < 0 || index >= items.Count) return;

        items.RemoveAt(index);
        Commit(zone);
    }

    private void Move(DockZone zone, int delta)
    {
        var list = _zoneLists[zone];
        var items = _settings.Zone(zone);

        int index = list.SelectedIndex;
        int target = index + delta;
        if (index < 0 || target < 0 || target >= items.Count) return;

        (items[index], items[target]) = (items[target], items[index]);
        Commit(zone);
        list.SelectedIndex = target;
    }

    private void Commit(DockZone zone)
    {
        _settings.Save();
        RefreshZone(zone);
        _onChanged();
    }
}
