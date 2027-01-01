namespace Hawkynt.NativeForms;

/// <summary>
/// Where a <see cref="Popup"/> opens relative to its <see cref="Popup.PlacementTarget"/>, the pointer, or the screen.
/// </summary>
public enum PopupPlacement {
  /// <summary>Below <see cref="Popup.PlacementTarget"/>, aligned to its left edge; flips above when the bottom edge leaves no room.</summary>
  Bottom,

  /// <summary>Above <see cref="Popup.PlacementTarget"/>, aligned to its left edge; flips below when the top edge leaves no room.</summary>
  Top,

  /// <summary>To the right of <see cref="Popup.PlacementTarget"/>, aligned to its top edge; flips left when the right edge leaves no room.</summary>
  Right,

  /// <summary>To the left of <see cref="Popup.PlacementTarget"/>, aligned to its top edge; flips right when the left edge leaves no room.</summary>
  Left,

  /// <summary>Centred over <see cref="Popup.PlacementTarget"/>.</summary>
  Center,

  /// <summary>At the top-left corner of <see cref="Popup.PlacementTarget"/>, shifted by the offsets.</summary>
  Relative,

  /// <summary>At the top-left corner of <see cref="Popup.PlacementTarget"/>, shifted by the offsets and flipped if clipped.</summary>
  RelativePoint,

  /// <summary>At the pointer position, turning away from screen edges and clamping into the working area.</summary>
  Mouse,

  /// <summary>At the pointer position shifted by the offsets, clamping into the working area.</summary>
  MousePoint,

  /// <summary>At screen coordinates given by <see cref="Popup.HorizontalOffset"/> and <see cref="Popup.VerticalOffset"/>.</summary>
  Absolute,

  /// <summary>At screen coordinates given by <see cref="Popup.HorizontalOffset"/> and <see cref="Popup.VerticalOffset"/>, clamped into the working area.</summary>
  AbsolutePoint,
}
