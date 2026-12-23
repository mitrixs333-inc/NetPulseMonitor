using NetPulseMonitor.Config;
using NetPulseMonitor.Core;

namespace NetPulseMonitor.UI;

public sealed class SystemTrayAppContext : ApplicationContext
{
    private readonly AppConfig _config;
    private readonly NetworkEngine _engine;
    private readonly MainOverlayForm _overlay;
    private readonly DashboardPopupForm _dashboard;
    private readonly NotifyIcon _trayIcon;
    private readonly Icon _icon;
    private readonly System.Windows.Forms.Timer _pollTimer;
    private readonly System.Windows.Forms.Timer _positionTimer;
    private readonly System.Windows.Forms.Timer _hoverCloseTimer;

    private ToolStripMenuItem _unitMenuItem = null!;
    private ToolStripMenuItem _modeDockedMenuItem = null!;
    private ToolStripMenuItem _modeFloatingMenuItem = null!;
    private ToolStripMenuItem _clickThroughMenuItem = null!;
    private ToolStripMenuItem _pollRateMenuItem = null!;
    private ToolStripMenuItem _pingMenuItem = null!;
    private ToolStripMenuItem _fullscreenMenuItem = null!;
    private ToolStripMenuItem _startupMenuItem = null!;

    private int _ticksSinceSave;
    private bool _isHiddenForFullscreen;
    private bool _pinnedByClick;

    public SystemTrayAppContext()
    {
        _config = AppConfig.Load();
        _engine = new NetworkEngine();
        _icon = TrayIconGenerator.CreateIcon();

        _overlay = new MainOverlayForm(_config);
        _dashboard = new DashboardPopupForm(_config);

        _overlay.OverlayClicked += OnOverlayClicked;
        _overlay.OverlayHoverEnter += OnOverlayHoverEnter;
        _overlay.OverlayHoverLeave += OnOverlayHoverLeave;
        _overlay.FloatingPositionCommitted += OnFloatingPositionCommitted;

        _trayIcon = new NotifyIcon
        {
            Icon = _icon,
            Text = "NetPulse Monitor",
            Visible = true,
            ContextMenuStrip = BuildContextMenu()
        };
        _trayIcon.DoubleClick += (_, _) => ToggleDashboardClick();

        _pollTimer = new System.Windows.Forms.Timer { Interval = _config.PollIntervalMs };
        _pollTimer.Tick += OnPollTick;

        _positionTimer = new System.Windows.Forms.Timer { Interval = 1200 };
        _positionTimer.Tick += OnPositionTick;

        _hoverCloseTimer = new System.Windows.Forms.Timer { Interval = 260 };
        _hoverCloseTimer.Tick += OnHoverCloseTick;

        _overlay.Show();
        _overlay.SyncPosition();

        // Prime initial baseline sample
        _engine.Sample(_config.EnablePing, _config.PingTarget);

        _pollTimer.Start();
        _positionTimer.Start();
    }

