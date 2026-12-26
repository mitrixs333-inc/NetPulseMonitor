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
    private float _s = 1f;

    private const int W = 340, H = 340;
    private readonly Font _title = F("Segoe UI Semibold", 15);
    private readonly Font _big = F("Segoe UI Semibold", 24);
    private readonly Font _value = F("Segoe UI Semibold", 14);
    private readonly Font _small = F("Segoe UI", 12);

    // Buttons, in unscaled (96 DPI) units
    private static readonly Rectangle BtnTest = new(20, 272, 140, 32);
    private static readonly Rectangle BtnPause = new(168, 272, 72, 32);
    private static readonly Rectangle BtnSettings = new(248, 272, 72, 32);

    public event EventHandler? SettingsRequested;
    public event EventHandler? PauseToggled;

    public bool IsPointerInside => Visible && Bounds.Contains(Cursor.Position);

    private static Font F(string family, float px) => new(family, px, FontStyle.Regular, GraphicsUnit.Pixel);

    public DashboardPopupForm(AppConfig config)
    {
        _config = config;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        DoubleBuffered = true;
        KeyPreview = true;
        KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) Hide(); };
        MouseClick += OnClick;
        MouseMove += (_, e) =>
        {
            var p = Logical(e.Location);
            Cursor = BtnTest.Contains(p) || BtnPause.Contains(p) || BtnSettings.Contains(p) ? Cursors.Hand : Cursors.Default;
        };
    }

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= NativeMethods.WS_EX_TOOLWINDOW;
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
        var p = ThemePalette.Resolve(_config);
        BackColor = p.FormBackSolid;
        using (var screen = Graphics.FromHwnd(IntPtr.Zero))
            _s = screen.DpiX / 96f;
        Size = new Size((int)(W * _s), (int)(H * _s));
        int dark = p.IsLight ? 0 : 1;
        int round = NativeMethods.DWMWCP_ROUND;
        NativeMethods.DwmSetWindowAttribute(Handle, NativeMethods.DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark, sizeof(int));
        NativeMethods.DwmSetWindowAttribute(Handle, NativeMethods.DWMWA_WINDOW_CORNER_PREFERENCE, ref round, sizeof(int));
        Invalidate();
    }

    public void UpdateSnapshot(NetworkSnapshot snapshot, bool isPaused)
    {
        _snapshot = snapshot;
        _isPaused = isPaused;
        if (Visible) Invalidate();
    }

    public void SetPaused(bool paused)
    {
        _isPaused = paused;
        Invalidate();
    }

    public void ShowNear(Rectangle anchor)
    {
        ApplyTheme();
        var area = Screen.FromRectangle(anchor).WorkingArea;
        int x = anchor.Right - Width;
        int y = anchor.Top - Height - 8;
        if (y < area.Top) y = anchor.Bottom + 8;
        Location = new Point(
            Util.Clamp(x, area.Left + 8, Math.Max(area.Left + 8, area.Right - Width - 8)),
            Util.Clamp(y, area.Top + 8, Math.Max(area.Top + 8, area.Bottom - Height - 8)));
        if (!Visible) Show();
        Invalidate();
    }

    private Point Logical(Point p) => new((int)(p.X / _s), (int)(p.Y / _s));

    private async void OnClick(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        var p = Logical(e.Location);
        if (BtnSettings.Contains(p)) SettingsRequested?.Invoke(this, EventArgs.Empty);
        else if (BtnPause.Contains(p)) PauseToggled?.Invoke(this, EventArgs.Empty);
        else if (BtnTest.Contains(p) && !_isSpeedTesting)
        {
            _isSpeedTesting = true;
            _speedTestStatus = "";
            Invalidate();
            var (ok, bps, _) = await SpeedTester.RunQuickDownloadTestAsync();
            _isSpeedTesting = false;
            _speedTestStatus = ok ? $"Download test: {SpeedFormatter.FormatSpeed(bps, _config.Unit)}" : "Test failed. Check your connection.";
            Invalidate();
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var p = ThemePalette.Resolve(_config);
        g.ScaleTransform(_s, _s);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        using var text = new SolidBrush(p.TextPrimary);
        using var muted = new SolidBrush(p.TextMuted);
        using var down = new SolidBrush(p.DownloadAccent);
        using var up = new SolidBrush(p.UploadAccent);
        using var line = new Pen(p.OverlayBorder);
        using var right = new StringFormat { Alignment = StringAlignment.Far };
        using var center = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        using var trim = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };

        g.DrawString("NetPulse", _title, text, 18, 14);
        string ping = !_config.EnablePing ? "Ping off" : _snapshot?.PingMs is int ms ? $"Ping {ms} ms" : "Ping: no reply";
        g.DrawString(ping, _small, muted, new RectangleF(120, 17, 202, 18), right);

        string Speed(double v) => _isPaused ? "Paused" : SpeedFormatter.FormatSpeed(v, _config.Unit);
        g.DrawString("\u2193 Download", _small, down, 18, 48);
        g.DrawString(Speed(_snapshot?.DownloadBytesPerSec ?? 0), _big, text, 16, 63);
        g.DrawString("\u2191 Upload", _small, up, 178, 48);
        g.DrawString(Speed(_snapshot?.UploadBytesPerSec ?? 0), _big, text, 176, 63);

        // 60 second graph
        g.DrawLine(line, 20, 188, 320, 188);
        if (_snapshot != null)
        {
            double max = Math.Max(1024, Math.Max(_snapshot.DownloadHistory.Max(), _snapshot.UploadHistory.Max()));
            g.DrawString($"Last 60 s, peak {SpeedFormatter.FormatSpeed(max, _config.Unit)}", _small, muted, 18, 104);
            Plot(g, _snapshot.UploadHistory, max, p.UploadAccent);
            Plot(g, _snapshot.DownloadHistory, max, p.DownloadAccent);
        }

        ulong today = _config.TodayDownloadBytes + _config.TodayUploadBytes;
        ulong session = (_snapshot?.SessionDownloadBytes ?? 0) + (_snapshot?.SessionUploadBytes ?? 0);
        g.DrawString("Used today", _small, muted, 18, 202);
        g.DrawString(SpeedFormatter.FormatBytes(today), _value, text, 18, 219);
        g.DrawString("This session", _small, muted, 178, 202);
        g.DrawString(SpeedFormatter.FormatBytes(session), _value, text, 178, 219);

        if (_config.DailyCapGb > 0)
        {
            float pct = (float)Math.Min(1, today / (_config.DailyCapGb * 1073741824.0));
            g.FillRectangle(new SolidBrush(p.OverlayBorder), 20, 248, 300, 4);
            g.FillRectangle(down, 20, 248, 300 * pct, 4);
            g.DrawString($"{pct:P0} of {_config.DailyCapGb:0.#} GB daily limit", _small, muted, 18, 253);
        }

        Button(g, BtnTest, _isSpeedTesting ? "Testing\u2026" : "Run speed test", p.DownloadAccent, p.IsLight ? Color.White : Color.Black);
        Button(g, BtnPause, _isPaused ? "Resume" : "Pause", p.CardBack, p.TextPrimary);
        Button(g, BtnSettings, "Settings", p.CardBack, p.TextPrimary);

        string footer = _speedTestStatus.Length > 0 ? _speedTestStatus : _snapshot?.AdapterName ?? "Detecting\u2026";
        g.DrawString(footer, _small, muted, new RectangleF(18, 316, 200, 17), trim);
        g.DrawString(_snapshot?.LocalIpAddress ?? "", _small, muted, new RectangleF(220, 316, 102, 17), right);

        void Button(Graphics gr, Rectangle r, string label, Color fill, Color fore)
        {
            using var path = TrayIconGenerator.CreateRoundRect(r, 6);
            using var bg = new SolidBrush(fill);
            using var fg = new SolidBrush(fore);
            gr.FillPath(bg, path);
            if (fill == p.CardBack) gr.DrawPath(line, path);
            gr.DrawString(label, _small, fg, r, center);
        }
    }

    private static void Plot(Graphics g, double[] v, double max, Color color)
    {
        var pts = new PointF[v.Length];
        for (int i = 0; i < v.Length; i++)
            pts[i] = new PointF(20 + i * 300f / (v.Length - 1), 187 - (float)(v[i] / max) * 62);
        using var pen = new Pen(color, 2f) { LineJoin = LineJoin.Round };
        g.DrawLines(pen, pts);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _title.Dispose();
            _big.Dispose();
            _value.Dispose();
            _small.Dispose();
        }
        base.Dispose(disposing);
    }
}
