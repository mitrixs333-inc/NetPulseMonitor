using NetPulseMonitor.Config;
using NetPulseMonitor.Core;

namespace NetPulseMonitor.UI;

public sealed class SettingsForm : Form
{
    private readonly AppConfig _config;
    private readonly Action _onSettingsApplied;

    private ComboBox _unitCombo = null!;
    private ComboBox _themeCombo = null!;
    private ComboBox _modeCombo = null!;
    private ComboBox _pollCombo = null!;
    private TrackBar _opacityTrack = null!;
    private Label _opacityValueLabel = null!;
    private NumericUpDown _fontSizeNum = null!;
    private NumericUpDown _dailyCapNum = null!;
    private TextBox _pingTargetBox = null!;
    private CheckBox _autoThemeCheck = null!;
    private CheckBox _enablePingCheck = null!;
    private CheckBox _fullscreenCheck = null!;
    private CheckBox _clickThroughCheck = null!;
    private CheckBox _startupCheck = null!;

    public SettingsForm(AppConfig config, Action onSettingsApplied)
    {
        _config = config;
        _onSettingsApplied = onSettingsApplied;

        Text = "NetPulse Monitor — Settings";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        Size = new Size(440, 560);
        BackColor = Color.FromArgb(255, 17, 23, 36);
        ForeColor = Color.FromArgb(255, 241, 245, 249);
        Font = new Font("Segoe UI", 9f, FontStyle.Regular);

        BuildLayout();
        LoadValues();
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
        int xLabel = 22;
        int xCtrl = 165;
        int ctrlW = 235;
        int y = 20;
        int rowH = 38;

        AddHeader("Appearance & Units", ref y);

        AddLabel("Speed Unit:", xLabel, y);
        _unitCombo = MakeCombo(xCtrl, y, ctrlW);
        foreach (SpeedUnit u in Enum.GetValues<SpeedUnit>())
            _unitCombo.Items.Add(new ComboItem<SpeedUnit>(u, SpeedFormatter.GetUnitDisplayName(u)));
        Controls.Add(_unitCombo);
        y += rowH;

        AddLabel("Theme:", xLabel, y);
        _themeCombo = MakeCombo(xCtrl, y, ctrlW);
        foreach (AppTheme t in Enum.GetValues<AppTheme>())
            _themeCombo.Items.Add(new ComboItem<AppTheme>(t, ThemePalette.Get(t).DisplayName));
        Controls.Add(_themeCombo);
        y += rowH;

        _autoThemeCheck = MakeCheck("Auto-sync Light/Dark with Windows theme", xCtrl, y, ctrlW + 10);
        Controls.Add(_autoThemeCheck);
        y += 30;

        AddLabel("Display Mode:", xLabel, y);
        _modeCombo = MakeCombo(xCtrl, y, ctrlW);
        _modeCombo.Items.Add(new ComboItem<DisplayMode>(DisplayMode.TaskbarDocked, "Taskbar Docked"));
        _modeCombo.Items.Add(new ComboItem<DisplayMode>(DisplayMode.FloatingPill, "Floating Pill"));
        Controls.Add(_modeCombo);
        y += rowH;

        AddLabel("Opacity:", xLabel, y);
        _opacityTrack = new TrackBar
        {
            Location = new Point(xCtrl, y - 4),
            Size = new Size(ctrlW - 46, 30),
            Minimum = 45,
            Maximum = 100,
            TickFrequency = 10,
            BackColor = BackColor
        };
        _opacityValueLabel = new Label
        {
            Location = new Point(xCtrl + ctrlW - 42, y + 2),
            Size = new Size(44, 22),
            TextAlign = ContentAlignment.MiddleRight,
            ForeColor = Color.FromArgb(255, 56, 189, 248)
        };
        _opacityTrack.ValueChanged += (_, _) => _opacityValueLabel.Text = $"{_opacityTrack.Value}%";
        Controls.Add(_opacityTrack);
        Controls.Add(_opacityValueLabel);
        y += rowH;

        AddLabel("Font Size (pt):", xLabel, y);
        _fontSizeNum = new NumericUpDown
        {
            Location = new Point(xCtrl, y),
            Size = new Size(100, 26),
            Minimum = 8,
            Maximum = 12,
            DecimalPlaces = 1,
            Increment = 0.5M,
            BackColor = Color.FromArgb(255, 29, 38, 56),
            ForeColor = ForeColor
        };
        Controls.Add(_fontSizeNum);
        y += 42;

        AddHeader("Network, Alerts & Behavior", ref y);

        AddLabel("Refresh Rate:", xLabel, y);
        _pollCombo = MakeCombo(xCtrl, y, ctrlW);
        _pollCombo.Items.Add(new ComboItem<int>(500, "Fast (500 ms)"));
        _pollCombo.Items.Add(new ComboItem<int>(1000, "Standard (1000 ms)"));
        _pollCombo.Items.Add(new ComboItem<int>(2000, "Eco (2000 ms)"));
        Controls.Add(_pollCombo);
        y += rowH;

        AddLabel("Daily Data Cap (GB):", xLabel, y);
        _dailyCapNum = new NumericUpDown
        {
            Location = new Point(xCtrl, y),
            Size = new Size(100, 26),
            Minimum = 0,
            Maximum = 999,
            DecimalPlaces = 1,
            Increment = 0.5M,
            BackColor = Color.FromArgb(255, 29, 38, 56),
            ForeColor = ForeColor
        };
        var capHint = new Label
        {
            Text = "(0 = disabled)",
            Location = new Point(xCtrl + 110, y + 4),
            AutoSize = true,
            ForeColor = Color.FromArgb(255, 148, 163, 184)
        };
        Controls.Add(_dailyCapNum);
        Controls.Add(capHint);
        y += rowH;

        AddLabel("Ping Target IP:", xLabel, y);
        _pingTargetBox = new TextBox
        {
            Location = new Point(xCtrl, y),
            Size = new Size(ctrlW, 26),
            BackColor = Color.FromArgb(255, 29, 38, 56),
            ForeColor = ForeColor,
            BorderStyle = BorderStyle.FixedSingle
        };
        Controls.Add(_pingTargetBox);
        y += 38;

        _enablePingCheck = MakeCheck("Enable live ping latency", xLabel, y, 200);
        _fullscreenCheck = MakeCheck("Auto-hide in fullscreen", xLabel + 205, y, 200);
        Controls.Add(_enablePingCheck);
        Controls.Add(_fullscreenCheck);
        y += 28;

        _clickThroughCheck = MakeCheck("Click-through (Floating)", xLabel, y, 200);
        _startupCheck = MakeCheck("Start with Windows", xLabel + 205, y, 200);
        Controls.Add(_clickThroughCheck);
        Controls.Add(_startupCheck);

        // Save / Cancel Buttons
        var saveBtn = new Button
        {
            Text = "Save & Apply",
            Location = new Point(Width - 230, ClientSize.Height - 50),
            Size = new Size(110, 32),
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(255, 14, 116, 144),
            ForeColor = Color.White
        };
        saveBtn.FlatAppearance.BorderSize = 0;
        saveBtn.Click += OnSaveClicked;

        var cancelBtn = new Button
        {
            Text = "Cancel",
            Location = new Point(Width - 110, ClientSize.Height - 50),
            Size = new Size(80, 32),
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(255, 39, 48, 66),
            ForeColor = ForeColor
        };
        cancelBtn.FlatAppearance.BorderSize = 0;
        cancelBtn.Click += (_, _) => Close();

        Controls.Add(saveBtn);
        Controls.Add(cancelBtn);
    }

