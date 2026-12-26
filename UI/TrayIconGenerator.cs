using System.Drawing.Drawing2D;
using NetPulseMonitor.Core;

namespace NetPulseMonitor.UI;

internal static class TrayIconGenerator
{
    public static Icon CreateIcon() => CreateIcon(SystemInformation.SmallIconSize);

    public static Icon CreateIcon(Size size)
    {
        using var stream = typeof(TrayIconGenerator).Assembly.GetManifestResourceStream("app.ico");
        return stream is null ? (Icon)SystemIcons.Application.Clone() : new Icon(stream, size);
    }

    public static GraphicsPath CreateRoundRect(Rectangle rect, int radius)
    {
        int d = Math.Max(2, radius * 2);
        var path = new GraphicsPath();
        path.AddArc(rect.X, rect.Y, d, d, 180, 90);
        path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
        path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
        path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}
