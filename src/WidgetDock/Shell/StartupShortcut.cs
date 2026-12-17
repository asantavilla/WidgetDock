using System.Runtime.InteropServices;

namespace WidgetDock.Shell;

internal static class StartupShortcut
{
    private static string LinkPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.Startup), "WidgetDock.lnk");

    public static bool Enabled => File.Exists(LinkPath);

    public static void SetEnabled(bool enabled)
    {
        if (!enabled)
        {
            File.Delete(LinkPath);
            return;
        }

        var exe = Path.Combine(AppContext.BaseDirectory, "WidgetDock.exe");
        if (!File.Exists(exe)) throw new FileNotFoundException("WidgetDock.exe is missing.", exe);
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", true)!)!;
        try
        {
            dynamic link = shell.CreateShortcut(LinkPath);
            try
            {
                link.TargetPath = exe;
                link.WorkingDirectory = AppContext.BaseDirectory;
                link.Save();
            }
            finally { Marshal.FinalReleaseComObject(link); }
        }
        finally { Marshal.FinalReleaseComObject(shell); }
    }
}
