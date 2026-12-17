using System.Windows.Threading;

namespace WidgetDock.Services;

/// <summary>
/// One timer for the whole dock. Eighty-five widgets each running their own
/// <see cref="DispatcherTimer"/> would keep the CPU awake for no reason, so
/// widgets subscribe to a shared cadence instead.
/// </summary>
public sealed class Ticker : IDisposable
{
    private readonly DispatcherTimer _timer;
    private int _seconds;

    /// <summary>Every second. Clocks, stopwatches, now-playing progress.</summary>
    public event EventHandler? Fast;

    /// <summary>Every 5 seconds. CPU, RAM, network, battery.</summary>
    public event EventHandler? Normal;

    /// <summary>Every 5 minutes. Weather, mail, anything over the network.</summary>
    public event EventHandler? Slow;

    public Ticker()
    {
        _timer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromSeconds(1)
        };
        _timer.Tick += OnTick;
    }

    public void Start()
    {
        _timer.Start();
        // Give every widget a value immediately instead of an empty first frame.
        Fast?.Invoke(this, EventArgs.Empty);
        Normal?.Invoke(this, EventArgs.Empty);
        Slow?.Invoke(this, EventArgs.Empty);
    }

    private void OnTick(object? sender, EventArgs e)
    {
        _seconds++;
        Fast?.Invoke(this, EventArgs.Empty);
        if (_seconds % 5 == 0) Normal?.Invoke(this, EventArgs.Empty);
        if (_seconds % 300 == 0) Slow?.Invoke(this, EventArgs.Empty);
    }

    public void Dispose()
    {
        _timer.Stop();
        _timer.Tick -= OnTick;
    }
}
