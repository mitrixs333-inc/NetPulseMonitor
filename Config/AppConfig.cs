using System.Web.Script.Serialization;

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
    Glass,
    Light,
    Black
}

public sealed class DayUsage
{
    public string Date { get; set; } = "";
    public ulong Bytes { get; set; }
}

public sealed class AppConfig
{
    
    public static string ConfigDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "NetPulseMonitor");

    public static string ConfigFilePath => Path.Combine(ConfigDirectory, "config.json");

    // Display & units
    public SpeedUnit Unit { get; set; } = SpeedUnit.AutoBytes;
    public DisplayMode Mode { get; set; } = DisplayMode.TaskbarDocked;
    public AppTheme Theme { get; set; } = AppTheme.Glass;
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

    public bool DailyCapWarnedToday { get; set; }
    public List<DayUsage> History { get; set; } = new List<DayUsage>();

    public ulong UsageForDays(int days)
    {
        string from = DateTime.Now.AddDays(1 - days).ToString("yyyy-MM-dd");
        ulong total = TodayDownloadBytes + TodayUploadBytes;
        foreach (var d in History)
            if (string.CompareOrdinal(d.Date, from) >= 0) total += d.Bytes;
        return total;
    }

    public void EnsureCurrentDay()
    {
        string today = DateTime.Now.ToString("yyyy-MM-dd");
        if (!string.Equals(UsageDate, today, StringComparison.Ordinal))
        {
            History.Add(new DayUsage { Date = UsageDate, Bytes = TodayDownloadBytes + TodayUploadBytes });
            if (History.Count > 31) History.RemoveAt(0);
            UsageDate = today;
            DailyCapWarnedToday = false;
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
                var loaded = new JavaScriptSerializer().Deserialize<AppConfig>(json);
                if (loaded is not null)
                {
                    loaded.PollIntervalMs = loaded.PollIntervalMs switch
                    {
                        <= 500 => 500,
                        >= 2000 => 2000,
                        _ => 1000
                    };
                    loaded.OverlayOpacityPercent = Util.Clamp(loaded.OverlayOpacityPercent, 40, 100);
                    loaded.FontSizePt = Util.Clamp(loaded.FontSizePt, 7.5f, 12.5f);
                    if (string.IsNullOrWhiteSpace(loaded.PingTarget))
                        loaded.PingTarget = "1.1.1.1";
                    if (!Enum.IsDefined(typeof(AppTheme), loaded.Theme))
                        loaded.Theme = AppTheme.Glass;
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
            string json = new JavaScriptSerializer().Serialize(this);
            File.WriteAllText(tempPath, json);
            if (File.Exists(ConfigFilePath))
                File.Replace(tempPath, ConfigFilePath, null);
            else
                File.Move(tempPath, ConfigFilePath);
        }
        catch
        {
            // Non-fatal
        }
    }
}
