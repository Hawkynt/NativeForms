using System.Drawing;
using Hawkynt.NativeForms.ComponentModel;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Printing;

namespace Hawkynt.NativeForms;

/// <summary>
/// Shows the pages of a <see cref="PrintDocument"/> as they will print, as
/// <c>System.Windows.Forms.PrintPreviewControl</c>: <see cref="Columns"/> × <see cref="Rows"/> pages from
/// <see cref="StartPage"/> on, fitted to the control (<see cref="AutoZoom"/>) or at <see cref="Zoom"/>.
/// </summary>
/// <remarks>
/// <para>
/// The document runs once, as a preview (<see cref="PrintAction.PrintToPreview"/>), the first time the
/// control paints after <see cref="Document"/> is set or <see cref="InvalidatePreview"/> is called; its
/// pages are kept as recordings and repainted at any zoom without running the document again, so
/// scrolling and zooming allocate nothing. A page is drawn white with a soft shadow on a darker
/// workspace, as in WinForms; the same <see cref="PageRecording"/> is what goes to the printer.
/// </para>
/// <para>
/// When the pages are larger than the control, the wheel scrolls (Shift turns it sideways), dragging pans,
/// and the arrow keys scroll; Page Up and Page Down move <see cref="StartPage"/> by a screenful, Home and End
/// to the first and last page.
/// </para>
/// </remarks>
[DesignerCategory("Data and visualization")]
public class PrintPreviewControl : OwnerDrawnControl {
  /// <summary>The gap around and between pages, in logical pixels.</summary>
  private const int _Gap = 10;

  private PrintDocument? _document;
  private List<PageRecording>? _pages;
  private double _zoom = 0.3;
  private bool _autoZoom = true;
  private int _columns = 1, _rows = 1, _startPage;
  private Point _scroll;
  private Point _dragFrom;
  private bool _dragging;

  /// <summary>Raised when <see cref="StartPage"/> changes.</summary>
  public event EventHandler? StartPageChanged;

  /// <summary>The document shown; setting it runs it again on the next paint.</summary>
  public PrintDocument? Document {
    get => _document;
    set {
      if (ReferenceEquals(_document, value))
        return;

      _document = value;
      this.InvalidatePreview();
    }
  }

  /// <summary>Whether the zoom fits <see cref="Columns"/> × <see cref="Rows"/> pages into the control. Default <see langword="true"/>; setting <see cref="Zoom"/> clears it.</summary>
  public bool AutoZoom {
    get => _autoZoom;
    set {
      if (_autoZoom == value)
        return;

      _autoZoom = value;
      _scroll = Point.Empty;
      this.Invalidate();
    }
  }

  /// <summary>
  /// The scale of a page: 1 shows it at its size on paper, 0.5 at half. Reads the fitted zoom while
  /// <see cref="AutoZoom"/> is set; writing turns <see cref="AutoZoom"/> off. Default 0.3.
  /// </summary>
  /// <exception cref="ArgumentOutOfRangeException">The value is zero, negative or not finite.</exception>
  public double Zoom {
    get => _autoZoom && this.FittedZoom() is { } fitted ? fitted : _zoom;
    set {
      if (!(value > 0) || !double.IsFinite(value))
        throw new ArgumentOutOfRangeException(nameof(value), value, "The zoom must be positive.");

      _zoom = value;
      _autoZoom = false;
      this.ClampScroll();
      this.Invalidate();
    }
  }

