using System.Drawing;
using Hawkynt.NativeForms.Drawing;
using SystemColors = Hawkynt.NativeForms.WinForms.Drawing.SystemColors;

namespace Hawkynt.NativeForms.WinForms;

// The caption, the grid's own style, scrolling, hit testing and the navigation members that do nothing (#1135).
public partial class DataGrid {
  // ---- caption

  private string _captionText = string.Empty;
  private Color _captionBackColor;
  private Color _captionForeColor;
  private Font? _captionFont;
  private bool _captionVisible = true;

  /// <summary>The height of the caption, 0 while it is hidden.</summary>
  private int CaptionHeight => _captionVisible ? this.LineHeight(this.CaptionFont) + this.LogicalToDevice(6) : 0;

  /// <summary>The text above the column headers.</summary>
  public string CaptionText {
    get => _captionText;
    set {
      _captionText = value ?? string.Empty;
      this.Invalidate();
    }
  }

  /// <summary>Whether the caption shows; it does until it is switched off.</summary>
  public bool CaptionVisible {
    get => _captionVisible;
    set {
      if (_captionVisible == value)
        return;
      _captionVisible = value;
      this.ApplyStyle();
      this.OnCaptionVisibleChanged(EventArgs.Empty);
    }
  }

  /// <summary>The background of the caption: the colour of an active window's title until it is set.</summary>
  public Color CaptionBackColor {
    get => _captionBackColor.IsEmpty ? SystemColors.ActiveCaption : _captionBackColor;
    set {
      _captionBackColor = value;
      this.Invalidate();
    }
  }

  /// <summary>The text colour of the caption: that of an active window's title until it is set.</summary>
  public Color CaptionForeColor {
    get => _captionForeColor.IsEmpty ? SystemColors.ActiveCaptionText : _captionForeColor;
    set {
      _captionForeColor = value;
      this.Invalidate();
    }
  }

  /// <summary>The font of the caption: the grid's in bold until it is set.</summary>
  public Font CaptionFont {
    get => _captionFont ?? this.Font.WithStyle(FontStyle.Bold);
    set {
      _captionFont = value;
      this.ApplyStyle();
    }
  }

  /// <summary>Takes <see cref="CaptionBackColor"/> back to its default.</summary>
  public void ResetCaptionBackColor() => this.CaptionBackColor = Color.Empty;

  /// <summary>Takes <see cref="CaptionForeColor"/> back to its default.</summary>
  public void ResetCaptionForeColor() => this.CaptionForeColor = Color.Empty;

  /// <summary>Takes <see cref="CaptionFont"/> back to the grid's font in bold.</summary>
  public void ResetCaptionFont() {
    _captionFont = null;
    this.ApplyStyle();
  }

  /// <summary>Raised after <see cref="CaptionVisible"/> changed.</summary>
  public event EventHandler? CaptionVisibleChanged;

  /// <summary>Raises <see cref="CaptionVisibleChanged"/>.</summary>
  protected virtual void OnCaptionVisibleChanged(EventArgs e) => this.CaptionVisibleChanged?.Invoke(this, e);

  /// <inheritdoc/>
  protected override void OnFontChanged(EventArgs e) {
    base.OnFontChanged(e);
    this.ApplyStyle();
  }

  // ---- the style of tables without one

  /// <summary>Whether a click on a column's header sorts a table without a style of its own.</summary>
  public bool AllowSorting { get => _own.AllowSorting; set => _own.AllowSorting = value; }

  /// <summary>The background of every second row.</summary>
  public Color AlternatingBackColor { get => _own.AlternatingBackColor; set => _own.AlternatingBackColor = value; }

  /// <summary>Takes <see cref="AlternatingBackColor"/> back to its default.</summary>
  public void ResetAlternatingBackColor() => _own.ResetAlternatingBackColor();

  /// <summary>The background of the rows.</summary>
  public new Color BackColor { get => _own.BackColor; set => _own.BackColor = value; }

  /// <summary>Takes <see cref="BackColor"/> back to its default.</summary>
  public new void ResetBackColor() => _own.ResetBackColor();

  /// <summary>The text colour of the rows.</summary>
  public new Color ForeColor { get => _own.ForeColor; set => _own.ForeColor = value; }

  /// <summary>Takes <see cref="ForeColor"/> back to its default.</summary>
  public new void ResetForeColor() => _own.ResetForeColor();

