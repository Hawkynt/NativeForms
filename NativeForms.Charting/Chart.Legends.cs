using System.Drawing;
using System.Globalization;
using System.Numerics;
using System.Text;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Charting;

public partial class Chart {
  /// <summary>
  /// What a docked legend may take of the chart: one part in <paramref name="Share"/> of its width or height, nothing at
  /// 0; at its own side or, <paramref name="Moved"/>, below (beside, when it is docked above or below). Where it has to be
  /// <paramref name="Whole"/>, a cut or missing item rules the step out.
  /// </summary>
  private readonly record struct LegendRoom(int Share, bool Moved = false, bool Whole = false);

  /// <summary>One try to lay the chart out: what legends may take, and what became of them.</summary>
  private struct LegendPass {
    public LegendRoom Room;
    public bool TakesWidth, TakesHeight, Cut;
  }

  // Half of the chart is DataVisualization's Legend.MaximumAutoSize. There the axis labels may use up the other half; the
  // steps after the first are the toolkit's own.
  private static readonly LegendRoom[] _legendRooms = [new(2), new(3, Whole: true), new(2, Moved: true, Whole: true), new(3, Moved: true, Whole: true), new(3), new(0)];

  private LegendPass _legendPass;

  /// <summary>Whether every plot keeps a third of the chart in the direction the legends take room from.</summary>
  private bool LeavesPlots(Size chart) {
    var pass = _legendPass;
    if (!pass.TakesWidth && !pass.TakesHeight)
      return true;
    if (_areas is not { Count: > 0 } areas)
      return Leaves(this.ImplicitArea, 1);

    var stacked = 0;
    foreach (var area in areas.Items)
      if (area.Visible && area.OuterPlace is not { Auto: false })
        ++stacked;
    foreach (var area in areas.Items)
      if (area.Visible && area.OuterPlace is not { Auto: false } && !Leaves(area, stacked))
        return false;
    return true;

    // A plot the application placed is where it is, whatever the legends do. A pie or a radar has the whole area.
    bool Leaves(ChartArea area, int count) {
      var plot = area.Context.UsesAxes ? area.Context.PlotArea : area.Context.Bounds;
      return area.InnerPlace is { Auto: false }
        || (!pass.TakesWidth || plot.Width * 3 >= chart.Width) && (!pass.TakesHeight || plot.Height * 3 * count >= chart.Height);
    }
  }

  private void LayoutLegends(ref Rectangle bounds, Font font) {
    if (_legends is { Count: > 0 } legends) {
      foreach (var legend in legends.Items)
        if (this.AreaNamed(legend.DockedToChartArea) is null || legend.Place is { Auto: false })
          this.LayoutLegend(legend, ref bounds, font);
        else {
          legend.Items.Clear();
          legend.Bounds = Rectangle.Empty;
        }

      if (_implicitLegend is { } unused)
        unused.Items.Clear();
    } else if (this.ShowLegend)
      this.LayoutLegend(this.ImplicitLegend, ref bounds, font);
    else if (_implicitLegend is { } hidden) {
      hidden.Items.Clear();
      hidden.Bounds = Rectangle.Empty;
    }
  }

  /// <summary>The shown area a title or a legend is placed by, or <see langword="null"/> for the chart.</summary>
  internal ChartArea? AreaNamed(string name) => name.Length > 0 && _areas?.FindByName(name) is { Visible: true } area ? area : null;

  /// <summary>Places the titles and legends that belong to an area, on its plot or beside its axes.</summary>
  private void LayoutDocked(ChartArea area, ref Rectangle bounds, Font font, bool inside) {
    if (area.Name.Length == 0)
      return;

    if (_titles is { Count: > 0 } titles)
      foreach (var title in titles.Items)
        if (title.IsDockedInsideChartArea == inside && title.Place is not { Auto: false } && ReferenceEquals(this.AreaNamed(title.DockedToChartArea), area))
          this.LayoutTitle(title, ref bounds);

    if (_legends is { Count: > 0 } legends)
      foreach (var legend in legends.Items)
        if (legend.IsDockedInsideChartArea == inside && legend.Place is not { Auto: false } && ReferenceEquals(this.AreaNamed(legend.DockedToChartArea), area))
          this.LayoutLegend(legend, ref bounds, font, inside);
  }

  /// <summary>An element's place at a side of the room there is, which it takes from the room.</summary>
  private static Rectangle AtSide(ref Rectangle room, ChartDocking side, ChartAlignment alignment, Size extent, int gap) {
    var across = Along(alignment, room.X, room.Width - extent.Width);
    var down = Along(alignment, room.Y, room.Height - extent.Height);
    Rectangle box;
    switch (side) {
      case ChartDocking.Left:
        box = new(new(room.X, down), extent);
        room = Shrink(room, left: extent.Width + gap);
        break;
      case ChartDocking.Top:
        box = new(new(across, room.Y), extent);
        room = Shrink(room, top: extent.Height + gap);
        break;
      case ChartDocking.Bottom:
        box = new(new(across, room.Bottom - extent.Height), extent);
        room = Shrink(room, bottom: extent.Height + gap);
        break;
      default:
        box = new(new(room.Right - extent.Width, down), extent);
        room = Shrink(room, right: extent.Width + gap);
        break;
    }

    return box;
  }

