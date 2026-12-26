using NetPulseMonitor.Config;
using NetPulseMonitor.Core;

namespace NetPulseMonitor.UI;

public sealed class SettingsForm : Form
{
    private readonly AppConfig _config;
    private readonly ThemePalette _p;
    private int _y = 16;

    public SettingsForm(AppConfig config, Action onApplied)
    {
        _config = config;
        _p = ThemePalette.Resolve(config);

        SuspendLayout();
        AutoScaleDimensions = new SizeF(96f, 96f);
        AutoScaleMode = AutoScaleMode.Dpi;
        Text = "NetPulse Settings";
        Font = new Font("Segoe UI", 9f);
        BackColor = _p.FormBackSolid;
        ForeColor = _p.TextPrimary;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;

        Header("Appearance");
        var theme = Segments("Theme", (int)config.Theme, "Graphite", "Light", "Black");
        var autoTheme = Toggle("Use Light when Windows is light", config.AutoSyncSystemTheme);
        bool wasBits = config.Unit is SpeedUnit.AutoBits or SpeedUnit.Kbps or SpeedUnit.Mbps;
        var unit = Segments("Speed unit", wasBits ? 1 : 0, "MB/s", "Mbps");
        var mode = Segments("Position", (int)config.Mode, "Taskbar", "Floating");
        var opacity = Number("Overlay opacity (%)", config.OverlayOpacityPercent, 45, 100, 0, 5);
        var size = Number("Text size (pt)", (decimal)config.FontSizePt, 8, 12, 1, 0.5m);

        Header("Network");
        int[] rates = { 500, 1000, 2000 };
        var rate = Segments("Refresh every", Math.Max(0, Array.IndexOf(rates, config.PollIntervalMs)), "0.5 s", "1 s", "2 s");
        var cap = Number("Daily limit in GB (0 = off)", (decimal)config.DailyCapGb, 0, 999, 1, 0.5m);
        Label("Ping address");
        var target = new TextBox { Text = config.PingTarget, Bounds = new Rectangle(200, _y, 196, 24), BackColor = _p.CardBack, ForeColor = _p.TextPrimary, BorderStyle = BorderStyle.FixedSingle };
        Controls.Add(target);
        _y += 34;

        Header("Behavior");
        var ping = Toggle("Show live ping", config.EnablePing);
        var full = Toggle("Hide during fullscreen apps", config.HideOnFullscreen);
        var click = Toggle("Click-through (floating only)", config.ClickThrough);
        var startup = Toggle("Start with Windows", StartupManager.IsEnabled());

        _y += 8;
        var cancel = MakeButton("Cancel", 200, _p.CardBack, _p.TextPrimary);
        var save = MakeButton("Save changes", 302, _p.DownloadAccent, _p.IsLight ? Color.White : Color.Black);
        cancel.Click += (_, _) => Close();
        save.Click += (_, _) =>
        {
            config.Theme = (AppTheme)theme();
            config.AutoSyncSystemTheme = autoTheme.Checked;
            if ((unit() == 1) != wasBits) config.Unit = unit() == 1 ? SpeedUnit.AutoBits : SpeedUnit.AutoBytes;
            config.Mode = (DisplayMode)mode();
            config.OverlayOpacityPercent = (int)opacity.Value;
            config.FontSizePt = (float)size.Value;
            config.PollIntervalMs = rates[rate()];
            config.DailyCapGb = (double)cap.Value;
            config.PingTarget = string.IsNullOrWhiteSpace(target.Text) ? "1.1.1.1" : target.Text.Trim();
            config.EnablePing = ping.Checked;
            config.HideOnFullscreen = full.Checked;
            config.ClickThrough = click.Checked;
            StartupManager.SetEnabled(startup.Checked);
            config.Save();
            onApplied();
            Close();
        };
        AcceptButton = save;
        CancelButton = cancel;
        ClientSize = new Size(416, _y + 48);
        ResumeLayout(false);
        PerformLayout();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        int dark = _p.IsLight ? 0 : 1;
        NativeMethods.DwmSetWindowAttribute(Handle, NativeMethods.DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark, sizeof(int));
    }

    private void Header(string text)
    {
        Controls.Add(new Label { Text = text, AutoSize = true, Location = new Point(18, _y), Font = new Font("Segoe UI Semibold", 11f), ForeColor = _p.DownloadAccent });
        _y += 30;
    }

    private void Label(string text) =>
        Controls.Add(new Label { Text = text, Bounds = new Rectangle(20, _y + 4, 178, 20) });

    // Native radio buttons drawn as one segmented row, so keyboard and screen readers work
    private Func<int> Segments(string label, int selected, params string[] options)
    {
        Label(label);
        var row = new Panel { Bounds = new Rectangle(200, _y, 196, 28) };
        int w = 196 / options.Length;
        var buttons = new RadioButton[options.Length];
        for (int i = 0; i < options.Length; i++)
        {
            var b = new RadioButton { Text = options[i], Appearance = Appearance.Button, FlatStyle = FlatStyle.Flat, TextAlign = ContentAlignment.MiddleCenter, Bounds = new Rectangle(i * w, 0, w, 28) };
            b.FlatAppearance.BorderColor = _p.OverlayBorder;
            b.CheckedChanged += (_, _) => Paint(b);
            b.Checked = i == selected;
            Paint(b);
            buttons[i] = b;
            row.Controls.Add(b);
        }
        Controls.Add(row);
        _y += 34;
        return () => Math.Max(0, Array.FindIndex(buttons, b => b.Checked));

        void Paint(RadioButton b)
        {
            b.BackColor = b.FlatAppearance.CheckedBackColor = b.Checked ? _p.DownloadAccent : _p.CardBack;
            b.ForeColor = b.Checked ? (_p.IsLight ? Color.White : Color.Black) : _p.TextPrimary;
        }
    }

    private CheckBox Toggle(string label, bool value)
    {
        var c = new CheckBox { Text = label, Checked = value, Bounds = new Rectangle(20, _y, 376, 24), CheckAlign = ContentAlignment.MiddleRight };
        Controls.Add(c);
        _y += 28;
        return c;
    }

    private NumericUpDown Number(string label, decimal value, decimal min, decimal max, int decimals, decimal step)
    {
        Label(label);
        var n = new NumericUpDown { Minimum = min, Maximum = max, DecimalPlaces = decimals, Increment = step, Value = Util.Clamp(value, min, max), Bounds = new Rectangle(200, _y, 90, 24), BackColor = _p.CardBack, ForeColor = _p.TextPrimary, BorderStyle = BorderStyle.FixedSingle };
        Controls.Add(n);
        _y += 34;
        return n;
    }

    private Button MakeButton(string text, int x, Color back, Color fore)
    {
        var b = new Button { Text = text, Bounds = new Rectangle(x, _y, 94, 32), FlatStyle = FlatStyle.Flat, BackColor = back, ForeColor = fore };
        b.FlatAppearance.BorderColor = _p.OverlayBorder;
        Controls.Add(b);
        return b;
    }
}
