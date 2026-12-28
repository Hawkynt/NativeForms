using System.Formats.Nrbf;
using System.Globalization;
using System.Runtime.Serialization;
using Microsoft.CodeAnalysis.CSharp;

namespace Hawkynt.NativeForms.Design;

/// <summary>
/// Turns a binary-serialized <c>.resx</c> value into toolkit code. The records are read with
/// <c>System.Formats.Nrbf</c>, which parses the [MS-NRBF] format and never loads or runs a type; only the
/// strings, numbers and flags of the records the WinForms designer writes are used. Member names follow
/// the <c>Serialize</c> methods of <c>TreeNode</c>, <c>ListViewItem</c> and <c>OwnerDrawPropertyBag</c> and
/// the serializable fields of <c>ListViewSubItem</c>, <c>Color</c>, <c>Point</c>, <c>Size</c>,
/// <c>Rectangle</c> and <c>Padding</c> in dotnet/winforms and dotnet/runtime (MIT).
/// </summary>
internal static class SerializedValues {
  private const string Toolkit = "global::Hawkynt.NativeForms.";
  private const string Drawing = "global::System.Drawing.";
  private const int MaxBytes = 64 * 1024 * 1024;
  private const int MaxDepth = 64;
  private static readonly CultureInfo _Invariant = CultureInfo.InvariantCulture;

  /// <summary>A note on what the code leaves out, and whether that is visible.</summary>
  internal sealed record Note(string Detail, MigrationOutcome Outcome);

  /// <summary>The value as a C# expression, the serialized type's name and what was not carried over.</summary>
  internal sealed record Result(string Code, string TypeName, IReadOnlyList<Note> Notes);

  /// <summary>The type name of a binary-serialized payload, or <see langword="null"/> when it is not one.</summary>
  internal static string? TypeOf(byte[] payload) {
    try {
      if (!NrbfDecoder.StartsWithPayloadHeader(payload))
        return null;
      using var input = new MemoryStream(payload, writable: false);
      return NrbfDecoder.Decode(input).TypeName.FullName;
    } catch (Exception e) when (IsFormatError(e)) {
      return null;
    }
  }

  /// <summary>Reads a payload. Throws a <see cref="FormatException"/> that names the type and size for anything else.</summary>
  internal static Result Decode(byte[] payload) {
    if (payload.Length > MaxBytes)
      throw new FormatException("Serialized value exceeds the import limit.");
    if (!NrbfDecoder.StartsWithPayloadHeader(payload))
      throw new FormatException($"Not a binary-serialized value ({payload.Length} bytes).");
    try {
      using var input = new MemoryStream(payload, writable: false);
      var root = NrbfDecoder.Decode(input);
      var notes = new List<Note>();
      var code = Value(root, notes, 0) ?? throw new FormatException($"Unsupported serialized resource type '{root.TypeName.FullName}' ({payload.Length} bytes).");
      return new(code, root.TypeName.FullName, notes);
    } catch (Exception e) when (IsFormatError(e)) {
      throw new FormatException($"Invalid serialized data ({payload.Length} bytes).", e);
    }
  }

  private static bool IsFormatError(Exception e) => e is SerializationException or IOException or NotSupportedException
    or InvalidCastException or ArgumentException or OverflowException or KeyNotFoundException or InvalidOperationException;

  /// <summary>The code of one record, or <see langword="null"/> for a type this does not read.</summary>
  private static string? Value(SerializationRecord record, List<Note> notes, int depth) {
    if (depth > MaxDepth)
      throw new FormatException("Serialized value is nested too deeply.");
    return record switch {
      PrimitiveTypeRecord primitive => Primitive(primitive.Value),
      SZArrayRecord<string?> strings => "new string[] { " + string.Join(", ", strings.GetArray().Select(s => s is null ? "null" : Literal(s))) + " }",
      SZArrayRecord<int> numbers => "new int[] { " + string.Join(", ", numbers.GetArray().Select(n => n.ToString(_Invariant))) + " }",
      ClassRecord c => c.TypeName.FullName switch {
        "System.Windows.Forms.TreeNode" => TreeNode(c, notes, depth),
        "System.Windows.Forms.ListViewItem" => ListViewItem(c, notes),
        "FastColoredTextBoxNS.ServiceColors" => ServiceColors(c),
        _ when Converted(c) is var (text, type) && DesignResourceValue.FromEntry(new("x", text, TypeName: type)) is { } value => value.Code,
        _ => null,
      },
      _ => null,
    };
  }