  /// <summary>Whether the columns have headers.</summary>
  public bool ColumnHeadersVisible { get => _own.ColumnHeadersVisible; set => _own.ColumnHeadersVisible = value; }

  /// <summary>The colour of the lines between the cells.</summary>
  public Color GridLineColor { get => _own.GridLineColor; set => _own.GridLineColor = value; }

  /// <summary>Takes <see cref="GridLineColor"/> back to its default.</summary>
  public void ResetGridLineColor() => _own.ResetGridLineColor();

  /// <summary>Whether lines are drawn between the cells.</summary>
  public DataGridLineStyle GridLineStyle { get => _own.GridLineStyle; set => _own.GridLineStyle = value; }

  /// <summary>The background of the headers.</summary>
  public Color HeaderBackColor { get => _own.HeaderBackColor; set => _own.HeaderBackColor = value; }

  /// <summary>Takes <see cref="HeaderBackColor"/> back to its default.</summary>
  public void ResetHeaderBackColor() => _own.ResetHeaderBackColor();

  /// <summary>The text colour of the headers.</summary>
  public Color HeaderForeColor { get => _own.HeaderForeColor; set => _own.HeaderForeColor = value; }

  /// <summary>Takes <see cref="HeaderForeColor"/> back to its default.</summary>
  public void ResetHeaderForeColor() => _own.ResetHeaderForeColor();

  /// <summary>The font of the headers; the grid's until it is set.</summary>
  public Font HeaderFont { get => _own.HeaderFont; set => _own.HeaderFont = value; }

  /// <summary>Takes <see cref="HeaderFont"/> back to the grid's font.</summary>
  public void ResetHeaderFont() => _own.ResetHeaderFont();

  /// <summary>The width of the columns that set none.</summary>
  public int PreferredColumnWidth { get => _own.PreferredColumnWidth; set => _own.PreferredColumnWidth = value; }

  /// <summary>The height of the rows; the font's height plus 3 until it is set.</summary>
  public int PreferredRowHeight { get => _own.PreferredRowHeight; set => _own.PreferredRowHeight = value; }

  /// <summary>Whether the rows have headers.</summary>
  public bool RowHeadersVisible { get => _own.RowHeadersVisible; set => _own.RowHeadersVisible = value; }

  /// <summary>The width of the row headers.</summary>
  public new int RowHeaderWidth { get => _own.RowHeaderWidth; set => _own.RowHeaderWidth = value; }

  /// <summary>The background of the selected rows.</summary>
  public Color SelectionBackColor { get => _own.SelectionBackColor; set => _own.SelectionBackColor = value; }

  /// <summary>Takes <see cref="SelectionBackColor"/> back to its default.</summary>
  public void ResetSelectionBackColor() => _own.ResetSelectionBackColor();

  /// <summary>The text colour of the selected rows.</summary>
  public Color SelectionForeColor { get => _own.SelectionForeColor; set => _own.SelectionForeColor = value; }

  /// <summary>Takes <see cref="SelectionForeColor"/> back to its default.</summary>
  public void ResetSelectionForeColor() => _own.ResetSelectionForeColor();

  // ---- scrolling

  private VScrollBar? _vertical;
  private HScrollBar? _horizontal;
  private bool _scrolling;

  /// <summary>Raised after the grid scrolled.</summary>
  public new event EventHandler? Scroll;

  /// <summary>Raises <see cref="Scroll"/>.</summary>
  protected void OnScroll(EventArgs e) => this.Scroll?.Invoke(this, e);

  /// <summary>The vertical scroll position as a scroll bar: rows, with a page of those shown. The grid draws its own bar; this one is not on the screen.</summary>
  protected ScrollBar VertScrollBar {
    get {
      if (_vertical is null) {
        _vertical = new();
        this.Mirror(_vertical);
        _vertical.ValueChanged += (_, _) => this.MoveTo(ScrollOrientation.VerticalScroll, _vertical.Value);
      } else
        this.Mirror(_vertical);
      return _vertical;
    }
  }

  /// <summary>The horizontal scroll position as a scroll bar, in pixels. The grid draws its own bar; this one is not on the screen.</summary>
  protected ScrollBar HorizScrollBar {
    get {
      if (_horizontal is null) {
        _horizontal = new();
        this.Mirror(_horizontal);
        _horizontal.ValueChanged += (_, _) => this.MoveTo(ScrollOrientation.HorizontalScroll, _horizontal.Value);
      } else
        this.Mirror(_horizontal);
      return _horizontal;
    }
  }

