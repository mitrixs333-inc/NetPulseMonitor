using System.Drawing.Drawing2D;
using System.Drawing.Text;
using NetPulseMonitor.Config;
using NetPulseMonitor.Core;

namespace NetPulseMonitor.UI;

public sealed class DashboardPopupForm : Form
{
    private readonly AppConfig _config;
    private NetworkSnapshot? _snapshot;
    private bool _isPaused;
    private string _speedTestStatus = string.Empty;
    private bool _isSpeedTesting;

    private readonly Font _titleFont = new("Segoe UI Semibold", 10.5f, FontStyle.Bold);
    private readonly Font _metricFont = new("Cascadia Mono", 11f, FontStyle.Bold);
    private readonly Font _labelFont = new("Segoe UI", 8f, FontStyle.Regular);
    private readonly Font _valueFont = new("Segoe UI Semibold", 8.8f, FontStyle.Regular);
    private readonly Font _btnFont = new("Segoe UI Semibold", 8f, FontStyle.Regular);

    private Rectangle _btnSpeedTest;
    private Rectangle _btnBlocker;
    private Rectangle _btnSettings;
    private Rectangle _btnPause;

    public event EventHandler? SettingsRequested;
    public event EventHandler? BlockerRequested;
    public event EventHandler? PauseToggled;

    public bool IsPointerInside => Visible && Bounds.Contains(Cursor.Position);

    public DashboardPopupForm(AppConfig config)
    {
        _config = config;

        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        DoubleBuffered = true;
        BackColor = Color.FromArgb(255, 13, 17, 27); // Solid RGB required by WinForms
        Opacity = 0.96;
        Size = new Size(356, 338);

        MouseClick += OnDashboardMouseClick;
        MouseMove += OnDashboardMouseMove;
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
        ApplyTheme();
    }

    public void ApplyTheme()
    {
        var palette = ThemePalette.Resolve(_config);
        BackColor = palette.FormBackSolid;
        try
        {
            int dark = palette.IsLight ? 0 : 1;
            NativeMethods.DwmSetWindowAttribute(Handle, NativeMethods.DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark, sizeof(int));

            int round = NativeMethods.DWMWCP_ROUND;
            NativeMethods.DwmSetWindowAttribute(Handle, NativeMethods.DWMWA_WINDOW_CORNER_PREFERENCE, ref round, sizeof(int));
        }
        catch { }
        Invalidate();
    }

    public void UpdateSnapshot(NetworkSnapshot snapshot, bool isPaused)
    {
        _snapshot = snapshot;
        _isPaused = isPaused;
        if (Visible)
            Invalidate();
    }

    public void ShowNear(Rectangle anchorBounds)
    {
        var screen = Screen.FromRectangle(anchorBounds).WorkingArea;
        int x = anchorBounds.Right - Width;
        int y = anchorBounds.Top - Height - 8;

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

    private void OnDashboardMouseMove(object? sender, MouseEventArgs e)
    {
        bool onBtn = _btnSpeedTest.Contains(e.Location)
                     || _btnBlocker.Contains(e.Location)
                     || _btnSettings.Contains(e.Location)
                     || _btnPause.Contains(e.Location);
        Cursor = onBtn ? Cursors.Hand : Cursors.Default;
    }

    private async void OnDashboardMouseClick(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left)
            return;

        if (_btnSettings.Contains(e.Location))
        {
            SettingsRequested?.Invoke(this, EventArgs.Empty);
        }
        else if (_btnBlocker.Contains(e.Location))
        {
            BlockerRequested?.Invoke(this, EventArgs.Empty);
        }
        else if (_btnPause.Contains(e.Location))
        {
            PauseToggled?.Invoke(this, EventArgs.Empty);
        }
        else if (_btnSpeedTest.Contains(e.Location) && !_isSpeedTesting)
        {
            await RunSpeedTestAsync();
        }
    }