  private static int Along(ChartAlignment alignment, int start, int left) => start + alignment switch {
    ChartAlignment.Near => 0,
    ChartAlignment.Far => left,
    _ => left / 2,
  };

  private static Font Smaller(Font font, ChartLegend legend, float by)
    => by <= 0 || font.SizeInPoints <= legend.AutoFitMinFontSize ? font : new(font.Family, Math.Max(legend.AutoFitMinFontSize, font.SizeInPoints - by), font.Style);

  /// <summary>Whether a legend lists series that stack upwards, whose last one is on top.</summary>
  private bool StacksUpwards(ChartLegend legend) {
    if (_drawn is not null)
      foreach (var series in _drawn.Items)
        if (series.IsVisibleInLegend && series.EffectiveType(this) is ChartType.StackedArea or ChartType.StackedArea100 or ChartType.StackedColumn or ChartType.StackedColumn100 or ChartType.Pyramid
            && ReferenceEquals(this.LegendOf(series), legend))
          return true;
    return false;
  }

  private void LayoutLegend(ChartLegend legend, ref Rectangle bounds, Font font, bool inside = false) {
    legend.Items.Clear();
    legend.Bounds = Rectangle.Empty;
    var own = legend.Font ?? font;
    legend.ResolvedFont = own;
    var position = legend.Position;
    if (!legend.Visible || position == ChartDocking.None)
      return;

    // Only a legend at a side takes room from a plot; one in a corner, inside or placed by percent lies over it.
    var allowed = _legendPass.Room;
    var takes = !inside && legend.Place is not { Auto: false } && position is ChartDocking.Left or ChartDocking.Right or ChartDocking.Top or ChartDocking.Bottom;
    if (takes && allowed.Share == 0)
      return;
    if (takes && allowed.Moved)
      position = position is ChartDocking.Left or ChartDocking.Right ? ChartDocking.Bottom : ChartDocking.Right;

    if (this.RendererOf(this.ChartType) is { KeysWholeChart: true } keyed && ReferenceEquals(legend, this.DefaultLegend))
      keyed.AddLegendItems(this, legend.Items);
    else
      foreach (var series in _drawn?.Items ?? [])
        if (series.IsVisibleInLegend && ReferenceEquals(this.LegendOf(series), legend))
          (series.Renderer ?? this.RendererOf(series.EffectiveType(this))).GetLegendItems(series, legend.Items);
    if (legend.LegendItemOrder == LegendItemOrder.ReversedSeriesOrder || legend.LegendItemOrder == LegendItemOrder.Auto && this.StacksUpwards(legend))
      legend.Items.Reverse();
    var details = legend.Details;
    if (details?.CustomItems is { } custom)
      foreach (var item in custom.Items)
        if (item.Enabled)
          legend.Items.Add(item);

    if (legend.Items.Count == 0)
      return;

    var padding = this.Scale(legend.Padding);
    var spacing = this.Scale(legend.ItemSpacing);
    var sideways = position is ChartDocking.Left or ChartDocking.Right or ChartDocking.Floating;
    var vertical = (legend.LegendStyle, legend.TableStyle) switch {
      (LegendStyle.Column, _) => true,
      (LegendStyle.Row, _) => false,
      (_, LegendTableStyle.Tall) => true,
      (_, LegendTableStyle.Wide) => false,
      _ => sideways,
    };
    Rectangle? placed = null;
    if (legend.Place is { Auto: false } place) {
      placed = place.Within(new(Point.Empty, this.Extent));
      if (!place.HasSize)
        placed = placed.Value with { Width = Math.Max(1, this.Extent.Width - placed.Value.X), Height = Math.Max(1, this.Extent.Height - placed.Value.Y) };
      else if (legend is { LegendStyle: LegendStyle.Table, TableStyle: LegendTableStyle.Auto })
        vertical = placed.Value.Height >= placed.Value.Width; // the shape of its place, whatever its side
    }

    var room = placed?.Size ?? bounds.Size;
    if (placed is { } small) // a small place given by the application is used up to its edges
      padding = Math.Min(padding, Math.Min(small.Width, small.Height) / 10);
    var share = takes ? allowed.Share : 2;
    var maxWidth = Math.Max(1, ((vertical || takes && sideways) && placed is null ? room.Width / share : room.Width) - padding * 2);
    var maxHeight = Math.Max(0, takes && !sideways ? room.Height / share : room.Height);

    var table = details?.IsTable == true;
    if (table)
      this.CreateCells(legend, details!);
    var headingFont = details is { Title.Length: > 0 } ? details.TitleFont ?? new(own.Family, own.SizeInPoints, FontStyle.Bold) : own;
    var heading = details is { Title.Length: > 0 } ? this.Measure(details.Title, headingFont) : Size.Empty;
    var separator = details is null || heading.IsEmpty ? 0 : this.SeparatorHeight(details.TitleSeparator);
    var headingHeight = heading.IsEmpty ? 0 : heading.Height + this.Scale(2) + separator;

    // The own font, or a smaller one in which everything is shown whole; the own one again when none is small enough.
    Size content;
    bool tooTall;
    for (var smaller = 0;; ++smaller) {
      legend.ResolvedFont = Smaller(own, legend, smaller);
      content = table ? this.MeasureTable(legend, details!, smaller, maxWidth, vertical, spacing) : this.MeasureItems(legend, maxWidth, vertical, spacing);
      tooTall = content.Height + headingHeight + padding * 2 > maxHeight;
      if (!legend.IsTextAutoFit || !vertical && placed is null && !tooTall || content.Width <= maxWidth && !tooTall)
        break;
      if (legend.ResolvedFont.SizeInPoints > legend.AutoFitMinFontSize)
        continue;

      if (!tooTall)
        break;
      legend.ResolvedFont = own;
      content = table ? this.MeasureTable(legend, details!, 0, maxWidth, vertical, spacing) : this.MeasureItems(legend, maxWidth, vertical, spacing);
      break;
    }

    var extent = new Size(Math.Max(Math.Min(content.Width, maxWidth), Math.Min(heading.Width, maxWidth)) + padding * 2, Math.Min(content.Height + headingHeight + padding * 2, maxHeight));
    if (takes) {
      _legendPass.TakesWidth |= sideways;
      _legendPass.TakesHeight |= !sideways;
      _legendPass.Cut |= tooTall || content.Width > maxWidth || heading.Width > maxWidth;
      if (!vertical && !table)
        foreach (var item in legend.Items) // clamped to the width of a row
          _legendPass.Cut |= item.Bounds.Width >= maxWidth;
    }

    var gap = this.Scale(8);
    var box = placed is { } given ? legend.Place!.HasSize ? given : new(given.Location, extent) : position switch {
      ChartDocking.TopLeft => new(bounds.Location, extent),
      ChartDocking.TopRight => new(new(bounds.Right - extent.Width, bounds.Y), extent),
      ChartDocking.BottomLeft => new(new(bounds.X, bounds.Bottom - extent.Height), extent),
      ChartDocking.BottomRight => new(new(bounds.Right - extent.Width, bounds.Bottom - extent.Height), extent),
      ChartDocking.Floating => new(legend.FloatingPosition, extent),
      _ => AtSide(ref bounds, position, legend.Alignment, extent, gap),
    };
    legend.Bounds = box;

    var inner = Rectangle.Inflate(box, -padding, -padding);
    if (details is not null) {
      details.ResolvedTitleFont = headingFont;
      details.TitleBounds = heading.IsEmpty ? Rectangle.Empty : new(box.X, inner.Y, box.Width, heading.Height + this.Scale(2) + separator);
    }

    inner = Shrink(inner, top: headingHeight);
    // What a place given by the application leaves over goes to both sides.
    if (inner.Width > content.Width)
      inner = new(inner.X + (inner.Width - content.Width) / 2, inner.Y, content.Width, inner.Height);
    if (inner.Height > content.Height)
      inner = new(inner.X, inner.Y + (inner.Height - content.Height) / 2, inner.Width, content.Height);
    details?.ItemsBounds = inner;
    if (table)
      this.PlaceTable(legend, details!, inner, spacing);
    else
      this.PlaceItems(legend, inner, vertical, spacing);
  }

