namespace Hawkynt.NativeForms.Design;

/// <summary>Type names with their arguments: <c>s:Dictionary(x:String, local:Order), x:Int32</c>.</summary>
internal static class XamlTypeNames {
  /// <summary>The names of a list; empty when the text is not one.</summary>
  internal static IReadOnlyList<XamlTypeName> Parse(string text, Func<string, string?> resolve) {
    var at = 0;
    var names = List(text, ref at, resolve, 0);
    return names is not null && at == text.Length ? names : [];
  }

  private static List<XamlTypeName>? List(string text, ref int at, Func<string, string?> resolve, int depth) {
    if (depth > 20)
      return null;

    var names = new List<XamlTypeName>();
    for (;;) {
      var start = at;
      while (at < text.Length && text[at] is not ('(' or ')' or ','))
        ++at;
      var parts = text[start..at].Trim().Split(':');
      if (parts.Length > 2 || !IsName(parts[^1]) || resolve(parts.Length == 2 ? parts[0] : "") is not { } space)
        return null;

      var name = new XamlTypeName(space, parts[^1]);
      if (at < text.Length && text[at] == '(') {
        ++at;
        if (List(text, ref at, resolve, depth + 1) is not { } arguments || at == text.Length || text[at] != ')')
          return null;

        ++at;
        name = name with { Arguments = arguments };
        while (at < text.Length && text[at] == ' ')
          ++at;
      }

      names.Add(name);
      if (at == text.Length || text[at] != ',')
        return names;
      ++at;
    }
  }

  /// <summary>An identifier, dotted for a nested type or a member, and with <c>[]</c> for an array.</summary>
  private static bool IsName(string text) {
    var name = text.TrimEnd('[', ']', ',');
    return name.Length > 0 && !char.IsDigit(name[0]) && name.All(c => char.IsLetterOrDigit(c) || c is '_' or '.' or '+');
  }
}