  private void Mirror(ScrollBar bar) {
    var was = _scrolling;
    _scrolling = true;
    var size = this.Theme.ScrollBarSize;
    if (ReferenceEquals(bar, _vertical)) {
      bar.Maximum = Math.Max(0, this.Items.Count - 1);
      bar.LargeChange = Math.Max(1, this.VisibleRowCount);
      bar.Value = this.TopRow;
      bar.Bounds = new(this.Width - size, 0, size, this.Height);
      bar.Visible = this.IsVerticalScrollBarVisible;
    } else {
      var width = 0;
      foreach (var column in _columns)
        width += column.Column.Width;
      bar.Maximum = Math.Max(0, width - 1);
      bar.LargeChange = Math.Max(1, this.Width - (this.ShowRowHeaders ? base.RowHeaderWidth : 0) - (this.IsVerticalScrollBarVisible ? size : 0));
      bar.Value = this.HorizontalOffset;
      bar.Bounds = new(0, this.Height - size, this.Width, size);
      bar.Visible = this.IsHorizontalScrollBarVisible;
    }

    _scrolling = was;
  }

  private void Scrolled(object? sender, ScrollEventArgs e) {
    if (_scrolling)
      return;
    this.Report(e);
  }

  private void MoveTo(ScrollOrientation orientation, int value) {
    if (_scrolling)
      return;
    var old = orientation == ScrollOrientation.VerticalScroll ? this.TopRow : this.HorizontalOffset;
    this.Report(new(ScrollEventType.ThumbPosition, old, value, orientation));
  }

  private void Report(ScrollEventArgs e) {
    if (e.ScrollOrientation == ScrollOrientation.VerticalScroll)
      this.GridVScrolled(this, e);
    else
      this.GridHScrolled(this, e);
  }

  /// <summary>Scrolls the rows to <see cref="ScrollEventArgs.NewValue"/> and reports it.</summary>
  protected virtual void GridVScrolled(object? sender, ScrollEventArgs se) {
    ArgumentNullException.ThrowIfNull(se);
    this.ScrollTo(() => this.TopRow = se.NewValue);
  }

  /// <summary>Scrolls the columns to <see cref="ScrollEventArgs.NewValue"/> and reports it.</summary>
  protected virtual void GridHScrolled(object? sender, ScrollEventArgs se) {
    ArgumentNullException.ThrowIfNull(se);
    this.ScrollTo(() => this.HorizontalOffset = se.NewValue);
  }

  private void ScrollTo(Action scroll) {
    this.EndSession(abort: false);
    _scrolling = true;
    try {
      scroll();
    } finally {
      _scrolling = false;
    }

    this.OnScroll(EventArgs.Empty);
  }

  // ---- places

  /// <summary>The first column shown, even in part.</summary>
  public int FirstVisibleColumn => Math.Max(0, this.FirstDisplayedScrollingColumnIndex);

  /// <summary>How many rows show, even in part.</summary>
  public new int VisibleRowCount => this.DisplayedRowCount(true);

  /// <summary>How many columns show, even in part.</summary>
  public int VisibleColumnCount => this.DisplayedColumnCount(true);

  /// <summary>The bounds of a cell.</summary>
  public Rectangle GetCellBounds(DataGridCell dgc) => this.GetCellBounds(dgc.RowNumber, dgc.ColumnNumber);

  /// <summary>The bounds of the current cell.</summary>
  public Rectangle GetCurrentCellBounds() => this.GetCellBounds(this.CurrentCell);

  /// <summary>What is at a point of the grid.</summary>
  public new HitTestInfo HitTest(int x, int y) {
    if (y >= 0 && y < this.CaptionHeight && x >= 0 && x < this.Width)
      return new(HitTestType.Caption, -1, -1);

    var hit = base.HitTest(x, y);
    return hit.Type switch {
      DataGridViewHitTestType.Cell => new(HitTestType.Cell, hit.RowIndex, hit.ColumnIndex),
      DataGridViewHitTestType.ColumnHeader => new(HitTestType.ColumnHeader, -1, hit.ColumnIndex),
      DataGridViewHitTestType.RowHeader => new(HitTestType.RowHeader, hit.RowIndex, -1),
      _ => HitTestInfo.Nowhere,
    };
  }

  /// <summary>What is at a point of the grid.</summary>
  public HitTestInfo HitTest(Point position) => this.HitTest(position.X, position.Y);

