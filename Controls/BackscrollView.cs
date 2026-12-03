using System.Globalization;
using System.Text;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using MudPlay.Terminal;

namespace MudPlay.Controls;

// Virtualized, canvas-drawn transcript for the Backscroll window. Replaces the
// single SelectableTextBlock that rendered every captured row (up to the full
// ~4000-row ring) at once: that block recomputed hit-test + highlight geometry
// across all rows on each pointer move, so drag-selecting was O(rows) per move
// and effectively unusable on a deep history. This control draws only the rows
// currently in view (O(viewport)) and owns its own (row, col) selection model,
// so selecting and copying stay flat no matter how deep the scrollback runs.
//
// Rendering mirrors TerminalControl: the same CP437 cell grid and per-font
// antialiasing choice (TerminalControl.ApplyCellRenderMode), the same per-run
// background fill and one glyph run per colour run (CellRunText), the same
// AnsiPalette colour resolution — so history looks identical to the live
// screen. Scrolling is
// handed to the host ScrollViewer through ILogicalScrollable, which keeps only
// the visible slice realized (the control reports Extent/Viewport/Offset and
// interprets the offset itself rather than being translated as one tall bitmap).
public sealed class BackscrollView : Control, ILogicalScrollable
{
    // Timestamp gutter: "HH:mm:ss" is 8 chars, drawn left of the transcript in
    // muted grey and excluded from selection/copy. GutterGap separates it from
    // the first transcript cell.
    private const int TimestampChars = 8;
    private const double GutterGap = 12;

    private const uint GutterArgb = 0xFF808080;
    private static readonly IBrush GutterBrush = new ImmutableSolidColorBrush(GutterArgb);
    // Translucent overlay drawn over the selected columns — tints without
    // hiding the per-cell ANSI colours underneath.
    private static readonly IBrush SelectionBrush = new ImmutableSolidColorBrush(Color.FromArgb(0x66, 0x33, 0x66, 0xCC));

    public static readonly StyledProperty<FontFamily> FontFamilyProperty =
        AvaloniaProperty.Register<BackscrollView, FontFamily>(nameof(FontFamily), new FontFamily("monospace"));

    // Fallback default kept in sync with DisplayConfig.DefaultFontSize; the
    // Backscroll window binds this to the terminal's live size so history matches
    // the live screen.
    public static readonly StyledProperty<double> FontSizeProperty =
        AvaloniaProperty.Register<BackscrollView, double>(nameof(FontSize), 12);

    // Rows advanced per mouse-wheel notch (the host ScrollViewer scrolls by
    // ScrollSize.Height). One row is exhaustingly slow through a deep buffer;
    // sourced from the BBS-tier BackscrollWheelLines setting. Default 5.
    public static readonly StyledProperty<int> WheelLinesProperty =
        AvaloniaProperty.Register<BackscrollView, int>(nameof(WheelLines), 5);

    public FontFamily FontFamily
    {
        get => GetValue(FontFamilyProperty);
        set => SetValue(FontFamilyProperty, value);
    }

    public double FontSize
    {
        get => GetValue(FontSizeProperty);
        set => SetValue(FontSizeProperty, value);
    }

    public int WheelLines
    {
        get => GetValue(WheelLinesProperty);
        set => SetValue(WheelLinesProperty, value);
    }

    // FontSize is a POINT size (matches the terminal setting); Avalonia draws in
    // device-independent PIXELS, so convert points → DIP (× 96/72) before any
    // FormattedText — same as TerminalControl, so history renders at the identical
    // scale to the live screen instead of ~25% small.
    private const double PointToPixel = 96.0 / 72.0;
    private double RenderFontSize => FontSize * PointToPixel;

    private IReadOnlyList<ScrollbackBuffer.Row> _rows = [];
    // Each row's "HH:mm:ss", made the first time the row is drawn. The snapshot is
    // frozen, so it never goes stale; formatting it on every wheel tick was waste.
    private char[]?[] _stamps = [];
    private readonly CellRunText _text = new();
    private Typeface _typeface;
    private double _cellW = 8;
    private double _cellH = 16;
    private double _gutterWidth;
    private int _maxCols;

