namespace Hawkynt.NativeForms.Backends;

/// <summary>The search of a list by a typed letter, for the backends whose widget has none of its own.</summary>
internal static class TypeAhead {
  /// <summary>The next item after <paramref name="after"/>, wrapping, that starts with <paramref name="character"/> whatever its case, or -1.</summary>
  internal static int Next(ReadOnlySpan<string> items, int after, char character) {
    var upper = char.ToUpperInvariant(character);
    for (var step = 1; step <= items.Length; ++step) {
      var i = (after + step + items.Length) % items.Length;
      if (items[i] is { Length: > 0 } text && char.ToUpperInvariant(text[0]) == upper)
        return i;
    }

    return -1;
  }
}
