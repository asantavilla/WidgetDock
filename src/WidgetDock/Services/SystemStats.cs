using System.Diagnostics;
using System.Net.NetworkInformation;
using static WidgetDock.Interop.NativeMethods;

namespace WidgetDock.Services;

public sealed record ProcessUsage(string Name, double CpuPercent, long WorkingSetBytes);

/// <summary>
/// CPU, memory, network, battery and disk, read straight from Win32 so the app
/// carries no performance-counter dependency.
/// </summary>
public sealed class SystemStats
{
    private ulong _prevIdle, _prevKernel, _prevUser;
    private long _prevRx, _prevTx;
    private DateTime _prevNetSample = DateTime.MinValue;

    private readonly Dictionary<int, (TimeSpan cpu, DateTime at)> _procSamples = new();

    public double CpuPercent { get; private set; }
    public double RamPercent { get; private set; }
    public ulong RamUsedBytes { get; private set; }
    public ulong RamTotalBytes { get; private set; }
    public double DownloadBytesPerSecond { get; private set; }
    public double UploadBytesPerSecond { get; private set; }

    public int BatteryPercent { get; private set; } = -1;
    public bool IsCharging { get; private set; }
    public bool HasBattery { get; private set; }
    public TimeSpan? BatteryRemaining { get; private set; }

    public TimeSpan Uptime => TimeSpan.FromMilliseconds(GetTickCount64());

    public void Sample()
    {
        SampleCpuAndMemory();
        SampleOther();
    }

    public void SampleCpuAndMemory()
    {
        SampleCpu();
        SampleMemory();
    }

    public void SampleOther()
    {
        SampleNetwork();
        SampleBattery();
    }

    private void SampleCpu()
    {
        if (!GetSystemTimes(out var idle, out var kernel, out var user)) return;

        ulong i = idle.Value, k = kernel.Value, u = user.Value;

        if (_prevKernel != 0)
        {
            ulong idleDelta = i - _prevIdle;
            ulong totalDelta = (k - _prevKernel) + (u - _prevUser);
            if (totalDelta > 0)
                CpuPercent = Math.Clamp(100.0 * (totalDelta - idleDelta) / totalDelta, 0, 100);
        }

        _prevIdle = i; _prevKernel = k; _prevUser = u;
    }

    private void SampleMemory()
    {
        var mem = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
        if (!GlobalMemoryStatusEx(ref mem)) return;

        RamTotalBytes = mem.ullTotalPhys;
        RamUsedBytes = mem.ullTotalPhys - mem.ullAvailPhys;
        RamPercent = mem.dwMemoryLoad;
    }

    private void SampleNetwork()
    {
        long rx = 0, tx = 0;
        try
        {
            foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (nic.OperationalStatus != OperationalStatus.Up) continue;
                if (nic.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;

                var stats = nic.GetIPStatistics();
                rx += stats.BytesReceived;
                tx += stats.BytesSent;
            }
        }
        catch (NetworkInformationException) { return; }

        var now = DateTime.UtcNow;
        if (_prevNetSample != DateTime.MinValue)
        {
            double seconds = (now - _prevNetSample).TotalSeconds;
            if (seconds > 0.1)
            {
                DownloadBytesPerSecond = Math.Max(0, (rx - _prevRx) / seconds);
                UploadBytesPerSecond = Math.Max(0, (tx - _prevTx) / seconds);
            }
        }

        _prevRx = rx; _prevTx = tx; _prevNetSample = now;
    }

    private void SampleBattery()
    {
        if (!GetSystemPowerStatus(out var status)) return;

        HasBattery = (status.BatteryFlag & 128) == 0; // 128 = no system battery
        BatteryPercent = status.BatteryLifePercent == 255 ? -1 : status.BatteryLifePercent;
        IsCharging = status.ACLineStatus == 1;
        BatteryRemaining = status.BatteryLifeTime > 0
            ? TimeSpan.FromSeconds(status.BatteryLifeTime)
            : null;
    }

    /// <summary>Top processes by CPU share since the previous call.</summary>
    public List<ProcessUsage> TopByCpu(int count)
    {
        var now = DateTime.UtcNow;
        var results = new List<ProcessUsage>();
        var seen = new HashSet<int>();

        foreach (var p in SafeProcesses())
        {
            try
            {
                seen.Add(p.Id);
                var cpu = p.TotalProcessorTime;

                double percent = 0;
                if (_procSamples.TryGetValue(p.Id, out var prev))
                {
                    double elapsed = (now - prev.at).TotalMilliseconds;
                    if (elapsed > 200)
                        percent = (cpu - prev.cpu).TotalMilliseconds / (elapsed * Environment.ProcessorCount) * 100.0;
                }

                _procSamples[p.Id] = (cpu, now);
                if (percent > 0.05) results.Add(new ProcessUsage(Pretty(p), percent, p.WorkingSet64));
            }
            catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception) { }
            finally { p.Dispose(); }
        }

        foreach (var stale in _procSamples.Keys.Where(k => !seen.Contains(k)).ToList())
            _procSamples.Remove(stale);

        return results.OrderByDescending(r => r.CpuPercent).Take(count).ToList();
    }

    public List<ProcessUsage> TopByMemory(int count)
    {
        var results = new List<ProcessUsage>();
        foreach (var p in SafeProcesses())
        {
            try { results.Add(new ProcessUsage(Pretty(p), 0, p.WorkingSet64)); }
            catch (InvalidOperationException) { }
            finally { p.Dispose(); }
        }

        return results.OrderByDescending(r => r.WorkingSetBytes).Take(count).ToList();
    }

    private static IEnumerable<Process> SafeProcesses()
    {
        Process[] all;
        try { all = Process.GetProcesses(); }
        catch (InvalidOperationException) { yield break; }

        foreach (var p in all) yield return p;
    }

    private static string Pretty(Process p)
    {
        string name = p.ProcessName;
        return name.Length <= 1 ? name : char.ToUpperInvariant(name[0]) + name[1..];
    }

    public static (double total, double free) DiskSpace(string? root = null)
    {
        try
        {
            var drive = new DriveInfo(root ?? Path.GetPathRoot(Environment.SystemDirectory)!);
            return (drive.TotalSize, drive.AvailableFreeSpace);
        }
        catch (Exception ex) when (ex is IOException or ArgumentException or UnauthorizedAccessException)
        {
            return (0, 0);
        }
    }

    public static string FormatBytes(double bytes)
    {
        string[] units = { "B", "KB", "MB", "GB", "TB" };
        int unit = 0;
        while (bytes >= 1024 && unit < units.Length - 1) { bytes /= 1024; unit++; }
        return bytes >= 100 || unit == 0 ? $"{bytes:0} {units[unit]}" : $"{bytes:0.#} {units[unit]}";
    }

    public static string FormatRate(double bytesPerSecond)
    {
        string[] units = { "B/s", "KB/s", "MB/s", "GB/s" };
        int unit = 0;
        double v = bytesPerSecond;
        while (v >= 1024 && unit < units.Length - 1) { v /= 1024; unit++; }
        return $"{v:0} {units[unit]}";
    }
}
