using System.Text;
using System.Xml;

namespace Hawkynt.NativeForms.Design;

/// <summary>The formats <see cref="ResourceExchange"/> reads and writes.</summary>
public enum ResourceExchangeFormat {
  /// <summary>CSV (RFC 4180, UTF-8 with BOM): Key, Comment, Neutral and one column per culture.</summary>
  Csv,

  /// <summary>XLIFF 1.2 (OASIS), one file per target culture.</summary>
  Xliff12,

  /// <summary>XLIFF 2.0 (OASIS), one file per target culture.</summary>
  Xliff20,
}

/// <summary>One value read from an import file.</summary>
/// <param name="Key">The resource key.</param>
/// <param name="Culture">The culture, empty for the neutral value.</param>
/// <param name="Value">The value.</param>
public sealed record ResourceImportValue(string Key, string Culture, string Value);

/// <summary>What an import file holds: its values, and the source text of keys the file names.</summary>
/// <param name="Format">The format read.</param>
/// <param name="Values">The values, in file order.</param>
/// <param name="Warnings">What was skipped and why (an unknown column, a unit without a key).</param>
public sealed record ResourceImport(ResourceExchangeFormat Format, IReadOnlyList<ResourceImportValue> Values, IReadOnlyList<string> Warnings);

/// <summary>How an import changes a value.</summary>
public enum ResourceImportChangeKind {
  /// <summary>The culture gets a value it did not have.</summary>
  Added,

  /// <summary>The culture's value changes.</summary>
  Changed,

  /// <summary>The key is not in the table; it is added only when asked for.</summary>
  UnknownKey,
}

/// <summary>One line of an import's diff preview.</summary>
/// <param name="Key">The resource key.</param>
/// <param name="Culture">The culture, empty for the neutral value.</param>
/// <param name="Kind">What happens.</param>
/// <param name="OldValue">The value now, or <see langword="null"/>.</param>
/// <param name="NewValue">The imported value.</param>
public sealed record ResourceImportChange(string Key, string Culture, ResourceImportChangeKind Kind, string? OldValue, string NewValue);

/// <summary>
/// The diff preview of an import: what it adds, changes and does not know. Nothing changes until
/// <see cref="ResourceExchange.Apply"/>, which applies it as one undo step.
/// </summary>
/// <param name="Changes">Added and changed values, then unknown keys' values, in file order.</param>
/// <param name="NewCultures">Cultures the import adds as columns.</param>
/// <param name="Warnings">What the reader skipped.</param>
public sealed record ResourceImportPlan(IReadOnlyList<ResourceImportChange> Changes, IReadOnlyList<string> NewCultures, IReadOnlyList<string> Warnings) {
  /// <summary>The keys the table does not have, each once.</summary>
  public IReadOnlyList<string> UnknownKeys => [.. this.Changes.Where(c => c.Kind == ResourceImportChangeKind.UnknownKey).Select(c => c.Key).Distinct(StringComparer.Ordinal)];

  /// <summary>Whether applying it (without unknown keys) changes nothing.</summary>
  public bool IsEmpty => !this.Changes.Any(c => c.Kind != ResourceImportChangeKind.UnknownKey);
}

/// <summary>
/// Exports a <see cref="ResourceTable"/> for translators and imports their work back (#233): CSV after
/// RFC 4180 for spreadsheets, and XLIFF 1.2 and 2.0 after the OASIS specifications for CAT tools. Only
/// text rows travel (strings and primitives); images and other kinds stay in the files. An import is
/// read into a <see cref="ResourceImportPlan"/> first, the diff preview, and applied as one undo step.
/// </summary>
/// <remarks>
/// An empty cell or an empty target means "not translated" and never clears a value. Comments are
/// exported (a column, XLIFF notes) but not imported, so a translator's notes do not overwrite the
/// developer's. Implemented from the specifications (sourcing rung 3).
/// </remarks>
public static class ResourceExchange {
  private const string Xliff12Namespace = "urn:oasis:names:tc:xliff:document:1.2";
  private const string Xliff20Namespace = "urn:oasis:names:tc:xliff:document:2.0";

  /// <summary>The CSV header of the key column.</summary>
  public const string KeyHeader = "Key";

  /// <summary>The CSV header of the comment column.</summary>
  public const string CommentHeader = "Comment";

  /// <summary>The CSV header of the neutral column.</summary>
  public const string NeutralHeader = "Neutral";

