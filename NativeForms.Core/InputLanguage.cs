using System.Globalization;

namespace Hawkynt.NativeForms;

/// <summary>
/// A keyboard input language, matching the data of <c>System.Windows.Forms.InputLanguage</c>: the
/// culture it types in, the name of its keyboard layout and the platform's handle for it.
/// </summary>
/// <param name="culture">The culture of the language.</param>
/// <param name="layoutName">The keyboard layout's name, or the culture's name where the platform names none.</param>
/// <param name="handle">The platform's handle for the layout (a Win32 <c>HKL</c>); zero where there is none.</param>
public sealed class InputLanguage(CultureInfo culture, string layoutName, nint handle = 0) {
  /// <summary>The culture of the language.</summary>
  public CultureInfo Culture { get; } = culture ?? throw new ArgumentNullException(nameof(culture));

  /// <summary>The keyboard layout's name.</summary>
  public string LayoutName { get; } = layoutName ?? culture.DisplayName;

  /// <summary>The platform's handle for the layout (a Win32 <c>HKL</c>); zero where there is none.</summary>
  public nint Handle { get; } = handle;

  /// <inheritdoc/>
  public override string ToString() => this.LayoutName;

  /// <summary>
  /// The culture named <paramref name="name"/> (<c>de-DE</c>), or the invariant culture when there is no such
  /// culture or the process runs with invariant globalization — what the toolkit's own apps publish with.
  /// </summary>
  internal static CultureInfo CultureOf(string? name) {
    if (string.IsNullOrEmpty(name))
      return CultureInfo.InvariantCulture;

    try {
      return CultureInfo.GetCultureInfo(name);
    } catch (CultureNotFoundException) {
      return CultureInfo.InvariantCulture;
    }
  }
}
