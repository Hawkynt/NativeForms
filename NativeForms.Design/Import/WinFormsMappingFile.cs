using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis.CSharp;

namespace Hawkynt.NativeForms.Design;

/// <summary>One problem in a mapping file: where it is and what is wrong.</summary>
/// <param name="File">The mapping file.</param>
/// <param name="Line">The line, from 1; 0 when the problem is the file as a whole.</param>
/// <param name="Column">The column, from 1; 0 when not known.</param>
/// <param name="Message">What is wrong.</param>
public sealed record WinFormsMappingError(string File, int Line, int Column, string Message) {
  /// <summary>The error as a compiler writes one: <c>file(line,column): message</c>.</summary>
  public override string ToString() => this.Line <= 0
    ? $"{this.File}: {this.Message}"
    : string.Create(CultureInfo.InvariantCulture, $"{this.File}({this.Line},{Math.Max(1, this.Column)}): {this.Message}");
}

/// <summary>A mapping file that does not match the format; <see cref="Errors"/> lists every problem with its line.</summary>
public sealed class WinFormsMappingException : FormatException {
  /// <summary>Creates the exception for the given problems.</summary>
  public WinFormsMappingException(IReadOnlyList<WinFormsMappingError> errors)
    : base("Invalid WinForms mapping file:" + Environment.NewLine + string.Join(Environment.NewLine, errors ?? []))
    => this.Errors = errors ?? [];

  /// <summary>Creates the exception without problems.</summary>
  public WinFormsMappingException() : this([]) { }

  /// <summary>Creates the exception with a message.</summary>
  public WinFormsMappingException(string message) : base(message) => this.Errors = [];

  /// <summary>Creates the exception with a message and its cause.</summary>
  public WinFormsMappingException(string message, Exception innerException) : base(message, innerException) => this.Errors = [];

  /// <summary>Every problem, in file order.</summary>
  public IReadOnlyList<WinFormsMappingError> Errors { get; }
}

/// <summary>
/// An external WinForms mapping file (#473): the same vocabulary as the compiled <see cref="WinFormsMapping"/>
/// table (types, members of every tier with their translation templates, enum maps, fallbacks), plus the
/// suite it describes and the packages a converted project swaps. The format is JSON, documented in
/// <c>docs/winforms-import-mapping-files.md</c>; comments and trailing commas are allowed. Reading never runs
/// code: a translation rule is a template the importer fills in, checked here for its placeholders and syntax.
/// </summary>
public sealed partial class WinFormsMappingFile {
  /// <summary>The format version this reader understands.</summary>
  public const int FormatVersion = 1;

  private WinFormsMappingFile(string path, WinFormsSuite suite, IReadOnlyList<TypeEntry> types, IReadOnlyList<WinFormsEnumMap> enums) {
    this.Path = path;
    this.Suite = suite;
    this.Entries = types;
    this.Enums = enums;
  }

  /// <summary>The file's path, as given.</summary>
  public string Path { get; }

  /// <summary>The suite the file describes: name, version, namespaces and packages.</summary>
  public WinFormsSuite Suite { get; }

  /// <summary>The types the file lists, as written; <see cref="WinFormsTypeMap.Origin"/> names the line.</summary>
  public IReadOnlyList<WinFormsTypeMap> Types => [.. this.Entries.Select(static e => e.Map)];

  /// <summary>The enums the file lists.</summary>
  public IReadOnlyList<WinFormsEnumMap> Enums { get; }

  internal IReadOnlyList<TypeEntry> Entries { get; }

  /// <summary>A type as a file lists it, with the settings it states (which override an earlier entry).</summary>
  internal sealed record TypeEntry(WinFormsTypeMap Map, IReadOnlySet<string> Given);

  /// <summary>Reads a mapping file from disk.</summary>
  /// <exception cref="WinFormsMappingException">The file does not match the format.</exception>
  public static WinFormsMappingFile Load(string path) {
    ArgumentNullException.ThrowIfNull(path);
    string text;
    try {
      text = File.ReadAllText(path);
    } catch (IOException e) {
      throw new WinFormsMappingException([new(path, 0, 0, e.Message)]);
    }

    return Parse(text, path);
  }

  /// <summary>Reads a mapping file's text.</summary>
  /// <param name="json">The file's text.</param>
  /// <param name="path">The file's name, for the errors and <see cref="WinFormsTypeMap.Origin"/>.</param>
  /// <exception cref="WinFormsMappingException">The text does not match the format; every problem is listed with its line.</exception>
  public static WinFormsMappingFile Parse(string json, string path) {
    ArgumentNullException.ThrowIfNull(json);
    ArgumentNullException.ThrowIfNull(path);
    var reader = new Reader(path);
    var root = JsonTree.Parse(json, path, reader.Errors);
    var file = root is null ? null : reader.File(root);
    if (reader.Errors.Count > 0 || file is null)
      throw new WinFormsMappingException(reader.Errors);

    return file;
  }