    private void LoadValues()
    {
        SelectComboValue(_unitCombo, _config.Unit);
        SelectComboValue(_themeCombo, _config.Theme);
        SelectComboValue(_modeCombo, _config.Mode);
        SelectComboValue(_pollCombo, _config.PollIntervalMs);
        _opacityTrack.Value = Math.Clamp(_config.OverlayOpacityPercent, 45, 100);
        _opacityValueLabel.Text = $"{_opacityTrack.Value}%";
        _fontSizeNum.Value = (decimal)Math.Clamp(_config.FontSizePt, 8f, 12f);
        _dailyCapNum.Value = (decimal)Math.Clamp(_config.DailyCapGb, 0.0, 999.0);
        _pingTargetBox.Text = _config.PingTarget;
        _autoThemeCheck.Checked = _config.AutoSyncSystemTheme;
        _enablePingCheck.Checked = _config.EnablePing;
        _fullscreenCheck.Checked = _config.HideOnFullscreen;
        _clickThroughCheck.Checked = _config.ClickThrough;
        _startupCheck.Checked = StartupManager.IsEnabled();
    }

    private void OnSaveClicked(object? sender, EventArgs e)
    {
        if (_unitCombo.SelectedItem is ComboItem<SpeedUnit> u)
            _config.Unit = u.Value;
        if (_themeCombo.SelectedItem is ComboItem<AppTheme> t)
            _config.Theme = t.Value;
        if (_modeCombo.SelectedItem is ComboItem<DisplayMode> m)
            _config.Mode = m.Value;
        if (_pollCombo.SelectedItem is ComboItem<int> p)
            _config.PollIntervalMs = p.Value;

        _config.OverlayOpacityPercent = _opacityTrack.Value;
        _config.FontSizePt = (float)_fontSizeNum.Value;
        _config.DailyCapGb = (double)_dailyCapNum.Value;
        _config.PingTarget = string.IsNullOrWhiteSpace(_pingTargetBox.Text) ? "1.1.1.1" : _pingTargetBox.Text.Trim();
        _config.AutoSyncSystemTheme = _autoThemeCheck.Checked;
        _config.EnablePing = _enablePingCheck.Checked;
        _config.HideOnFullscreen = _fullscreenCheck.Checked;
        _config.ClickThrough = _clickThroughCheck.Checked;

        StartupManager.SetEnabled(_startupCheck.Checked);
        _config.Save();
        _onSettingsApplied();
        Close();
    }

