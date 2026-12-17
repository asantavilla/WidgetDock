using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using WidgetDock.Theme;
using WidgetDock.Widgets.Controls;

namespace WidgetDock.Widgets.Groups;

/// <summary>Cover art, title and full controls for the current track.</summary>
public sealed class NowPlayingWidget : Widget
{
    private Image _art = null!;
    private Border _artFrame = null!;
    private TextBlock _title = null!, _artist = null!;
    private TextBlock _playGlyph = null!;

    protected override TickRate Rate => TickRate.Fast;

    protected override UIElement Build()
    {
        _art = new Image { Width = 28, Height = 28, Stretch = Stretch.UniformToFill };
        _artFrame = new Border
        {
            Width = 28,
            Height = 28,
            CornerRadius = new CornerRadius(5),
            ClipToBounds = true,
            Child = _art
        };
        _artFrame.SetResourceReference(Border.BackgroundProperty, ThemeManager.HoverBackground);

        _title = Label("Nothing playing", UI.BodySize, ThemeManager.Foreground, FontWeights.SemiBold);
        _artist = Label("", UI.CaptionSize, ThemeManager.ForegroundFaint);
        _title.MaxWidth = _artist.MaxWidth = 130;

        _playGlyph = Glyph("", 12, ThemeManager.Foreground);

        var controls = Row(2,
            ControlButton(Glyph("", 10, ThemeManager.ForegroundMuted), () => _ = Context.Media.PreviousAsync()),
            ControlButton(_playGlyph, () => _ = Context.Media.TogglePlayPauseAsync()),
            ControlButton(Glyph("", 10, ThemeManager.ForegroundMuted), () => _ = Context.Media.NextAsync()));

        return Row(8, _artFrame, Column(_title, _artist), controls);
    }

    internal static Border ControlButton(UIElement content, Action onClick)
    {
        var border = new Border
        {
            Width = 22,
            Height = 22,
            CornerRadius = new CornerRadius(11),
            Background = Brushes.Transparent,
            Cursor = Cursors.Hand,
            Child = content
        };

        border.MouseEnter += (_, _) => border.SetResourceReference(Border.BackgroundProperty, ThemeManager.HoverBackground);
        border.MouseLeave += (_, _) => border.Background = Brushes.Transparent;
        border.MouseLeftButtonUp += (_, _) => onClick();
        return border;
    }

    protected override void Refresh()
    {
        var now = Context.Media.Current;

        if (now is null)
        {
            _title.Text = "Nothing playing";
            _artist.Text = "";
            _art.Source = null;
            _playGlyph.Text = "";
            return;
        }

        _title.Text = string.IsNullOrWhiteSpace(now.Title) ? "Unknown track" : now.Title;
        _artist.Text = now.Artist;
        _art.Source = now.Thumbnail;
        _playGlyph.Text = now.IsPlaying ? "" : "";
    }
}

/// <summary>Title, artist and play/pause in a smaller card.</summary>
public sealed class NowPlayingCompactWidget : Widget
{
    private TextBlock _title = null!, _glyph = null!;

    protected override TickRate Rate => TickRate.Fast;

    protected override UIElement Build()
    {
        _title = Label("Nothing playing", UI.BodySize, ThemeManager.Foreground, FontWeights.SemiBold);
        _title.MaxWidth = 120;
        _glyph = Glyph("", 11, ThemeManager.Foreground);

        return Row(6, _title, NowPlayingWidget.ControlButton(_glyph, () => _ = Context.Media.TogglePlayPauseAsync()));
    }

    protected override void Refresh()
    {
        var now = Context.Media.Current;
        _title.Text = now is null || string.IsNullOrWhiteSpace(now.Title) ? "Nothing playing" : now.Title;
        _glyph.Text = now?.IsPlaying == true ? "" : "";
    }
}

/// <summary>One round play button with the track's progress around it.</summary>
public sealed class NowPlayingMiniWidget : Widget
{
    private Ring _ring = null!;
    private TextBlock _glyph = null!;

