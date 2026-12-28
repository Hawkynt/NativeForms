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

  /// <summary>The type of the element and descendant axes.</summary>
  private const string XmlSequence = "IEnumerable<XElement>";

  // An IEnumerable<T>, which has no default property of its own.
  private bool IsSequence(VbExpression expression) => this.InferType(expression)?.StartsWith("IEnumerable<", StringComparison.Ordinal) == true && !this.TakesArguments(expression);

  // Whether an expression names a method with parameters: parentheses after it hold its arguments, not an index.
  private bool TakesArguments(VbExpression expression) => expression switch {
    VbName name when this.FindLocal(name.Identifier) is null => this.MemberOfScope(name.Identifier)?.Member,
    VbMemberAccess access => (access.Target is null ? this.WithType() : this.IsTypeReference(access.Target) ?? this.TypeSymbolOf(access.Target))?.Find(access.Identifier),
    _ => null,
  } is { Kind: VbMemberKind.Method } method && method.Overloads.Any(o => o.Parameters.Count > 0);

  private bool IsXmlSequence(VbExpression expression) => this.InferType(expression) == XmlSequence;

  // The first element of a sequence, or null: what Visual Basic's Value and attribute axis act on for a sequence.
  private string FirstXmlElement(VbExpression sequence) {
    this.Using("System.Linq");
    return this.Expr(sequence).AsPrimary + ".FirstOrDefault()?";
  }

  // The receiver of an axis: the With object, an element (or document), or the first element of a sequence.
  private string XmlAxisReceiver(VbXmlMemberAccess axis, bool element)
    => axis.Target is null ? this.WithTarget() : element && this.IsXmlSequence(axis.Target) ? this.FirstXmlElement(axis.Target) : this.Expr(axis.Target).AsPrimary;

  /// <summary>
  /// The XML axis properties as the Visual Basic compiler emits them (VB spec 11.24): <c>.&lt;a&gt;</c> is
  /// <c>Elements</c>, <c>...&lt;a&gt;</c> <c>Descendants</c> (both also on a sequence, through LINQ to XML's
  /// extensions), <c>.@a</c> the attribute's value, of the first element on a sequence.
  /// </summary>
  private CsExpr XmlMemberAccess(VbXmlMemberAccess axis) {
    this.Using("System.Xml.Linq");
    var name = this.XmlAxisName(axis.Name, axis.Axis == VbXmlAxis.Attribute);
    return axis.Axis switch {
      VbXmlAxis.Child => new(this.XmlAxisReceiver(axis, element: false) + ".Elements(" + name + ")"),
      VbXmlAxis.Descendant => new(this.XmlAxisReceiver(axis, element: false) + ".Descendants(" + name + ")"),
      _ => new("(string)" + this.XmlAxisReceiver(axis, element: true) + ".Attribute(" + name + ")", CsExpr.Unary),
    };
  }

  /// <summary><c>e.@a = value</c>: <c>SetAttributeValue</c>, which removes the attribute for Nothing, as Visual Basic does.</summary>
  private void XmlAttributeAssignment(VbXmlMemberAccess axis, VbExpression value) {
    this.Using("System.Xml.Linq");
    _w.Line(this.XmlAxisReceiver(axis, element: true) + ".SetAttributeValue(" + this.XmlAxisName(axis.Name, attribute: true) + ", " + this.Converted(value, "string").Text + ");");
  }

  /// <summary><c>GetXmlNamespace(p)</c>: the namespace <c>Imports &lt;xmlns:p="…"&gt;</c> declares.</summary>
  private CsExpr GetXmlNamespace(VbGetXmlNamespace getXmlNamespace) {
    this.Using("System.Xml.Linq");
    if (getXmlNamespace.Prefix is "xml" or "xmlns")
      return new(getXmlNamespace.Prefix == "xml" ? "XNamespace.Xml" : "XNamespace.Xmlns");
    if (_xmlImports.TryGetValue(getXmlNamespace.Prefix, out var uri))
      return new("XNamespace.Get(" + CSharpWriter.String(uri) + ")");
    if (getXmlNamespace.Prefix.Length == 0)
      return new("XNamespace.None");
    throw NotConverted("GetXmlNamespace", $"The XML namespace prefix '{getXmlNamespace.Prefix}' is not imported by Imports <xmlns:{getXmlNamespace.Prefix}=\"…\">.");
  }

  // An axis name: element names take the imported default namespace, attribute names only an explicit prefix.
  private string XmlAxisName(VbXmlName name, bool attribute) {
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
    if (!_xmlImports.TryGetValue(prefix, out var uri)) {
      if (prefix.Length == 0)
        return local;
      throw NotConverted("XML axis property", $"The XML namespace prefix '{prefix}' is not imported by Imports <xmlns:{prefix}=\"…\">.");
    }
    return uri.Length == 0 ? local : "XName.Get(" + local + ", " + CSharpWriter.String(uri) + ")";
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
      // A query clause cannot declare a pattern variable.
      if (converter._queries > 0) {
        converter.Using("System.Linq");
        return "new object[] { " + this.Hole(value).Text + " }.OfType<object>().Select(" + variable + " => new XAttribute(" + this.Name(name, attribute: true) + ", " + variable + "))";
      }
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
