using System.Drawing;

namespace Hawkynt.NativeForms.Charting;

/// <summary>A place in a 3-D chart area, for <see cref="ChartArea.TransformPoints"/>.</summary>
public sealed class ChartPoint3D {
  /// <summary>The place at the top left of the chart, on the back wall.</summary>
  public ChartPoint3D() { }

  /// <summary>A place in percent of the chart and of the area's depth.</summary>
  public ChartPoint3D(float x, float y, float z) => (this.X, this.Y, this.Z) = (x, y, z);

  /// <summary>Across the chart, in percent.</summary>
  public float X { get; set; }

  /// <summary>Down the chart, in percent.</summary>
  public float Y { get; set; }

  /// <summary>From the back wall to the viewer, in percent of the area's depth.</summary>
  public float Z { get; set; }

  /// <summary><see cref="X"/> and <see cref="Y"/>.</summary>
  public PointF PointF {
    get => new(this.X, this.Y);
    set => (this.X, this.Y) = (value.X, value.Y);
  }
}
