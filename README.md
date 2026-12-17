# WidgetDock

A widget dock for Windows 10 and 11. One bar on the top or bottom edge of your
screen holds your apps and live widgets, so the things you check all day are a
glance away instead of an app away.

While the dock is running, the Windows taskbar auto-hides, or hides completely,
or is left exactly as it was. Your choice, and it is a menu item, not a setting
file. **WidgetDock never modifies Windows.** Close it and the taskbar is back as
it was; nothing is written to the registry.

> **Status: early.** The dock, the app list, the widget framework and 31 widgets
> work. The widget catalogue is on its way to 85, and the refracting "liquid
> glass" render layer is not written yet — today the dock uses the Windows
> acrylic backdrop, which looks close and costs almost nothing.

## What works today

- **Your apps.** The apps pinned to your Windows taskbar, plus every open
  window, with a running indicator and click-to-switch.
- **Three zones.** Left, centre and right, each an ordered list of widgets.
- **Top or bottom edge.** Drag the bar up or down and it snaps to the other
  edge. Works on Windows 10 and every Windows 11 build.
- **A gallery, not a config file.** Right-click the dock, choose *Widgets…*, and
  every widget is shown as a card whose preview is the real widget, running.
  Pick a zone at the top, click a card, and it lands on the dock. (The JSON file
  is still there if you prefer it.)
- **Stays out of the way.** The dock is a tool window that never takes focus, so
  it does not appear in Alt+Tab and never steals your cursor mid-task.
- **Out of the way.** The dock hides when a fullscreen game or video covers its
  monitor.
- **Survives an Explorer restart.** The dock re-registers itself and carries on.

### Widgets

31 so far, in eight groups:

| Group | Widgets |
|---|---|
| Clocks | Clock, Date, Flip clock, Analog clock, World clocks |
| System | CPU, RAM, CPU and RAM, Network, Battery, Battery ring, Top CPU, Top RAM, Disk, Uptime, Quick toggles |
| Apps & Files | Apps, Start and search |
| Media & Audio | Now playing (4 sizes), Volume, Microphone |
| Productivity | Todos, Notes, Pomodoro, Timer, Stopwatch, Screen time |
| Weather | Weather |
| AI | AI usage |
| Online & Mail | Connection |

**Battery** is a drawn battery whose fill is the exact charge and whose colour
follows the level — green, amber under 25%, red under 10% — with a bolt while
it is charging. Click it to put the percentage on the left, on the right, or to
hide the number and keep the icon alone. `"BatteryNumber"` is `Left`, `Right`
or `Hidden`.

**Screen time** is sampled from the foreground window and kept in a JSON file on
your PC. Nothing is uploaded anywhere.

