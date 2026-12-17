using System.Diagnostics;
using System.Text;
using System.Windows.Media;

namespace WidgetDock.Shell;

public sealed class PinnedApp
{
    public string Name { get; init; } = "";
    public string ShortcutPath { get; init; } = "";
    public string? TargetPath { get; init; }
    public ImageSource? Icon { get; init; }

    public string TargetExe => TargetPath is null ? "" : Path.GetFileName(TargetPath);
}

/// <summary>
/// Reads the apps pinned to the Windows taskbar. They are plain .lnk files in a
/// well-known folder, so nothing here depends on taskbar internals.
/// </summary>
public static class PinnedApps
{
    private static string PinFolder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        @"Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar");

    public static List<PinnedApp> Load()
    {
        var apps = new List<PinnedApp>();
        if (!Directory.Exists(PinFolder)) return apps;

        foreach (var lnk in Directory.EnumerateFiles(PinFolder, "*.lnk").OrderBy(p => p))
        {
            string? target = ShellLink.ResolveTarget(lnk);
            apps.Add(new PinnedApp
            {
                Name = Path.GetFileNameWithoutExtension(lnk),
                ShortcutPath = lnk,
                TargetPath = target,
                Icon = IconLoader.ForFile(target ?? lnk)
            });
        }

        return apps;
    }

    public static void Launch(PinnedApp app)
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = app.ShortcutPath,
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            AppPaths.Log($"Failed to launch {app.Name}: {ex.Message}");
        }
    }
}

/// <summary>Minimal IShellLink interop, enough to read a shortcut's target.</summary>
internal static class ShellLink
{
    public static string? ResolveTarget(string shortcutPath)
    {
        try
        {
            var link = (IShellLinkW)new ShellLinkCoClass();
            ((IPersistFile)link).Load(shortcutPath, 0);

            var sb = new StringBuilder(260);
            link.GetPath(sb, sb.Capacity, IntPtr.Zero, 0);

            string path = sb.ToString();
            return string.IsNullOrWhiteSpace(path) ? null : path;
        }
        catch (COMException) { return null; }
        catch (InvalidCastException) { return null; }
        catch (IOException) { return null; }
    }

    [ComImport, Guid("00021401-0000-0000-C000-000000000046")]
    private class ShellLinkCoClass { }

    [ComImport, Guid("000214F9-0000-0000-C000-000000000046"),
     InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellLinkW
    {
        void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder file,
            int maxPath, IntPtr findData, uint flags);
        void GetIDList(out IntPtr ppidl);
        void SetIDList(IntPtr pidl);
        void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder name, int maxName);
        void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string name);
        void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder dir, int maxPath);
        void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string dir);
        void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder args, int maxArgs);
        void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string args);
        void GetHotkey(out short hotkey);
        void SetHotkey(short hotkey);
        void GetShowCmd(out int showCmd);
        void SetShowCmd(int showCmd);
        void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder iconPath,
            int iconPathLength, out int iconIndex);
        void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string iconPath, int iconIndex);
        void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string relPath, uint reserved);
        void Resolve(IntPtr hwnd, uint flags);
        void SetPath([MarshalAs(UnmanagedType.LPWStr)] string path);
    }

    [ComImport, Guid("0000010b-0000-0000-C000-000000000046"),
     InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPersistFile
    {
        void GetClassID(out Guid classId);
        [PreserveSig] int IsDirty();
        void Load([MarshalAs(UnmanagedType.LPWStr)] string fileName, uint mode);
        void Save([MarshalAs(UnmanagedType.LPWStr)] string? fileName, bool remember);
        void SaveCompleted([MarshalAs(UnmanagedType.LPWStr)] string fileName);
        void GetCurFile([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder fileName);
    }
}
