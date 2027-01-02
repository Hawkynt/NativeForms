using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Charting;

/// <summary>
/// A plot region of a chart with its own axes; series pick theirs by <see cref="ChartSeries.ChartArea"/>.
/// A chart with no areas uses one implicit area, so a simple chart never has to create one.
/// </summary>
public partial class ChartArea : ChartSurfaceElement {
  /// <summary>An unnamed area.</summary>
  public ChartArea() {
    this.XAxis = new(true, ChartAxisType.Primary) { Parent = this };
    this.YAxis = new(false, ChartAxisType.Primary) { Parent = this };
    this.Y2Axis = new(false, ChartAxisType.Secondary) { Parent = this };
    this.XAxis.MajorGrid.Enabled = false;
  }

  /// <summary>An area named <paramref name="name"/>.</summary>
  public ChartArea(string name) : this() => this.Name = name;

  /// <summary>The category axis along the bottom (along the left edge for bar charts).</summary>
  public ChartAxis XAxis { get; }

  /// <summary>The value axis on the left (along the bottom for bar charts).</summary>
  public ChartAxis YAxis { get; }

  /// <summary>The secondary value axis on the right, for series with <see cref="ChartAxisType.Secondary"/>.</summary>
  public ChartAxis Y2Axis { get; }

  /// <summary>
  /// A second category axis at the opposite side (the top; the right for bar charts), with the range of
  /// the series on it (<see cref="ChartSeries.XAxisType"/>). Without any it is hidden until its <see cref="ChartAxis.Enabled"/>
  /// is <see cref="ChartAxisEnabled.True"/>, and then shows the range of <see cref="XAxis"/> with labels, marks and a title of its own.
  /// </summary>
  public ChartAxis X2Axis => this.SecondX ??= new(true, ChartAxisType.Secondary) { Parent = this };

  /// <summary>The second category axis, or <see langword="null"/> while nobody asked for it.</summary>
  internal ChartAxis? SecondX { get; private set; }