  private static string? Primitive(object? value) => value switch {
    string s => Literal(s),
    bool b => b ? "true" : "false",
    char c => SyntaxFactory.Literal(c).Text,
    int i => SyntaxFactory.Literal(i).Text,
    long l => SyntaxFactory.Literal(l).Text,
    float f => SyntaxFactory.Literal(f).Text,
    double d => SyntaxFactory.Literal(d).Text,
    decimal m => SyntaxFactory.Literal(m).Text,
    byte or sbyte or short or ushort => SyntaxFactory.Literal(Convert.ToInt32(value, _Invariant)).Text,
    uint u => SyntaxFactory.Literal(u).Text,
    ulong u => SyntaxFactory.Literal(u).Text,
    _ => null,
  };

  private static string Literal(string text) => SyntaxFactory.Literal(text).Text;

  /// <summary>A <c>TreeNode</c> (dotnet/winforms <c>TreeNode.Serialize</c>) with its children.</summary>
  private static string TreeNode(ClassRecord node, List<Note> notes, int depth) {
    if (depth > MaxDepth)
      throw new FormatException("Serialized value is nested too deeply.");
    var text = String(node, "Text") ?? "";
    var label = $"Tree node '{text}'";
    List<string> set = [];
    if (String(node, "Name") is { Length: > 0 } name)
      set.Add("Name = " + Literal(name));
    if (String(node, "ToolTipText") is { Length: > 0 } tip)
      set.Add("ToolTipText = " + Literal(tip));
    if (Bool(node, "IsChecked"))
      set.Add("Checked = true");
    Index(node, set, "ImageIndex");
    Key(node, set, "ImageKey");
    Index(node, set, "SelectedImageIndex");
    Key(node, set, "SelectedImageKey");
    Index(node, set, "StateImageIndex");
    Key(node, set, "StateImageKey");
    if (node.HasMember("PropBag") && node.GetClassRecord("PropBag") is { } bag) {
      if (ColorCode(bag, "ForeColor") is { } fore)
        set.Add("ForeColor = " + fore);
      if (ColorCode(bag, "BackColor") is { } back)
        set.Add("BackColor = " + back);
      if (bag.HasMember("Font") && bag.GetSerializationRecord("Font") is ClassRecord { TypeName.FullName: "System.Drawing.Font" } font)
        set.Add("NodeFont = " + FontCode(font));
    }
    if (node.HasMember("UserData") && node.GetSerializationRecord("UserData") is { } data)
      notes.Add(new($"{label}: its Tag ({data.TypeName.FullName}) is not carried over; set it in code.", MigrationOutcome.NeedsAttention));

    var count = node.HasMember("ChildCount") ? node.GetInt32("ChildCount") : 0;
    if (count is < 0 or > 1 << 20)
      throw new FormatException("Invalid tree node child count.");
    if (count > 0) {
      List<string> children = [];
      for (var i = 0; i < count; ++i)
        children.Add(node.GetClassRecord("children" + i.ToString(_Invariant)) is { } child && child.TypeName.FullName == "System.Windows.Forms.TreeNode"
          ? TreeNode(child, notes, depth + 1)
          : throw new FormatException("Invalid tree node child."));
      set.Add("Nodes = { " + string.Join(", ", children) + " }");
    }
    return $"new {Toolkit}TreeNode({Literal(text)})" + Initializer(set);
  }

  /// <summary>
  /// The marker colours of a <c>FastColoredTextBox</c> (its <c>ServiceColors</c>, serialized by its auto properties), which
  /// the WinForms designer writes for every such editor; the type is the port's or the project's own (#755).
  /// </summary>
  private static string ServiceColors(ClassRecord colors) {
    List<string> set = [];
    foreach (var name in (string[])["CollapseMarkerForeColor", "CollapseMarkerBackColor", "CollapseMarkerBorderColor", "ExpandMarkerForeColor", "ExpandMarkerBackColor", "ExpandMarkerBorderColor"])
      if (ColorCode(colors, $"<{name}>k__BackingField") is { } color)
        set.Add($"{name} = {color}");
    return "new global::FastColoredTextBoxNS.ServiceColors()" + Initializer(set);
  }

