using System.Diagnostics;
using System.Text.Json;

namespace WidgetDock.Services;

public static class AccountUsage
{
    public static string? FindCli(string name) =>
        (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator)
        .Select(p => p.Trim('"')).Where(Path.IsPathFullyQualified)
        .Select(p => Path.Combine(p, name + ".exe")).FirstOrDefault(File.Exists);

    public static async Task<double?> CodexAsync()
    {
        string? exe = FindCli("codex");
        if (exe is null) return null;
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        using var process = new Process { StartInfo = new ProcessStartInfo(exe, "app-server")
        {
            WorkingDirectory = AppPaths.DataDirectory, UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true
        }};
        process.Start();
        process.BeginErrorReadLine();
        try
        {
            async Task<JsonElement> Request(int id, string method, object args)
            {
                await process.StandardInput.WriteLineAsync(JsonSerializer.Serialize(new { id, method, @params = args }));
                while (await process.StandardOutput.ReadLineAsync(timeout.Token) is string line)
                {
                    using var message = JsonDocument.Parse(line);
                    var root = message.RootElement;
                    if (root.TryGetProperty("id", out var received) && received.ValueKind == JsonValueKind.Number
                        && received.GetInt32() == id)
                        return root.TryGetProperty("result", out var result) ? result.Clone() : default;
                }
                return default;
            }
            var init = await Request(1, "initialize", new { clientInfo = new { name = "widgetdock", version = "1.0" } });
            if (init.ValueKind != JsonValueKind.Object) return null;
            await process.StandardInput.WriteLineAsync("{\"method\":\"initialized\"}");
            var response = await Request(2, "account/rateLimits/read", new { });
            if (response.ValueKind == JsonValueKind.Object && response.TryGetProperty("rateLimits", out var limits)
                && limits.ValueKind == JsonValueKind.Object && limits.TryGetProperty("primary", out var primary)
                && primary.ValueKind == JsonValueKind.Object && primary.TryGetProperty("usedPercent", out var pct)
                && pct.TryGetDouble(out var used) && used is >= 0 and <= 100) return used;
            return null;
        }
        finally { if (!process.HasExited) process.Kill(true); }
    }

    private static string ClaudeFile => Path.Combine(AppPaths.DataDirectory, "claude-limit.json");
    public static int ReceiveClaude()
    {
        try
        {
            using var doc = JsonDocument.Parse(Console.In.ReadToEnd());
            var root = doc.RootElement;
            if (!root.TryGetProperty("rate_limits", out var limits) || limits.ValueKind != JsonValueKind.Object
                || !limits.TryGetProperty("five_hour", out var window) || window.ValueKind != JsonValueKind.Object
                || !window.TryGetProperty("used_percentage", out var p) || !p.TryGetDouble(out var used)
                || used is < 0 or > 100) { File.Delete(ClaudeFile); return 0; }
            long expires = DateTimeOffset.UtcNow.AddMinutes(15).ToUnixTimeSeconds();
            if (window.TryGetProperty("resets_at", out var reset) && reset.TryGetInt64(out long epoch))
                expires = Math.Min(epoch, expires);
            var temp = ClaudeFile + "." + Guid.NewGuid() + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(new { used, expires }));
            File.Move(temp, ClaudeFile, true);
            Console.WriteLine($"Claude 5h: {used:0}% used");
            return 0;
        }
        catch (Exception) { return 1; }
    }

    public static double? Claude()
    {
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(ClaudeFile));
            var r = doc.RootElement;
            return r.GetProperty("expires").GetInt64() > DateTimeOffset.UtcNow.ToUnixTimeSeconds()
                ? r.GetProperty("used").GetDouble() : null;
        }
        catch (Exception) { return null; }
    }
}