  /// <summary>The parts of a grid a point can lie on.</summary>
  [Flags]
  public enum HitTestType {
    /// <summary>None of them.</summary>
    None = 0,

    /// <summary>A cell.</summary>
    Cell = 1,

    /// <summary>A column's header.</summary>
    ColumnHeader = 2,

    /// <summary>A row's header.</summary>
    RowHeader = 4,

    /// <summary>The line between two column headers; the grid reports the header.</summary>
    ColumnResize = 8,

    /// <summary>The line between two row headers; the grid reports the header.</summary>
    RowResize = 16,

    /// <summary>The caption.</summary>
    Caption = 32,

    /// <summary>The parent rows, which the grid does not show.</summary>
    ParentRows = 64,
  }

  /// <summary>What <see cref="HitTest(int, int)"/> found.</summary>
  public new sealed class HitTestInfo : IEquatable<HitTestInfo> {
    /// <summary>The result for a point on none of the grid's parts.</summary>
    public static readonly HitTestInfo Nowhere = new(HitTestType.None, -1, -1);

    internal HitTestInfo(HitTestType type, int row, int column) => (this.Type, this.Row, this.Column) = (type, row, column);

    /// <summary>The part the point lies on.</summary>
    public HitTestType Type { get; }

    /// <summary>The row there, or -1.</summary>
    public int Row { get; }

    /// <summary>The column there, or -1.</summary>
    public int Column { get; }

    /// <inheritdoc/>
    public bool Equals(HitTestInfo? other) => other is not null && this.Type == other.Type && this.Row == other.Row && this.Column == other.Column;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => this.Equals(obj as HitTestInfo);

    /// <inheritdoc/>
    public override int GetHashCode() => (int)this.Type + (this.Row << 8) + (this.Column << 16);

    /// <inheritdoc/>
    public override string ToString() => $"{{ {this.Type},{this.Row},{this.Column}}}";
  }

  /// <summary>Raised when a row's header is clicked.</summary>
  public event EventHandler? RowHeaderClick;

  /// <summary>Raises <see cref="RowHeaderClick"/>.</summary>
  protected void OnRowHeaderClick(EventArgs e) => this.RowHeaderClick?.Invoke(this, e);

  /// <inheritdoc/>
  protected override void OnMouseDown(MouseEventArgs e) {
    ArgumentNullException.ThrowIfNull(e);
    if (e.Y < this.CaptionHeight)
      return;

    base.OnMouseDown(e);
    if (e.Button == MouseButtons.Left && base.HitTest(e.X, e.Y).Type == DataGridViewHitTestType.RowHeader)
      this.OnRowHeaderClick(EventArgs.Empty);
  }

  /// <inheritdoc/>
  protected override void OnMouseUp(MouseEventArgs e) {
    ArgumentNullException.ThrowIfNull(e);
    // A drag that ends over the caption ends still.
    base.OnMouseUp(e.Y < this.CaptionHeight ? new(e.Button, e.X, int.MinValue / 2, e.Delta, e.Modifiers) : e);
  }

  // ---- related rows, which the grid does not show

  /// <summary>Whether the user could navigate to related rows; the grid shows none.</summary>
  public bool AllowNavigation {
    get => field;
    set {
      if (field == value)
        return;
      field = value;
      this.OnAllowNavigationChanged(EventArgs.Empty);
    }
  } = true;

  /// <summary>Whether the original drew itself flat; the grid is drawn in the theme.</summary>
  public bool FlatMode {
    get => field;
    set {
      if (field == value)
        return;
      field = value;
      this.OnFlatModeChanged(EventArgs.Empty);
    }
  }

  /// <summary>Whether parent rows would show; the grid has none.</summary>
  public bool ParentRowsVisible {
    get => field;
    set {
      if (field == value)
        return;
      field = value;
      this.OnParentRowsVisibleChanged(EventArgs.Empty);
    }
  } = true;

  /// <summary>What parent rows would be labelled with; the grid has none.</summary>
  public DataGridParentRowsLabelStyle ParentRowsLabelStyle {
    get => field;
    set {
      if (field == value)
        return;
      field = value;
      this.OnParentRowsLabelStyleChanged(EventArgs.Empty);
    }
  } = DataGridParentRowsLabelStyle.Both;

  /// <summary>The background of parent rows, which the grid does not show.</summary>
  public Color ParentRowsBackColor { get; set; } = SystemColors.Control;