  private static bool Travels(ResxEntry? entry) => entry is { Kind: ResxValueKind.String or ResxValueKind.Primitive, IsEditable: true };

  private static IEnumerable<string> TextKeys(ResourceTable table) => table.Keys.Where(k => Travels(table.GetEntry(k)) || (table.GetEntry(k) is null && table.Cultures.Any(c => Travels(table.GetEntry(k, c)))));

  #region CSV

  /// <summary>The table as CSV text: a header row, then a row per text key; <c>\r\n</c> between records.</summary>
  /// <param name="table">The resources.</param>
  /// <param name="cultures">The culture columns; all of them by default.</param>
  public static string ExportCsv(ResourceTable table, IEnumerable<string>? cultures = null) {
    ArgumentNullException.ThrowIfNull(table);
    var columns = (cultures ?? table.Cultures).ToList();
    var csv = new StringBuilder();
    WriteRecord(csv, [KeyHeader, CommentHeader, NeutralHeader, .. columns]);
    foreach (var key in TextKeys(table))
      WriteRecord(csv, [key, table.GetComment(key) ?? "", table.GetValue(key) ?? "", .. columns.Select(c => table.GetValue(key, c) ?? "")]);

    return csv.ToString();
  }

  /// <summary>The CSV as the bytes of a file: UTF-8 with a BOM, so spreadsheets read it as UTF-8.</summary>
  public static byte[] ExportCsvBytes(ResourceTable table, IEnumerable<string>? cultures = null)
    => [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(ExportCsv(table, cultures))];

  private static void WriteRecord(StringBuilder csv, IReadOnlyList<string> fields) {
    for (var i = 0; i < fields.Count; ++i) {
      if (i > 0)
        csv.Append(',');

      var field = fields[i];
      if (field.AsSpan().IndexOfAny(",\"\r\n") >= 0 || field.StartsWith(' ') || field.EndsWith(' '))
        csv.Append('"').Append(field.Replace("\"", "\"\"")).Append('"');
      else
        csv.Append(field);
    }

    csv.Append("\r\n");
  }

  /// <summary>Splits CSV text into records (RFC 4180: quoted fields with doubled quotes and line breaks; CRLF or LF).</summary>
  /// <exception cref="FormatException">A quoted field is not closed, or text follows a closing quote.</exception>
  public static List<List<string>> ParseCsv(string text) {
    ArgumentNullException.ThrowIfNull(text);
    var records = new List<List<string>>();
    var record = new List<string>();
    var field = new StringBuilder();
    var i = text.Length > 0 && text[0] == '\uFEFF' ? 1 : 0;
    var any = false;
    while (i < text.Length) {
      var c = text[i];
      if (c == '"' && field.Length == 0) {
        var start = i++;
        while (true) {
          if (i >= text.Length)
            throw new FormatException($"The quoted field at character {start} is not closed.");

          if (text[i] == '"') {
            if (i + 1 < text.Length && text[i + 1] == '"') {
              field.Append('"');
              i += 2;
              continue;
            }

            ++i;
            break;
          }

          field.Append(text[i++]);
        }

        if (i < text.Length && text[i] is not (',' or '\r' or '\n'))
          throw new FormatException($"Text follows the closing quote at character {i}.");

        any = true;
        continue;
      }

      switch (c) {
        case ',':
          record.Add(field.ToString());
          field.Clear();
          any = true;
          ++i;
          break;
        case '\r' or '\n':
          record.Add(field.ToString());
          field.Clear();
          records.Add(record);
          record = [];
          any = false;
          i += c == '\r' && i + 1 < text.Length && text[i + 1] == '\n' ? 2 : 1;
          break;
        default:
          field.Append(c);
          any = true;
          ++i;
          break;
      }
    }

    if (any || field.Length > 0) {
      record.Add(field.ToString());
      records.Add(record);
    }

    return records;
  }