  /// <summary>The size of the items as a symbol and a text each: a column, or rows wrapped to the room there is.</summary>
  private Size MeasureItems(ChartLegend legend, int maxWidth, bool vertical, int spacing) {
    var symbol = new Size(this.Scale(legend.SymbolWidth), this.Scale(legend.SymbolHeight));
    int width = 0, height = 0, rowWidth = 0, rowHeight = 0, widest = 0;
    foreach (var item in legend.Items) {
      var text = this.Measure(item.Text, legend.ResolvedFont);
      var itemSize = new Size(Math.Min(maxWidth, symbol.Width + spacing + text.Width), Math.Max(symbol.Height, text.Height));
      item.ShownCells = null;
      item.Bounds = new(Point.Empty, itemSize);
      widest = Math.Max(widest, symbol.Width + spacing + text.Width);
    }

    if (legend.Details?.EquallySpaced == true && !vertical)
      foreach (var item in legend.Items)
        item.Bounds = item.Bounds with { Width = Math.Min(widest, maxWidth) };

    foreach (var item in legend.Items) {
      var itemSize = item.Bounds.Size;
      if (vertical) {
        width = widest;
        height += (height > 0 ? spacing : 0) + itemSize.Height;
        continue;
      }

      if (rowWidth > 0 && rowWidth + spacing * 2 + itemSize.Width > maxWidth) {
        width = Math.Max(width, rowWidth);
        height += (height > 0 ? spacing : 0) + rowHeight;
        rowWidth = rowHeight = 0;
      }

      rowWidth += (rowWidth > 0 ? spacing * 2 : 0) + itemSize.Width;
      rowHeight = Math.Max(rowHeight, itemSize.Height);
    }

    if (!vertical) {
      width = Math.Max(width, rowWidth);
      height += (height > 0 ? spacing : 0) + rowHeight;
    }

    return new(width, height);
  }

