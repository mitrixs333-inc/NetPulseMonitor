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
    private readonly System.Windows.Forms.Timer _focusTimer;

    private SettingsForm? _settingsForm;
    private BlockerForm? _blockerForm;

    private ToolStripMenuItem _modeDockedMenuItem = null!;
    private ToolStripMenuItem _modeFloatingMenuItem = null!;
    private ToolStripMenuItem _clickThroughMenuItem = null!;
    private ToolStripMenuItem _pauseMenuItem = null!;
    private ToolStripMenuItem _startupMenuItem = null!;
    private ToolStripMenuItem _fullscreenMenuItem = null!;

    private int _ticksSinceSave;
    private bool _isHiddenForFullscreen;
    private bool _pinnedByClick;
    private bool _isPaused;
    private DateTime? _focusEndsAt;

    public SystemTrayAppContext()
    {
        _config = AppConfig.Load();
        _engine = new NetworkEngine();
        _icon = TrayIconGenerator.CreateIcon();

        _overlay = new MainOverlayForm(_config);
        _dashboard = new DashboardPopupForm(_config);

        _overlay.OverlayClicked += (_, _) => ToggleDashboardClick();
        _overlay.OverlayHoverEnter += OnOverlayHoverEnter;
        _overlay.OverlayHoverLeave += OnOverlayHoverLeave;
        _overlay.FloatingPositionCommitted += OnFloatingPositionCommitted;

        _dashboard.SettingsRequested += (_, _) => OpenSettings();
        _dashboard.BlockerRequested += (_, _) => OpenBlocker();
        _dashboard.PauseToggled += (_, _) => TogglePause();

        _trayIcon = new NotifyIcon
        {
            Icon = _icon,
            Text = "NetPulse Monitor v2.0",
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

        _focusTimer = new System.Windows.Forms.Timer { Interval = 5000 };
        _focusTimer.Tick += OnFocusTimerTick;

        _overlay.Show();
        _overlay.ApplyThemeAndAppearance();
        _dashboard.ApplyTheme();

        _engine.Sample(_config.EnablePing, _config.PingTarget);

        _pollTimer.Start();
        _positionTimer.Start();
    }

    private ContextMenuStrip BuildContextMenu()
    {
        var menu = new ContextMenuStrip { ShowImageMargin = false };

        menu.Items.Add(new ToolStripMenuItem("Show Dashboard", null, (_, _) => ToggleDashboardClick()));
        menu.Items.Add(new ToolStripMenuItem("Settings...", null, (_, _) => OpenSettings()));
        menu.Items.Add(new ToolStripMenuItem("Website & App Blocker...", null, (_, _) => OpenBlocker()));
        menu.Items.Add(new ToolStripSeparator());

        // Quick Units Submenu
        var unitsMenu = new ToolStripMenuItem("Speed Unit");
        foreach (SpeedUnit u in Enum.GetValues<SpeedUnit>())
        {
            SpeedUnit captured = u;
            var item = new ToolStripMenuItem(SpeedFormatter.GetUnitDisplayName(u), null, (_, _) =>
            {
                _config.Unit = captured;
                _config.Save();
                _overlay.Invalidate();
                _dashboard.Invalidate();
                RefreshUnitChecks(unitsMenu);
            })
            {
                Tag = captured
            };
            unitsMenu.DropDownItems.Add(item);
        }
        unitsMenu.DropDownOpening += (_, _) => RefreshUnitChecks(unitsMenu);
        menu.Items.Add(unitsMenu);

        // Quick Themes Submenu
        var themesMenu = new ToolStripMenuItem("Theme");
        foreach (AppTheme t in Enum.GetValues<AppTheme>())
        {
            AppTheme captured = t;
            var item = new ToolStripMenuItem(ThemePalette.Get(t).DisplayName, null, (_, _) =>
            {
                _config.Theme = captured;
                _config.AutoSyncSystemTheme = false;
                _config.Save();
                ApplyAllSettings();
                RefreshThemeChecks(themesMenu);
            })
            {
                Tag = captured
            };
            themesMenu.DropDownItems.Add(item);
        }
        themesMenu.DropDownOpening += (_, _) => RefreshThemeChecks(themesMenu);
        menu.Items.Add(themesMenu);

        menu.Items.Add(new ToolStripSeparator());

        _modeDockedMenuItem = new ToolStripMenuItem("Taskbar Docked", null, (_, _) => SetDisplayMode(DisplayMode.TaskbarDocked));
        _modeFloatingMenuItem = new ToolStripMenuItem("Floating Pill", null, (_, _) => SetDisplayMode(DisplayMode.FloatingPill));
        _clickThroughMenuItem = new ToolStripMenuItem("Click-Through (Floating)", null, (_, _) =>
        {
            _config.ClickThrough = !_config.ClickThrough;
            _config.Save();
            _overlay.SyncPosition();
            RefreshMenuChecks();
        });
        _pauseMenuItem = new ToolStripMenuItem("Pause Monitoring", null, (_, _) => TogglePause());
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

        menu.Items.Add(_modeDockedMenuItem);
        menu.Items.Add(_modeFloatingMenuItem);
        menu.Items.Add(_clickThroughMenuItem);
        menu.Items.Add(_pauseMenuItem);
        menu.Items.Add(_fullscreenMenuItem);

        menu.Items.Add(new ToolStripSeparator());

        menu.Items.Add(new ToolStripMenuItem("Reset Position", null, (_, _) =>
        {
            _config.ClickThrough = false;
            _config.Save();
            _overlay.ResetPosition();
            RefreshMenuChecks();
        }));

        _startupMenuItem = new ToolStripMenuItem("Start with Windows", null, (_, _) =>
        {
            StartupManager.SetEnabled(!StartupManager.IsEnabled());
            RefreshMenuChecks();
        });
        menu.Items.Add(_startupMenuItem);

        menu.Items.Add(new ToolStripMenuItem("Reset Data Usage", null, (_, _) =>
        {
            _engine.ResetSessionUsage();
            _config.ResetDailyUsage();
            _config.Save();
            _dashboard.Invalidate();
        }));

        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(new ToolStripMenuItem("Exit", null, (_, _) => ExitApplication()));

        RefreshMenuChecks();
        return menu;
    }

    private void RefreshUnitChecks(ToolStripMenuItem unitsMenu)
    {
        foreach (ToolStripItem item in unitsMenu.DropDownItems)
        {
            if (item is ToolStripMenuItem mi && mi.Tag is SpeedUnit u)
                mi.Checked = _config.Unit == u;
        }
    }

    private void RefreshThemeChecks(ToolStripMenuItem themesMenu)
    {
        foreach (ToolStripItem item in themesMenu.DropDownItems)
        {
            if (item is ToolStripMenuItem mi && mi.Tag is AppTheme t)
                mi.Checked = !_config.AutoSyncSystemTheme && _config.Theme == t;
        }
    }

    private void RefreshMenuChecks()
    {
        _modeDockedMenuItem.Checked = _config.Mode == DisplayMode.TaskbarDocked;
        _modeFloatingMenuItem.Checked = _config.Mode == DisplayMode.FloatingPill;
        _clickThroughMenuItem.Checked = _config.ClickThrough;
        _clickThroughMenuItem.Enabled = _config.Mode == DisplayMode.FloatingPill;
        _pauseMenuItem.Checked = _isPaused;
        _fullscreenMenuItem.Checked = _config.HideOnFullscreen;
        _startupMenuItem.Checked = StartupManager.IsEnabled();
    }

    private void ApplyAllSettings()
    {
        _pollTimer.Interval = _config.PollIntervalMs;
        _overlay.ApplyThemeAndAppearance();
        _dashboard.ApplyTheme();
        RefreshMenuChecks();
    }

    private void OpenSettings()
    {
        _dashboard.Hide();
        _pinnedByClick = false;

        if (_settingsForm is { IsDisposed: false })
        {
            _settingsForm.BringToFront();
            _settingsForm.Activate();
            return;
        }

        _settingsForm = new SettingsForm(_config, ApplyAllSettings);
        _settingsForm.FormClosed += (_, _) => _settingsForm = null;
        _settingsForm.Show();
    }

    private void OpenBlocker()
    {
        _dashboard.Hide();
        _pinnedByClick = false;

        if (_blockerForm is { IsDisposed: false })
        {
            _blockerForm.BringToFront();
            _blockerForm.Activate();
            return;
        }

        _blockerForm = new BlockerForm(_config, StartFocusMode);
        _blockerForm.FormClosed += (_, _) => _blockerForm = null;
        _blockerForm.Show();
    }

    private void StartFocusMode(int minutes)
    {
        _focusEndsAt = DateTime.Now.AddMinutes(minutes);
        _focusTimer.Start();
        _trayIcon.ShowBalloonTip(3000, "Focus Mode Started", $"Blocked sites will auto-unlock in {minutes} minutes.", ToolTipIcon.Info);
    }

    private void OnFocusTimerTick(object? sender, EventArgs e)
    {
        if (_focusEndsAt.HasValue && DateTime.Now >= _focusEndsAt.Value)
        {
            _focusTimer.Stop();
            _focusEndsAt = null;
            BlockerService.ApplyWebsiteBlocks(Array.Empty<string>());
            _trayIcon.ShowBalloonTip(4000, "Focus Mode Complete", "Website blocks have been cleared automatically.", ToolTipIcon.Info);
        }
    }

    private void TogglePause()
    {
        _isPaused = !_isPaused;
        _overlay.UpdateSpeed(0, 0, _isPaused);
        RefreshMenuChecks();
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
        if (_isPaused)
            return;

        _config.EnsureCurrentDay();

        var snap = _engine.Sample(_config.EnablePing, _config.PingTarget);
        _config.TodayDownloadBytes += snap.DeltaDownloadBytes;
        _config.TodayUploadBytes += snap.DeltaUploadBytes;

        CheckDailyDataCap();

        _overlay.UpdateSpeed(snap.DownloadBytesPerSec, snap.UploadBytesPerSec, false);
        _dashboard.UpdateSnapshot(snap, false);

        string tip = $"↓ {SpeedFormatter.FormatSpeed(snap.DownloadBytesPerSec, _config.Unit)}  ↑ {SpeedFormatter.FormatSpeed(snap.UploadBytesPerSec, _config.Unit)}";
        if (tip.Length > 63)
            tip = tip[..63];
        _trayIcon.Text = tip;

        _ticksSinceSave++;
        if (_ticksSinceSave >= Math.Max(1, 15000 / _pollTimer.Interval))
        {
            _ticksSinceSave = 0;
            _config.Save();
        }
    }

    private void CheckDailyDataCap()
    {
        if (_config.DailyCapGb <= 0 || _config.DailyCapAlertedToday)
            return;

        ulong totalBytes = _config.TodayDownloadBytes + _config.TodayUploadBytes;
        double capBytes = _config.DailyCapGb * 1024.0 * 1024.0 * 1024.0;
        if (totalBytes >= capBytes)
        {
            _config.DailyCapAlertedToday = true;
            _config.Save();
            _trayIcon.ShowBalloonTip(
                5000,
                "NetPulse Data Cap Alert",
                $"Today's usage reached {SpeedFormatter.FormatBytes(totalBytes)} (limit: {_config.DailyCapGb:0.0} GB).",
                ToolTipIcon.Warning);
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
            _overlay.SyncPosition();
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
            _dashboard.ShowNear(_overlay.Bounds);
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
        _focusTimer.Stop();
        _config.Save();

        _settingsForm?.Close();
        _blockerForm?.Close();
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
        _focusTimer.Dispose();

        ExitThread();
    }
}