  /// <summary>
  /// The mapping with these files laid over it, each later one taking precedence: a type a file lists again
  /// keeps what that file does not state, its members are replaced one by one, an enum's members likewise.
  /// </summary>
  /// <exception cref="WinFormsMappingException">A type names a base no table lists.</exception>
  public static WinFormsMapping Merge(WinFormsMapping mapping, IEnumerable<WinFormsMappingFile> files) {
    ArgumentNullException.ThrowIfNull(mapping);
    ArgumentNullException.ThrowIfNull(files);
    var order = new List<string>();
    var types = new Dictionary<string, WinFormsTypeMap>(StringComparer.Ordinal);
    foreach (var t in mapping.Types) {
      order.Add(t.Source);
      types[t.Source] = t;
    }

    var enumOrder = new List<string>();
    var enums = new Dictionary<string, WinFormsEnumMap>(StringComparer.Ordinal);
    foreach (var e in mapping.Enums) {
      enumOrder.Add(e.Source);
      enums[e.Source] = e;
    }

    var suites = new List<WinFormsSuite>(mapping.Suites);
    foreach (var file in files) {
      suites.Add(file.Suite);
      foreach (var (map, given) in file.Entries) {
        if (!types.TryGetValue(map.Source, out var existing)) {
          order.Add(map.Source);
          types[map.Source] = map;
          continue;
        }

        types[map.Source] = existing with {
          Base = given.Contains("base") ? map.Base : existing.Base,
          Target = given.Contains("target") ? map.Target : existing.Target,
          Fallback = given.Contains("fallback") || given.Contains("target") ? map.Fallback : existing.Fallback,
          Note = given.Contains("note") ? map.Note : existing.Note,
          IsBase = given.Contains("isBase") ? map.IsBase : existing.IsBase,
          InheritsMembers = given.Contains("inheritsMembers") ? map.InheritsMembers : existing.InheritsMembers,
          Properties = Overlay(existing.Properties, map.Properties),
          Events = Overlay(existing.Events, map.Events),
          Methods = Overlay(existing.Methods, map.Methods),
          Origin = map.Origin,
        };
      }

      foreach (var e in file.Enums) {
        if (!enums.TryGetValue(e.Source, out var existing)) {
          enumOrder.Add(e.Source);
          enums[e.Source] = e;
          continue;
        }

        var members = existing.Members.ToList();
        foreach (var pair in e.Members) {
          var index = members.FindIndex(m => m.Key == pair.Key);
          if (index < 0)
            members.Add(pair);
          else
            members[index] = pair;
        }

        enums[e.Source] = new(e.Source, e.Target, members);
      }
    }

    // A file may state only what it changes about a type listed before, so a type is complete only now.
    var errors = new List<WinFormsMappingError>();
    foreach (var source in order) {
      if (types[source] is not { Origin: { } origin } type)
        continue;
      if (type.Base is { } @base && !types.ContainsKey(@base))
        errors.Add(Located(origin, $"{source}: the base {@base} has no entry, neither built in nor in a mapping file."));
      if (type is { Target: null, IsBase: false, Fallback: WinFormsFallback.None })
        errors.Add(Located(origin, $"{source} has no target, so it needs a fallback (placeholder, conditionalCode or shim) and a note why."));
      else if (type is { Target: null, IsBase: false } && string.IsNullOrWhiteSpace(type.Note))
        errors.Add(Located(origin, $"{source} has no target, so it needs a note why."));
    }
    if (errors.Count > 0)
      throw new WinFormsMappingException(errors);

    return new(mapping.Version, order.Select(s => types[s]), enumOrder.Select(s => enums[s]), suites);
  }

  private static IReadOnlyList<WinFormsMemberMap> Overlay(IReadOnlyList<WinFormsMemberMap> existing, IReadOnlyList<WinFormsMemberMap> later) {
    if (later.Count == 0)
      return existing;

    var result = existing.ToList();
    foreach (var m in later) {
      var index = result.FindIndex(x => x.Source == m.Source);
      if (index < 0)
        result.Add(m);
      else
        result[index] = m;
    }

    return result;
  }

  /// <summary>An error at an origin written <c>file(line)</c>.</summary>
  private static WinFormsMappingError Located(string origin, string message) {
    var open = origin.LastIndexOf('(');
    return open > 0 && origin.EndsWith(')') && int.TryParse(origin[(open + 1)..^1], NumberStyles.None, CultureInfo.InvariantCulture, out var line)
      ? new(origin[..open], line, 0, message)
      : new(origin, 0, 0, message);
  }

  #region Reading

  /// <summary>The settings of a file, a type, a member and a rule; docs/schemas/winforms-mapping.schema.json lists the same.</summary>
  internal static readonly string[] FileKeys = ["$schema", "format", "name", "description", "version", "namespaces", "packages", "port", "types", "enums"],
    TypeKeys = ["source", "base", "target", "fallback", "note", "isBase", "inheritsMembers", "properties", "events", "methods"],
    MemberKeys = ["source", "kind", "target", "conversion", "args", "type", "note", "fallback", "rule", "default", "defaultWhen"],
    RuleKeys = ["set", "get", "event", "args", "call", "structure"],
    PackagesKeys = ["remove", "add"], PackageKeys = ["id", "version"], EnumKeys = ["source", "target", "members"];

  /// <summary>
  /// The conversions a file names, each a converter built into the import: the name is all a file says,
  /// the import's code does the converting. The schema lists the same names in the same order.
  /// </summary>
  internal static readonly (string Name, WinFormsConversion Conversion)[] Conversions = [
    ("enum", WinFormsConversion.Enum), ("font", WinFormsConversion.Font), ("image", WinFormsConversion.Image),
    ("cursor", WinFormsConversion.Cursor), ("uri", WinFormsConversion.Uri), ("eventArgs", WinFormsConversion.EventArgs),
    ("shortcut", WinFormsConversion.Shortcut),
  ];