  /// <summary>A <c>ListViewItem</c> (dotnet/winforms <c>ListViewItem.Serialize</c>) with its sub-items.</summary>
  private static string ListViewItem(ClassRecord item, List<Note> notes) {
    var text = String(item, "Text") ?? "";
    var label = $"List item '{text}'";
    List<string> texts = [Literal(text)];
    var count = item.HasMember("SubItemCount") ? item.GetInt32("SubItemCount") : 0;
    if (count is < 0 or > 4096)
      throw new FormatException("Invalid list item sub-item count.");
    for (var i = 1; i < count; ++i) {
      var sub = item.GetClassRecord("SubItem" + i.ToString(_Invariant)) ?? throw new FormatException("Invalid list sub-item.");
      texts.Add(Literal(String(sub, "text") ?? ""));
      if (sub.HasMember("style") && sub.GetClassRecord("style") is { } style
          && (ColorCode(style, "foreColor") is not null || ColorCode(style, "backColor") is not null || FontText(style, "font") is not null))
        notes.Add(new($"{label}: sub-item {i} has its own colours or font; NativeForms sub-items use the item's.", MigrationOutcome.NeedsAttention));
    }

    List<string> set = [];
    Index(item, set, "ImageIndex");
    Key(item, set, "ImageKey");
    if (Bool(item, "Checked"))
      set.Add("Checked = true");
    if (ColorCode(item, "ForeColor", "WindowText") is not null || ColorCode(item, "BackColor", "Window") is not null)
      notes.Add(new($"{label}: its colours follow the list; NativeForms list items have no ForeColor or BackColor.", MigrationOutcome.NeedsAttention));
    if (item.HasMember("Font") && item.GetClassRecord("Font") is { } font && font.HasMember("Style") && Enum(font, "Style") != 0)
      notes.Add(new($"{label}: its font ({FontText(item, "Font")}) follows the list's font.", MigrationOutcome.NeedsAttention));
    if (item.HasMember("Group") && item.GetClassRecord("Group") is { } group)
      notes.Add(new($"{label}: assign it to the group '{String(group, "Header")}' in code; the group is created by the list.", MigrationOutcome.NeedsAttention));
    return $"new {Toolkit}ListViewItem({string.Join(", ", texts)})" + Initializer(set);
  }

  private static string Initializer(List<string> members) => members.Count == 0 ? "" : " { " + string.Join(", ", members) + " }";

  private static string? String(ClassRecord record, string member) => record.HasMember(member) ? record.GetString(member) : null;

  private static bool Bool(ClassRecord record, string member) => record.HasMember(member) && record.GetBoolean(member);

  private static void Index(ClassRecord record, List<string> set, string member) {
    if (record.HasMember(member) && record.GetInt32(member) is var index and >= 0)
      set.Add($"{member} = {index.ToString(_Invariant)}");
  }

  private static void Key(ClassRecord record, List<string> set, string member) {
    if (String(record, member) is { Length: > 0 } key)
      set.Add($"{member} = {Literal(key)}");
  }

  /// <summary>An enum field (a record with <c>value__</c>) or a plain integer.</summary>
  private static int Enum(ClassRecord record, string member) => record.GetRawValue(member) switch {
    ClassRecord boxed when boxed.HasMember("value__") => boxed.GetInt32("value__"),
    int value => value,
    _ => throw new FormatException($"Invalid enum value '{member}'."),
  };

  /// <summary>
  /// A <c>System.Drawing.Color</c> field as code, or <see langword="null"/> when it is empty or the given
  /// known colour (a list item's colour inherited from its list).
  /// </summary>
  private static string? ColorCode(ClassRecord record, string member, string? inherited = null) {
    if (!record.HasMember(member) || record.GetClassRecord(member) is not { } color || ColorText(color) is not { } text || text == inherited)
      return null;
    if (text.Contains(',', StringComparison.Ordinal))
      return $"{Drawing}Color.FromArgb({text})";
    var system = System.Enum.TryParse<System.Drawing.KnownColor>(text, out var known) && System.Drawing.Color.FromKnownColor(known).IsSystemColor;
    return $"{Drawing}{(system ? "SystemColors" : "Color")}.{text}";
  }

