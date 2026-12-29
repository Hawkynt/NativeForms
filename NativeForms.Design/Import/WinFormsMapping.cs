namespace Hawkynt.NativeForms.Design;

/// <summary>
/// How a WinForms member carries over to NativeForms. <see cref="Same"/>, <see cref="Rename"/> and
/// <see cref="Convert"/> are the native tier, then come <see cref="Translate"/> and <see cref="Compat"/>, in
/// this order of preference (#434, principle 7); <see cref="Drop"/> only where nothing is lost.
/// </summary>
public enum WinFormsMemberKind {
  /// <summary>Same name, same meaning, the value is written as it is.</summary>
  Same,

  /// <summary>Another name, same meaning.</summary>
  Rename,

  /// <summary>The value (or, for an event, the handler's arguments) needs a conversion (<see cref="WinFormsConversion"/>).</summary>
  Convert,

  /// <summary>A rule rewrites it into other toolkit code (<see cref="WinFormsTranslation"/>): another member, several statements, an event subscription through an adapter.</summary>
  Translate,

  /// <summary>It keeps its WinForms shape and is served by the <c>Hawkynt.NativeForms.WinForms</c> package; <see cref="WinFormsMemberMap.Target"/> names the member there.</summary>
  Compat,

  /// <summary>Left out: NativeForms has no such setting, and nothing visible is lost (the note says why).</summary>
  Drop,

  /// <summary>No equivalent, and behaviour would be lost: the importer applies <see cref="WinFormsFallback"/>.</summary>
  Unsupported,
}

/// <summary>The tier a member ends in (#434, principle 7), in order of preference.</summary>
public enum WinFormsTier {
  /// <summary>The toolkit has the capability: the same member, renamed or with a converted value.</summary>
  Native,

  /// <summary>A translation rule rewrites it into toolkit code.</summary>
  Translate,

  /// <summary>The compatibility package provides it on top of the toolkit.</summary>
  Compat,

  /// <summary>Left out, with the reason nothing visible or behavioural is lost.</summary>
  Drop,

  /// <summary>Not carried over yet; the fallback applies.</summary>
  Unsupported,
}

/// <summary>
/// How a <see cref="WinFormsMemberKind.Translate"/> member becomes toolkit code (#512). Each part is C# with
/// placeholders the importer fills in: <c>{target}</c> is the object the member belongs to, already rewritten;
/// the rest are listed per part. A use the rule has no part for (a read where only <see cref="Set"/> is given)
/// is reported and left for the compiler check, which keeps it under <c>#if WINFORMS_ORIGINAL</c>. The same
/// rule serves <c>InitializeComponent</c> and code-behind; a placeholder used twice whose value is not a plain
/// name or constant is evaluated once, into a local, outside <c>InitializeComponent</c>.
/// </summary>
public sealed record WinFormsTranslation {
  /// <summary>
  /// A property assignment: one or more statements, each ending in <c>;</c>. <c>{value}</c> is the assigned
  /// value; <c>{value.0}</c>, <c>{value.1}</c> … are the arguments of a value written <c>new T(a, b)</c>.
  /// </summary>
  public string? Set { get; init; }

  /// <summary>A property read: one expression.</summary>
  public string? Get { get; init; }

  /// <summary>An event: the toolkit event the original handler is subscribed to through an adapter.</summary>
  public string? Event { get; init; }

  /// <summary>
  /// An event: the arguments the original handler receives, built from the toolkit event's <c>{sender}</c>
  /// and <c>{e}</c>; <see langword="null"/> passes <c>{e}</c> on unchanged.
  /// </summary>
  public string? Args { get; init; }

  /// <summary>A method call: one or more statements, each ending in <c>;</c>. <c>{0}</c>, <c>{1}</c> … are the arguments.</summary>
  public string? Call { get; init; }

