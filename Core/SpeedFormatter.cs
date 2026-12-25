using NetPulseMonitor.Config;

namespace NetPulseMonitor.Core;

public static class SpeedFormatter
{
    public static string FormatSpeed(double bytesPerSec, SpeedUnit unit)
    {
        if (double.IsNaN(bytesPerSec) || double.IsInfinity(bytesPerSec) || bytesPerSec < 0)
            bytesPerSec = 0;

        double bitsPerSec = bytesPerSec * 8.0;

        return unit switch
        {
            SpeedUnit.KBps => $"{bytesPerSec / 1024.0:0.0} KB/s",
            SpeedUnit.MBps => $"{bytesPerSec / (1024.0 * 1024.0):0.00} MB/s",
            SpeedUnit.Kbps => $"{bitsPerSec / 1_000.0:0.0} Kbps",
            SpeedUnit.Mbps => $"{bitsPerSec / 1_000_000.0:0.00} Mbps",
            SpeedUnit.AutoBits => bitsPerSec switch
            {
                >= 1_000_000_000 => $"{bitsPerSec / 1_000_000_000:0.00} Gbps",
                >= 1_000_000 => $"{bitsPerSec / 1_000_000:0.0} Mbps",
                >= 1_000 => $"{bitsPerSec / 1_000:0.0} Kbps",
                _ => $"{bitsPerSec:0} bps"
            },
            _ => bytesPerSec switch
            {
                >= 1024.0 * 1024.0 * 1024.0 => $"{bytesPerSec / (1024.0 * 1024.0 * 1024.0):0.00} GB/s",
                >= 1024.0 * 1024.0 => $"{bytesPerSec / (1024.0 * 1024.0):0.00} MB/s",
                >= 1024.0 => $"{bytesPerSec / 1024.0:0.0} KB/s",
                _ => $"{bytesPerSec:0} B/s"
            }
        };
    }

    public static string FormatBytes(ulong bytes)
    {
        const double KB = 1024.0;
        const double MB = KB * 1024.0;
        const double GB = MB * 1024.0;
        const double TB = GB * 1024.0;

        return bytes switch
        {
            >= (ulong)TB => $"{bytes / TB:0.00} TB",
            >= (ulong)GB => $"{bytes / GB:0.00} GB",
            >= (ulong)MB => $"{bytes / MB:0.0} MB",
            >= (ulong)KB => $"{bytes / KB:0.0} KB",
            _ => $"{bytes} B"
        };
    }

    public static string GetUnitDisplayName(SpeedUnit unit) => unit switch
    {
        SpeedUnit.AutoBytes => "Auto (B/s, KB/s, MB/s)",
        SpeedUnit.AutoBits => "Auto (bps, Kbps, Mbps)",
        SpeedUnit.KBps => "Fixed KB/s",
        SpeedUnit.MBps => "Fixed MB/s",
        SpeedUnit.Kbps => "Fixed Kbps",
        SpeedUnit.Mbps => "Fixed Mbps",
        _ => "Auto Bytes"
    };
}
