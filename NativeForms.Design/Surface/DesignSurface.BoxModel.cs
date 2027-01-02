using System.Drawing;
using System.Globalization;

namespace Hawkynt.NativeForms.Design;

/// <summary>
/// The box model of the selected control as the surface draws it around the control, in the colours
/// of browser developer tools: its margin outside, its border on the edge, its padding inside, and
/// how it follows its container — anchor lines to the container's padded client area, or the edges
/// it is docked to.
/// </summary>
/// <param name="Name">The component.</param>
/// <param name="Bounds">Its bounds in surface coordinates.</param>
/// <param name="Margin">Its <c>Margin</c>; empty for the form.</param>
/// <param name="Border">The width of its border in pixels (0 without one, 1 for a single line, 2 for 3D).</param>
/// <param name="Padding">Its <c>Padding</c>.</param>
/// <param name="Dock">Its <c>Dock</c>; <see cref="DockStyle.None"/> for the form.</param>
/// <param name="AnchorLines">
/// For a control that is not docked, one line per anchored side from that edge to the container's
/// padded client area, labelled with the distance; the length the anchor keeps when the container
/// resizes. An anchored edge already on the client area has no line.
/// </param>
public readonly record struct DesignBoxModel(string Name, Rectangle Bounds, Padding Margin, int Border, Padding Padding, DockStyle Dock, IReadOnlyList<SnapLine> AnchorLines) {
  /// <summary>The margin box: the bounds grown by the margin.</summary>
  public Rectangle MarginBounds => Rectangle.FromLTRB(
    this.Bounds.Left - this.Margin.Left,
    this.Bounds.Top - this.Margin.Top,
    this.Bounds.Right + this.Margin.Right,
    this.Bounds.Bottom + this.Margin.Bottom);

  /// <summary>The content box: the bounds less the border and the padding.</summary>
  public Rectangle ContentBounds {
    get {
      var left = this.Bounds.Left + this.Border + this.Padding.Left;
      var top = this.Bounds.Top + this.Border + this.Padding.Top;
      return Rectangle.FromLTRB(
        left,
        top,
        Math.Max(left, this.Bounds.Right - this.Border - this.Padding.Right),
        Math.Max(top, this.Bounds.Bottom - this.Border - this.Padding.Bottom));
    }
  }
}

public sealed partial class DesignSurface {
  private bool _showBoxModel = true;

  /// <summary>
  /// Whether the selected control shows its <see cref="BoxModel"/> (Layout &gt; Box model; on by default).
  /// </summary>
  public bool ShowBoxModel {
    get => _showBoxModel;
    set {
      if (_showBoxModel == value)
        return;

      _showBoxModel = value;
      this.AdornersChanged?.Invoke(this, EventArgs.Empty);
    }
  }

  /// <summary>
  /// The box model of the one selected component, or <see langword="null"/> while it is hidden
  /// (<see cref="ShowBoxModel"/>), several components are selected, the tab order is being set or
  /// nothing is selected.
  /// </summary>
  public DesignBoxModel? BoxModel {
    get {
      if (!_showBoxModel || this.TabOrderMode || this.Selection.Count != 1 || this.Selection.Primary is not { } name)
        return null;

      if (name == DesignDocument.RootName) {
        var root = this.Scene.Root;
        return new(name, new(Point.Empty, root.Size), default, 0, root.Padding, DockStyle.None, []);
      }

      if (this.Scene.Find(name) is not { } control)
        return null;

      var bounds = this.Scene.BoundsOf(name);
      return new(name, bounds, control.Margin, BorderOf(control), control.Padding, control.Dock, this.AnchorLinesOf(control, bounds));
    }
  }

  /// <summary>The width of a control's border, from its <c>BorderStyle</c> where it has one.</summary>
  internal static int BorderOf(Control control) => (control switch {
    Panel panel => panel.BorderStyle,
    Label label => label.BorderStyle,
    TextBox text => text.BorderStyle,
    PictureBox picture => picture.BorderStyle,
    _ => BorderStyle.None,
  }) switch {
    BorderStyle.FixedSingle => 1,
    BorderStyle.Fixed3D => 2,
    _ => 0,
  };

  private List<SnapLine> AnchorLinesOf(Control control, Rectangle surface) {
    List<SnapLine> lines = [];
    if (control.Dock != DockStyle.None || control.Parent is not { } parent)
      return lines;

    // The container's padded client area in surface coordinates, as the Anchor pass sees it.
    var visual = DesignScene.VisualBounds(control);
    var client = parent.DisplayRectangle;
    client.Offset(surface.X - visual.X, surface.Y - visual.Y);
    var cx = surface.Left + surface.Width / 2;
    var cy = surface.Top + surface.Height / 2;
    var anchor = control.Anchor;
    if ((anchor & AnchorStyles.Left) != 0)
      Add(false, cy, client.Left, surface.Left);
    if ((anchor & AnchorStyles.Right) != 0)
      Add(false, cy, surface.Right, client.Right);
    if ((anchor & AnchorStyles.Top) != 0)
      Add(true, cx, client.Top, surface.Top);
    if ((anchor & AnchorStyles.Bottom) != 0)
      Add(true, cx, surface.Bottom, client.Bottom);

    return lines;

    void Add(bool vertical, int position, int from, int to) {
      if (to <= from)
        return;

      lines.Add(new(vertical, position, from, to, SnapLineKind.Edge, (to - from).ToString(CultureInfo.InvariantCulture)));
    }
  }
}