  /// <summary>Places the items; those that no longer fit keep empty bounds and are not drawn.</summary>
  private void PlaceItems(ChartLegend legend, Rectangle inner, bool vertical, int spacing) {
    var symbol = new Size(this.Scale(legend.SymbolWidth), this.Scale(legend.SymbolHeight));
    int x = inner.X, y = inner.Y, rowHeight = 0, row = 0;
    foreach (var item in legend.Items) {
      var itemSize = item.Bounds.Size;
      if (!vertical && x > inner.X && x + itemSize.Width > inner.Right) {
        x = inner.X;
        y += rowHeight + spacing;
        rowHeight = 0;
        ++row;
      }

      item.Row = row;
      if (y + itemSize.Height > inner.Bottom + 1 && y > inner.Y) {
        item.Bounds = item.SymbolBounds = item.TextBounds = Rectangle.Empty;
        continue;
      }

      item.Bounds = new(x, y, itemSize.Width, itemSize.Height);
      item.SymbolBounds = new(x, y + (itemSize.Height - symbol.Height) / 2, symbol.Width, symbol.Height);
      item.TextBounds = new(x + symbol.Width + spacing, y, Math.Max(0, itemSize.Width - symbol.Width - spacing), itemSize.Height);
      if (vertical) {
        y += itemSize.Height + spacing;
        ++row;
      } else {
        x += itemSize.Width + spacing * 2;
        rowHeight = Math.Max(rowHeight, itemSize.Height);
      }
    }
  }

  #region Rows of cells

  /// <summary>The cells of each item: its own, else one per column, else its symbol and its text.</summary>
  private void CreateCells(ChartLegend legend, LegendDetails details) {
    foreach (var item in legend.Items) {
      if (item.OwnCells is { Count: > 0 } own) {
        item.ShownCells = own.Items;
        foreach (var cell in own.Items)
          cell.ShownText = this.LegendText(cell.Text, item);
        continue;
      }

      var cells = new List<LegendCell>();
      if (details.CellColumns is { Count: > 0 } columns)
        foreach (var column in columns.Items)
          cells.Add(column.CreateCell());
      else {
        cells.Add(new(LegendCellType.SeriesSymbol, string.Empty));
        cells.Add(new(LegendCellType.Text, "#LEGENDTEXT", ContentAlignment.MiddleLeft));
      }

      foreach (var cell in cells)
        cell.ShownText = this.LegendText(cell.Text, item);
      item.ShownCells = cells;
    }
  }

  private Size MeasureTable(ChartLegend legend, LegendDetails details, int smaller, int maxWidth, bool vertical, int spacing) {
    var letter = this.Measure("W", legend.ResolvedFont);
    var count = details.CellColumns?.Count ?? 0;
    foreach (var item in legend.Items) {
      var taken = 0;
      foreach (var cell in item.ShownCells!)
        taken += cell.CellSpan;
      count = Math.Max(count, taken);
    }

    if (details.Widths.Length < count)
      details.Widths = new int[count];
    var widths = details.Widths.AsSpan(0, details.Columns = count);
    widths.Clear();

    var headerHeight = 0;
    details.ResolvedHeaderFont = new(legend.ResolvedFont.Family, legend.ResolvedFont.SizeInPoints, FontStyle.Bold);
    if (details.CellColumns is { } columns)
      for (var c = 0; c < columns.Count; ++c)
        if (columns[c].HeaderText.Length > 0) {
          var header = this.Measure(columns[c].HeaderText, columns[c].HeaderFont ?? details.ResolvedHeaderFont);
          widths[c] = header.Width + letter.Width / 2;
          headerHeight = Math.Max(headerHeight, header.Height + this.Scale(2));
        }
    if (headerHeight > 0)
      headerHeight += this.SeparatorHeight(details.HeaderSeparator);

    // Cells of one column first; those over several widen the last of them if they need more.
    for (var pass = 0; pass < 2; ++pass)
      foreach (var item in legend.Items) {
        int at = 0, height = item.Bounds.Height;
        if (pass == 0)
          height = 0;
        foreach (var cell in item.ShownCells!) {
          if (cell.CellSpan > 1 == (pass == 1)) {
            var size = this.MeasureCell(cell, item, legend, letter, smaller);
            height = Math.Max(height, size.Height);
            var others = 0;
            for (var c = at; c < at + cell.CellSpan - 1; ++c)
              others += widths[c];
            ref var last = ref widths[at + cell.CellSpan - 1];
            last = Math.Max(last, size.Width - others);
          }

          at += cell.CellSpan;
        }

        item.Bounds = new(0, 0, 0, height);
      }

    if (details.CellColumns is { } limits)
      for (var c = 0; c < limits.Count; ++c) {
        if (limits[c].MaximumWidth >= 0)
          widths[c] = Math.Min(widths[c], limits[c].MaximumWidth * letter.Width / 100);
        if (limits[c].MinimumWidth >= 0)
          widths[c] = Math.Max(widths[c], limits[c].MinimumWidth * letter.Width / 100);
      }

    var width = 0;
    var tallest = 0;
    foreach (var w in widths)
      width += w;
    foreach (var item in legend.Items)
      tallest = Math.Max(tallest, item.Bounds.Height);

    var gap = spacing * 2;
    var perRow = details.PerRow = vertical ? 1 : Math.Clamp((maxWidth + gap) / Math.Max(1, width + gap), 1, legend.Items.Count);
    var total = headerHeight;
    for (var i = 0; i < legend.Items.Count; i += perRow) {
      var height = details.EquallySpaced ? tallest : 0;
      for (var n = i; n < Math.Min(i + perRow, legend.Items.Count); ++n)
        height = Math.Max(height, legend.Items[n].Bounds.Height);
      for (var n = i; n < Math.Min(i + perRow, legend.Items.Count); ++n)
        legend.Items[n].Bounds = new(0, 0, width, height);
      total += height + (i > 0 ? spacing / 2 : 0);
    }

    details.HeaderBounds = new(0, 0, 0, headerHeight);
    return new(width * perRow + gap * (perRow - 1), total);
  }

