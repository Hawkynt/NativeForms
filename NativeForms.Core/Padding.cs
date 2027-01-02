using System.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>
/// The spacing a layout container reserves around a control's outside edge, in pixels per side.
/// A 16-byte value type, so every control carries a <see cref="Control.Margin"/> without allocation.
/// </summary>
/// <param name="Left">The spacing left of the control.</param>
/// <param name="Top">The spacing above the control.</param>
/// <param name="Right">The spacing right of the control.</param>
/// <param name="Bottom">The spacing below the control.</param>
public readonly record struct Padding(int Left, int Top, int Right, int Bottom) {
  /// <summary>Creates a padding with the same spacing on every side.</summary>
  public Padding(int all) : this(all, all, all, all) { }

  /// <summary>No spacing on any side.</summary>
  public static readonly Padding Empty;

  /// <summary>The uniform spacing when all four sides agree, otherwise -1; initializing it sets every side.</summary>
  public int All {
    get => this.Left == this.Top && this.Top == this.Right && this.Right == this.Bottom ? this.Left : -1;
    init => (this.Left, this.Top, this.Right, this.Bottom) = (value, value, value, value);
  }

  /// <summary>The combined horizontal spacing: <see cref="Left"/> + <see cref="Right"/>.</summary>
  public int Horizontal => this.Left + this.Right;

  /// <summary>The combined vertical spacing: <see cref="Top"/> + <see cref="Bottom"/>.</summary>
  public int Vertical => this.Top + this.Bottom;

  /// <summary>The combined spacing as a size: <see cref="Horizontal"/> by <see cref="Vertical"/>.</summary>
  public Size Size => new(this.Horizontal, this.Vertical);

  /// <summary>The side-by-side sum of two paddings.</summary>
  public static Padding Add(Padding p1, Padding p2) => p1 + p2;

  /// <summary>The side-by-side difference of two paddings.</summary>
  public static Padding Subtract(Padding p1, Padding p2) => p1 - p2;

  /// <summary>The side-by-side sum of two paddings.</summary>
  public static Padding operator +(Padding p1, Padding p2)
      => new(p1.Left + p2.Left, p1.Top + p2.Top, p1.Right + p2.Right, p1.Bottom + p2.Bottom);

  /// <summary>The side-by-side difference of two paddings.</summary>
  public static Padding operator -(Padding p1, Padding p2)
      => new(p1.Left - p2.Left, p1.Top - p2.Top, p1.Right - p2.Right, p1.Bottom - p2.Bottom);
}
