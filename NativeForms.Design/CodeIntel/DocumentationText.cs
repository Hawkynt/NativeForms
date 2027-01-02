using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace Hawkynt.NativeForms.Design;

/// <summary>
/// Plain text from a symbol's XML documentation (<c>ISymbol.GetDocumentationCommentXml</c>): the summary, a
/// parameter's description, with <c>&lt;see cref&gt;</c>, <c>&lt;paramref&gt;</c> and <c>&lt;c&gt;</c> written as
/// their names and whitespace collapsed.
/// </summary>
internal static class DocumentationText {
  /// <summary>The <c>&lt;summary&gt;</c>, or <see langword="null"/>.</summary>
  public static string? Summary(string? xml) => Element(Parse(xml), "summary");

  /// <summary>The <c>&lt;param name="..."&gt;</c> description, or <see langword="null"/>.</summary>
  public static string? Parameter(string? xml, string name) => Element(Parse(xml), "param", name);

  /// <summary>The <c>&lt;typeparam name="..."&gt;</c> description, or <see langword="null"/>.</summary>
  public static string? TypeParameter(string? xml, string name) => Element(Parse(xml), "typeparam", name);

  private static XElement? Parse(string? xml) {
    if (string.IsNullOrWhiteSpace(xml))
      return null;

    try {
      return XElement.Parse("<doc>" + xml + "</doc>", LoadOptions.PreserveWhitespace);
    } catch (XmlException) {
      return null;
    }
  }

  private static string? Element(XElement? root, string name, string? parameter = null) {
    var element = root?.Descendants(name).FirstOrDefault(e => parameter is null || (string?)e.Attribute("name") == parameter);
    if (element is null)
      return null;

    var sb = new StringBuilder();
    Append(sb, element);
    var text = string.Join(' ', sb.ToString().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    return text.Length == 0 ? null : text;
  }

  private static void Append(StringBuilder sb, XElement element) {
    foreach (var node in element.Nodes()) {
      switch (node) {
        case XText text:
          sb.Append(text.Value);
          break;
        case XElement { Name.LocalName: "see" or "seealso" } see:
          sb.Append(see.IsEmpty ? Reference(see) : see.Value);
          break;
        case XElement { Name.LocalName: "paramref" or "typeparamref" } reference:
          sb.Append((string?)reference.Attribute("name"));
          break;
        case XElement { Name.LocalName: "para" or "br" } paragraph:
          sb.Append(' ');
          Append(sb, paragraph);
          sb.Append(' ');
          break;
        case XElement child:
          Append(sb, child);
          break;
      }
    }
  }

  // <see cref="T:System.Text.StringBuilder"/> → StringBuilder, <see cref="M:A.B.C(System.Int32)"/> → C,
  // <see langword="null"/> → null.
  private static string Reference(XElement see) {
    if ((string?)see.Attribute("langword") is { } keyword)
      return keyword;

    var cref = (string?)see.Attribute("cref") ?? (string?)see.Attribute("href") ?? "";
    if (cref.Length > 1 && cref[1] == ':')
      cref = cref[2..];

    var paren = cref.IndexOf('(');
    if (paren >= 0)
      cref = cref[..paren];

    if (cref.EndsWith(".#ctor", StringComparison.Ordinal))
      cref = cref[..^6];

    var name = cref[(cref.LastIndexOf('.') + 1)..];
    var tick = name.IndexOf('`');
    return tick >= 0 ? name[..tick] : name;
  }
}
