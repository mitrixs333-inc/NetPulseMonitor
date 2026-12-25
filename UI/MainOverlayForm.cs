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
    private Font _monoFont;
    private Font _arrowFont;
    private float _dpiScale = 1f;
    private bool _isDragging;
    private Point _dragStartScreen;
    private Point _dragStartForm;
    private bool _wasDragged;

    private static readonly Color TransparentKey = Color.FromArgb(255, 1, 2, 3);

    public event EventHandler? OverlayClicked;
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
        BackColor = TransparentKey;
        TransparencyKey = TransparentKey;

        _monoFont = CreateSpeedFont(_config.FontSizePt);
        _arrowFont = CreateArrowFont(Math.Max(7.5f, _config.FontSizePt - 0.5f));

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
            cp.ExStyle |= NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_NOACTIVATE;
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
        Opacity = Math.Clamp(_config.OverlayOpacityPercent / 100.0, 0.45, 1.0);

        RebuildFonts();

        try
        {
            var palette = ThemePalette.Resolve(_config);
            int darkMode = palette.IsLight ? 0 : 1;
            NativeMethods.DwmSetWindowAttribute(Handle, NativeMethods.DWMWA_USE_IMMERSIVE_DARK_MODE, ref darkMode, sizeof(int));
        }
        catch { }

        SyncPosition();
        Invalidate();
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
        Invalidate();
    }

    public void SyncPosition()
    {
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
            newScale = DeviceDpi / 96f;
        }

        if (Math.Abs(newScale - _dpiScale) > 0.01f)
        {
            _dpiScale = newScale;
            RebuildFonts();
        }
    }

    private void RebuildFonts()
    {
        _monoFont?.Dispose();
        _arrowFont?.Dispose();
        _monoFont = CreateSpeedFont(_config.FontSizePt);
        _arrowFont = CreateArrowFont(Math.Max(7.5f, _config.FontSizePt - 0.5f));
    }

    private void SnapToTaskbar()
    {
        IntPtr taskbar = NativeMethods.FindWindow("Shell_TrayWnd", null);
        if (taskbar == IntPtr.Zero || !NativeMethods.GetWindowRect(taskbar, out var tbRect))
        {
            EnsureFloatingLayout();
            return;
        }

        int extraW = (int)Math.Max(0, (_config.FontSizePt - 9f) * 8f);
        int width = Scale(112 + extraW);
        int height = Math.Clamp(tbRect.Height - Scale(4), Scale(32), Scale(50));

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
        int extraW = (int)Math.Max(0, (_config.FontSizePt - 9f) * 10f);
        int width = Scale(126 + extraW);
        int height = Scale(44);
        if (Width != width || Height != height)
            Size = new Size(width, height);

        int x;
        int y;

        if (_config.FloatingX.HasValue && _config.FloatingY.HasValue)
        {
            x = _config.FloatingX.Value;
            y = _config.FloatingY.Value;

            var vScreen = SystemInformation.VirtualScreen;
            x = Math.Clamp(x, vScreen.Left, Math.Max(vScreen.Left, vScreen.Right - width));
            y = Math.Clamp(y, vScreen.Top, Math.Max(vScreen.Top, vScreen.Bottom - height));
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

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        g.Clear(TransparentKey);

        var palette = ThemePalette.Resolve(_config);
        var rect = new Rectangle(1, 1, Width - 2, Height - 2);
        int radius = _config.Mode == DisplayMode.FloatingPill ? rect.Height / 2 : Scale(7);

        if (!palette.IsGhost)
        {
            using var path = TrayIconGenerator.CreateRoundRect(rect, radius);
            Color fillColor = _config.Mode == DisplayMode.FloatingPill
                ? palette.OverlayBg
                : Color.FromArgb(Math.Min(230, (int)palette.OverlayBg.A), palette.OverlayBg);

            using var bgBrush = new SolidBrush(fillColor);
            g.FillPath(bgBrush, path);

            if (palette.IsAcrylic)
            {
                using var highlightPen = new Pen(Color.FromArgb(75, 255, 255, 255), 1f);
                g.DrawPath(highlightPen, path);
            }
            else if (_config.Mode == DisplayMode.FloatingPill || palette.OverlayBorder.A > 0)
            {
                using var borderPen = new Pen(palette.OverlayBorder, 1f);
                g.DrawPath(borderPen, path);
            }
        }

        string downText = _isPaused ? "Paused" : SpeedFormatter.FormatSpeed(_downloadBps, _config.Unit);
        string upText = _isPaused ? "—" : SpeedFormatter.FormatSpeed(_uploadBps, _config.Unit);

        int padX = _config.Mode == DisplayMode.FloatingPill ? Scale(12) : Scale(7);
        int rowHeight = Height / 2;

        DrawSpeedRow(g, "↑", palette.UploadAccent, upText, palette.TextPrimary, palette.IsGhost, padX, Scale(1), Width - padX * 2, rowHeight);
        DrawSpeedRow(g, "↓", palette.DownloadAccent, downText, palette.TextPrimary, palette.IsGhost, padX, rowHeight - Scale(1), Width - padX * 2, rowHeight);
    }

    private void DrawSpeedRow(
        Graphics g,
        string arrow,
        Color arrowColor,
        string text,
        Color textColor,
        bool drawShadow,
        int x,
        int y,
        int width,
        int height)
    {
        var arrowRect = new Rectangle(x, y, Scale(13), height);
        var textRect = new Rectangle(x + Scale(13), y, width - Scale(13), height);

        if (drawShadow)
        {
            var shadowColor = Color.FromArgb(200, 0, 0, 0);
            var sArrow = new Rectangle(arrowRect.X + 1, arrowRect.Y + 1, arrowRect.Width, arrowRect.Height);
            var sText = new Rectangle(textRect.X + 1, textRect.Y + 1, textRect.Width, textRect.Height);
            TextRenderer.DrawText(g, arrow, _arrowFont, sArrow, shadowColor, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, text, _monoFont, sText, shadowColor, TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
        }

        TextRenderer.DrawText(
            g,
            arrow,
            _arrowFont,
            arrowRect,
            arrowColor,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

        TextRenderer.DrawText(
            g,
            text,
            _monoFont,
            textRect,
            textColor,
            TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
    }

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

    private static Font CreateSpeedFont(float sizePt)
    {
        string[] candidates = new[] { "Cascadia Mono", "Consolas", "Segoe UI" };
        foreach (string family in candidates)
        {
            try
            {
                using var test = new Font(family, sizePt, FontStyle.Regular);
                if (string.Equals(test.Name, family, StringComparison.OrdinalIgnoreCase))
                    return new Font(family, sizePt, FontStyle.Regular);
            }
            catch { }
        }
        return new Font(SystemFonts.MessageBoxFont?.FontFamily ?? FontFamily.GenericMonospace, sizePt, FontStyle.Regular);
    }

    private static Font CreateArrowFont(float sizePt) => new("Segoe UI", sizePt, FontStyle.Bold);

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _monoFont.Dispose();
            _arrowFont.Dispose();
        }
        base.Dispose(disposing);
    }
}
