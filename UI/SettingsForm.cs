using NetPulseMonitor.Config;
using NetPulseMonitor.Core;

namespace NetPulseMonitor.UI;

public sealed class SettingsForm : Form
{
    private readonly AppConfig _config;
    private readonly ThemePalette _p;
    private int _y = 16;
    private int _x = 20;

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
        var theme = Segments("Theme", (int)config.Theme, "Liquid Glass", "Light", "Black");
        var autoTheme = Toggle("Use Light when Windows is light", config.AutoSyncSystemTheme);
        bool wasBits = config.Unit is SpeedUnit.AutoBits or SpeedUnit.Kbps or SpeedUnit.Mbps;
        var unit = Segments("Speed unit", wasBits ? 1 : 0, "MB/s", "Mbps");
        var mode = Segments("Position", (int)config.Mode, "Taskbar", "Floating");
        int[] alphas = { 60, 80, 100 };
        var opacity = Segments("Overlay opacity", Array.IndexOf(alphas, config.OverlayOpacityPercent), "60%", "80%", "100%");
        float[] sizes = { 9f, 10f, 11.5f };
        var size = Segments("Text size", Array.IndexOf(sizes, config.FontSizePt), "Small", "Medium", "Large");
        int bottom = _y;

        _x = 400;
        _y = 16;
        Header("Network");
        int[] rates = { 500, 1000, 2000 };
        var rate = Segments("Refresh every", Math.Max(0, Array.IndexOf(rates, config.PollIntervalMs)), "0.5 s", "1 s", "2 s");
        double[] caps = { 0, 1, 5, 10 };
        var cap = Segments("Daily limit", Array.IndexOf(caps, config.DailyCapGb), "Off", "1 GB", "5 GB", "10 GB");
        Label("Ping address");
        var target = new TextBox { Text = config.PingTarget, Bounds = new Rectangle(_x + 130, _y + 2, 210, 24), BackColor = _p.CardBack, ForeColor = _p.TextPrimary, BorderStyle = BorderStyle.FixedSingle };
        Controls.Add(target);
        _y += 36;

        Header("Behavior");
        var ping = Toggle("Show live ping", config.EnablePing);
        var full = Toggle("Hide during fullscreen apps", config.HideOnFullscreen);
        var click = Toggle("Click-through (floating only)", config.ClickThrough);
        var startup = Toggle("Start with Windows", StartupManager.IsEnabled());
        _y = Math.Max(_y, bottom);

        _y += 8;
        var cancel = MakeButton("Cancel", 520, false);
        var save = MakeButton("Save changes", 622, true);
        cancel.Click += (_, _) => Close();
        save.Click += (_, _) =>
        {
            config.Theme = (AppTheme)theme();
            config.AutoSyncSystemTheme = autoTheme.Checked;
            if ((unit() == 1) != wasBits) config.Unit = unit() == 1 ? SpeedUnit.AutoBits : SpeedUnit.AutoBytes;
            config.Mode = (DisplayMode)mode();
            if (opacity() >= 0) config.OverlayOpacityPercent = alphas[opacity()];
            if (size() >= 0) config.FontSizePt = sizes[size()];
            config.PollIntervalMs = rates[rate()];
            if (cap() >= 0) config.DailyCapGb = caps[cap()];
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
        ClientSize = new Size(760, _y + 50);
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
        Controls.Add(new Label { Text = text, AutoSize = true, Location = new Point(_x - 2, _y), Font = new Font("Segoe UI Semibold", 11f) });
        _y += 34;
    }

    private void Label(string text) =>
        Controls.Add(new Label { Text = text, Bounds = new Rectangle(_x, _y + 5, 128, 20), ForeColor = _p.TextMuted });

    // Radio buttons drawn as one segmented track, so keyboard and screen readers still work
    private Func<int> Segments(string label, int selected, params string[] options)
    {
        Label(label);
        var row = new Panel { Bounds = new Rectangle(_x + 130, _y, 210, 30), BackColor = _p.CardBack };
        int w = 210 / options.Length;
        var buttons = new RadioButton[options.Length];
        for (int i = 0; i < options.Length; i++)
        {
            buttons[i] = new Segment(_p) { Text = options[i], Bounds = new Rectangle(i * w, 0, w, 30), Checked = i == selected };
            row.Controls.Add(buttons[i]);
        }
        Controls.Add(row);
        _y += 40;
        return () => Array.FindIndex(buttons, b => b.Checked);
    }

    private CheckBox Toggle(string label, bool value)
    {
        var c = new Switch(_p) { Text = label, Checked = value, Bounds = new Rectangle(_x, _y, 340, 28) };
        Controls.Add(c);
        _y += 34;
        return c;
    }

    private Button MakeButton(string text, int x, bool primary)
    {
        var b = new Button { Text = text, Bounds = new Rectangle(x, _y, primary ? 118 : 94, 34), FlatStyle = FlatStyle.Flat, BackColor = primary ? Color.FromArgb(37, 102, 204) : _p.CardBack, ForeColor = primary ? Color.White : _p.TextPrimary };
        b.FlatAppearance.BorderSize = 0;
        using (var shape = TrayIconGenerator.CreateRoundRect(new Rectangle(Point.Empty, b.Size), 8))
            b.Region = new Region(shape);
        Controls.Add(b);
        return b;
    }
}
