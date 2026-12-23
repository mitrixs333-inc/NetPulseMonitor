using System.Drawing.Drawing2D;
using System.Drawing.Text;
using NetPulseMonitor.Config;
using NetPulseMonitor.Core;

namespace NetPulseMonitor.UI;

public sealed class DashboardPopupForm : Form
{
    private readonly AppConfig _config;
    private NetworkSnapshot? _snapshot;

    private static readonly Color BgDark = Color.FromArgb(245, 13, 17, 27);
    private static readonly Color CardBg = Color.FromArgb(255, 21, 28, 43);
    private static readonly Color BorderColor = Color.FromArgb(90, 148, 163, 184);
    private static readonly Color DownloadColor = Color.FromArgb(255, 56, 189, 248);
    private static readonly Color UploadColor = Color.FromArgb(255, 52, 211, 153);
    private static readonly Color TextPrimary = Color.FromArgb(255, 241, 245, 249);
    private static readonly Color TextMuted = Color.FromArgb(255, 148, 163, 184);

    private readonly Font _titleFont = new("Segoe UI Semibold", 10.5f, FontStyle.Bold);
    private readonly Font _metricFont = new("Cascadia Mono", 11f, FontStyle.Bold);
    private readonly Font _labelFont = new("Segoe UI", 8f, FontStyle.Regular);
    private readonly Font _valueFont = new("Segoe UI Semibold", 8.8f, FontStyle.Regular);

    public bool IsPointerInside => Visible && Bounds.Contains(Cursor.Position);