  private Size MeasureCell(LegendCell cell, LegendItem item, ChartLegend legend, Size letter, int smaller) {
    Size size;
    switch (cell.CellType) {
      case LegendCellType.SeriesSymbol:
        size = new(cell.SeriesSymbolSize.Width * letter.Width / 100, cell.SeriesSymbolSize.Height * letter.Height / 100);
        break;
      case LegendCellType.Image:
        size = !cell.ImageSize.IsEmpty ? new(cell.ImageSize.Width * letter.Width / 100, cell.ImageSize.Height * letter.Height / 100)
          : this.Picture(cell.Image, cell.ImageTransparentColor) is { } picture ? new(this.Scale(picture.Width), this.Scale(picture.Height))
          : Size.Empty;
        break;
      default:
        cell.ResolvedFont = cell.Font is { } font ? Smaller(font, legend, smaller) : legend.ResolvedFont;
        size = this.Measure(cell.ShownText, cell.ResolvedFont);
        break;
    }

    // Kept for placing: the size without the margins.
    cell.ContentBounds = new(Point.Empty, size);
    var margins = cell.Margins;
    return new(size.Width + (margins.Left + margins.Right) * letter.Width / 100, size.Height + (margins.Top + margins.Bottom) * letter.Height / 100);
  }

  private void PlaceTable(ChartLegend legend, LegendDetails details, Rectangle inner, int spacing) {
    var letter = this.Measure("W", legend.ResolvedFont);
    var headerHeight = details.HeaderBounds.Height;
    details.HeaderBounds = headerHeight == 0 ? Rectangle.Empty : new(inner.X, inner.Y, inner.Width, headerHeight);
    if (details.CellColumns is { } columns) {
      var left = inner.X;
      for (var c = 0; c < columns.Count; left += details.Widths[c++])
        columns[c].HeaderBounds = headerHeight == 0 || columns[c].HeaderText.Length == 0 ? Rectangle.Empty
          : new(left, inner.Y, details.Widths[c], headerHeight - this.SeparatorHeight(details.HeaderSeparator));
    }

    int x = inner.X, y = inner.Y + headerHeight;
    for (var i = 0; i < legend.Items.Count; ++i) {
      var item = legend.Items[i];
      var size = item.Bounds.Size;
      item.Row = i / details.PerRow;
      if (i > 0 && i % details.PerRow == 0) {
        x = inner.X;
        y += legend.Items[i - 1].Bounds.Height + spacing / 2;
      }

      var hidden = y + size.Height > inner.Bottom + 1 && item.Row > 0;
      item.SymbolBounds = item.TextBounds = Rectangle.Empty;
      // The height is needed for the next row all the same.
      item.Bounds = new(x, y, hidden ? 0 : size.Width, size.Height);
      var at = 0;
      var left = x;
      foreach (var cell in item.ShownCells!) {
        var width = 0;
        for (var end = at + cell.CellSpan; at < end; ++at)
          width += details.Widths[at];
        cell.Bounds = hidden ? Rectangle.Empty : new(left, y, width, size.Height);
        var margins = cell.Margins;
        var free = Rectangle.FromLTRB(left + margins.Left * letter.Width / 100, y + margins.Top * letter.Height / 100, left + width - margins.Right * letter.Width / 100, y + size.Height - margins.Bottom * letter.Height / 100);
        cell.ContentBounds = hidden ? Rectangle.Empty : cell.CellType == LegendCellType.Text ? free : Aligned(free, cell.ContentBounds.Size, cell.Alignment);
        if (cell.CellType == LegendCellType.SeriesSymbol && item.SymbolBounds.IsEmpty)
          item.SymbolBounds = cell.ContentBounds;
        left += width;
      }

      x += size.Width + spacing * 2;
    }
  }

  private static Rectangle Aligned(Rectangle room, Size size, ContentAlignment alignment) {
    size = new(Math.Min(size.Width, Math.Max(0, room.Width)), Math.Min(size.Height, Math.Max(0, room.Height)));
    return new(
      Along((ChartAlignment)((int)alignment % 3), room.X, room.Width - size.Width),
      Along((ChartAlignment)((int)alignment / 3), room.Y, room.Height - size.Height),
      size.Width, size.Height);
  }