    // ILogicalScrollable state.
    private Size _extent;
    private Size _viewport;
    private Vector _offset;
    private bool _canHScroll;
    private bool _canVScroll;

    // Selection anchors in (row, col) space. Null when nothing is selected;
    // equal anchor/caret means a bare caret (no visible range).
    private TextPos? _anchor;
    private TextPos? _caret;
    private bool _dragging;

    static BackscrollView()
    {
        FontFamilyProperty.Changed.AddClassHandler<BackscrollView>((c, _) => c.RecalculateMetrics());
        FontSizeProperty.Changed.AddClassHandler<BackscrollView>((c, _) => c.RecalculateMetrics());
    }

    public BackscrollView()
    {
        Focusable = true;
        ClipToBounds = true;
        _typeface = new Typeface(FontFamily);
        RecalculateMetrics();
    }

    // Top pixel (in content space) of the given row.
    public double RowTop(int row) => row * _cellH;

    // Swap in a fresh frozen snapshot. Clears any selection and recomputes the
    // scroll extent.
    public void SetRows(IReadOnlyList<ScrollbackBuffer.Row> rows)
    {
        _rows = rows ?? [];
        _stamps = new char[]?[_rows.Count];
        _anchor = null;
        _caret = null;
        _offset = default;
        RecomputeContentWidth();
        UpdateExtent();
        InvalidateMeasure();
        InvalidateVisual();
    }

    // Select the [col, col+length) span on row, leaving the scroll to the caller.
    public void SelectMatch(int row, int col, int length)
    {
        if ((uint)row >= (uint)_rows.Count) return;
        _anchor = new TextPos(row, col);
        _caret = new TextPos(row, col + length);
        InvalidateVisual();
    }

    // Text of the current selection, one line per row, trailing padding
    // trimmed. Empty when nothing is selected.
    public string SelectedText
    {
        get
        {
            if (NormalizedSelection() is not { } s) return string.Empty;

            StringBuilder sb = new();
            for (int r = s.Start.Row; r <= s.End.Row; r++)
            {
                Cell[] cells = _rows[r].Cells;
                int rowLen = TrimmedLength(cells);
                int c0 = r == s.Start.Row ? s.Start.Col : 0;
                int c1 = r == s.End.Row ? s.End.Col : rowLen;
                c0 = Math.Clamp(c0, 0, cells.Length);
                c1 = Math.Clamp(c1, 0, cells.Length);
                if (r > s.Start.Row) sb.Append('\n');
                for (int i = c0; i < c1; i++) sb.Append(cells[i].Char);
            }
            return sb.ToString();
        }
    }

    private void RecalculateMetrics()
    {
        _typeface = new Typeface(FontFamily);
        TerminalControl.ApplyCellRenderMode(this, FontFamily);
        // Snap the cell box to whole pixels so adjacent cell fills meet exactly
        // and glyph advances stay grid-aligned (matches TerminalControl).
        FormattedText probe = new("M", CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            _typeface, RenderFontSize, Brushes.White);
        _cellW = Math.Max(1, Math.Round(probe.WidthIncludingTrailingWhitespace));
        _cellH = Math.Max(1, Math.Round(probe.Height));
        _text.Reset(_typeface, RenderFontSize, _cellW);
        _gutterWidth = TimestampChars * _cellW + GutterGap;
        UpdateExtent();
        InvalidateMeasure();
        InvalidateVisual();
    }

    private void RecomputeContentWidth()
    {
        int max = 0;
        foreach (ScrollbackBuffer.Row row in _rows)
        {
            int len = TrimmedLength(row.Cells);
            if (len > max) max = len;
        }
        _maxCols = max;
    }

    private void UpdateExtent()
    {
        Size extent = new(_gutterWidth + _maxCols * _cellW, _rows.Count * _cellH);
        bool changed = extent != _extent;
        _extent = extent;
        _offset = ClampOffset(_offset);
        if (changed) RaiseScrollInvalidated(EventArgs.Empty);
    }