  private static readonly string ConversionList = string.Join(", ", Conversions[..^1].Select(c => c.Name)) + " or " + Conversions[^1].Name;

  private static string Name(WinFormsConversion conversion) => Array.Find(Conversions, c => c.Conversion == conversion).Name;

  /// <summary>Turns the JSON tree into the mapping's records, collecting every problem.</summary>
  private sealed class Reader(string path) {
    public List<WinFormsMappingError> Errors { get; } = [];

    private static readonly string[] _fileKeys = FileKeys, _typeKeys = TypeKeys, _memberKeys = MemberKeys, _ruleKeys = RuleKeys;

    public WinFormsMappingFile? File(JsonTree root) {
      if (!this.Object(root, "The file", _fileKeys))
        return null;

      if (root.Member("format") is not { } format)
        this.Error(root, "format is required; this reader understands format " + FormatVersion.ToString(CultureInfo.InvariantCulture) + ".");
      else if (this.Integer(format, "format") is { } f && f != FormatVersion)
        this.Error(format, $"format {f.ToString(CultureInfo.InvariantCulture)} is not supported; this reader understands format {FormatVersion.ToString(CultureInfo.InvariantCulture)}.");

      var name = this.RequiredString(root, "name");
      var version = root.Member("version") is { } v ? this.Integer(v, "version") : null;
      if (root.Member("version") is null)
        this.Error(root, "version is required: the file's own version, raised whenever a mapping in it changes meaning.");
      else if (version is < 1)
        this.Error(root.Member("version")!, "version must be at least 1.");

      var types = new List<TypeEntry>();
      var seen = new Dictionary<string, int>(StringComparer.Ordinal);
      if (root.Member("types") is { } typeList && this.Array(typeList, "types"))
        foreach (var item in typeList.Items!)
          if (this.Type(item) is { } entry) {
            if (seen.TryGetValue(entry.Map.Source, out var first))
              this.Error(item, $"{entry.Map.Source} is listed twice in this file (first on line {first.ToString(CultureInfo.InvariantCulture)}).");
            else {
              seen[entry.Map.Source] = item.Line;
              types.Add(entry);
            }
          }

      var enums = new List<WinFormsEnumMap>();
      var seenEnums = new Dictionary<string, int>(StringComparer.Ordinal);
      if (root.Member("enums") is { } enumList && this.Array(enumList, "enums"))
        foreach (var item in enumList.Items!)
          if (this.Enum(item) is { } e) {
            if (seenEnums.TryGetValue(e.Source, out var first))
              this.Error(item, $"{e.Source} is listed twice in this file (first on line {first.ToString(CultureInfo.InvariantCulture)}).");
            else {
              seenEnums[e.Source] = item.Line;
              enums.Add(e);
            }
          }

      List<string> namespaces = [];
      if (root.Member("namespaces") is { } nsList && this.Array(nsList, "namespaces"))
        foreach (var item in nsList.Items!)
          if (this.String(item, "namespaces[]") is { } ns) {
            if (!IsMemberPath(ns))
              this.Error(item, $"'{ns}' is not a namespace name.");
            else
              namespaces.Add(ns);
          }
      if (root.Member("namespaces") is null)
        namespaces = [.. types.Select(t => Namespace(t.Map.Source)).Concat(enums.Select(e => Namespace(e.Source)))
          .Where(n => n.Length > 0 && !WinFormsMapping.IsFramework(n + ".X")).Distinct(StringComparer.Ordinal)];

      List<string> remove = [];
      List<WinFormsPackage> add = [];
      if (root.Member("packages") is { } packages && this.Object(packages, "packages", PackagesKeys)) {
        if (packages.Member("remove") is { } r && this.Array(r, "packages.remove"))
          foreach (var item in r.Items!)
            if (this.String(item, "packages.remove[]") is { } id)
              remove.Add(id);
        if (packages.Member("add") is { } a && this.Array(a, "packages.add"))
          foreach (var item in a.Items!)
            if (this.Object(item, "A package", PackageKeys) && this.RequiredString(item, "id") is { } id && this.RequiredString(item, "version") is { } ver)
              add.Add(new(id, ver));
      }

      var port = root.Member("port") is { } portNode ? this.String(portNode, "port") : null;
      if (port is not null && WinFormsPort.Find(port) is null)
        this.Error(root.Member("port")!, $"'{port}' is not a port the toolkit ships; known: {string.Join(", ", WinFormsPort.All.Select(p => p.Package))}.");

      if (name is null || version is null || this.Errors.Count > 0)
        return null;

      var suite = new WinFormsSuite(name, version.Value, namespaces) { RemovePackages = remove, AddPackages = add, Port = port, Origin = path };
      return new(path, suite, types, enums);
    }

