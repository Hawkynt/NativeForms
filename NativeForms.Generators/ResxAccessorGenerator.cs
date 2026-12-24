using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

namespace NativeForms.Generators;

/// <summary>
/// Turns <c>.resx</c> files given as <c>AdditionalFiles</c> into typed, reflection-free accessors:
/// <c>Strings.resx</c> with its culture files <c>Strings.de.resx</c>, <c>Strings.fr-CA.resx</c> becomes
/// <c>internal static partial class Strings</c> with a property per string, a <c>ReadOnlySpan&lt;byte&gt;</c>
/// per byte array, decoded images under <c>Strings.Images</c> and the keys as constants under
/// <c>Strings.Keys</c>.
/// </summary>
/// <remarks>
/// The values of every culture are compiled into the assembly as tables, and an accessor picks the table
/// by <c>Application.UICultureFallbacks</c> on each read. No <c>ResourceManager</c>, no satellite assembly
/// lookup and no <c>CultureInfo</c> are involved, so it works under <c>InvariantGlobalization</c> and
/// NativeAOT alike, and a renamed key turns every stale use into a compile error.
/// </remarks>
[Generator]
public sealed class ResxAccessorGenerator : IIncrementalGenerator {
  private const string ApplicationType = "Hawkynt.NativeForms.Application";

  private static readonly DiagnosticDescriptor _Unreadable = new(
      "NFG020",
      "Resource file cannot be read",
      "'{0}' is not a readable resource file: {1}",
      "NativeForms",
      DiagnosticSeverity.Warning,
      isEnabledByDefault: true);

  private static readonly DiagnosticDescriptor _NotGenerated = new(
      "NFG021",
      "Resource has no generated accessor",
      "'{0}' in '{1}' has no generated accessor: {2}",
      "NativeForms",
      DiagnosticSeverity.Info,
      isEnabledByDefault: true);

  private static readonly DiagnosticDescriptor _Renamed = new(
      "NFG022",
      "Resource key is not an identifier",
      "'{0}' in '{1}' is accessed as '{2}', because the key is not a C# identifier or clashes with another",
      "NativeForms",
      DiagnosticSeverity.Info,
      isEnabledByDefault: true);

  private static readonly Regex _CultureName = new("^[A-Za-z]{2,3}(-[A-Za-z]{4})?(-([A-Za-z]{2}|[0-9]{3}))?(-([A-Za-z0-9]{5,8}|[0-9][A-Za-z0-9]{3}))*$", RegexOptions.CultureInvariant);

  /// <summary>One <c>.resx</c> file, read.</summary>
  internal sealed class ResxFile {
    public string Path = "";
    public string Directory = "";
    public string BaseName = "";
    public string? Culture;
    public List<Entry> Entries = [];
    public List<Entry> Metadata = [];
    public string? Error;

    /// <summary>
    /// Whether the file belongs to a form rather than to code: a row of the form itself (<c>$this.Text</c>,
    /// the <c>$this.Localizable</c> metadata). Such files get no accessor class, which would clash with the
    /// form's class; <see cref="FormResourceGenerator"/> reads them.
    /// </summary>
    public bool IsFormResources => this.Entries.Concat(this.Metadata).Any(e => e.Name.StartsWith("$this.", StringComparison.Ordinal));
  }

  /// <summary>One row of a <c>.resx</c> file.</summary>
  internal sealed class Entry {
    public string Name = "";
    public string? Value;
    public string? Comment;
    public string? TypeName;
    public string? MimeType;
  }