  /// <summary>
  /// What the conversion of a control .NET removed (<see cref="WinFormsLegacy"/>, #468) does with the member
  /// when no single template can: it reads the whole <c>InitializeComponent</c> (one handler per tool bar
  /// button, a caption label above a grid, the panels a status bar shows). Code it cannot place is reported.
  /// </summary>
  public string? Structure { get; init; }
}

/// <summary>What the importer does with what has no NativeForms equivalent (owner decision on #177).</summary>
public enum WinFormsFallback {
  /// <summary>Nothing to fall back on.</summary>
  None,

  /// <summary>A control becomes a placeholder <c>Panel</c> that names the original type, so the layout survives.</summary>
  Placeholder,

  /// <summary>The statement is kept under <c>#if WINFORMS_ORIGINAL</c>: it does not compile in, but nothing is lost.</summary>
  ConditionalCode,

  /// <summary>A small compatibility shim with clear behaviour stands in for it.</summary>
  Shim,
}

/// <summary>How a mapped value changes on the way.</summary>
public enum WinFormsConversion {
  /// <summary>Unchanged.</summary>
  None,

  /// <summary>An enum value, through the <see cref="WinFormsEnumMap"/> of the source property's enum type.</summary>
  Enum,

  /// <summary><c>System.Drawing.Font</c> to the toolkit's <c>Font</c> (family, size in points, style).</summary>
  Font,

  /// <summary><c>System.Drawing.Image</c> or <c>Bitmap</c> (usually from resources) to an <c>IImage</c>.</summary>
  Image,

  /// <summary><c>Cursors.X</c> to the toolkit's <c>Cursor</c> of the same kind.</summary>
  Cursor,

  /// <summary>A <c>Uri</c> to its string.</summary>
  Uri,

  /// <summary>An event whose handler takes other arguments (<see cref="WinFormsMemberMap.Args"/>).</summary>
  EventArgs,

  /// <summary>A .NET Framework <c>Shortcut</c> to the <c>Keys</c> chord it names (<c>CtrlShiftF1</c> to <c>Control | Shift | F1</c>).</summary>
  Shortcut,
}

