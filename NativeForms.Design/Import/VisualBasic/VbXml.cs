using System.Globalization;
using System.Text;

namespace Hawkynt.NativeForms.Design.VisualBasic;

/// <summary>A piece of an XML literal (VB spec 2.4.8 / chapter 11.23).</summary>
internal abstract record VbXmlNode;

/// <summary><c>p:local</c>; <see cref="Prefix"/> is null without a colon.</summary>
internal sealed record VbXmlName(string? Prefix, string Local);

/// <summary>A <c>&lt;%= expression %&gt;</c> hole; <see cref="Index"/> counts the literal's holes in source order.</summary>
internal sealed record VbXmlEmbedded(int Index, int Start, int Length) : VbXmlNode;

/// <summary><c>name="value"</c> or <c>name=&lt;%= expression %&gt;</c>; the value has its references and whitespace normalized.</summary>
internal sealed record VbXmlAttribute(VbXmlName Name, string? Value, VbXmlEmbedded? Expression) : VbXmlNode;

/// <summary>An element; <see cref="Name"/> or <see cref="NameExpression"/> names it, <see cref="Attributes"/> holds attributes and attribute holes.</summary>
internal sealed record VbXmlElement(VbXmlName? Name, VbXmlEmbedded? NameExpression, IReadOnlyList<VbXmlNode> Attributes, IReadOnlyList<VbXmlNode> Content, bool HasEndTag)
  : VbXmlNode;

/// <summary>Character data with its references resolved; whitespace-only runs are not kept, as in Visual Basic.</summary>
internal sealed record VbXmlText(string Value) : VbXmlNode;

internal sealed record VbXmlCData(string Value) : VbXmlNode;

internal sealed record VbXmlComment(string Value) : VbXmlNode;

internal sealed record VbXmlProcessingInstruction(string Target, string Data) : VbXmlNode;

/// <summary><c>&lt;?xml version="1.0"?&gt;</c> followed by the document's nodes.</summary>
internal sealed record VbXmlDocument(string Version, string? Encoding, string? Standalone, IReadOnlyList<VbXmlNode> Content) : VbXmlNode;

/// <summary>
/// Recognizes an XML literal in Visual Basic source: an element, a document, a comment, a CDATA section or a
/// processing instruction, with <c>&lt;%= … %&gt;</c> holes. The lexer asks it where an expression may start;
/// anything that is not well-formed is no literal (an attribute such as <c>&lt;Out&gt;</c>, a comparison).
/// </summary>
internal static class VbXml {
  /// <summary>The literal at <paramref name="start"/> (a <c>&lt;</c>), or null; <paramref name="end"/> is the position after it.</summary>
  internal static VbXmlNode? Scan(string text, int start, out int end) {
    var scanner = new Scanner(text, start);
    VbXmlNode? node;
    try {
      node = scanner.Literal();
    } catch (FormatException) {
      node = null;
    }
    end = node is null ? start : scanner.Position;
    return node;
  }

  private sealed class Scanner(string text, int position) {
    private int _embedded;

    internal int Position => position;

    private char Peek(int offset = 0) => position + offset < text.Length ? text[position + offset] : '\0';

    private bool At(string s) => string.CompareOrdinal(text, position, s, 0, s.Length) == 0;

    private static FormatException Malformed() => new();

    private void Expect(string s) {
      if (!this.At(s))
        throw Malformed();
      position += s.Length;
    }

    private bool Accept(string s) {
      if (!this.At(s))
        return false;
      position += s.Length;
      return true;
    }

    private void SkipWhitespace() {
      while (IsWhitespace(this.Peek()))
        ++position;
    }

    private static bool IsWhitespace(char c) => c is ' ' or '\t' or '\r' or '\n';

    internal VbXmlNode? Literal() {
      if (this.At("<?xml") && IsWhitespace(this.Peek(5)))
        return this.Document();
      if (this.At("<!--"))
        return this.Comment();
      if (this.At("<![CDATA["))
        return this.CData();
      if (this.At("<?"))
        return this.ProcessingInstruction();
      if (this.At("<%="))
        return null;
      return this.Element();
    }

