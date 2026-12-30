using System.ComponentModel;
using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>
/// GDI+'s <c>ColorPalette</c> (#768): the colours an indexed image's pixels stand for. What <c>image.Palette</c> gives is
/// a copy, as in GDI+: assign it back to change the image.
/// </summary>
public sealed class ColorPalette {
  /// <summary>A palette of the caller's colours.</summary>
  /// <exception cref="ArgumentNullException"><paramref name="customColors"/> is <see langword="null"/>.</exception>
  public ColorPalette(params Color[] customColors) {
    ArgumentNullException.ThrowIfNull(customColors);
    this.Entries = customColors;
  }

  /// <summary>One of GDI+'s fixed palettes; <see cref="PaletteType.Custom"/> gives 256 empty entries.</summary>
  /// <exception cref="InvalidEnumArgumentException"><paramref name="fixedPaletteType"/> is no palette type.</exception>
  public ColorPalette(PaletteType fixedPaletteType) {
    if (fixedPaletteType != PaletteType.Custom && fixedPaletteType is < PaletteType.FixedBlackAndWhite or > PaletteType.FixedHalftone256)
      throw new InvalidEnumArgumentException(nameof(fixedPaletteType), (int)fixedPaletteType, typeof(PaletteType));

    this.Flags = (int)fixedPaletteType << 8;
    this.Entries = Colors(fixedPaletteType == PaletteType.Custom ? new int[256] : Halftone.FixedPalette(fixedPaletteType));
  }

  internal ColorPalette(int flags, int[] argb) {
    this.Flags = flags;
    this.Entries = Colors(argb);
  }

  /// <summary>The <see cref="PaletteFlags"/> of a bitmap's own palette; a fixed palette's type in the second byte, as GDI+ answers.</summary>
  public int Flags { get; }

  /// <summary>The colours, by index.</summary>
  public Color[] Entries { get; }

  /// <summary>
  /// The palette of at most <paramref name="colors"/> colours that suits <paramref name="bitmap"/> best, by median cut
  /// over its colours in 5 bits per channel; its own colours where it has no more than that.
  /// </summary>
  /// <param name="colors">How many entries at most, 2 to 256, the transparent one included.</param>
  /// <param name="useTransparentColor">Whether the last entry is the transparent colour.</param>
  /// <param name="bitmap">The image to take the colours of.</param>
  /// <exception cref="ArgumentNullException"><paramref name="bitmap"/> is <see langword="null"/>.</exception>
  /// <exception cref="ArgumentException"><paramref name="colors"/> is not between 2 and 256.</exception>
  /// <exception cref="InvalidOperationException">The image gives no pixels (an animated image).</exception>
  public static ColorPalette CreateOptimalPalette(int colors, bool useTransparentColor, IImage bitmap) {
    ArgumentNullException.ThrowIfNull(bitmap);
    if (colors is < 2 or > 256)
      throw new ArgumentException("Parameter is not valid.", nameof(colors));

    return new(0, MedianCut.Reduce(ImageStore.Source(bitmap), colors, useTransparentColor));
  }

  internal int[] ToArgb() {
    var result = new int[this.Entries.Length];
    for (var i = 0; i < result.Length; ++i)
      result[i] = this.Entries[i].ToArgb();
    return result;
  }

  internal ColorPalette Copy() => new(this.Flags, this.ToArgb());

  private static Color[] Colors(int[] argb) {
    var result = new Color[argb.Length];
    for (var i = 0; i < result.Length; ++i)
      result[i] = Color.FromArgb(argb[i]);
    return result;
  }
}