/// <summary>One WinForms property, event or method and where it goes.</summary>
/// <param name="Source">The WinForms member (<c>FlatStyle</c>; for a method on a collection, <c>Items.AddRange</c>).</param>
/// <param name="Kind">How it carries over.</param>
/// <param name="Target">The NativeForms member; <see langword="null"/> for <see cref="WinFormsMemberKind.Drop"/> and <see cref="WinFormsMemberKind.Unsupported"/>.</param>
/// <param name="Conversion">The value conversion of a <see cref="WinFormsMemberKind.Convert"/>.</param>
/// <param name="Note">Why it is dropped or unsupported, or what the conversion loses.</param>
/// <param name="Fallback">What the importer does for an unsupported member.</param>
/// <param name="Args">For an event with <see cref="WinFormsConversion.EventArgs"/>: the NativeForms handler's argument type.</param>
/// <param name="Translation">The rule of a <see cref="WinFormsMemberKind.Translate"/> member.</param>
public sealed record WinFormsMemberMap(
  string Source,
  WinFormsMemberKind Kind,
  string? Target = null,
  WinFormsConversion Conversion = WinFormsConversion.None,
  string? Note = null,
  WinFormsFallback Fallback = WinFormsFallback.None,
  string? Args = null,
  WinFormsTranslation? Translation = null) {
  /// <summary>
  /// WinForms' default value, as a WinForms C# expression (<c>true</c>,
  /// <c>System.Windows.Forms.DockStyle.Top</c>), where the toolkit deliberately starts with another one (#546).
  /// The WinForms designer never writes a value equal to its default, so the importer writes this one out for
  /// every instance whose <c>InitializeComponent</c> does not assign the member; the statement then goes
  /// through the mapping like any other, and the designer shows it as set. <see langword="null"/>: the
  /// defaults agree, or the difference is left documented.
  /// </summary>
  public string? WinFormsDefault { get; init; }

  /// <summary>
  /// For a <see cref="WinFormsMemberKind.Drop"/> property: the value a read of it becomes, as a C# expression in
  /// toolkit terms (<c>false</c>), where NativeForms always behaves as that one value says (#716).
  /// <see langword="null"/>: a read has no answer, so the import reports it.
  /// </summary>
  public string? ReadsAs { get; init; }

  /// <summary>
  /// For a switch NativeForms keeps without its effect: what the user sees instead, reported as a
  /// <see cref="MigrationOutcome.Fallback"/> where it is set to anything but <see langword="false"/>.
  /// </summary>
  public string? Loss { get; init; }

  /// <summary>
  /// With <see cref="WinFormsDefault"/>: the members of which <c>InitializeComponent</c> must assign at least
  /// one before the default is written, because the default changes nothing without them (a button's
  /// <c>TextImageRelation</c> without an image). Empty: always.
  /// </summary>
  public IReadOnlyList<string> WinFormsDefaultWhen { get; init; } = [];

  /// <summary>Equal field by field, <see cref="WinFormsDefaultWhen"/> by its members in order.</summary>
  public bool Equals(WinFormsMemberMap? other)
    => other is not null && this.Source == other.Source && this.Kind == other.Kind && this.Target == other.Target
       && this.Conversion == other.Conversion && this.Note == other.Note && this.Fallback == other.Fallback && this.Args == other.Args
       && Equals(this.Translation, other.Translation) && this.SourceType == other.SourceType
       && this.WinFormsDefault == other.WinFormsDefault && this.WinFormsDefaultWhen.SequenceEqual(other.WinFormsDefaultWhen);

  /// <inheritdoc/>
  public override int GetHashCode()
    => HashCode.Combine(this.Source, this.Kind, this.Target, this.Conversion, this.Note, this.Fallback, this.Args, HashCode.Combine(this.Translation, this.SourceType, this.WinFormsDefault, this.WinFormsDefaultWhen.Count));

  /// <summary>This mapping, with WinForms' default written out where an instance leaves the member unset (<see cref="WinFormsDefault"/>).</summary>
  /// <param name="winFormsDefault">WinForms' default, as a WinForms C# expression.</param>
  /// <param name="when">The members of which one must be assigned (<see cref="WinFormsDefaultWhen"/>); none: always.</param>
  public WinFormsMemberMap DefaultDiffers(string winFormsDefault, params string[] when) {
    ArgumentException.ThrowIfNullOrWhiteSpace(winFormsDefault);
    return this with { WinFormsDefault = winFormsDefault, WinFormsDefaultWhen = when };
  }

  /// <summary>Whether the member carries over: natively (same, renamed, converted), translated or through the compatibility package.</summary>
  public bool IsMapped => this.Tier is WinFormsTier.Native or WinFormsTier.Translate or WinFormsTier.Compat;

  /// <summary>
  /// The third-party member's type as a mapping file states it (#473), from the suite's public API: a property's
  /// type, or a method's parameter types separated by commas. Only the checks that compile a rule's code read it;
  /// the built-in table takes the types from the reference assemblies instead.
  /// </summary>
  public string? SourceType { get; init; }

  /// <summary>The tier the member ends in.</summary>
  public WinFormsTier Tier => this.Kind switch {
    WinFormsMemberKind.Translate => WinFormsTier.Translate,
    WinFormsMemberKind.Compat => WinFormsTier.Compat,
    WinFormsMemberKind.Drop => WinFormsTier.Drop,
    WinFormsMemberKind.Unsupported => WinFormsTier.Unsupported,
    _ => WinFormsTier.Native,
  };
}

/// <summary>One WinForms type and where it goes.</summary>
/// <param name="Source">The full WinForms type name (<c>System.Windows.Forms.Button</c>).</param>
/// <param name="Base">The full name of its WinForms base type, whose entry it inherits members from; <see langword="null"/> at the root.</param>
/// <param name="Target">The NativeForms type's simple name; <see langword="null"/> when there is none.</param>
public sealed record WinFormsTypeMap(string Source, string? Base, string? Target) {
  /// <summary>What the importer does when <see cref="Target"/> is <see langword="null"/>.</summary>
  public WinFormsFallback Fallback { get; init; }

