using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace Hawkynt.NativeForms.Design;

/// <summary>
/// A <c>.resx</c> resource file, read and written without losing anything: entries of every kind, file
/// links, metadata, assembly aliases, the schema header, comments, order, whitespace, line endings and the
/// byte-order mark. An unedited document writes back byte for byte; an edit rewrites only the rows it
/// touches.
/// </summary>
/// <remarks>
/// <para>The document keeps the file as text and knows where each row is. Values are read as text: a
/// serialized object is never deserialized and no type is ever loaded, so a WinForms file with
/// <c>System.Drawing</c> values or <c>BinaryFormatter</c> data reads and writes like any other (see
/// <see cref="ResxEntry.Kind"/>).</para>
/// <para>The format follows <c>ResXResourceReader</c>/<c>ResXResourceWriter</c> of dotnet/winforms (MIT):
/// the same row shapes, the same alias resolution and the same layout for new rows, without its
/// <c>BinaryFormatter</c> and <c>TypeConverter</c> paths.</para>
/// </remarks>
/// <example>
/// <code>
/// var strings = ResxDocument.Load("Strings.de.resx");
/// strings.SetValue("Greeting", "Hallo");
/// strings.Save("Strings.de.resx");   // only the Greeting row changed
/// </code>
/// </example>
public sealed class ResxDocument {
  private enum NodeKind { Text, Data, Metadata, Assembly, Header, Other }

  private sealed class Node(NodeKind kind, string text) {
    public NodeKind Kind = kind;
    public string Text = text;
    public ResxEntry? Entry;
    public string? Key;
    public string? Value;
  }

  private readonly List<Node> _nodes = [];
  private readonly byte[]? _original;
  private readonly Encoding _encoding;
  private readonly List<string> _duplicates = [];
  private string _newLine = "\n";
  private string _indent = "  ";
  private Node _close = null!;

  private ResxDocument(string text, byte[]? original, Encoding encoding) {
    _original = original;
    _encoding = encoding;
    this.Read(text);
  }

  /// <summary>Reads a file.</summary>
  /// <exception cref="FormatException">The file is not a resource file.</exception>
  public static ResxDocument Load(string path) => Parse(System.IO.File.ReadAllBytes(path));

  /// <summary>Reads a file's bytes; the encoding comes from the byte-order mark (UTF-8 without one).</summary>
  /// <exception cref="FormatException">The bytes are not a resource file.</exception>
  public static ResxDocument Parse(byte[] bytes) {
    ArgumentNullException.ThrowIfNull(bytes);
    Encoding encoding = bytes is [0xFF, 0xFE, ..] ? new UnicodeEncoding(false, false)
      : bytes is [0xFE, 0xFF, ..] ? new UnicodeEncoding(true, false)
      : new UTF8Encoding(false);

    // GetString keeps a byte-order mark as U+FEFF, and GetBytes writes it back.
    return new(encoding.GetString(bytes), (byte[])bytes.Clone(), encoding);
  }

  /// <summary>Reads a file's text; it is written back as UTF-8, with a byte-order mark only if the text starts with U+FEFF.</summary>
  /// <exception cref="FormatException">The text is not a resource file.</exception>
  public static ResxDocument Parse(string text) {
    ArgumentNullException.ThrowIfNull(text);
    return new(text, null, new UTF8Encoding(false));
  }

  /// <summary>
  /// Creates the file Visual Studio and <c>ResXResourceWriter</c> start from: the schema, the four
  /// headers and no rows, as UTF-8 with a byte-order mark and the given line ending.
  /// </summary>
  public static ResxDocument CreateEmpty(string newLine = "\r\n") {
    ArgumentNullException.ThrowIfNull(newLine);
    return Parse("\uFEFF" + ResxTemplate.Empty.ReplaceLineEndings(newLine));
  }

  /// <summary>The data rows, in file order.</summary>
  public IReadOnlyList<ResxEntry> Entries => this.Collect(NodeKind.Data);

  /// <summary>The metadata rows (designer state such as <c>$this.Localizable</c>), in file order.</summary>
  public IReadOnlyList<ResxEntry> Metadata => this.Collect(NodeKind.Metadata);

  /// <summary>The assembly aliases (<c>&lt;assembly alias="…" name="…"/&gt;</c>), alias to full name.</summary>
  public IReadOnlyDictionary<string, string> Aliases {
    get {
      var map = new Dictionary<string, string>(StringComparer.Ordinal);
      foreach (var node in _nodes)
        if (node.Kind == NodeKind.Assembly && node.Value is not null)
          map[node.Key ?? node.Value] = node.Value;

      return map;
    }
  }

