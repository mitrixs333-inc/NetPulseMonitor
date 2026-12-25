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
            return Get(AppTheme.DaylightFrost);

        return Get(config.Theme);
    }

    public static ThemePalette Get(AppTheme theme) => theme switch
    {
        AppTheme.FrostedAcrylic => new ThemePalette(
            DisplayName: "Frosted Acrylic",
            FormBackSolid: Color.FromArgb(255, 19, 25, 38),
            CardBack: Color.FromArgb(255, 29, 38, 56),
            OverlayBg: Color.FromArgb(215, 22, 30, 44),
            OverlayBorder: Color.FromArgb(130, 203, 213, 225),
            DownloadAccent: Color.FromArgb(255, 56, 189, 248),
            UploadAccent: Color.FromArgb(255, 52, 211, 153),
            TextPrimary: Color.FromArgb(255, 248, 250, 252),
            TextMuted: Color.FromArgb(255, 160, 174, 192),
            IsGhost: false,
            IsAcrylic: true,
            IsLight: false),

        AppTheme.PureGhost => new ThemePalette(
            DisplayName: "Pure Ghost (Clear)",
            FormBackSolid: Color.FromArgb(255, 13, 17, 27),
            CardBack: Color.FromArgb(255, 21, 28, 43),
            OverlayBg: Color.FromArgb(0, 0, 0, 0),
            OverlayBorder: Color.FromArgb(0, 0, 0, 0),
            DownloadAccent: Color.FromArgb(255, 56, 189, 248),
            UploadAccent: Color.FromArgb(255, 74, 222, 128),
            TextPrimary: Color.FromArgb(255, 255, 255, 255),
            TextMuted: Color.FromArgb(255, 180, 190, 205),
            IsGhost: true,
            IsAcrylic: false,
            IsLight: false),

        AppTheme.NordFrost => new ThemePalette(
            DisplayName: "Nord Frost",
            FormBackSolid: Color.FromArgb(255, 46, 52, 64),
            CardBack: Color.FromArgb(255, 59, 66, 82),
            OverlayBg: Color.FromArgb(228, 46, 52, 64),
            OverlayBorder: Color.FromArgb(130, 136, 192, 208),
            DownloadAccent: Color.FromArgb(255, 136, 192, 208),
            UploadAccent: Color.FromArgb(255, 163, 190, 140),
            TextPrimary: Color.FromArgb(255, 236, 239, 244),
            TextMuted: Color.FromArgb(255, 180, 190, 205),
            IsGhost: false,
            IsAcrylic: false,
            IsLight: false),

        AppTheme.OledAmber => new ThemePalette(
            DisplayName: "OLED Amber",
            FormBackSolid: Color.FromArgb(255, 5, 5, 6),
            CardBack: Color.FromArgb(255, 18, 16, 12),
            OverlayBg: Color.FromArgb(245, 0, 0, 0),
            OverlayBorder: Color.FromArgb(160, 245, 158, 11),
            DownloadAccent: Color.FromArgb(255, 245, 158, 11),
            UploadAccent: Color.FromArgb(255, 253, 224, 71),
            TextPrimary: Color.FromArgb(255, 255, 251, 235),
            TextMuted: Color.FromArgb(255, 180, 160, 120),
            IsGhost: false,
            IsAcrylic: false,
            IsLight: false),

        AppTheme.CrimsonPulse => new ThemePalette(
            DisplayName: "Crimson Pulse",
            FormBackSolid: Color.FromArgb(255, 17, 17, 19),
            CardBack: Color.FromArgb(255, 29, 24, 28),
            OverlayBg: Color.FromArgb(232, 17, 17, 19),
            OverlayBorder: Color.FromArgb(150, 225, 29, 72),
            DownloadAccent: Color.FromArgb(255, 244, 63, 94),
            UploadAccent: Color.FromArgb(255, 203, 213, 225),
            TextPrimary: Color.FromArgb(255, 248, 250, 252),
            TextMuted: Color.FromArgb(255, 161, 161, 170),
            IsGhost: false,
            IsAcrylic: false,
            IsLight: false),

        AppTheme.DaylightFrost => new ThemePalette(
            DisplayName: "Daylight Frost (Light)",
            FormBackSolid: Color.FromArgb(255, 241, 245, 249),
            CardBack: Color.FromArgb(255, 255, 255, 255),
            OverlayBg: Color.FromArgb(235, 248, 250, 252),
            OverlayBorder: Color.FromArgb(150, 148, 163, 184),
            DownloadAccent: Color.FromArgb(255, 2, 132, 199),
            UploadAccent: Color.FromArgb(255, 5, 150, 105),
            TextPrimary: Color.FromArgb(255, 15, 23, 42),
            TextMuted: Color.FromArgb(255, 100, 116, 139),
            IsGhost: false,
            IsAcrylic: false,
            IsLight: true),

        _ => new ThemePalette(
            DisplayName: "Obsidian Glass",
            FormBackSolid: Color.FromArgb(255, 13, 17, 27),
            CardBack: Color.FromArgb(255, 21, 28, 43),
            OverlayBg: Color.FromArgb(228, 13, 18, 28),
            OverlayBorder: Color.FromArgb(120, 148, 163, 184),
            DownloadAccent: Color.FromArgb(255, 56, 189, 248),
            UploadAccent: Color.FromArgb(255, 52, 211, 153),
            TextPrimary: Color.FromArgb(255, 241, 245, 249),
            TextMuted: Color.FromArgb(255, 148, 163, 184),
            IsGhost: false,
            IsAcrylic: false,
            IsLight: false)
    };
}
