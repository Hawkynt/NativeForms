using System.Drawing;

namespace Hawkynt.NativeForms.Design;

public sealed partial class DesignSurface {
  private static readonly DockStyle[] _DockTargetOrder = [DockStyle.Top, DockStyle.Left, DockStyle.Fill, DockStyle.Right, DockStyle.Bottom];
  private (DockStyle Dock, Rectangle Bounds)[] _dockTargets = [];

  /// <summary>Whether moving a single control shows dock targets in its container; Ctrl hides them for one drag.</summary>
  public bool ShowDockTargets { get; set; } = true;

  /// <summary>
  /// The dock targets of the move in progress, in surface coordinates: a compass of Top, Left, Fill,
  /// Right and Bottom at the centre of the container's display area. Empty unless one undocked control
  /// is being moved inside a container that lays out by dock.
  /// </summary>
  public IReadOnlyList<(DockStyle Dock, Rectangle Bounds)> DockTargets => _dockTargets;

  /// <summary>The target under the pointer; releasing there docks the control instead of moving it.</summary>
  public DockStyle? DockTarget { get; private set; }

  /// <summary>Where the dragged control would end up when docked at <see cref="DockTarget"/>, in surface coordinates.</summary>
  public Rectangle DockPreview { get; private set; }

  private void UpdateDockTargets(Point pointer) {
    this.DockTarget = null;
    this.DockPreview = Rectangle.Empty;
    _dockTargets = [];
    if (!this.ShowDockTargets || (_modifiers & KeyModifiers.Control) != 0 || _dragged.Count != 1)
      return;

    var (name, start) = _dragged[0];
    if (this.Scene.Find(name) is not { Parent: { } parent } control || parent is FlowLayoutPanel or TableLayoutPanel)
      return;

    var origin = this.ParentOrigin(name);
    var display = Offset(parent.DisplayRectangle, origin);
    var size = this.OnScreen(24);
    var gap = this.OnScreen(4);
    var cx = display.Left + display.Width / 2;
    var cy = display.Top + display.Height / 2;
    _dockTargets = new (DockStyle, Rectangle)[_DockTargetOrder.Length];
    for (var i = 0; i < _DockTargetOrder.Length; ++i) {
      var dock = _DockTargetOrder[i];
      var (dx, dy) = dock switch {
        DockStyle.Top => (0, -1),
        DockStyle.Bottom => (0, 1),
        DockStyle.Left => (-1, 0),
        DockStyle.Right => (1, 0),
        _ => (0, 0),
      };
      var bounds = new Rectangle(cx - size / 2 + dx * (size + gap), cy - size / 2 + dy * (size + gap), size, size);
      _dockTargets[i] = (dock, bounds);
      if (bounds.Contains(pointer))
        this.DockTarget = dock;
    }

    if (this.DockTarget is not { } target)
      return;

    // Over a target the control stays put: the preview shows where docking would put it instead.
    control.Bounds = DesignScene.Reflect(control, start);
    _delta = Point.Empty;
    _snapLines = [];
    var children = new LayoutChild[parent.Controls.Count];
    var index = 0;
    for (var i = 0; i < children.Length; ++i) {
      var c = parent.Controls[i];
      children[i] = new(c.Bounds, c == control ? target : c.Dock, c.Anchor, c.Visible || c == control);
      if (c == control)
        index = i;
    }
    DesignLayoutPreview.Arrange(parent.DisplayRectangle, parent.DisplayRectangle, children);
    this.DockPreview = Offset(children[index].Bounds, origin);
  }

  private void CommitDock(DockStyle dock)
    => this.Run("property.set", new() { ["component"] = _dragged[0].Name, ["property"] = "Dock", ["value"] = dock.ToString() });

  private bool ClearDockTargets() {
    var had = _dockTargets.Length > 0;
    _dockTargets = [];
    this.DockTarget = null;
    this.DockPreview = Rectangle.Empty;
    return had;
  }
}
