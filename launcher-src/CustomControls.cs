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

    protected override bool ShowFocusCues => false;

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

internal sealed class DarkComboBox : Control
{
    private int _selectedIndex = -1;
    private bool _hovered;
    private bool _dropOpen;
    private ToolStripDropDown? _dropDown;
    private int _popupHoverIndex = -1;

    public List<string> Items { get; } = [];

    public event EventHandler? SelectedIndexChanged;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int SelectedIndex
    {
        get => _selectedIndex;
        set
        {
            if (value < -1 || value >= Items.Count)
                value = -1;
            if (_selectedIndex == value) return;
            _selectedIndex = value;
            Invalidate();
            SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public string? SelectedItem =>
        _selectedIndex >= 0 && _selectedIndex < Items.Count ? Items[_selectedIndex] : null;

    public DarkComboBox()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                 ControlStyles.Selectable, true);
        Size = new Size(200, 32);
        Font = Theme.FontBody;
        ForeColor = Theme.TextPrimary;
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

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        Focus();
        if (_dropOpen)
            _dropDown?.Close();
        else
            ShowPopup();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (Items.Count == 0) return;

        if (e.KeyCode == Keys.Down)
        {
            SelectedIndex = Math.Min(Items.Count - 1, _selectedIndex + 1);
            e.Handled = true;
        }
        else if (e.KeyCode == Keys.Up)
        {
            SelectedIndex = Math.Max(0, _selectedIndex - 1);
            e.Handled = true;
        }
        else if (e.KeyCode is Keys.Space or Keys.Enter)
        {
            ShowPopup();
            e.Handled = true;
        }
    }

    private void ShowPopup()
    {
        if (Items.Count == 0) return;

        int itemHeight = 30;
        int visibleCount = Math.Min(Items.Count, 8);
        int listHeight = visibleCount * itemHeight;

        _popupHoverIndex = _selectedIndex;

        var listBox = new ListBox
        {
            BorderStyle = BorderStyle.None,
            BackColor = Theme.BgCardAlt,
            ForeColor = Theme.TextPrimary,
            Font = Font,
            DrawMode = DrawMode.OwnerDrawFixed,
            ItemHeight = itemHeight,
            IntegralHeight = false,
            Size = new Size(Math.Max(Width - 2, 120), listHeight),
        };
        Theme.EnableDarkScrollbars(listBox);

        foreach (var item in Items)
            listBox.Items.Add(item);

        if (_selectedIndex >= 0 && _selectedIndex < listBox.Items.Count)
            listBox.SelectedIndex = _selectedIndex;

        listBox.DrawItem += (_, de) =>
        {
            if (de.Index < 0 || de.Index >= listBox.Items.Count) return;
            bool isSelected = de.Index == _selectedIndex;
            bool isHovered = de.Index == _popupHoverIndex;
            Color bg = isHovered ? Theme.BgInputHover : (isSelected ? Theme.BgInput : Theme.BgCardAlt);

            using var bgBrush = new SolidBrush(bg);
            de.Graphics.FillRectangle(bgBrush, de.Bounds);

            if (isSelected)
            {
                using var accent = new SolidBrush(Theme.RbCrimson);
                de.Graphics.FillRectangle(accent, de.Bounds.X, de.Bounds.Y + 4, 3, de.Bounds.Height - 8);
            }

            string text = listBox.Items[de.Index]?.ToString() ?? "";
            var textRect = new Rectangle(de.Bounds.X + 10, de.Bounds.Y, de.Bounds.Width - 18, de.Bounds.Height);
            TextRenderer.DrawText(de.Graphics, text, Font, textRect, Theme.TextPrimary,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        };

        listBox.MouseMove += (_, me) =>
        {
            int idx = listBox.IndexFromPoint(me.Location);
            if (idx != _popupHoverIndex)
            {
                _popupHoverIndex = idx;
                listBox.Invalidate();
            }
        };

        listBox.MouseLeave += (_, _) =>
        {
            if (_popupHoverIndex != -1)
            {
                _popupHoverIndex = -1;
                listBox.Invalidate();
            }
        };

        listBox.MouseUp += (_, me) =>
        {
            int idx = listBox.IndexFromPoint(me.Location);
            if (idx >= 0 && idx < Items.Count)
            {
                SelectedIndex = idx;
                _dropDown?.Close();
            }
        };

        var host = new ToolStripControlHost(listBox)
        {
            AutoSize = false,
            Size = listBox.Size,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
        };

        var dropDown = new ToolStripDropDown
        {
            AutoSize = false,
            Size = new Size(listBox.Width + 2, listBox.Height + 2),
            Margin = Padding.Empty,
            Padding = new Padding(1),
            BackColor = Theme.BorderControl,
            DropShadowEnabled = true,
        };
        dropDown.Items.Add(host);
        dropDown.Closed += (_, _) =>
        {
            _dropOpen = false;
            _dropDown = null;
            Invalidate();
        };

        _dropDown = dropDown;
        _dropOpen = true;
        Invalidate();
        dropDown.Show(this, new Point(0, Height + 2));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        using var path = Theme.CreateRoundedRect(rect, 6);

        Color bg = (_hovered || _dropOpen) ? Theme.BgInputHover : Theme.BgInput;
        using var bgBrush = new SolidBrush(bg);
        g.FillPath(bgBrush, path);

        Color borderColor = _dropOpen ? Theme.RbCyan : (_hovered ? Theme.BorderControl : Theme.BorderControl);
        using var borderPen = new Pen(borderColor, 1f);
        g.DrawPath(borderPen, path);

        string displayText = SelectedItem ?? "";
        var textRect = new Rectangle(10, 0, Math.Max(0, Width - 34), Height);
        TextRenderer.DrawText(g, displayText, Font, textRect, Theme.TextPrimary,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

        // Draw crisp chevron arrow on the right
        int cx = Width - 16;
        int cy = Height / 2;
        using var arrowPen = new Pen(Theme.TextSecondary, 1.6f)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
            LineJoin = LineJoin.Round,
        };
        if (_dropOpen)
            g.DrawLines(arrowPen, [new Point(cx - 4, cy + 2), new Point(cx, cy - 2), new Point(cx + 4, cy + 2)]);
        else
            g.DrawLines(arrowPen, [new Point(cx - 4, cy - 2), new Point(cx, cy + 2), new Point(cx + 4, cy - 2)]);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            _dropDown?.Dispose();
        base.Dispose(disposing);
    }
}

internal sealed class DarkListView : ListView
{
    private const int CellInset = 8;
    private const int CheckboxSize = 15;
    private const int CheckboxGap = 9;
    private const TextFormatFlags CellTextFlags =
        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;

