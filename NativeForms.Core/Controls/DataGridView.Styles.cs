using System.Drawing;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Backends;

namespace Hawkynt.NativeForms;

// Cell styles, header styles and the grid's own appearance (#448). Everything lives in one lazily
// created part, so a grid that keeps the defaults pays a single null reference for all of it.
public partial class DataGridView {
  /// <summary>The appearance settings and their events, created on the first write.</summary>
  private sealed class StyleState {
    public DataGridViewCellStyle Default;
    public DataGridViewCellStyle Alternating;
    public DataGridViewCellStyle Rows;
    public DataGridViewCellStyle ColumnHeader;
    public DataGridViewCellStyle RowHeader;
    public DataGridViewRowTemplate? Template;
    public Func<object?, DataGridViewCellStyle>? RowStyleSelector;
    public Color BackgroundColor;
    public Color GridColor;
    public BorderStyle BorderStyle = BorderStyle.FixedSingle;
    public DataGridViewCellBorderStyle CellBorderStyle = DataGridViewCellBorderStyle.Single;
    public DataGridViewHeaderBorderStyle ColumnHeaderBorderStyle = DataGridViewHeaderBorderStyle.Raised;
    public DataGridViewHeaderBorderStyle RowHeaderBorderStyle = DataGridViewHeaderBorderStyle.Raised;
    public bool EnableHeadersVisualStyles = true;
    public DataGridViewColumnHeadersHeightSizeMode ColumnHeaderHeightSizeMode;
    public DataGridViewRowHeadersWidthSizeMode RowHeaderWidthSizeMode;

    // The header row height AutoSize measured at the last paint; 0 before the first.
    public int AutoHeaderHeight;

    // The model → display map of the current sort, built when an alternating style formats text.
    public int[]? InverseSortMap;

    // A header edge being dragged: 1 the column-header row's bottom edge, 2 the row headers' right edge.
    public int HeaderDrag;
    public int HeaderDragStart;
    public int HeaderDragStartSize;

    public EventHandler? DefaultCellStyleChanged;
    public EventHandler? AlternatingRowsDefaultCellStyleChanged;
    public EventHandler? RowsDefaultCellStyleChanged;
    public EventHandler? ColumnHeaderDefaultCellStyleChanged;
    public EventHandler? RowHeaderDefaultCellStyleChanged;
    public EventHandler? BackgroundColorChanged;
    public EventHandler? GridColorChanged;
    public EventHandler? BorderStyleChanged;
    public EventHandler? CellBorderStyleChanged;
    public EventHandler? ColumnHeaderBorderStyleChanged;
    public EventHandler? RowHeaderBorderStyleChanged;
    public EventHandler? ColumnHeaderHeightChanged;
    public EventHandler? ColumnHeaderHeightSizeModeChanged;
    public EventHandler? RowHeaderWidthChanged;
    public EventHandler? RowHeaderWidthSizeModeChanged;
  }

  private StyleState? _styles;

  private StyleState Styles => _styles ??= new();

  /// <summary>The width a row header needs for its marker, before the row-header style's padding.</summary>
  private const int _RowMarkerZone = 16;

  /// <summary>
  /// The grid level of the cell-style chain: what every cell inherits when nothing closer sets a member.
  /// Unset members fall back to the theme (field background, control text, selection colours), the grid's
  /// <see cref="Control.Font"/> and the column's own <see cref="DataGridViewColumn.Alignment"/> and
  /// <see cref="DataGridViewColumn.WrapText"/>.
  /// </summary>
  public DataGridViewCellStyle DefaultCellStyle {
    get => _styles?.Default ?? default;
    set => this.SetStyle(ref this.Styles.Default, value, _styles!.DefaultCellStyleChanged);
  }

  /// <summary>
  /// The style of the odd rows in display order (the second, fourth, …), above
  /// <see cref="RowsDefaultCellStyle"/> on those rows. Its <see cref="DataGridViewCellStyle.BackColor"/>
  /// stripes the rows whether or not <see cref="AlternatingRows"/> is on.
  /// </summary>
  public DataGridViewCellStyle AlternatingRowsDefaultCellStyle {
    get => _styles?.Alternating ?? default;
    set => this.SetStyle(ref this.Styles.Alternating, value, _styles!.AlternatingRowsDefaultCellStyleChanged);
  }

