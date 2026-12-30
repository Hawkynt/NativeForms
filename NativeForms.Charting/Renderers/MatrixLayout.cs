using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Charting.Renderers;

/// <summary>What the charts of cells share: names of columns and rows around the cells, and a key of the shades beside them.</summary>
internal static class MatrixLayout {
  /// <summary>Adds the names of columns (below) and rows (left) and the key (right); returns where the cells go.</summary>
  public static Rectangle Frame(ChartRenderContext context, ChartShapes shapes, int columns, int rows, Func<int, string>? columnName, Func<int, string>? rowName, Func<double, Color>? shade = null, string? low = null, string? high = null, bool square = false) {
    var font = context.Chart!.Font;
    var ink = context.Theme.ControlText;
    var bounds = context.Bounds;
    var gap = context.Scale(4);
    var line = context.MeasureText("0", font).Height;
    int left = 0, right = 0, bottom = 0, widest = 0, keyWidth = 0;
    if (rowName is not null) {
      for (var r = 0; r < rows; ++r)
        left = Math.Max(left, context.MeasureText(rowName(r), font).Width);
      left = left == 0 ? 0 : Math.Min(left, bounds.Width / 3) + gap;
    }

    if (columnName is not null) {
      for (var c = 0; c < columns; ++c)
        widest = Math.Max(widest, context.MeasureText(columnName(c), font).Width);
      bottom = widest == 0 ? 0 : line + gap;
    }

    if (shade is not null) {
      keyWidth = Math.Max(context.MeasureText(low!, font).Width, context.MeasureText(high!, font).Width);
      right = keyWidth + context.Scale(12) + gap * 3;
    }

    var plot = new Rectangle(bounds.X + left, bounds.Y, Math.Max(1, bounds.Width - left - right), Math.Max(1, bounds.Height - bottom));
    if (square) {
      var cell = Math.Max(1, Math.Min(plot.Width / columns, plot.Height / rows));
      plot = new(plot.X + (plot.Width - cell * columns) / 2, plot.Y + (plot.Height - cell * rows) / 2, cell * columns, cell * rows);
    }

    context.PlotArea = plot;
    if (left > 0) {
      var end = int.MinValue;
      for (var r = 0; r < rows; ++r) {
        var cell = Cell(plot, columns, rows, 0, r, 0);
        var y = cell.Y + (cell.Height - line) / 2;
        if (y < end)
          continue;

        shapes.Text(rowName!(r), font, ink, new(plot.X - left, y, left - gap, line), ContentAlignment.MiddleRight);
        end = y + line - 2;
      }
    }

    if (bottom > 0) {
      var end = int.MinValue;
      for (var c = 0; c < columns; ++c) {
        var cell = Cell(plot, columns, rows, c, 0, 0);
        var name = columnName!(c);
        var width = context.MeasureText(name, font).Width;
        var x = cell.X + (cell.Width - width) / 2;
        if (x < end || width == 0)
          continue;

        shapes.Text(name, font, ink, new(x, plot.Bottom + gap / 2, width, line));
        end = x + width + gap;
      }
    }

    if (shade is null)
      return plot;

    // The key: as high as the cells, but no higher than a hand's breadth.
    var height = Math.Min(plot.Height, context.Scale(120));
    var bar = new Rectangle(plot.Right + gap * 2, plot.Y + (plot.Height - height) / 2, context.Scale(12), height);
    const int steps = 24;
    for (var i = 0; i < steps; ++i) {
      int from = bar.Bottom - i * bar.Height / steps, to = bar.Bottom - (i + 1) * bar.Height / steps;
      shapes.Rectangle(-1, -1, new(bar.X, to, bar.Width, from - to), shade(i / (steps - 1.0)));
    }

    shapes.Text(high!, font, ink, new(bar.Right + gap, bar.Y, keyWidth, line), ContentAlignment.MiddleLeft);
    if (height > line * 2)
      shapes.Text(low!, font, ink, new(bar.Right + gap, bar.Bottom - line, keyWidth, line), ContentAlignment.MiddleLeft);
    return plot;
  }

  /// <summary>The cell in a column and row, less a gap to its right and below.</summary>
  public static Rectangle Cell(Rectangle plot, int columns, int rows, int column, int row, int gap) {
    int left = plot.X + (int)((long)plot.Width * column / columns), top = plot.Y + (int)((long)plot.Height * row / rows);
    return new(left, top, Math.Max(1, plot.X + (int)((long)plot.Width * (column + 1) / columns) - left - gap), Math.Max(1, plot.Y + (int)((long)plot.Height * (row + 1) / rows) - top - gap));
  }
}
