namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>
/// GDI+'s rotations and flips (<c>System.Drawing.RotateFlipType</c>), with GDI+'s values: the low two bits are the
/// clockwise quarter turns, bit 2 a horizontal flip after the turn, so each flip about Y is a half turn and a flip
/// about X.
/// </summary>
public enum RotateFlipType {
  /// <summary>Neither turned nor flipped.</summary>
  RotateNoneFlipNone = 0,
  /// <summary>A quarter turn clockwise.</summary>
  Rotate90FlipNone = 1,
  /// <summary>A half turn.</summary>
  Rotate180FlipNone = 2,
  /// <summary>Three quarter turns clockwise.</summary>
  Rotate270FlipNone = 3,
  /// <summary>Flipped horizontally.</summary>
  RotateNoneFlipX = 4,
  /// <summary>A quarter turn clockwise, then flipped horizontally.</summary>
  Rotate90FlipX = 5,
  /// <summary>A half turn, then flipped horizontally.</summary>
  Rotate180FlipX = 6,
  /// <summary>Three quarter turns clockwise, then flipped horizontally.</summary>
  Rotate270FlipX = 7,
  /// <summary>Flipped vertically.</summary>
  RotateNoneFlipY = Rotate180FlipX,
  /// <summary>A quarter turn clockwise, then flipped vertically.</summary>
  Rotate90FlipY = Rotate270FlipX,
  /// <summary>A half turn, then flipped vertically.</summary>
  Rotate180FlipY = RotateNoneFlipX,
  /// <summary>Three quarter turns clockwise, then flipped vertically.</summary>
  Rotate270FlipY = Rotate90FlipX,
  /// <summary>Flipped both ways.</summary>
  RotateNoneFlipXY = Rotate180FlipNone,
  /// <summary>A quarter turn clockwise, then flipped both ways.</summary>
  Rotate90FlipXY = Rotate270FlipNone,
  /// <summary>A half turn, then flipped both ways.</summary>
  Rotate180FlipXY = RotateNoneFlipNone,
  /// <summary>Three quarter turns clockwise, then flipped both ways.</summary>
  Rotate270FlipXY = Rotate90FlipNone,
}
