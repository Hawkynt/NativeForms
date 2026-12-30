using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Charting;

/// <summary>
/// One entry of a legend: a symbol in the series' (or slice's) colour and a text, or a row of <see cref="Cells"/>. The chart
/// makes one per series; the application adds its own to <see cref="ChartLegend.CustomItems"/>.
/// </summary>
public sealed class LegendItem : ChartElement {
  /// <summary>An empty item.</summary>
  public LegendItem() { }

  /// <summary>An item with a text, a colour and a symbol.</summary>
  public LegendItem(string text, Color color, LegendSymbolType symbolType = LegendSymbolType.Rectangle) {
    this.Text = text;
    this.Color = color;
    this.SymbolType = symbolType;
  }

  /// <summary>An item with a text and an image; an empty one leaves the symbol in its colour.</summary>
  public LegendItem(string text, Color color, string image) : this(text, color) => this.Image = image;

  private void Set<T>(ref T storage, T value) {
    if (EqualityComparer<T>.Default.Equals(storage, value))
      return;

    storage = value;
    this.Changed();
  }

  /// <summary>The text.</summary>
  public string Text {
    get => field;
    set => this.Set(ref field, value ?? string.Empty);
  } = string.Empty;

  /// <summary>The symbol's colour.</summary>
  public Color Color {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>The symbol.</summary>
  public LegendSymbolType SymbolType {
    get => field;
    set => this.Set(ref field, value);
  } = LegendSymbolType.Rectangle;

  /// <summary>Whether the item is listed.</summary>
  public bool Enabled {
    get => field;
    set => this.Set(ref field, value);
  } = true;

  /// <summary>Whether what the item stands for is shown; a hidden one is drawn faded.</summary>
  public bool Visible {
    get => field;
    set => this.Set(ref field, value);
  } = true;

  /// <summary>Whether a line symbol carries the series' marker.</summary>
  public bool ShowMarker {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>The marker a line symbol carries, or a marker symbol is.</summary>
  public ChartMarkerStyle MarkerStyle {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>The marker's size in pixels at 96 dpi; 0 (the default) follows the symbol.</summary>
  public int MarkerSize {
    get => field;
    set => this.Set(ref field, Math.Max(0, value));
  }

  /// <summary>The marker's colour; <see cref="Color.Empty"/> takes <see cref="Color"/>.</summary>
  public Color MarkerColor {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>The colour of the marker's edge; <see cref="Color.Empty"/> draws none.</summary>
  public Color MarkerBorderColor {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>The image of the marker: a name in <see cref="Chart.Images"/> or the path of a file.</summary>
  public string MarkerImage {
    get => field;
    set => this.Set(ref field, value ?? string.Empty);
  } = string.Empty;

  /// <summary>The colour of the marker's image that is left out; <see cref="Color.Empty"/> (the default) for none.</summary>
  public Color MarkerImageTransparentColor {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>An image instead of the symbol, as large as it: a name in <see cref="Chart.Images"/> or the path of a file.</summary>
  public string Image {
    get => field;
    set => this.Set(ref field, value ?? string.Empty);
  } = string.Empty;

  /// <summary>The colour of <see cref="Image"/> that is left out; <see cref="Color.Empty"/> (the default) for none.</summary>
  public Color BackImageTransparentColor {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>The colour of the symbol's edge; <see cref="Color.Empty"/> draws none.</summary>
  public Color BorderColor {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>The width of the symbol's edge, or of a line symbol (0, the default, is two), in pixels at 96 dpi.</summary>
  public int BorderWidth {
    get => field;
    set => this.Set(ref field, Math.Max(0, value));
  }

  /// <summary>How the symbol's edge or line is broken.</summary>
  public ChartLineStyle BorderDashStyle {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>How far the symbol's shadow falls to the right and down, in pixels at 96 dpi; 0 (the default) draws none.</summary>
  public int ShadowOffset {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>The colour of the symbol's shadow.</summary>
  public Color ShadowColor {
    get => field;
    set => this.Set(ref field, value);
  } = ChartSurfaceStyle.DefaultShadow;

  /// <summary>The tip shown while the pointer rests on the item.</summary>
  public string ToolTip {
    get => field;
    set => field = value ?? string.Empty;
  } = string.Empty;

  /// <summary>The series the item stands for.</summary>
  public ChartSeries? Series { get; set; }

  /// <summary>The point the item stands for (a pie slice), or -1 for the whole series.</summary>
  public int PointIndex { get; set; } = -1;

  /// <summary>What the item consists of; without cells it is its symbol and its text.</summary>
  public LegendCellCollection Cells => this.OwnCells ??= new(this);

  internal LegendCellCollection? OwnCells { get; private set; }

  /// <summary>The cells the last layout pass placed, in a legend that is a table.</summary>
  internal List<LegendCell>? ShownCells { get; set; }

  /// <summary>Where the item was laid out, in the chart's coordinates.</summary>
  public Rectangle Bounds { get; internal set; }

  /// <summary>Where its symbol was laid out.</summary>
  internal Rectangle SymbolBounds { get; set; }

  /// <summary>Where its text was laid out.</summary>
  internal Rectangle TextBounds { get; set; }

  /// <summary>The row of the legend it is in.</summary>
  internal int Row { get; set; }

  /// <summary>The tip for a point of the item: that of the cell there, else its own.</summary>
  internal string TipAt(Point point) {
    if (this.ShownCells is { } cells)
      foreach (var cell in cells)
        if (cell.ToolTip.Length > 0 && cell.Bounds.Contains(point))
          return cell.ToolTip;
    return this.ToolTip;
  }
}

/// <summary>The application's own items of a legend.</summary>
public sealed class LegendItemCollection : ChartElementCollection<LegendItem> {
  internal LegendItemCollection(ChartLegend owner) : base(owner) { }

  /// <summary>Adds an item with a colour and a text and returns it.</summary>
  public LegendItem Add(Color color, string text) {
    var item = new LegendItem(text, color);
    this.Add(item);
    return item;
  }
}

/// <summary>The room around the content of a legend cell, in percent of the size of a letter W in the legend's font.</summary>
/// <param name="top">The room above.</param>
/// <param name="bottom">The room below.</param>
/// <param name="left">The room to the left.</param>
/// <param name="right">The room to the right.</param>
public sealed class LegendMargins(int top, int bottom, int left, int right) {
  /// <summary>No room.</summary>
  public LegendMargins() : this(0, 0, 0, 0) { }

  /// <summary>The room above.</summary>
  public int Top { get; set; } = top;

  /// <summary>The room below.</summary>
  public int Bottom { get; set; } = bottom;

  /// <summary>The room to the left.</summary>
  public int Left { get; set; } = left;

  /// <summary>The room to the right.</summary>
  public int Right { get; set; } = right;
}

/// <summary>What the cells and the columns of a legend share.</summary>
public abstract class LegendCellElement : ChartNamedElement {
  private protected LegendCellElement() { }

  private protected void Set<T>(ref T storage, T value) {
    if (EqualityComparer<T>.Default.Equals(storage, value))
      return;

    storage = value;
    this.Changed();
  }

  /// <summary>The text; keywords such as <c>#LEGENDTEXT</c> are replaced in the items of a series.</summary>
  public string Text {
    get => field;
    set => this.Set(ref field, value ?? string.Empty);
  } = string.Empty;

  /// <summary>The text's font; <see langword="null"/> takes the legend's.</summary>
  public Font? Font {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>The text's colour; <see cref="Color.Empty"/> takes the legend's.</summary>
  public Color ForeColor {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>The colour behind the cell; <see cref="Color.Empty"/> leaves the legend's.</summary>
  public Color BackColor {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>Where in the cell its content is.</summary>
  public Drawing.ContentAlignment Alignment {
    get => field;
    set => this.Set(ref field, value);
  } = Drawing.ContentAlignment.MiddleCenter;

  /// <summary>The size of a symbol in percent of the size of a letter W in the legend's font.</summary>
  public Size SeriesSymbolSize {
    get => field;
    set => this.Set(ref field, new(Math.Clamp(value.Width, 0, 10000), Math.Clamp(value.Height, 0, 10000)));
  } = new(200, 70);

  /// <summary>The room around the content.</summary>
  public LegendMargins Margins {
    get => field;
    set {
      ArgumentNullException.ThrowIfNull(value);
      this.Set(ref field, value);
    }
  } = new(0, 0, 15, 15);

  /// <summary>The tip shown while the pointer rests on the cell.</summary>
  public string ToolTip {
    get => field;
    set => field = value ?? string.Empty;
  } = string.Empty;
}

/// <summary>A cell of a legend item.</summary>
public class LegendCell : LegendCellElement {
  /// <summary>An empty cell.</summary>
  public LegendCell() { }

  /// <summary>A cell with a text.</summary>
  public LegendCell(string text) => this.Text = text;

  /// <summary>A cell of a kind, with a text, or an image's name.</summary>
  public LegendCell(LegendCellType cellType, string text, Drawing.ContentAlignment alignment = Drawing.ContentAlignment.MiddleCenter) {
    this.CellType = cellType;
    if (cellType == LegendCellType.Image)
      this.Image = text;
    else
      this.Text = text;
    this.Alignment = alignment;
  }

  /// <summary>What the cell shows.</summary>
  public LegendCellType CellType {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>What an <see cref="LegendCellType.Image"/> cell shows: a name in <see cref="Chart.Images"/> or the path of a file.</summary>
  public string Image {
    get => field;
    set => this.Set(ref field, value ?? string.Empty);
  } = string.Empty;

  /// <summary>The colour of the image that is left out; <see cref="Color.Empty"/> (the default) for none.</summary>
  public Color ImageTransparentColor {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>The size of the image in percent of the size of a letter W in the legend's font; <see cref="Size.Empty"/> (the default) takes the image's own.</summary>
  public Size ImageSize {
    get => field;
    set => this.Set(ref field, new(Math.Max(0, value.Width), Math.Max(0, value.Height)));
  }

  /// <summary>How many columns the cell takes.</summary>
  public int CellSpan {
    get => field;
    set => this.Set(ref field, Math.Clamp(value, 1, 100));
  } = 1;

  /// <summary>Where the last layout pass put the cell.</summary>
  internal Rectangle Bounds { get; set; }

  /// <summary>Where the last layout pass put its text or symbol.</summary>
  internal Rectangle ContentBounds { get; set; }

  /// <summary>The text, keywords filled in.</summary>
  internal string ShownText { get; set; } = string.Empty;

  /// <summary>The font the last layout pass resolved.</summary>
  internal Font ResolvedFont { get; set; }
}

/// <summary>The cells of a legend item.</summary>
public sealed class LegendCellCollection : ChartNamedElementCollection<LegendCell> {
  internal LegendCellCollection(LegendItem owner) : base(owner, static () => new LegendCell()) { }

  /// <summary>Adds a cell and returns its index.</summary>
  public int Add(LegendCellType cellType, string text, Drawing.ContentAlignment alignment) {
    this.Add(new LegendCell(cellType, text, alignment));
    return this.Count - 1;
  }
}

/// <summary>A column of a legend: what it shows of every series, and its header.</summary>
public class LegendCellColumn : LegendCellElement {
  /// <summary>A column with the series' texts.</summary>
  public LegendCellColumn() => this.Text = "#LEGENDTEXT";

  /// <summary>A column with a header, showing symbols or a text.</summary>
  public LegendCellColumn(string headerText, LegendCellColumnType columnType, string text, Drawing.ContentAlignment alignment = Drawing.ContentAlignment.MiddleCenter) {
    this.HeaderText = headerText;
    this.ColumnType = columnType;
    this.Text = text;
    this.Alignment = alignment;
  }

  /// <summary>What the column shows.</summary>
  public LegendCellColumnType ColumnType {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>The header.</summary>
  public string HeaderText {
    get => field;
    set => this.Set(ref field, value ?? string.Empty);
  } = string.Empty;

  /// <summary>The header's font; <see langword="null"/> takes the legend's, bold.</summary>
  public Font? HeaderFont {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>The header's colour; <see cref="Color.Empty"/> takes that of the items.</summary>
  public Color HeaderForeColor {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>The colour behind the header; <see cref="Color.Empty"/> leaves the legend's.</summary>
  public Color HeaderBackColor {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>How the header is aligned.</summary>
  public ChartAlignment HeaderAlignment {
    get => field;
    set => this.Set(ref field, value);
  } = ChartAlignment.Center;

  /// <summary>The least width in percent of the width of a letter W; -1 (the default) for none.</summary>
  public int MinimumWidth {
    get => field;
    set => this.Set(ref field, Math.Max(-1, value));
  } = -1;

  /// <summary>The largest width in percent of the width of a letter W, beyond which a text is cut off; -1 (the default) for none.</summary>
  public int MaximumWidth {
    get => field;
    set => this.Set(ref field, Math.Max(-1, value));
  } = -1;

  /// <summary>Where the last layout pass put the header.</summary>
  internal Rectangle HeaderBounds { get; set; }

  /// <summary>The cell a series shows in this column.</summary>
  internal LegendCell CreateCell() => new() {
    CellType = this.ColumnType == LegendCellColumnType.SeriesSymbol ? LegendCellType.SeriesSymbol : LegendCellType.Text,
    Text = this.Text,
    Font = this.Font,
    ForeColor = this.ForeColor,
    BackColor = this.BackColor,
    Alignment = this.Alignment,
    SeriesSymbolSize = this.SeriesSymbolSize,
    Margins = this.Margins,
    ToolTip = this.ToolTip,
  };
}

/// <summary>The columns of a legend.</summary>
public sealed class LegendCellColumnCollection : ChartNamedElementCollection<LegendCellColumn> {
  internal LegendCellColumnCollection(ChartLegend owner) : base(owner, static () => new LegendCellColumn()) { }
}

/// <summary>What only few legends have: a heading, columns, items of the application's own.</summary>
internal sealed class LegendDetails {
  public string Title = string.Empty;
  public Font? TitleFont;
  public Color TitleForeColor, TitleBackColor, TitleSeparatorColor, HeaderSeparatorColor, ItemSeparatorColor, InterlacedRowsColor;
  public ChartAlignment TitleAlignment = ChartAlignment.Center;
  public LegendSeparatorStyle TitleSeparator, HeaderSeparator, ItemSeparator;
  public bool InterlacedRows, EquallySpaced;
  public LegendItemCollection? CustomItems;
  public LegendCellColumnCollection? CellColumns;

  // Of the last layout pass.
  public Font ResolvedTitleFont;
  public Font ResolvedHeaderFont;
  public Rectangle TitleBounds;
  public Rectangle HeaderBounds;
  public Rectangle ItemsBounds;

  /// <summary>The widths of an item's cells.</summary>
  public int[] Widths = [];

  /// <summary>How many of <see cref="Widths"/> count.</summary>
  public int Columns;

  /// <summary>How many items stand side by side.</summary>
  public int PerRow = 1;

  /// <summary>Whether the items are rows of cells.</summary>
  public bool IsTable {
    get {
      if (this.CellColumns is { Count: > 0 })
        return true;
      if (this.CustomItems is { } items)
        foreach (var item in items.Items)
          if (item.OwnCells is { Count: > 0 })
            return true;
      return false;
    }
  }
}