  /// <summary>The text colour of parent rows, which the grid does not show.</summary>
  public Color ParentRowsForeColor { get; set; } = SystemColors.WindowText;

  /// <summary>The colour of the links to related rows, which the grid does not show.</summary>
  public Color LinkColor { get => _own.LinkColor; set => _own.LinkColor = value; }

  /// <summary>Takes <see cref="LinkColor"/> back to its default.</summary>
  public void ResetLinkColor() => _own.ResetLinkColor();

  /// <summary>The colour of a link under the pointer; the grid shows none.</summary>
  public Color LinkHoverColor { get => _own.LinkHoverColor; set => _own.LinkHoverColor = value; }

  /// <summary>Takes <see cref="LinkHoverColor"/> back to its default.</summary>
  public void ResetLinkHoverColor() => _own.ResetLinkHoverColor();

  /// <summary>Does nothing: the grid shows no related rows.</summary>
  public void Expand(int row) { }

  /// <summary>Does nothing: the grid shows no related rows.</summary>
  public void Collapse(int row) { }

  /// <summary>Always <see langword="false"/>: the grid shows no related rows.</summary>
  public bool IsExpanded(int rowNumber) => false;

  /// <summary>Does nothing: the grid shows no related rows.</summary>
  public void NavigateTo(int rowNumber, string relationName) { }

  /// <summary>Does nothing: the grid shows no related rows.</summary>
  public void NavigateBack() { }

  /// <summary>Raised after <see cref="AllowNavigation"/> changed.</summary>
  public event EventHandler? AllowNavigationChanged;

  /// <summary>Raised after <see cref="FlatMode"/> changed.</summary>
  public event EventHandler? FlatModeChanged;

  /// <summary>Raised after <see cref="ParentRowsVisible"/> changed.</summary>
  public event EventHandler? ParentRowsVisibleChanged;

  /// <summary>Raised after <see cref="ParentRowsLabelStyle"/> changed.</summary>
  public event EventHandler? ParentRowsLabelStyleChanged;

  /// <summary>Never raised by the grid, which does not navigate.</summary>
  public event NavigateEventHandler? Navigate;

  /// <summary>Never raised by the grid, which has no back button.</summary>
  public event EventHandler? BackButtonClick;

  /// <summary>Never raised by the grid, which has no parent rows.</summary>
  public event EventHandler? ShowParentDetailsButtonClick;

  /// <summary>Raises <see cref="AllowNavigationChanged"/>.</summary>
  protected virtual void OnAllowNavigationChanged(EventArgs e) => this.AllowNavigationChanged?.Invoke(this, e);

  /// <summary>Raises <see cref="FlatModeChanged"/>.</summary>
  protected virtual void OnFlatModeChanged(EventArgs e) => this.FlatModeChanged?.Invoke(this, e);

  /// <summary>Raises <see cref="ParentRowsVisibleChanged"/>.</summary>
  protected virtual void OnParentRowsVisibleChanged(EventArgs e) => this.ParentRowsVisibleChanged?.Invoke(this, e);

  /// <summary>Raises <see cref="ParentRowsLabelStyleChanged"/>.</summary>
  protected virtual void OnParentRowsLabelStyleChanged(EventArgs e) => this.ParentRowsLabelStyleChanged?.Invoke(this, e);

  /// <summary>Raises <see cref="Navigate"/>; the grid does not call it.</summary>
  protected void OnNavigate(NavigateEventArgs e) => this.Navigate?.Invoke(this, e);

  /// <summary>Raises <see cref="BackButtonClick"/>; the grid does not call it.</summary>
  protected void OnBackButtonClicked(object? sender, EventArgs e) => this.BackButtonClick?.Invoke(sender, e);

  /// <summary>Raises <see cref="ShowParentDetailsButtonClick"/>; the grid does not call it.</summary>
  protected void OnShowParentDetailsButtonClicked(object? sender, EventArgs e) => this.ShowParentDetailsButtonClick?.Invoke(sender, e);
}

/// <summary>Which way a grid navigated, as <c>System.Windows.Forms.NavigateEventArgs</c> (#1135).</summary>
public class NavigateEventArgs(bool isForward) : EventArgs {
  /// <summary>Whether it went to related rows rather than back.</summary>
  public bool Forward => isForward;
}

/// <summary>Handles a grid's navigation, as <c>System.Windows.Forms.NavigateEventHandler</c> (#1135).</summary>
public delegate void NavigateEventHandler(object? sender, NavigateEventArgs ne);