  /// <summary>The style of every row, below the row's own style and above the column's.</summary>
  public DataGridViewCellStyle RowsDefaultCellStyle {
    get => _styles?.Rows ?? default;
    set => this.SetStyle(ref this.Styles.Rows, value, _styles!.RowsDefaultCellStyleChanged);
  }

  /// <summary>
  /// The style of the column-header cells. Its colours apply while <see cref="EnableHeadersVisualStyles"/>
  /// is off; its font, alignment, padding and wrap mode always do. Unset members fall back to
  /// <see cref="DefaultCellStyle"/>'s font, the column's alignment and the theme's header colours.
  /// </summary>
  public DataGridViewCellStyle ColumnHeaderDefaultCellStyle {
    get => _styles?.ColumnHeader ?? default;
    set => this.SetStyle(ref this.Styles.ColumnHeader, value, _styles!.ColumnHeaderDefaultCellStyleChanged, header: true);
  }

  /// <summary>
  /// The style of the row-header cells: background, marker colour and, for the selected row, the selection
  /// colours, while <see cref="EnableHeadersVisualStyles"/> is off; the padding always widens an
  /// automatically sized row-header column.
  /// </summary>
  public DataGridViewCellStyle RowHeaderDefaultCellStyle {
    get => _styles?.RowHeader ?? default;
    set => this.SetStyle(ref this.Styles.RowHeader, value, _styles!.RowHeaderDefaultCellStyleChanged);
  }

  /// <summary>
  /// The row level of the cell-style chain per row item, the counterpart of a WinForms row's
  /// <c>DefaultCellStyle</c>; <see langword="null"/> sets nothing. Runs on the paint path, so return a
  /// shared style rather than build one.
  /// </summary>
  public Func<object?, DataGridViewCellStyle>? RowStyleSelector {
    get => _styles?.RowStyleSelector;
    set {
      if (value == _styles?.RowStyleSelector)
        return;
      this.Styles.RowStyleSelector = value;
      this.InvalidateDisplayText();
      this.Invalidate();
    }
  }

  /// <summary>What every row starts from: <see cref="DataGridViewRowTemplate.Height"/> is
  /// <see cref="RowHeight"/>, and its style applies to every row.</summary>
  public DataGridViewRowTemplate RowTemplate {
    get => this.Styles.Template ??= new(this);
    set {
      ArgumentNullException.ThrowIfNull(value);
      var styles = this.Styles;
      if (ReferenceEquals(styles.Template, value))
        return;
      if (styles.Template is { } old)
        old.Owner = null;
      styles.Template = value;
      value.Owner = this;
      this.OnRowTemplateStyleChanged();
    }
  }

  internal void OnRowTemplateStyleChanged() {
    this.InvalidateDisplayText();
    this.Invalidate();
  }

  /// <summary>The colour of the area no row covers — below the last row and right of the last column — or
  /// <see cref="Color.Empty"/> (the default) for the theme's <see cref="ITheme.Border"/>, the 3-D shadow
  /// colour WinForms paints there (<c>SystemColors.ControlDark</c>).</summary>
  public Color BackgroundColor {
    get => _styles is { BackgroundColor.IsEmpty: false } s ? s.BackgroundColor : this.Theme.Border;
    set => this.SetAppearance(ref this.Styles.BackgroundColor, value, _styles!.BackgroundColorChanged);
  }

  /// <summary>The colour of the lines between cells and headers, or <see cref="Color.Empty"/> (the default) for
  /// the theme's <see cref="ITheme.WindowFrame"/>, as in WinForms (<c>SystemColors.WindowFrame</c>).</summary>
  public Color GridColor {
    get => _styles is { GridColor.IsEmpty: false } s ? s.GridColor : this.Theme.WindowFrame;
    set => this.SetAppearance(ref this.Styles.GridColor, value, _styles!.GridColorChanged);
  }

  /// <summary>The frame around the grid. Defaults to <see cref="NativeForms.BorderStyle.FixedSingle"/>.</summary>
  public BorderStyle BorderStyle {
    get => _styles?.BorderStyle ?? BorderStyle.FixedSingle;
    set => this.SetAppearance(ref this.Styles.BorderStyle, value, _styles!.BorderStyleChanged);
  }

