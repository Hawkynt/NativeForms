using System.Globalization;
using System.Runtime.CompilerServices;
using System.Xml;
using System.Xml.Linq;

namespace Hawkynt.NativeForms.Charting;

/// <summary>What of a chart a <see cref="ChartSerializer"/> takes.</summary>
[Flags]
public enum ChartSerializationContents {
  /// <summary>Everything.</summary>
  Default = 1,

  /// <summary>The series with their points.</summary>
  Data = 2,

  /// <summary>Colours, lines, fonts, markers and the like.</summary>
  Appearance = 4,

  /// <summary>Everything.</summary>
  All = Default | Data | Appearance,
}

/// <summary>
/// Saves a chart to XML, loads it and puts it back to its defaults: whole, or what <see cref="Content"/> or the lists of
/// names say. The files are those of DataVisualization, with a name of its own for what only NativeForms has.
/// </summary>
/// <remarks>
/// A file holds what differs from the defaults of DataVisualization: a column chart in the bright pastel palette without
/// a legend, thin lines without markers. <see cref="Reset()"/> goes back to those as well. The behaviour is that of the
/// MIT-licensed ChartSerializer and XmlFormatSerializer (THIRD-PARTY-NOTICE.DataVisualization.txt); the elements are
/// looked up in tables rather than reflected.
/// </remarks>
public sealed class ChartSerializer {
  private const string Template = "_Template_";

  private readonly Chart _chart;
  private Filter? _filter;

  internal ChartSerializer(Chart chart) => _chart = chart;

  /// <summary>What to save, load or reset; setting it replaces <see cref="SerializableContent"/> and <see cref="NonSerializableContent"/>.</summary>
  public ChartSerializationContents Content {
    get => field;
    set {
      field = value;
      this.NonSerializableContent = string.Empty;
      this.SerializableContent = value == ChartSerializationContents.All ? string.Empty
        : string.Join(", ", ((string[])[(value & ChartSerializationContents.Data) != 0 ? DataContent : string.Empty, (value & ChartSerializationContents.Appearance) != 0 ? AppearanceContent : string.Empty]).Where(static c => c.Length > 0));
    }
  } = ChartSerializationContents.Default;

  /// <summary>
  /// What to save, load or reset, as <c>Class.Property</c> separated by commas, in the names of DataVisualization and
  /// with a <c>*</c> at the start or end of either: <c>Chart.Series, Series.*Color, *.Font</c>. Empty takes everything.
  /// </summary>
  /// <exception cref="ArgumentException">An entry is not of that form.</exception>
  public string SerializableContent {
    get => field;
    set {
      value ??= string.Empty;
      _filter = new(value, this.NonSerializableContent);
      field = value;
    }
  } = string.Empty;

  /// <summary>What to leave out, in the form of <see cref="SerializableContent"/>; the more exact of two entries that fit wins.</summary>
  /// <exception cref="ArgumentException">An entry is not of that form.</exception>
  public string NonSerializableContent {
    get => field ?? string.Empty;
    set {
      value ??= string.Empty;
      _filter = new(this.SerializableContent, value);
      field = value;
    }
  } = string.Empty;

  /// <summary>Whether loading first puts back to its defaults what it is about to load; it does.</summary>
  public bool IsResetWhenLoading { get; set; } = true;

  /// <summary>Whether to pass over names and values in a file that the charts do not know, instead of failing.</summary>
  public bool IsUnknownAttributeIgnored { get; set; }

  /// <summary>Whether files are templates: their series, areas, legends and titles count for those the chart has, in turn or for all.</summary>
  public bool IsTemplateMode { get; set; }

  /// <summary>Puts the chart back to the defaults, as far as <see cref="SerializableContent"/> takes it.</summary>
  public void Reset() {
    this.Reset(ChartSchemas.Chart, _chart, ChartSchemas.Chart.Create());
    _chart.ModelChanged();
  }

  #region Save