  /// <summary>Reads a CSV export back: the columns are found by their headers.</summary>
  /// <exception cref="FormatException">The text is not CSV or has no <c>Key</c> column.</exception>
  public static ResourceImport ReadCsv(string text) {
    var records = ParseCsv(text);
    if (records.Count == 0)
      return new(ResourceExchangeFormat.Csv, [], []);

    var header = records[0];
    var keyColumn = header.FindIndex(h => string.Equals(h.Trim(), KeyHeader, StringComparison.OrdinalIgnoreCase));
    if (keyColumn < 0)
      throw new FormatException($"The first row has no '{KeyHeader}' column.");

    List<string> warnings = [];
    var cultures = new string?[header.Count];
    for (var i = 0; i < header.Count; ++i) {
      var name = header[i].Trim();
      if (i == keyColumn || string.Equals(name, CommentHeader, StringComparison.OrdinalIgnoreCase))
        continue;

      if (string.Equals(name, NeutralHeader, StringComparison.OrdinalIgnoreCase))
        cultures[i] = "";
      else if (ResxCultureSet.IsCultureName(name))
        cultures[i] = name;
      else
        warnings.Add($"Column '{name}' is not a culture; it was skipped.");
    }

    List<ResourceImportValue> values = [];
    for (var r = 1; r < records.Count; ++r) {
      var record = records[r];
      if (record.Count == 1 && record[0].Length == 0)
        continue;

      var key = keyColumn < record.Count ? record[keyColumn].Trim() : "";
      if (key.Length == 0) {
        warnings.Add($"Row {r + 1} has no key; it was skipped.");
        continue;
      }

      for (var i = 0; i < record.Count && i < cultures.Length; ++i)
        if (cultures[i] is { } culture && record[i].Length > 0)
          values.Add(new(key, culture, record[i]));
    }

    return new(ResourceExchangeFormat.Csv, values, warnings);
  }

  #endregion

  #region XLIFF

  /// <summary>
  /// The table's text keys for one target culture as XLIFF 1.2: a <c>trans-unit</c> per key with the
  /// neutral value as source, the culture's value as target (<c>state</c> <c>translated</c>,
  /// <c>needs-review-translation</c> for an unreviewed suggestion, or <c>needs-translation</c> for a missing
  /// or untranslated value) and the comment as a note.
  /// </summary>
  /// <param name="table">The resources.</param>
  /// <param name="culture">The target culture.</param>
  /// <param name="sourceLanguage">The neutral file's language.</param>
  public static string ExportXliff12(ResourceTable table, string culture, string sourceLanguage = "en") {
    ArgumentNullException.ThrowIfNull(table);
    ArgumentException.ThrowIfNullOrEmpty(culture);
    return WriteXml(xml => {
      xml.WriteStartElement("xliff", Xliff12Namespace);
      xml.WriteAttributeString("version", "1.2");
      xml.WriteStartElement("file", Xliff12Namespace);
      xml.WriteAttributeString("original", table.Set.BaseName + ".resx");
      xml.WriteAttributeString("source-language", sourceLanguage);
      xml.WriteAttributeString("target-language", culture);
      xml.WriteAttributeString("datatype", "resx");
      xml.WriteStartElement("body", Xliff12Namespace);
      var n = 0;
      foreach (var key in TextKeys(table)) {
        var source = table.GetValue(key) ?? "";
        var target = table.GetValue(key, culture);
        var state = table.GetState(key, culture);
        xml.WriteStartElement("trans-unit", Xliff12Namespace);
        xml.WriteAttributeString("id", "u" + ++n);
        xml.WriteAttributeString("resname", key);
        xml.WriteAttributeString("xml", "space", null, "preserve");
        xml.WriteElementString("source", Xliff12Namespace, source);
        xml.WriteStartElement("target", Xliff12Namespace);
        xml.WriteAttributeString("state", state is not ResourceCellState.Translated ? "needs-translation" : TranslationSuggestions.NeedsReview(table, key, culture) ? "needs-review-translation" : "translated");
        xml.WriteString(target ?? "");
        xml.WriteEndElement();
        if (table.GetComment(key) is { Length: > 0 } comment)
          xml.WriteElementString("note", Xliff12Namespace, comment);

        xml.WriteEndElement();
      }

      xml.WriteEndElement();
      xml.WriteEndElement();
      xml.WriteEndElement();
    });
  }