  /// <summary>The <c>&lt;resheader&gt;</c> rows: <c>resmimetype</c>, <c>version</c>, <c>reader</c>, <c>writer</c>.</summary>
  public IReadOnlyDictionary<string, string> Headers {
    get {
      var map = new Dictionary<string, string>(StringComparer.Ordinal);
      foreach (var node in _nodes)
        if (node.Kind == NodeKind.Header && node.Key is not null)
          map[node.Key] = node.Value ?? "";

      return map;
    }
  }

  /// <summary>Keys that occur in more than one data row; the first row is the one this document edits.</summary>
  public IReadOnlyList<string> DuplicateKeys => _duplicates;

  /// <summary>Whether an edit changed the document since it was read.</summary>
  public bool IsModified { get; private set; }

  /// <summary>The line ending the file uses, and new rows get.</summary>
  public string NewLine => _newLine;

  /// <summary>Finds a data row.</summary>
  public ResxEntry? Find(string name) => this.FindNode(NodeKind.Data, name)?.Entry;

  /// <summary>Finds a metadata row.</summary>
  public ResxEntry? FindMetadata(string name) => this.FindNode(NodeKind.Metadata, name)?.Entry;

  /// <summary>Whether a data row with that key exists.</summary>
  public bool Contains(string name) => this.FindNode(NodeKind.Data, name) is not null;

  /// <summary>
  /// Adds a data row, or replaces the one with the same key. A replaced row stays where it is; a new one
  /// goes after the last data row.
  /// </summary>
  /// <exception cref="InvalidOperationException">The existing row cannot be edited (<see cref="ResxEntry.ReadOnlyReason"/>).</exception>
  public void Set(ResxEntry entry) => this.Put(NodeKind.Data, entry);

  /// <summary>Adds a metadata row, or replaces the one with the same key.</summary>
  public void SetMetadata(ResxEntry entry) => this.Put(NodeKind.Metadata, entry with { IsMetadata = true });

  /// <summary>
  /// Sets a row's value, keeping its type, comment and attributes; a missing key becomes a new string row.
  /// </summary>
  /// <exception cref="InvalidOperationException">The row cannot be edited.</exception>
  public void SetValue(string name, string value) {
    ArgumentNullException.ThrowIfNull(value);
    var existing = this.Find(name);
    this.Set(existing is null ? ResxEntry.String(name, value) : existing with { Value = value });
  }

  /// <summary>Sets a row's comment (<see langword="null"/> or empty removes it).</summary>
  /// <exception cref="KeyNotFoundException">There is no row with that key.</exception>
  public void SetComment(string name, string? comment) {
    var existing = this.Find(name) ?? throw new KeyNotFoundException($"There is no resource '{name}'.");
    this.Put(NodeKind.Data, existing with { Comment = string.IsNullOrEmpty(comment) ? null : comment }, allowReadOnly: true);
  }

  /// <summary>Removes a data row and the line it stood on.</summary>
  /// <returns>Whether the row existed.</returns>
  public bool Remove(string name) => this.RemoveNode(NodeKind.Data, name);

  /// <summary>Removes a metadata row and the line it stood on.</summary>
  public bool RemoveMetadata(string name) => this.RemoveNode(NodeKind.Metadata, name);

  /// <summary>Renames a data row in place.</summary>
  /// <exception cref="KeyNotFoundException">There is no row with the old key.</exception>
  /// <exception cref="InvalidOperationException">A row with the new key already exists.</exception>
  public void Rename(string oldName, string newName) {
    ArgumentException.ThrowIfNullOrEmpty(newName);
    if (oldName == newName)
      return;

    var node = this.FindNode(NodeKind.Data, oldName) ?? throw new KeyNotFoundException($"There is no resource '{oldName}'.");
    if (this.FindNode(NodeKind.Data, newName) is not null)
      throw new InvalidOperationException($"A resource '{newName}' already exists.");

    this.Replace(node, node.Entry! with { Name = newName });
  }

  /// <summary>
  /// Resolves an alias in a type name (<c>System.Drawing.Size, System.Drawing</c> becomes the full assembly
  /// name of the <c>System.Drawing</c> alias); a name without a known alias is returned unchanged.
  /// </summary>
  public string ResolveTypeName(string typeName) {
    ArgumentNullException.ThrowIfNull(typeName);
    var comma = ResxEntry.TopLevelComma(typeName);
    if (comma < 0)
      return typeName;

    var assembly = typeName[(comma + 1)..].Trim();
    return this.Aliases.TryGetValue(assembly, out var full) ? typeName[..comma] + ", " + full : typeName;
  }

  /// <summary>The file's text (with U+FEFF first when it has a byte-order mark).</summary>
  public string ToText() {
    var builder = new StringBuilder();
    foreach (var node in _nodes)
      builder.Append(node.Text);

    return builder.ToString();
  }

