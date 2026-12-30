namespace Hawkynt.NativeForms.Charting;

/// <summary>In which direction an area follows another one (<see cref="ChartArea.AlignmentOrientation"/>).</summary>
[Flags]
public enum ChartAreaAlignmentOrientations : byte {
  /// <summary>In none.</summary>
  None = 0,

  /// <summary>Its left and right edges, for areas over each other.</summary>
  Vertical = 1,

  /// <summary>Its upper and lower edges, for areas side by side.</summary>
  Horizontal = 2,

  /// <summary>In both.</summary>
  All = Vertical | Horizontal,
}

/// <summary>What of an area follows another one (<see cref="ChartArea.AlignmentStyle"/>).</summary>
[Flags]
public enum ChartAreaAlignmentStyles : byte {
  /// <summary>Nothing.</summary>
  None = 0,

  /// <summary>Its outer edges.</summary>
  Position = 1,

  /// <summary>The edges of its plot.</summary>
  PlotPosition = 2,

  /// <summary>The part of the axes that is shown.</summary>
  AxesView = 4,

  /// <summary>Its cursors and their ranges.</summary>
  Cursor = 8,

  /// <summary>All of them.</summary>
  All = Position | PlotPosition | AxesView | Cursor,
}

/// <content>Areas that line up with another one, so that a price and its volume share a time axis.</content>
public partial class ChartArea {
  private sealed class AreaAlignment {
    public string With = string.Empty;
    public ChartAreaAlignmentOrientations Orientation = ChartAreaAlignmentOrientations.Vertical;
    public ChartAreaAlignmentStyles Style = ChartAreaAlignmentStyles.All;
  }

  private AreaAlignment? _alignment;

  /// <summary>The name of the area this one lines up with; empty (the default) for none.</summary>
  public string AlignWithChartArea {
    get => _alignment?.With ?? string.Empty;
    set {
      value ??= string.Empty;
      if (this.AlignWithChartArea == value)
        return;

      (_alignment ??= new()).With = value;
      this.Changed();
    }
  }

  /// <summary>In which direction it lines up.</summary>
  public ChartAreaAlignmentOrientations AlignmentOrientation {
    get => _alignment?.Orientation ?? ChartAreaAlignmentOrientations.Vertical;
    set {
      if (this.AlignmentOrientation == value)
        return;

      (_alignment ??= new()).Orientation = value;
      this.Changed();
    }
  }

  /// <summary>What lines up.</summary>
  public ChartAreaAlignmentStyles AlignmentStyle {
    get => _alignment?.Style ?? ChartAreaAlignmentStyles.All;
    set {
      if (this.AlignmentStyle == value)
        return;

      (_alignment ??= new()).Style = value;
      this.Changed();
    }
  }

  /// <summary>The area this one lines up with, when it does so in a direction and a way.</summary>
  internal ChartArea? AlignedWith(ChartAreaAlignmentOrientations orientation, ChartAreaAlignmentStyles style)
    => _alignment is { With.Length: > 0 } own && (own.Orientation & orientation) != 0 && (own.Style & style) != 0
      && this.Chart?.AreaNamed(own.With) is { } other && !ReferenceEquals(other, this) ? other : null;

  /// <summary>The edges of the plot another area sets, while the area is laid out along with it.</summary>
  internal (int Start, int End)? PlotAcross { get; set; }

  /// <inheritdoc cref="PlotAcross"/>
  internal (int Start, int End)? PlotDown { get; set; }

  /// <summary>Hands a change of a view to the areas that share it.</summary>
  internal void ShareView(ChartAxis axis) {
    if (axis.View is not { } view || axis.AxisType != ChartAxisType.Primary)
      return;

    var orientation = axis.IsXAxis ? ChartAreaAlignmentOrientations.Vertical : ChartAreaAlignmentOrientations.Horizontal;
    for (var i = 0; this.Partner(ref i, orientation, ChartAreaAlignmentStyles.AxesView) is { } area;) {
      var other = (axis.IsXAxis ? area.XAxis : area.YAxis).ScaleView;
      (other.Position, other.Size, other.SizeType) = (view.Position, view.Size, view.SizeType);
    }
  }

  /// <summary>Hands a change of a cursor to the areas that share it.</summary>
  internal void ShareCursor(ChartCursor cursor) {
    var orientation = cursor.IsX ? ChartAreaAlignmentOrientations.Vertical : ChartAreaAlignmentOrientations.Horizontal;
    for (var i = 0; this.Partner(ref i, orientation, ChartAreaAlignmentStyles.Cursor) is { } area;) {
      var other = cursor.IsX ? area.CursorX : area.CursorY;
      (other.Position, other.SelectionStart, other.SelectionEnd) = (cursor.Position, cursor.SelectionStart, cursor.SelectionEnd);
    }
  }

  /// <summary>The next area from <paramref name="index"/> on that lines up with this one or the other way round.</summary>
  private ChartArea? Partner(ref int index, ChartAreaAlignmentOrientations orientation, ChartAreaAlignmentStyles style) {
    if (this.Chart?.AreasOrNull is not { } areas)
      return null;

    while (index < areas.Count) {
      var area = areas[index++];
      if (!ReferenceEquals(area, this) && (ReferenceEquals(area.AlignedWith(orientation, style), this) || ReferenceEquals(this.AlignedWith(orientation, style), area)))
        return area;
    }

    return null;
  }
}