  /// <summary>
  /// The text of a cell: <c>#LEGENDTEXT</c> is the item's, <c>#TOTAL</c>, <c>#AVG</c>, <c>#MIN</c>, <c>#MAX</c>, <c>#FIRST</c>
  /// and <c>#LAST</c> are worked out of the series' values, each with an optional {format}; those of a point fill a slice's item.
  /// </summary>
  private string LegendText(string text, LegendItem item) {
    if (!text.Contains('#', StringComparison.Ordinal))
      return text;

    var result = new StringBuilder(text.Length + 16);
    for (var i = 0; i < text.Length; ++i) {
      if (text[i] != '#' || KeywordAt(text, i + 1) is not { } keyword) {
        result.Append(text[i]);
        continue;
      }

      var end = i + 1 + keyword.Length;
      string? format = null;
      if (end < text.Length && text[end] == '{' && text.IndexOf('}', end) is > 0 and var close) {
        format = text[(end + 1)..close];
        end = close + 1;
      }

      result.Append(keyword switch {
        "LEGENDTEXT" => item.Text,
        "SERIESNAME" or "SER" => item.Series?.Name,
        _ => item.Series is { } series ? FormatNumber(Summary(series, keyword), format ?? series.LabelFormat) : string.Empty,
      });
      i = end - 1;
    }

    var filled = result.ToString();
    return item is { Series: { } owner, PointIndex: >= 0 } ? this.Expand(filled, owner, item.PointIndex, double.NaN) : filled;

    static string? KeywordAt(string text, int start) {
      foreach (var candidate in _legendKeywords)
        if (string.CompareOrdinal(text, start, candidate, 0, candidate.Length) == 0)
          return candidate;
      return null;
    }
  }

  private static readonly string[] _legendKeywords = ["LEGENDTEXT", "SERIESNAME", "SER", "TOTAL", "AVG", "MIN", "MAX", "FIRST", "LAST"];

  private static double Summary(ChartSeries series, string keyword) {
    double total = 0, least = double.PositiveInfinity, most = double.NegativeInfinity, first = 0, last = 0;
    var count = 0;
    foreach (var point in series.Points.Items) {
      if (point.IsEmpty || !double.IsFinite(point.Y))
        continue;

      if (count++ == 0)
        first = point.Y;
      last = point.Y;
      total += last;
      least = Math.Min(least, last);
      most = Math.Max(most, last);
    }

    return count == 0 ? 0 : keyword switch {
      "TOTAL" => total,
      "AVG" => total / count,
      "MIN" => least,
      "MAX" => most,
      "FIRST" => first,
      _ => last,
    };
  }

  #endregion

  #region Painting

  private int SeparatorHeight(LegendSeparatorStyle style) => style switch {
    LegendSeparatorStyle.None => 0,
    LegendSeparatorStyle.ThickLine or LegendSeparatorStyle.ThickGradientLine => this.Scale(2),
    LegendSeparatorStyle.DoubleLine => this.Scale(3),
    _ => this.Scale(1),
  };

  /// <summary>A separator in a strip as thick as it is.</summary>
  private void PaintSeparator(IGraphics g, LegendSeparatorStyle style, Rectangle strip, bool upright, Color color) {
    var unit = this.Scale(1);
    switch (style) {
      case LegendSeparatorStyle.None:
        return;
      case LegendSeparatorStyle.DoubleLine:
        g.FillRectangle(color, upright ? strip with { Width = unit } : strip with { Height = unit });
        g.FillRectangle(color, upright ? new(strip.Right - unit, strip.Y, unit, strip.Height) : new(strip.X, strip.Bottom - unit, strip.Width, unit));
        return;
      case LegendSeparatorStyle.DashLine or LegendSeparatorStyle.DotLine: {
        var dash = style == LegendSeparatorStyle.DashLine ? DashStyle.Dash : DashStyle.Dot;
        if (upright)
          g.DrawLine(color, strip.X, strip.Top, strip.X, strip.Bottom, unit, dash);
        else
          g.DrawLine(color, strip.Left, strip.Y, strip.Right, strip.Y, unit, dash);
        return;
      }
      case LegendSeparatorStyle.GradientLine or LegendSeparatorStyle.ThickGradientLine:
        SurfacePainter.Fill(g, strip, Color.FromArgb(0, color), upright ? ChartGradientStyle.HorizontalCenter : ChartGradientStyle.VerticalCenter, color);
        return;
      default:
        g.FillRectangle(color, strip);
        return;
    }
  }