  /// <summary>What is different, or why there is no counterpart.</summary>
  public string? Note { get; init; }

  /// <summary>An abstract or base type that only passes members on; it is not placed on a form itself.</summary>
  public bool IsBase { get; init; }

  /// <summary>
  /// Whether the base types' member mappings apply. <see langword="false"/> where the NativeForms type is
  /// not built like the WinForms one (WinForms' <c>ContextMenuStrip</c> is a control, NativeForms' a
  /// component): then only the members this entry lists carry over.
  /// </summary>
  public bool InheritsMembers { get; init; } = true;

  /// <summary>The properties it declares.</summary>
  public IReadOnlyList<WinFormsMemberMap> Properties { get; init; } = [];

  /// <summary>The events it declares.</summary>
  public IReadOnlyList<WinFormsMemberMap> Events { get; init; } = [];

  /// <summary>The methods <c>InitializeComponent</c> calls on it (<c>SuspendLayout</c>, <c>Items.AddRange</c>).</summary>
  public IReadOnlyList<WinFormsMemberMap> Methods { get; init; } = [];

  /// <summary>The simple name (<c>Button</c>).</summary>
  public string Name => this.Source[(this.Source.LastIndexOf('.') + 1)..];

  /// <summary>Whether NativeForms has a counterpart.</summary>
  public bool IsSupported => this.Target is not null;

  /// <summary>Where a mapping file declared it (<c>krypton.json(12)</c>); <see langword="null"/> for the built-in table.</summary>
  public string? Origin { get; init; }

  /// <summary>Whether it comes from outside the .NET reference assemblies (a third-party suite), not from <c>System.*</c>.</summary>
  public bool IsThirdParty => !WinFormsMapping.IsFramework(this.Source);

  /// <summary>The full name of the toolkit type: <see cref="Target"/> as it is when it names its namespace, else in <c>Hawkynt.NativeForms</c>.</summary>
  public string? FullTarget => this.Target is not { } target ? null : target.Contains('.', StringComparison.Ordinal) ? target : "Hawkynt.NativeForms." + target;
}

/// <summary>A NuGet package a mapping file adds to a converted project.</summary>
/// <param name="Id">The package id.</param>
/// <param name="Version">The version.</param>
public sealed record WinFormsPackage(string Id, string Version);

/// <summary>
/// A third-party control suite a mapping file describes (#473): the namespaces its types live in, the packages
/// and assembly references a converted project no longer needs, and the packages it needs instead.
/// </summary>
/// <param name="Name">The suite's name, for the report (<c>Krypton</c>).</param>
/// <param name="Version">The mapping file's own version; it goes up whenever a mapping in it changes meaning.</param>
/// <param name="Namespaces">The namespaces of its types; a type in one of them without an entry is reported per suite.</param>
public sealed record WinFormsSuite(string Name, int Version, IReadOnlyList<string> Namespaces) {
  /// <summary>Package ids or assembly names of the suite, removed once no converted file uses its namespaces.</summary>
  public IReadOnlyList<string> RemovePackages { get; init; } = [];

  /// <summary>Packages a converted project needs once it uses one of the suite's mapped types.</summary>
  public IReadOnlyList<WinFormsPackage> AddPackages { get; init; } = [];

  /// <summary>
  /// The package of the toolkit that ports the suite (#755), or <see langword="null"/>: its types keep their names and need
  /// no entries, the converted project references the port instead of <see cref="RemovePackages"/>.
  /// </summary>
  public string? Port { get; init; }

  /// <summary>The mapping file it comes from.</summary>
  public string? Origin { get; init; }