    public DashboardPopupForm(AppConfig config)
    {
        _config = config;

        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        DoubleBuffered = true;
        BackColor = BgDark;
        Opacity = 0.96;
        Size = new Size(340, 290);
    }

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_NOACTIVATE;
            return cp;
        }
    }

    protected override bool ShowWithoutActivation => true;

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        try
        {
            int dark = 1;
            NativeMethods.DwmSetWindowAttribute(Handle, NativeMethods.DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark, sizeof(int));

            int round = NativeMethods.DWMWCP_ROUND;
            NativeMethods.DwmSetWindowAttribute(Handle, NativeMethods.DWMWA_WINDOW_CORNER_PREFERENCE, ref round, sizeof(int));
        }
        catch
        {
            // Fallback region rounding handles Windows 10 cleanly
        }
    }

    public void UpdateSnapshot(NetworkSnapshot snapshot)
    {
        _snapshot = snapshot;
        if (Visible)
            Invalidate();
    }

    public void ShowNear(Rectangle anchorBounds)
    {
        var screen = Screen.FromRectangle(anchorBounds).WorkingArea;
        int x = anchorBounds.Right - Width;
        int y = anchorBounds.Top - Height - 8;

        // If docked on top taskbar, open below
        if (y < screen.Top)
            y = anchorBounds.Bottom + 8;

        x = Math.Clamp(x, screen.Left + 8, Math.Max(screen.Left + 8, screen.Right - Width - 8));
        y = Math.Clamp(y, screen.Top + 8, Math.Max(screen.Top + 8, screen.Bottom - Height - 8));

        Location = new Point(x, y);

        if (!Visible)
            Show();

        NativeMethods.SetWindowPos(
            Handle,
            NativeMethods.HWND_TOPMOST,
            Left,
            Top,
            Width,
            Height,
            NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW);

        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        // Glassmorphic outer border
        using (var outerPath = TrayIconGenerator.CreateRoundRect(new Rectangle(0, 0, Width - 1, Height - 1), 12))
        {
            using var bgBrush = new LinearGradientBrush(
                ClientRectangle,
                Color.FromArgb(255, 17, 23, 36),
                Color.FromArgb(255, 11, 15, 24),
                LinearGradientMode.Vertical);
            g.FillPath(bgBrush, outerPath);

            using var borderPen = new Pen(BorderColor, 1f);
            g.DrawPath(borderPen, outerPath);
        }

        int pad = 16;

        // Header
        TextRenderer.DrawText(g, "NetPulse Monitor", _titleFont, new Point(pad, 13), TextPrimary);

        string pingBadge = _config.EnablePing
            ? (_snapshot?.PingMs is int ms ? $"● {ms} ms" : "● — ms")
            : "Ping off";
        Color pingColor = _snapshot?.PingMs switch
        {
            <= 60 => UploadColor,
            <= 150 => Color.FromArgb(255, 251, 191, 36), // Amber
            > 150 => Color.FromArgb(255, 248, 113, 113), // Coral Red
            _ => TextMuted
        };

        TextRenderer.DrawText(
            g,
            pingBadge,
            _labelFont,
            new Rectangle(Width - pad - 85, 15, 85, 18),
            pingColor,
            TextFormatFlags.Right | TextFormatFlags.VerticalCenter);

        // Speed KPI Row (Download / Upload)
        int cardY = 44;
        int cardW = (Width - pad * 2 - 10) / 2;
        int cardH = 50;

        DrawSpeedCard(
            g,
            new Rectangle(pad, cardY, cardW, cardH),
            "↓ DOWNLOAD",
            SpeedFormatter.FormatSpeed(_snapshot?.DownloadBytesPerSec ?? 0, _config.UseBits),
            DownloadColor);

        DrawSpeedCard(
            g,
            new Rectangle(pad + cardW + 10, cardY, cardW, cardH),
            "↑ UPLOAD",
            SpeedFormatter.FormatSpeed(_snapshot?.UploadBytesPerSec ?? 0, _config.UseBits),
            UploadColor);

        // Live 60s Rolling Sparkline Graph
        var graphRect = new Rectangle(pad, 106, Width - pad * 2, 86);
        DrawSparkline(g, graphRect);

        // Usage Stats Card (Today & Session)
        var statsRect = new Rectangle(pad, 202, Width - pad * 2, 42);
        using (var statsPath = TrayIconGenerator.CreateRoundRect(statsRect, 8))
        using (var statsBrush = new SolidBrush(CardBg))
        {
            g.FillPath(statsBrush, statsPath);
        }

        ulong todayTotal = _config.TodayDownloadBytes + _config.TodayUploadBytes;
        ulong sessionTotal = (_snapshot?.SessionDownloadBytes ?? 0) + (_snapshot?.SessionUploadBytes ?? 0);

        TextRenderer.DrawText(g, "TODAY", _labelFont, new Point(statsRect.X + 10, statsRect.Y + 5), TextMuted);
        TextRenderer.DrawText(g, SpeedFormatter.FormatBytes(todayTotal), _valueFont, new Point(statsRect.X + 10, statsRect.Y + 19), TextPrimary);

        TextRenderer.DrawText(
            g,
            "SESSION",
            _labelFont,
            new Rectangle(statsRect.Right - 130, statsRect.Y + 5, 120, 14),
            TextMuted,
            TextFormatFlags.Right);
        TextRenderer.DrawText(
            g,
            SpeedFormatter.FormatBytes(sessionTotal),
            _valueFont,
            new Rectangle(statsRect.Right - 130, statsRect.Y + 19, 120, 18),
            TextPrimary,
            TextFormatFlags.Right);

        // Footer: Adapter name & Local IP
        string adapter = _snapshot?.AdapterName ?? "Detecting...";
        string ip = _snapshot?.LocalIpAddress ?? "—";
        if (adapter.Length > 34)
            adapter = adapter[..33] + "…";

        TextRenderer.DrawText(
            g,
            adapter,
            _labelFont,
            new Rectangle(pad, 254, Width - pad * 2 - 96, 18),
            TextMuted,
            TextFormatFlags.Left | TextFormatFlags.EndEllipsis);

        TextRenderer.DrawText(
            g,
            ip,
            _labelFont,
            new Rectangle(Width - pad - 105, 254, 105, 18),
            TextPrimary,
            TextFormatFlags.Right);
    }

    private void DrawSpeedCard(Graphics g, Rectangle rect, string label, string value, Color accent)
    {
        using var path = TrayIconGenerator.CreateRoundRect(rect, 8);
        using var brush = new SolidBrush(CardBg);
        g.FillPath(brush, path);

        using var accentBar = new SolidBrush(Color.FromArgb(200, accent));
        g.FillRectangle(accentBar, rect.X + 10, rect.Y + 8, 3, rect.Height - 16);

        TextRenderer.DrawText(g, label, _labelFont, new Point(rect.X + 18, rect.Y + 7), accent);
        TextRenderer.DrawText(g, value, _metricFont, new Point(rect.X + 18, rect.Y + 23), TextPrimary);
    }

    private void DrawSparkline(Graphics g, Rectangle rect)
    {
        using (var path = TrayIconGenerator.CreateRoundRect(rect, 8))
        using (var bgBrush = new SolidBrush(CardBg))
        {
            g.FillPath(bgBrush, path);
        }

        // Subtle horizontal gridlines
        using var gridPen = new Pen(Color.FromArgb(30, 148, 163, 184), 1f);
        for (int i = 1; i <= 2; i++)
        {
            int gy = rect.Y + (rect.Height * i / 3);
            g.DrawLine(gridPen, rect.X + 8, gy, rect.Right - 8, gy);
        }

        double[] down = _snapshot?.DownloadHistory ?? [];
        double[] up = _snapshot?.UploadHistory ?? [];

        if (down.Length < 2)
            return;

        double maxVal = 1024.0; // Minimum 1 KB/s scale floor
        for (int i = 0; i < down.Length; i++)
        {
            if (down[i] > maxVal) maxVal = down[i];
            if (up[i] > maxVal) maxVal = up[i];
        }
        maxVal *= 1.15;

        // Draw subtle chart label
        TextRenderer.DrawText(
            g,
            $"60s · Peak {SpeedFormatter.FormatSpeed(maxVal / 1.15, _config.UseBits)}",
            _labelFont,
            new Point(rect.X + 8, rect.Y + 4),
            Color.FromArgb(180, TextMuted));

        int left = rect.X + 6;
        int right = rect.Right - 6;
        int top = rect.Y + 20;
        int bottom = rect.Bottom - 6;
        float plotW = right - left;
        float plotH = bottom - top;

        PlotSeries(g, up, maxVal, left, top, plotW, plotH, UploadColor, 40);
        PlotSeries(g, down, maxVal, left, top, plotW, plotH, DownloadColor, 65);
    }

    private static void PlotSeries(
        Graphics g,
        double[] values,
        double maxVal,
        int left,
        int top,
        float plotW,
        float plotH,
        Color color,
        int fillAlpha)
    {
        var pts = new PointF[values.Length];
        for (int i = 0; i < values.Length; i++)
        {
            float px = left + (i * plotW / (values.Length - 1));
            float norm = (float)Math.Clamp(values[i] / maxVal, 0, 1);
            float py = top + plotH - (norm * plotH);
            pts[i] = new PointF(px, py);
        }

        // Translucent area fill
        var poly = new PointF[values.Length + 2];
        poly[0] = new PointF(left, top + plotH);
        Array.Copy(pts, 0, poly, 1, values.Length);
        poly[^1] = new PointF(left + plotW, top + plotH);

        using var fillBrush = new LinearGradientBrush(
            new RectangleF(left, top, plotW, plotH + 1),
            Color.FromArgb(fillAlpha, color),
            Color.FromArgb(0, color),
            LinearGradientMode.Vertical);
        g.FillPolygon(fillBrush, poly);

        // Crisp foreground stroke
        using var linePen = new Pen(color, 1.6f)
        {
            LineJoin = LineJoin.Round
        };
        g.DrawLines(linePen, pts);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _titleFont.Dispose();
            _metricFont.Dispose();
            _labelFont.Dispose();
            _valueFont.Dispose();
        }
        base.Dispose(disposing);
    }
}
