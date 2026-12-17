using System.Diagnostics;

namespace WidgetDock.Widgets;

/// <summary>
/// Opens a file, folder, settings page or URL with the shell. Everything a
/// widget launches goes through here so failures are logged, not thrown.
/// </summary>
public static class Launcher
{
    public static void Open(string target)
    {
        if (string.IsNullOrWhiteSpace(target)) return;

        try
        {
            Process.Start(new ProcessStartInfo { FileName = target, UseShellExecute = true });
        }
        catch (Exception ex)
        {
            AppPaths.Log($"Could not open '{target}': {ex.Message}");
        }
    }

    public static void Search(string query) =>
        Open("https://duckduckgo.com/?q=" + Uri.EscapeDataString(query));
}
