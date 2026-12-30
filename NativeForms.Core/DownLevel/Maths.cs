#if !NET6_0_OR_GREATER
namespace Hawkynt.NativeForms;

/// <summary>What <see cref="Math"/> and <see cref="MathF"/> lack before .NET 6.</summary>
internal static class Maths {
  extension(Math) {
    /// <summary>The sine and cosine of an angle in radians.</summary>
    public static (double Sin, double Cos) SinCos(double x) => (Math.Sin(x), Math.Cos(x));

#if !NET5_0_OR_GREATER
    /// <summary>A full turn in radians.</summary>
    public static double Tau => 2 * Math.PI;
#endif
  }
}

/// <summary>What <see cref="MathF"/> lacks before .NET 6; a class of its own, as its members share names with those above.</summary>
internal static class FloatMaths {
  extension(MathF) {
    /// <summary>The sine and cosine of an angle in radians.</summary>
    public static (float Sin, float Cos) SinCos(float x) => (MathF.Sin(x), MathF.Cos(x));

#if !NET5_0_OR_GREATER
    /// <summary>A full turn in radians.</summary>
    public static float Tau => 2 * MathF.PI;
#endif

#if !NETCOREAPP3_0_OR_GREATER
    /// <summary>The logarithm to base 2, exact for powers of two.</summary>
    public static float Log2(float x) => (float)Math.Log(x, 2);
#endif
  }
}
#endif