    private VbXmlDocument Document() {
      position += 5;
      string? version = null, encoding = null, standalone = null;
      while (true) {
        this.SkipWhitespace();
        if (this.Accept("?>"))
          break;
        var name = this.Name();
        this.SkipWhitespace();
        this.Expect("=");
        this.SkipWhitespace();
        var value = this.QuotedValue();
        switch (name.Local) {
          case "version": version = value; break;
          case "encoding": encoding = value; break;
          case "standalone": standalone = value; break;
          default: throw Malformed();
        }
      }
      if (version is null)
        throw Malformed();
      var content = new List<VbXmlNode>();
      // Misc* element Misc*: whitespace may separate them; after the root only comments and instructions continue it.
      var root = false;
      while (true) {
        var before = position;
        this.SkipWhitespace();
        if (this.At("<!--"))
          content.Add(this.Comment());
        else if (this.At("<?"))
          content.Add(this.ProcessingInstruction());
        else if (!root && this.At("<%=")) {
          content.Add(this.Embedded());
          root = true;
        } else if (!root && this.Peek() == '<') {
          content.Add(this.Element());
          root = true;
        } else {
          if (!root)
            throw Malformed();
          position = before;
          return new(version, encoding, standalone, content);
        }
      }
    }

    private VbXmlComment Comment() {
      position += 4;
      var end = text.IndexOf("-->", position, StringComparison.Ordinal);
      if (end < 0)
        throw Malformed();
      var value = text[position..end];
      position = end + 3;
      return new(Normalize(value));
    }

    private VbXmlCData CData() {
      position += 9;
      var end = text.IndexOf("]]>", position, StringComparison.Ordinal);
      if (end < 0)
        throw Malformed();
      var value = text[position..end];
      position = end + 3;
      return new(Normalize(value));
    }

    private VbXmlProcessingInstruction ProcessingInstruction() {
      position += 2;
      var target = this.Name();
      if (target.Prefix is not null || target.Local.Equals("xml", StringComparison.OrdinalIgnoreCase))
        throw Malformed();
      this.SkipWhitespace();
      var end = text.IndexOf("?>", position, StringComparison.Ordinal);
      if (end < 0)
        throw Malformed();
      var data = text[position..end];
      position = end + 2;
      return new(target.Local, Normalize(data));
    }

    private VbXmlElement Element() {
      this.Expect("<");
      VbXmlName? name = null;
      VbXmlEmbedded? nameExpression = null;
      if (this.At("<%="))
        nameExpression = this.Embedded();
      else
        name = this.Name();
      var attributes = new List<VbXmlNode>();
      while (true) {
        var spaced = IsWhitespace(this.Peek());
        this.SkipWhitespace();
        if (this.Accept("/>"))
          return new(name, nameExpression, attributes, [], false);
        if (this.Accept(">"))
          break;
        if (!spaced)
          throw Malformed();
        if (this.At("<%=")) {
          attributes.Add(this.Embedded());
          continue;
        }
        var attributeName = this.Name();
        this.SkipWhitespace();
        this.Expect("=");
        this.SkipWhitespace();
        attributes.Add(this.At("<%=")
          ? new VbXmlAttribute(attributeName, null, this.Embedded())
          : new VbXmlAttribute(attributeName, this.QuotedValue(), null));
      }
      var content = new List<VbXmlNode>();
      var run = new StringBuilder();
      while (true) {
        if (position >= text.Length)
          throw Malformed();
        var c = this.Peek();
        if (c == '&') {
          run.Append(this.Reference());
          continue;
        }
        if (c != '<') {
          run.Append(this.LineEnd() ? '\n' : text[position++]);
          continue;
        }
        Flush(content, run);
        if (this.At("</")) {
          position += 2;
          if (this.Peek() != '>') {
            var closing = this.Name();
            if (name is null || closing != name)
              throw Malformed();
            this.SkipWhitespace();
          }
          this.Expect(">");
          return new(name, nameExpression, attributes, content, true);
        }
        if (this.At("<!--"))
          content.Add(this.Comment());
        else if (this.At("<![CDATA["))
          content.Add(this.CData());
        else if (this.At("<%="))
          content.Add(this.Embedded());
        else if (this.At("<?"))
          content.Add(this.ProcessingInstruction());
        else
          content.Add(this.Element());
      }
    }