    protected override TickRate Rate => TickRate.Fast;

    protected override UIElement Build()
    {
        _ring = new Ring(30) { Thickness = 2 };
        _glyph = Glyph("", 11, ThemeManager.Foreground);

        var stack = new Grid();
        stack.Children.Add(_ring);
        stack.Children.Add(_glyph);
        stack.Cursor = Cursors.Hand;
        stack.Background = Brushes.Transparent;
        stack.MouseLeftButtonUp += (_, _) => _ = Context.Media.TogglePlayPauseAsync();
        return stack;
    }

    protected override void Refresh()
    {
        var now = Context.Media.Current;
        _ring.TrackBrush = ThemeManager.Brush(ThemeManager.ForegroundFaint);
        _ring.ValueBrush = ThemeManager.Brush(ThemeManager.Accent);
        _ring.Value = now?.Progress ?? 0;
        _glyph.Text = now?.IsPlaying == true ? "" : "";
        ToolTip = now is null ? "Nothing playing" : $"{now.Title}\n{now.Artist}";
    }
}

/// <summary>The track with a progress bar and skip.</summary>
public sealed class NowPlayingBarWidget : Widget
{
    private TextBlock _title = null!, _artist = null!, _glyph = null!;
    private LevelBar _progress = null!;

    protected override TickRate Rate => TickRate.Fast;

    protected override UIElement Build()
    {
        _title = Label("Nothing playing", UI.CaptionSize, ThemeManager.Foreground, FontWeights.SemiBold);
        _artist = Label("", 9, ThemeManager.ForegroundFaint);
        _title.MaxWidth = _artist.MaxWidth = 110;

        _progress = new LevelBar(110, 3,
            ThemeManager.Brush(ThemeManager.Accent),
            ThemeManager.Brush(ThemeManager.AccentMuted));
        _progress.Margin = new Thickness(0, 3, 0, 0);

        _glyph = Glyph("", 11, ThemeManager.Foreground);

        return Row(6,
            Column(_title, _artist, _progress),
            NowPlayingWidget.ControlButton(_glyph, () => _ = Context.Media.TogglePlayPauseAsync()),
            NowPlayingWidget.ControlButton(Glyph("", 10, ThemeManager.ForegroundMuted),
                () => _ = Context.Media.NextAsync()));
    }

    protected override void Refresh()
    {
        var now = Context.Media.Current;
        _title.Text = now is null || string.IsNullOrWhiteSpace(now.Title) ? "Nothing playing" : now.Title;
        _artist.Text = now?.Artist ?? "";
        _progress.Value = now?.Progress ?? 0;
        _glyph.Text = now?.IsPlaying == true ? "" : "";
    }
}

/// <summary>Volume for the current output device, with the device name.</summary>
public sealed class VolumeWidget : Widget
{
    private TextBlock _name = null!, _percent = null!, _icon = null!;
    private LevelBar _bar = null!;
    private bool _dragging;

    protected override UIElement Build()
    {
        _icon = Glyph("", 12, ThemeManager.Foreground);
        _name = Label("Speakers", UI.CaptionSize, ThemeManager.Foreground, FontWeights.SemiBold);
        _name.MaxWidth = 90;
        _percent = Label("0%", UI.CaptionSize, ThemeManager.ForegroundFaint);

        _bar = new LevelBar(96, 5,
            ThemeManager.Brush(ThemeManager.Accent),
            ThemeManager.Brush(ThemeManager.AccentMuted));
        _bar.Margin = new Thickness(0, 3, 0, 0);
        _bar.Cursor = Cursors.Hand;
        _bar.MouseLeftButtonDown += OnBarPress;
        _bar.MouseMove += OnBarDrag;
        _bar.MouseLeftButtonUp += OnBarRelease;

        var header = new Grid();
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(_name, 0);
        Grid.SetColumn(_percent, 1);
        header.Children.Add(_name);
        header.Children.Add(_percent);
        header.Width = 96;

        _icon.Cursor = Cursors.Hand;
        var iconHost = new Border { Background = Brushes.Transparent, Child = _icon, Cursor = Cursors.Hand };
        iconHost.MouseLeftButtonUp += (_, _) =>
        {
            Context.Audio.IsMuted = !Context.Audio.IsMuted;
            Refresh();
        };

        return Row(7, iconHost, Column(header, _bar));
    }

