namespace Hawkynt.NativeForms.Backends.Windows;

/// <summary>Turns a keyboard layout handle (<c>HKL</c>) into the toolkit's <see cref="InputLanguage"/>.</summary>
internal static unsafe class Win32InputLanguage {
  /// <summary>
  /// The language of <paramref name="hkl"/>: its low word is the LCID, named through <c>LCIDToLocaleName</c>.
  /// Under invariant globalization the culture is the invariant one, and the layout keeps the system's name.
  /// </summary>
  internal static InputLanguage FromHkl(nint hkl) {
    var lcid = (uint)(hkl & 0xFFFF);
    var buffer = stackalloc char[85]; // LOCALE_NAME_MAX_LENGTH
    var length = NativeMethods.LCIDToLocaleName(lcid, buffer, 85, 0);
    var name = length > 1 ? new string(buffer, 0, length - 1) : string.Empty;
    var display = name.Length == 0 ? 0 : NativeMethods.GetLocaleInfoEx(name, NativeMethods.LOCALE_SLOCALIZEDDISPLAYNAME, buffer, 85);
    var layout = display > 1 ? new string(buffer, 0, display - 1) : name;
    return new(InputLanguage.CultureOf(name), layout, hkl);
  }
}
