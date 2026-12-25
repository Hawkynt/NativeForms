using System.Drawing;
using System.Numerics;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>GDI+'s <c>System.Drawing.Drawing2D.HatchStyle</c>: the 53 patterns of a <see cref="HatchBrush"/>, with GDI+'s values.</summary>
public enum HatchStyle {
  /// <summary>Horizontal lines.</summary>
  Horizontal,
  /// <summary>Vertical lines.</summary>
  Vertical,
  /// <summary>Lines from top left to bottom right, anti-aliased.</summary>
  ForwardDiagonal,
  /// <summary>Lines from top right to bottom left, anti-aliased.</summary>
  BackwardDiagonal,
  /// <summary>Horizontal and vertical lines.</summary>
  Cross,
  /// <summary>Both diagonals, anti-aliased.</summary>
  DiagonalCross,
  /// <summary>5 percent of the pixels in the foreground colour.</summary>
  Percent05,
  /// <summary>10 percent.</summary>
  Percent10,
  /// <summary>20 percent.</summary>
  Percent20,
  /// <summary>25 percent.</summary>
  Percent25,
  /// <summary>30 percent.</summary>
  Percent30,
  /// <summary>40 percent.</summary>
  Percent40,
  /// <summary>50 percent.</summary>
  Percent50,
  /// <summary>60 percent.</summary>
  Percent60,
  /// <summary>70 percent.</summary>
  Percent70,
  /// <summary>75 percent.</summary>
  Percent75,
  /// <summary>80 percent.</summary>
  Percent80,
  /// <summary>90 percent.</summary>
  Percent90,
  /// <summary>Thin downward diagonals, closely spaced.</summary>
  LightDownwardDiagonal,
  /// <summary>Thin upward diagonals, closely spaced.</summary>
  LightUpwardDiagonal,
  /// <summary>Thick downward diagonals.</summary>
  DarkDownwardDiagonal,
  /// <summary>Thick upward diagonals.</summary>
  DarkUpwardDiagonal,
  /// <summary>Wide downward diagonals.</summary>
  WideDownwardDiagonal,
  /// <summary>Wide upward diagonals.</summary>
  WideUpwardDiagonal,
  /// <summary>Thin vertical lines, closely spaced.</summary>
  LightVertical,
  /// <summary>Thin horizontal lines, closely spaced.</summary>
  LightHorizontal,
  /// <summary>Vertical lines every other column.</summary>
  NarrowVertical,
  /// <summary>Horizontal lines every other row.</summary>
  NarrowHorizontal,
  /// <summary>Thick vertical lines.</summary>
  DarkVertical,
  /// <summary>Thick horizontal lines.</summary>
  DarkHorizontal,
  /// <summary>Dashed downward diagonals.</summary>
  DashedDownwardDiagonal,
  /// <summary>Dashed upward diagonals.</summary>
  DashedUpwardDiagonal,
  /// <summary>Dashed horizontal lines.</summary>
  DashedHorizontal,
  /// <summary>Dashed vertical lines.</summary>
  DashedVertical,
  /// <summary>Small confetti.</summary>
  SmallConfetti,
  /// <summary>Large confetti.</summary>
  LargeConfetti,
  /// <summary>Horizontal zigzags.</summary>
  ZigZag,
  /// <summary>Horizontal waves.</summary>
  Wave,
  /// <summary>Diagonal bricks.</summary>
  DiagonalBrick,
  /// <summary>Horizontal bricks.</summary>
  HorizontalBrick,
  /// <summary>A woven pattern.</summary>
  Weave,
  /// <summary>A plaid.</summary>
  Plaid,
  /// <summary>Divots.</summary>
  Divot,
  /// <summary>A grid of dots.</summary>
  DottedGrid,
  /// <summary>Dotted diamonds.</summary>
  DottedDiamond,
  /// <summary>Diagonal shingles.</summary>
  Shingle,
  /// <summary>A trellis.</summary>
  Trellis,
  /// <summary>Spheres.</summary>
  Sphere,
  /// <summary>A small grid.</summary>
  SmallGrid,
  /// <summary>A small checkerboard.</summary>
  SmallCheckerBoard,
  /// <summary>A large checkerboard.</summary>
  LargeCheckerBoard,
  /// <summary>Outlined diamonds.</summary>
  OutlinedDiamond,
  /// <summary>Solid diamonds.</summary>
  SolidDiamond,
  /// <summary>The same as <see cref="Cross"/>.</summary>
  LargeGrid = Cross,
  /// <summary>The first style, <see cref="Horizontal"/>.</summary>
  Min = Horizontal,
  /// <summary>GDI+'s value: <see cref="LargeGrid"/>.</summary>
  Max = LargeGrid,
}

