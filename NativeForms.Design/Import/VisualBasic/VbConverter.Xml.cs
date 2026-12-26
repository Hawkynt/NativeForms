namespace Hawkynt.NativeForms.Design.VisualBasic;

// XML literals become the LINQ to XML constructions the Visual Basic compiler emits for them (VB spec 11.23):
// new XElement(name, attributes…, content…), with XDocument, XComment, XCData and XProcessingInstruction.
internal sealed partial class VbConverter {
  // Imports <xmlns:p="uri"> of the file: prefix ("" for the default namespace) to namespace name.
  private readonly Dictionary<string, string> _xmlImports = new(StringComparer.Ordinal);

  /// <summary>Records <c>Imports &lt;xmlns:p="uri"&gt;</c>; false when the clause is not such a declaration.</summary>
  private bool XmlImport(string clause) {
    var text = clause.Trim();
    if (!text.StartsWith("<xmlns", StringComparison.Ordinal) || !text.EndsWith('>'))
      return false;
    var rest = text[6..^1].Trim();
    var prefix = "";
    if (rest.StartsWith(':')) {
      var equals = rest.IndexOf('=');
      if (equals < 0)
        return false;
      prefix = rest[1..equals].Trim();
      rest = rest[equals..];
    }
    rest = rest.TrimStart();
    if (!rest.StartsWith('='))
      return false;
    rest = rest[1..].Trim();
    if (rest.Length < 2 || rest[0] is not ('"' or '\'') || rest[^1] != rest[0])
      return false;
    _xmlImports[prefix] = rest[1..^1];
    return true;
  }

  private CsExpr XmlLiteral(VbXmlLiteral literal) {
    this.Using("System.Xml.Linq");
    var builder = new XmlBuilder(this, literal);
    return new(builder.Node(literal.Root, root: true));
  }

  private sealed class XmlBuilder(VbConverter converter, VbXmlLiteral literal) {
    // The namespace declarations in scope, innermost last: the literal's own xmlns attributes.
    private readonly List<Dictionary<string, string>> _scopes = [];
    // Imported prefixes the literal uses, in first-use order; Visual Basic declares them on the root element.
    private readonly List<string> _imported = [];

    internal string Node(VbXmlNode node, bool root = false) => node switch {
      VbXmlElement element => this.Element(element, root),
      VbXmlDocument document => this.Document(document),
      VbXmlText text => CSharpWriter.String(text.Value),
      VbXmlCData data => "new XCData(" + CSharpWriter.String(data.Value) + ")",
      VbXmlComment comment => "new XComment(" + CSharpWriter.String(comment.Value) + ")",
      VbXmlProcessingInstruction instruction => "new XProcessingInstruction(" + CSharpWriter.String(instruction.Target) + ", " + CSharpWriter.String(instruction.Data) + ")",
      VbXmlEmbedded embedded => this.Hole(embedded).Text,
      _ => throw NotConverted("XML literal", "This part of an XML literal has no LINQ to XML counterpart."),
    };

    private CsExpr Hole(VbXmlEmbedded embedded) => converter.Expr(literal.Embedded[embedded.Index]);

    private string Document(VbXmlDocument document) {
      var args = new List<string> {
        "new XDeclaration(" + CSharpWriter.String(document.Version) + ", " + Optional(document.Encoding) + ", " + Optional(document.Standalone) + ")",
      };
      foreach (var node in document.Content)
        args.Add(this.Node(node, root: node is VbXmlElement));
      return "new XDocument(" + string.Join(", ", args) + ")";

      static string Optional(string? value) => value is null ? "null" : CSharpWriter.String(value);
    }

    private string Element(VbXmlElement element, bool root) {
      var declared = new Dictionary<string, string>(StringComparer.Ordinal);
      foreach (var node in element.Attributes)
        if (node is VbXmlAttribute { Value: { } uri } attribute)
          if (attribute.Name is { Prefix: null, Local: "xmlns" })
            declared[""] = uri;
          else if (attribute.Name.Prefix == "xmlns")
            declared[attribute.Name.Local] = uri;
      _scopes.Add(declared);
      try {
        var args = new List<string> { element.Name is { } name ? this.Name(name, attribute: false) : this.Hole(element.NameExpression!).Text };
        foreach (var node in element.Attributes)
          args.Add(node switch {
            VbXmlAttribute { Expression: { } value } attribute => this.ComputedAttribute(attribute.Name, value),
            VbXmlAttribute attribute => "new XAttribute(" + this.Name(attribute.Name, attribute: true) + ", " + CSharpWriter.String(attribute.Value!) + ")",
            _ => this.Node(node),
          });
        var attributes = args.Count;
        foreach (var node in element.Content)
          args.Add(this.Node(node));
        // An end tag with no content leaves the element non-empty: <a></a>, not <a />.
        if (element.HasEndTag && element.Content.Count == 0)
          args.Add("\"\"");
        if (root)
          args.InsertRange(attributes, _imported.Select(prefix => prefix.Length == 0
            ? "new XAttribute(\"xmlns\", " + CSharpWriter.String(converter._xmlImports[prefix]) + ")"
            : "new XAttribute(XNamespace.Xmlns + " + CSharpWriter.String(prefix) + ", " + CSharpWriter.String(converter._xmlImports[prefix]) + ")"));
        return "new XElement(" + string.Join(", ", args) + ")";
      } finally {
        _scopes.RemoveAt(_scopes.Count - 1);
      }
    }

    // name=<%= value %>: Visual Basic leaves the attribute out when the value is Nothing.
    private string ComputedAttribute(VbXmlName name, VbXmlEmbedded value) {
      var variable = converter.Fresh("attributeValue");
      return this.Hole(value).At(CsExpr.Shift) + " is { } " + variable + " ? new XAttribute(" + this.Name(name, attribute: true) + ", " + variable + ") : null";
    }

    private string Name(VbXmlName name, bool attribute) {
      var local = CSharpWriter.String(name.Local);
      switch (name.Prefix) {
        case null when attribute:
          return local;
        case "xmlns":
          return "XNamespace.Xmlns + " + local;
        case "xml":
          return "XNamespace.Xml + " + local;
      }
      var prefix = name.Prefix ?? "";
      var uri = this.Resolve(prefix);
      if (uri is null) {
        if (prefix.Length == 0)
          return local;
        throw NotConverted("XML literal", $"The XML namespace prefix '{prefix}' is declared neither in the literal nor by Imports <xmlns:{prefix}=\"…\">.");
      }
      return uri.Length == 0 ? local : "XName.Get(" + local + ", " + CSharpWriter.String(uri) + ")";
    }

    private string? Resolve(string prefix) {
      for (var i = _scopes.Count - 1; i >= 0; --i)
        if (_scopes[i].TryGetValue(prefix, out var uri))
          return uri;
      if (!converter._xmlImports.TryGetValue(prefix, out var imported))
        return null;
      if (!_imported.Contains(prefix))
        _imported.Add(prefix);
      return imported;
    }
  }
}
