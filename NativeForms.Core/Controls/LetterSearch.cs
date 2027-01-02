namespace Hawkynt.NativeForms;

/// <summary>
/// The text typed so far on a <see cref="ListView"/> or a tree: characters less than a second apart belong together, as in the
/// native controls. One for all controls, as only the focused one is typed into.
/// </summary>
internal static class LetterSearch {
  /// <summary>Measured on the native controls: 986 ms join, 1005 ms start over.</summary>
  private const int _TimeoutMs = 1000;

  private static readonly WeakReference<Control?> _Owner = new(null);
  private static string _typed = string.Empty;
  private static long _last;

  /// <summary>The clock the characters are timed by, in milliseconds; replaceable so tests can drive time.</summary>
  internal static Func<long> Clock { get; set; } = static () => Environment.TickCount64;

  /// <summary>Whether a character typed on <paramref name="owner"/> now would join the ones before it.</summary>
  internal static bool IsRunning(Control owner)
      => _typed.Length > 0 && _Owner.TryGetTarget(out var last) && ReferenceEquals(last, owner) && Clock() - _last < _TimeoutMs;

  /// <summary>
  /// Adds a character typed on <paramref name="owner"/> and returns the text to search for. <paramref name="next"/> says the
  /// search starts after the current item, which one character does and the same one repeated; other texts start at it.
  /// </summary>
  internal static string Add(Control owner, char character, out bool next) {
    if (IsRunning(owner))
      _typed += character;
    else {
      _typed = character.ToString();
      _Owner.SetTarget(owner);
    }

    _last = Clock();
    var first = char.ToUpperInvariant(_typed[0]);
    foreach (var c in _typed)
      if (char.ToUpperInvariant(c) != first) {
        next = false;
        return _typed;
      }

    next = true;
    return _typed[..1];
  }
}
