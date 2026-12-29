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
public sealed class HatchBrush : Brush {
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
    HatchTiles.Write((int)hatchstyle, foreColor, backColor, _tile);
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

  /// <inheritdoc/>
  public override object Clone() => new HatchBrush(this.HatchStyle, this.ForegroundColor, this.BackgroundColor);
}
