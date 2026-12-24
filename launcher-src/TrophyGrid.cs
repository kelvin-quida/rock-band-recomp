namespace RockBandLauncher;

internal sealed class TrophyGrid : DataGridView
{
    private readonly DoubleBufferedPanel _scrollbar = new() { TabStop = false };
    private int? _dragOffset;
    private int _wheelDelta;

    public TrophyGrid()
    {
        ScrollBars = ScrollBars.Vertical;
        // The native scrollbar owns the range and keyboard scrolling. Paint over it using the launcher palette.
        Controls.Add(_scrollbar);
        var native = VerticalScrollBar;
        native.Region = new Region(Rectangle.Empty);
        native.LocationChanged += (_, _) => RefreshScrollbar();
        native.SizeChanged += (_, _) => RefreshScrollbar();
        native.VisibleChanged += (_, _) => RefreshScrollbar();
        native.ValueChanged += (_, _) => _scrollbar.Invalidate();
        Layout += (_, _) => RefreshScrollbar();
        Scroll += (_, _) => _scrollbar.Invalidate();

        _scrollbar.Paint += (_, e) =>
        {
            e.Graphics.Clear(Theme.BgSidebar);
            var thumb = GetThumb();
            using var fill = new SolidBrush(_scrollbar.Capture ? Theme.TextSecondary : Theme.TextMuted);
            e.Graphics.FillRectangle(fill, thumb);
        };
        _scrollbar.MouseDown += (_, e) =>
        {
            if (e.Button != MouseButtons.Left)
                return;
            var thumb = GetThumb();
            if (e.Y >= thumb.Top && e.Y < thumb.Bottom)
            {
                _dragOffset = e.Y - thumb.Top;
                _scrollbar.Capture = true;
                _scrollbar.Invalidate();
            }
            else
            {
                int page = Math.Max(1, native.LargeChange);
                ScrollTo(native.Value + (e.Y < thumb.Top ? -page : page));
            }
        };
        _scrollbar.MouseMove += (_, e) =>
        {
            if (_dragOffset is not int offset)
                return;
            int travel = _scrollbar.Height - GetThumb().Height;
            if (travel > 0)
                ScrollTo((int)Math.Round((double)(e.Y - offset) / travel * ScrollMaximum));
        };
        _scrollbar.MouseUp += (_, e) =>
        {
            if (e.Button == MouseButtons.Left)
                _scrollbar.Capture = false;
        };
        _scrollbar.MouseCaptureChanged += (_, _) =>
        {
            if (!_scrollbar.Capture)
                _dragOffset = null;
            _scrollbar.Invalidate();
        };
        _scrollbar.MouseWheel += (_, e) => OnMouseWheel(e);
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        if (!VerticalScrollBar.Visible)
        {
            base.OnMouseWheel(e);
            return;
        }
        if (e is HandledMouseEventArgs handled)
            handled.Handled = true;

        const int deltaPerNotch = 120;
        _wheelDelta += e.Delta;
        int notches = _wheelDelta / deltaPerNotch;
        _wheelDelta %= deltaPerNotch;
        int lines = SystemInformation.MouseWheelScrollLines;
        if (notches != 0)
            ScrollTo(VerticalScrollBar.Value - notches * (lines < 0 ? VerticalScrollBar.LargeChange : lines));
    }

    public void RefreshScrollbar()
    {
        _scrollbar.Visible = VerticalScrollBar.Visible;
        if (_scrollbar.Visible)
        {
            _scrollbar.Bounds = VerticalScrollBar.Bounds;
            if (Controls.GetChildIndex(_scrollbar) != 0)
                _scrollbar.BringToFront();
        }
        _scrollbar.Invalidate();
    }

    private int ScrollMaximum => Math.Max(0, VerticalScrollBar.Maximum - VerticalScrollBar.LargeChange + 1);

    private Rectangle GetThumb()
    {
        int track = _scrollbar.ClientSize.Height;
        int width = _scrollbar.ClientSize.Width;
        int range = ScrollMaximum;
        int page = Math.Max(1, VerticalScrollBar.LargeChange);
        int height = Math.Min(track, Math.Max(LogicalToDeviceUnits(24), (int)Math.Round((double)track * page / (range + page))));
        int top = range == 0 ? 0 : (int)Math.Round((double)(track - height) * VerticalScrollBar.Value / range);
        int inset = LogicalToDeviceUnits(3);
        return new Rectangle(inset, top, Math.Max(0, width - 2 * inset), height);
    }

    private void ScrollTo(int row)
    {
        if (Rows.Count > 0)
            FirstDisplayedScrollingRowIndex = Math.Clamp(row, 0, Math.Min(ScrollMaximum, Rows.Count - 1));
    }
}