  /// <summary>The plot region's fill; <see cref="Color.Empty"/> leaves the chart's background.</summary>
  public Color BackColor {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Repaint();
    }
  }

  /// <summary>The plot region's frame; <see cref="Color.Empty"/> takes the theme's border colour.</summary>
  public Color BorderColor {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Repaint();
    }
  }

  /// <summary>The frame's width in pixels at 96 dpi; 0 (the default) draws only the axis lines.</summary>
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

  /// <summary>Whether the area and its series are shown.</summary>
  public bool Visible {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Changed();
    }
  } = true;

  /// <summary>Where the area is, in percent of the chart; areas left automatic share the room beside titles and legends.</summary>
  public ChartElementPosition Position {
    get => this.OuterPlace ??= new(this);
    set {
      ArgumentNullException.ThrowIfNull(value);
      if (this.OuterPlace == value)
        return;

      this.OuterPlace = value.For(this);
      this.Changed();
    }
  }

  /// <summary>Whether <see cref="ChartAxis.IsLabelAutoFit"/> gives the labels of all axes the size of the smallest.</summary>
  public bool IsSameFontSizeForAllAxes {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Changed();
    }
  }

  /// <summary>Where the plot is, in percent of the area; automatic leaves the axes the room their labels need.</summary>
  public ChartElementPosition InnerPlotPosition {
    get => this.InnerPlace ??= new(this);
    set {
      ArgumentNullException.ThrowIfNull(value);
      if (this.InnerPlace == value)
        return;

      this.InnerPlace = value.For(this);
      this.Changed();
    }
  }

  /// <summary>The axes: the categories, the values, and the second axis of each.</summary>
  public ChartAxis[] Axes => [this.XAxis, this.YAxis, this.X2Axis, this.Y2Axis];

  /// <summary>Works out the ranges of the axes now, so that they can be read, instead of with the next paint.</summary>
  public void RecalculateAxesScale() => this.Chart?.UpdateLayout();

  /// <summary>A line and a range at values of the category axis, picked by the user or the application.</summary>
  public ChartCursor CursorX => this.X ??= new(this, true);

  /// <summary>A line and a range at values of a value axis, picked by the user or the application.</summary>
  public ChartCursor CursorY => this.Y ??= new(this, false);

  internal ChartCursor? X { get; private set; }
  internal ChartCursor? Y { get; private set; }

  /// <summary>The 3-D settings of the area.</summary>
  public ChartArea3DStyle Area3DStyle {
    get => this.Style3D ??= new(this);
    set {
      ArgumentNullException.ThrowIfNull(value);
      if (this.Style3D == value)
        return;

      value.Parent = this;
      this.Style3D = value;
      this.Changed();
    }
  }

  /// <summary>The middle of a series in the depth of a 3-D area, in percent from the back wall; 0 where the area is flat.</summary>
  public float GetSeriesZPosition(ChartSeries series) => (float)this.PlaceInDepth(series).Middle;

  /// <summary>The depth of a series in percent of a 3-D area's; 0 where the area is flat.</summary>
  public float GetSeriesDepth(ChartSeries series) => (float)this.PlaceInDepth(series).Depth;

  /// <summary>
  /// Moves places of the flat chart to where a 3-D area shows them, for handlers of <see cref="Chart.PostPaint"/> that draw on it:
  /// X and Y in percent of the chart, Z in percent of the area's depth from the back wall. In a flat area they stay as they are.
  /// </summary>
  public void TransformPoints(ChartPoint3D[] points) {
    ArgumentNullException.ThrowIfNull(points);
    if (this.Parent is not Chart chart)
      return;

    chart.EnsureLayout(null);
    if (this.Context.Scene is not { } scene)
      return;

    var size = chart.Extent;
    foreach (var point in points) {
      var at = scene.Project(point.X * size.Width / 100.0, point.Y * size.Height / 100.0, point.Z * scene.Depth / 100);
      (point.X, point.Y) = (at.X * 100 / Math.Max(1, size.Width), at.Y * 100 / Math.Max(1, size.Height));
    }
  }

  private (double Middle, double Depth) PlaceInDepth(ChartSeries series) {
    ArgumentNullException.ThrowIfNull(series);
    (this.Parent as Chart)?.EnsureLayout(null);
    return this.Context.Scene?.PlaceOf(series) ?? default;
  }

  /// <summary>The 3-D settings, or <see langword="null"/> while nobody asked for them.</summary>
  internal ChartArea3DStyle? Style3D { get; private set; }

  internal ChartElementPosition? OuterPlace { get; private set; }
  internal ChartElementPosition? InnerPlace { get; private set; }

  /// <summary>What the last layout pass computed for the area.</summary>
  internal ChartRenderContext Context { get; } = new();
}

/// <summary>The chart areas of a chart.</summary>
public sealed class ChartAreaCollection : ChartNamedElementCollection<ChartArea> {
  internal ChartAreaCollection(Chart owner) : base(owner, static () => new ChartArea()) { }
}

/// <summary>A text over, under or beside the chart areas.</summary>
public class ChartTitle : ChartSurfaceElement {
  /// <summary>An empty title.</summary>
  public ChartTitle() { }

  /// <summary>A title showing <paramref name="text"/>.</summary>
  public ChartTitle(string text) => this.Text = text;

  /// <summary>The text.</summary>
  public string Text {
    get => field;
    set {
      value ??= string.Empty;
      if (field == value)
        return;

      field = value;
      this.Changed();
    }
  } = string.Empty;