/// <summary>
/// GDI+'s <c>System.Drawing.Drawing2D.HatchBrush</c>: an 8 × 8 pattern of a foreground and a background colour,
/// repeated from the graphics' <see cref="Graphics.RenderingOrigin"/> in device pixels whatever the world
/// transform, as GDI+ draws it. Filled through <see cref="IGraphics.FillPath(in PixelPattern, ReadOnlySpan{Point}, ReadOnlySpan{int}, Hawkynt.NativeForms.Drawing.FillMode)"/>.
/// </summary>
/// <remarks>
/// The patterns and the anti-aliased diagonals are those of Wine's GDI+ (see <c>THIRD-PARTY-NOTICE.wine.txt</c>):
/// each style is eight rows of eight bits, bottom row first, the high bit the left-most pixel.
/// </remarks>
public sealed class HatchBrush : Brush {
  /// <summary>Eight bytes a style, in <see cref="HatchStyle"/> order.</summary>
  private static ReadOnlySpan<byte> Rows => [
    0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0xff,
    0x80, 0x80, 0x80, 0x80, 0x80, 0x80, 0x80, 0x80,
    0x01, 0x02, 0x04, 0x08, 0x10, 0x20, 0x40, 0x80,
    0x80, 0x40, 0x20, 0x10, 0x08, 0x04, 0x02, 0x01,
    0x80, 0x80, 0x80, 0x80, 0x80, 0x80, 0x80, 0xff,
    0x81, 0x42, 0x24, 0x18, 0x18, 0x24, 0x42, 0x81,
    0x00, 0x00, 0x00, 0x08, 0x00, 0x00, 0x00, 0x80,
    0x00, 0x08, 0x00, 0x80, 0x00, 0x08, 0x00, 0x80,
    0x00, 0x22, 0x00, 0x88, 0x00, 0x22, 0x00, 0x88,
    0x22, 0x88, 0x22, 0x88, 0x22, 0x88, 0x22, 0x88,
    0x11, 0xaa, 0x44, 0xaa, 0x11, 0xaa, 0x44, 0xaa,
    0x15, 0xaa, 0x55, 0xaa, 0x51, 0xaa, 0x55, 0xaa,
    0x55, 0xaa, 0x55, 0xaa, 0x55, 0xaa, 0x55, 0xaa,
    0x55, 0xbb, 0x55, 0xee, 0x55, 0xbb, 0x55, 0xee,
    0xdd, 0x77, 0xdd, 0x77, 0xdd, 0x77, 0xdd, 0x77,
    0xff, 0xdd, 0xff, 0x77, 0xff, 0xdd, 0xff, 0x77,
    0xff, 0xfe, 0xff, 0xef, 0xff, 0xfe, 0xff, 0xef,
    0x7f, 0xff, 0xff, 0xff, 0xf7, 0xff, 0xff, 0xff,
    0x11, 0x22, 0x44, 0x88, 0x11, 0x22, 0x44, 0x88,
    0x88, 0x44, 0x22, 0x11, 0x88, 0x44, 0x22, 0x11,
    0x99, 0x33, 0x66, 0xcc, 0x99, 0x33, 0x66, 0xcc,
    0x99, 0xcc, 0x66, 0x33, 0x99, 0xcc, 0x66, 0x33,
    0x83, 0x07, 0x0e, 0x1c, 0x38, 0x70, 0xe0, 0xc1,
    0xc1, 0xe0, 0x70, 0x38, 0x1c, 0x0e, 0x07, 0x83,
    0x88, 0x88, 0x88, 0x88, 0x88, 0x88, 0x88, 0x88,
    0x00, 0x00, 0x00, 0xff, 0x00, 0x00, 0x00, 0xff,
    0x55, 0x55, 0x55, 0x55, 0x55, 0x55, 0x55, 0x55,
    0x00, 0xff, 0x00, 0xff, 0x00, 0xff, 0x00, 0xff,
    0xcc, 0xcc, 0xcc, 0xcc, 0xcc, 0xcc, 0xcc, 0xcc,
    0x00, 0x00, 0xff, 0xff, 0x00, 0x00, 0xff, 0xff,
    0x00, 0x00, 0x11, 0x22, 0x44, 0x88, 0x00, 0x00,
    0x00, 0x00, 0x88, 0x44, 0x22, 0x11, 0x00, 0x00,
    0x00, 0x00, 0x00, 0x0f, 0x00, 0x00, 0x00, 0xf0,
    0x08, 0x08, 0x08, 0x08, 0x80, 0x80, 0x80, 0x80,
    0x04, 0x20, 0x01, 0x10, 0x02, 0x40, 0x08, 0x80,
    0x8d, 0x0c, 0xc0, 0xd8, 0x1b, 0x03, 0x30, 0xb1,
    0x18, 0x24, 0x42, 0x81, 0x18, 0x24, 0x42, 0x81,
    0xc0, 0x25, 0x18, 0x00, 0xc0, 0x25, 0x18, 0x00,
    0x81, 0x42, 0x24, 0x18, 0x08, 0x04, 0x02, 0x01,
    0x08, 0x08, 0x08, 0xff, 0x80, 0x80, 0x80, 0xff,
    0x51, 0x22, 0x14, 0x88, 0x45, 0x22, 0x54, 0x88,
    0xf0, 0xf0, 0xf0, 0xf0, 0x55, 0xaa, 0x55, 0xaa,
    0x80, 0x01, 0x80, 0x00, 0x10, 0x08, 0x10, 0x00,
    0x00, 0x80, 0x00, 0x80, 0x00, 0x80, 0x00, 0xaa,
    0x00, 0x22, 0x00, 0x08, 0x00, 0x22, 0x00, 0x80,
    0x01, 0x01, 0x02, 0x0c, 0x30, 0x48, 0x84, 0x03,
    0x99, 0xff, 0x66, 0xff, 0x99, 0xff, 0x66, 0xff,
    0xf8, 0xf8, 0x98, 0x77, 0x8f, 0x8f, 0x89, 0x77,
    0x88, 0x88, 0x88, 0xff, 0x88, 0x88, 0x88, 0xff,
    0x99, 0x66, 0x66, 0x99, 0x99, 0x66, 0x66, 0x99,
    0x0f, 0x0f, 0x0f, 0x0f, 0xf0, 0xf0, 0xf0, 0xf0,
    0x01, 0x82, 0x44, 0x28, 0x10, 0x28, 0x44, 0x82,
    0x00, 0x10, 0x38, 0x7c, 0xfe, 0x7c, 0x38, 0x10,
  ];

