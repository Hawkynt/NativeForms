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
  /// The same setting as <see cref="LegendStyle"/>.
  /// </summary>
  public ChartOrientation? Orientation {
    get => this.LegendStyle switch {
      LegendStyle.Column => ChartOrientation.Vertical,
      LegendStyle.Row => ChartOrientation.Horizontal,
      _ => null,
    };
    set => this.LegendStyle = value switch {
      ChartOrientation.Vertical => LegendStyle.Column,
      ChartOrientation.Horizontal => LegendStyle.Row,
      _ => LegendStyle.Table,
    };
  }

  /// <summary>Whether items stack, run in rows, or as <see cref="TableStyle"/> says.</summary>
  public LegendStyle LegendStyle {
    get => field;
    set => this.Set(ref field, value);
  } = LegendStyle.Table;

  /// <summary>The shape of a legend whose <see cref="LegendStyle"/> is <see cref="LegendStyle.Table"/>; automatic goes by its side.</summary>
  public LegendTableStyle TableStyle {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>Whether the items run as the series were added or the other way round; automatic turns them round where series stack upwards.</summary>
  public LegendItemOrder LegendItemOrder {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>Whether the legend sits at the start (left or top), the centre or the end of its side.</summary>
  public ChartAlignment Alignment {
    get => field;
    set => this.Set(ref field, value);
  } = ChartAlignment.Center;

  /// <summary>Where the legend is, in percent of the chart, instead of at its side; it then takes no room from the areas.</summary>
  public ChartElementPosition ElementPosition {
    get => this.Place ??= new(this);
    set {
      ArgumentNullException.ThrowIfNull(value);
      if (this.Place == value)
        return;

      this.Place = value.For(this);
      this.Changed();
    }
  }

  internal ChartElementPosition? Place { get; private set; }

  /// <summary>The name of the <see cref="ChartArea"/> the legend is placed by; empty (or unknown) places it by the chart.</summary>
  public string DockedToChartArea {
    get => field;
    set => this.Set(ref field, value ?? string.Empty);
  } = string.Empty;

  /// <summary>Whether a legend with <see cref="DockedToChartArea"/> lies on the plot of the area, or beside its axes.</summary>
  public bool IsDockedInsideChartArea {
    get => field;
    set => this.Set(ref field, value);
  } = true;

  /// <summary>What few legends have; <see langword="null"/> until it is used.</summary>
  internal LegendDetails? Details { get; private set; }

  private LegendDetails NeedDetails => this.Details ??= new();

  /// <summary>The heading of the legend.</summary>
  public string Title {
    get => this.Details?.Title ?? string.Empty;
    set => this.SetDetail(this.Title, value ?? string.Empty, static (d, v) => d.Title = v);
  }

  /// <summary>The heading's font; <see langword="null"/> takes the items', bold.</summary>
  public Font? TitleFont {
    get => this.Details?.TitleFont;
    set => this.SetDetail(this.TitleFont, value, static (d, v) => d.TitleFont = v);
  }

  /// <summary>The heading's colour; <see cref="Color.Empty"/> takes that of the items.</summary>
  public Color TitleForeColor {
    get => this.Details?.TitleForeColor ?? default;
    set => this.SetDetail(this.TitleForeColor, value, static (d, v) => d.TitleForeColor = v);
  }

  /// <summary>The colour behind the heading; <see cref="Color.Empty"/> leaves the legend's.</summary>
  public Color TitleBackColor {
    get => this.Details?.TitleBackColor ?? default;
    set => this.SetDetail(this.TitleBackColor, value, static (d, v) => d.TitleBackColor = v);
  }

  /// <summary>How the heading is aligned.</summary>
  public ChartAlignment TitleAlignment {
    get => this.Details?.TitleAlignment ?? ChartAlignment.Center;
    set => this.SetDetail(this.TitleAlignment, value, static (d, v) => d.TitleAlignment = v);
  }

  /// <summary>The line under the heading.</summary>
  public LegendSeparatorStyle TitleSeparator {
    get => this.Details?.TitleSeparator ?? default;
    set => this.SetDetail(this.TitleSeparator, value, static (d, v) => d.TitleSeparator = v);
  }

  /// <summary>The colour of <see cref="TitleSeparator"/>; <see cref="Color.Empty"/> takes that of the text.</summary>
  public Color TitleSeparatorColor {
    get => this.Details?.TitleSeparatorColor ?? default;
    set => this.SetDetail(this.TitleSeparatorColor, value, static (d, v) => d.TitleSeparatorColor = v);
  }

  /// <summary>The line under the headers of <see cref="CellColumns"/>.</summary>
  public LegendSeparatorStyle HeaderSeparator {
    get => this.Details?.HeaderSeparator ?? default;
    set => this.SetDetail(this.HeaderSeparator, value, static (d, v) => d.HeaderSeparator = v);
  }

  /// <summary>The colour of <see cref="HeaderSeparator"/>; <see cref="Color.Empty"/> takes that of the text.</summary>
  public Color HeaderSeparatorColor {
    get => this.Details?.HeaderSeparatorColor ?? default;
    set => this.SetDetail(this.HeaderSeparatorColor, value, static (d, v) => d.HeaderSeparatorColor = v);
  }

  /// <summary>The line between items that stand side by side.</summary>
  public LegendSeparatorStyle ItemColumnSeparator {
    get => this.Details?.ItemSeparator ?? default;
    set => this.SetDetail(this.ItemColumnSeparator, value, static (d, v) => d.ItemSeparator = v);
  }

  /// <summary>The colour of <see cref="ItemColumnSeparator"/>; <see cref="Color.Empty"/> takes that of the text.</summary>
  public Color ItemColumnSeparatorColor {
    get => this.Details?.ItemSeparatorColor ?? default;
    set => this.SetDetail(this.ItemColumnSeparatorColor, value, static (d, v) => d.ItemSeparatorColor = v);
  }

  /// <summary>Whether every second row has a background of its own.</summary>
  public bool InterlacedRows {
    get => this.Details?.InterlacedRows ?? false;
    set => this.SetDetail(this.InterlacedRows, value, static (d, v) => d.InterlacedRows = v);
  }

  /// <summary>The background of every second row; <see cref="Color.Empty"/> takes a quiet shade.</summary>
  public Color InterlacedRowsColor {
    get => this.Details?.InterlacedRowsColor ?? default;
    set => this.SetDetail(this.InterlacedRowsColor, value, static (d, v) => d.InterlacedRowsColor = v);
  }

  /// <summary>Whether items side by side take the same width each.</summary>
  public bool IsEquallySpacedItems {
    get => this.Details?.EquallySpaced ?? false;
    set => this.SetDetail(this.IsEquallySpacedItems, value, static (d, v) => d.EquallySpaced = v);
  }

  /// <summary>Items of the application's own, after those of the series.</summary>
  public LegendItemCollection CustomItems => this.NeedDetails.CustomItems ??= new(this);

  /// <summary>
  /// The columns an item of a series consists of, with a symbol or a text such as <c>#LEGENDTEXT</c> or <c>#TOTAL{N0}</c>
  /// each; without any it is the symbol and the text.
  /// </summary>
  public LegendCellColumnCollection CellColumns => this.NeedDetails.CellColumns ??= new(this);

  private void SetDetail<T>(T old, T value, Action<LegendDetails, T> set) {
    if (EqualityComparer<T>.Default.Equals(old, value))
      return;

    set(this.NeedDetails, value);
    this.Changed();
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
