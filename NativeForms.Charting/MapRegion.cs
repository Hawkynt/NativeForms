using System.Drawing;

namespace Hawkynt.NativeForms.Charting;

/// <summary>
/// A region of a map: its outline in the map's coordinates (from 0 to 100 to the right and upwards unless the axes say
/// otherwise), its name and the value a <see cref="ChartType.Choropleth"/> shades it by.
/// </summary>
public class MapRegion : ChartPoint {
  /// <summary>A region named <paramref name="name"/> inside <paramref name="outline"/>.</summary>
  public MapRegion(string name, double value, params PointF[] outline) : base(0, value) {
    ArgumentNullException.ThrowIfNull(outline);
    this.AxisLabel = name;
    _outline = outline;
  }

  /// <summary>A rectangular region.</summary>
  public MapRegion(string name, double value, RectangleF bounds)
    : this(name, value, new PointF(bounds.Left, bounds.Top), new(bounds.Right, bounds.Top), new(bounds.Right, bounds.Bottom), new(bounds.Left, bounds.Bottom)) { }

  private PointF[] _outline;

  /// <summary>The corners of the region, in order.</summary>
  public PointF[] Outline {
    get => _outline;
    set {
      ArgumentNullException.ThrowIfNull(value);
      _outline = value;
      this.Changed();
    }
  }
}