  private readonly int[] _tile = new int[64];

  /// <summary>A hatch in <paramref name="foreColor"/> on black.</summary>
  public HatchBrush(HatchStyle hatchstyle, Color foreColor) : this(hatchstyle, foreColor, Color.Black) { }

  /// <summary>A hatch in <paramref name="foreColor"/> on <paramref name="backColor"/>.</summary>
  /// <exception cref="ArgumentException"><paramref name="hatchstyle"/> is not one of the 53 styles.</exception>
  public HatchBrush(HatchStyle hatchstyle, Color foreColor, Color backColor) {
    if ((uint)hatchstyle > (uint)HatchStyle.SolidDiamond)
      throw new ArgumentException($"{hatchstyle} is not a hatch style.", nameof(hatchstyle));

    this.HatchStyle = hatchstyle;
    this.ForegroundColor = foreColor;
    this.BackgroundColor = backColor;
    WriteTile(hatchstyle, foreColor, backColor, _tile);
  }

  /// <summary>The pattern.</summary>
  public HatchStyle HatchStyle { get; }

  /// <summary>The colour of the pattern's lines and dots.</summary>
  public Color ForegroundColor { get; }

  /// <summary>The colour between them.</summary>
  public Color BackgroundColor { get; }

  internal override Color Solid => this.ForegroundColor;

