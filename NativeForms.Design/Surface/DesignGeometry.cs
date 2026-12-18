using System.Drawing;

namespace Hawkynt.NativeForms.Design;

/// <summary>A resize grip of the selection frame, named by the edge or corner it drags.</summary>
public enum GripKind {
  /// <summary>No grip.</summary>
  None,

  /// <summary>The top-left corner.</summary>
  TopLeft,

  /// <summary>The middle of the top edge.</summary>
  Top,

  /// <summary>The top-right corner.</summary>
  TopRight,

  /// <summary>The middle of the right edge.</summary>
  Right,

  /// <summary>The bottom-right corner.</summary>
  BottomRight,

  /// <summary>The middle of the bottom edge.</summary>
  Bottom,

  /// <summary>The bottom-left corner.</summary>
  BottomLeft,

  /// <summary>The middle of the left edge.</summary>
  Left,
}

/// <summary>One grip of a selection frame: where it is drawn and whether it can be dragged.</summary>
/// <param name="Kind">Which edge or corner it drags.</param>
/// <param name="Bounds">Its square, in surface coordinates.</param>
/// <param name="Enabled">Whether dragging it resizes; a grip that would fight the dock is disabled.</param>
public readonly record struct Grip(GripKind Kind, Rectangle Bounds, bool Enabled);

/// <summary>The pure geometry of the design surface: grips, resizing and nudging. No state, no display.</summary>
public static class DesignGeometry {
  /// <summary>The edge length of a grip square, as in the Windows Forms designer.</summary>
  public const int GripSize = 7;

  /// <summary>The edge length of the move glyph a selected container shows at its top-left corner.</summary>
  public const int ContainerGlyphSize = 14;

  private static readonly GripKind[] _AllGrips = [GripKind.TopLeft, GripKind.Top, GripKind.TopRight, GripKind.Right, GripKind.BottomRight, GripKind.Bottom, GripKind.BottomLeft, GripKind.Left];

  /// <summary>The eight grips of a selection frame around <paramref name="bounds"/>, centred on its corners and edge midpoints.</summary>
  /// <param name="bounds">The selected component, in surface coordinates.</param>
  /// <param name="dock">The component's dock; it disables the grips that would fight it.</param>
  /// <param name="isRoot">Whether it is the form itself, which only grows to the right and bottom.</param>
  public static Grip[] Grips(Rectangle bounds, DockStyle dock, bool isRoot) => Grips(bounds, dock, isRoot, GripSize);

  /// <summary>The eight grips of a selection frame, each <paramref name="size"/> pixels square (a zoomed view keeps them the same size on screen).</summary>
  /// <param name="bounds">The selected component, in surface coordinates.</param>
  /// <param name="dock">The component's dock; it disables the grips that would fight it.</param>
  /// <param name="isRoot">Whether it is the form itself, which only grows to the right and bottom.</param>
  /// <param name="size">The grip's edge length, at least 1.</param>
  public static Grip[] Grips(Rectangle bounds, DockStyle dock, bool isRoot, int size) {
    size = Math.Max(1, size);
    var grips = new Grip[_AllGrips.Length];
    for (var i = 0; i < grips.Length; ++i) {
      var kind = _AllGrips[i];
      var (x, y) = Anchor(bounds, kind);
      grips[i] = new(kind, new(x - size / 2, y - size / 2, size, size), IsGripEnabled(kind, dock, isRoot));
    }

    return grips;
  }

  /// <summary>Whether a grip may resize a component with that dock: none for <see cref="DockStyle.Fill"/>,
  /// only the free edge for an edge dock, the right and bottom ones for the form, all of them otherwise.</summary>
  public static bool IsGripEnabled(GripKind kind, DockStyle dock, bool isRoot) {
    if (kind == GripKind.None)
      return false;

    if (isRoot)
      return kind is GripKind.Right or GripKind.Bottom or GripKind.BottomRight;

    return dock switch {
      DockStyle.None => true,
      DockStyle.Top => kind == GripKind.Bottom,
      DockStyle.Bottom => kind == GripKind.Top,
      DockStyle.Left => kind == GripKind.Right,
      DockStyle.Right => kind == GripKind.Left,
      _ => false,
    };
  }

  /// <summary>The move glyph of a selected container: a square just above its top-left corner, clear of the grips.</summary>
  public static Rectangle ContainerGlyph(Rectangle bounds)
    => new(bounds.X + GripSize + 3, bounds.Y - ContainerGlyphSize - 2, ContainerGlyphSize, ContainerGlyphSize);

  /// <summary>The grip at a point, or <see cref="GripKind.None"/>; disabled grips are not hit.</summary>
  public static GripKind GripAt(ReadOnlySpan<Grip> grips, Point point) {
    foreach (var grip in grips)
      if (grip.Enabled && grip.Bounds.Contains(point))
        return grip.Kind;

    return GripKind.None;
  }

