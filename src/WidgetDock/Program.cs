using System.Windows;
using System.Windows.Threading;
using WidgetDock.Interop;
using WidgetDock.Settings;
using WidgetDock.Theme;

namespace WidgetDock;

public static class Program
{
    private static Mutex? _singleInstance;

    [STAThread]
    public static int Main()
    {
        if (Environment.GetCommandLineArgs().Skip(1).SequenceEqual(new[] { "--claude-statusline" })) return Services.AccountUsage.ReceiveClaude();
        // If a previous run was killed while the taskbar was hidden, give it back
        // before doing anything else.


        _singleInstance = new Mutex(true, @"Local\WidgetDock.SingleInstance", out bool isFirst);
        if (!isFirst)
        {
            MessageBox.Show("WidgetDock is already running.", "WidgetDock",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return 0;
        }

        TaskbarController.RecoverFromCrash();
        var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };

        // Dark menus, so the right-click menu does not arrive as a grey slab.
        app.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("/WidgetDock;component/Theme/Menus.xaml", UriKind.Relative)
        });

        // Whatever goes wrong, the user gets their taskbar back.
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            AppPaths.Log($"Fatal: {e.ExceptionObject}");
            SafeRestoreTaskbar();
        };

        app.DispatcherUnhandledException += OnDispatcherException;
        AppDomain.CurrentDomain.ProcessExit += (_, _) => SafeRestoreTaskbar();

        var settings = DockSettings.Load();
        ThemeManager.Apply(settings.Theme);

        var dock = new DockWindow(settings);
        app.MainWindow = dock;
        dock.Show();

        AppPaths.Log("WidgetDock started.");
        return app.Run();
    }

    private static void OnDispatcherException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        AppPaths.Log($"Unhandled UI exception: {e.Exception}");

        // A single bad widget tick should not close the dock.
        e.Handled = true;
    }

    private static void SafeRestoreTaskbar()
    {
        try { TaskbarController.RecoverFromCrash(); }
        catch (Exception ex) { AppPaths.Log($"Taskbar restore failed: {ex.Message}"); }
    }
}