  /// <summary>Whether a full type or namespace name lies in one of <see cref="Namespaces"/>.</summary>
  public bool Contains(string name) {
    ArgumentNullException.ThrowIfNull(name);
    foreach (var ns in this.Namespaces)
      if (name.StartsWith(ns, StringComparison.Ordinal) && (name.Length == ns.Length || name[ns.Length] == '.'))
        return true;

    return false;
  }
}

/// <summary>One WinForms enum and its NativeForms counterpart.</summary>
/// <param name="Source">The full WinForms enum name (<c>System.Windows.Forms.FlatStyle</c>).</param>
/// <param name="Target">The full NativeForms enum name.</param>
/// <param name="Members">Each WinForms member and its NativeForms member, <see langword="null"/> when there is none.</param>
public sealed record WinFormsEnumMap(string Source, string Target, IReadOnlyList<KeyValuePair<string, string?>> Members) {
  /// <summary>The NativeForms member for a WinForms member; <see langword="null"/> when there is none or it is unknown.</summary>
  public string? Map(string member) {
    foreach (var pair in this.Members)
      if (pair.Key == member)
        return pair.Value;

    return null;
  }
}

/// <summary>
/// How System.Windows.Forms maps to NativeForms (#235): the one table every importer step reads. Types,
/// their properties, events and the methods <c>InitializeComponent</c> calls, and enums with their members.
/// A member a type does not list is looked up on its base type's entry; one no entry lists is not mapped
/// (yet). The tests check every name on both sides: NativeForms members against the toolkit catalog and
/// assembly, WinForms members against the <c>Microsoft.WindowsDesktop.App.Ref</c> reference assemblies.
/// <c>docs/winforms-import.md</c> is generated from it.
/// </summary>
public sealed partial class WinFormsMapping {
  private readonly Dictionary<string, WinFormsTypeMap> _types = new(StringComparer.Ordinal);
  private readonly Dictionary<string, WinFormsTypeMap> _bySimpleName = new(StringComparer.Ordinal);
  private readonly Dictionary<string, WinFormsEnumMap> _enums = new(StringComparer.Ordinal);
  private IReadOnlySet<string> _declared = new HashSet<string>(StringComparer.Ordinal);

  /// <summary>The package that serves the <see cref="WinFormsMemberKind.Compat"/> members; a converted project references it only when it uses one.</summary>
  public const string CompatPackage = "Hawkynt.NativeForms.WinForms";

  /// <summary>The package that serves the DataVisualization chart; a converted project references it only when it uses a chart.</summary>
  public const string ChartingPackage = "Hawkynt.NativeForms.Charting";

  /// <summary>The namespace of the <see cref="WinFormsMemberKind.Compat"/> members.</summary>
  public const string CompatNamespace = "Hawkynt.NativeForms.WinForms";

  /// <summary>Builds a mapping from its tables.</summary>
  /// <exception cref="ArgumentException">A type or enum is listed twice.</exception>
  public WinFormsMapping(int version, IEnumerable<WinFormsTypeMap> types, IEnumerable<WinFormsEnumMap> enums)
    : this(version, types, enums, []) { }

  /// <summary>Builds a mapping from its tables and the third-party suites its mapping files describe (#473).</summary>
  /// <exception cref="ArgumentException">A type or enum is listed twice.</exception>
  public WinFormsMapping(int version, IEnumerable<WinFormsTypeMap> types, IEnumerable<WinFormsEnumMap> enums, IEnumerable<WinFormsSuite> suites) {
    ArgumentNullException.ThrowIfNull(types);
    ArgumentNullException.ThrowIfNull(enums);
    ArgumentNullException.ThrowIfNull(suites);
    this.Version = version;
    foreach (var type in types) {
      if (!_types.TryAdd(type.Source, type))
        throw new ArgumentException($"{type.Source} is listed twice.", nameof(types));

      // A third-party type is found by its full name, or by its simple name through the file's usings.
      if (!type.IsThirdParty)
        _bySimpleName.TryAdd(type.Name, type);
    }

    foreach (var e in enums)
      if (!_enums.TryAdd(e.Source, e))
        throw new ArgumentException($"{e.Source} is listed twice.", nameof(enums));

    this.Types = [.. _types.Values];
    this.Enums = [.. _enums.Values];
    this.Suites = [.. suites];
  }

