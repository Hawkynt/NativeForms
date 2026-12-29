using System.Text;

namespace Hawkynt.NativeForms.Design;

/// <summary>
/// Reads a markup extension in braces: <c>{Type argument, Name=value}</c>, where a value is a text, a quoted text or
/// another extension. The grammar is that of [MS-XAML] 6.6.7 with what WPF adds (balanced braces within a value).
/// </summary>
internal sealed class XamlExtensionReader(string text, XamlPosition position, XamlDialect dialect, Func<string, string?> resolve) {
  private const int _MaxDepth = 50;
  private int _at;

  private sealed class SyntaxException(string message) : Exception(message);

  /// <summary>The extension, or <see langword="null"/> with what is wrong with it.</summary>
  internal XamlObject? Read(out string? error) {
    try {
      var result = this.Extension(0);
      if (text.AsSpan(_at).TrimEnd().Length > 0)
        throw new SyntaxException($"text after the closing brace: {text[_at..]}");

      error = null;
      result.Source = text;
      return result;
    } catch (SyntaxException e) {
      error = e.Message;
      return null;
    }
  }

  private char Current => _at < text.Length ? text[_at] : '\0';

  private void SkipSpace() {
    while (_at < text.Length && char.IsWhiteSpace(text[_at]))
      ++_at;
  }

  private XamlObject Extension(int depth) {
    if (depth > _MaxDepth)
      throw new SyntaxException("nested too deep");

    ++_at;
    this.SkipSpace();
    var start = _at;
    while (_at < text.Length && !char.IsWhiteSpace(text[_at]) && text[_at] is not ('}' or ',' or '=' or '{'))
      ++_at;
    var written = text[start.._at];
    if (XamlTypeNames.Parse(written, resolve) is not [var type])
      throw new SyntaxException(written.Length == 0 ? "no name after the opening brace" : $"{written} is not a type name");

    if (type.Name.EndsWith("Extension", StringComparison.Ordinal) && type.Name.Length > "Extension".Length)
      type = type with { Name = type.Name[..^"Extension".Length] };
    var result = new XamlObject(position, type, XamlForm.Extension, resolve);
    var names = dialect.ArgumentsOf(type);
    var isBind = XamlDialect.IsLanguage(type.Namespace) && type.Name == "Bind";
    var arguments = 0;
    var named = false;
    for (this.SkipSpace(); this.Current != '}'; this.SkipSpace()) {
      var argument = this.Value(depth, isBind);
      this.SkipSpace();
      if (this.Current == '=') {
        if (argument is not XamlText { Text: { Length: > 0 } name })
          throw new SyntaxException("a value where a name belongs");

        ++_at;
        this.SkipSpace();
        if (this.Current is '}' or ',' or '\0')
          throw new SyntaxException($"{name} has no value");

        named = true;
        var dot = name.IndexOf('.');
        this.Add(result, dot > 0 && resolve("") is { } space ? new(position, XamlMemberKind.Attached, new(space, name[..dot]), name[(dot + 1)..]) : new(position, XamlMemberKind.Own, null, name),
          this.Value(depth, isBind && name == "Path"));
        this.SkipSpace();
      } else {
        if (named && dialect != XamlDialect.Maui)
          throw new SyntaxException("an argument without a name after one with a name");

        this.Add(result, new(position, XamlMemberKind.Own, null, arguments < names.Length ? names[arguments] : "_" + arguments) { IsArgument = true }, argument);
        ++arguments;
      }

      if (this.Current == ',')
        ++_at;
      else if (this.Current != '}')
        throw new SyntaxException(_at == text.Length ? "no closing brace" : $"{text[_at..]} where a comma or the closing brace belongs");
    }

    ++_at;
    return result;
  }

  private void Add(XamlObject target, XamlMember member, XamlValue value) {
    if (target.Members.Exists(m => m.Name == member.Name && m.Kind == member.Kind && m.Owner == member.Owner))
      throw new SyntaxException($"{member.Name} is set twice");

    member.Values.Add(value);
    target.Members.Add(member);
  }

  private XamlValue Value(int depth, bool isFunction) {
    var quote = this.Current;
    if (quote is '\'' or '"' && !isFunction) {
      var quoted = this.Quoted(quote);
      // WPF reads an extension in quotes as one; MAUI takes the text.
      if (dialect == XamlDialect.Maui || !quoted.StartsWith('{') || quoted.StartsWith("{}", StringComparison.Ordinal))
        return new XamlText(position, Unescape(quoted));

      return new XamlExtensionReader(quoted, position, dialect, resolve).Read(out var error) ?? throw new SyntaxException(error!);
    }

    if (quote == '{' && !text.AsSpan(_at).StartsWith("{}"))
      return this.Extension(depth + 1);

    var start = _at;
    var braces = 0;
    var brackets = 0;
    for (; _at < text.Length; ++_at) {
      var c = text[_at];
      if (c == '\\' && _at + 1 < text.Length)
        ++_at;
      else if (isFunction && c is '\'' or '"') {
        this.Quoted(c);
        --_at;
      } else if (isFunction && c == '(')
        ++brackets;
      else if (isFunction && c == ')')
        --brackets;
      else if (c == '{')
        ++braces;
      else if (c == '}' && braces > 0)
        --braces;
      else if (brackets > 0)
        continue;
      else if (c is '}' or ',' or '=')
        break;
      else if (c is '\'' or '"')
        throw new SyntaxException("a quote within a value");
    }

    if (braces > 0)
      throw new SyntaxException("no closing brace");
    var value = text[start.._at].TrimEnd();
    if (value.Length == 0)
      throw new SyntaxException(_at == text.Length ? "no closing brace" : "an empty value");

    return new XamlText(position, Unescape(value));
  }

  /// <summary>The text between quotes with its escapes, and the reader behind it.</summary>
  private string Quoted(char quote) {
    var start = ++_at;
    while (_at < text.Length && text[_at] != quote)
      _at += text[_at] == '\\' ? 2 : 1;
    if (_at >= text.Length)
      throw new SyntaxException("a quote that is not closed");

    return text[start.._at++];
  }

  private static string Unescape(string value) {
    if (value.StartsWith("{}", StringComparison.Ordinal))
      value = value[2..];
    if (!value.Contains('\\'))
      return value;

    var result = new StringBuilder(value.Length);
    for (var i = 0; i < value.Length; ++i)
      if (value[i] != '\\')
        result.Append(value[i]);
      else if (++i < value.Length)
        result.Append(value[i]);
    return result.ToString();
  }
}