  /// <summary>Saves the chart to a file.</summary>
  public void Save(string fileName) {
    ArgumentException.ThrowIfNullOrEmpty(fileName);
    using var stream = File.Create(fileName);
    this.Write(stream);
  }

  /// <summary>Saves the chart to a stream, which stays open; one that can goes back to its start, ready for <see cref="Load(Stream)"/>.</summary>
  public void Save(Stream stream) {
    ArgumentNullException.ThrowIfNull(stream);
    this.Write(stream);
    if (stream.CanSeek)
      stream.Seek(0, SeekOrigin.Begin);
  }

  /// <summary>Saves the chart to a text.</summary>
  public void Save(TextWriter writer) {
    ArgumentNullException.ThrowIfNull(writer);
    using var xml = XmlWriter.Create(writer, _written);
    this.Save(xml);
  }

  /// <summary>Saves the chart as an element of a document.</summary>
  public void Save(XmlWriter writer) {
    ArgumentNullException.ThrowIfNull(writer);
    var sink = new Sink(writer);
    new Writer(this, sink).Write(ChartSchemas.Chart, _chart, ChartSchemas.Chart.Create(), "Chart", null, true);
    writer.Flush();
  }

  private static readonly XmlWriterSettings _written = new() { Indent = true, OmitXmlDeclaration = true, Encoding = new System.Text.UTF8Encoding(false) };

  private void Write(Stream stream) {
    using var xml = XmlWriter.Create(stream, _written);
    this.Save(xml);
  }

  #endregion

  #region Load

  /// <summary>Loads the chart from a file.</summary>
  /// <exception cref="InvalidOperationException">The file has a name or a value the charts do not know.</exception>
  public void Load(string fileName) {
    ArgumentException.ThrowIfNullOrEmpty(fileName);
    using var stream = File.OpenRead(fileName);
    this.Load(stream);
  }

  /// <summary>Loads the chart from a stream, which stays open.</summary>
  /// <exception cref="InvalidOperationException">The file has a name or a value the charts do not know.</exception>
  public void Load(Stream stream) {
    ArgumentNullException.ThrowIfNull(stream);
    using var xml = XmlReader.Create(stream, _read);
    this.Read(xml);
  }

  /// <summary>Loads the chart from a text.</summary>
  /// <exception cref="InvalidOperationException">The file has a name or a value the charts do not know.</exception>
  public void Load(TextReader reader) {
    ArgumentNullException.ThrowIfNull(reader);
    using var xml = XmlReader.Create(reader, _read);
    this.Read(xml);
  }

  /// <summary>Loads the chart from the element a reader is at.</summary>
  /// <exception cref="InvalidOperationException">The file has a name or a value the charts do not know.</exception>
  public void Load(XmlReader reader) {
    ArgumentNullException.ThrowIfNull(reader);
    this.Read(reader);
  }

  private static readonly XmlReaderSettings _read = new() { DtdProcessing = DtdProcessing.Prohibit, IgnoreWhitespace = true, IgnoreComments = true };

  internal void LoadTemplate(Stream stream) {
    var (serializable, nonSerializable, ignored, template) = (this.SerializableContent, this.NonSerializableContent, this.IsUnknownAttributeIgnored, this.IsTemplateMode);
    try {
      this.NonSerializableContent = string.Empty;
      this.SerializableContent = AppearanceContent + TemplateContent;
      this.IsUnknownAttributeIgnored = this.IsTemplateMode = true;
      this.Load(stream);
    } catch (XmlException e) {
      throw new InvalidOperationException("The file is no template of a chart: " + e.Message, e);
    } finally {
      this.SerializableContent = serializable;
      this.NonSerializableContent = nonSerializable;
      (this.IsUnknownAttributeIgnored, this.IsTemplateMode) = (ignored, template);
    }
  }

  private void Read(XmlReader reader) {
    reader.MoveToContent();
    var root = XNode.ReadFrom(reader) as XElement ?? throw new InvalidOperationException("There is no chart to read.");
    if (this.IsResetWhenLoading)
      this.Reset();
    try {
      this.Read(ChartSchemas.Chart, _chart, ChartSchemas.Chart.Create(), root);
    } finally {
      _chart.ModelChanged();
    }
  }

