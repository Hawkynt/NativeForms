using System.Drawing;

namespace Hawkynt.NativeForms.Charting;

/// <summary>
/// Where a part of a chart is, in percent of what holds it: <see cref="ChartArea.Position"/>,
/// <see cref="ChartTitle.Position"/> and <see cref="ChartLegend.ElementPosition"/> of the chart,
/// <see cref="ChartArea.InnerPlotPosition"/> of the area. Setting a coordinate ends the automatic layout; until then the
/// coordinates tell where the last layout put it.
/// </summary>
public sealed class ChartElementPosition : ChartElement {
  /// <summary>An automatic place.</summary>
  public ChartElementPosition() { }

  /// <summary>A place in percent of what holds the element.</summary>
  public ChartElementPosition(float x, float y, float width, float height) => (this.X, this.Y, this.Width, this.Height) = (x, y, width, height);

  internal ChartElementPosition(ChartElement owner) => this.Parent = owner;

  /// <summary>Hands the place to an element.</summary>
  internal ChartElementPosition For(ChartElement owner) {
    this.Parent = owner;
    return this;
  }

  /// <summary>Whether the chart finds the place itself (the default).</summary>
  public bool Auto {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Changed();
    }
  } = true;

  /// <summary>The left edge, 0 to 100.</summary>
  public float X {
    get => this.Laid is { } laid ? laid.X : field;
    set => this.Set(ref field, value);
  }

  /// <summary>The upper edge, 0 to 100.</summary>
  public float Y {
    get => this.Laid is { } laid ? laid.Y : field;
    set => this.Set(ref field, value);
  }

  /// <summary>The width, 0 to 100.</summary>
  public float Width {
    get => this.Laid is { } laid ? laid.Width : field;
    set => this.Set(ref field, value);
  }

  /// <summary>The height, 0 to 100.</summary>
  public float Height {
    get => this.Laid is { } laid ? laid.Height : field;
    set => this.Set(ref field, value);
  }

  /// <summary>The right edge.</summary>
  public float Right => this.X + this.Width;

  /// <summary>The lower edge.</summary>
  public float Bottom => this.Y + this.Height;

  /// <summary>The width and the height.</summary>
  public SizeF Size => new(this.Width, this.Height);

  /// <summary>The place as a rectangle in percent.</summary>
  public RectangleF ToRectangleF() => new(this.X, this.Y, this.Width, this.Height);

  /// <summary>Takes a rectangle in percent.</summary>
  public void FromRectangleF(RectangleF rectangle) => (this.X, this.Y, this.Width, this.Height) = (rectangle.X, rectangle.Y, rectangle.Width, rectangle.Height);

  /// <summary>Where the last layout put an element that finds its place itself, or <see langword="null"/>.</summary>
  private RectangleF? Laid {
    get {
      if (!this.Auto || this.Parent is not ChartElement { Chart: { } chart } owner)
        return null;

      var (place, outer) = owner switch {
        ChartArea area when ReferenceEquals(area.InnerPlace, this) => (area.Context.PlotArea, area.Context.Bounds),
        ChartArea area => (area.Context.Bounds, new(Point.Empty, chart.Extent)),
        ChartLegend legend => (legend.Bounds, new(Point.Empty, chart.Extent)),
        ChartTitle title => (title.Bounds, new(Point.Empty, chart.Extent)),
        _ => (Rectangle.Empty, Rectangle.Empty),
      };
      return place.IsEmpty || outer.IsEmpty ? null
        : new((place.X - outer.X) * 100f / outer.Width, (place.Y - outer.Y) * 100f / outer.Height, place.Width * 100f / outer.Width, place.Height * 100f / outer.Height);
    }
  }

  private void Set(ref float storage, float value) {
    storage = float.IsFinite(value) ? Math.Clamp(value, 0, 100) : 0;
    this.Auto = false;
    this.Changed();
  }

  /// <summary>Whether it says how large the element is, not only where it starts.</summary>
  internal bool HasSize => this.Width > 0 && this.Height > 0;

  /// <summary>The place in pixels inside <paramref name="outer"/>, at least a pixel large and never outside it.</summary>
  internal Rectangle Within(Rectangle outer) {
    int left = outer.X + (int)Math.Round(outer.Width * (double)this.X / 100), top = outer.Y + (int)Math.Round(outer.Height * (double)this.Y / 100);
    var right = outer.X + (int)Math.Round(outer.Width * Math.Min(100, (double)this.X + this.Width) / 100);
    var bottom = outer.Y + (int)Math.Round(outer.Height * Math.Min(100, (double)this.Y + this.Height) / 100);
    return new(left, top, Math.Max(1, right - left), Math.Max(1, bottom - top));
  }
}