  /// <summary>Which lines are drawn between cells. Defaults to <see cref="DataGridViewCellBorderStyle.Single"/>;
  /// <see cref="ShowGridLines"/> is the same setting as a switch.</summary>
  public DataGridViewCellBorderStyle CellBorderStyle {
    get => _styles?.CellBorderStyle ?? DataGridViewCellBorderStyle.Single;
    set => this.SetAppearance(ref this.Styles.CellBorderStyle, value, _styles!.CellBorderStyleChanged);
  }

  /// <summary>The edge of the column-header cells while <see cref="EnableHeadersVisualStyles"/> is off.
  /// Defaults to <see cref="DataGridViewHeaderBorderStyle.Raised"/>.</summary>
  public DataGridViewHeaderBorderStyle ColumnHeaderBorderStyle {
    get => _styles?.ColumnHeaderBorderStyle ?? DataGridViewHeaderBorderStyle.Raised;
    set => this.SetAppearance(ref this.Styles.ColumnHeaderBorderStyle, value, _styles!.ColumnHeaderBorderStyleChanged);
  }

  /// <summary>The edge of the row-header cells while <see cref="EnableHeadersVisualStyles"/> is off.
  /// Defaults to <see cref="DataGridViewHeaderBorderStyle.Raised"/>.</summary>
  public DataGridViewHeaderBorderStyle RowHeaderBorderStyle {
    get => _styles?.RowHeaderBorderStyle ?? DataGridViewHeaderBorderStyle.Raised;
    set => this.SetAppearance(ref this.Styles.RowHeaderBorderStyle, value, _styles!.RowHeaderBorderStyleChanged);
  }

  /// <summary>
  /// Whether the headers are drawn as the platform draws them (its header part, the theme's header colours),
  /// ignoring the header styles' colours and border styles. Defaults to <see langword="true"/>; switch it off
  /// to colour the headers yourself.
  /// </summary>
  public bool EnableHeadersVisualStyles {
    get => _styles?.EnableHeadersVisualStyles ?? true;
    set {
      if (value == this.EnableHeadersVisualStyles)
        return;
      this.Styles.EnableHeadersVisualStyles = value;
      this.Invalidate();
    }
  }

  /// <summary>How <see cref="ColumnHeaderHeight"/> is decided. Defaults to
  /// <see cref="DataGridViewColumnHeadersHeightSizeMode.EnableResizing"/>.</summary>
  public DataGridViewColumnHeadersHeightSizeMode ColumnHeaderHeightSizeMode {
    get => _styles?.ColumnHeaderHeightSizeMode ?? DataGridViewColumnHeadersHeightSizeMode.EnableResizing;
    set {
      if (!this.SetAppearance(ref this.Styles.ColumnHeaderHeightSizeMode, value, _styles!.ColumnHeaderHeightSizeModeChanged))
        return;
      _styles.AutoHeaderHeight = 0;
      this.ClampScroll();
    }
  }

  /// <summary>How <see cref="RowHeaderWidth"/> is decided. Defaults to
  /// <see cref="DataGridViewRowHeadersWidthSizeMode.EnableResizing"/>.</summary>
  public DataGridViewRowHeadersWidthSizeMode RowHeaderWidthSizeMode {
    get => _styles?.RowHeaderWidthSizeMode ?? DataGridViewRowHeadersWidthSizeMode.EnableResizing;
    set => this.SetAppearance(ref this.Styles.RowHeaderWidthSizeMode, value, _styles!.RowHeaderWidthSizeModeChanged);
  }

  /// <summary>Raised after <see cref="DefaultCellStyle"/> changed.</summary>
  public event EventHandler? DefaultCellStyleChanged {
    add => this.Styles.DefaultCellStyleChanged += value;
    remove { if (_styles is { } s) s.DefaultCellStyleChanged -= value; }
  }

  /// <summary>Raised after <see cref="AlternatingRowsDefaultCellStyle"/> changed.</summary>
  public event EventHandler? AlternatingRowsDefaultCellStyleChanged {
    add => this.Styles.AlternatingRowsDefaultCellStyleChanged += value;
    remove { if (_styles is { } s) s.AlternatingRowsDefaultCellStyleChanged -= value; }
  }

  /// <summary>Raised after <see cref="RowsDefaultCellStyle"/> changed.</summary>
  public event EventHandler? RowsDefaultCellStyleChanged {
    add => this.Styles.RowsDefaultCellStyleChanged += value;
    remove { if (_styles is { } s) s.RowsDefaultCellStyleChanged -= value; }
  }

