using System.Globalization;

namespace Hawkynt.NativeForms;

public static partial class Application {
  private static string _uiCulture = CultureInfo.CurrentUICulture.Name;
  private static string[] _uiCultureFallbacks = FallbacksOf(CultureInfo.CurrentUICulture.Name);

  /// <summary>
  /// The language the user interface shows, as a culture name (<c>de</c>, <c>fr-CA</c>; empty for the
  /// neutral resources). Generated resource accessors read it on every access, and forms with localized
  /// properties re-apply them when it changes, so assigning it switches the language at run time.
  /// </summary>
  /// <remarks>
  /// A name rather than a <see cref="CultureInfo"/>, so that switching works under
  /// <c>InvariantGlobalization</c>, where the runtime creates no culture but the invariant one. Where the
  /// runtime can create the culture, <see cref="CultureInfo.CurrentUICulture"/> and
  /// <see cref="CultureInfo.DefaultThreadCurrentUICulture"/> follow it. The initial value is the current UI
  /// culture's name. Every change raises <see cref="UICultureChanged"/>; assigning the current value again
  /// does nothing.
  /// </remarks>
  /// <example>
  /// <code>
  /// Application.UICulture = "de";
  /// label.Text = Strings.Greeting;   // "Hallo", from Strings.de.resx
  /// </code>
  /// </example>
  /// <exception cref="ArgumentNullException">The value is <see langword="null"/>.</exception>
  public static string UICulture {
    get => _uiCulture;
    set {
      ArgumentNullException.ThrowIfNull(value);
      if (string.Equals(value, _uiCulture, StringComparison.OrdinalIgnoreCase))
        return;

      _uiCulture = value;
      _uiCultureFallbacks = FallbacksOf(value);
      try {
        var culture = CultureInfo.GetCultureInfo(value);
#if NETFRAMEWORK && !NET46_OR_GREATER
        // .NET Framework 4.5 has no setter on CultureInfo; this is what the setter does.
        Thread.CurrentThread.CurrentUICulture = culture;
#else
        CultureInfo.CurrentUICulture = culture;
#endif
        CultureInfo.DefaultThreadCurrentUICulture = culture;
      } catch (CultureNotFoundException) {
        // InvariantGlobalization, or a name the runtime does not know: the toolkit still switches.
      }

      UICultureChanged?.Invoke(null, EventArgs.Empty);
    }
  }

  /// <summary>Raised after <see cref="UICulture"/> changed.</summary>
  public static event EventHandler? UICultureChanged;

  /// <summary>
  /// The cultures to look a localized value up in, most specific first, without the neutral one:
  /// <c>de-AT</c> gives <c>de-AT</c>, <c>de</c>; <c>zh-Hant-TW</c> gives <c>zh-Hant-TW</c>, <c>zh-Hant</c>,
  /// <c>zh</c>; an empty <see cref="UICulture"/> gives nothing. The names are lower case, so a lookup can
  /// compare them ordinally.
  /// </summary>
  public static ReadOnlySpan<string> UICultureFallbacks => _uiCultureFallbacks;

  private static string[] FallbacksOf(string name) {
    if (name.Length == 0)
      return [];

    var list = new List<string>(3);
    var current = name.ToLowerInvariant();
    while (current.Length > 0) {
      list.Add(current);
      var dash = current.LastIndexOf('-');
      current = dash < 0 ? "" : current[..dash];
    }

    return [.. list];
  }
}
