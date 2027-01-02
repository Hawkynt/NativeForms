using System.Collections;

namespace Hawkynt.NativeForms;

/// <summary>
/// The installed keyboard input languages (<see cref="InputLanguage.InstalledInputLanguages"/>), read-only, with the
/// queries of <c>System.Windows.Forms.InputLanguageCollection</c>.
/// </summary>
public sealed partial class InputLanguageCollection : IReadOnlyList<InputLanguage> {
  private readonly InputLanguage[] _languages;

  internal InputLanguageCollection(InputLanguage[] languages) => _languages = languages;

  /// <summary>The language at <paramref name="index"/>.</summary>
  public InputLanguage this[int index] => _languages[index];

  /// <inheritdoc/>
  public int Count => _languages.Length;

  /// <summary>Whether <paramref name="value"/> is installed.</summary>
  public bool Contains(InputLanguage value) => this.IndexOf(value) >= 0;

  /// <summary>Copies the languages into <paramref name="array"/> from <paramref name="index"/> on.</summary>
  public void CopyTo(InputLanguage[] array, int index) => _languages.CopyTo(array, index);

  /// <summary>The position of <paramref name="value"/>, or -1 when it is not installed.</summary>
  public int IndexOf(InputLanguage value) => Array.IndexOf(_languages, value);

  /// <inheritdoc/>
  public IEnumerator<InputLanguage> GetEnumerator() => ((IEnumerable<InputLanguage>)_languages).GetEnumerator();

  IEnumerator IEnumerable.GetEnumerator() => this.GetEnumerator();
}