    private void AddHeader(string text, ref int y)
    {
        var lbl = new Label
        {
            Text = text,
            Location = new Point(22, y),
            AutoSize = true,
            Font = new Font("Segoe UI Semibold", 9.5f, FontStyle.Bold),
            ForeColor = Color.FromArgb(255, 56, 189, 248)
        };
        Controls.Add(lbl);
        y += 28;
    }

    private void AddLabel(string text, int x, int y)
    {
        Controls.Add(new Label
        {
            Text = text,
            Location = new Point(x, y + 3),
            Size = new Size(138, 22),
            ForeColor = Color.FromArgb(255, 203, 213, 225)
        });
    }

    private ComboBox MakeCombo(int x, int y, int width) => new()
    {
        Location = new Point(x, y),
        Size = new Size(width, 26),
        DropDownStyle = ComboBoxStyle.DropDownList,
        BackColor = Color.FromArgb(255, 29, 38, 56),
        ForeColor = ForeColor,
        FlatStyle = FlatStyle.Flat
    };

    private CheckBox MakeCheck(string text, int x, int y, int width) => new()
    {
        Text = text,
        Location = new Point(x, y),
        Size = new Size(width, 24),
        ForeColor = ForeColor,
        BackColor = BackColor
    };

    private static void SelectComboValue<T>(ComboBox combo, T value)
    {
        foreach (var item in combo.Items)
        {
            if (item is ComboItem<T> ci && EqualityComparer<T>.Default.Equals(ci.Value, value))
            {
                combo.SelectedItem = item;
                return;
            }
        }
        if (combo.Items.Count > 0)
            combo.SelectedIndex = 0;
    }

    private sealed record ComboItem<T>(T Value, string Label)
    {
        public override string ToString() => Label;
    }
}
