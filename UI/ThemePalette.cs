using Microsoft.Win32;
using NetPulseMonitor.Config;

namespace NetPulseMonitor.UI;

public sealed record ThemePalette(
    string DisplayName,
    Color FormBackSolid,
    Color CardBack,
    Color OverlayBg,
    Color OverlayBorder,
    Color DownloadAccent,
    Color UploadAccent,
    Color TextPrimary,
    Color TextMuted,
    bool IsGhost,
    bool IsAcrylic,
    bool IsLight)
{
    public static bool IsWindowsLightMode()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", writable: false);
            if (key?.GetValue("AppsUseLightTheme") is int val)
                return val == 1;
        }
        catch { }
        return false;
    }

    public static ThemePalette Resolve(AppConfig config)
    {
        if (config.AutoSyncSystemTheme && IsWindowsLightMode())
            return Get(AppTheme.Light);

        return Get(config.Theme);
    }

    public static ThemePalette Get(AppTheme theme) => theme switch
    {
        AppTheme.Light => new ThemePalette("Light", Color.FromArgb(255, 247, 248, 250), Color.FromArgb(255, 255, 255, 255), Color.FromArgb(245, 255, 255, 255), Color.FromArgb(255, 213, 217, 224),
            Color.FromArgb(255, 11, 99, 196), Color.FromArgb(255, 10, 117, 86), Color.FromArgb(255, 21, 23, 27), Color.FromArgb(255, 86, 93, 105), false, false, true),
        AppTheme.Black => new ThemePalette("Black", Color.FromArgb(255, 0, 0, 0), Color.FromArgb(255, 16, 17, 20), Color.FromArgb(245, 0, 0, 0), Color.FromArgb(255, 42, 45, 51),
            Color.FromArgb(255, 108, 178, 255), Color.FromArgb(255, 69, 214, 170), Color.FromArgb(255, 245, 246, 247), Color.FromArgb(255, 150, 156, 166), false, false, false),
        _ => new ThemePalette("Liquid Glass", Color.FromArgb(255, 23, 25, 30), Color.FromArgb(255, 33, 36, 43), Color.FromArgb(245, 27, 30, 36), Color.FromArgb(255, 53, 58, 68),
            Color.FromArgb(255, 90, 169, 255), Color.FromArgb(255, 63, 208, 164), Color.FromArgb(255, 242, 243, 245), Color.FromArgb(255, 157, 163, 174), false, false, false),
    };
}