    // XML end-of-line handling: CR LF and a lone CR read as LF.
    private bool LineEnd() {
      if (this.Peek() == '\n' || this.Peek() == '\r' && this.Peek(1) != '\n') {
        ++position;
        return true;
      }
      if (!this.At("\r\n"))
        return false;
      position += 2;
      return true;
    }

    private static void Flush(List<VbXmlNode> content, StringBuilder run) {
      var value = run.ToString();
      run.Clear();
      foreach (var c in value)
        if (!IsWhitespace(c)) {
          content.Add(new VbXmlText(value));
          return;
        }
    }

    private VbXmlEmbedded Embedded() {
      position += 3;
      var start = position;
      var depth = 0;
      while (position < text.Length) {
        if (this.Peek() == '"') {
          ++position;
          while (position < text.Length && !(this.Peek() == '"' && this.Peek(1) != '"'))
            position += this.Peek() == '"' ? 2 : 1;
          ++position;
          continue;
        }
        if (this.At("<%=")) {
          ++depth;
          position += 3;
          continue;
        }
        if (this.At("%>")) {
          if (depth == 0) {
            var embedded = new VbXmlEmbedded(_embedded++, start, position - start);
            position += 2;
            if (text.AsSpan(start, embedded.Length).IsWhiteSpace())
              throw Malformed();
            return embedded;
          }
          --depth;
        }
        ++position;
      }
      throw Malformed();
    }

    private VbXmlName Name() {
      var local = this.NamePart();
      if (this.Peek() != ':')
        return new(null, local);
      ++position;
      return new(local, this.NamePart());
    }

    private string NamePart() {
      var start = position;
      if (!(char.IsLetter(this.Peek()) || this.Peek() == '_'))
        throw Malformed();
      while (char.IsLetterOrDigit(this.Peek()) || this.Peek() is '_' or '-' or '.')
        ++position;
      return text[start..position];
    }

    private string QuotedValue() {
      var quote = this.Peek();
      if (quote is not ('"' or '\''))
        throw Malformed();
      ++position;
      // Attribute-value normalization: a line end or tab reads as a space; references keep their character.
      var value = new StringBuilder();
      while (this.Peek() != quote) {
        if (position >= text.Length || this.Peek() == '<')
          throw Malformed();
        if (this.Peek() == '&')
          value.Append(this.Reference());
        else if (this.LineEnd())
          value.Append(' ');
        else {
          var c = text[position++];
          value.Append(c == '\t' ? ' ' : c);
        }
      }
      ++position;
      return value.ToString();
    }

    private string Reference() {
      var end = text.IndexOf(';', position);
      if (end < 0 || end - position > 12)
        throw Malformed();
      var name = text[(position + 1)..end];
      position = end + 1;
      switch (name) {
        case "lt": return "<";
        case "gt": return ">";
        case "amp": return "&";
        case "quot": return "\"";
        case "apos": return "'";
      }
      if (name.Length > 1 && name[0] == '#') {
        var hex = name[1] == 'x';
        if (int.TryParse(hex ? name[2..] : name[1..], hex ? NumberStyles.AllowHexSpecifier : NumberStyles.None, CultureInfo.InvariantCulture, out var code)
            && code is > 0 and <= 0x10FFFF)
          return char.ConvertFromUtf32(code);
      }
      throw Malformed();
    }

    private static string Normalize(string value) => value.Replace("\r\n", "\n").Replace('\r', '\n');
  }
}
