using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using WidgetDock.Theme;

namespace WidgetDock.Widgets;

/// <summary>A one-line input dialog, themed to match the dock.</summary>
public sealed class TextPrompt : Window
{
    private readonly TextBox _input;

    private TextPrompt(string title, string prompt, string initial)
    {
        Title = title;
        Width = 380;
        SizeToContent = SizeToContent.Height;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        Background = ThemeManager.Brush(ThemeManager.CardBackground);
        Foreground = ThemeManager.Brush(ThemeManager.Foreground);

        _input = new TextBox
        {
            Text = initial,
            FontSize = 14,
            Padding = new Thickness(8, 6, 8, 6),
            Margin = new Thickness(0, 8, 0, 14)
        };

        var ok = new Button { Content = "OK", Width = 88, IsDefault = true, Padding = new Thickness(0, 4, 0, 4) };
        var cancel = new Button
        {
            Content = "Cancel",
            Width = 88,
            IsCancel = true,
            Margin = new Thickness(8, 0, 0, 0),
            Padding = new Thickness(0, 4, 0, 4)
        };

        ok.Click += (_, _) => { DialogResult = true; Close(); };

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right
        };
        buttons.Children.Add(ok);
        buttons.Children.Add(cancel);

        var layout = new StackPanel { Margin = new Thickness(18) };
        layout.Children.Add(new TextBlock { Text = prompt, FontSize = 13, Opacity = 0.8 });
        layout.Children.Add(_input);
        layout.Children.Add(buttons);

        Content = layout;
        Loaded += (_, _) => { _input.Focus(); _input.SelectAll(); };
        KeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); };
    }

    /// <summary>Returns the entered text, or null if the user cancelled.</summary>
    public static string? Show(string title, string prompt, string initial = "")
    {
        var dialog = new TextPrompt(title, prompt, initial);
        return dialog.ShowDialog() == true ? dialog._input.Text : null;
    }
}