    private TypeEntry? Type(JsonTree node) {
      if (!this.Object(node, "A type", _typeKeys))
        return null;

      var source = this.RequiredString(node, "source");
      if (source is not null && !IsDottedName(source)) {
        this.Error(node.Member("source")!, $"'{source}' is not a full type name (Namespace.Type).");
        source = null;
      }

      var given = new HashSet<string>(node.Members!.Select(static m => m.Key), StringComparer.Ordinal);
      var @base = this.OptionalString(node, "base");
      if (@base is not null && !IsDottedName(@base))
        this.Error(node.Member("base")!, $"'{@base}' is not a full type name (Namespace.Type).");
      var target = this.OptionalString(node, "target");
      if (target is not null && !IsDottedName(target) && !CodeNames.IsValid(target))
        this.Error(node.Member("target")!, $"'{target}' is not a type name.");
      var note = this.OptionalString(node, "note");
      var isBase = this.OptionalBool(node, "isBase") ?? false;
      var inherits = this.OptionalBool(node, "inheritsMembers") ?? true;
      var fallback = node.Member("fallback") is { } fb ? this.Fallback(fb) : WinFormsFallback.None;
      if (target is not null && fallback != WinFormsFallback.None)
        this.Error(node.Member("fallback")!, "A type with a target has no fallback; the fallback is for a type NativeForms lacks.");

      var properties = this.Members(node, "properties", MemberSort.Property, source);
      var events = this.Members(node, "events", MemberSort.Event, source);
      var methods = this.Members(node, "methods", MemberSort.Method, source);
      if (source is null)
        return null;

      var map = new WinFormsTypeMap(source, @base, target) {
        Fallback = fallback, Note = note, IsBase = isBase, InheritsMembers = inherits,
        Properties = properties, Events = events, Methods = methods,
        Origin = string.Create(CultureInfo.InvariantCulture, $"{path}({node.Line})"),
      };
      return new(map, given);
    }

    private enum MemberSort { Property, Event, Method }

    private List<WinFormsMemberMap> Members(JsonTree type, string key, MemberSort sort, string? owner) {
      var result = new List<WinFormsMemberMap>();
      if (type.Member(key) is not { } list || !this.Array(list, key))
        return result;

      var seen = new Dictionary<string, int>(StringComparer.Ordinal);
      foreach (var item in list.Items!) {
        if (this.Member(item, sort, owner) is not { } member)
          continue;
        if (seen.TryGetValue(member.Source, out var first))
          this.Error(item, $"{owner}.{member.Source} is listed twice under {key} (first on line {first.ToString(CultureInfo.InvariantCulture)}).");
        else {
          seen[member.Source] = item.Line;
          result.Add(member);
        }
      }

      return result;
    }

