using System.Text.Json;

namespace NetPulseMonitor.Config;

public enum DisplayMode
{
    TaskbarDocked,
    FloatingPill
}

public enum SpeedUnit
{
    AutoBytes,
    AutoBits,
    KBps,
    MBps,
    Kbps,
    Mbps
}

public enum AppTheme
{
    ObsidianGlass,
    FrostedAcrylic,
    PureGhost,
    NordFrost,
    OledAmber,
    CrimsonPulse,
    DaylightFrost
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

    // Display & units
    public SpeedUnit Unit { get; set; } = SpeedUnit.AutoBytes;
    public DisplayMode Mode { get; set; } = DisplayMode.TaskbarDocked;
    public AppTheme Theme { get; set; } = AppTheme.ObsidianGlass;
    public bool AutoSyncSystemTheme { get; set; } = false;
    public int OverlayOpacityPercent { get; set; } = 92;
    public float FontSizePt { get; set; } = 9.0f;
    public int PollIntervalMs { get; set; } = 1000;
    public int? FloatingX { get; set; } = null;
    public int? FloatingY { get; set; } = null;
    public bool ClickThrough { get; set; } = false;
    public bool HideOnFullscreen { get; set; } = true;
    public bool EnablePing { get; set; } = true;
    public string PingTarget { get; set; } = "1.1.1.1";

    // Data cap alert (0 = disabled)
    public double DailyCapGb { get; set; } = 0;
    public bool DailyCapAlertedToday { get; set; } = false;

    // Daily persisted usage stats
    public string UsageDate { get; set; } = DateTime.Now.ToString("yyyy-MM-dd");
    public ulong TodayDownloadBytes { get; set; } = 0;
    public ulong TodayUploadBytes { get; set; } = 0;

    // Blocker settings
    public List<string> BlockedDomains { get; set; } = new();
    public List<string> BlockedAppPaths { get; set; } = new();

    public void EnsureCurrentDay()
    {
        string today = DateTime.Now.ToString("yyyy-MM-dd");
        if (!string.Equals(UsageDate, today, StringComparison.Ordinal))
        {
            UsageDate = today;
            TodayDownloadBytes = 0;
            TodayUploadBytes = 0;
            DailyCapAlertedToday = false;
        }
    }

    public void ResetDailyUsage()
    {
        UsageDate = DateTime.Now.ToString("yyyy-MM-dd");
        TodayDownloadBytes = 0;
        TodayUploadBytes = 0;
        DailyCapAlertedToday = false;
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
                    loaded.PollIntervalMs = loaded.PollIntervalMs switch
                    {
                        <= 500 => 500,
                        >= 2000 => 2000,
                        _ => 1000
                    };
                    loaded.OverlayOpacityPercent = Math.Clamp(loaded.OverlayOpacityPercent, 45, 100);
                    loaded.FontSizePt = Math.Clamp(loaded.FontSizePt, 7.5f, 12.5f);
                    if (string.IsNullOrWhiteSpace(loaded.PingTarget))
                        loaded.PingTarget = "1.1.1.1";
                    loaded.BlockedDomains ??= new List<string>();
                    loaded.BlockedAppPaths ??= new List<string>();
                    loaded.EnsureCurrentDay();
                    return loaded;
                }
            }
        }
        catch
        {
            // Fall back to defaults on corrupted config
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
            // Non-fatal
        }
    }
}
