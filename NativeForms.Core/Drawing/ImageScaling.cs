namespace Hawkynt.NativeForms.Drawing;

/// <summary>
/// How an image is resampled when it is drawn into a box of another size, in device pixels — a
/// 16-pixel icon in a 20-pixel slot at 125 %, or in a 16-point slot on a 2× HiDPI screen.
/// </summary>
public enum ImageScaling {
  /// <summary>
  /// For icon art, and the default. An image already as many device pixels as the box is copied pixel
  /// for pixel. An <see cref="ImageList"/> entry drawn at another size is drawn from a copy the list
  /// makes at exactly that size, once: enlarged with the xBRZ pixel-art scaler (2× to 6×), which keeps
  /// hard edges hard and smooths stair-stepped diagonals, then area-averaged down to the box where the
  /// factor overshoots — never bilinearly interpolated. An image that has no pixels to give (a native
  /// image set directly on a control) is enlarged by the largest whole factor that fits, with
  /// nearest-neighbour sampling and centred, and reduced smoothly when larger than the box. A variant
  /// added for the drawn size (<see cref="ImageList.AddVariant(int, ReadOnlySpan{int}, int, int, double)"/>)
  /// is always preferred to any of this.
  /// </summary>
  Crisp,

  /// <summary>
  /// For pictures. The image fills the box, resampled with the platform's smooth filter at any factor
  /// — soft rather than blocky when enlarged.
  /// </summary>
  Smooth,
}