  /// <summary>
  /// The mapping for a project whose sources, or those of a project it references, declare types of a mapped suite
  /// (#1018): the suite is imported as source there, so its types are converted like any others and only what still
  /// comes from the package is mapped. <paramref name="declared"/> holds full type names and their namespaces.
  /// </summary>
  internal WinFormsMapping Without(IReadOnlySet<string> declared) {
    var chart = WinFormsRewriter.DeclaresChart(declared);
    if (!chart && !this.Suites.Any(s => declared.Any(s.Contains)))
      return this;

    // A listed type whose base is declared here inherits the mapped members of the next base still mapped.
    string? Base(string? name) {
      while (name is not null && Own(name))
        name = _types.GetValueOrDefault(name)?.Base;
      return name;
    }

    // A converted copy of the chart source keeps the framework's name for its types (#1097).
    bool Own(string name) => chart && WinFormsRewriter.IsChartingSource(name) || !IsFramework(name) && declared.Contains(name);
    return new(this.Version, this.Types.Where(t => !Own(t.Source)).Select(t => t with { Base = Base(t.Base) }), this.Enums.Where(e => !Own(e.Source)), this.Suites) {
      _declared = declared,
    };
  }

  /// <summary>The third-party suites the mapping files describe, in the order they were loaded.</summary>
  public IReadOnlyList<WinFormsSuite> Suites { get; }

  /// <summary>Whether a full type name belongs to .NET (<c>System.*</c>, <c>Microsoft.*</c>) rather than to a third-party suite.</summary>
  public static bool IsFramework(string name) {
    ArgumentNullException.ThrowIfNull(name);
    return !name.Contains('.', StringComparison.Ordinal) || name.StartsWith("System.", StringComparison.Ordinal) || name.StartsWith("Microsoft.", StringComparison.Ordinal);
  }

  /// <summary>
  /// The suite a full type or namespace name belongs to, the last loaded first, or <see langword="null"/>: also for a
  /// name the project's own sources declare.
  /// </summary>
  public WinFormsSuite? FindSuite(string name) {
    ArgumentNullException.ThrowIfNull(name);
    if (_declared.Contains(name))
      return null;

    for (var i = this.Suites.Count - 1; i >= 0; --i)
      if (this.Suites[i].Contains(name))
        return this.Suites[i];

    return null;
  }

  /// <summary>
  /// A type or enum as written in source: a full name, or a simple name resolved through the namespaces the file
  /// imports. Returns the full source name, or <see langword="null"/>.
  /// </summary>
  public string? Resolve(string written, IEnumerable<string> namespaces) {
    ArgumentNullException.ThrowIfNull(written);
    ArgumentNullException.ThrowIfNull(namespaces);
    written = written.Replace("global::", "", StringComparison.Ordinal);
    if (_types.ContainsKey(written) || _enums.ContainsKey(written))
      return written;
    if (written.Contains('.', StringComparison.Ordinal))
      return null;

    foreach (var ns in namespaces) {
      var full = ns + "." + written;
      if (_types.ContainsKey(full) || _enums.ContainsKey(full))
        return full;
    }

    return null;
  }

  /// <summary>The table's version; it goes up whenever a mapping changes meaning.</summary>
  public int Version { get; }

  /// <summary>Every type, in table order.</summary>
  public IReadOnlyList<WinFormsTypeMap> Types { get; }

  /// <summary>Every enum, in table order.</summary>
  public IReadOnlyList<WinFormsEnumMap> Enums { get; }