    private ContextMenuStrip BuildContextMenu()
    {
        var menu = new ContextMenuStrip
        {
            ShowImageMargin = false
        };

        var showDashItem = new ToolStripMenuItem("Show Dashboard", null, (_, _) => ToggleDashboardClick());
        menu.Items.Add(showDashItem);
        menu.Items.Add(new ToolStripSeparator());

        _unitMenuItem = new ToolStripMenuItem("Show in Mbps (Bits)", null, (_, _) =>
        {
            _config.UseBits = !_config.UseBits;
            _config.Save();
            RefreshMenuChecks();
            _overlay.Invalidate();
            _dashboard.Invalidate();
        });
        menu.Items.Add(_unitMenuItem);

        _modeDockedMenuItem = new ToolStripMenuItem("Taskbar Docked", null, (_, _) => SetDisplayMode(DisplayMode.TaskbarDocked));
        _modeFloatingMenuItem = new ToolStripMenuItem("Floating Pill", null, (_, _) => SetDisplayMode(DisplayMode.FloatingPill));
        menu.Items.Add(_modeDockedMenuItem);
        menu.Items.Add(_modeFloatingMenuItem);

        _clickThroughMenuItem = new ToolStripMenuItem("Click-Through (Floating)", null, (_, _) =>
        {
            _config.ClickThrough = !_config.ClickThrough;
            _config.Save();
            _overlay.SyncPosition();
            RefreshMenuChecks();
        });
        menu.Items.Add(_clickThroughMenuItem);

        _pollRateMenuItem = new ToolStripMenuItem("Fast Refresh (500 ms)", null, (_, _) =>
        {
            _config.PollIntervalMs = _config.PollIntervalMs <= 500 ? 1000 : 500;
            _pollTimer.Interval = _config.PollIntervalMs;
            _config.Save();
            RefreshMenuChecks();
        });
        menu.Items.Add(_pollRateMenuItem);

        _pingMenuItem = new ToolStripMenuItem("Live Ping (1.1.1.1)", null, (_, _) =>
        {
            _config.EnablePing = !_config.EnablePing;
            _config.Save();
            RefreshMenuChecks();
            _dashboard.Invalidate();
        });
        menu.Items.Add(_pingMenuItem);

        _fullscreenMenuItem = new ToolStripMenuItem("Auto-Hide in Fullscreen", null, (_, _) =>
        {
            _config.HideOnFullscreen = !_config.HideOnFullscreen;
            _config.Save();
            RefreshMenuChecks();
            if (!_config.HideOnFullscreen && _isHiddenForFullscreen)
            {
                _isHiddenForFullscreen = false;
                _overlay.Show();
                _overlay.SyncPosition();
            }
        });
        menu.Items.Add(_fullscreenMenuItem);

        menu.Items.Add(new ToolStripSeparator());

        var resetPosItem = new ToolStripMenuItem("Reset Position", null, (_, _) =>
        {
            _config.ClickThrough = false;
            _config.Save();
            _overlay.ResetPosition();
            RefreshMenuChecks();
        });
        menu.Items.Add(resetPosItem);

        _startupMenuItem = new ToolStripMenuItem("Start with Windows", null, (_, _) =>
        {
            bool targetState = !StartupManager.IsEnabled();
            StartupManager.SetEnabled(targetState);
            RefreshMenuChecks();
        });
        menu.Items.Add(_startupMenuItem);

        var resetUsageItem = new ToolStripMenuItem("Reset Data Usage", null, (_, _) =>
        {
            _engine.ResetSessionUsage();
            _config.ResetDailyUsage();
            _config.Save();
            _dashboard.Invalidate();
        });
        menu.Items.Add(resetUsageItem);

        menu.Items.Add(new ToolStripSeparator());

        var exitItem = new ToolStripMenuItem("Exit", null, (_, _) => ExitApplication());
        menu.Items.Add(exitItem);

        RefreshMenuChecks();
        return menu;
    }

    private void RefreshMenuChecks()
    {
        _unitMenuItem.Checked = _config.UseBits;
        _modeDockedMenuItem.Checked = _config.Mode == DisplayMode.TaskbarDocked;
        _modeFloatingMenuItem.Checked = _config.Mode == DisplayMode.FloatingPill;
        _clickThroughMenuItem.Checked = _config.ClickThrough;
        _clickThroughMenuItem.Enabled = _config.Mode == DisplayMode.FloatingPill;
        _pollRateMenuItem.Checked = _config.PollIntervalMs <= 500;
        _pingMenuItem.Checked = _config.EnablePing;
        _fullscreenMenuItem.Checked = _config.HideOnFullscreen;
        _startupMenuItem.Checked = StartupManager.IsEnabled();
    }

    private void SetDisplayMode(DisplayMode mode)
    {
        _config.Mode = mode;
        _config.Save();
        _overlay.SyncPosition();
        RefreshMenuChecks();
    }

