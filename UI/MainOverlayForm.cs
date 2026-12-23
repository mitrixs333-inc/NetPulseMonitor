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
    private Font _monoFont;
    private Font _arrowFont;
    private float _dpiScale = 1f;
    private bool _isDragging;
    private Point _dragStartScreen;
    private Point _dragStartForm;
    private bool _wasDragged;

    private static readonly Color TransparentKey = Color.FromArgb(255, 1, 2, 3);
    private static readonly Color DownloadColor = Color.FromArgb(255, 56, 189, 248);   // Sky Cyan
    private static readonly Color UploadColor = Color.FromArgb(255, 52, 211, 153);     // Emerald
    private static readonly Color TextPrimary = Color.FromArgb(255, 241, 245, 249);    // Slate 100
    private static readonly Color PillBg = Color.FromArgb(232, 13, 18, 28);            // Deep Obsidian
    private static readonly Color PillBorder = Color.FromArgb(140, 148, 163, 184);     // Subtle Slate Border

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

        _monoFont = CreateSpeedFont(9f);
        _arrowFont = CreateArrowFont(8.5f);

        Size = new Size(104, 38);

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
        ApplyDarkModeAndStyles();
        UpdateDpiScale();
        ApplyClickThrough(_config.ClickThrough && _config.Mode == DisplayMode.FloatingPill);
    }

    private void ApplyDarkModeAndStyles()
    {
        try
        {
            int darkMode = 1;
            NativeMethods.DwmSetWindowAttribute(Handle, NativeMethods.DWMWA_USE_IMMERSIVE_DARK_MODE, ref darkMode, sizeof(int));
        }
        catch
        {
            // Ignore on older Windows builds
        }
    }

    public void ApplyClickThrough(bool enable)
    {
        if (!IsHandleCreated)
            return;

        nint exStyle = NativeMethods.GetWindowLongPtr(Handle, NativeMethods.GWL_EXSTYLE);
        if (enable)
        {
            exStyle |= NativeMethods.WS_EX_TRANSPARENT | NativeMethods.WS_EX_LAYERED;
        }
        else
        {
            exStyle &= ~NativeMethods.WS_EX_TRANSPARENT;
        }
        NativeMethods.SetWindowLongPtr(Handle, NativeMethods.GWL_EXSTYLE, exStyle);
    }

    public void UpdateSpeed(double downloadBps, double uploadBps)
    {
        _downloadBps = downloadBps;
        _uploadBps = uploadBps;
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

        if (Visible)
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
            _monoFont.Dispose();
            _arrowFont.Dispose();
            _monoFont = CreateSpeedFont(9f);
            _arrowFont = CreateArrowFont(8.5f);
        }
    }

    private void SnapToTaskbar()
    {
        IntPtr taskbar = NativeMethods.FindWindow("Shell_TrayWnd", null);
        if (taskbar == IntPtr.Zero || !NativeMethods.GetWindowRect(taskbar, out var tbRect))
        {
            EnsureFloatingLayout();
            return;
        }

        int width = Scale(108);
        int height = Math.Clamp(tbRect.Height - Scale(4), Scale(32), Scale(48));

        // Position immediately left of TrayNotifyWnd (clock/system tray)
        IntPtr trayNotify = NativeMethods.FindWindowEx(taskbar, IntPtr.Zero, "TrayNotifyWnd", null);
        int x;
        int y;

        if (tbRect.Width >= tbRect.Height)
        {
            // Horizontal taskbar (bottom or top)
            if (trayNotify != IntPtr.Zero && NativeMethods.GetWindowRect(trayNotify, out var trayRect))
            {
                x = trayRect.Left - width - Scale(6);
            }
            else
            {
                x = tbRect.Right - width - Scale(180);
            }
            y = tbRect.Top + (tbRect.Height - height) / 2;
        }
        else
        {
            // Vertical taskbar (left or right edge)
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
        int width = Scale(120);
        int height = Scale(42);
        if (Width != width || Height != height)
            Size = new Size(width, height);

        int x;
        int y;

        if (_config.FloatingX.HasValue && _config.FloatingY.HasValue)
        {
            x = _config.FloatingX.Value;
            y = _config.FloatingY.Value;

            // Keep pill inside visible virtual screen bounds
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

        var rect = new Rectangle(1, 1, Width - 2, Height - 2);
        int radius = _config.Mode == DisplayMode.FloatingPill ? rect.Height / 2 : Scale(7);

        using (var path = TrayIconGenerator.CreateRoundRect(rect, radius))
        {
            if (_config.Mode == DisplayMode.FloatingPill)
            {
                using var bgBrush = new SolidBrush(PillBg);
                g.FillPath(bgBrush, path);

                using var borderPen = new Pen(PillBorder, 1f);
                g.DrawPath(borderPen, path);
            }
            else
            {
                // Subtle translucent dark pill matching Windows 10/11 taskbar dark mode
                using var bgBrush = new SolidBrush(Color.FromArgb(180, 16, 20, 28));
                g.FillPath(bgBrush, path);
            }
        }

        string downText = SpeedFormatter.FormatSpeed(_downloadBps, _config.UseBits);
        string upText = SpeedFormatter.FormatSpeed(_uploadBps, _config.UseBits);

        int padX = _config.Mode == DisplayMode.FloatingPill ? Scale(12) : Scale(7);
        int rowHeight = Height / 2;

        // Top row: Upload (↑)
        DrawSpeedRow(g, "↑", UploadColor, upText, padX, Scale(1), Width - padX * 2, rowHeight);

        // Bottom row: Download (↓)
        DrawSpeedRow(g, "↓", DownloadColor, downText, padX, rowHeight - Scale(1), Width - padX * 2, rowHeight);
    }

    private void DrawSpeedRow(
        Graphics g,
        string arrow,
        Color arrowColor,
        string text,
        int x,
        int y,
        int width,
        int height)
    {
        var arrowRect = new Rectangle(x, y, Scale(13), height);
        TextRenderer.DrawText(
            g,
            arrow,
            _arrowFont,
            arrowRect,
            arrowColor,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

        var textRect = new Rectangle(x + Scale(13), y, width - Scale(13), height);
        TextRenderer.DrawText(
            g,
            text,
            _monoFont,
            textRect,
            TextPrimary,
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
        string[] candidates = ["Cascadia Mono", "Consolas", "Segoe UI"];
        foreach (string family in candidates)
        {
            try
            {
                using var test = new Font(family, sizePt, FontStyle.Regular);
                if (string.Equals(test.Name, family, StringComparison.OrdinalIgnoreCase))
                    return new Font(family, sizePt, FontStyle.Regular);
            }
            catch
            {
                // Try next font family
            }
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
