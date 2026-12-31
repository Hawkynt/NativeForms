using System.Drawing;

namespace Hawkynt.NativeForms;

/// <summary><c>RebeccaPurple</c>, the one known colour added after .NET Framework.</summary>
internal static class NewerColors {
#if !NET6_0_OR_GREATER && !NETSTANDARD2_0
  extension(KnownColor) {
    /// <summary>CSS 4's colour <c>#663399</c>.</summary>
    public static KnownColor RebeccaPurple => (KnownColor)175;
  }
#endif

  /// <summary>The colour <paramref name="color"/> names, <c>RebeccaPurple</c> also where the framework does not know it.</summary>
  public static Color Of(KnownColor color)
#if NET6_0_OR_GREATER
    => Color.FromKnownColor(color);
#else
    => (int)color == 175 ? Color.FromArgb(0x66, 0x33, 0x99) : Color.FromKnownColor(color);
#endif
}
