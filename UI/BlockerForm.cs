using NetPulseMonitor.Config;
using NetPulseMonitor.Core;

namespace NetPulseMonitor.UI;

public sealed class BlockerForm : Form
{
    private readonly AppConfig _config;
    private readonly Action<int> _startFocusTimerMinutes;

    private ListBox _domainsList = null!;
    private TextBox _domainInput = null!;
    private ListView _appsList = null!;
    private Label _statusLabel = null!;

    public BlockerForm(AppConfig config, Action<int> startFocusTimerMinutes)
    {
        _config = config;
        _startFocusTimerMinutes = startFocusTimerMinutes;

        Text = "NetPulse Monitor — Website & App Blocker";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        Size = new Size(560, 520);
        BackColor = Color.FromArgb(255, 17, 23, 36);
        ForeColor = Color.FromArgb(255, 241, 245, 249);
        Font = new Font("Segoe UI", 9f, FontStyle.Regular);

        BuildLayout();
        LoadDomains();
        RefreshApps();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        try
        {
            int dark = 1;
            NativeMethods.DwmSetWindowAttribute(Handle, NativeMethods.DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark, sizeof(int));
        }
        catch { }
    }

    private void BuildLayout()
    {
        bool isAdmin = BlockerService.IsRunningAsAdmin();

        // Top Admin Banner
        var banner = new Panel
        {
            Location = new Point(16, 12),
            Size = new Size(512, 34),
            BackColor = isAdmin ? Color.FromArgb(255, 20, 54, 42) : Color.FromArgb(255, 62, 42, 20)
        };
        var bannerLbl = new Label
        {
            Text = isAdmin
                ? "Running as Administrator — Website & Firewall blocking enabled."
                : "Standard mode: View-only for apps. Restart as Admin to apply blocks.",
            Location = new Point(10, 8),
            Size = new Size(370, 20),
            ForeColor = isAdmin ? Color.FromArgb(255, 52, 211, 153) : Color.FromArgb(255, 251, 191, 36)
        };
        banner.Controls.Add(bannerLbl);

        if (!isAdmin)
        {
            var adminBtn = MakeButton("Restart as Admin", 386, 4, 118, 26, Color.FromArgb(255, 180, 83, 9));
            adminBtn.Click += (_, _) => BlockerService.RestartAsAdmin();
            banner.Controls.Add(adminBtn);
        }
        Controls.Add(banner);

        var tabs = new TabControl
        {
            Location = new Point(16, 54),
            Size = new Size(512, 385)
        };

        // Tab 1: Website Blocker (hosts file)
        var webTab = new TabPage("Website Blocker (hosts)")
        {
            BackColor = Color.FromArgb(255, 21, 28, 43),
            ForeColor = ForeColor
        };

        _domainInput = new TextBox
        {
            Location = new Point(14, 16),
            Size = new Size(320, 26),
            PlaceholderText = "e.g. youtube.com",
            BackColor = Color.FromArgb(255, 13, 17, 27),
            ForeColor = ForeColor,
            BorderStyle = BorderStyle.FixedSingle
        };
        var addBtn = MakeButton("Add Domain", 344, 14, 140, 28, Color.FromArgb(255, 14, 116, 144));
        addBtn.Click += (_, _) => AddDomain(_domainInput.Text);

        // Quick preset buttons
        string[] presets = new[] { "youtube.com", "facebook.com", "instagram.com", "tiktok.com", "x.com", "reddit.com" };
        int px = 14;
        foreach (string site in presets)
        {
            var pb = MakeButton("+ " + site.Split('.')[0], px, 50, 74, 24, Color.FromArgb(255, 39, 48, 66));
            pb.Font = new Font("Segoe UI", 7.8f);
            pb.Click += (_, _) => AddDomain(site);
            webTab.Controls.Add(pb);
            px += 78;
        }

        _domainsList = new ListBox
        {
            Location = new Point(14, 84),
            Size = new Size(470, 190),
            BackColor = Color.FromArgb(255, 13, 17, 27),
            ForeColor = ForeColor,
            BorderStyle = BorderStyle.FixedSingle
        };

        var removeBtn = MakeButton("Remove Selected", 14, 284, 130, 30, Color.FromArgb(255, 68, 40, 48));
        removeBtn.Click += (_, _) =>
        {
            if (_domainsList.SelectedItem is string s)
            {
                _config.BlockedDomains.RemoveAll(d => string.Equals(d, s, StringComparison.OrdinalIgnoreCase));
                _config.Save();
                LoadDomains();
            }
        };

        var applyBtn = MakeButton("Apply to Hosts File", 154, 284, 145, 30, Color.FromArgb(255, 5, 150, 105));
        applyBtn.Click += (_, _) =>
        {
            var (_, msg) = BlockerService.ApplyWebsiteBlocks(_config.BlockedDomains);
            SetStatus(msg);
        };

        var clearBtn = MakeButton("Unblock All", 309, 284, 92, 30, Color.FromArgb(255, 39, 48, 66));
        clearBtn.Click += (_, _) =>
        {
            _config.BlockedDomains.Clear();
            _config.Save();
            LoadDomains();
            var (_, msg) = BlockerService.ApplyWebsiteBlocks(_config.BlockedDomains);
            SetStatus(msg);
        };

        var focus25Btn = MakeButton("Focus 25m", 410, 284, 74, 30, Color.FromArgb(255, 124, 58, 237));
        focus25Btn.Click += (_, _) =>
        {
            var (ok, msg) = BlockerService.ApplyWebsiteBlocks(_config.BlockedDomains);
            if (ok)
            {
                _startFocusTimerMinutes(25);
                SetStatus("Focus mode active: blocks will auto-clear in 25 min.");
            }
            else
            {
                SetStatus(msg);
            }
        };

        var webTip = new Label
        {
            Text = "Tip: Adding domains updates your local list. Click 'Apply to Hosts File' to block them immediately.",
            Location = new Point(14, 326),
            Size = new Size(470, 22),
            ForeColor = Color.FromArgb(255, 148, 163, 184),
            Font = new Font("Segoe UI", 8f)
        };

        webTab.Controls.AddRange(new Control[] { _domainInput, addBtn, _domainsList, removeBtn, applyBtn, clearBtn, focus25Btn, webTip });

        // Tab 2: Active Apps & Firewall Blocker
        var appTab = new TabPage("Active Apps & Firewall")
        {
            BackColor = Color.FromArgb(255, 21, 28, 43),
            ForeColor = ForeColor
        };

        _appsList = new ListView
        {
            Location = new Point(14, 14),
            Size = new Size(470, 280),
            View = View.Details,
            FullRowSelect = true,
            GridLines = true,
            BackColor = Color.FromArgb(255, 13, 17, 27),
            ForeColor = ForeColor
        };
        _appsList.Columns.Add("Process", 140);
        _appsList.Columns.Add("PID", 60);
        _appsList.Columns.Add("Conn", 55);
        _appsList.Columns.Add("Status", 90);
        _appsList.Columns.Add("Path", 120);

        var refreshBtn = MakeButton("Refresh List", 14, 306, 110, 30, Color.FromArgb(255, 39, 48, 66));
        refreshBtn.Click += (_, _) => RefreshApps();

        var blockAppBtn = MakeButton("Block Selected App", 134, 306, 145, 30, Color.FromArgb(255, 190, 18, 60));
        blockAppBtn.Click += (_, _) => ToggleSelectedAppBlock(block: true);

        var unblockAppBtn = MakeButton("Unblock Selected", 289, 306, 135, 30, Color.FromArgb(255, 5, 150, 105));
        unblockAppBtn.Click += (_, _) => ToggleSelectedAppBlock(block: false);

        appTab.Controls.AddRange(new Control[] { _appsList, refreshBtn, blockAppBtn, unblockAppBtn });

        tabs.TabPages.Add(webTab);
        tabs.TabPages.Add(appTab);
        Controls.Add(tabs);

        _statusLabel = new Label
        {
            Text = "Ready.",
            Location = new Point(18, 448),
            Size = new Size(510, 24),
            ForeColor = Color.FromArgb(255, 148, 163, 184)
        };
        Controls.Add(_statusLabel);
    }

