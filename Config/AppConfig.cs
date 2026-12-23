using System.Text.Json;

namespace NetPulseMonitor.Config;

public enum DisplayMode
{
    TaskbarDocked,
    FloatingPill
}

public sealed class AppConfig
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public static string ConfigDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "NetPulseMonitor");

    public static string ConfigFilePath => Path.Combine(ConfigDirectory, "config.json");

    public bool UseBits { get; set; } = false;
    public DisplayMode Mode { get; set; } = DisplayMode.TaskbarDocked;
    public int PollIntervalMs { get; set; } = 1000;
    public int? FloatingX { get; set; } = null;
    public int? FloatingY { get; set; } = null;
    public bool ClickThrough { get; set; } = false;
    public bool HideOnFullscreen { get; set; } = true;
    public bool EnablePing { get; set; } = true;
    public string PingTarget { get; set; } = "1.1.1.1";

    // Daily persisted usage stats
    public string UsageDate { get; set; } = DateTime.Now.ToString("yyyy-MM-dd");
    public ulong TodayDownloadBytes { get; set; } = 0;
    public ulong TodayUploadBytes { get; set; } = 0;

    public void EnsureCurrentDay()
    {
        string today = DateTime.Now.ToString("yyyy-MM-dd");
        if (!string.Equals(UsageDate, today, StringComparison.Ordinal))
        {
            UsageDate = today;
            TodayDownloadBytes = 0;
            TodayUploadBytes = 0;
        }
    }

    public void ResetDailyUsage()
    {
        UsageDate = DateTime.Now.ToString("yyyy-MM-dd");
        TodayDownloadBytes = 0;
        TodayUploadBytes = 0;
    }

    public static AppConfig Load()
    {
        try
        {
            if (File.Exists(ConfigFilePath))
            {
                string json = File.ReadAllText(ConfigFilePath);
                var loaded = JsonSerializer.Deserialize<AppConfig>(json, JsonOptions);
                if (loaded is not null)
                {
                    loaded.PollIntervalMs = loaded.PollIntervalMs <= 500 ? 500 : 1000;
                    if (string.IsNullOrWhiteSpace(loaded.PingTarget))
                        loaded.PingTarget = "1.1.1.1";
                    loaded.EnsureCurrentDay();
                    return loaded;
                }
            }
        }
        catch
        {
            // Fall back to defaults if config file is corrupted or unreadable
        }

        return new AppConfig();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(ConfigDirectory);
            string tempPath = ConfigFilePath + ".tmp";
            string json = JsonSerializer.Serialize(this, JsonOptions);
            File.WriteAllText(tempPath, json);
            File.Move(tempPath, ConfigFilePath, overwrite: true);
        }
        catch
        {
            // Non-fatal: avoid crashing background monitor on disk IO errors
        }
    }
}