    private WinFormsMemberMap? Member(JsonTree node, MemberSort sort, string? owner) {
      if (node.Kind == JsonTokenType.String) {
        var name = node.Text!;
        if (!IsMemberPath(name)) {
          this.Error(node, $"'{name}' is not a member name.");
          return null;
        }

        return new(name, WinFormsMemberKind.Same, name);
      }

      if (!this.Object(node, "A member (a name, or an object with source and kind)", _memberKeys))
        return null;

      var source = this.RequiredString(node, "source");
      if (source is not null && !IsMemberPath(source)) {
        this.Error(node.Member("source")!, $"'{source}' is not a member name.");
        source = null;
      }

      var kindNode = node.Member("kind");
      WinFormsMemberKind? kind = null;
      if (kindNode is null)
        this.Error(node, "kind is required: same, rename, convert, translate, compat, drop or unsupported.");
      else if (this.String(kindNode, "kind") is { } k)
        kind = k switch {
          "same" => WinFormsMemberKind.Same,
          "rename" => WinFormsMemberKind.Rename,
          "convert" => WinFormsMemberKind.Convert,
          "translate" => WinFormsMemberKind.Translate,
          "compat" => WinFormsMemberKind.Compat,
          "drop" => WinFormsMemberKind.Drop,
          "unsupported" => WinFormsMemberKind.Unsupported,
          _ => this.Error<WinFormsMemberKind?>(kindNode, $"'{k}' is no kind; use same, rename, convert, translate, compat, drop or unsupported."),
        };

      var target = this.OptionalString(node, "target");
      if (target is not null && !IsMemberPath(target))
        this.Error(node.Member("target")!, $"'{target}' is not a member name.");
      var note = this.OptionalString(node, "note");
      var args = this.OptionalString(node, "args");
      var conversion = WinFormsConversion.None;
      if (node.Member("conversion") is { } c && this.String(c, "conversion") is { } cv)
        conversion = System.Array.FindIndex(Conversions, x => x.Name == cv) is var index and >= 0
          ? Conversions[index].Conversion
          : this.Error<WinFormsConversion>(c, $"'{cv}' is no conversion; use {ConversionList}.");
      var fallback = node.Member("fallback") is { } fb ? this.Fallback(fb) : WinFormsFallback.None;
      var rule = node.Member("rule") is { } r ? this.Rule(r, sort, owner, source) : null;
      var type = this.OptionalString(node, "type");
      var winFormsDefault = this.OptionalString(node, "default");
      List<string> when = [];
      if (node.Member("defaultWhen") is { } w && this.Array(w, "defaultWhen"))
        foreach (var item in w.Items!)
          if (this.String(item, "defaultWhen[]") is { } member)
            when.Add(member);
      if (when.Count > 0 && winFormsDefault is null)
        this.Error(node.Member("defaultWhen")!, $"{source}: defaultWhen goes with a default.");
      if (type is not null && SyntaxFactory.ParseTypeName(sort == MemberSort.Method ? "System.Action<" + type + ">" : type) is var parsedType
          && (parsedType.ContainsDiagnostics || parsedType.FullSpan.Length != (sort == MemberSort.Method ? type.Length + 15 : type.Length)) && type.Length > 0)
        this.Error(node.Member("type")!, $"type: '{type}' is not {(sort == MemberSort.Method ? "a list of C# types" : "a C# type")}.");
      if (source is null || kind is null)
        return null;

      var where = node;
      switch (kind.Value) {
        case WinFormsMemberKind.Same:
          if (target is not null && target != source)
            this.Error(node.Member("target")!, $"{source}: a same mapping keeps the name; use rename for {target}.");
          target = source;
          break;
        case WinFormsMemberKind.Rename:
          if (target is null)
            this.Error(where, $"{source}: a rename needs a target.");
          if (conversion is not (WinFormsConversion.None or WinFormsConversion.Enum or WinFormsConversion.EventArgs))
            this.Error(node.Member("conversion")!, $"{source}: a rename converts an enum or an event's arguments only; use convert for {conversion.ToString().ToLowerInvariant()}.");
          break;
        case WinFormsMemberKind.Convert:
          if (conversion == WinFormsConversion.None)
            this.Error(where, $"{source}: a convert mapping needs its conversion ({ConversionList}).");
          target ??= source;
          break;
        case WinFormsMemberKind.Translate:
          if (rule is null && node.Member("rule") is null)
            this.Error(where, $"{source}: a translate mapping needs a rule.");
          if (target is not null)
            this.Error(node.Member("target")!, $"{source}: a translate mapping names its code in the rule, not as a target.");
          if (conversion != WinFormsConversion.None)
            this.Error(node.Member("conversion")!, $"{source}: a translate mapping converts in its rule.");
          break;
        case WinFormsMemberKind.Compat:
          target ??= source;
          break;
        case WinFormsMemberKind.Drop or WinFormsMemberKind.Unsupported:
          if (target is not null)
            this.Error(node.Member("target")!, $"{source}: a {Name(kind.Value)} mapping has no target.");
          if (string.IsNullOrWhiteSpace(note))
            this.Error(where, $"{source}: a {Name(kind.Value)} mapping needs a note why.");
          break;
      }

      if (kind != WinFormsMemberKind.Translate && node.Member("rule") is { } extra)
        this.Error(extra, $"{source}: only a translate mapping has a rule.");
      if (kind == WinFormsMemberKind.Unsupported && fallback == WinFormsFallback.None)
        this.Error(where, $"{source}: an unsupported mapping needs a fallback (placeholder, conditionalCode or shim).");
      if (kind != WinFormsMemberKind.Unsupported && node.Member("fallback") is { } wrongFallback)
        this.Error(wrongFallback, $"{source}: only an unsupported mapping has a fallback.");
      if (conversion == WinFormsConversion.EventArgs && args is null)
        this.Error(where, $"{source}: an eventArgs conversion needs args, the argument type the NativeForms handler takes.");
      if (conversion != WinFormsConversion.EventArgs && node.Member("args") is { } wrongArgs)
        this.Error(wrongArgs, $"{source}: args go with an eventArgs conversion.");
      if (kind is WinFormsMemberKind.Same or WinFormsMemberKind.Compat or WinFormsMemberKind.Drop or WinFormsMemberKind.Unsupported
          && node.Member("conversion") is { } wrongConversion)
        this.Error(wrongConversion, $"{source}: a {Name(kind.Value)} mapping has no conversion.");

      return new(source, kind.Value, target, conversion, note, fallback, args, rule) { SourceType = type, WinFormsDefault = winFormsDefault, WinFormsDefaultWhen = [.. when] };
    }

    private WinFormsTranslation? Rule(JsonTree node, MemberSort sort, string? owner, string? member) {
      if (!this.Object(node, "A rule", _ruleKeys))
        return null;

      // A member the conversion of the controls .NET removed rewrites from the whole form (WinFormsLegacy, #468):
      // the rule says what it does, the import's code does it. A file can restate or reword it, not invent one.
      if (node.Member("structure") is { } structureNode) {
        var structure = this.String(structureNode, "structure");
        if (owner is not null && !WinFormsLegacy.Restructures(owner))
          this.Error(structureNode, $"{owner}.{member}: structure refers to the built-in conversion of the controls .NET removed; {owner} is none of them.");
        foreach (var key in new[] { "set", "get", "event", "args", "call" })
          if (node.Member(key) is { } wrong)
            this.Error(wrong, $"A structure rule has no template; the built-in conversion writes the code, not {key}.");
        return structure is null ? null : new() { Structure = structure };
      }

      var set = this.Template(node, "set", ["target", "value", "value.N"], statements: true);
      var get = this.Template(node, "get", ["target"], statements: false);
      var args = this.Template(node, "args", ["target", "sender", "e"], statements: false);
      var call = this.Template(node, "call", ["target", "N"], statements: true);
      var @event = this.OptionalString(node, "event");
      if (@event is not null && !CodeNames.IsValid(@event))
        this.Error(node.Member("event")!, $"'{@event}' is not an event name.");

      switch (sort) {
        case MemberSort.Property:
          if (set is null && get is null && node.Member("set") is null && node.Member("get") is null)
            this.Error(node, "A property rule needs set or get.");
          foreach (var key in new[] { "event", "args", "call" })
            if (node.Member(key) is { } wrong)
              this.Error(wrong, $"A property rule has only set and get, not {key}.");
          break;
        case MemberSort.Event:
          if (@event is null && node.Member("event") is null)
            this.Error(node, "An event rule needs event: the toolkit event the handler is subscribed to.");
          foreach (var key in new[] { "set", "get", "call" })
            if (node.Member(key) is { } wrong)
              this.Error(wrong, $"An event rule has only event and args, not {key}.");
          break;
        case MemberSort.Method:
          if (call is null && node.Member("call") is null)
            this.Error(node, "A method rule needs call.");
          foreach (var key in new[] { "set", "get", "event", "args" })
            if (node.Member(key) is { } wrong)
              this.Error(wrong, $"A method rule has only call, not {key}.");
          break;
      }

      return new() { Set = set, Get = get, Event = @event, Args = args, Call = call };
    }

    /// <summary>A template part: only the placeholders its use knows, and C# once they are filled in.</summary>
    private string? Template(JsonTree rule, string key, string[] placeholders, bool statements) {
      if (rule.Member(key) is not { } node || this.String(node, key) is not { } template)
        return null;

      var ok = true;
      foreach (Match m in Braced().Matches(template)) {
        var name = m.Groups[1].Value;
        var known = placeholders.Contains(name)
          || char.IsAsciiDigit(name[0]) && name.All(char.IsAsciiDigit) && placeholders.Contains("N")
          || name.StartsWith("value.", StringComparison.Ordinal) && name.Length > 6 && name[6..].All(char.IsAsciiDigit) && placeholders.Contains("value.N");
        if (!known) {
          this.Error(node, $"{key}: {{{name}}} is no placeholder here; use {string.Join(", ", placeholders.Select(p => "{" + p + "}"))}.");
          ok = false;
        }
      }

      if (!ok)
        return null;

      var code = Braced().Replace(template, static m => "__" + m.Groups[1].Value.Replace('.', '_'));
      var parsed = statements
        ? (Microsoft.CodeAnalysis.SyntaxNode)SyntaxFactory.ParseStatement("{" + code + "}")
        : SyntaxFactory.ParseExpression(code);
      var problem = parsed.GetDiagnostics().FirstOrDefault(d => d.Severity == Microsoft.CodeAnalysis.DiagnosticSeverity.Error);
      if (problem is not null || !statements && parsed.FullSpan.Length != code.Length) {
        this.Error(node, $"{key}: not C# {(statements ? "statements, each ending in ;" : "an expression")}{(problem is null ? "" : " (" + problem.GetMessage(CultureInfo.InvariantCulture) + ")")}.");
        return null;
      }

      return template;
    }

    private WinFormsEnumMap? Enum(JsonTree node) {
      if (!this.Object(node, "An enum", EnumKeys))
        return null;

      var source = this.RequiredString(node, "source");
      var target = this.RequiredString(node, "target");
      if (source is not null && !IsDottedName(source))
        this.Error(node.Member("source")!, $"'{source}' is not a full enum name (Namespace.Enum).");
      if (target is not null && !IsDottedName(target))
        this.Error(node.Member("target")!, $"'{target}' is not a full enum name (Hawkynt.NativeForms.Enum).");
      var members = new List<KeyValuePair<string, string?>>();
      if (node.Member("members") is not { } list)
        this.Error(node, "members is required: each member and its toolkit member, or null when there is none.");
      else if (this.Object(list, "members", null)) {
        foreach (var (name, line, column, value) in list.Members!) {
          if (!CodeNames.IsValid(name))
            this.Errors.Add(new(path, line, column, $"'{name}' is not an enum member name."));
          if (value.Kind == JsonTokenType.Null)
            members.Add(new(name, null));
          else if (this.String(value, name) is { } to) {
            if (!CodeNames.IsValid(to))
              this.Error(value, $"'{to}' is not an enum member name.");
            members.Add(new(name, to));
          }
        }

        if (members.Count == 0)
          this.Error(list, "members lists no member.");
      }

      return source is null || target is null ? null : new(source, target, members);
    }

    private WinFormsFallback Fallback(JsonTree node) => this.String(node, "fallback") switch {
      null => WinFormsFallback.None,
      "placeholder" => WinFormsFallback.Placeholder,
      "conditionalCode" => WinFormsFallback.ConditionalCode,
      "shim" => WinFormsFallback.Shim,
      var other => this.Error<WinFormsFallback>(node, $"'{other}' is no fallback; use placeholder, conditionalCode or shim."),
    };

    private bool Object(JsonTree node, string what, params string[]? keys) {
      if (node.Kind != JsonTokenType.StartObject) {
        this.Error(node, $"{what} must be an object, not {Describe(node)}.");
        return false;
      }

      if (keys is not null)
        foreach (var (name, line, column, _) in node.Members!)
          if (!keys.Contains(name))
            this.Errors.Add(new(path, line, column, $"'{name}' is not a setting here; use {string.Join(", ", keys.Where(k => k != "$schema"))}."));
      return true;
    }

    private bool Array(JsonTree node, string what) {
      if (node.Kind == JsonTokenType.StartArray)
        return true;

      this.Error(node, $"{what} must be an array, not {Describe(node)}.");
      return false;
    }

    private string? String(JsonTree node, string what) {
      if (node.Kind == JsonTokenType.String)
        return node.Text;

      this.Error(node, $"{what} must be a string, not {Describe(node)}.");
      return null;
    }

    private string? RequiredString(JsonTree node, string key) {
      if (node.Member(key) is { } value) {
        var text = this.String(value, key);
        return text is { Length: 0 } ? this.Error<string?>(value, $"{key} must not be empty.") : text;
      }

      this.Error(node, $"{key} is required.");
      return null;
    }

    private string? OptionalString(JsonTree node, string key)
      => node.Member(key) is { } value ? value.Kind == JsonTokenType.Null ? null : this.String(value, key) : null;

    private bool? OptionalBool(JsonTree node, string key) {
      if (node.Member(key) is not { } value)
        return null;
      if (value.Kind is JsonTokenType.True or JsonTokenType.False)
        return value.Kind == JsonTokenType.True;

      this.Error(value, $"{key} must be true or false, not {Describe(value)}.");
      return null;
    }

    private int? Integer(JsonTree node, string what) {
      if (node.Kind == JsonTokenType.Number && int.TryParse(node.Text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var value))
        return value;

      this.Error(node, $"{what} must be a whole number, not {Describe(node)}.");
      return null;
    }

    private void Error(JsonTree node, string message) => this.Errors.Add(new(path, node.Line, node.Column, message));

    private T Error<T>(JsonTree node, string message) {
      this.Error(node, message);
      return default!;
    }

    private static string Describe(JsonTree node) => node.Kind switch {
      JsonTokenType.StartObject => "an object",
      JsonTokenType.StartArray => "an array",
      JsonTokenType.String => $"the string \"{node.Text}\"",
      JsonTokenType.Number => "the number " + node.Text,
      JsonTokenType.True or JsonTokenType.False => "a boolean",
      _ => "null",
    };

    private static string Name(WinFormsMemberKind kind) => kind.ToString().ToLowerInvariant();
  }

