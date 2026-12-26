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
            using var fill = new SolidBrush(Color.FromArgb(37, 102, 204));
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
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(_p.FormBackSolid);
        TextRenderer.DrawText(g, Text, Font, new Rectangle(0, 0, Width - 50, Height), _p.TextPrimary, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
        float s = Height / 28f;
        var track = new Rectangle(Width - (int)(42 * s), (int)(4 * s), (int)(40 * s), (int)(20 * s));
        using var path = TrayIconGenerator.CreateRoundRect(track, track.Height / 2);
        using var fill = new SolidBrush(Checked ? Color.FromArgb(37, 102, 204) : Color.FromArgb(105, 112, 126));
        g.FillPath(fill, path);
        g.FillEllipse(Brushes.White, Checked ? track.Right - track.Height + 3 : track.X + 3, track.Y + 3, track.Height - 6, track.Height - 6);
        if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g, ClientRectangle);
    }
}
