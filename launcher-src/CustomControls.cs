using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace RockBandLauncher;

internal sealed class ToggleSwitch : Control
{
    private bool _checked;
    private bool _hovered;

    public event EventHandler? CheckedChanged;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Checked
    {
        get => _checked;
        set
        {
            if (_checked == value) return;
            _checked = value;
            Invalidate();
            CheckedChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color OnColor { get; set; } = Theme.RbCrimson;

    public ToggleSwitch()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Size = new Size(44, 24);
        Cursor = Cursors.Hand;
    }

    protected override void OnClick(EventArgs e)
    {
        base.OnClick(e);
        Checked = !Checked;
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        _hovered = true;
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _hovered = false;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        var trackRect = new Rectangle(1, 2, Width - 3, Height - 5);
        int radius = trackRect.Height / 2;

        Color trackColor = _checked
            ? OnColor
            : (_hovered ? Theme.BgInputHover : Theme.BgInput);

        using var trackPath = Theme.CreateRoundedRect(trackRect, radius);
        using var trackBrush = new SolidBrush(trackColor);
        g.FillPath(trackBrush, trackPath);

        if (!_checked)
        {
            using var borderPen = new Pen(Theme.BorderControl, 1.2f);
            g.DrawPath(borderPen, trackPath);
        }

        int thumbSize = trackRect.Height - 4;
        int thumbX = _checked ? trackRect.Right - thumbSize - 2 : trackRect.X + 2;
        int thumbY = trackRect.Y + 2;

        using var thumbBrush = new SolidBrush(Color.White);
        g.FillEllipse(thumbBrush, thumbX, thumbY, thumbSize, thumbSize);
    }
}

internal sealed class RoundedButton : Button
{
    private bool _hovered;
    private bool _pressed;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int CornerRadius { get; set; } = 8;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color FillColor { get; set; } = Theme.BgInput;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color HoverColor { get; set; } = Theme.BgInputHover;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color BorderColor { get; set; } = Theme.BorderControl;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool ShowBorder { get; set; } = true;

    public RoundedButton()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        ForeColor = Theme.TextPrimary;
        Font = Theme.FontBodyBold;
        Cursor = Cursors.Hand;
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        _hovered = true;
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _hovered = false;
        _pressed = false;
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs mevent)
    {
        base.OnMouseDown(mevent);
        if (mevent.Button == MouseButtons.Left)
        {
            _pressed = true;
            Invalidate();
        }
    }

    protected override void OnMouseUp(MouseEventArgs mevent)
    {
        base.OnMouseUp(mevent);
        _pressed = false;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        using var path = Theme.CreateRoundedRect(rect, CornerRadius);

        Color bg = !Enabled
            ? Color.FromArgb(40, FillColor)
            : (_pressed ? ControlPaint.Dark(HoverColor, 0.08f) : (_hovered ? HoverColor : FillColor));

        using var bgBrush = new SolidBrush(bg);
        g.FillPath(bgBrush, path);

        if (ShowBorder)
        {
            using var pen = new Pen(Enabled ? BorderColor : Theme.BorderSubtle, 1f);
            g.DrawPath(pen, path);
        }

        Color fg = Enabled ? ForeColor : Theme.TextMuted;
        TextRenderer.DrawText(g, Text, Font, rect, fg,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
    }
}

internal sealed class DarkComboBox : ComboBox
{
    public DarkComboBox()
    {
        DropDownStyle = ComboBoxStyle.DropDownList;
        DrawMode = DrawMode.OwnerDrawFixed;
        FlatStyle = FlatStyle.Flat;
        BackColor = Theme.BgInput;
        ForeColor = Theme.TextPrimary;
        Font = Theme.FontBody;
        ItemHeight = 26;
    }