  /// <summary>A placeholder as the translation templates write it: <c>{target}</c>, <c>{value.0}</c>, <c>{1}</c>.</summary>
  [GeneratedRegex(@"\{([A-Za-z_][A-Za-z0-9_]*(?:\.[0-9]+)?|[0-9]+)\}", RegexOptions.CultureInvariant)]
  private static partial Regex Braced();

  private static bool IsDottedName(string name) => name.Contains('.', StringComparison.Ordinal) && name.Split('.').All(CodeNames.IsValid);

  private static bool IsMemberPath(string name) => name.Split('.').All(CodeNames.IsValid);

  private static string Namespace(string type) => type.LastIndexOf('.') is var i and > 0 ? type[..i] : "";

  #endregion

  #region Writing

  /// <summary>
  /// A mapping written in the file format: its types and enums, as a file named <paramref name="name"/> at
  /// <paramref name="version"/>. Reading the text back gives the same table, so the built-in table can be
  /// expressed as a file too.
  /// </summary>
  public static string Write(WinFormsMapping mapping, string name, int version) {
    ArgumentNullException.ThrowIfNull(mapping);
    ArgumentNullException.ThrowIfNull(name);
    using var stream = new MemoryStream();
    using (var json = new Utf8JsonWriter(stream, new() { Indented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping })) {
      json.WriteStartObject();
      json.WriteNumber("format", FormatVersion);
      json.WriteString("name", name);
      json.WriteNumber("version", version);
      json.WriteStartArray("namespaces");
      json.WriteEndArray();
      json.WriteStartArray("types");
      foreach (var type in mapping.Types)
        WriteType(json, type);
      json.WriteEndArray();
      json.WriteStartArray("enums");
      foreach (var e in mapping.Enums) {
        json.WriteStartObject();
        json.WriteString("source", e.Source);
        json.WriteString("target", e.Target);
        json.WriteStartObject("members");
        foreach (var (from, to) in e.Members)
          if (to is null)
            json.WriteNull(from);
          else
            json.WriteString(from, to);
        json.WriteEndObject();
        json.WriteEndObject();
      }
      json.WriteEndArray();
      json.WriteEndObject();
    }

    return Encoding.UTF8.GetString(stream.ToArray()) + "\n";
  }