  private void PaintLegend(IGraphics g, ITheme theme, ChartLegend legend) {
    if (legend.Bounds.IsEmpty || legend.Items.Count == 0)
      return;

    this.RaisePaint(this.PrePaint, g, legend, legend.Bounds);
    this.PaintSurface(g, legend, legend.Bounds, legend.BackgroundColor, legend.BorderColor.IsEmpty ? theme.Border : legend.BorderColor, this.Scale(legend.BorderWidth));

    var textColor = legend.TextColor.IsEmpty ? theme.ControlText : legend.TextColor;
    if (legend.Details is { } details)
      this.PaintDetails(g, legend, details, textColor);

    foreach (var item in legend.Items) {
      if (item.Bounds.Width <= 0)
        continue;

      var hot = ReferenceEquals(item, _hotLegendItem) && legend.InteractiveHighlight;
      if (hot)
        g.FillRectangle(theme.SelectionBackground, Rectangle.Inflate(item.Bounds, this.Scale(2), this.Scale(1)));

      var color = item.Visible ? hot ? theme.ControlText : textColor : theme.DisabledText;
      if (item.ShownCells is not { } cells) {
        this.PaintSymbol(g, item, item.SymbolBounds);
        g.DrawText(item.Text, legend.ResolvedFont, color, item.TextBounds, ContentAlignment.MiddleLeft, TextTrimming.Ellipsis);
        continue;
      }

      foreach (var cell in cells) {
        if (cell.Bounds.Width <= 0)
          continue;

        this.RaisePaint(this.PrePaint, g, cell, cell.Bounds);
        if (!cell.BackColor.IsEmpty && !hot)
          g.FillRectangle(cell.BackColor, cell.Bounds);
        if (cell.CellType == LegendCellType.SeriesSymbol)
          this.PaintSymbol(g, item, cell.ContentBounds);
        else if (cell.CellType == LegendCellType.Image)
          ImagePainter.Fill(g, this, cell.ContentBounds, cell.Image, cell.ImageTransparentColor, ChartImageWrapMode.Scaled, default);
        else if (cell.CellType == LegendCellType.Text && cell.ShownText.Length > 0)
          g.DrawText(cell.ShownText, cell.ResolvedFont, cell.ForeColor.IsEmpty || !item.Visible ? color : cell.ForeColor, cell.ContentBounds, cell.Alignment, TextTrimming.Ellipsis);
        this.RaisePaint(this.PostPaint, g, cell, cell.Bounds);
      }
    }

    this.RaisePaint(this.PostPaint, g, legend, legend.Bounds);
  }

  /// <summary>The heading, the headers, the striped rows and the lines between them.</summary>
  private void PaintDetails(IGraphics g, ChartLegend legend, LegendDetails details, Color textColor) {
    if (!details.TitleBounds.IsEmpty) {
      var thickness = this.SeparatorHeight(details.TitleSeparator);
      var bounds = details.TitleBounds with { Height = details.TitleBounds.Height - thickness };
      if (!details.TitleBackColor.IsEmpty)
        g.FillRectangle(details.TitleBackColor, bounds);
      g.DrawText(details.Title, details.ResolvedTitleFont, Or(details.TitleForeColor, textColor), Rectangle.Inflate(bounds, -Math.Min(this.Scale(4), bounds.Width / 4), 0), Middle(details.TitleAlignment), TextTrimming.Ellipsis);
      this.PaintSeparator(g, details.TitleSeparator, new(bounds.X, bounds.Bottom, bounds.Width, thickness), false, Or(details.TitleSeparatorColor, textColor));
    }

    if (details.InterlacedRows) {
      var stripe = Or(details.InterlacedRowsColor, SurfacePainter.Mix(Or(legend.BackgroundColor, this.BackColor), textColor, 0.06));
      var first = -1;
      foreach (var item in legend.Items) {
        if (item.Row % 2 == 0 || item.Row == first || item.Bounds.Width <= 0)
          continue;

        first = item.Row;
        g.FillRectangle(stripe, new(details.ItemsBounds.X, item.Bounds.Y, details.ItemsBounds.Width, item.Bounds.Height));
      }
    }

    if (!details.HeaderBounds.IsEmpty) {
      var thickness = this.SeparatorHeight(details.HeaderSeparator);
      foreach (var column in details.CellColumns!.Items) {
        if (column.HeaderBounds.IsEmpty)
          continue;

        if (!column.HeaderBackColor.IsEmpty)
          g.FillRectangle(column.HeaderBackColor, column.HeaderBounds);
        g.DrawText(column.HeaderText, column.HeaderFont ?? details.ResolvedHeaderFont, Or(column.HeaderForeColor, textColor), column.HeaderBounds, Middle(column.HeaderAlignment), TextTrimming.Ellipsis);
      }

      this.PaintSeparator(g, details.HeaderSeparator, new(details.HeaderBounds.X, details.HeaderBounds.Bottom - thickness, details.HeaderBounds.Width, thickness), false, Or(details.HeaderSeparatorColor, textColor));
    }

    if (details.ItemSeparator != LegendSeparatorStyle.None) {
      var thickness = this.SeparatorHeight(details.ItemSeparator);
      for (var i = 1; i < legend.Items.Count; ++i)
        if (legend.Items[i] is { Bounds: { Width: > 0 } right } item && legend.Items[i - 1] is { Bounds: { Width: > 0 } left } before && item.Row == before.Row)
          this.PaintSeparator(g, details.ItemSeparator, new((left.Right + right.Left - thickness) / 2, left.Y, thickness, left.Height), true, Or(details.ItemSeparatorColor, textColor));
    }

    static Color Or(Color color, Color other) => color.IsEmpty ? other : color;
    static ContentAlignment Middle(ChartAlignment alignment) => ContentAlignment.MiddleLeft + (int)alignment;
  }