  /// <summary>A type by full name (<c>System.Windows.Forms.Button</c>) or simple name (<c>Button</c>), or <see langword="null"/>.</summary>
  public WinFormsTypeMap? FindType(string name) {
    ArgumentNullException.ThrowIfNull(name);
    return _types.GetValueOrDefault(name) ?? _bySimpleName.GetValueOrDefault(name);
  }

  /// <summary>An enum by full or simple name, or <see langword="null"/>; a third-party enum only by its full name.</summary>
  public WinFormsEnumMap? FindEnum(string name) {
    ArgumentNullException.ThrowIfNull(name);
    if (_enums.TryGetValue(name, out var map))
      return map;

    foreach (var e in this.Enums)
      if (IsFramework(e.Source) && e.Source.EndsWith("." + name, StringComparison.Ordinal))
        return e;

    return null;
  }

  /// <summary>The mapping of a property of a type or one of its base types, or <see langword="null"/> when none lists it.</summary>
  public WinFormsMemberMap? FindProperty(string type, string property) => this.Find(type, property, static t => t.Properties);

  /// <summary>The mapping of an event of a type or one of its base types, or <see langword="null"/> when none lists it.</summary>
  public WinFormsMemberMap? FindEvent(string type, string @event) => this.Find(type, @event, static t => t.Events);

  /// <summary>The mapping of a method (<c>SuspendLayout</c>, <c>Items.AddRange</c>) of a type or one of its base types, or <see langword="null"/>.</summary>
  public WinFormsMemberMap? FindMethod(string type, string method) => this.Find(type, method, static t => t.Methods);

  /// <summary>
  /// The mapping of a member path (<c>Values.Text</c>, <c>StateCommon.Back.Color1</c>): the longest leading part
  /// of the path that a property (or, for a call, method) mapping lists, or <see langword="null"/>. Mapping files
  /// name nested members this way.
  /// </summary>
  public WinFormsMemberMap? FindPath(string type, string path, bool call = false) {
    ArgumentNullException.ThrowIfNull(path);
    for (var end = path.Length; end > 0; end = path.LastIndexOf('.', end - 1)) {
      var part = path[..end];
      var map = call && end == path.Length ? this.FindMethod(type, part) : null;
      if ((map ?? this.FindProperty(type, part)) is { } found)
        return found;
    }

    return null;
  }

  /// <summary>The type and the base types it inherits members from, most derived first, as far as the table lists them.</summary>
  public IEnumerable<WinFormsTypeMap> Lineage(string type) {
    for (var t = this.FindType(type); t is not null; t = !t.InheritsMembers || t.Base is null ? null : this.FindType(t.Base))
      yield return t;
  }

  /// <summary>Every property, event or method mapping that applies to a type: its own, then inherited ones it does not redeclare.</summary>
  public IReadOnlyList<WinFormsMemberMap> Effective(string type, Func<WinFormsTypeMap, IReadOnlyList<WinFormsMemberMap>> members) {
    ArgumentNullException.ThrowIfNull(members);
    var seen = new HashSet<string>(StringComparer.Ordinal);
    var result = new List<WinFormsMemberMap>();
    foreach (var t in this.Lineage(type))
      foreach (var m in members(t))
        if (seen.Add(m.Source))
          result.Add(m);

    return result;
  }

  /// <summary>The properties of a type, its own and inherited, whose WinForms default the importer writes out (<see cref="WinFormsMemberMap.WinFormsDefault"/>), in table order.</summary>
  public IReadOnlyList<WinFormsMemberMap> DefaultsThatDiffer(string type)
    => [.. this.Effective(type, static t => t.Properties).Where(static p => p.WinFormsDefault is not null)];

  private WinFormsMemberMap? Find(string type, string member, Func<WinFormsTypeMap, IReadOnlyList<WinFormsMemberMap>> members) {
    ArgumentNullException.ThrowIfNull(type);
    ArgumentNullException.ThrowIfNull(member);
    foreach (var t in this.Lineage(type))
      foreach (var m in members(t))
        if (m.Source == member)
          return m;

    return null;
  }
}