  private static void WriteType(Utf8JsonWriter json, WinFormsTypeMap type) {
    json.WriteStartObject();
    json.WriteString("source", type.Source);
    if (type.Base is { } @base)
      json.WriteString("base", @base);
    if (type.Target is { } target)
      json.WriteString("target", target);
    if (type.Fallback != WinFormsFallback.None)
      json.WriteString("fallback", Name(type.Fallback));
    if (type.Note is { } note)
      json.WriteString("note", note);
    if (type.IsBase)
      json.WriteBoolean("isBase", true);
    if (!type.InheritsMembers)
      json.WriteBoolean("inheritsMembers", false);
    WriteMembers(json, "properties", type.Properties);
    WriteMembers(json, "events", type.Events);
    WriteMembers(json, "methods", type.Methods);
    json.WriteEndObject();
  }

  private static void WriteMembers(Utf8JsonWriter json, string key, IReadOnlyList<WinFormsMemberMap> members) {
    if (members.Count == 0)
      return;

    json.WriteStartArray(key);
    foreach (var m in members) {
      if (m is { Kind: WinFormsMemberKind.Same, Note: null, Conversion: WinFormsConversion.None, Args: null, SourceType: null, WinFormsDefault: null } && m.Target == m.Source) {
        json.WriteStringValue(m.Source);
        continue;
      }

      json.WriteStartObject();
      json.WriteString("source", m.Source);
      json.WriteString("kind", m.Kind.ToString().ToLowerInvariant());
      if (m.Target is { } target && (target != m.Source || m.Kind is WinFormsMemberKind.Rename))
        json.WriteString("target", target);
      if (m.Conversion != WinFormsConversion.None)
        json.WriteString("conversion", Name(m.Conversion));
      if (m.Args is { } args)
        json.WriteString("args", args);
      if (m.SourceType is { } sourceType)
        json.WriteString("type", sourceType);
      if (m.Fallback != WinFormsFallback.None)
        json.WriteString("fallback", Name(m.Fallback));
      if (m.Translation is { } rule) {
        json.WriteStartObject("rule");
        if (rule.Set is { } set)
          json.WriteString("set", set);
        if (rule.Get is { } get)
          json.WriteString("get", get);
        if (rule.Event is { } e)
          json.WriteString("event", e);
        if (rule.Args is { } a)
          json.WriteString("args", a);
        if (rule.Call is { } call)
          json.WriteString("call", call);
        if (rule.Structure is { } structure)
          json.WriteString("structure", structure);
        json.WriteEndObject();
      }
      if (m.Note is { } note)
        json.WriteString("note", note);
      if (m.WinFormsDefault is { } winFormsDefault)
        json.WriteString("default", winFormsDefault);
      if (m.WinFormsDefaultWhen.Count > 0) {
        json.WriteStartArray("defaultWhen");
        foreach (var member in m.WinFormsDefaultWhen)
          json.WriteStringValue(member);
        json.WriteEndArray();
      }
      json.WriteEndObject();
    }
    json.WriteEndArray();
  }