  private void PaintSymbol(IGraphics g, LegendItem item, Rectangle symbol) {
    if (symbol.Width <= 0 || symbol.Height <= 0)
      return;

    if (item.Image.Length > 0) {
      ImagePainter.Fill(g, this, symbol, item.Image, item.BackImageTransparentColor, ChartImageWrapMode.Scaled, default);
      return;
    }

    if (item.ShadowOffset != 0) {
      var offset = this.ScaleOffset(item.ShadowOffset);
      g.DrawShadow(symbol, 0, new(offset, offset), Math.Max(1, Math.Abs(offset) / 2), item.ShadowColor);
    }

    var color = item.Visible ? item.Color : Blend(item.Color, this.BackColor);
    var marker = item.MarkerColor.IsEmpty || !item.Visible ? color : item.MarkerColor;
    var middle = symbol.Top + symbol.Height / 2;
    var center = new Point(symbol.Left + symbol.Width / 2, middle);
    var size = Math.Min(symbol.Height, item.MarkerSize > 0 ? this.Scale(item.MarkerSize) : this.Scale(8));
    var pictured = item.MarkerImage.Length > 0 ? this.Picture(item.MarkerImage, item.MarkerImageTransparentColor) : null;
    switch (item.SymbolType) {
      case LegendSymbolType.Line:
        g.DrawLine(color, symbol.Left, middle, symbol.Right, middle, this.Scale(item.BorderWidth > 0 ? item.BorderWidth : 2), ToDash(item.BorderDashStyle));
        if (pictured is not null)
          DrawPicture();
        else if (item.ShowMarker)
          ChartRenderer.DrawMarker(g, center, item.MarkerStyle, size, marker, item.MarkerBorderColor);
        break;
      case LegendSymbolType.Marker:
        if (pictured is not null)
          DrawPicture();
        else
          ChartRenderer.DrawMarker(g, center, item.MarkerStyle, size, marker, item.MarkerBorderColor);
        break;
      case LegendSymbolType.Circle: {
        var diameter = Math.Min(symbol.Width, symbol.Height);
        g.FillEllipse(color, new(symbol.Left + (symbol.Width - diameter) / 2, symbol.Top, diameter, diameter));
        break;
      }
      default:
        var point = item.Series is { } owner && item.PointIndex >= 0 && item.PointIndex < owner.Points.Count ? owner.Points.Items[item.PointIndex] : null;
        if (item.Series is { } series && !PointPainter.IsPlain(series, point)) {
          Span<Point> corners = [symbol.Location, new(symbol.Right, symbol.Top), new(symbol.Right, symbol.Bottom), new(symbol.Left, symbol.Bottom)];
          PointPainter.Polygon(g, corners, color, series, point);
        } else
          g.FillRectangle(color, symbol);
        if (item.BorderWidth > 0 && !item.BorderColor.IsEmpty)
          SurfacePainter.Frame(g, symbol, item.BorderColor, this.Scale(item.BorderWidth), item.BorderDashStyle);
        break;
    }

    // The marker's image, made smaller where the symbol is.
    void DrawPicture() {
      var share = Math.Min(1, Math.Min((double)symbol.Width / this.Scale(pictured.Width), (double)symbol.Height / this.Scale(pictured.Height)));
      int width = (int)(this.Scale(pictured.Width) * share), height = (int)(this.Scale(pictured.Height) * share);
      g.DrawImage(pictured.Image, new(center.X - width / 2, center.Y - height / 2, width, height));
    }
  }

  /// <summary>The text of a title, turned as it runs.</summary>
  private void DrawTitle(IGraphics g, ChartTitle title, Color color, Rectangle bounds) {
    var orientation = title.ResolvedOrientation;
    if (orientation is not (ChartTextOrientation.Rotated90 or ChartTextOrientation.Rotated270)) {
      this.DrawLines(g, title, color, bounds, title.Alignment, Matrix3x2.Identity);
      return;
    }

    // Laid out lying about the middle of its place, then turned with it; the alignment turns along.
    var center = new Vector2(bounds.X + bounds.Width / 2f, bounds.Y + bounds.Height / 2f);
    var lying = new Rectangle((int)(center.X - bounds.Height / 2f), (int)(center.Y - bounds.Width / 2f), bounds.Height, bounds.Width);
    int across = (int)title.Alignment % 3, down = (int)title.Alignment / 3;
    var turned = (ContentAlignment)(orientation == ChartTextOrientation.Rotated90 ? (2 - across) * 3 + down : across * 3 + 2 - down);
    this.DrawLines(g, title, color, lying, turned, Matrix3x2.CreateRotation(orientation == ChartTextOrientation.Rotated90 ? MathF.PI / 2 : -MathF.PI / 2, center));
  }

  private void DrawLines(IGraphics g, ChartTitle title, Color color, Rectangle bounds, ContentAlignment alignment, Matrix3x2 transform) {
    var lines = title.Lines;
    if (lines.Length > 1) {
      var height = title.LineHeight;
      bounds = bounds with { Y = Along((ChartAlignment)((int)alignment / 3), bounds.Y, Math.Max(0, bounds.Height - height * lines.Length)), Height = height };
    }

    foreach (var line in lines) {
      if (transform.IsIdentity)
        g.DrawText(line, title.ResolvedFont, color, bounds, alignment, TextTrimming.Ellipsis);
      else
        g.DrawText(line, title.ResolvedFont, color, bounds, alignment, TextTrimming.Ellipsis, transform);
      bounds.Y += bounds.Height;
    }
  }

  #endregion
}