  /// <summary>Raised after <see cref="ColumnHeaderDefaultCellStyle"/> changed.</summary>
  public event EventHandler? ColumnHeaderDefaultCellStyleChanged {
    add => this.Styles.ColumnHeaderDefaultCellStyleChanged += value;
    remove { if (_styles is { } s) s.ColumnHeaderDefaultCellStyleChanged -= value; }
  }

  /// <summary>Raised after <see cref="RowHeaderDefaultCellStyle"/> changed.</summary>
  public event EventHandler? RowHeaderDefaultCellStyleChanged {
    add => this.Styles.RowHeaderDefaultCellStyleChanged += value;
    remove { if (_styles is { } s) s.RowHeaderDefaultCellStyleChanged -= value; }
  }

  /// <summary>Raised after <see cref="BackgroundColor"/> changed.</summary>
  public event EventHandler? BackgroundColorChanged {
    add => this.Styles.BackgroundColorChanged += value;
    remove { if (_styles is { } s) s.BackgroundColorChanged -= value; }
  }

  /// <summary>Raised after <see cref="GridColor"/> changed.</summary>
  public event EventHandler? GridColorChanged {
    add => this.Styles.GridColorChanged += value;
    remove { if (_styles is { } s) s.GridColorChanged -= value; }
  }

  /// <summary>Raised after <see cref="BorderStyle"/> changed.</summary>
  public event EventHandler? BorderStyleChanged {
    add => this.Styles.BorderStyleChanged += value;
    remove { if (_styles is { } s) s.BorderStyleChanged -= value; }
  }

  /// <summary>Raised after <see cref="CellBorderStyle"/> (or <see cref="ShowGridLines"/>) changed.</summary>
  public event EventHandler? CellBorderStyleChanged {
    add => this.Styles.CellBorderStyleChanged += value;
    remove { if (_styles is { } s) s.CellBorderStyleChanged -= value; }
  }

  /// <summary>Raised after <see cref="ColumnHeaderBorderStyle"/> changed.</summary>
  public event EventHandler? ColumnHeaderBorderStyleChanged {
    add => this.Styles.ColumnHeaderBorderStyleChanged += value;
    remove { if (_styles is { } s) s.ColumnHeaderBorderStyleChanged -= value; }
  }

  /// <summary>Raised after <see cref="RowHeaderBorderStyle"/> changed.</summary>
  public event EventHandler? RowHeaderBorderStyleChanged {
    add => this.Styles.RowHeaderBorderStyleChanged += value;
    remove { if (_styles is { } s) s.RowHeaderBorderStyleChanged -= value; }
  }

  /// <summary>Raised after <see cref="ColumnHeaderHeight"/> was assigned a new value or dragged.</summary>
  public event EventHandler? ColumnHeaderHeightChanged {
    add => this.Styles.ColumnHeaderHeightChanged += value;
    remove { if (_styles is { } s) s.ColumnHeaderHeightChanged -= value; }
  }

  /// <summary>Raised after <see cref="ColumnHeaderHeightSizeMode"/> changed.</summary>
  public event EventHandler? ColumnHeaderHeightSizeModeChanged {
    add => this.Styles.ColumnHeaderHeightSizeModeChanged += value;
    remove { if (_styles is { } s) s.ColumnHeaderHeightSizeModeChanged -= value; }
  }

  /// <summary>Raised after <see cref="RowHeaderWidth"/> was assigned a new value or dragged.</summary>
  public event EventHandler? RowHeaderWidthChanged {
    add => this.Styles.RowHeaderWidthChanged += value;
    remove { if (_styles is { } s) s.RowHeaderWidthChanged -= value; }
  }

  /// <summary>Raised after <see cref="RowHeaderWidthSizeMode"/> changed.</summary>
  public event EventHandler? RowHeaderWidthSizeModeChanged {
    add => this.Styles.RowHeaderWidthSizeModeChanged += value;
    remove { if (_styles is { } s) s.RowHeaderWidthSizeModeChanged -= value; }
  }

