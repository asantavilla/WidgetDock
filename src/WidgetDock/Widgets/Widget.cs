using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using WidgetDock.Services;
using WidgetDock.Settings;
using WidgetDock.Theme;

namespace WidgetDock.Widgets;

/// <summary>Services every widget is handed when it is created.</summary>
public sealed class WidgetContext
{
    public required DockSettings Settings { get; init; }
    public required Ticker Ticker { get; init; }
    public required SystemStats Stats { get; init; }
    public required AudioService Audio { get; init; }
    public required MediaService Media { get; init; }
    public required WeatherService Weather { get; init; }
    public required ScreenTimeService ScreenTime { get; init; }
    public required Shell.WindowTracker Windows { get; init; }

    /// <summary>Raised when a widget changes a setting that needs a dock rebuild.</summary>
    public Action? RequestRebuild { get; init; }
}

/// <summary>
/// Base class for every widget. A widget is a small control that fills itself
/// in on a tick; it owns no timer and no thread of its own.
/// </summary>
public abstract class Widget : UserControl
{
    protected WidgetContext Context { get; private set; } = null!;

    /// <summary>How often this widget wants <see cref="Refresh"/> called.</summary>
    protected virtual TickRate Rate => TickRate.Normal;

    public void Initialise(WidgetContext context)
    {
        Context = context;
        VerticalAlignment = VerticalAlignment.Stretch;

        Content = Build();

        Loaded += (_, _) => Subscribe();
        Unloaded += (_, _) => Unsubscribe();
    }

    /// <summary>Build the visual tree once. Called before the first refresh.</summary>
    protected abstract UIElement Build();

    /// <summary>Pull fresh values into the controls built above.</summary>
    protected abstract void Refresh();

    private void Subscribe()
    {
        switch (Rate)
        {
            case TickRate.Fast: Context.Ticker.Fast += OnTick; break;
            case TickRate.Normal: Context.Ticker.Normal += OnTick; break;
            case TickRate.Slow: Context.Ticker.Slow += OnTick; break;
        }
        SafeRefresh();
    }

    private void Unsubscribe()
    {
        Context.Ticker.Fast -= OnTick;
        Context.Ticker.Normal -= OnTick;
        Context.Ticker.Slow -= OnTick;
    }

    private void OnTick(object? sender, EventArgs e) => SafeRefresh();

    /// <summary>One broken widget must never take the dock down with it.</summary>
    private void SafeRefresh()
    {
        try { Refresh(); }
        catch (Exception ex) { AppPaths.Log($"Widget {GetType().Name} refresh failed: {ex}"); }
    }

    // --------------------------------------------------------- build helpers

    protected static TextBlock Label(string text, double size, string colourKey, FontWeight? weight = null)
    {
        var block = new TextBlock
        {
            Text = text,
            FontSize = size,
            FontFamily = UI.Font,
            FontWeight = weight ?? FontWeights.Normal,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        // A resource reference, not a snapshot, so a theme switch repaints it.
        block.SetResourceReference(TextBlock.ForegroundProperty, colourKey);
        return block;
    }

    protected static TextBlock Glyph(string glyph, double size, string colourKey)
    {
        var block = new TextBlock
        {
            Text = glyph,
            FontSize = size,
            FontFamily = UI.IconFont,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center
        };
        block.SetResourceReference(TextBlock.ForegroundProperty, colourKey);
        return block;
    }

    protected static StackPanel Row(double spacing, params UIElement[] children)
    {
        var panel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center
        };

        for (int i = 0; i < children.Length; i++)
        {
            if (i > 0 && children[i] is FrameworkElement fe)
                fe.Margin = new Thickness(spacing, 0, 0, 0);
            panel.Children.Add(children[i]);
        }

        return panel;
    }

    protected static StackPanel Column(params UIElement[] children)
    {
        var panel = new StackPanel
        {
            Orientation = Orientation.Vertical,
            VerticalAlignment = VerticalAlignment.Center
        };
        foreach (var child in children) panel.Children.Add(child);
        return panel;
    }
}

public enum TickRate { Fast, Normal, Slow }

/// <summary>Shared visual constants so every widget looks like the same product.</summary>
public static class UI
{
    public static readonly FontFamily Font = new("Segoe UI Variable Display, Segoe UI Variable, Segoe UI");
    public static readonly FontFamily IconFont = new("Segoe Fluent Icons, Segoe MDL2 Assets");

    public const double TitleSize = 12.5;
    public const double BodySize = 11.5;
    public const double CaptionSize = 9.5;
    public const double BigSize = 15;
}