  /// <summary>How many pages side by side. Default 1.</summary>
  /// <exception cref="ArgumentOutOfRangeException">The value is less than 1.</exception>
  public int Columns {
    get => _columns;
    set {
      ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);
      _columns = value;
      this.ClampScroll();
      this.Invalidate();
    }
  }

  /// <summary>How many pages above one another. Default 1.</summary>
  /// <exception cref="ArgumentOutOfRangeException">The value is less than 1.</exception>
  public int Rows {
    get => _rows;
    set {
      ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);
      _rows = value;
      this.ClampScroll();
      this.Invalidate();
    }
  }

  /// <summary>The page shown first (top-left), counting from 0; kept within the document's pages once they are known.</summary>
  /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
  public int StartPage {
    get => _pages is { Count: > 0 } pages ? Math.Min(_startPage, pages.Count - 1) : _startPage;
    set {
      ArgumentOutOfRangeException.ThrowIfNegative(value);
      if (_pages is { Count: > 0 } pages)
        value = Math.Min(value, pages.Count - 1);

      if (_startPage == value)
        return;

      _startPage = value;
      this.Invalidate();
      this.OnStartPageChanged(EventArgs.Empty);
    }
  }

  /// <summary>How many pages the document has, running it if it has not run yet; 0 without a document.</summary>
  public int PageCount => this.EnsurePages()?.Count ?? 0;

  /// <summary>Runs the document again on the next paint — call it after the data it prints changed.</summary>
  public void InvalidatePreview() {
    _pages = null;
    _scroll = Point.Empty;
    this.Invalidate();
  }

  /// <inheritdoc/>
  protected override Size DefaultSize => new(300, 400);

  /// <inheritdoc/>
  protected override bool Focusable => true;

  /// <inheritdoc/>
  protected override bool IsInputKey(Keys keyData) => (keyData & Keys.KeyCode) is Keys.Up or Keys.Down or Keys.Left or Keys.Right
      or Keys.PageUp or Keys.PageDown or Keys.Home or Keys.End;

  /// <summary>Raises <see cref="StartPageChanged"/>.</summary>
  protected virtual void OnStartPageChanged(EventArgs e) => this.StartPageChanged?.Invoke(this, e);

  /// <inheritdoc/>
  protected override void OnPaint(PaintEventArgs e) {
    var g = e.Graphics;
    var theme = this.Theme;
    var client = new Rectangle(0, 0, this.Width, this.Height);
    g.FillRectangle(Workspace(theme.ControlBackground), client);
    var pages = this.EnsurePages();
    if (pages is not { Count: > 0 }) {
      g.DrawText(Strings.PrintPreviewEmpty, this.Font, theme.ControlText, client, ContentAlignment.MiddleCenter);
      return;
    }

    var layout = this.Measure(pages);
    var first = this.StartPage;
    var gap = this.LogicalToDevice(_Gap);
    var origin = this.ContentOrigin(layout);
    for (var row = 0; row < _rows; ++row)
      for (var column = 0; column < _columns; ++column) {
        var index = first + (row * _columns) + column;
        if (index >= pages.Count)
          return;

        var page = pages[index];
        var size = new Size((int)Math.Round(page.Bounds.Width * layout.Scale), (int)Math.Round(page.Bounds.Height * layout.Scale));
        var cellX = origin.X + gap + (column * (layout.Cell.Width + gap));
        var cellY = origin.Y + gap + (row * (layout.Cell.Height + gap));
        var sheet = new Rectangle(cellX + ((layout.Cell.Width - size.Width) / 2), cellY + ((layout.Cell.Height - size.Height) / 2), size.Width, size.Height);
        if (!sheet.IntersectsWith(e.ClipRectangle))
          continue;

        var shadow = this.LogicalToDevice(3);
        g.DrawShadow(sheet, 0, new Point(shadow, shadow), shadow * 2, Color.FromArgb(96, 0, 0, 0));
        g.FillRectangle(Color.White, sheet);
        g.PushClip(sheet);
        page.Render(g, layout.Scale, layout.Zoom, sheet.X, sheet.Y);
        g.PopClip();
        g.DrawRectangle(Color.FromArgb(255, 64, 64, 64), sheet);
      }
  }

  /// <inheritdoc/>
  protected override void OnMouseWheel(MouseEventArgs e) {
    var step = this.LogicalToDevice(48) * Math.Sign(e.Delta);
    if ((e.Modifiers & KeyModifiers.Shift) != 0)
      this.ScrollBy(-step, 0);
    else
      this.ScrollBy(0, -step);
  }

  /// <inheritdoc/>
  protected override void OnMouseDown(MouseEventArgs e) {
    if (e.Button != MouseButtons.Left)
      return;

    this.Focus();
    _dragging = true;
    _dragFrom = new Point(e.X, e.Y);
  }

  /// <inheritdoc/>
  protected override void OnMouseMove(MouseEventArgs e) {
    if (!_dragging)
      return;

    this.ScrollBy(_dragFrom.X - e.X, _dragFrom.Y - e.Y);
    _dragFrom = new Point(e.X, e.Y);
  }

  /// <inheritdoc/>
  protected override void OnMouseUp(MouseEventArgs e) => _dragging = false;

  /// <inheritdoc/>
  protected override void OnKeyDown(KeyEventArgs e) {
    var step = this.LogicalToDevice(48);
    var screenful = _rows * _columns;
    switch (e.KeyCode) {
      case Keys.Up: this.ScrollBy(0, -step); break;
      case Keys.Down: this.ScrollBy(0, step); break;
      case Keys.Left: this.ScrollBy(-step, 0); break;
      case Keys.Right: this.ScrollBy(step, 0); break;
      case Keys.PageUp: this.StartPage = Math.Max(0, this.StartPage - screenful); break;
      case Keys.PageDown: this.StartPage = this.StartPage + screenful < this.PageCount ? this.StartPage + screenful : this.StartPage; break;
      case Keys.Home: this.StartPage = 0; break;
      case Keys.End: this.StartPage = Math.Max(0, this.PageCount - 1); break;
      default: return;
    }

    e.Handled = true;
  }

  /// <summary>Called after the document ran and its pages are known (<see cref="PrintPreviewDialog"/> sizes its page box then).</summary>
  internal Action? PagesRendered { get; set; }

  /// <summary>How many pages are known without running the document: 0 until it ran.</summary>
  internal int RenderedPageCount => _pages?.Count ?? 0;

  /// <summary>The scroll offset, in device pixels; 0, 0 while the pages fit.</summary>
  internal Point ScrollPosition => _scroll;

  /// <summary>The cached pages, running the document when there are none.</summary>
  private List<PageRecording>? EnsurePages() {
    if (_pages is null && _document is { } document) {
      _pages = document.RenderPreview(this.Backend);
      if (_startPage >= _pages.Count && _pages.Count > 0) {
        _startPage = _pages.Count - 1;
        this.OnStartPageChanged(EventArgs.Empty);
      }

      this.PagesRendered?.Invoke();
    }

    return _pages;
  }

  /// <summary>Screen units per page unit at zoom 1, as the backend draws text, so text and the page scale alike.</summary>
  private double UnitScale => PageUnits.ScreenUnitsPerInch(this.Backend) / 100;

  /// <summary>The scale, the zoom, the size of one page cell and of all the cells with their gaps.</summary>
  private readonly record struct PageLayout(double Zoom, double Scale, Size Cell, Size Content);

  private PageLayout Measure(List<PageRecording> pages) {
    var zoom = _autoZoom && this.FittedZoom(pages) is { } fitted ? fitted : _zoom;
    var scale = zoom * this.UnitScale;
    var largest = Largest(pages, this.StartPage, _rows * _columns);
    var cell = new Size((int)Math.Round(largest.Width * scale), (int)Math.Round(largest.Height * scale));
    var gap = this.LogicalToDevice(_Gap);
    return new(zoom, scale, cell, new Size((cell.Width * _columns) + (gap * (_columns + 1)), (cell.Height * _rows) + (gap * (_rows + 1))));
  }

  /// <summary>The zoom that fits the shown pages into the control, or <see langword="null"/> before there are pages and a size.</summary>
  private double? FittedZoom(List<PageRecording>? pages = null) {
    pages ??= _pages;
    if (pages is not { Count: > 0 } || this.Width <= 0 || this.Height <= 0)
      return null;

    var largest = Largest(pages, this.StartPage, _rows * _columns);
    var gap = this.LogicalToDevice(_Gap);
    var width = (this.Width - (gap * (_columns + 1))) / (double)(_columns * largest.Width * this.UnitScale);
    var height = (this.Height - (gap * (_rows + 1))) / (double)(_rows * largest.Height * this.UnitScale);
    var zoom = Math.Min(width, height);
    return zoom > 0.01 ? zoom : 0.01;
  }

  /// <summary>The largest page among <paramref name="count"/> from <paramref name="first"/> on, in page units.</summary>
  private static Size Largest(List<PageRecording> pages, int first, int count) {
    var size = Size.Empty;
    for (var i = Math.Max(0, first); i < pages.Count && i < first + count; ++i) {
      var b = pages[i].Bounds;
      size = new Size(Math.Max(size.Width, b.Width), Math.Max(size.Height, b.Height));
    }

    return size.Width > 0 && size.Height > 0 ? size : new Size(850, 1100);
  }

  /// <summary>Where the cells start: centred while they fit, scrolled otherwise.</summary>
  private Point ContentOrigin(PageLayout layout) => new(
      layout.Content.Width <= this.Width ? (this.Width - layout.Content.Width) / 2 : -_scroll.X,
      layout.Content.Height <= this.Height ? (this.Height - layout.Content.Height) / 2 : -_scroll.Y);

  private void ScrollBy(int dx, int dy) {
    var before = _scroll;
    _scroll = new Point(_scroll.X + dx, _scroll.Y + dy);
    this.ClampScroll();
    if (_scroll != before)
      this.Invalidate();
  }

  private void ClampScroll() {
    if (_pages is not { Count: > 0 } pages) {
      _scroll = Point.Empty;
      return;
    }

    var content = this.Measure(pages).Content;
    _scroll = new Point(Math.Clamp(_scroll.X, 0, Math.Max(0, content.Width - this.Width)), Math.Clamp(_scroll.Y, 0, Math.Max(0, content.Height - this.Height)));
  }

  /// <summary>The workspace behind the pages: the control colour, a fifth darker (lighter on a dark theme).</summary>
  private static Color Workspace(Color control) {
    var dark = (control.R + control.G + control.B) / 3 < 128;
    static int Shift(int channel, bool dark) => dark ? Math.Min(255, channel + 24) : channel * 4 / 5;
    return Color.FromArgb(255, Shift(control.R, dark), Shift(control.G, dark), Shift(control.B, dark));
  }
}