  /// <summary>The file's bytes: the bytes it was read from while unedited, otherwise the text in the file's encoding.</summary>
  public byte[] ToBytes()
    => !this.IsModified && _original is not null ? (byte[])_original.Clone() : _encoding.GetBytes(this.ToText());

  /// <summary>Writes the file.</summary>
  public void Save(string path) => System.IO.File.WriteAllBytes(path, this.ToBytes());

  private List<ResxEntry> Collect(NodeKind kind) {
    var list = new List<ResxEntry>();
    foreach (var node in _nodes)
      if (node.Kind == kind)
        list.Add(node.Entry!);

    return list;
  }

  private Node? FindNode(NodeKind kind, string name) {
    ArgumentNullException.ThrowIfNull(name);
    foreach (var node in _nodes)
      if (node.Kind == kind && node.Entry!.Name == name)
        return node;

    return null;
  }

  private void Put(NodeKind kind, ResxEntry entry, bool allowReadOnly = false) {
    ArgumentNullException.ThrowIfNull(entry);
    ArgumentException.ThrowIfNullOrEmpty(entry.Name);
    var existing = this.FindNode(kind, entry.Name);
    if (existing is not null) {
      if (!allowReadOnly && !existing.Entry!.IsEditable)
        throw new InvalidOperationException($"'{entry.Name}' cannot be edited. {existing.Entry.ReadOnlyReason}");

      if (existing.Entry == entry)
        return;

      this.Replace(existing, entry);
      return;
    }

    var node = new Node(kind, this.Format(kind, entry)) { Entry = entry };
    var after = -1;
    for (var i = 0; i < _nodes.Count; ++i)
      if (_nodes[i].Kind == kind)
        after = i;

    if (after < 0)
      for (var i = 0; i < _nodes.Count; ++i)
        if (_nodes[i].Kind != NodeKind.Text)
          after = i;

    if (after >= 0)
      _nodes.InsertRange(after + 1, [new Node(NodeKind.Text, _newLine + _indent), node]);
    else {
      // An empty <root></root>: the new row goes on its own line before the end tag.
      var at = _nodes.IndexOf(_close);
      _nodes.InsertRange(at, [new Node(NodeKind.Text, _newLine + _indent), node, new Node(NodeKind.Text, _newLine)]);
    }

    this.IsModified = true;
  }

  private void Replace(Node node, ResxEntry entry) {
    node.Entry = entry;
    node.Text = this.Format(node.Kind, entry);
    this.IsModified = true;
  }

  private bool RemoveNode(NodeKind kind, string name) {
    var node = this.FindNode(kind, name);
    if (node is null)
      return false;

    var index = _nodes.IndexOf(node);
    if (index > 0 && _nodes[index - 1].Kind == NodeKind.Text) {
      // Take the row's own line with it: the line break and indentation in front of it.
      var before = _nodes[index - 1];
      var lineStart = before.Text.LastIndexOf('\n');
      if (lineStart >= 0 && string.IsNullOrWhiteSpace(before.Text[(lineStart + 1)..])) {
        if (lineStart > 0 && before.Text[lineStart - 1] == '\r')
          --lineStart;

        before.Text = before.Text[..lineStart];
      }
    }

    _nodes.RemoveAt(index);
    this.IsModified = true;
    return true;
  }

  /// <summary>Lays a row out as <c>ResXResourceWriter</c> does, indented to match the file.</summary>
  private string Format(NodeKind kind, ResxEntry entry) {
    var tag = kind == NodeKind.Metadata ? "metadata" : "data";
    var inner = _indent + _indent;
    var builder = new StringBuilder();
    builder.Append('<').Append(tag).Append(" name=\"").Append(EscapeAttribute(entry.Name)).Append('"');
    if (entry.TypeName is not null)
      builder.Append(" type=\"").Append(EscapeAttribute(entry.TypeName)).Append('"');

    if (entry.MimeType is not null)
      builder.Append(" mimetype=\"").Append(EscapeAttribute(entry.MimeType)).Append('"');

    if (entry.PreserveSpace)
      builder.Append(" xml:space=\"preserve\"");

    builder.Append('>');
    if (entry.Value is not null) {
      builder.Append(_newLine).Append(inner).Append("<value>");
      if (entry.Kind == ResxValueKind.ByteArray || entry.Kind == ResxValueKind.Serialized)
        AppendBase64(builder, entry.Value, _newLine, inner + _indent, inner);
      else
        builder.Append(EscapeText(entry.Value));

      builder.Append("</value>");
    }

    if (entry.Comment is not null)
      builder.Append(_newLine).Append(inner).Append("<comment>").Append(EscapeText(entry.Comment)).Append("</comment>");

    return builder.Append(_newLine).Append(_indent).Append("</").Append(tag).Append('>').ToString();
  }