  /// <summary>Which edges a grip moves.</summary>
  public static SnapEdges EdgesOf(GripKind kind) => kind switch {
    GripKind.TopLeft => SnapEdges.Top | SnapEdges.Left,
    GripKind.Top => SnapEdges.Top,
    GripKind.TopRight => SnapEdges.Top | SnapEdges.Right,
    GripKind.Right => SnapEdges.Right,
    GripKind.BottomRight => SnapEdges.Bottom | SnapEdges.Right,
    GripKind.Bottom => SnapEdges.Bottom,
    GripKind.BottomLeft => SnapEdges.Bottom | SnapEdges.Left,
    GripKind.Left => SnapEdges.Left,
    _ => SnapEdges.None,
  };

  /// <summary>
  /// Drags the edges a grip moves by (<paramref name="dx"/>, <paramref name="dy"/>). An edge dragged past
  /// the opposite one stops at the minimum size; the opposite edge never moves.
  /// </summary>
  /// <param name="start">The bounds when the drag began.</param>
  /// <param name="grip">The grip being dragged.</param>
  /// <param name="dx">The horizontal drag distance.</param>
  /// <param name="dy">The vertical drag distance.</param>
  /// <param name="minimum">The smallest size; at least 1×1.</param>
  public static Rectangle Resize(Rectangle start, GripKind grip, int dx, int dy, Size minimum) {
    var minWidth = Math.Max(1, minimum.Width);
    var minHeight = Math.Max(1, minimum.Height);
    var edges = EdgesOf(grip);
    int left = start.Left, top = start.Top, right = start.Right, bottom = start.Bottom;
    if ((edges & SnapEdges.Left) != 0)
      left = Math.Min(left + dx, right - minWidth);
    if ((edges & SnapEdges.Right) != 0)
      right = Math.Max(right + dx, left + minWidth);
    if ((edges & SnapEdges.Top) != 0)
      top = Math.Min(top + dy, bottom - minHeight);
    if ((edges & SnapEdges.Bottom) != 0)
      bottom = Math.Max(bottom + dy, top + minHeight);

    return Rectangle.FromLTRB(left, top, right, bottom);
  }

  /// <summary>Resize around the centre with Ctrl or preserve the aspect ratio with Shift.</summary>
  internal static Rectangle ConstrainedResize(Rectangle start, SnapEdges edges, int dx, int dy, KeyModifiers modifiers) {
    var centered = (modifiers & KeyModifiers.Control) != 0;
    var left = (edges & SnapEdges.Left) != 0;
    var top = (edges & SnapEdges.Top) != 0;
    var horizontal = left || (edges & SnapEdges.Right) != 0;
    var vertical = top || (edges & SnapEdges.Bottom) != 0;
    var factor = centered ? 2 : 1;
    var dw = horizontal ? (left ? -dx : dx) * factor : 0;
    var dh = vertical ? (top ? -dy : dy) * factor : 0;
    var width = Math.Max(1, start.Width + dw);
    var height = Math.Max(1, start.Height + dh);
    if ((modifiers & KeyModifiers.Shift) != 0 && start.Width > 0 && start.Height > 0) {
      // The larger proportional change drives both dimensions, even at a corner grip.
      var ratio = (double)start.Width / start.Height;
      if (!vertical || (horizontal && Math.Abs(dw) >= Math.Abs(dh) * ratio))
        height = Math.Max(1, (int)Math.Round(width / ratio));
      else
        width = Math.Max(1, (int)Math.Round(height * ratio));
    }

    var x = centered || !horizontal ? start.X + (start.Width - width) / 2 : left ? start.Right - width : start.Left;
    var y = centered || !vertical ? start.Y + (start.Height - height) / 2 : top ? start.Bottom - height : start.Top;
    return new(x, y, width, height);
  }

  /// <summary>The next grid line from <paramref name="value"/> in a direction: a value off the grid goes to the
  /// grid line on that side, one on the grid goes a whole cell.</summary>
  /// <param name="value">The coordinate.</param>
  /// <param name="direction">-1 or +1.</param>
  /// <param name="grid">The grid cell size; values below 1 count as 1.</param>
  public static int NextGridLine(int value, int direction, int grid) {
    grid = Math.Max(1, grid);
    var below = (int)Math.Floor(value / (double)grid) * grid;
    if (direction > 0)
      return below + grid;

    return below == value ? value - grid : below;
  }

  /// <summary>The grid line nearest to a value; a value exactly between two goes to the larger.</summary>
  public static int ToGrid(int value, int grid) {
    grid = Math.Max(1, grid);
    return (int)Math.Floor(value / (double)grid + 0.5) * grid;
  }

  private static (int X, int Y) Anchor(Rectangle b, GripKind kind) {
    var cx = b.X + b.Width / 2;
    var cy = b.Y + b.Height / 2;
    return kind switch {
      GripKind.TopLeft => (b.Left, b.Top),
      GripKind.Top => (cx, b.Top),
      GripKind.TopRight => (b.Right, b.Top),
      GripKind.Right => (b.Right, cy),
      GripKind.BottomRight => (b.Right, b.Bottom),
      GripKind.Bottom => (cx, b.Bottom),
      GripKind.BottomLeft => (b.Left, b.Bottom),
      _ => (b.Left, cy),
    };
  }
}
