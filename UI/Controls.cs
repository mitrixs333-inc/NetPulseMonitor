using System.Drawing.Drawing2D;

namespace NetPulseMonitor.UI;

internal sealed class Segment : RadioButton
{
    private readonly ThemePalette _p;

    public Segment(ThemePalette p)
    {
        _p = p;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(_p.CardBack);
        var r = new Rectangle(2, 2, Width - 4, Height - 4);
        if (Checked)
        {
            using var path = TrayIconGenerator.CreateRoundRect(r, 6);
            using var fill = new SolidBrush(Color.FromArgb(109, 40, 217));
            g.FillPath(fill, path);
        }
        TextRenderer.DrawText(g, Text, Font, r, Checked ? Color.White : _p.TextPrimary, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g, r);
    }
}

internal sealed class Switch : CheckBox
{
    private readonly ThemePalette _p;

    public Switch(ThemePalette p)
    {
        _p = p;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        TextRenderer.DrawText(g, Text, Font, new Rectangle(0, 0, Width - 50, Height), _p.TextPrimary, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
        float s = Height / 28f;
        var track = new Rectangle(Width - (int)(42 * s), (int)(4 * s), (int)(40 * s), (int)(20 * s));
        using var path = TrayIconGenerator.CreateRoundRect(track, track.Height / 2);
        using var fill = new SolidBrush(Checked ? Color.FromArgb(109, 40, 217) : Color.FromArgb(105, 112, 126));
        g.FillPath(fill, path);
        g.FillEllipse(Brushes.White, Checked ? track.Right - track.Height + 3 : track.X + 3, track.Y + 3, track.Height - 6, track.Height - 6);
        if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g, ClientRectangle);
    }
}

internal sealed class ActionButton : Button
{
    private readonly Color _fill, _back;
    private bool _hover;

    public ActionButton(Color fill, Color fore, Color back)
    {
        _fill = fill;
        _back = back;
        ForeColor = fore;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(_back);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var path = TrayIconGenerator.CreateRoundRect(new Rectangle(0, 0, Width - 1, Height - 1), 8);
        using var brush = new SolidBrush(_hover ? ControlPaint.Light(_fill, 0.15f) : _fill);
        g.FillPath(brush, path);
        TextRenderer.DrawText(g, Text, Font, ClientRectangle, ForeColor, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(ClientRectangle, -3, -3));
    }
}

internal sealed class Slider : Control
{
    private readonly ThemePalette _p;
    private readonly double _min, _max, _step;
    private readonly Func<double, string> _format;
    private double _value;

    public double Value => _value;

    public Slider(ThemePalette p, double value, double min, double max, double step, Func<double, string> format)
    {
        _p = p; _min = min; _max = max; _step = step; _format = format;
        _value = Util.Clamp(value, min, max);
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor | ControlStyles.Selectable, true);
        BackColor = Color.Transparent;
        TabStop = true;
    }

    private int Track => Width * 70 / 100;

    private void Set(double v)
    {
        _value = Util.Clamp(Math.Round(v / _step) * _step, _min, _max);
        Invalidate();
    }

    private void FromMouse(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left) Set(_min + (e.X - 8.0) / (Track - 16) * (_max - _min));
    }

    protected override void OnMouseDown(MouseEventArgs e) { Focus(); FromMouse(e); }
    protected override void OnMouseMove(MouseEventArgs e) => FromMouse(e);
    protected override bool IsInputKey(Keys k) => k == Keys.Left || k == Keys.Right || base.IsInputKey(k);
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Left) Set(_value - _step);
        if (e.KeyCode == Keys.Right) Set(_value + _step);
    }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float x = 8 + (float)((_value - _min) / (_max - _min)) * (Track - 16), y = Height / 2f;
        using var rest = new Pen(_p.OverlayBorder, 4f);
        using var done = new Pen(Color.FromArgb(124, 58, 237), 4f);
        g.DrawLine(rest, 8, y, Track - 8, y);
        g.DrawLine(done, 8, y, x, y);
        g.FillEllipse(Brushes.White, x - 7, y - 7, 14, 14);
        if (Focused) g.DrawEllipse(done, x - 8, y - 8, 16, 16);
        TextRenderer.DrawText(g, _format(_value), Font, new Rectangle(Track, 0, Width - Track, Height), _p.TextPrimary, TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
    }
}
