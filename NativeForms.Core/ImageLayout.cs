namespace Hawkynt.NativeForms;

/// <summary>
/// How a control lays its <see cref="Control.BackgroundImage"/> out over its client area, with the
/// values and meaning of <c>System.Windows.Forms.ImageLayout</c>.
/// </summary>
public enum ImageLayout {
  /// <summary>The image sits in the top-left corner at its own size (the top-right one when the
  /// control lays out right to left) and is clipped if larger.</summary>
  None,

  /// <summary>The image repeats across the client area from its top-left corner. The default.</summary>
  Tile,

  /// <summary>The image is centred at its own size; one larger than the client area starts at its
  /// top-left corner and is clipped.</summary>
  Center,

  /// <summary>The image is stretched to fill the client area, ignoring its aspect ratio.</summary>
  Stretch,

  /// <summary>The image is scaled to the largest size that fits, keeping its aspect ratio, and centred.</summary>
  Zoom,
}
