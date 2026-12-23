namespace Hawkynt.NativeForms;

/// <summary>How <see cref="Form.LayoutMdi"/> arranges the child forms of an MDI container — the
/// values (and their numbers) of <c>System.Windows.Forms.MdiLayout</c>.</summary>
public enum MdiLayout {
  /// <summary>The restored children overlap, each one caption lower and to the right of the one before.</summary>
  Cascade,

  /// <summary>The restored children are stacked top to bottom, each the full width of the client area.</summary>
  TileHorizontal,

  /// <summary>The restored children stand side by side, each the full height of the client area.</summary>
  TileVertical,

  /// <summary>The minimized children line up along the bottom (or top) edge of the client area.</summary>
  ArrangeIcons,
}