    private async Task RunSpeedTestAsync()
    {
        _isSpeedTesting = true;
        _speedTestStatus = "Testing...";
        Invalidate();

        var (ok, bps, _) = await SpeedTester.RunQuickDownloadTestAsync();
        _isSpeedTesting = false;
        _speedTestStatus = ok
            ? $"Test: {SpeedFormatter.FormatSpeed(bps, _config.Unit)}"
            : "Test failed";
        if (Visible)
            Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        var p = ThemePalette.Resolve(_config);
        Color borderCol = Color.FromArgb(p.IsLight ? 90 : 85, p.TextMuted);

        using (var outerPath = TrayIconGenerator.CreateRoundRect(new Rectangle(0, 0, Width - 1, Height - 1), 12))
        {
            using var bgBrush = new SolidBrush(p.FormBackSolid);
            g.FillPath(bgBrush, outerPath);

            using var borderPen = new Pen(borderCol, 1f);
            g.DrawPath(borderPen, outerPath);
        }

        int pad = 16;

        // Header
        TextRenderer.DrawText(g, "NetPulse v2.0", _titleFont, new Point(pad, 13), p.TextPrimary);

        string pingBadge = _config.EnablePing
            ? (_snapshot?.PingMs is int ms ? $"● {ms} ms" : "● — ms")
            : "Ping off";
        Color pingColor = _snapshot?.PingMs switch
        {
            <= 60 => p.UploadAccent,
            <= 150 => Color.FromArgb(255, 251, 191, 36),
            > 150 => Color.FromArgb(255, 248, 113, 113),
            _ => p.TextMuted
        };

        TextRenderer.DrawText(
            g,
            pingBadge,
            _labelFont,
            new Rectangle(Width - pad - 90, 15, 90, 18),
            pingColor,
            TextFormatFlags.Right | TextFormatFlags.VerticalCenter);

        // Speed KPI Row
        int cardY = 44;
        int cardW = (Width - pad * 2 - 10) / 2;
        int cardH = 50;

        DrawSpeedCard(
            g,
            p,
            new Rectangle(pad, cardY, cardW, cardH),
            "↓ DOWNLOAD",
            _isPaused ? "Paused" : SpeedFormatter.FormatSpeed(_snapshot?.DownloadBytesPerSec ?? 0, _config.Unit),
            p.DownloadAccent);

        DrawSpeedCard(
            g,
            p,
            new Rectangle(pad + cardW + 10, cardY, cardW, cardH),
            "↑ UPLOAD",
            _isPaused ? "Paused" : SpeedFormatter.FormatSpeed(_snapshot?.UploadBytesPerSec ?? 0, _config.Unit),
            p.UploadAccent);

        // Live 60s Rolling Sparkline Graph
        var graphRect = new Rectangle(pad, 104, Width - pad * 2, 82);
        DrawSparkline(g, p, graphRect);

        // Usage Stats Card (Today & Session + Daily Cap Bar)
        var statsRect = new Rectangle(pad, 196, Width - pad * 2, 50);
        using (var statsPath = TrayIconGenerator.CreateRoundRect(statsRect, 8))
        using (var statsBrush = new SolidBrush(p.CardBack))
        {
            g.FillPath(statsBrush, statsPath);
        }

        ulong todayTotal = _config.TodayDownloadBytes + _config.TodayUploadBytes;
        ulong sessionTotal = (_snapshot?.SessionDownloadBytes ?? 0) + (_snapshot?.SessionUploadBytes ?? 0);

        TextRenderer.DrawText(g, "TODAY", _labelFont, new Point(statsRect.X + 10, statsRect.Y + 5), p.TextMuted);
        TextRenderer.DrawText(g, SpeedFormatter.FormatBytes(todayTotal), _valueFont, new Point(statsRect.X + 10, statsRect.Y + 19), p.TextPrimary);

        TextRenderer.DrawText(
            g,
            "SESSION",
            _labelFont,
            new Rectangle(statsRect.Right - 130, statsRect.Y + 5, 120, 14),
            p.TextMuted,
            TextFormatFlags.Right);
        TextRenderer.DrawText(
            g,
            SpeedFormatter.FormatBytes(sessionTotal),
            _valueFont,
            new Rectangle(statsRect.Right - 130, statsRect.Y + 19, 120, 18),
            p.TextPrimary,
            TextFormatFlags.Right);

        if (_config.DailyCapGb > 0)
        {
            double capBytes = _config.DailyCapGb * 1024.0 * 1024.0 * 1024.0;
            float pct = (float)Math.Clamp(todayTotal / capBytes, 0.0, 1.0);
            var barBg = new Rectangle(statsRect.X + 10, statsRect.Bottom - 8, statsRect.Width - 20, 4);
            using var barBgBrush = new SolidBrush(Color.FromArgb(45, p.TextMuted));
            g.FillRectangle(barBgBrush, barBg);

            Color barCol = pct >= 0.9f ? Color.FromArgb(255, 248, 113, 113) : p.DownloadAccent;
            using var barFgBrush = new SolidBrush(barCol);
            g.FillRectangle(barFgBrush, barBg.X, barBg.Y, (int)(barBg.Width * pct), barBg.Height);
        }

        // Quick Action Buttons Row
        int btnY = 256;
        int btnH = 28;
        int gap = 6;
        int totalBtnW = Width - pad * 2;
        int bw = (totalBtnW - gap * 3) / 4;

        _btnSpeedTest = new Rectangle(pad, btnY, bw, btnH);
        _btnBlocker = new Rectangle(pad + bw + gap, btnY, bw, btnH);
        _btnSettings = new Rectangle(pad + (bw + gap) * 2, btnY, bw, btnH);
        _btnPause = new Rectangle(pad + (bw + gap) * 3, btnY, totalBtnW - (bw + gap) * 3, btnH);

        DrawActionBtn(g, p, _btnSpeedTest, _isSpeedTesting ? "..." : "SpeedTest", p.DownloadAccent);
        DrawActionBtn(g, p, _btnBlocker, "Blocker", Color.FromArgb(255, 251, 191, 36));
        DrawActionBtn(g, p, _btnSettings, "Settings", p.TextPrimary);
        DrawActionBtn(g, p, _btnPause, _isPaused ? "Resume" : "Pause", p.UploadAccent);

        // Footer: Adapter / Speed test result / Local IP
        string leftFooter = !string.IsNullOrEmpty(_speedTestStatus)
            ? _speedTestStatus
            : (_snapshot?.AdapterName ?? "Detecting...");
        if (leftFooter.Length > 34)
            leftFooter = leftFooter[..33] + "…";

        string ip = _snapshot?.LocalIpAddress ?? "—";

        TextRenderer.DrawText(
            g,
            leftFooter,
            _labelFont,
            new Rectangle(pad, 298, Width - pad * 2 - 102, 20),
            !string.IsNullOrEmpty(_speedTestStatus) ? p.DownloadAccent : p.TextMuted,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

        TextRenderer.DrawText(
            g,
            ip,
            _labelFont,
            new Rectangle(Width - pad - 105, 298, 105, 20),
            p.TextPrimary,
            TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
    }

    private void DrawActionBtn(Graphics g, ThemePalette p, Rectangle rect, string text, Color textColor)
    {
        using var path = TrayIconGenerator.CreateRoundRect(rect, 6);
        using var bg = new SolidBrush(p.CardBack);
        g.FillPath(bg, path);
        using var pen = new Pen(Color.FromArgb(55, p.TextMuted), 1f);
        g.DrawPath(pen, path);

        TextRenderer.DrawText(
            g,
            text,
            _btnFont,
            rect,
            textColor,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
    }

    private void DrawSpeedCard(Graphics g, ThemePalette p, Rectangle rect, string label, string value, Color accent)
    {
        using var path = TrayIconGenerator.CreateRoundRect(rect, 8);
        using var brush = new SolidBrush(p.CardBack);
        g.FillPath(brush, path);

        using var accentBar = new SolidBrush(Color.FromArgb(220, accent));
        g.FillRectangle(accentBar, rect.X + 10, rect.Y + 8, 3, rect.Height - 16);

        TextRenderer.DrawText(g, label, _labelFont, new Point(rect.X + 18, rect.Y + 7), accent);
        TextRenderer.DrawText(g, value, _metricFont, new Point(rect.X + 18, rect.Y + 23), p.TextPrimary);
    }

    private void DrawSparkline(Graphics g, ThemePalette p, Rectangle rect)
    {
        using (var path = TrayIconGenerator.CreateRoundRect(rect, 8))
        using (var bgBrush = new SolidBrush(p.CardBack))
        {
            g.FillPath(bgBrush, path);
        }

        using var gridPen = new Pen(Color.FromArgb(30, p.TextMuted), 1f);
        for (int i = 1; i <= 2; i++)
        {
            int gy = rect.Y + (rect.Height * i / 3);
            g.DrawLine(gridPen, rect.X + 8, gy, rect.Right - 8, gy);
        }

        double[] down = _snapshot?.DownloadHistory ?? Array.Empty<double>();
        double[] up = _snapshot?.UploadHistory ?? Array.Empty<double>();
        if (down.Length < 2)
            return;

        double maxVal = 1024.0;
        for (int i = 0; i < down.Length; i++)
        {
            if (down[i] > maxVal) maxVal = down[i];
            if (up[i] > maxVal) maxVal = up[i];
        }
        maxVal *= 1.15;

        TextRenderer.DrawText(
            g,
            $"60s · Peak {SpeedFormatter.FormatSpeed(maxVal / 1.15, _config.Unit)}",
            _labelFont,
            new Point(rect.X + 8, rect.Y + 4),
            Color.FromArgb(190, p.TextMuted));

        int left = rect.X + 6;
        int right = rect.Right - 6;
        int top = rect.Y + 20;
        int bottom = rect.Bottom - 6;
        float plotW = right - left;
        float plotH = bottom - top;

        PlotSeries(g, up, maxVal, left, top, plotW, plotH, p.UploadAccent, 40);
        PlotSeries(g, down, maxVal, left, top, plotW, plotH, p.DownloadAccent, 65);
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

        using var linePen = new Pen(color, 1.6f) { LineJoin = LineJoin.Round };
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
            _btnFont.Dispose();
        }
        base.Dispose(disposing);
    }
}