    private void OnPollTick(object? sender, EventArgs e)
    {
        _config.EnsureCurrentDay();

        var snap = _engine.Sample(_config.EnablePing, _config.PingTarget);
        _config.TodayDownloadBytes += snap.DeltaDownloadBytes;
        _config.TodayUploadBytes += snap.DeltaUploadBytes;

        _overlay.UpdateSpeed(snap.DownloadBytesPerSec, snap.UploadBytesPerSec);
        _dashboard.UpdateSnapshot(snap);

        string tip = $"↓ {SpeedFormatter.FormatSpeed(snap.DownloadBytesPerSec, _config.UseBits)}  ↑ {SpeedFormatter.FormatSpeed(snap.UploadBytesPerSec, _config.UseBits)}";
        if (tip.Length > 63)
            tip = tip[..63];
        _trayIcon.Text = tip;

        // Periodically flush daily usage counters to disk (~15s)
        _ticksSinceSave++;
        if (_ticksSinceSave >= Math.Max(1, 15000 / _pollTimer.Interval))
        {
            _ticksSinceSave = 0;
            _config.Save();
        }
    }

    private void OnPositionTick(object? sender, EventArgs e)
    {
        if (_config.HideOnFullscreen)
        {
            bool fullscreen = FullscreenDetector.IsFullscreenAppActive(_overlay.Handle, _dashboard.Handle);
            if (fullscreen && !_isHiddenForFullscreen)
            {
                _isHiddenForFullscreen = true;
                _dashboard.Hide();
                _overlay.Hide();
                return;
            }
            if (!fullscreen && _isHiddenForFullscreen)
            {
                _isHiddenForFullscreen = false;
                _overlay.Show();
            }
        }

        if (!_isHiddenForFullscreen && _overlay.Visible)
        {
            _overlay.SyncPosition();
        }
    }

    private void OnOverlayClicked(object? sender, EventArgs e)
    {
        ToggleDashboardClick();
    }

    private void ToggleDashboardClick()
    {
        if (_dashboard.Visible && _pinnedByClick)
        {
            _pinnedByClick = false;
            _dashboard.Hide();
            return;
        }

        _pinnedByClick = true;
        _dashboard.ShowNear(_overlay.Bounds);
    }

    private void OnOverlayHoverEnter(object? sender, EventArgs e)
    {
        _hoverCloseTimer.Stop();
        if (!_dashboard.Visible)
        {
            _dashboard.ShowNear(_overlay.Bounds);
        }
    }

    private void OnOverlayHoverLeave(object? sender, EventArgs e)
    {
        if (!_pinnedByClick)
            _hoverCloseTimer.Start();
    }

    private void OnHoverCloseTick(object? sender, EventArgs e)
    {
        if (_pinnedByClick)
        {
            _hoverCloseTimer.Stop();
            return;
        }

        bool overOverlay = _overlay.Visible && _overlay.Bounds.Contains(Cursor.Position);
        bool overDashboard = _dashboard.IsPointerInside;
        if (!overOverlay && !overDashboard)
        {
            _hoverCloseTimer.Stop();
            _dashboard.Hide();
        }
    }

    private void OnFloatingPositionCommitted(object? sender, Point location)
    {
        _config.FloatingX = location.X;
        _config.FloatingY = location.Y;
        _config.Save();
    }

    private void ExitApplication()
    {
        _pollTimer.Stop();
        _positionTimer.Stop();
        _hoverCloseTimer.Stop();
        _config.Save();

        _trayIcon.Visible = false;
        _dashboard.Close();
        _overlay.Close();

        _trayIcon.Dispose();
        _dashboard.Dispose();
        _overlay.Dispose();
        _icon.Dispose();
        _pollTimer.Dispose();
        _positionTimer.Dispose();
        _hoverCloseTimer.Dispose();

        ExitThread();
    }
}
