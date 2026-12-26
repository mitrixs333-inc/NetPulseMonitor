using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using NetPulseMonitor.Config;
using NetPulseMonitor.Core;

namespace NetPulseMonitor.UI;

public sealed class MainOverlayForm : Form
{
    private readonly AppConfig _config;
    private double _downloadBps;
    private double _uploadBps;
    private bool _isPaused;
    private Font _speedFont;
    private float _dpiScale = 1f;
    private bool _isDragging;
    private Point _dragStartScreen;
    private Point _dragStartForm;
    private bool _wasDragged;

    public event EventHandler? OverlayClicked;
    public event EventHandler? DragStarted;
    public event EventHandler? OverlayHoverEnter;
    public event EventHandler? OverlayHoverLeave;
    public event EventHandler<Point>? FloatingPositionCommitted;

    public MainOverlayForm(AppConfig config)
    {
        _config = config;

        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        DoubleBuffered = true;
        AutoScaleMode = AutoScaleMode.None;
        KeyPreview = false;
        _speedFont = CreateSpeedFont(1f);

        Size = new Size(112, 38);

        MouseEnter += (_, _) => OverlayHoverEnter?.Invoke(this, EventArgs.Empty);
        MouseLeave += (_, _) => OverlayHoverLeave?.Invoke(this, EventArgs.Empty);
        MouseDown += OnOverlayMouseDown;
        MouseMove += OnOverlayMouseMove;
        MouseUp += OnOverlayMouseUp;
    }

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_NOACTIVATE | NativeMethods.WS_EX_LAYERED;
            return cp;
        }
    }

    protected override bool ShowWithoutActivation => true;

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        ApplyThemeAndAppearance();
        UpdateDpiScale();
        ApplyClickThrough(_config.ClickThrough && _config.Mode == DisplayMode.FloatingPill);
    }

    public void ApplyThemeAndAppearance()
    {
        RebuildFonts();

        try
        {
            var palette = ThemePalette.Resolve(_config);
            int darkMode = palette.IsLight ? 0 : 1;
            NativeMethods.DwmSetWindowAttribute(Handle, NativeMethods.DWMWA_USE_IMMERSIVE_DARK_MODE, ref darkMode, sizeof(int));
        }
        catch { }

        SyncPosition();
        Render();
    }

    public void ApplyClickThrough(bool enable)
    {
        if (!IsHandleCreated)
            return;

        nint exStyle = NativeMethods.GetWindowLongPtr(Handle, NativeMethods.GWL_EXSTYLE);
        if (enable)
            exStyle |= NativeMethods.WS_EX_TRANSPARENT | NativeMethods.WS_EX_LAYERED;
        else
            exStyle &= ~NativeMethods.WS_EX_TRANSPARENT;

        NativeMethods.SetWindowLongPtr(Handle, NativeMethods.GWL_EXSTYLE, exStyle);
    }

    public void UpdateSpeed(double downloadBps, double uploadBps, bool isPaused)
    {
        _downloadBps = downloadBps;
        _uploadBps = uploadBps;
        _isPaused = isPaused;
        Render();
    }

    public void SyncPosition()
    {
        if (_isDragging) return; // the refresh timer must not pull the pill back mid-drag
        UpdateDpiScale();

        if (_config.Mode == DisplayMode.TaskbarDocked)
        {
            ApplyClickThrough(false);
            SnapToTaskbar();
        }
        else
        {
            ApplyClickThrough(_config.ClickThrough);
            EnsureFloatingLayout();
        }

        if (Visible && IsHandleCreated)
        {
            NativeMethods.SetWindowPos(
                Handle,
                NativeMethods.HWND_TOPMOST,
                Left,
                Top,
                Width,
                Height,
                NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW);
        }

        Render();
    }

    public void ResetPosition()
    {
        _config.FloatingX = null;
        _config.FloatingY = null;
        SyncPosition();
    }

    private void UpdateDpiScale()
    {
        float newScale = 1f;
        try
        {
            if (IsHandleCreated)
            {
                uint dpi = NativeMethods.GetDpiForWindow(Handle);
                if (dpi > 0)
                    newScale = dpi / 96f;
            }
        }
        catch
        {
            newScale = 1f;
        }

        if (Math.Abs(newScale - _dpiScale) > 0.01f)
        {
            _dpiScale = newScale;
            RebuildFonts();
        }
    }

    private void RebuildFonts()
    {
        _speedFont?.Dispose();
        _speedFont = CreateSpeedFont(_dpiScale);
    }

    private Font CreateSpeedFont(float scale) =>
        new("Segoe UI Semibold", Util.Clamp(_config.FontSizePt, 8f, 12f) * 1.35f * scale, FontStyle.Regular, GraphicsUnit.Pixel);

    private void SnapToTaskbar()
    {
        IntPtr taskbar = NativeMethods.FindWindow("Shell_TrayWnd", null);
        if (taskbar == IntPtr.Zero || !NativeMethods.GetWindowRect(taskbar, out var tbRect))
        {
            EnsureFloatingLayout();
            return;
        }

        int width = Scale(188);
        int height = Util.Clamp(tbRect.Height - Scale(6), Scale(26), Scale(32));

        IntPtr trayNotify = NativeMethods.FindWindowEx(taskbar, IntPtr.Zero, "TrayNotifyWnd", null);
        int x;
        int y;

        if (tbRect.Width >= tbRect.Height)
        {
            if (trayNotify != IntPtr.Zero && NativeMethods.GetWindowRect(trayNotify, out var trayRect))
                x = trayRect.Left - width - Scale(6);
            else
                x = tbRect.Right - width - Scale(180);

            y = tbRect.Top + (tbRect.Height - height) / 2;
        }
        else
        {
            width = Math.Max(Scale(84), tbRect.Width - Scale(4));
            height = Scale(48);
            x = tbRect.Left + (tbRect.Width - width) / 2;
            y = trayNotify != IntPtr.Zero && NativeMethods.GetWindowRect(trayNotify, out var trayRect)
                ? trayRect.Top - height - Scale(6)
                : tbRect.Bottom - height - Scale(120);
        }

        if (Width != width || Height != height)
            Size = new Size(width, height);

        if (Left != x || Top != y)
            Location = new Point(x, y);
    }

    private void EnsureFloatingLayout()
    {
        int width = Scale(192);
        int height = Scale(34);
        if (Width != width || Height != height)
            Size = new Size(width, height);

        int x;
        int y;

        if (_config.FloatingX.HasValue && _config.FloatingY.HasValue)
        {
            x = _config.FloatingX.Value;
            y = _config.FloatingY.Value;

            var vScreen = SystemInformation.VirtualScreen;
            x = Util.Clamp(x, vScreen.Left, Math.Max(vScreen.Left, vScreen.Right - width));
            y = Util.Clamp(y, vScreen.Top, Math.Max(vScreen.Top, vScreen.Bottom - height));
        }
        else
        {
            var workArea = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1920, 1080);
            x = workArea.Right - width - Scale(16);
            y = workArea.Bottom - height - Scale(16);
        }

        if (Left != x || Top != y)
            Location = new Point(x, y);
    }

    // Per-pixel alpha keeps edges, arrows and digits sharp over the taskbar
    private void Render()
    {
        if (!IsHandleCreated || Width < 1 || Height < 1) return;
        var p = ThemePalette.Resolve(_config);
        using var bmp = new Bitmap(Width, Height, PixelFormat.Format32bppPArgb);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            using var path = TrayIconGenerator.CreateRoundRect(r, Scale(9));
            bool glass = !p.IsLight && p.FormBackSolid.R > 0;
            using var fill = new LinearGradientBrush(new Rectangle(0, 0, Width, Height),
                p.IsLight ? Color.FromArgb(225, 255, 255, 255) : glass ? Color.FromArgb(70, 255, 255, 255) : Color.FromArgb(235, 0, 0, 0),
                p.IsLight ? Color.FromArgb(205, 240, 243, 248) : glass ? Color.FromArgb(28, 255, 255, 255) : Color.FromArgb(235, 0, 0, 0), 90f);
            using var rim = new Pen(p.IsLight ? Color.FromArgb(60, 0, 0, 0) : Color.FromArgb(70, 255, 255, 255));
            g.FillPath(fill, path);
            g.DrawPath(rim, path);

            bool stack = Width < Scale(150);
            float gap = Scale(10), a = SegmentWidth(g, _downloadBps), b = SegmentWidth(g, _uploadBps);
            float left = Math.Max(0, (Width - a - b - gap) / 2);
            int h = stack ? Height / 2 : Height;
            Segment(g, p, new RectangleF(stack ? 0 : left, 0, a, h), true, p.DownloadAccent, _downloadBps);
            Segment(g, p, new RectangleF(stack ? 0 : left + a + gap, stack ? h : 0, b, h), false, p.UploadAccent, _uploadBps);
        }

        IntPtr screen = GetDC(IntPtr.Zero), memory = CreateCompatibleDC(screen), hbmp = bmp.GetHbitmap(Color.FromArgb(0)), old = SelectObject(memory, hbmp);
        var pos = new Point(Left, Top);
        var size = Size;
        var src = Point.Empty;
        var blend = new Blend32 { SourceConstantAlpha = (byte)(255 * Util.Clamp(_config.OverlayOpacityPercent, 40, 100) / 100), AlphaFormat = 1 };
        UpdateLayeredWindow(Handle, screen, ref pos, ref size, memory, ref src, 0, ref blend, 2);
        SelectObject(memory, old);
        DeleteObject(hbmp);
        DeleteDC(memory);
        ReleaseDC(IntPtr.Zero, screen);
    }

    private string Value(double bps) => _isPaused ? "Paused" : SpeedFormatter.FormatSpeed(bps, _config.Unit);

    private float SegmentWidth(Graphics g, double bps) => Scale(19) + g.MeasureString(Value(bps), _speedFont).Width;

    private void Segment(Graphics g, ThemePalette p, RectangleF r, bool down, Color accent, double bps)
    {
        float d = Scale(16), x = r.X, cy = r.Y + r.Height / 2f;
        using var dot = new SolidBrush(Color.FromArgb(55, accent));
        g.FillEllipse(dot, x, cy - d / 2, d, d);
        using var pen = new Pen(accent, 2.2f * _dpiScale) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        float cx = x + d / 2, a = Scale(4), tip = down ? cy + a : cy - a, tail = down ? cy - a : cy + a, wing = down ? tip - Scale(3) : tip + Scale(3);
        g.DrawLine(pen, cx, tail, cx, tip);
        g.DrawLines(pen, new[] { new PointF(cx - Scale(3), wing), new PointF(cx, tip), new PointF(cx + Scale(3), wing) });
        using var text = new SolidBrush(p.TextPrimary);
        using var format = new StringFormat { LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap };
        string value = Value(bps);
        g.DrawString(value, _speedFont, text, new RectangleF(x + d + Scale(3), r.Y, r.Right - x - d - Scale(3), r.Height + 1), format);
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct Blend32 { public byte BlendOp, BlendFlags, SourceConstantAlpha, AlphaFormat; }

    [DllImport("user32.dll")] private static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr dst, ref Point pos, ref Size size, IntPtr src, ref Point srcPos, int key, ref Blend32 blend, int flags);
    [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr hwnd, IntPtr dc);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr dc);

    private void OnOverlayMouseDown(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left)
            return;

        _wasDragged = false;
        if (_config.Mode == DisplayMode.FloatingPill && !_config.ClickThrough)
        {
            _isDragging = true;
            _dragStartScreen = Cursor.Position;
            _dragStartForm = Location;
        }
    }

    private void OnOverlayMouseMove(object? sender, MouseEventArgs e)
    {
        if (!_isDragging)
            return;

        Point current = Cursor.Position;
        int dx = current.X - _dragStartScreen.X;
        int dy = current.Y - _dragStartScreen.Y;
        if (Math.Abs(dx) > 3 || Math.Abs(dy) > 3)
        {
            if (!_wasDragged) DragStarted?.Invoke(this, EventArgs.Empty);
            _wasDragged = true;
            Location = new Point(_dragStartForm.X + dx, _dragStartForm.Y + dy);
        }
    }

    private void OnOverlayMouseUp(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left)
            return;

        if (_isDragging)
        {
            _isDragging = false;
            if (_wasDragged)
            {
                FloatingPositionCommitted?.Invoke(this, Location);
                return;
            }
        }

        OverlayClicked?.Invoke(this, EventArgs.Empty);
    }

    private int Scale(int px) => Math.Max(1, (int)Math.Round(px * _dpiScale));

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _speedFont.Dispose();
        }
        base.Dispose(disposing);
    }
}
