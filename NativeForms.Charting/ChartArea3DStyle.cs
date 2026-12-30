namespace Hawkynt.NativeForms.Charting;

/// <summary>How the surfaces of a 3-D chart area are shaded.</summary>
public enum ChartLightStyle {
  /// <summary>Every side in the series' colour.</summary>
  None,

  /// <summary>Each side in a fixed shade of the series' colour.</summary>
  Simplistic,

  /// <summary>Shaded by the angle to the light.</summary>
  Realistic,
}

/// <summary>
/// The 3-D settings of a chart area (<see cref="ChartArea.Area3DStyle"/>), with the names, ranges and defaults of
/// DataVisualization. A value outside its range takes the nearest end of it. Areas are drawn flat so far, whatever
/// the settings say (#1096).
/// </summary>
public sealed class ChartArea3DStyle : ChartElement {
  /// <summary>The defaults, for an area to take over.</summary>
  public ChartArea3DStyle() { }

  internal ChartArea3DStyle(ChartArea owner) => this.Parent = owner;

  /// <summary>Whether the area is a 3-D one.</summary>
  public bool Enable3D {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>Whether the axes keep their right angle however the area is turned; turning it on ends <see cref="Perspective"/>.</summary>
  public bool IsRightAngleAxes {
    get => field;
    set {
      if (value)
        this.Perspective = 0;
      this.Set(ref field, value);
    }
  } = true;

  /// <summary>Whether the bars of the series stand side by side instead of behind each other.</summary>
  public bool IsClustered {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>How the surfaces are shaded.</summary>
  public ChartLightStyle LightStyle {
    get => field;
    set => this.Set(ref field, value);
  } = ChartLightStyle.Simplistic;

  /// <summary>How much smaller the far end is, in percent, 0 to 100; anything but 0 ends <see cref="IsRightAngleAxes"/>.</summary>
  public int Perspective {
    get => field;
    set {
      value = Math.Clamp(value, 0, 100);
      if (value != 0)
        this.IsRightAngleAxes = false;
      this.Set(ref field, value);
    }
  }

  /// <summary>The turn around the horizontal axis in degrees, -90 to 90.</summary>
  public int Inclination {
    get => field;
    set => this.Set(ref field, Math.Clamp(value, -90, 90));
  } = 30;

  /// <summary>The turn around the vertical axis in degrees, -180 to 180.</summary>
  public int Rotation {
    get => field;
    set => this.Set(ref field, Math.Clamp(value, -180, 180));
  } = 30;

  /// <summary>The thickness of the walls behind and under the plot in pixels at 96 dpi, 0 to 30.</summary>
  public int WallWidth {
    get => field;
    set => this.Set(ref field, Math.Clamp(value, 0, 30));
  } = 7;

  /// <summary>The depth of the points in percent of their width, 0 to 1000.</summary>
  public int PointDepth {
    get => field;
    set => this.Set(ref field, Math.Clamp(value, 0, 1000));
  } = 100;

  /// <summary>The gap between two rows of points in percent of their width, 0 to 1000.</summary>
  public int PointGapDepth {
    get => field;
    set => this.Set(ref field, Math.Clamp(value, 0, 1000));
  } = 100;

  private void Set<T>(ref T storage, T value) where T : struct {
    if (EqualityComparer<T>.Default.Equals(storage, value))
      return;

    storage = value;
    this.Changed();
  }
}
