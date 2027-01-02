namespace Hawkynt.NativeForms.Drawing;

/// <summary>The axis a <see cref="IGraphics.FillGradient"/> runs along.</summary>
public enum GradientDirection {
  /// <summary>From the start colour in the top row to the end colour in the bottom row.</summary>
  Vertical,

  /// <summary>From the start colour in the left column to the end colour in the right column.</summary>
  Horizontal,
}
