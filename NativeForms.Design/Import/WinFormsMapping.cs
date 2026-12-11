namespace Hawkynt.NativeForms.Design;

/// <summary>How a WinForms member carries over to NativeForms.</summary>
public enum WinFormsMemberKind {
  /// <summary>Same name, same meaning, the value is written as it is.</summary>
  Same,

  /// <summary>Another name, same meaning.</summary>
  Rename,

  /// <summary>The value (or, for an event, the handler's arguments) needs a conversion (<see cref="WinFormsConversion"/>).</summary>
  Convert,

  /// <summary>Left out: NativeForms has no such setting, and nothing visible is lost (the note says why).</summary>
  Drop,

  /// <summary>No equivalent, and behaviour would be lost: the importer applies <see cref="WinFormsFallback"/>.</summary>
  Unsupported,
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
}

/// <summary>One WinForms property, event or method and where it goes.</summary>
/// <param name="Source">The WinForms member (<c>FlatStyle</c>; for a method on a collection, <c>Items.AddRange</c>).</param>
/// <param name="Kind">How it carries over.</param>
/// <param name="Target">The NativeForms member; <see langword="null"/> for <see cref="WinFormsMemberKind.Drop"/> and <see cref="WinFormsMemberKind.Unsupported"/>.</param>
/// <param name="Conversion">The value conversion of a <see cref="WinFormsMemberKind.Convert"/>.</param>
/// <param name="Note">Why it is dropped or unsupported, or what the conversion loses.</param>
/// <param name="Fallback">What the importer does for an unsupported member.</param>
/// <param name="Args">For an event with <see cref="WinFormsConversion.EventArgs"/>: the NativeForms handler's argument type.</param>
public sealed record WinFormsMemberMap(
  string Source,
  WinFormsMemberKind Kind,
  string? Target = null,
  WinFormsConversion Conversion = WinFormsConversion.None,
  string? Note = null,
  WinFormsFallback Fallback = WinFormsFallback.None,
  string? Args = null) {
  /// <summary>Whether the member carries over (same, renamed or converted).</summary>
  public bool IsMapped => this.Kind is WinFormsMemberKind.Same or WinFormsMemberKind.Rename or WinFormsMemberKind.Convert;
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

  /// <summary>Builds a mapping from its tables.</summary>
  /// <exception cref="ArgumentException">A type or enum is listed twice.</exception>
  public WinFormsMapping(int version, IEnumerable<WinFormsTypeMap> types, IEnumerable<WinFormsEnumMap> enums) {
    ArgumentNullException.ThrowIfNull(types);
    ArgumentNullException.ThrowIfNull(enums);
    this.Version = version;
    foreach (var type in types) {
      if (!_types.TryAdd(type.Source, type))
        throw new ArgumentException($"{type.Source} is listed twice.", nameof(types));

      _bySimpleName.TryAdd(type.Name, type);
    }

    foreach (var e in enums)
      if (!_enums.TryAdd(e.Source, e))
        throw new ArgumentException($"{e.Source} is listed twice.", nameof(enums));

    this.Types = [.. _types.Values];
    this.Enums = [.. _enums.Values];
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

  /// <summary>An enum by full or simple name, or <see langword="null"/>.</summary>
  public WinFormsEnumMap? FindEnum(string name) {
    ArgumentNullException.ThrowIfNull(name);
    if (_enums.TryGetValue(name, out var map))
      return map;

    foreach (var e in this.Enums)
      if (e.Source.EndsWith("." + name, StringComparison.Ordinal))
        return e;

    return null;
  }

  /// <summary>The mapping of a property of a type or one of its base types, or <see langword="null"/> when none lists it.</summary>
  public WinFormsMemberMap? FindProperty(string type, string property) => this.Find(type, property, static t => t.Properties);

  /// <summary>The mapping of an event of a type or one of its base types, or <see langword="null"/> when none lists it.</summary>
  public WinFormsMemberMap? FindEvent(string type, string @event) => this.Find(type, @event, static t => t.Events);

  /// <summary>The mapping of a method (<c>SuspendLayout</c>, <c>Items.AddRange</c>) of a type or one of its base types, or <see langword="null"/>.</summary>
  public WinFormsMemberMap? FindMethod(string type, string method) => this.Find(type, method, static t => t.Methods);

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