  /// <summary>Wraps a long base64 value at 80 characters, one line each, as the WinForms writer does.</summary>
  private static void AppendBase64(StringBuilder builder, string value, string newLine, string lineIndent, string closeIndent) {
    var raw = new StringBuilder(value.Length);
    foreach (var c in value)
      if (!char.IsWhiteSpace(c))
        raw.Append(c);

    if (raw.Length <= 80) {
      builder.Append(raw);
      return;
    }

    for (var i = 0; i < raw.Length; i += 80)
      builder.Append(newLine).Append(lineIndent).Append(raw.ToString(i, Math.Min(80, raw.Length - i)));

    builder.Append(newLine).Append(closeIndent);
  }

  private static string EscapeText(string text) {
    if (text.AsSpan().IndexOfAny("&<>") < 0)
      return text;

    return text.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");
  }

  private static string EscapeAttribute(string text)
    => EscapeText(text).Replace("\"", "&quot;").Replace("\r", "&#xD;").Replace("\n", "&#xA;").Replace("\t", "&#x9;");

  private void Read(string text) {
    var (_, contentEnd, elements) = ResxScanner.Scan(text);
    _newLine = text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
    var cursor = 0;
    var seen = new HashSet<string>(StringComparer.Ordinal);
    foreach (var span in elements) {
      // Everything before the first row (prolog, <root>, the template comment) is one text node.
      var gap = text[cursor..span.Start];
      if (cursor == 0) {
        var lineStart = text.LastIndexOf('\n', span.Start - 1);
        var lead = lineStart < 0 ? "" : text[(lineStart + 1)..span.Start];
        if (lead.Length > 0 && string.IsNullOrWhiteSpace(lead))
          _indent = lead;
      }

      _nodes.Add(new(NodeKind.Text, gap));
      var node = ReadElement(span.Name, text[span.Start..span.End]);
      if (node.Kind == NodeKind.Data && !seen.Add(node.Entry!.Name)) {
        _duplicates.Add(node.Entry.Name);
        // A later duplicate is kept as text, so it is written back but never edited.
        node.Kind = NodeKind.Other;
        node.Entry = null;
      }

      _nodes.Add(node);
      cursor = span.End;
    }

    _nodes.Add(new(NodeKind.Text, text[cursor..contentEnd]));
    _close = new(NodeKind.Text, text[contentEnd..]);
    _nodes.Add(_close);
  }

  private static Node ReadElement(string name, string text) {
    var kind = name switch {
      "data" => NodeKind.Data,
      "metadata" => NodeKind.Metadata,
      "assembly" => NodeKind.Assembly,
      "resheader" => NodeKind.Header,
      _ => NodeKind.Other,
    };
    var node = new Node(kind, text);
    if (kind == NodeKind.Other)
      return node;

    XElement element;
    try {
      // XmlTextReader without normalization reads values as ResXResourceReader does: a CR LF inside a
      // value stays CR LF.
      using var reader = new XmlTextReader(new StringReader(text)) { Normalization = false, DtdProcessing = DtdProcessing.Prohibit, WhitespaceHandling = WhitespaceHandling.All };
      element = XElement.Load(reader, LoadOptions.PreserveWhitespace);
    } catch (XmlException) {
      node.Kind = NodeKind.Other;
      return node;
    }

    switch (kind) {
      case NodeKind.Assembly:
        node.Key = (string?)element.Attribute("alias");
        node.Value = (string?)element.Attribute("name");
        return node;
      case NodeKind.Header:
        node.Key = (string?)element.Attribute("name");
        node.Value = element.Element("value")?.Value ?? TextOf(element);
        return node;
    }

    var key = (string?)element.Attribute("name");
    if (key is null) {
      node.Kind = NodeKind.Other;
      return node;
    }

    var valueElement = element.Element("value");
    var value = valueElement is not null ? valueElement.Value : TextOf(element);
    var space = (string?)element.Attribute(XNamespace.Xml + "space");
    node.Entry = new ResxEntry(
      key,
      value,
      element.Element("comment")?.Value,
      (string?)element.Attribute("type"),
      (string?)element.Attribute("mimetype"),
      space == "preserve",
      kind == NodeKind.Metadata);
    return node;
  }

  /// <summary>The direct text of a row in the old form <c>&lt;data name="x"&gt;text&lt;/data&gt;</c>, or <see langword="null"/>.</summary>
  private static string? TextOf(XElement element) {
    var builder = new StringBuilder();
    foreach (var child in element.Nodes())
      if (child is XText t)
        builder.Append(t.Value);

    var text = builder.ToString();
    return string.IsNullOrWhiteSpace(text) ? null : text.Trim();
  }
}