  /// <summary>
  /// The table's text keys for one target culture as XLIFF 2.0: a <c>unit</c> per key (<c>name</c> is the
  /// key) with one segment, <c>state</c> <c>translated</c> or <c>initial</c>, a target only where the
  /// culture has a value, and the comment as a note.
  /// </summary>
  /// <param name="table">The resources.</param>
  /// <param name="culture">The target culture.</param>
  /// <param name="sourceLanguage">The neutral file's language.</param>
  public static string ExportXliff20(ResourceTable table, string culture, string sourceLanguage = "en") {
    ArgumentNullException.ThrowIfNull(table);
    ArgumentException.ThrowIfNullOrEmpty(culture);
    return WriteXml(xml => {
      xml.WriteStartElement("xliff", Xliff20Namespace);
      xml.WriteAttributeString("version", "2.0");
      xml.WriteAttributeString("srcLang", sourceLanguage);
      xml.WriteAttributeString("trgLang", culture);
      xml.WriteStartElement("file", Xliff20Namespace);
      xml.WriteAttributeString("id", "f1");
      xml.WriteAttributeString("original", table.Set.BaseName + ".resx");
      var n = 0;
      foreach (var key in TextKeys(table)) {
        var target = table.GetValue(key, culture);
        xml.WriteStartElement("unit", Xliff20Namespace);
        xml.WriteAttributeString("id", "u" + ++n);
        xml.WriteAttributeString("name", key);
        if (table.GetComment(key) is { Length: > 0 } comment) {
          xml.WriteStartElement("notes", Xliff20Namespace);
          xml.WriteElementString("note", Xliff20Namespace, comment);
          xml.WriteEndElement();
        }

        xml.WriteStartElement("segment", Xliff20Namespace);
        xml.WriteAttributeString("state", table.GetState(key, culture) is ResourceCellState.Translated ? "translated" : "initial");
        xml.WriteStartElement("source", Xliff20Namespace);
        xml.WriteAttributeString("xml", "space", null, "preserve");
        xml.WriteString(table.GetValue(key) ?? "");
        xml.WriteEndElement();
        if (target is not null) {
          xml.WriteStartElement("target", Xliff20Namespace);
          xml.WriteAttributeString("xml", "space", null, "preserve");
          xml.WriteString(target);
          xml.WriteEndElement();
        }

        xml.WriteEndElement();
        xml.WriteEndElement();
      }

      xml.WriteEndElement();
      xml.WriteEndElement();
    });
  }

  private static string WriteXml(Action<XmlWriter> write) {
    var text = new StringBuilder();
    using (var xml = XmlWriter.Create(text, new XmlWriterSettings { Indent = true, IndentChars = "  ", NewLineChars = "\n", OmitXmlDeclaration = false, Encoding = Encoding.UTF8 })) {
      xml.WriteStartDocument();
      write(xml);
      xml.WriteEndDocument();
    }

    // StringBuilder output declares utf-16; the file is written as UTF-8.
    return text.ToString().Replace("encoding=\"utf-16\"", "encoding=\"utf-8\"", StringComparison.Ordinal) + "\n";
  }