    private Vector ClampOffset(Vector v)
    {
        double maxX = Math.Max(0, _extent.Width - _viewport.Width);
        double maxY = Math.Max(0, _extent.Height - _viewport.Height);
        return new Vector(Math.Clamp(v.X, 0, maxX), Math.Clamp(v.Y, 0, maxY));
    }

    // The 16 base colours were changed in Settings: draw the transcript in the new ones.
    private void OnPaletteChanged() => Avalonia.Threading.Dispatcher.UIThread.Post(InvalidateVisual);

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        AnsiPalette.Changed += OnPaletteChanged;
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        AnsiPalette.Changed -= OnPaletteChanged;
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        // Logical scrolling: the control is viewport-sized; scrollbars come from
        // Extent/Viewport, not from a giant desired size.
        double w = double.IsInfinity(availableSize.Width) ? _extent.Width : availableSize.Width;
        double h = double.IsInfinity(availableSize.Height) ? _extent.Height : availableSize.Height;
        return new Size(w, h);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        if (_viewport != finalSize)
        {
            _viewport = finalSize;
            UpdateExtent();
        }
        return finalSize;
    }

    public override void Render(DrawingContext context)
    {
        context.FillRectangle(BrushFor(AnsiPalette.BackgroundArgb), new Rect(Bounds.Size));
        if (_rows.Count == 0 || _cellH <= 0) return;

        // Whole pixels: a scrollbar drag gives fractional offsets, and a glyph drawn
        // at a fractional y blurs or loses a row of pixels.
        double offY = Math.Round(_offset.Y);
        double offX = Math.Round(_offset.X);
        int first = Math.Max(0, (int)Math.Floor(offY / _cellH));
        int last = Math.Min(_rows.Count, (int)Math.Ceiling((offY + _viewport.Height) / _cellH));
        (TextPos Start, TextPos End)? sel = NormalizedSelection();

        double transcriptWidth = Math.Max(0, _viewport.Width - _gutterWidth);

        for (int i = first; i < last; i++)
        {
            double y = i * _cellH - offY;
            ScrollbackBuffer.Row row = _rows[i];

            // Gutter timestamp — fixed at the left edge, never scrolls sideways. A row
            // with no write time (a blank row of a saved death log) leaves it empty.
            if (row.Timestamp != default)
            {
                char[] stamp = _stamps[i] ??= row.Timestamp.ToLocalTime().ToString("HH:mm:ss").ToCharArray();
                _text.Draw(context, stamp, stamp.Length, 0, y, GutterBrush, GutterArgb);
            }

            // Transcript region clipped so a long row / horizontal scroll can't
            // spill into the gutter.
            using (context.PushClip(new Rect(_gutterWidth, 0, transcriptWidth, _viewport.Height)))
            {
                double originX = _gutterWidth - offX;
                DrawRowCells(context, row.Cells, originX, y);
                if (sel is { } s && i >= s.Start.Row && i <= s.End.Row)
                    DrawSelection(context, row.Cells, i, s, originX, y);
            }
        }
    }

    private void DrawRowCells(DrawingContext context, Cell[] cells, double originX, double y)
    {
        int end = TrimmedLength(cells);
        int x = 0;
        while (x < end)
        {
            CellAttributes attr = cells[x].Attr;
            int runStart = x;
            do { x++; } while (x < end && cells[x].Attr.Equals(attr));
            DrawRun(context, cells, runStart, x, attr, originX, y);
        }
    }

    private void DrawRun(DrawingContext context, Cell[] cells, int x0, int x1, CellAttributes attr, double originX, double y)
    {
        bool reverse = (attr.Flags & CellFlags.Reverse) != 0;
        bool bold = (attr.Flags & CellFlags.Bold) != 0;

        TerminalColor fgColor = reverse ? attr.Background : attr.Foreground;
        TerminalColor bgColor = reverse ? attr.Foreground : attr.Background;
        uint fgArgb = reverse
            ? AnsiPalette.ResolveBackground(fgColor)
            : AnsiPalette.ResolveForeground(fgColor, bold);
        uint bgArgb = reverse
            ? AnsiPalette.ResolveForeground(bgColor, bold)
            : AnsiPalette.ResolveBackground(bgColor);

        double left = originX + x0 * _cellW;
        double width = (x1 - x0) * _cellW;
        // The whole control is already the backdrop; only paint a run background
        // when it differs (reverse video, explicit bg colour).
        if (bgArgb != AnsiPalette.BackgroundArgb)
            context.FillRectangle(BrushFor(bgArgb), new Rect(left, y, width, _cellH));

        if ((attr.Flags & CellFlags.Concealed) != 0) return;

        IBrush fg = BrushFor(fgArgb);
        // One glyph run per colour run, regular weight (SGR "bold" is BRIGHT, already
        // in fgArgb). Mirrors TerminalControl; see CellRunText.
        int count = x1 - x0;
        char[] chars = new char[count];
        bool anyText = false;
        for (int i = 0; i < count; i++)
        {
            char ch = cells[x0 + i].Char;
            chars[i] = ch;
            anyText |= ch != ' ';
        }
        if (anyText) _text.Draw(context, chars, count, left, y, fg, fgArgb);

        if ((attr.Flags & CellFlags.Underline) != 0)
            context.FillRectangle(fg, new Rect(left, y + _cellH - 1, width, 1));
    }

    private void DrawSelection(DrawingContext context, Cell[] cells, int rowIndex, (TextPos Start, TextPos End) s, double originX, double y)
    {
        int rowLen = TrimmedLength(cells);
        int c0 = rowIndex == s.Start.Row ? s.Start.Col : 0;
        int c1 = rowIndex == s.End.Row ? s.End.Col : rowLen;
        c0 = Math.Clamp(c0, 0, cells.Length);
        c1 = Math.Clamp(c1, 0, cells.Length);
        if (c1 <= c0) return;
        double left = originX + c0 * _cellW;
        double width = (c1 - c0) * _cellW;
        context.FillRectangle(SelectionBrush, new Rect(left, y, width, _cellH));
    }

    // ----- Selection input ----------------------------------------------

    private TextPos HitTest(Point p)
    {
        int rowMax = Math.Max(0, _rows.Count - 1);
        int row = Math.Clamp((int)Math.Floor((p.Y + _offset.Y) / _cellH), 0, rowMax);
        int rowLen = _rows.Count == 0 ? 0 : TrimmedLength(_rows[row].Cells);
        int col = Math.Clamp((int)Math.Round((p.X - _gutterWidth + _offset.X) / _cellW), 0, rowLen);
        return new TextPos(row, col);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (_rows.Count == 0) return;
        PointerPoint pt = e.GetCurrentPoint(this);
        if (!pt.Properties.IsLeftButtonPressed) return;

        Focus();
        TextPos pos = HitTest(pt.Position);
        // Shift+click extends the existing selection instead of restarting it —
        // lets a selection span more than one viewport (click, scroll, shift+click).
        if (e.KeyModifiers.HasFlag(KeyModifiers.Shift) && _anchor is not null)
        {
            _caret = pos;
        }
        else
        {
            _anchor = pos;
            _caret = pos;
        }
        _dragging = true;
        e.Pointer.Capture(this);
        InvalidateVisual();
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (!_dragging) return;
        _caret = HitTest(e.GetPosition(this));
        InvalidateVisual();
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (!_dragging) return;
        _dragging = false;
        e.Pointer.Capture(null);
        InvalidateVisual();
    }

    // Select the whole transcript (row 0 col 0 → last row's trimmed end). Feeds
    // the context-menu "Select all" so a copy can grab everything at once.
    public void SelectAll()
    {
        if (_rows.Count == 0) return;
        int lastRow = _rows.Count - 1;
        _anchor = new TextPos(0, 0);
        _caret = new TextPos(lastRow, TrimmedLength(_rows[lastRow].Cells));
        InvalidateVisual();
    }

    // True when a non-empty range is selected — gates the context-menu Copy item.
    public bool HasSelection => NormalizedSelection() is not null;

    // Copy the current selection to the system clipboard as plain text. Returns
    // false when nothing is selected or no clipboard is reachable. Lives on the
    // control because it's the focused element after a drag-select — so its own
    // OnKeyDown catches the copy chord (Ctrl+C / Cmd+C) reliably, without depending
    // on the key event bubbling to a window-level handler past a focus/"is a TextBox"
    // guard. The window's right-click Copy calls this same method.
    public bool CopySelectionToClipboard()
    {
        string sel = SelectedText;
        if (string.IsNullOrEmpty(sel)) return false;
        if (TopLevel.GetTopLevel(this)?.Clipboard is not { } cb) return false;
        _ = CopyTextAsync(cb, sel);
        return true;
    }

    // Best-effort clipboard write on the UI thread (Avalonia's clipboard is
    // UI-thread-affine, so no ConfigureAwait(false)). A missing/broken platform
    // clipboard service is swallowed rather than faulting an unobserved Task.
    private static async Task CopyTextAsync(IClipboard cb, string text)
    {
        try { await cb.SetTextAsync(text); }
        catch { /* best-effort; non-fatal */ }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled) return;
        // Accept Meta (Cmd) as well as Control so the native macOS copy chord
        // (Cmd+C) works here, not just Ctrl+C — a Mac user could otherwise only
        // copy via the right-click menu.
        if (e.Key == Key.C &&
            (e.KeyModifiers.HasFlag(KeyModifiers.Control) || e.KeyModifiers.HasFlag(KeyModifiers.Meta)))
        {
            if (CopySelectionToClipboard()) e.Handled = true;
        }
    }

    private (TextPos Start, TextPos End)? NormalizedSelection()
    {
        if (_anchor is not { } a || _caret is not { } c || a == c) return null;
        return a.CompareTo(c) <= 0 ? (a, c) : (c, a);
    }

    // Drop trailing plain-background spaces so a selection to end-of-line — and
    // the copied text — doesn't drag a tail of blanks.
    private static int TrimmedLength(Cell[] cells)
    {
        int end = cells.Length;
        while (end > 0 && cells[end - 1].Char == ' '
               && AnsiPalette.ResolveBackground(cells[end - 1].Attr.Background) == AnsiPalette.BackgroundArgb)
            end--;
        return end;
    }

    // Palette colours repeat across every row, so caching brushes by ARGB
    // collapses per-row allocations to the handful of distinct terminal
    // colours. UI-thread only, so no locking needed.
    private static readonly Dictionary<uint, IBrush> _brushCache = new();

    private static IBrush BrushFor(uint argb)
    {
        if (_brushCache.TryGetValue(argb, out IBrush? brush)) return brush;
        (byte r, byte g, byte b) = AnsiPalette.ToRgb(argb);
        brush = new ImmutableSolidColorBrush(Color.FromRgb(r, g, b));
        _brushCache[argb] = brush;
        return brush;
    }

    // ----- ILogicalScrollable -------------------------------------------

    public bool CanHorizontallyScroll
    {
        get => _canHScroll;
        set { _canHScroll = value; InvalidateMeasure(); }
    }

    public bool CanVerticallyScroll
    {
        get => _canVScroll;
        set { _canVScroll = value; InvalidateMeasure(); }
    }

    public bool IsLogicalScrollEnabled => true;

    public Size ScrollSize => new(_cellW * 3, _cellH * Math.Max(1, WheelLines));

    public Size PageScrollSize => new(_viewport.Width, _viewport.Height);

    public Size Extent => _extent;

    public Size Viewport => _viewport;

    public Vector Offset
    {
        get => _offset;
        set
        {
            Vector clamped = ClampOffset(value);
            if (clamped == _offset) return;
            _offset = clamped;
            InvalidateVisual();
            RaiseScrollInvalidated(EventArgs.Empty);
        }
    }

    public event EventHandler? ScrollInvalidated;

    public void RaiseScrollInvalidated(EventArgs e) => ScrollInvalidated?.Invoke(this, e);

    public bool BringIntoView(Control target, Rect targetRect) => false;

    public Control? GetControlInDirection(NavigationDirection direction, Control? from) => null;

    private readonly record struct TextPos(int Row, int Col) : IComparable<TextPos>
    {
        public int CompareTo(TextPos other) =>
            Row != other.Row ? Row.CompareTo(other.Row) : Col.CompareTo(other.Col);
    }
}