  /// <summary>
  /// A colour record as ColorConverter writes it: a known or named colour by name, else <c>a, r, g, b</c>;
  /// <see langword="null"/> for <c>Color.Empty</c>. The fields are those of System.Drawing.Color.
  /// </summary>
  private static string? ColorText(ClassRecord color) {
    const short KnownColorValid = 1, ValueValid = 2, NameValid = 8;
    var state = color.HasMember("state") ? color.GetInt16("state") : (short)0;
    if ((state & KnownColorValid) != 0) {
      var known = (System.Drawing.KnownColor)color.GetInt16("knownColor");
      return System.Enum.IsDefined(known) ? known.ToString() : throw new FormatException("Unknown colour.");
    }
    if ((state & NameValid) != 0 && String(color, "name") is { Length: > 0 } name && CodeNames.IsValid(name)
        && System.Enum.TryParse<System.Drawing.KnownColor>(name, out _))
      return name;
    if ((state & ValueValid) == 0)
      return null;
    var argb = color.GetInt64("value");
    return string.Join(", ", new[] { argb >> 24, argb >> 16, argb >> 8, argb }.Select(c => (c & 0xFF).ToString(_Invariant)));
  }

  /// <summary>A <c>System.Drawing.Font</c> field as FontConverter text, or <see langword="null"/>.</summary>
  private static string? FontText(ClassRecord record, string member)
    => record.HasMember(member) && record.GetSerializationRecord(member) is ClassRecord font && font.TypeName.FullName == "System.Drawing.Font" ? FontText(font) : null;

  private static readonly (int Bit, string Name)[] _FontStyles = [(1, "Bold"), (2, "Italic"), (4, "Underline"), (8, "Strikeout")];

  /// <summary>A font record's family, size in points and style names (Font.GetObjectData: Name, Size in Unit, Style and Unit).</summary>
  private static (string Name, float Points, IEnumerable<string> Styles) FontParts(ClassRecord font) {
    var name = String(font, "Name") ?? throw new FormatException("A font needs a family name.");
    var size = font.GetSingle("Size");
    var unit = font.HasMember("Unit") ? Enum(font, "Unit") : 3;
    var points = unit switch {
      3 => size,
      4 => size * 72,
      5 => size * 72 / 300,
      6 => size * 72 / 25.4f,
      _ => size * 72 / 96, // World, Display and Pixel are pixels on a 96-DPI screen.
    };
    var style = font.HasMember("Style") ? Enum(font, "Style") : 0;
    return (name, points, _FontStyles.Where(s => (style & s.Bit) != 0).Select(s => s.Name));
  }

  private static string FontText(ClassRecord font) {
    var (name, points, styles) = FontParts(font);
    var text = $"{name}, {points.ToString("R", _Invariant)}pt";
    if (styles.Any())
      text += ", style=" + string.Join(", ", styles);
    return text;
  }

  /// <summary>A font record as a toolkit <c>Font</c> construction.</summary>
  private static string FontCode(ClassRecord font) {
    var (name, points, styles) = FontParts(font);
    var code = $"new {Toolkit}Drawing.Font({Literal(name)}, {SyntaxFactory.Literal(points).Text}";
    if (styles.Any())
      code += ", " + string.Join(" | ", styles.Select(s => $"{Toolkit}Drawing.FontStyle.{s}"));
    return code + ")";
  }

  /// <summary>A value type WinForms' converters also write as text: that text and its type, or <see langword="null"/>.</summary>
  private static (string Text, string Type)? Converted(ClassRecord record) {
    var type = record.TypeName.FullName;
    string Ints(params string[] members) => string.Join(", ", members.Select(m => record.GetInt32(m).ToString(_Invariant)));
    string Floats(params string[] members) => string.Join(", ", members.Select(m => record.GetSingle(m).ToString("R", _Invariant)));
    return type switch {
      "System.Drawing.Point" => (Ints("x", "y"), type),
      "System.Drawing.Size" => (Ints("width", "height"), type),
      "System.Drawing.Rectangle" => (Ints("x", "y", "width", "height"), type),
      "System.Drawing.PointF" => (Floats("x", "y"), type),
      "System.Drawing.SizeF" => (Floats("width", "height"), type),
      "System.Drawing.RectangleF" => (Floats("x", "y", "width", "height"), type),
      "System.Drawing.Color" => ColorText(record) is { } color ? (color, type) : null,
      "System.Drawing.Font" => (FontText(record), type),
      "System.Windows.Forms.Padding" => (Padding(record), type),
      _ => null,
    };
  }

  private static string Padding(ClassRecord record) {
    // Padding's fields are _all, _top, _left, _right and _bottom (dotnet/winforms); with _all every side
    // reads _top. The converter's order is left, top, right, bottom.
    var all = record.HasMember("_all") && record.GetBoolean("_all");
    int Side(string side) => record.GetInt32("_" + (all ? "top" : side));
    return string.Join(", ", new[] { Side("left"), Side("top"), Side("right"), Side("bottom") }.Select(n => n.ToString(_Invariant)));
  }
}
