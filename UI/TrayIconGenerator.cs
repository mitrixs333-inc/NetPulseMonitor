using System.Drawing.Drawing2D;
using NetPulseMonitor.Core;

namespace NetPulseMonitor.UI;

internal static class TrayIconGenerator
{
    public static Icon CreateIcon()
    {
        using var bmp = new Bitmap(32, 32);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Color.Transparent);

        // Dark rounded badge
        using var bgPath = CreateRoundRect(new Rectangle(1, 1, 30, 30), 8);
        using var bgBrush = new LinearGradientBrush(
            new Rectangle(0, 0, 32, 32),
            Color.FromArgb(255, 18, 24, 38),
            Color.FromArgb(255, 10, 14, 24),
            LinearGradientMode.ForwardDiagonal);
        g.FillPath(bgBrush, bgPath);

        using var borderPen = new Pen(Color.FromArgb(140, 56, 189, 248), 1.5f);
        g.DrawPath(borderPen, bgPath);

        // Cyan download pulse line (down arrow stroke)
        using var downPen = new Pen(Color.FromArgb(255, 56, 189, 248), 2.8f)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
            LineJoin = LineJoin.Round
        };
        g.DrawLine(downPen, 11, 7, 11, 23);
        g.DrawLines(downPen, new Point[] { new Point(6, 18), new Point(11, 24), new Point(16, 18) });

        // Emerald upload pulse line (up arrow stroke)
        using var upPen = new Pen(Color.FromArgb(255, 52, 211, 153), 2.8f)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
            LineJoin = LineJoin.Round
        };
        g.DrawLine(upPen, 21, 25, 21, 9);
        g.DrawLines(upPen, new Point[] { new Point(16, 14), new Point(21, 8), new Point(26, 14) });

        IntPtr hIcon = bmp.GetHicon();
        try
        {
            using var temp = Icon.FromHandle(hIcon);
            return (Icon)temp.Clone();
        }
        finally
        {
            NativeMethods.DestroyIcon(hIcon);
        }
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