  private void SetStyle(ref DataGridViewCellStyle slot, DataGridViewCellStyle value, EventHandler? changed, bool header = false) {
    if (slot == value)
      return;
    var text = slot.AffectsText || value.AffectsText;
    slot = value;
    if (text)
      this.InvalidateDisplayText();
    if (header)
      _styles!.AutoHeaderHeight = 0;
    this.Invalidate();
    changed?.Invoke(this, EventArgs.Empty);
  }

  private bool SetAppearance<T>(ref T slot, T value, EventHandler? changed) {
    if (EqualityComparer<T>.Default.Equals(slot, value))
      return false;
    slot = value;
    this.Invalidate();
    changed?.Invoke(this, EventArgs.Empty);
    return true;
  }

  private void RaiseColumnHeaderHeightChanged() => _styles?.ColumnHeaderHeightChanged?.Invoke(this, EventArgs.Empty);

  private void RaiseRowHeaderWidthChanged() => _styles?.RowHeaderWidthChanged?.Invoke(this, EventArgs.Empty);

  // --- Resolution ---------------------------------------------------------------------------------

  /// <summary>Whether the row at a display index is one of the alternating (odd) rows.</summary>
  private static bool IsAlternateDisplayRow(int displayIndex) => (displayIndex & 1) == 1;

  /// <summary>Whether the row at a model index currently shows as an alternating row.</summary>
  private bool IsAlternateModelRow(int modelIndex) {
    if (modelIndex < 0)
      return false;

    var map = _sortMap;
    if (map is null)
      return IsAlternateDisplayRow(modelIndex);

    var styles = this.Styles;
    var inverse = styles.InverseSortMap;
    if (inverse is null || inverse.Length != map.Length) {
      inverse = styles.InverseSortMap = new int[map.Length];
      for (var i = 0; i < map.Length; ++i)
        inverse[map[i]] = i;
    }

    return (uint)modelIndex < (uint)inverse.Length && IsAlternateDisplayRow(inverse[modelIndex]);
  }

  /// <summary>
  /// The row level of a row: its own style (<see cref="RowStyleSelector"/>, the legacy
  /// <see cref="RowBackColorSelector"/>, the <see cref="RowTemplate"/>), then on alternating rows
  /// <see cref="AlternatingRowsDefaultCellStyle"/> (with the <see cref="AlternatingRows"/> stripe as its
  /// background), then <see cref="RowsDefaultCellStyle"/>.
  /// </summary>
  private DataGridViewCellStyle RowLevelStyle(object? item, bool alternate) {
    var styles = _styles;
    var row = styles?.RowStyleSelector?.Invoke(item) ?? default;
    if ((_rowState?.AnyStyle ?? false) && this.TryGetRowExtras(item, out var extras) && !extras.Style.IsEmpty)
      row = extras.Style.InheritFrom(row);
    if (row.BackColor.IsEmpty && this.RowBackColorSelector?.Invoke(item) is { } rowBack)
      row.BackColor = rowBack;
    if (styles is null)
      return alternate && this.AlternatingRows ? new(backColor: this.AlternatingRowColor) : row;

    if (styles.Template is { } template)
      row = row.InheritFrom(template.DefaultCellStyle);

    if (alternate) {
      var alternating = styles.Alternating;
      if (alternating.BackColor.IsEmpty && this.AlternatingRows)
        alternating.BackColor = this.AlternatingRowColor;
      row = row.InheritFrom(alternating);
    }

    return row.InheritFrom(styles.Rows);
  }

  /// <summary>A cell's style resolved through the whole chain except the theme: cell, row level, column, grid.</summary>
  private DataGridViewCellStyle CellStyle(DataGridViewColumn column, object? item, in DataGridViewCellStyle rowLevel) {
    var cell = this.OwnCellStyle(column, item);
    return cell.InheritFrom(rowLevel).InheritFrom(column.DefaultCellStyle).InheritFrom(this.DefaultCellStyle);
  }

  /// <summary>A cell's style when only its model index is known (formatting, measuring).</summary>
  private DataGridViewCellStyle CellStyle(DataGridViewColumn column, object? item, int modelIndex) {
    var alternate = _styles is { Alternating.IsEmpty: false } && this.IsAlternateModelRow(modelIndex);
    var rowLevel = this.RowLevelStyle(item, alternate);
    return this.CellStyle(column, item, rowLevel);
  }

  /// <summary>Whether a resolved style wraps the column's text.</summary>
  private static bool Wraps(DataGridViewColumn column, in DataGridViewCellStyle style) => style.WrapMode switch {
    DataGridViewTriState.True => true,
    DataGridViewTriState.False => false,
    _ => column.WrapText,
  };

