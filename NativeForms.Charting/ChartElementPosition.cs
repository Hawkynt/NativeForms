using System.Drawing;

namespace Hawkynt.NativeForms.Charting;

/// <summary>
/// Where a part of a chart is, in percent of what holds it: <see cref="ChartArea.Position"/>,
/// <see cref="ChartTitle.Position"/> and <see cref="ChartLegend.ElementPosition"/> of the chart,
/// <see cref="ChartArea.InnerPlotPosition"/> of the area. Setting a coordinate ends the automatic layout.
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
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>The upper edge, 0 to 100.</summary>
  public float Y {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>The width, 0 to 100.</summary>
  public float Width {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>The height, 0 to 100.</summary>
  public float Height {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>The place as a rectangle in percent.</summary>
  public RectangleF ToRectangleF() => new(this.X, this.Y, this.Width, this.Height);

  /// <summary>Takes a rectangle in percent.</summary>
  public void FromRectangleF(RectangleF rectangle) => (this.X, this.Y, this.Width, this.Height) = (rectangle.X, rectangle.Y, rectangle.Width, rectangle.Height);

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