**Weather** finds your location by itself and uses
[Open-Meteo](https://open-meteo.com), which needs no API key or account.
Windows location services are asked first, so the coordinates come from the
operating system and nothing leaves the machine to get them. Only if location is
switched off does it fall back to a city-level lookup from your public IP, and
`"AllowIpLocation": false` turns that fallback off. Click the widget to
re-detect, type coordinates by hand, or switch to Fahrenheit.

**AI usage** shows the percentage used in the primary Codex rate-limit window
and the five-hour Claude Code window. Click the widget to sign in with the
Codex CLI and enable account polling. For Claude, choose **Connect Claude
Code…** and configure the copied command in your signed-in CLI's status line.
Claude supplies the measurement during active sessions. Samples expire after
15 minutes or at the reset time, whichever comes first.

**Dock width** is in the right-click menu. Full width is the default. Shorter
presets center the bar with rounded ends while retaining the reserved screen edge.

## Running it

You need the [.NET 8 SDK](https://dotnet.microsoft.com/download) or newer.

```bash
git clone https://github.com/asantavilla/WidgetDock.git
cd WidgetDock
dotnet run --project src/WidgetDock
```

To build a self-contained executable that needs no .NET install:

```bash
dotnet publish src/WidgetDock -c Release -r win-x64 --self-contained -p:PublishSingleFile=true
```

### If the taskbar is missing

It should never happen — the dock restores the taskbar when it closes, and a
sentinel file lets the next launch undo a change a crash left behind. If it does:

- Open Task Manager, find **Windows Explorer**, and choose **Restart**.

## Settings

Everything lives in `%AppData%\WidgetDock\settings.json`:

```json
{
  "Edge": "Bottom",
  "TaskbarMode": "AutoHide",
  "Theme": "Glass",
  "Height": 54,
  "HideOnFullscreen": true,
  "AutoLocation": true,
  "AllowIpLocation": true,
  "BatteryNumber": "Left",
  "ExcludeFromScreenCapture": false,
  "Latitude": 51.5,
  "Longitude": -0.12,
  "WorldClocks": ["GMT Standard Time", "Eastern Standard Time"],
  "Left": ["battery", "volume"],
  "Center": ["apps"],
  "Right": ["cpu-ram", "network", "weather", "clock"]
}
```

`Theme` is `Glass`, `Dark` or `Light`. `TaskbarMode` is `Leave`, `AutoHide` or
`Hide`. Right-click the dock and choose **Reload settings** after editing.

`ExcludeFromScreenCapture` is off by default, so you can screenshot and stream
your own dock. Turning it on sets `WDA_EXCLUDEFROMCAPTURE`, which makes the bar
invisible to every capture API — it is there for the future glass layer, which
would otherwise capture itself.

## How it is put together

```
src/WidgetDock/
  Program.cs            Entry point, single instance, crash-safe taskbar restore
  DockWindow.cs         The bar: zones, context menu, window messages
  WidgetPicker.cs       The Widgets… window
  Interop/              AppBar, taskbar control, backdrop, fullscreen watcher
  Shell/                Window tracking, pinned apps, icon loading
  Services/             One ticker, system stats, audio, media, weather, screen time
  Widgets/              Widget base class, catalogue, and the widgets themselves
  Theme/                Design tokens for the three themes
```

Some notes on the design, in case you want to extend it:

- **One timer for the whole dock.** `Ticker` raises Fast (1s), Normal (5s) and
  Slow (5min). Eighty-five widgets each running a `DispatcherTimer` would keep
  the CPU awake for no reason.
- **Widgets build their own visual tree in code.** No XAML per widget, so adding
  one is a class and a line in `WidgetCatalog`.
- **No Win32 wrapper library.** The P/Invoke surface is hand-written in
  `Interop/NativeMethods.cs`, so there is nothing to keep in sync.
- **A widget that throws does not take the dock down.** Every refresh is wrapped
  and logged to `%AppData%\WidgetDock\widgetdock.log`.

### Adding a widget

```csharp
public sealed class MyWidget : Widget
{
    private TextBlock _text = null!;

    protected override TickRate Rate => TickRate.Normal;

    protected override UIElement Build() =>
        _text = Label("", UI.BodySize, ThemeManager.Foreground);

    protected override void Refresh() => _text.Text = DateTime.Now.ToString("s");
}
```

Then add one line to `WidgetCatalog.All`:

```csharp
new("my-widget", "My widget", System, "What it shows.", () => new MyWidget()),
```

## Known gaps

- **No system tray.** Windows has no public API for hosting the notification
  area. The *Quick toggles* widget opens the relevant settings pages instead.
- **No liquid glass shader yet.** The plan is a D3D11 layer that captures what is
  behind the dock with Windows.Graphics.Capture, refracts it through a rounded
  rectangle SDF, and renders only on frames where the background changed.
- **CPU temperature** needs a kernel driver (LibreHardwareMonitor) and admin
  rights, so it is not in yet.
- **One monitor at a time.** `MonitorIndex` picks which one; a dock per monitor
  is not built yet.

## Licence

MIT. See [LICENSE](LICENSE).

### Start search and sign-in

Run ` .\Install-WidgetDock.ps1 ` in PowerShell from the repository to publish
a per-user Release build and add WidgetDock to Start search. Press the Windows
key, type **WidgetDock**, and press Enter. This build uses the .NET 8 Desktop Runtime.
Right-click the installed dock and toggle **Start at sign-in** to control its
shortcut in your Windows Startup folder.
