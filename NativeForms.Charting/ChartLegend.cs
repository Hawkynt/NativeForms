using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Charting;

/// <summary>
/// A key to the series (or, for a pie, to the slices): a symbol and a text per item, docked at a side of
/// the chart. Series pick theirs by <see cref="ChartSeries.Legend"/>; a chart with no legends uses one
/// implicit legend on the right.
/// </summary>
public class ChartLegend : ChartSurfaceElement {
  /// <summary>An unnamed legend.</summary>
  public ChartLegend() { }

  /// <summary>A legend named <paramref name="name"/>.</summary>
  public ChartLegend(string name) => this.Name = name;

  /// <summary>Where the legend sits.</summary>
  public ChartDocking Position {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Changed();
    }
  } = ChartDocking.Right;

  /// <summary>Whether the legend is shown.</summary>
  public bool Visible {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Changed();
    }
  } = true;

  /// <summary>The items' font; <see langword="null"/> takes the chart's.</summary>
  public Font? Font {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Changed();
    }
  }

  /// <summary>The items' text colour; <see cref="Color.Empty"/> takes the theme's text colour.</summary>
  public Color TextColor {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Repaint();
    }
  }

  /// <summary>The legend's background; <see cref="Color.Empty"/> leaves the chart's.</summary>
  public Color BackgroundColor {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Repaint();
    }
  }

  /// <summary>The frame's colour; <see cref="Color.Empty"/> takes the theme's border colour.</summary>
  public Color BorderColor {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Repaint();
    }
  }

  /// <summary>The frame's width in pixels at 96 dpi; 0 (the default) draws no frame.</summary>
  public int BorderWidth {
    get => field;
    set {
      value = Math.Max(0, value);
      if (field == value)
        return;

      field = value;
      this.Repaint();
    }
  }

  /// <summary>The room inside the frame, in pixels at 96 dpi.</summary>
  public int Padding {
    get => field;
    set {
      value = Math.Max(0, value);
      if (field == value)
        return;

      field = value;
      this.Changed();
    }
  } = 6;

  /// <summary>The gap between items and between a symbol and its text, in pixels at 96 dpi.</summary>
  public int ItemSpacing {
    get => field;
    set {
      value = Math.Max(0, value);
      if (field == value)
        return;

      field = value;
      this.Changed();
    }
  } = 6;

  /// <summary>The symbol's width in pixels at 96 dpi.</summary>
  public int SymbolWidth {
    get => field;
    set {
      value = Math.Max(4, value);
      if (field == value)
        return;

      field = value;
      this.Changed();
    }
  } = 20;

  /// <summary>The symbol's height in pixels at 96 dpi.</summary>
  public int SymbolHeight {
    get => field;
    set {
      value = Math.Max(4, value);
      if (field == value)
        return;

      field = value;
      this.Changed();
    }
  } = 10;

  /// <summary>
  /// Whether items stack (<see cref="ChartOrientation.Vertical"/>) or run in rows (<see cref="ChartOrientation.Horizontal"/>);
  /// <see langword="null"/> (the default) stacks them at the left and right and runs them at the top and bottom.
  /// </summary>
  public ChartOrientation? Orientation {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Changed();
    }
  }

  /// <summary>Whether a legend in a column takes a smaller font when its items would be cut off or left out.</summary>
  public bool IsTextAutoFit {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Changed();
    }
  } = true;

  /// <summary>The smallest font <see cref="IsTextAutoFit"/> takes, in points.</summary>
  public int AutoFitMinFontSize {
    get => field;
    set {
      value = Math.Max(5, value);
      if (field == value)
        return;

      field = value;
      this.Changed();
    }
  } = 7;

  /// <summary>The top left corner of a <see cref="ChartDocking.Floating"/> legend, in the chart's coordinates.</summary>
  public Point FloatingPosition {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Changed();
    }
  }

  /// <summary>Whether hovering an item highlights its series.</summary>
  public bool InteractiveHighlight { get; set; } = true;

  /// <summary>Whether clicking an item hides or shows its series (or slice).</summary>
  public bool AllowToggle { get; set; } = true;

  /// <summary>The items the last layout pass listed.</summary>
  internal List<LegendItem> Items { get; } = [];

  /// <summary>Where the last layout pass put the legend.</summary>
  internal Rectangle Bounds { get; set; }

  /// <summary>The font the last layout pass resolved.</summary>
  internal Font ResolvedFont { get; set; }

  /// <summary>The item at a point of the chart, or -1.</summary>
  internal int HitTest(Point point) {
    for (var i = 0; i < this.Items.Count; ++i)
      if (this.Items[i].Bounds.Contains(point))
        return i;

    return -1;
  }
}

/// <summary>The legends of a chart.</summary>
public sealed class ChartLegendCollection : ChartNamedElementCollection<ChartLegend> {
  internal ChartLegendCollection(Chart owner) : base(owner, static () => new ChartLegend()) { }
}

/// <summary>One entry of a legend: a symbol in the series' (or slice's) colour and a text.</summary>
public sealed class LegendItem {
  /// <summary>An empty item.</summary>
  public LegendItem() { }

  /// <summary>An item with a text, a colour and a symbol.</summary>
  public LegendItem(string text, Color color, LegendSymbolType symbolType = LegendSymbolType.Rectangle) {
    this.Text = text;
    this.Color = color;
    this.SymbolType = symbolType;
  }

  /// <summary>The text.</summary>
  public string Text { get; set; } = string.Empty;

  /// <summary>The symbol's colour.</summary>
  public Color Color { get; set; }

  /// <summary>The symbol.</summary>
  public LegendSymbolType SymbolType { get; set; } = LegendSymbolType.Rectangle;

  /// <summary>Whether what the item stands for is shown; a hidden one is drawn faded.</summary>
  public bool Visible { get; set; } = true;

  /// <summary>Whether a line symbol carries the series' marker.</summary>
  public bool ShowMarker { get; set; }

  /// <summary>The marker a line symbol carries.</summary>
  public ChartMarkerStyle MarkerStyle { get; set; }

  /// <summary>The series the item stands for.</summary>
  public ChartSeries? Series { get; set; }

  /// <summary>The point the item stands for (a pie slice), or -1 for the whole series.</summary>
  public int PointIndex { get; set; } = -1;

  /// <summary>Any value the renderer wants to keep with the item.</summary>
  public object? Tag { get; set; }

  /// <summary>Where the item was laid out, in the chart's coordinates.</summary>
  public Rectangle Bounds { get; internal set; }

  /// <summary>Where its symbol was laid out.</summary>
  internal Rectangle SymbolBounds { get; set; }

  /// <summary>Where its text was laid out.</summary>
  internal Rectangle TextBounds { get; set; }
}
