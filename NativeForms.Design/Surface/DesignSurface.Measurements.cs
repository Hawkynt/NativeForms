using System.Drawing;
using System.Globalization;

namespace Hawkynt.NativeForms.Design;

/// <summary>
/// One distance shown while Alt is held over a component: from an edge of the primary selection to
/// the facing edge of the hovered component (a gap), to the matching edge where the two overlap or
/// nest, or to the padded client area of its container.
/// </summary>
/// <param name="Reference">The component measured to: the hovered one, or the container.</param>
/// <param name="ToParent">Whether this is a distance to the container's padded client area.</param>
/// <param name="Side">The side of the selected control the distance is on.</param>
/// <param name="Distance">The distance in design pixels, never negative.</param>
/// <param name="Line">Where the distance runs, in surface coordinates, labelled with it.</param>
public readonly record struct DesignMeasurement(string Reference, bool ToParent, AnchorStyles Side, int Distance, SnapLine Line) {
  /// <summary>The reference edge in the selected control's parent coordinates.</summary>
  internal int Edge { get; init; }

  /// <summary>+1 when the selected edge lies inside the reference edge's side, -1 when beyond it.</summary>
  internal int Sign { get; init; }
}

public sealed partial class DesignSurface {
  private IReadOnlyList<DesignMeasurement> _measurements = [];
  private Point _pointer;
  private bool _measuring;

  /// <summary>
  /// The distances shown while Alt is held over a component with a control selected; empty otherwise.
  /// Releasing Alt (<see cref="KeyUp"/>), moving without it or leaving the form hides them.
  /// </summary>
  public IReadOnlyList<DesignMeasurement> Measurements => _measurements;

  /// <summary>
  /// A key came up: releasing Alt hides the measurements. A release the backend could not name
  /// (<see cref="Keys.None"/>, how GTK reports a bare modifier) counts as one too, since its
  /// modifiers still show the key that went up.
  /// </summary>
  /// <returns>Whether the release changed what is shown.</returns>
  public bool KeyUp(Keys key, KeyModifiers modifiers) {
    if ((key & Keys.KeyCode) is not (Keys.Menu or Keys.None) && (modifiers & KeyModifiers.Alt) != 0)
      return false;

    return this.HideMeasurements();
  }

  /// <summary>Hides the measurements, as releasing Alt does.</summary>
  /// <returns>Whether any were shown.</returns>
  public bool HideMeasurements() {
    _measuring = false;
    return this.ShowMeasurements([]);
  }

  /// <summary>
  /// Moves the primary selection so that a measurement becomes <paramref name="distance"/>, as one undo
  /// step. A docked control or the form cannot move: nothing changes.
  /// </summary>
  /// <returns>Whether the document changed.</returns>
  public bool SetMeasurement(DesignMeasurement measurement, int distance) {
    ArgumentOutOfRangeException.ThrowIfNegative(distance);
    if (this.Selection.Primary is not { } name || !this.IsMovable(name))
      return false;

    var control = this.Scene.Find(name)!;
    var bounds = DesignScene.VisualBounds(control);
    var edge = measurement.Edge + measurement.Sign * distance * (measurement.Side is AnchorStyles.Left or AnchorStyles.Top ? 1 : -1);
    switch (measurement.Side) {
      case AnchorStyles.Left:
        bounds.X = edge;
        break;
      case AnchorStyles.Right:
        bounds.X = edge - bounds.Width;
        break;
      case AnchorStyles.Top:
        bounds.Y = edge;
        break;
      default:
        bounds.Y = edge - bounds.Height;
        break;
    }

    var location = DesignScene.Reflect(control, bounds).Location;
    return location != control.Location && this.Run("component.move", Moves([(name, location)])) is { Changed: true };
  }

  /// <summary>Tracks the pointer while idle and measures from it when Alt is held.</summary>
  private void Hover(Point point, KeyModifiers modifiers) {
    _pointer = point;
    _measuring = (modifiers & KeyModifiers.Alt) != 0;
    this.ShowMeasurements(_measuring ? this.Measure(point) : []);
  }

