namespace WidgetDock;

/// <summary>Everything the app writes lives under one folder.</summary>
public static class AppPaths
{
    public static string DataDirectory { get; } = Ensure(Environment.GetEnvironmentVariable("WIDGETDOCK_DATA_DIR") ?? Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "WidgetDock"));

    public static string SettingsFile => Path.Combine(DataDirectory, "settings.json");
    public static string ScreenTimeFile => Path.Combine(DataDirectory, "screentime.json");
    public static string TodosFile => Path.Combine(DataDirectory, "todos.json");
    public static string NotesFile => Path.Combine(DataDirectory, "notes.txt");
    public static string AiUsageFile => Path.Combine(DataDirectory, "ai-usage.json");
    public static string LogFile => Path.Combine(DataDirectory, "widgetdock.log");

    private static string Ensure(string path)
    {
        Directory.CreateDirectory(path);
        return path;
    }

    public static void Log(string message)
    {
        try
        {
            File.AppendAllText(LogFile, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}  {message}{Environment.NewLine}");
        }
        catch (IOException) { }
    }
}