    protected override void OnDrawItem(DrawItemEventArgs e)
    {
        if (e.Index < 0) return;

        bool selected = (e.State & DrawItemState.Selected) != 0;
        Color bg = selected ? Theme.BgInputHover : Theme.BgInput;

        using var bgBrush = new SolidBrush(bg);
        e.Graphics.FillRectangle(bgBrush, e.Bounds);

        string text = Items[e.Index]?.ToString() ?? "";
        var textRect = new Rectangle(e.Bounds.X + 8, e.Bounds.Y, e.Bounds.Width - 16, e.Bounds.Height);
        TextRenderer.DrawText(e.Graphics, text, Font, textRect, Theme.TextPrimary,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
    }
}

internal enum DeviceIconKind
{
    Controller,
    Guitar,
    Drums,
    Keyboard,
}

internal sealed class DeviceListItem : Control
{
    private bool _selected;
    private bool _hovered;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string DeviceId { get; set; } = "";
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string DeviceName { get; set; } = "";
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string DeviceSubtitle { get; set; } = "";
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color StatusDotColor { get; set; } = Theme.TextMuted;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public DeviceIconKind IconKind { get; set; } = DeviceIconKind.Controller;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Selected
    {
        get => _selected;
        set
        {
            if (_selected == value) return;
            _selected = value;
            Invalidate();
        }
    }

    public DeviceListItem()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Height = 60;
        Cursor = Cursors.Hand;
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        _hovered = true;
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _hovered = false;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        var rect = new Rectangle(0, 2, Width - 1, Height - 5);
        using var path = Theme.CreateRoundedRect(rect, 8);

        if (_selected)
        {
            using var bg = new SolidBrush(Theme.BgCardAlt);
            g.FillPath(bg, path);
            using var border = new Pen(Theme.BorderControl, 1f);
            g.DrawPath(border, path);

            // Left accent bar
            var accentRect = new Rectangle(rect.X + 1, rect.Y + 10, 3, rect.Height - 20);
            using var accentBrush = new SolidBrush(Theme.RbCrimson);
            g.FillRectangle(accentBrush, accentRect);
        }
        else if (_hovered)
        {
            using var bg = new SolidBrush(Theme.BgRowHover);
            g.FillPath(bg, path);
        }

        // Small status dot on left of icon
        using (var dotBrush = new SolidBrush(_selected ? Theme.RbGold : Color.Transparent))
        {
            if (_selected)
                g.FillEllipse(dotBrush, 10, Height / 2 - 3, 5, 5);
        }

        // Icon box
        var iconRect = new Rectangle(22, (Height - 24) / 2, 26, 24);
        DrawDeviceIcon(g, iconRect, IconKind, _selected ? Theme.TextPrimary : Theme.TextSecondary);

