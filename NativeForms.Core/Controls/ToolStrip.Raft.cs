using System.Drawing;

namespace Hawkynt.NativeForms;

// Moving a tool strip by its grip between the rows and panels of ToolStripPanels (#349), as Windows Forms' rafting.
public partial class ToolStrip {
  /// <summary>The one grip drag under way, if any; one pointer drags one strip, so the state is shared, not per strip.</summary>
  private static RaftDrag? _raft;

  /// <summary>The strip that shows the move cursor because the pointer is over its grip.</summary>
  private static ToolStrip? _gripCursor;

  /// <summary>A grip drag: where it was pressed, whether it travelled far enough to move, and the panel it would drop into.</summary>
  private sealed class RaftDrag(ToolStrip strip, int grabAlong, Point start) {
    public readonly ToolStrip Strip = strip;

    /// <summary>How far along the strip the press landed, so the strip keeps its place under the pointer.</summary>
    public readonly int GrabAlong = grabAlong;

    /// <summary>The press, in form coordinates.</summary>
    public readonly Point Start = start;

    public bool Moving;

    /// <summary>The panels a strip can be dropped into, collected when the move starts.</summary>
    public List<ToolStripPanel>? Panels;

    /// <summary>The panel the pointer is over, other than the strip's own: the strip goes there on release.</summary>
    public ToolStripPanel? Target;
  }

  /// <summary>Whether <paramref name="location"/> is on the grip of a strip its panel lets move.</summary>
  private bool IsOnMovableGrip(Point location)
      => this.Parent is ToolStripPanel panel
         && this.GripStyle == ToolStripGripStyle.Visible
         && this.GripRectangle.Contains(location)
         && panel.RowOf(this) is { } row
         && row.CanMove(this);

  /// <summary>A left press on the grip arms a drag; answers whether it did.</summary>
  private bool BeginRaft(MouseEventArgs e) {
    if (e.Button != MouseButtons.Left || !this.IsOnMovableGrip(e.Location))
      return false;

    _raft = new(this, this.IsVertical ? e.Y : e.X, OnForm(this, e.Location));
    return true;
  }

  /// <summary>Moves the strip with the pointer while its grip is held; answers whether a grip drag owns the move.</summary>
  private bool MoveRaft(MouseEventArgs e) {
    if (_raft is not { } raft || !ReferenceEquals(raft.Strip, this)) {
      this.ShowGripCursor(this.IsOnMovableGrip(e.Location));
      return false;
    }

    if (this.Parent is not ToolStripPanel home)
      return true;

    var pointer = OnForm(this, e.Location);
    if (!raft.Moving) {
      if (Math.Abs(pointer.X - raft.Start.X) < MarqueeDrag.Threshold && Math.Abs(pointer.Y - raft.Start.Y) < MarqueeDrag.Threshold)
        return true; // still a click

      raft.Moving = true;
      raft.Panels = DropPanels(home);
      this.OnBeginDrag(EventArgs.Empty);
    }

    var target = DropPanelAt(raft.Panels!, home, pointer);
    raft.Target = ReferenceEquals(target, home) ? null : target;
    if (ReferenceEquals(target, home))
      home.RaftTo(this, pointer - (Size)OnForm(home, Point.Empty), raft.GrabAlong);

    return true;
  }

  /// <summary>Ends a grip drag: the strip joins the panel it was released over; answers whether a grip drag owned the release.</summary>
  private bool EndRaft(MouseEventArgs e) {
    if (_raft is not { } raft || !ReferenceEquals(raft.Strip, this))
      return false;

    _raft = null;
    if (!raft.Moving)
      return true;

    // Changing panels re-parents the strip, which a pointer grab may not survive; so it waits for the release.
    if (raft.Target is { } target) {
      var pointer = OnForm(this, e.Location);
      target.RaftTo(this, pointer - (Size)OnForm(target, Point.Empty), raft.GrabAlong);
    }

    this.ShowGripCursor(false);
    this.OnEndDrag(EventArgs.Empty);
    return true;
  }

  /// <summary>Shows the move cursor over the grip and takes it away elsewhere; only a change reaches the peer.</summary>
  private void ShowGripCursor(bool overGrip) {
    if (overGrip == ReferenceEquals(_gripCursor, this))
      return;

    _gripCursor = overGrip ? this : null;
    this.SetRegionCursor(overGrip ? Cursors.SizeAll : null);
  }

  /// <summary>Where <paramref name="client"/> of <paramref name="control"/> sits in its form's coordinates.</summary>
  private static Point OnForm(Control control, Point client) {
    for (var c = control; c.Parent is not null; c = c.Parent)
      client.Offset(c.Location);

    return client;
  }

  /// <summary>The panels on <paramref name="home"/>'s form a strip can be dropped into: shown and not locked.</summary>
  private static List<ToolStripPanel> DropPanels(ToolStripPanel home) {
    Control root = home;
    while (root.Parent is { } parent)
      root = parent;

    List<ToolStripPanel> panels = [];
    Collect(root, panels);
    return panels;

    static void Collect(Control control, List<ToolStripPanel> panels) {
      var children = control.Controls;
      for (var i = 0; i < children.Count; ++i) {
        var child = children[i];
        if (!child.Visible)
          continue;

        if (child is ToolStripPanel { Locked: false } panel)
          panels.Add(panel);

        Collect(child, panels);
      }
    }
  }

  /// <summary>
  /// The panel whose drag bounds (<see cref="ToolStripPanel.DragMargin"/> around it) hold <paramref name="pointer"/>:
  /// the strip's own panel first, then the others; <see langword="null"/> over none.
  /// </summary>
  private static ToolStripPanel? DropPanelAt(List<ToolStripPanel> panels, ToolStripPanel home, Point pointer) {
    if (DragBounds(home).Contains(pointer))
      return home;

    foreach (var panel in panels)
      if (!ReferenceEquals(panel, home) && DragBounds(panel).Contains(pointer))
        return panel;

    return null;

    static Rectangle DragBounds(ToolStripPanel panel) {
      var bounds = new Rectangle(OnForm(panel, Point.Empty), panel.Size);
      bounds.Inflate(ToolStripPanel.DragMargin, ToolStripPanel.DragMargin);
      return bounds;
    }
  }
}