  /// <summary>Sets on an element what the file has for it, and says how much that was.</summary>
  private int Read(ChartSchema schema, object target, object standard, XElement element) {
    var allowed = this.Allowed(schema);
    var texts = new List<(int Field, string Text)>();
    foreach (var attribute in element.Attributes()) {
      var name = attribute.Name.LocalName;
      if (name == Template || attribute.IsNamespaceDeclaration)
        continue;

      if (schema.Field(name) is { } field) {
        var at = schema.Fields.IndexOf(field);
        if (allowed.Fields[at])
          texts.Add((at, attribute.Value));
      } else if (this.Active.Allows(schema.Name, name))
        this.Unknown(schema, name);
    }

    // Some settings look at others, so their order is that of the table and not that of the file.
    texts.Sort(static (a, b) => a.Field.CompareTo(b.Field));
    foreach (var (at, text) in texts) {
      var field = schema.Fields[at];
      try {
        field.Set(target, field.IsNumber && text is ("" or "Auto" or "NotSet") ? field.Get(standard) : text);
      } catch (Exception e) when (e is FormatException or ArgumentException or OverflowException) {
        if (!this.IsUnknownAttributeIgnored)
          throw new InvalidOperationException($"'{text}' is no value of {schema.Name}.{field.Name}.", e);
      }
    }

    var count = texts.Count;
    foreach (var child in element.Elements()) {
      var name = child.Name.LocalName;
      if (schema.Part(name) is not { } part) {
        if (this.Active.Allows(schema.Name, name))
          this.Unknown(schema, name);
        continue;
      }

      if (!allowed.Parts[schema.Parts.IndexOf(part)])
        continue;

      count += part switch {
        ChartInnerPart inner => this.Read(inner.Schema, inner.Get(target), inner.Standard(target, standard), child),
        ChartListPart list => this.Read(list, target, child),
        _ => 0,
      };
    }

    return count;
  }

  private int Read(ChartListPart list, object owner, XElement element) {
    var children = element.Elements().ToArray();
    if (this.IsTemplateMode && children is [var first, ..] && first.Attribute(Template) is not null) {
      var items = list.Items(owner);
      for (var i = 0; i < items.Count; ++i)
        if (Array.Find(children, c => c.Attribute(Template)?.Value is { } text && (text == "All" || int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var at) && at == i % children.Length)) is { } child) {
          var schema = list.KindOf(items[i]);
          this.Read(schema, items[i], schema.Create(), child);
        }

      return 0;
    }

    int count = 0, index = 0;
    foreach (var child in children) {
      var schema = list.KindOf(child.Name.LocalName);
      var known = child.Attribute("Name")?.Value is { Length: > 0 } name ? list.Take(owner, name) : null;
      if (known is not null)
        schema = list.KindOf(known);
      var item = known ?? schema.Create();
      if (item is NamedImage image)
        image.Parent = _chart; // its picture is made with what the chart draws with
      var set = this.Read(schema, item, schema.Create(), child);
      count += set;
      // An element the content leaves nothing of is not worth adding.
      if (set > 0 || known is not null || this.Active.TakesAll)
        list.Insert(owner, index++, item);
    }