  /// <summary>The column-header style resolved: the header style, then the grid's font.</summary>
  private DataGridViewCellStyle HeaderStyle() {
    var header = this.ColumnHeaderDefaultCellStyle;
    header.Font ??= this.DefaultCellStyle.Font;
    return header;
  }

  // --- Painting helpers -----------------------------------------------------------------------------

  private bool HasHorizontalLines => this.CellBorderStyle is not (DataGridViewCellBorderStyle.None
      or DataGridViewCellBorderStyle.SingleVertical or DataGridViewCellBorderStyle.RaisedVertical or DataGridViewCellBorderStyle.SunkenVertical);

  private bool HasVerticalLines => this.CellBorderStyle is not (DataGridViewCellBorderStyle.None
      or DataGridViewCellBorderStyle.SingleHorizontal or DataGridViewCellBorderStyle.RaisedHorizontal or DataGridViewCellBorderStyle.SunkenHorizontal);

  /// <summary>-1 for a sunken, 1 for a raised, 0 for a single line.</summary>
  private int CellRelief => this.CellBorderStyle switch {
    DataGridViewCellBorderStyle.Raised or DataGridViewCellBorderStyle.RaisedVertical or DataGridViewCellBorderStyle.RaisedHorizontal => 1,
    DataGridViewCellBorderStyle.Sunken or DataGridViewCellBorderStyle.SunkenVertical or DataGridViewCellBorderStyle.SunkenHorizontal => -1,
    _ => 0,
  };

  /// <summary>
  /// Draws the line that ends a cell (its bottom or right edge) and, for a 3-D style, the light line that
  /// starts the next one: raised is light above/left and dark below/right, sunken the other way round.
  /// </summary>
  private void DrawCellEdge(IGraphics g, ITheme theme, int x1, int y1, int x2, int y2, bool vertical, int relief) {
    if (relief == 0) {
      g.DrawLine(this.GridColor, x1, y1, x2, y2);
      return;
    }

    var (end, start) = relief > 0 ? (theme.Border, theme.FieldBackground) : (theme.FieldBackground, theme.Border);
    g.DrawLine(end, x1, y1, x2, y2);
    if (vertical)
      g.DrawLine(start, x1 + 1, y1, x2 + 1, y2);
    else
      g.DrawLine(start, x1, y1 + 1, x2, y2 + 1);
  }

  /// <summary>Draws a header cell's edge for a header border style; the platform's part brings its own.</summary>
  private static void DrawHeaderEdge(IGraphics g, ITheme theme, Rectangle bounds, DataGridViewHeaderBorderStyle style) {
    if (bounds.Width <= 0 || bounds.Height <= 0)
      return;

    var right = bounds.Right - 1;
    var bottom = bounds.Bottom - 1;
    switch (style) {
      case DataGridViewHeaderBorderStyle.None:
        return;
      case DataGridViewHeaderBorderStyle.Raised or DataGridViewHeaderBorderStyle.Sunken: {
          var (light, dark) = style == DataGridViewHeaderBorderStyle.Raised ? (theme.FieldBackground, theme.Border) : (theme.Border, theme.FieldBackground);
          g.DrawLine(light, bounds.X, bounds.Y, right, bounds.Y);
          g.DrawLine(light, bounds.X, bounds.Y, bounds.X, bottom);
          g.DrawLine(dark, right, bounds.Y, right, bottom);
          g.DrawLine(dark, bounds.X, bottom, right, bottom);
          return;
        }
      default:
        g.DrawLine(theme.Border, right, bounds.Y, right, bottom);
        g.DrawLine(theme.Border, bounds.X, bottom, right, bottom);
        return;
    }
  }

  /// <summary>Draws the frame <see cref="BorderStyle"/> asks for.</summary>
  private void PaintBorder(IGraphics g, ITheme theme, int width, int height) {
    switch (this.BorderStyle) {
      case BorderStyle.None:
        return;
      case BorderStyle.Fixed3D:
        g.DrawRectangle(theme.Border, new Rectangle(0, 0, width - 1, height - 1));
        g.DrawLine(theme.GridLine, 1, 1, width - 2, 1);
        g.DrawLine(theme.GridLine, 1, 1, 1, height - 2);
        return;
      default:
        // WinForms frames FixedSingle in the text colour (SystemColors.ControlText).
        g.DrawRectangle(theme.ControlText, new Rectangle(0, 0, width - 1, height - 1));
        return;
    }
  }