    public DarkListView()
    {
        DoubleBuffered = true;
        OwnerDraw = true;
        View = View.Details;
        FullRowSelect = true;
        GridLines = false;
        BorderStyle = BorderStyle.None;
        BackColor = Theme.BgCard;
        ForeColor = Theme.TextPrimary;
        Font = Theme.FontBody;
        Theme.EnableDarkScrollbars(this);
    }

    protected override void OnDrawColumnHeader(DrawListViewColumnHeaderEventArgs e)
    {
        using var bgBrush = new SolidBrush(Theme.BgCardAlt);
        e.Graphics.FillRectangle(bgBrush, e.Bounds);

        using var borderPen = new Pen(Theme.BorderSubtle, 1f);
        e.Graphics.DrawLine(borderPen, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
        if (e.ColumnIndex < Columns.Count - 1)
            e.Graphics.DrawLine(borderPen, e.Bounds.Right - 1, e.Bounds.Top + 5, e.Bounds.Right - 1, e.Bounds.Bottom - 6);

        int inset = CellInset + (e.ColumnIndex == 0 && CheckBoxes ? CheckboxSize + CheckboxGap : 0);
        var textRect = new Rectangle(e.Bounds.X + inset, e.Bounds.Y, Math.Max(0, e.Bounds.Width - inset - 6), e.Bounds.Height);
        TextRenderer.DrawText(e.Graphics, e.Header?.Text ?? "", Theme.FontSmallBold, textRect, Theme.TextSecondary,
            CellTextFlags | TextFormatFlags.EndEllipsis);
    }

    protected override void OnDrawItem(DrawListViewItemEventArgs e)
    {
        // SubItems handle full row rendering
    }

    protected override void OnDrawSubItem(DrawListViewSubItemEventArgs e)
    {
        if (e.Item is null || e.SubItem is null) return;

        bool selected = e.Item.Selected;
        Color rowBg = selected
            ? Theme.BgInputHover
            : (e.ItemIndex % 2 == 1 ? Color.FromArgb(24, 29, 44) : Theme.BgCard);

        using var bgBrush = new SolidBrush(rowBg);
        e.Graphics.FillRectangle(bgBrush, e.Bounds);

        using var rowLine = new Pen(Theme.BorderSubtle, 1f);
        e.Graphics.DrawLine(rowLine, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);

        int textLeft = e.Bounds.X + CellInset;

        if (e.ColumnIndex == 0 && CheckBoxes)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            int boxX = textLeft;
            int boxY = e.Bounds.Y + (e.Bounds.Height - CheckboxSize) / 2;
            var boxRect = new Rectangle(boxX, boxY, CheckboxSize, CheckboxSize);
            using var boxPath = Theme.CreateRoundedRect(boxRect, 4);

            if (e.Item.Checked)
            {
                using var fill = new SolidBrush(Theme.RbCrimson);
                e.Graphics.FillPath(fill, boxPath);
                using var border = new Pen(Theme.RbCrimsonHover, 1f);
                e.Graphics.DrawPath(border, boxPath);
                using var checkPen = new Pen(Color.White, 1.8f)
                {
                    StartCap = LineCap.Round,
                    EndCap = LineCap.Round,
                    LineJoin = LineJoin.Round,
                };
                e.Graphics.DrawLines(checkPen,
                [
                    new Point(boxX + 3, boxY + 8),
                    new Point(boxX + 6, boxY + 11),
                    new Point(boxX + 12, boxY + 4),
                ]);
            }
            else
            {
                using var fill = new SolidBrush(Theme.BgInput);
                e.Graphics.FillPath(fill, boxPath);
                using var border = new Pen(Theme.BorderControl, 1f);
                e.Graphics.DrawPath(border, boxPath);
            }

            textLeft = boxX + CheckboxSize + CheckboxGap;
        }

        Color fg = e.ColumnIndex == 0
            ? e.Item.ForeColor
            : (selected ? Theme.TextPrimary : Theme.TextSecondary);

        var textRect = new Rectangle(textLeft, e.Bounds.Y, Math.Max(0, e.Bounds.Right - textLeft - 6), e.Bounds.Height);
        var ellipsis = e.ColumnIndex == Columns.Count - 1 ? TextFormatFlags.PathEllipsis : TextFormatFlags.EndEllipsis;
        TextRenderer.DrawText(e.Graphics, e.SubItem.Text, Font, textRect, fg, CellTextFlags | ellipsis);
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