    return count;
  }

  private void Unknown(ChartSchema schema, string name) {
    if (!this.IsUnknownAttributeIgnored && !schema.Unused.Contains(name))
      throw new InvalidOperationException($"The charts know no {schema.Name}.{name}.");
  }

  #endregion

  private void Reset(ChartSchema schema, object target, object standard) {
    var allowed = this.Allowed(schema);
    for (var i = 0; i < schema.Fields.Count; ++i) {
      if (!allowed.Fields[i] || schema.Fields[i] is { Name: "Name" } || i >= schema.LookFrom && !schema.HasLook(target))
        continue;

      var text = schema.Fields[i].Get(standard);
      if (schema.Fields[i].Get(target) != text)
        schema.Fields[i].Set(target, text);
    }

    for (var i = 0; i < schema.Parts.Count; ++i)
      switch (schema.Parts[i]) {
        case ChartInnerPart inner when inner.Find(target) is { } own:
          this.Reset(inner.Schema, own, inner.Standard(target, standard));
          break;
        case ChartListPart list when allowed.Parts[i]:
          list.Clear(target);
          break;
        case ChartListPart list:
          foreach (var item in list.Items(target))
            this.Reset(list.KindOf(item), item, list.KindOf(item).Create());
          break;
      }
  }

  private Filter Active => _filter ??= new(string.Empty, string.Empty);

  private Allowance Allowed(ChartSchema schema) => this.Active.For(schema);

  /// <summary>Writes elements with what they have beyond their defaults.</summary>
  private sealed class Writer(ChartSerializer serializer, Sink sink) {
    private readonly Dictionary<ChartSchema, object> _standards = [];
    private readonly ConditionalWeakTable<object, string?[]> _defaults = new();

    public void Write(ChartSchema schema, object source, object standard, string name, string? template, bool always) {
      sink.Open(name, template is null ? null : Template, template);
      if (always)
        sink.Flush();

      var allowed = serializer.Allowed(schema);
      var defaults = _defaults.GetValue(standard, o => [.. schema.Fields.Select(f => f.Get(o))]);
      var fields = Math.Min(schema.Fields.Count, schema.HasLook(source) ? int.MaxValue : schema.LookFrom);
      for (var i = 0; i < fields; ++i)
        if (allowed.Fields[i] && !(template is not null && schema.Fields[i].Name == "Name") && schema.Fields[i].Get(source) is { } text && text != defaults[i])
          sink.Attribute(schema.Fields[i].Name, text);

      for (var i = 0; i < schema.Parts.Count; ++i)
        if (allowed.Parts[i])
          switch (schema.Parts[i]) {
            case ChartInnerPart inner when inner.Find(source) is { } own:
              this.Write(inner.Schema, own, inner.Standard(source, standard), inner.Name, null, false);
              break;
            case ChartListPart list when list.Items(source) is { Count: > 0 } items:
              sink.Open(list.Name, null, null);
              for (var at = 0; at < items.Count; ++at) {
                var kind = list.KindOf(items[at]);
                var place = serializer.IsTemplateMode ? items.Count == 1 ? "All" : at.ToString(CultureInfo.InvariantCulture) : null;
                this.Write(kind, items[at], this.Standard(kind), kind.Name, place, place is null && serializer.Active.TakesAll);
              }

              sink.Close();
              break;
          }

      sink.Close();
    }

    private object Standard(ChartSchema schema) => _standards.TryGetValue(schema, out var one) ? one : _standards[schema] = schema.Create();
  }

  /// <summary>Starts an element only once there is something in it.</summary>
  private sealed class Sink(XmlWriter writer) {
    private readonly List<(string Name, string? Attribute, string? Value)> _pending = [];

    public void Open(string name, string? attribute, string? value) => _pending.Add((name, attribute, value));

    public void Flush() {
      foreach (var (name, attribute, value) in _pending) {
        writer.WriteStartElement(name);
        if (attribute is not null)
          writer.WriteAttributeString(attribute, value);
      }

      _pending.Clear();
    }

    public void Attribute(string name, string value) {
      this.Flush();
      writer.WriteAttributeString(name, value);
    }

    public void Close() {
      if (_pending.Count > 0)
        _pending.RemoveAt(_pending.Count - 1);
      else
        writer.WriteEndElement();
    }
  }

  /// <summary>Which fields and parts of a kind of element the content takes.</summary>
  private sealed record Allowance(bool[] Fields, bool[] Parts);

  /// <summary>The two lists of names. Of an entry that takes a property and one that leaves it out, the more exact one counts.</summary>
  private sealed class Filter(string serializable, string nonSerializable) {
    private readonly (Mask Class, Mask Property)[] _takes = Parse(serializable), _leaves = Parse(nonSerializable);
    private readonly Dictionary<ChartSchema, Allowance> _known = [];

    public bool TakesAll => _takes.Length == 0 && _leaves.Length == 0;

    public Allowance For(ChartSchema schema) => _known.TryGetValue(schema, out var known) ? known : _known[schema] = new(
      [.. schema.Fields.Select(f => this.Allows(schema.Name, f.Name))],
      [.. schema.Parts.Select(p => this.Allows(schema.Name, p.Name))]);

    public bool Allows(string type, string property) {
      if (this.TakesAll)
        return true;

      var taken = _takes.Length == 0 ? 2 : Fit(_takes, type, property);
      return taken > 0 && Fit(_leaves, type, property) <= taken;
    }

    private static int Fit((Mask Class, Mask Property)[] entries, string type, string property) {
      foreach (var (ofClass, ofProperty) in entries)
        if (ofClass.Fit(type) is > 0 and var a && ofProperty.Fit(property) is > 0 and var b)
          return a + b;

      return 0;
    }

    private static (Mask, Mask)[] Parse(string content) {
      if (string.IsNullOrWhiteSpace(content))
        return [];

      return [.. content.Split(',').Select(static entry => Array.ConvertAll(entry.Split('.'), static part => part.Trim()) is [{ Length: > 0 } type, { Length: > 0 } property]
        ? (new Mask(type), new Mask(property))
        : throw new ArgumentException($"'{entry.Trim()}' is not of the form Class.Property."))];
    }
  }

  /// <summary>A name, or the start or end of one before or after a <c>*</c>.</summary>
  private readonly struct Mask(string text) {
    /// <summary>How exactly a name fits: 3 for the name itself, 2 for its start or end, 1 for any and 0 for not at all.</summary>
    public int Fit(string name)
      => text == "*" ? 1
        : text[^1] == '*' ? name.StartsWith(text.TrimEnd('*'), StringComparison.Ordinal) ? 2 : 0
        : text[0] == '*' ? name.EndsWith(text.TrimStart('*'), StringComparison.Ordinal) ? 2 : 0
        : text == name ? 3 : 0;
  }

  // The names as DataVisualization's ChartSerializer.GetContentString and ChartPicture.LoadTemplate have them.
  private const string DataContent = "Chart.BuildNumber, Chart.Series, Series.Points, Series.Name, DataPoint.XValue, DataPoint.YValues,DataPoint.LabelStyle,"
    + "DataPoint.AxisLabel,DataPoint.LabelFormat,DataPoint.IsEmpty, Series.YValuesPerPoint, Series.IsXValueIndexed, Series.XValueType, Series.YValueType";

  private const string AppearanceContent = "Chart.BuildNumber, *.Name*, *.Fore*, *.Back*, *.Border*, *.Line*, *.Frame*, *.PageColor*, *.SkinStyle*, *.Palette, "
    + "*.PaletteCustomColors, *.Font*, *.*Font, *.Color, *.Shadow*, *.MarkerColor, *.MarkerStyle, *.MarkerSize, *.MarkerBorderColor, *.MarkerImage, "
    + "*.MarkerImageTransparentColor, *.LabelBackColor, *.LabelBorder*, *.Enable3D, *.IsRightAngleAxes, *.IsClustered, *.LightStyle, *.Perspective, "
    + "*.Inclination, *.Rotation, *.PointDepth, *.PointGapDepth, *.WallWidth";

  private const string TemplateContent = ",Chart.Titles,Chart.Annotations,Chart.Legends,Legend.CellColumns,Legend.CustomItems,LegendItem.Cells,Chart.Series,Series.*Style,"
    + "Chart.ChartAreas,ChartArea.Axis*,Axis.*Grid,Axis.*TickMark, Axis.*Style,Axis.StripLines, Axis.CustomLabels";
}