  /// <inheritdoc/>
  public void Initialize(IncrementalGeneratorInitializationContext context) {
    var files = context.AdditionalTextsProvider
        .Where(static t => t.Path.EndsWith(".resx", StringComparison.OrdinalIgnoreCase))
        .Select(static (t, ct) => Read(t.Path, t.GetText(ct)?.ToString()))
        .Collect();

    var options = context.AnalyzerConfigOptionsProvider.Select(static (p, _) => {
      p.GlobalOptions.TryGetValue("build_property.RootNamespace", out var root);
      p.GlobalOptions.TryGetValue("build_property.ProjectDir", out var dir);
      return (Root: root ?? "", Dir: dir ?? "");
    });

    var hasToolkit = context.CompilationProvider.Select(static (c, _) => c.GetTypeByMetadataName(ApplicationType) is not null);

    context.RegisterSourceOutput(files.Combine(options).Combine(hasToolkit), static (spc, input) => {
      var ((all, (root, projectDir)), toolkit) = input;
      if (!toolkit)
        return;

      foreach (var file in all)
        if (file.Error is not null)
          spc.ReportDiagnostic(Diagnostic.Create(_Unreadable, Location.None, file.Path, file.Error));

      var groups = all.Where(f => f.Error is null)
          .GroupBy(f => (Dir: f.Directory, Name: f.BaseName.ToLowerInvariant()))
          .OrderBy(g => g.Key.Dir, StringComparer.Ordinal).ThenBy(g => g.Key.Name, StringComparer.Ordinal);
      var used = new HashSet<string>(StringComparer.Ordinal);
      foreach (var group in groups) {
        var neutral = group.FirstOrDefault(f => f.Culture is null);
        if (neutral is null || neutral.IsFormResources)
          continue;

        var cultures = group.Where(f => f.Culture is not null).OrderBy(f => f.Culture, StringComparer.OrdinalIgnoreCase).ToList();
        var ns = NamespaceOf(root, projectDir, neutral.Directory);
        var className = Identifier(neutral.BaseName);
        var hint = (ns.Length > 0 ? ns + "." : "") + className;
        if (!used.Add(hint))
          continue;

        spc.AddSource(hint + ".Resources.g.cs", SourceText.From(Emit(spc, ns, className, neutral, cultures), Encoding.UTF8));
      }
    });
  }

