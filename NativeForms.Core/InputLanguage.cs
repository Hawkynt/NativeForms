using System.Globalization;
using Hawkynt.NativeForms.Backends;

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

  /// <summary>
  /// The keyboard input language in use; setting it switches the layout where the platform lets an application
  /// (Win32). Without a platform that reports one, the language of the current culture.
  /// </summary>
  public static InputLanguage CurrentInputLanguage {
    get => Backend?.GetInputLanguage(systemDefault: false) ?? OfCulture(CultureInfo.CurrentCulture);
    set {
      ArgumentNullException.ThrowIfNull(value);
      Backend?.SetInputLanguage(value);
    }
  }

  /// <summary>The system's default keyboard input language, or <see cref="CurrentInputLanguage"/> where the platform names none.</summary>
  public static InputLanguage DefaultInputLanguage => Backend?.GetInputLanguage(systemDefault: true) ?? CurrentInputLanguage;

  /// <summary>The installed keyboard input languages; just <see cref="CurrentInputLanguage"/> where the platform cannot list them.</summary>
  public static InputLanguageCollection InstalledInputLanguages => new(Backend?.GetInputLanguages() is { Count: > 0 } all ? [.. all] : [CurrentInputLanguage]);

  /// <summary>The installed input language of <paramref name="culture"/>, or <see langword="null"/> when none types in it.</summary>
  public static InputLanguage? FromCulture(CultureInfo culture) {
    ArgumentNullException.ThrowIfNull(culture);
    foreach (var language in InstalledInputLanguages)
      if (language.Culture.Equals(culture))
        return language;
    return null;
  }

  private static IPlatformBackend? Backend => Application.Current ?? BackendRegistry.TryResolve();

  private static InputLanguage OfCulture(CultureInfo culture) => new(culture, culture.DisplayName);

  /// <summary>Whether <paramref name="obj"/> is the same language: the same culture, layout and handle.</summary>
  public override bool Equals(object? obj)
    => obj is InputLanguage other && other.Handle == this.Handle && other.Culture.Equals(this.Culture) && other.LayoutName == this.LayoutName;

  /// <inheritdoc/>
  public override int GetHashCode() => HashCode.Combine(this.Handle, this.Culture, this.LayoutName);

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