  /// <summary>The font; <see langword="null"/> takes the chart's, larger and bold for the first title.</summary>
  public Font? Font {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Changed();
    }
  }

  /// <summary>The colour; <see cref="Color.Empty"/> takes the theme's text colour.</summary>
  public Color ForeColor {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Repaint();
    }
  }

  /// <summary>The colour behind the title; <see cref="Color.Empty"/> leaves the chart's background.</summary>
  public Color BackColor {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Repaint();
    }
  }

  /// <summary>The colour of the line around the title; <see cref="Color.Empty"/> takes the theme's border colour.</summary>
  public Color BorderColor {
    get => this.Surface?.BorderColor ?? default;
    set {
      if (this.BorderColor == value)
        return;

      (this.Surface ??= new()).BorderColor = value;
      this.Repaint();
    }
  }

  /// <summary>The width of the line around the title in pixels at 96 dpi; 0 (the default) draws none.</summary>
  public int BorderWidth {
    get => this.Surface?.BorderWidth ?? 0;
    set {
      value = Math.Max(0, value);
      if (this.BorderWidth == value)
        return;

      (this.Surface ??= new()).BorderWidth = value;
      this.Repaint();
    }
  }

  /// <summary>The side of the chart the title sits on (<see cref="ChartDocking.Top"/>, <see cref="ChartDocking.Bottom"/>, <see cref="ChartDocking.Left"/> or <see cref="ChartDocking.Right"/>).</summary>
  public ChartDocking Docking {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Changed();
    }
  } = ChartDocking.Top;

  /// <summary>How the text is aligned in its band.</summary>
  public ContentAlignment Alignment {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Repaint();
    }
  } = ContentAlignment.MiddleCenter;

  /// <summary>Where the title is, in percent of the chart, instead of at its side; it then takes no room from the areas.</summary>
  public ChartElementPosition Position {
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

  /// <summary>The name of the <see cref="ChartArea"/> the title is placed by; empty (or unknown) places it by the chart.</summary>
  public string DockedToChartArea {
    get => field;
    set => this.Set(ref field, value ?? string.Empty);
  } = string.Empty;

  /// <summary>Whether a title with <see cref="DockedToChartArea"/> lies on the plot of the area, or beside its axes.</summary>
  public bool IsDockedInsideChartArea {
    get => field;
    set => this.Set(ref field, value);
  } = true;

  /// <summary>How far the title is moved, down at the top and bottom and right at the other sides, in percent of the chart (-100 to 100).</summary>
  public int DockingOffset {
    get => field;
    set => this.Set(ref field, Math.Clamp(value, -100, 100));
  }

  /// <summary>How the text runs; automatic turns it at the left and right.</summary>
  public ChartTextOrientation TextOrientation {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>How the text runs on its side of the chart.</summary>
  internal ChartTextOrientation ResolvedOrientation => (this.TextOrientation, this.Docking) switch {
    (ChartTextOrientation.Auto, ChartDocking.Left) => ChartTextOrientation.Rotated270,
    (ChartTextOrientation.Auto, ChartDocking.Right) => ChartTextOrientation.Rotated90,
    (ChartTextOrientation.Auto, _) => ChartTextOrientation.Horizontal,
    var (orientation, _) => orientation,
  };

  /// <summary>The tip shown while the pointer rests on the title.</summary>
  public string ToolTip {
    get => field;
    set => field = value ?? string.Empty;
  } = string.Empty;

  /// <summary>Whether the title is shown.</summary>
  public bool Visible {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Changed();
    }
  } = true;

  /// <summary>The lines the text is drawn in: those of the text (broken at a line feed or a written <c>\n</c>, as in Windows Forms), or a letter each when they are stacked.</summary>
  internal string[] Lines { get; set; } = [];

  /// <summary>The height of each of <see cref="Lines"/>.</summary>
  internal int LineHeight { get; set; }

  /// <summary>Where the last layout pass put the title.</summary>
  internal Rectangle Bounds { get; set; }

  /// <summary>The font the last layout pass resolved.</summary>
  internal Font ResolvedFont { get; set; }
}

/// <summary>The titles of a chart.</summary>
public sealed class ChartTitleCollection : ChartNamedElementCollection<ChartTitle> {
  internal ChartTitleCollection(Chart owner) : base(owner, static () => new ChartTitle()) { }
}
