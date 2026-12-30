namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>GDI+'s <c>PaletteType</c> (#768): the palettes a <see cref="ColorPalette"/> can be made of.</summary>
public enum PaletteType {
  /// <summary>Any colours the caller gives.</summary>
  Custom = 0,

  /// <summary>Black and white.</summary>
  FixedBlackAndWhite = 2,

  /// <summary>Two levels per channel, the 16 system colours.</summary>
  FixedHalftone8 = 3,

  /// <summary>Three levels per channel and the system colours, 35 entries.</summary>
  FixedHalftone27 = 4,

  /// <summary>Four levels per channel and the system colours, 72 entries.</summary>
  FixedHalftone64 = 5,

  /// <summary>Five levels per channel and the system colours, 133 entries.</summary>
  FixedHalftone125 = 6,

  /// <summary>Six levels per channel and the system colours, 224 entries: the web colours.</summary>
  FixedHalftone216 = 7,

  /// <summary>Six levels of red and blue and seven of green, 252 entries.</summary>
  FixedHalftone252 = 8,

  /// <summary>Eight levels of red and green and four of blue, 256 entries.</summary>
  FixedHalftone256 = 9,
}

/// <summary>GDI+'s <c>DitherType</c> (#768): how <c>ConvertFormat</c> makes up colours the format or palette lacks.</summary>
public enum DitherType {
  /// <summary>None: for a format that loses nothing.</summary>
  None = 0,

  /// <summary>The nearest colour.</summary>
  Solid = 1,

  /// <summary>A 4 × 4 threshold pattern of scattered dots.</summary>
  Ordered4x4 = 2,

  /// <summary>An 8 × 8 threshold pattern of scattered dots.</summary>
  Ordered8x8 = 3,

  /// <summary>A 16 × 16 threshold pattern of scattered dots.</summary>
  Ordered16x16 = 4,

  /// <summary>A 4 × 4 threshold pattern growing in a spiral.</summary>
  Spiral4x4 = 5,

  /// <summary>An 8 × 8 threshold pattern growing in a spiral.</summary>
  Spiral8x8 = 6,

  /// <summary>A 4 × 4 threshold pattern growing in two spirals.</summary>
  DualSpiral4x4 = 7,

  /// <summary>An 8 × 8 threshold pattern growing in two spirals.</summary>
  DualSpiral8x8 = 8,

  /// <summary>Floyd and Steinberg's: each pixel's error goes to the pixels not yet done.</summary>
  ErrorDiffusion = 9,
}

/// <summary>GDI+'s <c>PaletteFlags</c> (#768): what <see cref="ColorPalette.Flags"/> tells of the colours.</summary>
[Flags]
public enum PaletteFlags {
  /// <summary>Some entries have an alpha.</summary>
  HasAlpha = 1,

  /// <summary>Every entry is a grey.</summary>
  GrayScale = 2,

  /// <summary>The entries are a halftone palette's.</summary>
  Halftone = 4,
}

/// <summary>GDI+'s <c>ColorMode</c> (#768), which no member of GDI+'s takes.</summary>
public enum ColorMode {
  /// <summary>32 bits per colour, 8 per channel.</summary>
  Argb32Mode = 0,

  /// <summary>64 bits per colour, 16 per channel.</summary>
  Argb64Mode = 1,
}