  private static string Name(WinFormsFallback fallback) => fallback switch {
    WinFormsFallback.Placeholder => "placeholder",
    WinFormsFallback.ConditionalCode => "conditionalCode",
    WinFormsFallback.Shim => "shim",
    _ => "none",
  };

  #endregion
}

/// <summary>A JSON value with the line and column it starts at, so every error can name its place.</summary>
internal sealed class JsonTree {
  private JsonTree(JsonTokenType kind, int line, int column) {
    this.Kind = kind;
    this.Line = line;
    this.Column = column;
  }

  public JsonTokenType Kind { get; }
  public int Line { get; }
  public int Column { get; }
  public string? Text { get; private set; }
  public List<(string Key, int Line, int Column, JsonTree Value)>? Members { get; private set; }
  public List<JsonTree>? Items { get; private set; }

  public JsonTree? Member(string key) {
    if (this.Members is null)
      return null;

    foreach (var m in this.Members)
      if (m.Key == key)
        return m.Value;

    return null;
  }

  /// <summary>Parses JSON (comments and trailing commas allowed); a syntax error or a key given twice is added to <paramref name="errors"/>.</summary>
  public static JsonTree? Parse(string json, string path, List<WinFormsMappingError> errors) {
    var bytes = Encoding.UTF8.GetBytes(json);
    var lineStarts = new List<int> { 0 };
    for (var i = 0; i < bytes.Length; ++i)
      if (bytes[i] == (byte)'\n')
        lineStarts.Add(i + 1);

    var reader = new Utf8JsonReader(bytes, new JsonReaderOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
    try {
      if (!reader.Read()) {
        errors.Add(new(path, 0, 0, "The file is empty."));
        return null;
      }

      var root = Read(ref reader, lineStarts, bytes, path, errors);
      if (reader.Read())
        errors.Add(At(path, lineStarts, bytes, (int)reader.TokenStartIndex, "Only one value may follow the file's object."));
      return root;
    } catch (JsonException e) {
      var message = e.Message;
      var cut = message.IndexOf(" LineNumber:", StringComparison.Ordinal);
      if (cut > 0)
        message = message[..cut];
      errors.Add(new(path, (int)(e.LineNumber ?? 0) + 1, (int)(e.BytePositionInLine ?? 0) + 1, "Not valid JSON: " + message.TrimEnd()));
      return null;
    }
  }

  private static JsonTree Read(ref Utf8JsonReader reader, List<int> lineStarts, byte[] bytes, string path, List<WinFormsMappingError> errors) {
    var (line, column) = Position(lineStarts, bytes, (int)reader.TokenStartIndex);
    var node = new JsonTree(reader.TokenType, line, column);
    switch (reader.TokenType) {
      case JsonTokenType.StartObject:
        node.Members = [];
        while (reader.Read() && reader.TokenType != JsonTokenType.EndObject) {
          var (keyLine, keyColumn) = Position(lineStarts, bytes, (int)reader.TokenStartIndex);
          var key = reader.GetString()!;
          reader.Read();
          var value = Read(ref reader, lineStarts, bytes, path, errors);
          if (node.Members.Any(m => m.Key == key))
            errors.Add(new(path, keyLine, keyColumn, $"'{key}' is given twice."));
          else
            node.Members.Add((key, keyLine, keyColumn, value));
        }
        break;
      case JsonTokenType.StartArray:
        node.Items = [];
        while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
          node.Items.Add(Read(ref reader, lineStarts, bytes, path, errors));
        break;
      case JsonTokenType.String:
        node.Text = reader.GetString();
        break;
      case JsonTokenType.Number:
        node.Text = Encoding.UTF8.GetString(reader.ValueSpan);
        break;
    }

    return node;
  }

  private static WinFormsMappingError At(string path, List<int> lineStarts, byte[] bytes, int offset, string message) {
    var (line, column) = Position(lineStarts, bytes, offset);
    return new(path, line, column, message);
  }

  private static (int Line, int Column) Position(List<int> lineStarts, byte[] bytes, int offset) {
    var index = lineStarts.BinarySearch(offset);
    if (index < 0)
      index = ~index - 1;

    // The column counts characters, not UTF-8 bytes.
    var column = Encoding.UTF8.GetCharCount(bytes, lineStarts[index], offset - lineStarts[index]) + 1;
    return (index + 1, column);
  }
}