        // Device name
        var nameRect = new Rectangle(58, 10, Width - 66, 20);
        TextRenderer.DrawText(g, DeviceName, Theme.FontBodyBold, nameRect,
            _selected ? Theme.TextPrimary : Theme.TextSecondary,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

        // Status dot + subtitle
        using (var subDot = new SolidBrush(StatusDotColor))
            g.FillEllipse(subDot, 59, 36, 7, 7);

        var subRect = new Rectangle(71, 31, Width - 79, 18);
        TextRenderer.DrawText(g, DeviceSubtitle, Theme.FontSmall, subRect, Theme.TextMuted,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
    }

    private static void DrawDeviceIcon(Graphics g, Rectangle r, DeviceIconKind kind, Color color)
    {
        using var pen = new Pen(color, 1.6f);
        switch (kind)
        {
            case DeviceIconKind.Keyboard:
                g.DrawRoundedRectangle(pen, new Rectangle(r.X, r.Y + 3, r.Width, r.Height - 6), 3);
                for (int x = r.X + 4; x <= r.Right - 6; x += 5)
                    g.DrawLine(pen, x, r.Y + 8, x + 2, r.Y + 8);
                g.DrawLine(pen, r.X + 6, r.Y + 14, r.Right - 6, r.Y + 14);
                break;

            case DeviceIconKind.Guitar:
                g.DrawLine(pen, r.X + 4, r.Bottom - 4, r.Right - 4, r.Y + 4);
                g.DrawEllipse(pen, r.X + 2, r.Bottom - 13, 11, 10);
                break;

            case DeviceIconKind.Drums:
                g.DrawEllipse(pen, r.X + 1, r.Y + 4, 10, 7);
                g.DrawEllipse(pen, r.X + 14, r.Y + 4, 10, 7);
                g.DrawEllipse(pen, r.X + 7, r.Y + 11, 11, 9);
                break;

            default: // Gamepad
                g.DrawRoundedRectangle(pen, new Rectangle(r.X + 1, r.Y + 4, r.Width - 2, r.Height - 8), 6);
                g.DrawLine(pen, r.X + 6, r.Y + 12, r.X + 10, r.Y + 12);
                g.DrawLine(pen, r.X + 8, r.Y + 10, r.X + 8, r.Y + 14);
                g.FillEllipse(new SolidBrush(color), r.Right - 9, r.Y + 9, 2.5f, 2.5f);
                g.FillEllipse(new SolidBrush(color), r.Right - 6, r.Y + 12, 2.5f, 2.5f);
                break;
        }
    }
}

internal sealed class BindSlotButton : Control
{
    private bool _hovered;
    private bool _capturing;
    private bool _assigned;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string DisplayText
    {
        get => Text;
        set
        {
            Text = value;
            _assigned = !string.IsNullOrEmpty(value) && value != "Unassigned";
            Invalidate();
        }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Capturing
    {
        get => _capturing;
        set
        {
            _capturing = value;
            Invalidate();
        }
    }

    public event EventHandler? ClearRequested;

    public BindSlotButton()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Size = new Size(118, 30);
        Cursor = Cursors.Hand;
        Font = Theme.FontSmallBold;
        Text = "Unassigned";
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        _hovered = true;
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _hovered = false;
        Invalidate();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button == MouseButtons.Right)
            ClearRequested?.Invoke(this, EventArgs.Empty);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        using var path = Theme.CreateRoundedRect(rect, 6);

        Color bg = _capturing
            ? Color.FromArgb(65, 24, 38)
            : (_hovered ? Theme.BgInputHover : (_assigned ? Theme.BgInput : Color.FromArgb(20, 24, 36)));

        using var brush = new SolidBrush(bg);
        g.FillPath(brush, path);

        Color borderColor = _capturing
            ? Theme.RbCrimson
            : (_hovered ? Theme.BorderControl : Theme.BorderSubtle);
        using var pen = new Pen(borderColor, _capturing ? 1.5f : 1f);
        g.DrawPath(pen, path);

        string label = _capturing ? "Press input..." : Text;
        Color fg = _capturing
            ? Theme.RbGold
            : (_assigned ? Theme.TextPrimary : Theme.TextMuted);

        TextRenderer.DrawText(g, label, Font, rect, fg,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
    }
}

internal sealed class BadgeLabel : Control
{
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color BadgeBackColor { get; set; } = Color.FromArgb(55, 45, 20);
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color BadgeForeColor { get; set; } = Theme.RbGold;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color BadgeBorderColor { get; set; } = Color.FromArgb(95, 75, 28);

    public BadgeLabel()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Font = Theme.FontSmallBold;
        Height = 22;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        using var path = Theme.CreateRoundedRect(rect, 5);
        using var bg = new SolidBrush(BadgeBackColor);
        g.FillPath(bg, path);
        using var border = new Pen(BadgeBorderColor, 1f);
        g.DrawPath(border, path);

        TextRenderer.DrawText(g, Text, Font, rect, BadgeForeColor,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }
}

internal static class GraphicsExtensions
{
    public static void DrawRoundedRectangle(this Graphics g, Pen pen, Rectangle rect, int radius)
    {
        using var path = Theme.CreateRoundedRect(rect, radius);
        g.DrawPath(pen, path);
    }
}