    private void OnBarPress(object sender, MouseButtonEventArgs e)
    {
        _dragging = true;
        _bar.CaptureMouse();
        SetFromPoint(e.GetPosition(_bar).X);
    }

    private void OnBarDrag(object sender, MouseEventArgs e)
    {
        if (_dragging) SetFromPoint(e.GetPosition(_bar).X);
    }

    private void OnBarRelease(object sender, MouseButtonEventArgs e)
    {
        _dragging = false;
        _bar.ReleaseMouseCapture();
    }

    private void SetFromPoint(double x)
    {
        float value = (float)Math.Clamp(x / _bar.Width, 0, 1);
        Context.Audio.Volume = value;
        if (value > 0 && Context.Audio.IsMuted) Context.Audio.IsMuted = false;
        Refresh();
    }

    protected override void Refresh()
    {
        if (_dragging) { _bar.Value = Context.Audio.Volume; return; }

        bool muted = Context.Audio.IsMuted;
        float volume = Context.Audio.Volume;

        _name.Text = Context.Audio.OutputDeviceName;
        _percent.Text = muted ? "Muted" : $"{volume * 100:0}%";
        _bar.Value = muted ? 0 : volume;
        _icon.Text = muted ? "" : volume switch
        {
            < 0.01f => "",
            < 0.34f => "",
            < 0.67f => "",
            _ => ""
        };
    }
}

/// <summary>Mute the microphone, and mute the sound, in one place.</summary>
public sealed class MicrophoneWidget : Widget
{
    private Border _mic = null!, _speaker = null!;
    private TextBlock _micGlyph = null!, _speakerGlyph = null!;

    protected override UIElement Build()
    {
        _micGlyph = Glyph("", 13, ThemeManager.Foreground);
        _speakerGlyph = Glyph("", 13, ThemeManager.Foreground);

        _mic = Toggle(_micGlyph, () =>
        {
            Context.Audio.IsMicrophoneMuted = !Context.Audio.IsMicrophoneMuted;
            Refresh();
        });

        _speaker = Toggle(_speakerGlyph, () =>
        {
            Context.Audio.IsMuted = !Context.Audio.IsMuted;
            Refresh();
        });

        return Row(4, _mic, _speaker);
    }

    private static Border Toggle(UIElement content, Action onClick)
    {
        var border = new Border
        {
            Width = 30,
            Height = 30,
            CornerRadius = new CornerRadius(8),
            Background = Brushes.Transparent,
            Cursor = Cursors.Hand,
            Child = content
        };
        border.MouseLeftButtonUp += (_, _) => onClick();
        return border;
    }

    protected override void Refresh()
    {
        bool micMuted = Context.Audio.IsMicrophoneMuted;
        bool muted = Context.Audio.IsMuted;

        _micGlyph.Text = micMuted ? "" : "";
        _speakerGlyph.Text = muted ? "" : "";

        Paint(_mic, _micGlyph, micMuted);
        Paint(_speaker, _speakerGlyph, muted);

        _mic.ToolTip = micMuted ? "Microphone muted" : "Microphone live";
        _speaker.ToolTip = muted ? "Sound muted" : "Sound on";
    }

    private static void Paint(Border border, TextBlock glyph, bool active)
    {
        if (active)
        {
            border.Background = ThemeManager.Brush(ThemeManager.Danger);
            glyph.Foreground = Brushes.White;
        }
        else
        {
            border.SetResourceReference(Border.BackgroundProperty, ThemeManager.HoverBackground);
            glyph.SetResourceReference(TextBlock.ForegroundProperty, ThemeManager.Foreground);
        }
    }
}
