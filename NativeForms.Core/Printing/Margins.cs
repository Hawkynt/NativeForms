using System.Globalization;

namespace Hawkynt.NativeForms.Printing;

/// <summary>
/// The four margins of a printed page, in hundredths of an inch as in <c>System.Drawing.Printing.Margins</c>.
/// A fresh instance has one inch (100) on every side.
/// </summary>
public sealed partial class Margins : IEquatable<Margins> {
  private int _left, _right, _top, _bottom;

  /// <summary>One-inch margins.</summary>
  public Margins() : this(100, 100, 100, 100) { }

  /// <summary>The given margins, in hundredths of an inch.</summary>
  /// <exception cref="ArgumentOutOfRangeException">A margin is negative.</exception>
  public Margins(int left, int right, int top, int bottom) {
    this.Left = left;
    this.Right = right;
    this.Top = top;
    this.Bottom = bottom;
  }

  /// <summary>The left margin, in hundredths of an inch.</summary>
  /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
  public int Left { get => _left; set => _left = NonNegative(value); }

  /// <summary>The right margin, in hundredths of an inch.</summary>
  /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
  public int Right { get => _right; set => _right = NonNegative(value); }

  /// <summary>The top margin, in hundredths of an inch.</summary>
  /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
  public int Top { get => _top; set => _top = NonNegative(value); }

  /// <summary>The bottom margin, in hundredths of an inch.</summary>
  /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
  public int Bottom { get => _bottom; set => _bottom = NonNegative(value); }

  /// <summary>A copy that changes independently.</summary>
  public Margins Clone() => new(_left, _right, _top, _bottom);

  /// <inheritdoc/>
  public bool Equals(Margins? other) => other is not null && other._left == _left && other._right == _right && other._top == _top && other._bottom == _bottom;

  /// <inheritdoc/>
  public override bool Equals(object? obj) => obj is Margins other && this.Equals(other);

  /// <inheritdoc/>
  public override int GetHashCode() => HashCode.Combine(_left, _right, _top, _bottom);

  /// <inheritdoc/>
  public override string ToString()
      => Culture.Format(CultureInfo.InvariantCulture, $"[Margins Left={_left} Right={_right} Top={_top} Bottom={_bottom}]");

  /// <summary>Whether two margins are equal, both <see langword="null"/> included.</summary>
  public static bool operator ==(Margins? left, Margins? right) => left is null ? right is null : left.Equals(right);

  /// <summary>Whether two margins differ.</summary>
  public static bool operator !=(Margins? left, Margins? right) => !(left == right);

  private static int NonNegative(int value) {
    ArgumentOutOfRangeException.ThrowIfNegative(value);
    return value;
  }
}
