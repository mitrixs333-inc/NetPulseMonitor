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
        _y = 60;
        _config = config;
        _p = ThemePalette.Resolve(config);

        SuspendLayout();
        AutoScaleDimensions = new SizeF(96f, 96f);
        AutoScaleMode = AutoScaleMode.Dpi;
        Text = "NetPulse Settings";
        Font = new Font("Segoe UI", 9f);
        BackColor = _p.FormBackSolid;
        ForeColor = _p.TextPrimary;
        FormBorderStyle = FormBorderStyle.None;
        DoubleBuffered = true;
        Icon = TrayIconGenerator.CreateIcon(new Size(32, 32));
        StartPosition = FormStartPosition.CenterScreen;

        Header("Appearance");
        var theme = Segments("Theme", (int)config.Theme, "Liquid Glass", "Light", "Black");
        var autoTheme = Toggle("Use Light when Windows is light", config.AutoSyncSystemTheme);
        bool wasBits = config.Unit is SpeedUnit.AutoBits or SpeedUnit.Kbps or SpeedUnit.Mbps;
        var unit = Segments("Speed unit", wasBits ? 1 : 0, "MB/s", "Mbps");
        var mode = Segments("Position", (int)config.Mode, "Taskbar", "Floating");
        var opacity = Slide("Overlay opacity", config.OverlayOpacityPercent, 40, 100, 5, v => $"{v:0}%");
        var size = Slide("Text size", config.FontSizePt, 8, 12, 0.5, v => $"{v:0.#} pt");
        int bottom = _y;

        _x = 400;
        _y = 60;
        Header("Network");
        int[] rates = { 500, 1000, 2000 };
        var rate = Segments("Refresh every", Math.Max(0, Array.IndexOf(rates, config.PollIntervalMs)), "0.5 s", "1 s", "2 s");
        var cap = Slide("Daily limit", config.DailyCapGb, 0, 50, 1, v => v == 0 ? "Off" : $"{v:0} GB");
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

        _y += 12;
        var cancel = MakeButton("Cancel", 404, 90, false);
        var apply = MakeButton("Apply", 504, 90, false);
        var save = MakeButton("Save changes", 604, 136, true);
        var close = MakeButton("\u2715", 716, 30, false);
        close.Location = new Point(716, 14);
        Controls.Add(new Label { Text = "NetPulse Settings", AutoSize = true, BackColor = Color.Transparent, Location = new Point(18, 18), Font = new Font("Segoe UI Semibold", 12f) });

        // Settings only, so reverting never touches the usage counters
        var original = (config.Theme, config.AutoSyncSystemTheme, config.Unit, config.Mode, config.OverlayOpacityPercent, config.FontSizePt, config.PollIntervalMs, config.DailyCapGb, config.PingTarget, config.EnablePing, config.HideOnFullscreen, config.ClickThrough);
        string State() => string.Join("|", theme(), autoTheme.Checked, unit(), mode(), opacity.Value, size.Value, rate(), cap.Value, target.Text, ping.Checked, full.Checked, click.Checked, startup.Checked);
        string saved = State();
        bool applied = false, done = false;

        void Apply()
        {
            config.Theme = (AppTheme)theme();
            config.AutoSyncSystemTheme = autoTheme.Checked;
            config.Unit = (unit() == 1) == wasBits ? original.Unit : unit() == 1 ? SpeedUnit.AutoBits : SpeedUnit.AutoBytes;
            config.Mode = (DisplayMode)mode();
            config.OverlayOpacityPercent = (int)opacity.Value;
            config.FontSizePt = (float)size.Value;
            config.PollIntervalMs = rates[rate()];
            if (config.DailyCapGb != cap.Value) config.DailyCapAlertedToday = config.DailyCapWarnedToday = false;
            config.DailyCapGb = cap.Value;
            config.PingTarget = string.IsNullOrWhiteSpace(target.Text) ? "1.1.1.1" : target.Text.Trim();
            config.EnablePing = ping.Checked;
            config.HideOnFullscreen = full.Checked;
            config.ClickThrough = click.Checked;
            applied = true;
            onApplied();
        }

        void Commit()
        {
            Apply();
            StartupManager.SetEnabled(startup.Checked);
            config.Save();
            done = true;
        }

        void Revert()
        {
            (config.Theme, config.AutoSyncSystemTheme, config.Unit, config.Mode, config.OverlayOpacityPercent, config.FontSizePt, config.PollIntervalMs, config.DailyCapGb, config.PingTarget, config.EnablePing, config.HideOnFullscreen, config.ClickThrough) = original;
            onApplied();
        }

        apply.Click += (_, _) => Apply();
        save.Click += (_, _) => { Commit(); Close(); };
        cancel.Click += (_, _) => Close();
        close.Click += (_, _) => Close();
        FormClosing += (_, e) =>
        {
            if (done) return;
            if (State() != saved && e.CloseReason == CloseReason.UserClosing)
            {
                var answer = MessageBox.Show(this, "Save your changes?", "NetPulse Settings", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
                if (answer == DialogResult.Cancel) { e.Cancel = true; return; }
                if (answer == DialogResult.Yes) { Commit(); return; }
            }
            if (applied) Revert();
        };
        AcceptButton = save;
        CancelButton = cancel;
        ClientSize = new Size(760, _y + 50);
        ResumeLayout(false);
        PerformLayout();
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        base.OnPaintBackground(e);
        using var sheen = new System.Drawing.Drawing2D.LinearGradientBrush(new Rectangle(0, 0, Width, 121), Color.FromArgb(_p.IsLight ? 0 : 34, 167, 139, 250), Color.FromArgb(0, 167, 139, 250), 90f);
        e.Graphics.FillRectangle(sheen, 0, 0, Width, 120);
        using var rim = new Pen(_p.OverlayBorder);
        e.Graphics.DrawRectangle(rim, 0, 0, Width - 1, Height - 1);
    }

    // Borderless window: drag it from any empty area
    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);
        if (m.Msg == 0x84 && (int)m.Result == 1) m.Result = (IntPtr)2;
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        int dark = _p.IsLight ? 0 : 1;
        NativeMethods.DwmSetWindowAttribute(Handle, NativeMethods.DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark, sizeof(int));
    }

    private void Header(string text)
    {
        Controls.Add(new Label { Text = text, AutoSize = true, BackColor = Color.Transparent, Location = new Point(_x - 2, _y), Font = new Font("Segoe UI Semibold", 11f), ForeColor = _p.DownloadAccent });
        _y += 34;
    }

    private void Label(string text) =>
        Controls.Add(new Label { Text = text, BackColor = Color.Transparent, Bounds = new Rectangle(_x, _y + 5, 128, 20) });

    private Slider Slide(string label, double value, double min, double max, double step, Func<double, string> format)
    {
        Label(label);
        var c = new Slider(_p, value, min, max, step, format) { Bounds = new Rectangle(_x + 130, _y, 210, 30), AccessibleName = label };
        Controls.Add(c);
        _y += 40;
        return c;
    }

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

    private Button MakeButton(string text, int x, int width, bool primary)
    {
        var b = new ActionButton(primary ? Color.FromArgb(109, 40, 217) : _p.CardBack, primary ? Color.White : _p.TextPrimary, _p.FormBackSolid) { Text = text, Bounds = new Rectangle(x, _y, width, 34) };
        Controls.Add(b);
        return b;
    }
}