  /// <summary>Measures again where the pointer is, after the scene changed or Alt went down.</summary>
  private void Remeasure() {
    if (_measuring)
      this.ShowMeasurements(this.Measure(_pointer));
  }

  private bool ShowMeasurements(IReadOnlyList<DesignMeasurement> measurements) {
    if (measurements.SequenceEqual(_measurements))
      return false;

    _measurements = measurements;
    this.AdornersChanged?.Invoke(this, EventArgs.Empty);
    return true;
  }

  private List<DesignMeasurement> Measure(Point point) {
    List<DesignMeasurement> result = [];
    if (this.Selection.Primary is not { } name || name == DesignDocument.RootName || this.Scene.Find(name) is not { Parent: { } parent } control
        || this.Scene.HitTest(point) is not { } hovered)
      return result;

    // Work in the parent's client coordinates, which also covers unnamed split panels.
    var selected = DesignScene.VisualBounds(control);
    var surface = this.Scene.BoundsOf(name);
    var origin = new Point(surface.X - selected.X, surface.Y - selected.Y);
    var container = this.Scene.ParentOf(name) ?? DesignDocument.RootName;
    if (hovered != name && hovered != container && !this.IsInside(hovered, name)) {
      var other = this.Scene.BoundsOf(hovered);
      other.Offset(-origin.X, -origin.Y);
      Between(hovered, false, other, gaps: true);
    }

    Between(container, true, parent.DisplayRectangle, gaps: false);
    return result;

    void Between(string reference, bool toParent, Rectangle other, bool gaps) {
      Axis(true, selected.Left, selected.Right, other.Left, other.Right, Middle(selected.Top, selected.Bottom, other.Top, other.Bottom, toParent));
      Axis(false, selected.Top, selected.Bottom, other.Top, other.Bottom, Middle(selected.Left, selected.Right, other.Left, other.Right, toParent));

      void Axis(bool horizontal, int start, int end, int otherStart, int otherEnd, int across) {
        if (gaps && end <= otherStart)
          Add(horizontal ? AnchorStyles.Right : AnchorStyles.Bottom, otherStart, otherStart - end);
        else if (gaps && otherEnd <= start)
          Add(horizontal ? AnchorStyles.Left : AnchorStyles.Top, otherEnd, start - otherEnd);
        else {
          Add(horizontal ? AnchorStyles.Left : AnchorStyles.Top, otherStart, start - otherStart);
          Add(horizontal ? AnchorStyles.Right : AnchorStyles.Bottom, otherEnd, otherEnd - end);
        }

        void Add(AnchorStyles side, int edge, int raw) {
          if (raw == 0)
            return;

          var near = side is AnchorStyles.Left or AnchorStyles.Top ? start : end;
          var label = Math.Abs(raw).ToString(CultureInfo.InvariantCulture);
          var offset = horizontal ? origin.X : origin.Y;
          var line = new SnapLine(!horizontal, across + (horizontal ? origin.Y : origin.X), Math.Min(near, edge) + offset, Math.Max(near, edge) + offset, SnapLineKind.Margin, label);
          result.Add(new(reference, toParent, side, Math.Abs(raw), line) { Edge = edge, Sign = Math.Sign(raw) });
        }
      }
    }

    // Halfway along the shared extent where the two overlap, else halfway along the selection.
    static int Middle(int start, int end, int otherStart, int otherEnd, bool toParent) {
      var (from, to) = !toParent && Math.Max(start, otherStart) < Math.Min(end, otherEnd) ? (Math.Max(start, otherStart), Math.Min(end, otherEnd)) : (start, end);
      return from + (to - from) / 2;
    }
  }

  private bool IsInside(string name, string ancestor) {
    for (var parent = this.Scene.ParentOf(name); parent is not null; parent = this.Scene.ParentOf(parent))
      if (parent == ancestor)
        return true;

    return false;
  }
}
