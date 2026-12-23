namespace NetPulseMonitor.Core;

public static class SpeedFormatter
{
    public static string FormatSpeed(double bytesPerSec, bool useBits)
    {
        if (double.IsNaN(bytesPerSec) || double.IsInfinity(bytesPerSec) || bytesPerSec < 0)
            bytesPerSec = 0;

        if (useBits)
        {
            double bitsPerSec = bytesPerSec * 8.0;
            return bitsPerSec switch
            {
                >= 1_000_000_000 => $"{bitsPerSec / 1_000_000_000:0.00} Gbps",
                >= 1_000_000 => $"{bitsPerSec / 1_000_000:0.0} Mbps",
                >= 1_000 => $"{bitsPerSec / 1_000:0.0} Kbps",
                _ => $"{bitsPerSec:0} bps"
            };
        }

        return bytesPerSec switch
        {
            >= 1024.0 * 1024.0 * 1024.0 => $"{bytesPerSec / (1024.0 * 1024.0 * 1024.0):0.00} GB/s",
            >= 1024.0 * 1024.0 => $"{bytesPerSec / (1024.0 * 1024.0):0.00} MB/s",
            >= 1024.0 => $"{bytesPerSec / 1024.0:0.0} KB/s",
            _ => $"{bytesPerSec:0} B/s"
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
}