    private void AddDomain(string raw)
    {
        string d = BlockerService.NormalizeDomain(raw);
        if (string.IsNullOrWhiteSpace(d) || !d.Contains('.'))
        {
            SetStatus("Enter a valid domain name (e.g. youtube.com).");
            return;
        }

        if (!_config.BlockedDomains.Contains(d, StringComparer.OrdinalIgnoreCase))
        {
            _config.BlockedDomains.Add(d);
            _config.Save();
            LoadDomains();
            SetStatus($"Added {d}. Click 'Apply to Hosts File' to activate.");
        }
        _domainInput.Clear();
    }

    private void LoadDomains()
    {
        _domainsList.Items.Clear();
        foreach (string d in _config.BlockedDomains.OrderBy(x => x))
            _domainsList.Items.Add(d);
    }

    private void RefreshApps()
    {
        _appsList.Items.Clear();
        var blockedSet = new HashSet<string>(_config.BlockedAppPaths, StringComparer.OrdinalIgnoreCase);
        var apps = BlockerService.GetActiveNetworkApps(blockedSet);

        foreach (var app in apps)
        {
            string status = app.IsProtected ? "Protected" : (app.IsBlocked ? "Blocked" : "Active");
            var item = new ListViewItem(new[]
            {
                app.Name,
                app.ProcessId.ToString(),
                app.ActiveConnections.ToString(),
                status,
                string.IsNullOrEmpty(app.ExecutablePath) ? "—" : app.ExecutablePath
            })
            {
                Tag = app
            };

            if (app.IsBlocked)
                item.ForeColor = Color.FromArgb(255, 248, 113, 113);
            else if (app.IsProtected)
                item.ForeColor = Color.FromArgb(255, 148, 163, 184);

            _appsList.Items.Add(item);
        }

        SetStatus($"Found {apps.Count} active process(es) with open TCP connections.");
    }

    private void ToggleSelectedAppBlock(bool block)
    {
        if (_appsList.SelectedItems.Count == 0 || _appsList.SelectedItems[0].Tag is not ActiveAppInfo app)
        {
            SetStatus("Select an application from the list first.");
            return;
        }

        if (app.IsProtected)
        {
            SetStatus("Protected Windows/security process cannot be blocked.");
            return;
        }

        var (ok, msg) = BlockerService.SetAppBlocked(app.ExecutablePath, block, out _);
        SetStatus(msg);
        if (ok)
        {
            if (block && !_config.BlockedAppPaths.Contains(app.ExecutablePath, StringComparer.OrdinalIgnoreCase))
                _config.BlockedAppPaths.Add(app.ExecutablePath);
            else if (!block)
                _config.BlockedAppPaths.RemoveAll(p => string.Equals(p, app.ExecutablePath, StringComparison.OrdinalIgnoreCase));

            _config.Save();
            RefreshApps();
        }
    }

    private void SetStatus(string text) => _statusLabel.Text = text;

    private static Button MakeButton(string text, int x, int y, int w, int h, Color bg)
    {
        var btn = new Button
        {
            Text = text,
            Location = new Point(x, y),
            Size = new Size(w, h),
            FlatStyle = FlatStyle.Flat,
            BackColor = bg,
            ForeColor = Color.White
        };
        btn.FlatAppearance.BorderSize = 0;
        return btn;
    }
}
