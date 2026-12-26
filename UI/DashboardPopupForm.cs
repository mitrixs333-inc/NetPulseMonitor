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

    private const int W = 340, H = 368;
    private int _phase;
    private readonly Icon _logo = TrayIconGenerator.CreateIcon(new Size(48, 48));
    private readonly Font _title = F("Segoe UI Semibold", 15);
    private readonly Font _big = F("Segoe UI Semibold", 24);
    private readonly Font _value = F("Segoe UI Semibold", 14);
    private readonly Font _small = F("Segoe UI", 12);

    private static readonly Rectangle BtnTest = new(20, 272, 136, 34);
    private static readonly Rectangle BtnPause = new(164, 272, 70, 34);
    private static readonly Rectangle BtnSettings = new(242, 272, 78, 34);
    private static readonly Rectangle BtnClose = new(308, 14, 22, 22);
    private Bitmap? _backdrop;
    private Point _mouse = new(-1, -1);
    private bool _down;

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
            _mouse = Logical(e.Location);
            Cursor = BtnTest.Contains(_mouse) || BtnPause.Contains(_mouse) || BtnSettings.Contains(_mouse) || BtnClose.Contains(_mouse) ? Cursors.Hand : Cursors.Default;
            Invalidate();
        };
        MouseLeave += (_, _) => { _mouse = new Point(-1, -1); _down = false; Invalidate(); };
        MouseDown += (_, _) => { _down = true; Invalidate(); };
        MouseUp += (_, _) => { _down = false; Invalidate(); };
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
        // Region rounds the corners on Windows 10 too
        using (var shape = TrayIconGenerator.CreateRoundRect(new Rectangle(0, 0, Width, Height), (int)(14 * _s)))
            Region = new Region(shape);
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
        if (!Visible)
        {
            CaptureBackdrop();
            Show();
        }
        Invalidate();
    }

    // Liquid glass: blur what is behind the popup, taken just before it appears
    private void CaptureBackdrop()
    {
        _backdrop?.Dispose();
        _backdrop = null;
        try
        {
            using var shot = new Bitmap(Width, Height);
            using (var g = Graphics.FromImage(shot)) g.CopyFromScreen(Location, Point.Empty, Size);
            using var small = new Bitmap(shot, Math.Max(1, Width / 16), Math.Max(1, Height / 16));
            _backdrop = new Bitmap(W, H);
            using var target = Graphics.FromImage(_backdrop);
            target.InterpolationMode = InterpolationMode.HighQualityBicubic;
            target.DrawImage(small, new Rectangle(-12, -12, W + 24, H + 24));
        }
        catch { _backdrop = null; }
    }

    private Point Logical(Point p) => new((int)(p.X / _s), (int)(p.Y / _s));

    private async void OnClick(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        var p = Logical(e.Location);
        if (BtnClose.Contains(p)) Hide();
        else if (BtnSettings.Contains(p)) SettingsRequested?.Invoke(this, EventArgs.Empty);
        else if (BtnPause.Contains(p)) PauseToggled?.Invoke(this, EventArgs.Empty);
        else if (BtnTest.Contains(p) && !_isSpeedTesting)
        {
            _isSpeedTesting = true;
            _phase = 1;
            _speedTestStatus = "Testing download\u2026";
            Invalidate();
            var (ok, bps, _) = await SpeedTester.RunQuickDownloadTestAsync();
            _phase = 2;
            _speedTestStatus = "Testing upload\u2026";
            Invalidate();
            double up = await SpeedTester.RunUploadTestAsync();
            _isSpeedTesting = false;
            string Show(bool good, double v) => good ? SpeedFormatter.FormatSpeed(v, _config.Unit) : "failed";
            _speedTestStatus = $"\u2193 {Show(ok, bps)}     \u2191 {Show(up >= 0, up)}";
            Invalidate();
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var p = ThemePalette.Resolve(_config);
        bool glass = _config.Theme == AppTheme.Glass && !p.IsLight;
        g.ScaleTransform(_s, _s);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

        var all = new Rectangle(0, 0, W, H);
        if (glass)
        {
            if (_backdrop != null) g.DrawImage(_backdrop, all);
            using var tint = new SolidBrush(Color.FromArgb(_backdrop != null ? 178 : 255, 18, 12, 30));
            g.FillRectangle(tint, all);
            using var sheen = new LinearGradientBrush(new Rectangle(0, 0, W, 111), Color.FromArgb(46, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90f);
            g.FillRectangle(sheen, 0, 0, W, 110);
        }
        using (var edge = TrayIconGenerator.CreateRoundRect(new Rectangle(0, 0, W - 1, H - 1), 14))
        using (var rim = new Pen(p.IsLight ? Color.FromArgb(45, 0, 0, 0) : Color.FromArgb(75, 255, 255, 255)))
            g.DrawPath(rim, edge);

        using var text = new SolidBrush(p.TextPrimary);
        using var muted = new SolidBrush(glass ? Color.FromArgb(190, 201, 218) : p.TextMuted);
        using var down = new SolidBrush(p.DownloadAccent);
        using var up = new SolidBrush(p.UploadAccent);
        using var line = new Pen(Color.FromArgb(40, p.TextPrimary));
        using var right = new StringFormat { Alignment = StringAlignment.Far };
        using var middle = new StringFormat { LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap };
        using var trim = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };

        g.DrawIcon(_logo, new Rectangle(18, 14, 20, 20));
        g.DrawString("NetPulse", _title, text, 42, 14);
        if (_config.EnablePing)
            g.DrawString(_snapshot?.PingMs is int ms ? $"Ping {ms} ms" : "No ping reply", _small, muted, new RectangleF(120, 17, 180, 18), right);
        using (var x = new Pen(BtnClose.Contains(_mouse) ? p.TextPrimary : muted.Color, 1.6f))
        {
            g.DrawLine(x, 315, 21, 323, 29);
            g.DrawLine(x, 323, 21, 315, 29);
        }

        string Speed(double v) => _isPaused ? "Paused" : SpeedFormatter.FormatSpeed(v, _config.Unit);
        g.DrawString("\u2193 Download", _small, down, 18, 48);
        g.DrawString(Speed(_snapshot?.DownloadBytesPerSec ?? 0), _big, text, 16, 63);
        g.DrawString("\u2191 Upload", _small, up, 178, 48);
        g.DrawString(Speed(_snapshot?.UploadBytesPerSec ?? 0), _big, text, 176, 63);

        g.DrawLine(line, 20, 188, 320, 188);
        using (var grid = new Pen(Color.FromArgb(18, p.TextPrimary)))
        {
            g.DrawLine(grid, 20, 156, 320, 156);
            g.DrawLine(grid, 20, 125, 320, 125);
        }
        if (_snapshot != null)
        {
            // 100 KB/s floor, so background chatter stays flat
            double max = Math.Max(102400, Math.Max(_snapshot.DownloadHistory.Max(), _snapshot.UploadHistory.Max()));
            g.DrawString($"Last 60 s, scale {SpeedFormatter.FormatSpeed(max, _config.Unit)}", _small, muted, 18, 104);
            Plot(g, _snapshot.DownloadHistory, max, p.DownloadAccent, true);
            Plot(g, _snapshot.UploadHistory, max, p.UploadAccent, false);
        }

        ulong today = _config.TodayDownloadBytes + _config.TodayUploadBytes;
        ulong session = (_snapshot?.SessionDownloadBytes ?? 0) + (_snapshot?.SessionUploadBytes ?? 0);
        string[] names = { "Today", "7 days", "30 days", "Session" };
        ulong[] totals = { today, _config.UsageForDays(7), _config.UsageForDays(30), session };
        for (int i = 0; i < 4; i++)
        {
            g.DrawString(names[i], _small, muted, 18 + i * 78, 202);
            g.DrawString(SpeedFormatter.FormatBytes(totals[i]), _value, text, 18 + i * 78, 219);
        }
        if (_config.DailyCapGb > 0)
        {
            float pct = (float)Math.Min(1, today / (_config.DailyCapGb * 1073741824.0));
            using var track = new SolidBrush(line.Color);
            g.FillRectangle(track, 20, 248, 300, 4);
            g.FillRectangle(down, 20, 248, 300 * pct, 4);
            g.DrawString($"{pct:P0} of {_config.DailyCapGb:0.#} GB daily limit", _small, muted, 18, 253);
        }

        Button(BtnTest, _isSpeedTesting ? "Testing\u2026" : "Speed test", 0, true);
        Button(BtnPause, _isPaused ? "Resume" : "Pause", _isPaused ? 2 : 1, false);
        Button(BtnSettings, "Settings", 3, false);

        string adapter = _snapshot?.AdapterName ?? "Detecting\u2026";
        if (adapter.IndexOf("Wireless", StringComparison.OrdinalIgnoreCase) >= 0 || adapter.IndexOf("Wi-Fi", StringComparison.OrdinalIgnoreCase) >= 0) adapter = "Wi-Fi";
        if (_isSpeedTesting)
        {
            using var track = new SolidBrush(line.Color);
            g.FillRectangle(track, 20, 314, 300, 3);
            g.FillRectangle(down, 20, 314, _phase == 1 ? 150 : 280, 3);
        }
        g.DrawString(_speedTestStatus.Length > 0 ? _speedTestStatus : "No speed test yet", _small, _speedTestStatus.Length > 0 ? text : muted, new RectangleF(18, 320, 304, 17), trim);
        g.DrawString(adapter, _small, muted, new RectangleF(18, 345, 200, 17), trim);
        g.DrawString(_snapshot?.LocalIpAddress ?? "", _small, muted, new RectangleF(220, 345, 102, 17), right);

        void Button(Rectangle r, string label, int icon, bool primary)
        {
            bool hover = r.Contains(_mouse);
            Color fill = primary
                ? (hover ? Color.FromArgb(124, 58, 237) : Color.FromArgb(109, 40, 217))
                : Color.FromArgb(hover ? 42 : 20, p.IsLight ? Color.Black : Color.White);
            if (hover && _down) fill = ControlPaint.Dark(fill, 0.05f);
            using var path = TrayIconGenerator.CreateRoundRect(r, 8);
            using var bg = new SolidBrush(fill);
            using var rim = new Pen(Color.FromArgb(48, p.IsLight ? Color.Black : Color.White));
            g.FillPath(bg, path);
            g.DrawPath(rim, path);
            Color fore = primary ? Color.White : p.TextPrimary;
            using var fg = new SolidBrush(fore);
            using var pen = new Pen(fore, 1.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            float width = g.MeasureString(label, _small).Width;
            float x = r.X + (r.Width - width - 17) / 2, y = r.Y + r.Height / 2f;
            if (icon == 0) { g.DrawArc(pen, x, y - 6, 12, 12, 150, 240); g.DrawLine(pen, x + 6, y, x + 9, y - 3); }
            else if (icon == 1) { g.DrawLine(pen, x + 3, y - 5, x + 3, y + 5); g.DrawLine(pen, x + 9, y - 5, x + 9, y + 5); }
            else if (icon == 2) g.FillPolygon(fg, new[] { new PointF(x + 2, y - 6), new PointF(x + 11, y), new PointF(x + 2, y + 6) });
            else
            {
                g.DrawLine(pen, x, y - 3, x + 12, y - 3); g.FillEllipse(fg, x + 7, y - 5.5f, 5, 5);
                g.DrawLine(pen, x, y + 4, x + 12, y + 4); g.FillEllipse(fg, x + 1, y + 1.5f, 5, 5);
            }
            g.DrawString(label, _small, fg, new RectangleF(x + 16, r.Y, width + 8, r.Height), middle);
        }
    }

    private static void Plot(Graphics g, double[] v, double max, Color color, bool area)
    {
        var pts = new PointF[v.Length];
        for (int i = 0; i < v.Length; i++)
            pts[i] = new PointF(20 + i * 300f / (v.Length - 1), 187 - (float)(v[i] / max) * 62);
        if (area)
        {
            using var shape = new GraphicsPath();
            shape.AddLines(pts);
            shape.AddLine(320, 188, 20, 188);
            using var fill = new SolidBrush(Color.FromArgb(48, color));
            g.FillPath(fill, shape);
        }
        using var pen = new Pen(color, 1.8f) { LineJoin = LineJoin.Round };
        g.DrawLines(pen, pts);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _backdrop?.Dispose();
            _title.Dispose();
            _big.Dispose();
            _value.Dispose();
            _small.Dispose();
        }
        base.Dispose(disposing);
    }
}
