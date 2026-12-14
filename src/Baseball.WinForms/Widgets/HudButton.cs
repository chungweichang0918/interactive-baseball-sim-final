
using System.Drawing.Drawing2D;
using Baseball.WinForms.Game;

namespace Baseball.WinForms.Widgets;

// 保留鍵盤焦點給比賽畫面，避免 Space、Enter 觸發按鈕。
public sealed class HudButton : Button
{
    public HudButton()
    {
        SetStyle(ControlStyles.Selectable, false);
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        ForeColor = Color.White;
        TabStop = false;
    }

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Color FillColor { get; set; } = Theme.Slate;

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (Width < 4 || Height < 4) return;
        using var path = GameView.Rounded(ClientRectangle, Math.Min(8, Height * 0.25f));
        var previous = Region;
        Region = new Region(path);
        previous?.Dispose();
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (Width < 4 || Height < 4) return;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        bool hover = Enabled && ClientRectangle.Contains(PointToClient(MousePosition));
        var fill = hover ? ControlPaint.Light(FillColor, 0.22f) : FillColor;
        if (!Enabled) fill = Theme.Canvas;
        using var back = new SolidBrush(fill);
        g.FillRectangle(back, ClientRectangle);
        using var path = GameView.Rounded(new RectangleF(1, 1, Width - 2, Height - 2), Math.Min(7, (Height - 2) * 0.25f));
        using var edge = new Pen(hover ? Theme.PaleGold : Color.FromArgb(125, 135, 161, 185));
        g.DrawPath(edge, path);
        TextRenderer.DrawText(g, Text, Font, ClientRectangle, Enabled ? ForeColor : Color.FromArgb(141, 161, 183),
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
    }
}