  /// <summary>
  /// Measures the header row for <see cref="DataGridViewColumnHeadersHeightSizeMode.AutoSize"/>: the tallest
  /// caption (wrapped to its column when the header style wraps) plus the cell padding and the style's.
  /// </summary>
  private void MeasureAutoHeaderHeight(IGraphics g) {
    if (_styles is not { ColumnHeaderHeightSizeMode: DataGridViewColumnHeadersHeightSizeMode.AutoSize } styles)
      return;

    var height = this.MeasuredHeaderHeight(null, g, -1);
    if (height == styles.AutoHeaderHeight)
      return;

    styles.AutoHeaderHeight = height;
    this.ClampScroll();
  }

  /// <summary>The header row height the captions need — all columns', or one's — through a paint's graphics or the
  /// backend's measuring.</summary>
  private int MeasuredHeaderHeight(IPlatformBackend? backend, IGraphics? g, int onlyColumn) {
    var style = this.HeaderStyle();
    var font = style.Font ?? this.Font;
    var padding = style.Padding;
    var wrap = style.WrapMode != DataGridViewTriState.False;
    var lineHeight = Math.Max(1, g is not null ? g.MeasureText("Ag", font).Height : backend!.MeasureText("Ag", font).Height);
    var lines = 1;
    if (wrap)
      for (var i = 0; i < _columns.Count; ++i) {
        if (onlyColumn >= 0 && i != onlyColumn)
          continue;

        var column = _columns[i];
        var available = column.Width - (2 * _CellPadding) - padding.Horizontal;
        if (column.HeaderText.Length > 0 && available > 0)
          lines = Math.Max(lines, this.WrappedLines(column.HeaderText, available, font, backend, g).Lines.Count);
      }

    return (lines * lineHeight) + (2 * _CellPadding) + padding.Vertical;
  }

  /// <summary>The row-header width the automatic size modes give: the marker plus the style's padding.</summary>
  private int AutoRowHeaderWidth => _RowMarkerZone + this.RowHeaderDefaultCellStyle.Padding.Horizontal;

  // --- Header edge dragging --------------------------------------------------------------------------

  /// <summary>Whether a press at a point grabs the header row's bottom edge or the row headers' right edge;
  /// starts the drag when it does.</summary>
  private bool BeginHeaderEdgeDrag(MouseEventArgs e) {
    var header = this.HeaderHeight;
    if (header > 0 && this.ColumnHeaderHeightSizeMode == DataGridViewColumnHeadersHeightSizeMode.EnableResizing
        && e.Y < header && e.Y >= header - _DividerZone) {
      var styles = this.Styles;
      styles.HeaderDrag = 1;
      styles.HeaderDragStart = e.Y;
      styles.HeaderDragStartSize = this.ColumnHeaderHeight;
      return true;
    }

    if (this.ShowRowHeaders && this.RowHeaderWidthSizeMode == DataGridViewRowHeadersWidthSizeMode.EnableResizing
        && e.X < this.RowHeaderWidth && e.X >= this.RowHeaderWidth - _DividerZone) {
      var styles = this.Styles;
      styles.HeaderDrag = 2;
      styles.HeaderDragStart = e.X;
      styles.HeaderDragStartSize = this.RowHeaderWidth;
      return true;
    }

    return false;
  }

  /// <summary>Follows an active header edge drag; <see langword="false"/> when none is active.</summary>
  private bool DragHeaderEdge(MouseEventArgs e) {
    switch (_styles?.HeaderDrag ?? 0) {
      case 1:
        this.ColumnHeaderHeight = Math.Max(_MinColumnWidth, _styles!.HeaderDragStartSize + (e.Y - _styles.HeaderDragStart));
        return true;
      case 2:
        this.RowHeaderWidth = Math.Max(_DividerZone + 1, _styles!.HeaderDragStartSize + (e.X - _styles.HeaderDragStart));
        return true;
      default:
        return false;
    }
  }

  private void EndHeaderEdgeDrag() {
    if (_styles is { } styles)
      styles.HeaderDrag = 0;
  }
}