  /// <summary>Reads an XLIFF 1.2 or 2.0 file: the target of every unit, under the file's target language.</summary>
  /// <exception cref="FormatException">The text is not XLIFF 1.2 or 2.0, or names no target language.</exception>
  public static ResourceImport ReadXliff(string text) {
    ArgumentNullException.ThrowIfNull(text);
    var document = new XmlDocument { XmlResolver = null };
    try {
      using var reader = XmlReader.Create(new StringReader(text.TrimStart('\uFEFF')), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
      document.Load(reader);
    } catch (XmlException e) {
      throw new FormatException("The file is not XML: " + e.Message, e);
    }

    var root = document.DocumentElement;
    var ns = root?.NamespaceURI;
    if (root is not { LocalName: "xliff" } || ns is not (Xliff12Namespace or Xliff20Namespace))
      throw new FormatException("The file is not XLIFF 1.2 or 2.0.");

    var is20 = ns == Xliff20Namespace;
    List<ResourceImportValue> values = [];
    List<string> warnings = [];
    foreach (var file in root.ChildNodes.OfType<XmlElement>().Where(e => e.LocalName == "file" && e.NamespaceURI == ns)) {
      var culture = is20 ? root.GetAttribute("trgLang") : file.GetAttribute("target-language");
      if (string.IsNullOrEmpty(culture) || !ResxCultureSet.IsCultureName(culture))
        throw new FormatException($"The file names no target language ('{culture}').");

      var units = file.GetElementsByTagName(is20 ? "unit" : "trans-unit", ns).OfType<XmlElement>();
      foreach (var unit in units) {
        var key = unit.GetAttribute(is20 ? "name" : "resname");
        if (key.Length == 0)
          key = unit.GetAttribute("id");

        if (key.Length == 0) {
          warnings.Add("A unit without a name or id was skipped.");
          continue;
        }

        var targets = unit.GetElementsByTagName("target", ns).OfType<XmlElement>().ToList();
        if (targets.Count == 0)
          continue;

        var target = string.Concat(targets.Select(TextOf));
        if (target.Length > 0)
          values.Add(new(key, culture, target));
      }
    }

    return new(is20 ? ResourceExchangeFormat.Xliff20 : ResourceExchangeFormat.Xliff12, values, warnings);
  }

  /// <summary>The text of a source or target: its text and the text of inline markup, without the markup.</summary>
  private static string TextOf(XmlElement element) => element.InnerText;

  #endregion

  /// <summary>Reads an import file by its extension (<c>.csv</c>, <c>.xlf</c>, <c>.xliff</c>) or, failing that, its content.</summary>
  /// <exception cref="FormatException">The file is neither CSV nor XLIFF.</exception>
  public static ResourceImport Read(string fileName, string text) {
    ArgumentNullException.ThrowIfNull(fileName);
    ArgumentNullException.ThrowIfNull(text);
    var extension = Path.GetExtension(fileName);
    if (extension.Equals(".csv", StringComparison.OrdinalIgnoreCase))
      return ReadCsv(text);
    if (extension.Equals(".xlf", StringComparison.OrdinalIgnoreCase) || extension.Equals(".xliff", StringComparison.OrdinalIgnoreCase) || text.TrimStart('\uFEFF').TrimStart().StartsWith('<'))
      return ReadXliff(text);

    return ReadCsv(text);
  }

  /// <summary>The diff preview of an import against a table; nothing changes yet.</summary>
  public static ResourceImportPlan Plan(ResourceTable table, ResourceImport import) {
    ArgumentNullException.ThrowIfNull(table);
    ArgumentNullException.ThrowIfNull(import);
    var keys = table.Keys.ToHashSet(StringComparer.Ordinal);
    List<ResourceImportChange> changes = [];
    List<ResourceImportChange> unknown = [];
    List<string> newCultures = [];
    foreach (var value in import.Values) {
      if (!keys.Contains(value.Key)) {
        unknown.Add(new(value.Key, value.Culture, ResourceImportChangeKind.UnknownKey, null, value.Value));
        continue;
      }

      if (value.Culture.Length > 0 && table.Document(value.Culture) is null && !newCultures.Contains(value.Culture, StringComparer.OrdinalIgnoreCase))
        newCultures.Add(value.Culture);

      var entry = table.GetEntry(value.Key, value.Culture);
      if (entry is null) {
        if (Travels(table.GetEntry(value.Key)) || value.Culture.Length == 0)
          changes.Add(new(value.Key, value.Culture, ResourceImportChangeKind.Added, null, value.Value));
      } else if (Travels(entry) && entry.Value != value.Value)
        changes.Add(new(value.Key, value.Culture, ResourceImportChangeKind.Changed, entry.Value, value.Value));
    }

    // Unknown keys' new cultures count only if the user adds them; the preview lists them with the key.
    return new([.. changes, .. unknown], newCultures, import.Warnings);
  }

  /// <summary>
  /// Applies a plan as one undo step: adds the new cultures, sets the added and changed values and, with
  /// <paramref name="addUnknownKeys"/>, adds the unknown keys (with their imported neutral value, or empty)
  /// and their values.
  /// </summary>
  /// <returns>How many values were set.</returns>
  public static int Apply(ResourceTable table, ResourceImportPlan plan, bool addUnknownKeys = false, string description = "Import") {
    ArgumentNullException.ThrowIfNull(table);
    ArgumentNullException.ThrowIfNull(plan);
    var count = 0;
    table.Batch(description, t => {
      void Culture(string culture) {
        if (culture.Length > 0 && t.Document(culture) is null)
          t.AddCulture(culture);
      }

      foreach (var change in plan.Changes) {
        if (change.Kind == ResourceImportChangeKind.UnknownKey) {
          if (!addUnknownKeys)
            continue;

          if (!t.Keys.Contains(change.Key)) {
            var neutral = plan.Changes.FirstOrDefault(c => c.Key == change.Key && c.Culture.Length == 0)?.NewValue ?? "";
            t.AddKey(change.Key, neutral);
            ++count;
          }

          if (change.Culture.Length == 0)
            continue;
        }

        Culture(change.Culture);
        t.SetValue(change.Key, change.Culture.Length == 0 ? null : change.Culture, change.NewValue);
        ++count;
      }
    });
    return count;
  }
}