  internal static ResxFile Read(string path, string? text) {
    var file = new ResxFile { Path = path, Directory = System.IO.Path.GetDirectoryName(path) ?? "" };
    var name = System.IO.Path.GetFileNameWithoutExtension(path);
    var dot = name.LastIndexOf('.');
    if (dot > 0 && _CultureName.IsMatch(name.Substring(dot + 1))) {
      file.BaseName = name.Substring(0, dot);
      file.Culture = name.Substring(dot + 1);
    } else
      file.BaseName = name;

    if (text is null) {
      file.Error = "the file has no text";
      return file;
    }

    try {
      // Without normalization a CR LF inside a value stays CR LF, as ResXResourceReader reads it.
      using var reader = new XmlTextReader(new StringReader(text.TrimStart('\uFEFF'))) { Normalization = false, DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
      Entry? current = null;
      string? child = null;
      var depth = 0;
      var buffer = new StringBuilder();
      while (reader.Read())
        switch (reader.NodeType) {
          case XmlNodeType.Element:
            ++depth;
            if (depth == 2 && reader.LocalName is "data" or "metadata" && reader.GetAttribute("name") is { } key) {
              current = new() { Name = key, TypeName = reader.GetAttribute("type"), MimeType = reader.GetAttribute("mimetype") };
              (reader.LocalName == "data" ? file.Entries : file.Metadata).Add(current);
              buffer.Clear();
              if (reader.IsEmptyElement) {
                current = null;
                --depth;
              }
            } else if (depth == 3 && current is not null && reader.LocalName is "value" or "comment") {
              child = reader.LocalName;
              buffer.Clear();
              if (reader.IsEmptyElement) {
                Assign(current, child, "");
                child = null;
                --depth;
              }
            } else if (reader.IsEmptyElement)
              --depth;

            break;
          case XmlNodeType.Text or XmlNodeType.CDATA or XmlNodeType.Whitespace or XmlNodeType.SignificantWhitespace:
            if (current is not null)
              buffer.Append(reader.Value);

            break;
          case XmlNodeType.EndElement:
            if (depth == 3 && current is not null && child is not null) {
              Assign(current, child, buffer.ToString());
              child = null;
              buffer.Clear();
            } else if (depth == 2 && current is not null) {
              // The old form <data name="x">text</data> has no <value> element.
              if (current.Value is null && buffer.ToString().Trim() is { Length: > 0 } direct)
                current.Value = direct;

              current = null;
            }

            --depth;
            break;
        }
    } catch (XmlException e) {
      file.Error = e.Message;
    }

    return file;
  }

  private static void Assign(Entry entry, string child, string text) {
    if (child == "value")
      entry.Value = text;
    else
      entry.Comment = text;
  }

  /// <summary>What an entry becomes, or why it becomes nothing.</summary>
  private enum Kind { String, Bytes, None }

  private static Kind KindOf(Entry entry, out string? reason) {
    reason = null;
    if (entry.MimeType is not null) {
      if (entry.MimeType.IndexOf("bytearray", StringComparison.OrdinalIgnoreCase) >= 0)
        return Kind.Bytes;

      reason = "a serialized object is never deserialized";
      return Kind.None;
    }

    var type = TypeFullName(entry.TypeName);
    if (type is null or "System.String")
      return Kind.String;

    if (type == "System.Byte[]")
      return Kind.Bytes;

    reason = type == "System.Resources.ResXFileRef"
        ? "a file link is not embedded; embed the file in the .resx instead"
        : $"values of type '{type}' have no accessor";
    return Kind.None;
  }

  internal static string? TypeFullName(string? typeName) {
    if (typeName is null)
      return null;

    var depth = 0;
    for (var i = 0; i < typeName.Length; ++i)
      switch (typeName[i]) {
        case '[': ++depth; break;
        case ']': --depth; break;
        case ',' when depth == 0: return typeName.Substring(0, i).Trim();
      }

    return typeName.Trim();
  }

  private static string NamespaceOf(string root, string projectDir, string directory) {
    var parts = new List<string>();
    if (root.Length > 0)
      parts.Add(root);

    if (projectDir.Length > 0)
      foreach (var segment in Below(Segments(projectDir), Segments(directory)))
        parts.Add(Identifier(segment));

    return string.Join(".", parts);
  }

  private static string[] Segments(string path) => path.Replace('\\', '/').Split(['/'], StringSplitOptions.RemoveEmptyEntries);

  /// <summary>
  /// The folders of <paramref name="folder"/> below <paramref name="project"/>. The two may reach the same
  /// directory through different prefixes: the build resolves a symbolic link in the working directory
  /// (macOS's /var is /private/var) while ProjectDir keeps the link, so when the whole project path is no
  /// prefix the project's own trailing folders are looked up in the resx path instead.
  /// </summary>
  private static IEnumerable<string> Below(string[] project, string[] folder) {
    if (project.Length <= folder.Length && Matches(project, 0, folder, 0, project.Length))
      return folder.Skip(project.Length);

    var best = 0;
    var at = -1;
    for (var end = 1; end <= folder.Length; ++end) {
      var length = 0;
      while (length < project.Length && length < end && string.Equals(project[project.Length - 1 - length], folder[end - 1 - length], StringComparison.OrdinalIgnoreCase))
        ++length;
      if (length > best) {
        best = length;
        at = end;
      }
    }
    return best > 0 ? folder.Skip(at) : [];
  }

  private static bool Matches(string[] a, int aStart, string[] b, int bStart, int length) {
    for (var i = 0; i < length; ++i)
      if (!string.Equals(a[aStart + i], b[bStart + i], StringComparison.OrdinalIgnoreCase))
        return false;
    return true;
  }

  /// <summary>A key as a C# identifier: invalid characters become '_', a leading digit gets a '_', a keyword an '@'.</summary>
  private static string Identifier(string name) {
    var builder = new StringBuilder(name.Length + 1);
    foreach (var c in name)
      builder.Append(char.IsLetterOrDigit(c) || c == '_' ? c : '_');

    if (builder.Length == 0 || char.IsDigit(builder[0]))
      builder.Insert(0, '_');

    var text = builder.ToString();
    return SyntaxFacts.GetKeywordKind(text) != Microsoft.CodeAnalysis.CSharp.SyntaxKind.None ? "@" + text : text;
  }

  private static string Literal(string value) => SymbolDisplay.FormatLiteral(value, quote: true);

  private static string Emit(SourceProductionContext spc, string ns, string className, ResxFile neutral, List<ResxFile> cultures) {
    var fileName = System.IO.Path.GetFileName(neutral.Path);
    var strings = new List<(Entry Entry, string Member)>();
    var bytes = new List<(Entry Entry, string Member)>();
    var members = new HashSet<string>(StringComparer.Ordinal) { "Keys", "Images", "GetString", "Culture", "ResourceManager", "TypedResourceManager", "Lookup", "TableOf", "StringOf", "ObjectOf", "FallbacksOf", className };
    foreach (var entry in neutral.Entries) {
      var kind = KindOf(entry, out var reason);
      if (kind == Kind.None) {
        spc.ReportDiagnostic(Diagnostic.Create(_NotGenerated, Location.None, entry.Name, fileName, reason));
        continue;
      }

      var member = Identifier(entry.Name);
      if (members.Contains(member)) {
        var n = 2;
        while (members.Contains(member + "_" + n))
          ++n;

        member += "_" + n;
      }

      members.Add(member);
      if (member != entry.Name)
        spc.ReportDiagnostic(Diagnostic.Create(_Renamed, Location.None, entry.Name, fileName, member));

      (kind == Kind.String ? strings : bytes).Add((entry, member));
    }

    var sb = new StringBuilder();
    sb.AppendLine("// <auto-generated/>");
    sb.AppendLine("#nullable enable");
    if (ns.Length > 0)
      sb.Append("namespace ").Append(ns).AppendLine(";");

    sb.AppendLine();
    sb.Append("/// <summary>Typed access to the resources of <c>").Append(Xml(fileName)).Append("</c>");
    if (cultures.Count > 0)
      sb.Append(" and its cultures ").Append(Xml(string.Join(", ", cultures.Select(c => c.Culture))));

    sb.AppendLine(", in the language of <see cref=\"global::Hawkynt.NativeForms.Application.UICulture\"/>.</summary>");
    sb.AppendLine("[global::System.CodeDom.Compiler.GeneratedCode(\"NativeForms.Generators.ResxAccessorGenerator\", \"1.0\")]");
    sb.Append("internal static partial class ").Append(className).AppendLine(" {");

    // Keys.
    sb.AppendLine("  /// <summary>The resource keys, as constants.</summary>");
    sb.AppendLine("  public static class Keys {");
    foreach (var (entry, member) in strings.Concat(bytes))
      sb.Append("    /// <summary>The key of <see cref=\"").Append(member).Append("\"/>.</summary>\n    public const string ").Append(member).Append(" = ").Append(Literal(entry.Name)).AppendLine(";");

    sb.AppendLine("  }");
    sb.AppendLine();

    // The string tables: index i is strings[i]; null where a culture does not define the key.
    var cultureTables = new List<(string Culture, string Field)>();
    sb.Append("  private static readonly string[] _Neutral = [");
    sb.Append(string.Join(", ", strings.Select(s => Literal(s.Entry.Value ?? ""))));
    sb.AppendLine("];");
    foreach (var culture in cultures) {
      var field = "_" + Identifier(culture.Culture!.Replace('-', '_'));
      cultureTables.Add((culture.Culture!.ToLowerInvariant(), field));
      var map = new Dictionary<string, string>(StringComparer.Ordinal);
      foreach (var entry in culture.Entries)
        if (KindOf(entry, out _) == Kind.String && !map.ContainsKey(entry.Name))
          map[entry.Name] = entry.Value ?? "";

      sb.Append("  private static readonly string?[] ").Append(field).Append(" = [");
      sb.Append(string.Join(", ", strings.Select(s => map.TryGetValue(s.Entry.Name, out var v) ? Literal(v) : "null")));
      sb.AppendLine("];");
    }

    sb.AppendLine();
    sb.AppendLine("  private static string?[]? TableOf(string culture) => culture switch {");
    foreach (var (culture, field) in cultureTables)
      sb.Append("    ").Append(Literal(culture)).Append(" => ").Append(field).AppendLine(",");

    sb.AppendLine("    _ => null,");
    sb.AppendLine("  };");
    sb.AppendLine();
    sb.AppendLine("  private static string Lookup(int index) => Lookup(index, global::Hawkynt.NativeForms.Application.UICultureFallbacks);");
    sb.AppendLine();
    sb.AppendLine("  private static string Lookup(int index, global::System.ReadOnlySpan<string> cultures) {");
    sb.AppendLine("    foreach (var culture in cultures)");
    sb.AppendLine("      if (TableOf(culture) is { } table && table[index] is { } value)");
    sb.AppendLine("        return value;");
    sb.AppendLine();
    sb.AppendLine("    return _Neutral[index];");
    sb.AppendLine("  }");
    sb.AppendLine();

    for (var i = 0; i < strings.Count; ++i) {
      var (entry, member) = strings[i];
      sb.Append("  /// <summary>").Append(Xml(Summary(entry))).AppendLine("</summary>");
      sb.Append("  public static string ").Append(member).Append(" => Lookup(").Append(i).AppendLine(");");
      sb.AppendLine();
    }

    // GetString: the lookup by key, for code that holds the key as a string.
    sb.AppendLine("  /// <summary>The string with that key in the current UI culture, or <see langword=\"null\"/> when the key is not a string resource.</summary>");
    sb.AppendLine("  public static string? GetString(string key) => StringOf(key, global::Hawkynt.NativeForms.Application.UICultureFallbacks);");
    sb.AppendLine();
    sb.AppendLine("  private static string? StringOf(string key, global::System.ReadOnlySpan<string> cultures) => key switch {");
    for (var i = 0; i < strings.Count; ++i)
      sb.Append("    ").Append(Literal(strings[i].Entry.Name)).Append(" => Lookup(").Append(i).AppendLine(", cultures),");

    sb.AppendLine("    _ => null,");
    sb.AppendLine("  };");

    // Byte arrays: one static span per culture that defines the key, picked like the strings.
    for (var index = 0; index < bytes.Count; ++index) {
      var (entry, member) = bytes[index];
      var variants = new List<(string Culture, string Data)>();
      foreach (var culture in cultures) {
        var match = culture.Entries.FirstOrDefault(e => e.Name == entry.Name && KindOf(e, out _) == Kind.Bytes);
        if (match?.Value is not null && TryBase64(match.Value, out var data))
          variants.Add((culture.Culture!.ToLowerInvariant(), data));
      }

      if (!TryBase64(entry.Value ?? "", out var neutralData)) {
        spc.ReportDiagnostic(Diagnostic.Create(_NotGenerated, Location.None, entry.Name, fileName, "the base64 value is malformed"));
        neutralData = "";
      }

      sb.AppendLine();
      sb.Append("  /// <summary>").Append(Xml(Summary(entry))).AppendLine("</summary>");
      sb.Append("  public static global::System.ReadOnlySpan<byte> ").Append(member)
        .Append(" => Bytes").Append(index).AppendLine("(global::Hawkynt.NativeForms.Application.UICultureFallbacks);");
      sb.AppendLine();
      sb.Append("  private static global::System.ReadOnlySpan<byte> Bytes").Append(index).AppendLine("(global::System.ReadOnlySpan<string> cultures) {");
      if (variants.Count > 0) {
        sb.AppendLine("    foreach (var culture in cultures)");
        sb.AppendLine("      switch (culture) {");
        foreach (var (culture, data) in variants)
          sb.Append("        case ").Append(Literal(culture)).Append(": return new byte[] { ").Append(data).AppendLine(" };");

        sb.AppendLine("      }");
        sb.AppendLine();
      }

      sb.Append("    return new byte[] { ").Append(neutralData).AppendLine(" };");
      sb.AppendLine("  }");
    }

    EmitResourceManager(sb, strings.Count > 0, bytes);

    // Images: byte arrays decoded through the toolkit's decoder.
    var images = bytes.Where(b => IsImage(b.Entry)).ToList();
    if (images.Count > 0) {
      sb.AppendLine();
      sb.AppendLine("  /// <summary>The image resources, decoded into pixels (<see cref=\"global::Hawkynt.NativeForms.Drawing.ImageDecoder\"/>) on each read.</summary>");
      sb.AppendLine("  public static class Images {");
      foreach (var (entry, member) in images) {
        sb.Append("    /// <summary>").Append(Xml(Summary(entry))).AppendLine("</summary>");
        sb.Append("    public static global::Hawkynt.NativeForms.Drawing.DecodedImage ").Append(member)
          .Append(" => global::Hawkynt.NativeForms.Drawing.ImageDecoder.Decode(").Append(className).Append('.').Append(member).AppendLine(");");
      }

      sb.AppendLine("  }");
    }

    sb.AppendLine("}");
    return sb.ToString();
  }

  /// <summary>
  /// A <c>System.Resources.ResourceManager</c> over the generated tables, for code that reads the resources
  /// by name (<c>new ResourceManager("App.Strings", assembly)</c>, <c>Strings.ResourceManager.GetString(key)</c>).
  /// It overrides the lookups only, so no manifest resource, satellite assembly or reflection is involved;
  /// a <c>CultureInfo</c> argument picks the table by that culture's name and its parents.
  /// </summary>
  private static void EmitResourceManager(StringBuilder sb, bool hasStrings, List<(Entry Entry, string Member)> bytes) {
    sb.AppendLine();
    sb.AppendLine("  /// <summary>A <see cref=\"global::System.Resources.ResourceManager\"/> that reads these resources by key: strings as <see cref=\"string\"/>, byte resources as <see cref=\"byte\"/> arrays.</summary>");
    sb.AppendLine("  public static global::System.Resources.ResourceManager ResourceManager { get; } = new TypedResourceManager();");
    sb.AppendLine();
    sb.AppendLine("  private static string[] FallbacksOf(global::System.Globalization.CultureInfo culture) {");
    sb.AppendLine("    var list = new global::System.Collections.Generic.List<string>(3);");
    sb.AppendLine("    for (var name = culture.Name.ToLowerInvariant(); name.Length > 0; name = name.LastIndexOf('-') is var dash and > 0 ? name.Substring(0, dash) : \"\")");
    sb.AppendLine("      list.Add(name);");
    sb.AppendLine();
    sb.AppendLine("    return list.ToArray();");
    sb.AppendLine("  }");
    sb.AppendLine();
    sb.AppendLine("  private static object? ObjectOf(string key, global::System.ReadOnlySpan<string> cultures) {");
    if (hasStrings) {
      sb.AppendLine("    if (StringOf(key, cultures) is { } text)");
      sb.AppendLine("      return text;");
      sb.AppendLine();
    }

    sb.AppendLine("    return key switch {");
    for (var i = 0; i < bytes.Count; ++i)
      sb.Append("      ").Append(Literal(bytes[i].Entry.Name)).Append(" => Bytes").Append(i).AppendLine("(cultures).ToArray(),");

    sb.AppendLine("      _ => null,");
    sb.AppendLine("    };");
    sb.AppendLine("  }");
    sb.AppendLine();
    sb.AppendLine("  private sealed class TypedResourceManager : global::System.Resources.ResourceManager {");
    sb.AppendLine("    public override string? GetString(string name) => StringOf(name, global::Hawkynt.NativeForms.Application.UICultureFallbacks);");
    sb.AppendLine();
    sb.AppendLine("    public override string? GetString(string name, global::System.Globalization.CultureInfo? culture)");
    sb.AppendLine("        => StringOf(name, culture is null ? global::Hawkynt.NativeForms.Application.UICultureFallbacks : FallbacksOf(culture));");
    sb.AppendLine();
    sb.AppendLine("    public override object? GetObject(string name) => ObjectOf(name, global::Hawkynt.NativeForms.Application.UICultureFallbacks);");
    sb.AppendLine();
    sb.AppendLine("    public override object? GetObject(string name, global::System.Globalization.CultureInfo? culture)");
    sb.AppendLine("        => ObjectOf(name, culture is null ? global::Hawkynt.NativeForms.Application.UICultureFallbacks : FallbacksOf(culture));");
    sb.AppendLine("  }");
  }

  /// <summary>Whether a byte array is an image: by its declared type, or by its leading bytes.</summary>
  private static bool IsImage(Entry entry) {
    var type = TypeFullName(entry.TypeName);
    if (type is "System.Drawing.Bitmap" or "System.Drawing.Icon" or "System.Drawing.Image")
      return true;

    return TryBytes(entry.Value ?? "", out var data) && data.Length >= 4
        && ((data[0] == 0x89 && data[1] == 0x50 && data[2] == 0x4E && data[3] == 0x47)
            || (data[0] == 0x42 && data[1] == 0x4D)
            || (data[0] == 0xFF && data[1] == 0xD8 && data[2] == 0xFF)
            || (data[0] == 0 && data[1] == 0 && data[2] == 1 && data[3] == 0)
            || (data[0] == (byte)'G' && data[1] == (byte)'I' && data[2] == (byte)'F'));
  }

  private static bool TryBytes(string base64, out byte[] data) {
    try {
      data = Convert.FromBase64String(base64);
      return true;
    } catch (FormatException) {
      data = [];
      return false;
    }
  }

  private static bool TryBase64(string base64, out string literal) {
    if (!TryBytes(base64, out var data)) {
      literal = "";
      return false;
    }

    var builder = new StringBuilder(data.Length * 5);
    for (var i = 0; i < data.Length; ++i) {
      if (i > 0)
        builder.Append(i % 32 == 0 ? ",\n        " : ", ");

      builder.Append("0x").Append(data[i].ToString("X2"));
    }

    literal = builder.ToString();
    return true;
  }

  private static string Summary(Entry entry) {
    if (!string.IsNullOrEmpty(entry.Comment))
      return entry.Comment!;

    if (KindOf(entry, out _) == Kind.String) {
      var value = (entry.Value ?? "").Replace("\r", " ").Replace("\n", " ");
      return value.Length > 120 ? "Neutral: " + value.Substring(0, 117) + "..." : "Neutral: " + value;
    }

    return "The bytes of resource " + entry.Name + ".";
  }

  private static string Xml(string text) => text.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");
}
