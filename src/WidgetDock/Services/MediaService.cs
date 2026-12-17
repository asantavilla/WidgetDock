using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Foundation;
using Windows.Media.Control;
using Windows.Storage.Streams;

namespace WidgetDock.Services;

public sealed class NowPlaying
{
    public string Title { get; init; } = "";
    public string Artist { get; init; } = "";
    public bool IsPlaying { get; init; }
    public ImageSource? Thumbnail { get; init; }
    public TimeSpan Position { get; init; }
    public TimeSpan Duration { get; init; }

    public double Progress => Duration > TimeSpan.Zero
        ? Math.Clamp(Position.TotalSeconds / Duration.TotalSeconds, 0, 1)
        : 0;
}

/// <summary>
/// Whatever is playing, in any app that reports to Windows. Uses the same
/// system media transport controls the volume flyout reads.
/// </summary>
public sealed class MediaService
{
    private GlobalSystemMediaTransportControlsSessionManager? _manager;
    private string _lastThumbnailKey = "";
    private ImageSource? _lastThumbnail;

    public NowPlaying? Current { get; private set; }

    public event EventHandler? Updated;

    public async Task InitialiseAsync()
    {
        try
        {
            _manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            _manager.CurrentSessionChanged += (_, _) => _ = RefreshAsync();
            await RefreshAsync();
        }
        catch (Exception ex)
        {
            AppPaths.Log($"Media session manager unavailable: {ex.Message}");
        }
    }

    public async Task RefreshAsync()
    {
        var session = _manager?.GetCurrentSession();
        if (session is null)
        {
            if (Current is not null) { Current = null; Raise(); }
            return;
        }

        try
        {
            var props = await session.TryGetMediaPropertiesAsync();
            var playback = session.GetPlaybackInfo();
            var timeline = session.GetTimelineProperties();

            string key = $"{props.Title}|{props.Artist}";
            if (key != _lastThumbnailKey)
            {
                _lastThumbnail = await LoadThumbnailAsync(props.Thumbnail);
                _lastThumbnailKey = key;
            }

            Current = new NowPlaying
            {
                Title = props.Title ?? "",
                Artist = props.Artist ?? "",
                IsPlaying = playback.PlaybackStatus ==
                            GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing,
                Thumbnail = _lastThumbnail,
                Position = timeline.Position,
                Duration = timeline.EndTime - timeline.StartTime
            };
            Raise();
        }
        catch (Exception ex)
        {
            AppPaths.Log($"Media refresh failed: {ex.Message}");
        }
    }

    public async Task TogglePlayPauseAsync() => await Invoke(s => s.TryTogglePlayPauseAsync());
    public async Task NextAsync() => await Invoke(s => s.TrySkipNextAsync());
    public async Task PreviousAsync() => await Invoke(s => s.TrySkipPreviousAsync());

    private async Task Invoke(Func<GlobalSystemMediaTransportControlsSession, IAsyncOperation<bool>> action)
    {
        var session = _manager?.GetCurrentSession();
        if (session is null) return;

        try
        {
            await action(session);
            await RefreshAsync();
        }
        catch (Exception ex)
        {
            AppPaths.Log($"Media command failed: {ex.Message}");
        }
    }

    private static async Task<ImageSource?> LoadThumbnailAsync(IRandomAccessStreamReference? reference)
    {
        if (reference is null) return null;

        try
        {
            using IRandomAccessStreamWithContentType stream = await reference.OpenReadAsync();
            if (stream.Size == 0 || stream.Size > 8 * 1024 * 1024) return null;

            var buffer = new Windows.Storage.Streams.Buffer((uint)stream.Size);
            await stream.ReadAsync(buffer, (uint)stream.Size, InputStreamOptions.None);

            byte[] bytes = new byte[buffer.Length];
            using (var reader = DataReader.FromBuffer(buffer)) reader.ReadBytes(bytes);

            var image = new BitmapImage();
            using (var ms = new MemoryStream(bytes))
            {
                image.BeginInit();
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.StreamSource = ms;
                image.DecodePixelHeight = 64;
                image.EndInit();
            }
            image.Freeze();
            return image;
        }
        catch (Exception ex)
        {
            AppPaths.Log($"Thumbnail decode failed: {ex.Message}");
            return null;
        }
    }

    private void Raise() => Updated?.Invoke(this, EventArgs.Empty);
}
