using System.Runtime.CompilerServices;

namespace Hawkynt.NativeForms;

/// <summary>Interpolated text with the numbers of a given culture, on every framework.</summary>
/// <remarks>
/// <c>string.Create(IFormatProvider, …)</c> for interpolated text came with .NET 6. Where the framework has it this is
/// the framework's own, before it the text is formatted through <see cref="FormattableString"/>.
/// </remarks>
internal static class Culture {
#if NET6_0_OR_GREATER
  /// <summary><paramref name="text"/> formatted with <paramref name="provider"/>.</summary>
  public static string Format(IFormatProvider provider, [InterpolatedStringHandlerArgument(nameof(provider))] ref DefaultInterpolatedStringHandler text)
    => string.Create(provider, ref text);
#else
  /// <summary><paramref name="text"/> formatted with <paramref name="provider"/>.</summary>
  public static string Format(IFormatProvider provider, FormattableString text) => text.ToString(provider);
#endif
}
