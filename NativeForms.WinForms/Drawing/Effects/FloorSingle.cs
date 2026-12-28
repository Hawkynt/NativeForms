namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>
/// A <see cref="float"/> whose every operation rounds toward minus infinity. GDI+ sets that rounding mode while it
/// works out an effect, and its half-way cases show it: 5 × 1.1 + 0.5 floors to 5 there and to 6 in the usual mode.
/// The colour tables of <see cref="EffectTables"/> calculated in it match GDI+'s.
/// </summary>
internal readonly struct FloorSingle(float value) {
  public float Value { get; } = value;

  /// <summary>The largest <see cref="float"/> not above <paramref name="exact"/>.</summary>
  public static FloorSingle Of(double exact) {
    var nearest = (float)exact;
    return new(nearest > exact ? MathF.BitDecrement(nearest) : nearest);
  }

  public static implicit operator FloorSingle(float value) => new(value);

  public static FloorSingle operator +(FloorSingle a, FloorSingle b) => Of((double)a.Value + b.Value);
  public static FloorSingle operator -(FloorSingle a, FloorSingle b) => Of((double)a.Value - b.Value);
  public static FloorSingle operator *(FloorSingle a, FloorSingle b) => Of((double)a.Value * b.Value);
  public static FloorSingle operator /(FloorSingle a, FloorSingle b) => Of((double)a.Value / b.Value);
  public static FloorSingle operator -(FloorSingle a) => new(-a.Value);

  public static bool operator <(FloorSingle a, FloorSingle b) => a.Value < b.Value;
  public static bool operator >(FloorSingle a, FloorSingle b) => a.Value > b.Value;
  public static bool operator <=(FloorSingle a, FloorSingle b) => a.Value <= b.Value;
  public static bool operator >=(FloorSingle a, FloorSingle b) => a.Value >= b.Value;

  public static FloorSingle Min(FloorSingle a, FloorSingle b) => a.Value <= b.Value ? a : b;
  public static FloorSingle Max(FloorSingle a, FloorSingle b) => a.Value >= b.Value ? a : b;

  public static FloorSingle Pow(FloorSingle x, FloorSingle y) => Of(Math.Pow(x.Value, y.Value));

  /// <summary>Rounded half up: the floor of the value plus a half.</summary>
  public int Round() => (int)MathF.Floor((this + 0.5f).Value);

  /// <summary><see cref="Round"/> held to a byte.</summary>
  public byte ToByte() => (byte)Math.Clamp(this.Round(), 0, 255);
}
