namespace Hawkynt.NativeForms;

/// <summary>
/// <see cref="StringSplitOptions"/>.TrimEntries combined with RemoveEmptyEntries, on every framework.
/// </summary>
/// <remarks>
/// TrimEntries is a .NET 5 enum value, and an enum cannot be given a member by a polyfill: before
/// .NET 5 the flag would be passed through and ignored. Where the framework has it this is the
/// framework's own split.
/// </remarks>
internal static class TrimmedSplit {
  /// <summary>The non-empty parts of <paramref name="text"/> between <paramref name="separator"/>s, each trimmed.</summary>
  public static string[] Split(string text, string separator) {
#if NET5_0_OR_GREATER
    return text.Split(separator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
#else
    return Trimmed(text.Split([separator], StringSplitOptions.None));
#endif
  }

  /// <summary>The non-empty parts of <paramref name="text"/> between <paramref name="separator"/>s, each trimmed.</summary>
  public static string[] Split(string text, char separator) {
#if NET5_0_OR_GREATER
    return text.Split(separator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
#else
    return Trimmed(text.Split([separator], StringSplitOptions.None));
#endif
  }

  /// <summary>Every part of <paramref name="text"/> between <paramref name="separator"/>s, each trimmed, the empty ones too.</summary>
  public static string[] SplitAll(string text, char separator) {
    var parts = text.Split([separator], StringSplitOptions.None);
    for (var i = 0; i < parts.Length; ++i)
      parts[i] = parts[i].Trim();

    return parts;
  }

#if !NET5_0_OR_GREATER
  private static string[] Trimmed(string[] parts) {
    var kept = 0;
    foreach (var part in parts) {
      var trimmed = part.Trim();
      if (trimmed.Length > 0)
        parts[kept++] = trimmed;
    }

    if (kept == parts.Length)
      return parts;

    var result = new string[kept];
    Array.Copy(parts, result, kept);
    return result;
  }
#endif
}