  internal override bool IsPattern => true;

  internal override void FillPattern(Graphics graphics, ReadOnlySpan<Point> device, ReadOnlySpan<int> lengths, Hawkynt.NativeForms.Drawing.FillMode mode) {
    var origin = graphics.RenderingOrigin;
    graphics.Surface.FillPath(new PixelPattern(_tile, 8, 8, Matrix3x2.CreateTranslation(origin.X, origin.Y)), device, lengths, mode);
  }

  /// <summary>
  /// Writes the 8 × 8 tile of <paramref name="style"/>, top row first: a set bit is the foreground; for the
  /// three anti-aliased diagonals a set bit takes √2 − ½ of the foreground and a clear bit beside a set one ¼.
  /// </summary>
  internal static void WriteTile(HatchStyle style, Color fore, Color back, Span<int> into) {
    var rows = Rows.Slice((int)style * 8, 8);
    var smoothed = style is HatchStyle.ForwardDiagonal or HatchStyle.BackwardDiagonal or HatchStyle.DiagonalCross;
    Span<int> palette = [
      back.ToArgb(),
      ColorBlending.Blend(back, fore, 0.25f),
      ColorBlending.Blend(back, fore, MathF.Sqrt(2) - 0.5f),
      fore.ToArgb(),
    ];

    for (var y = 0; y < 8; ++y) {
      var row = 0x10101u * rows[7 - y];
      for (var x = 0; x < 8; ++x) {
        var bits = row >> (7 - x);
        var index = smoothed ? (bits & 1) != 0 ? 2 : (bits & 0x82) != 0 ? 1 : 0 : (bits & 1) != 0 ? 3 : 0;
        into[(y * 8) + x] = palette[index];
      }
    }
  }

  /// <inheritdoc/>
  public override object Clone() => new HatchBrush(this.HatchStyle, this.ForegroundColor, this.BackgroundColor);
}

/// <summary>Colour arithmetic GDI+ blends with.</summary>
internal static class ColorBlending {
  /// <summary>
  /// The colour <paramref name="position"/> of the way from <paramref name="start"/> to <paramref name="end"/>:
  /// alpha linear, each colour channel weighted by its colour's share of the alpha, as Wine's GDI+ blends.
  /// </summary>
  internal static int Blend(Color start, Color end, float position) => Blend(start.ToArgb(), end.ToArgb(), position);

  /// <inheritdoc cref="Blend(Color, Color, float)"/>
  internal static int Blend(int start, int end, float position) {
    var pos = (int)MathF.Round(Math.Clamp(position, 0, 1) * 255);
    var startA = ((start >> 24) & 0xFF) * (pos ^ 0xFF);
    var endA = ((end >> 24) & 0xFF) * pos;
    var finalA = startA + endA;
    if (finalA < 0xFF)
      return 0;

    int Channel(int shift) => ((((start >> shift) & 0xFF) * startA) + (((end >> shift) & 0xFF) * endA)) / finalA;

    return ((finalA / 0xFF) << 24) | (Channel(16) << 16) | (Channel(8) << 8) | Channel(0);
  }
}
