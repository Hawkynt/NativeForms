using System.Globalization;
using System.Text;
using Microsoft.CodeAnalysis;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>
/// The runtime API coverage of WinForms (#435): every public and protected member of <c>System.Windows.Forms</c> and
/// of the <c>System.Drawing</c> types WinForms code uses, each <em>mapped</em>, <em>rewritten</em>, <em>missing</em> or
/// <em>out of scope</em>, weighted by its call sites in the import corpus. Renders <c>docs/winforms-api-coverage.md</c>
/// and measures the ratchet <c>WinFormsApiCoverage.baseline</c>.
/// </summary>
internal static partial class WinFormsApiCoverage {
  /// <summary>What happens to a member in converted code.</summary>
  internal enum Status {
    /// <summary>Converted code uses the same member, by its name or renamed, on the NativeForms counterpart, the compatibility package or the GDI+ shim.</summary>
    Mapped,

    /// <summary>The importer writes other code for it: a translation rule, a rewritten call, or nothing where nothing is lost.</summary>
    Rewritten,

    /// <summary>Deliberately not carried over, for the reason given.</summary>
    OutOfScope,

    /// <summary>Not carried over yet: converted code keeps it under <c>#if WINFORMS_ORIGINAL</c>.</summary>
    Missing,
  }

  /// <summary>One member (or, with <see cref="Id"/> <c>(type)</c>, the type itself) and what becomes of it.</summary>
  /// <param name="Type">The declaring type's full name.</param>
  /// <param name="Id">The member within the type (<see cref="WinFormsApiUses.Id"/>), or <see cref="TypeId"/>.</param>
  /// <param name="Status">What happens to it.</param>
  /// <param name="Detail">How it maps or is rewritten, why it is out of scope, or what is missing.</param>
  /// <param name="On">
  /// For a missing member NativeForms has on the counterparts of some derived types: those WinForms types, whose uses
  /// (<see cref="WinFormsApiUses.OnInfix"/>) are mapped.
  /// </param>
  /// <param name="Then">
  /// For a property that is not mapped: the methods called on it that a mapping row rewrites (<c>Buttons.Add</c>
  /// of <c>ToolBar</c>), whose uses (<see cref="WinFormsApiUses.ThenInfix"/>) are rewritten.
  /// </param>
  internal sealed record Row(string Type, string Id, Status Status, string? Detail, IReadOnlyCollection<string>? On = null, IReadOnlyCollection<string>? Then = null) {
    /// <summary>The key the corpus counts it under.</summary>
    public string Key => this.Id == TypeId ? this.Type : $"{this.Type}.{this.Id}";
  }

  /// <summary>One covered type: its counterpart, its own row and its members' rows.</summary>
  internal sealed record TypeRows(string Type, string Namespace, string? Target, Row Self, IReadOnlyList<Row> Members);

  /// <summary>The id of a type's own row.</summary>
  internal const string TypeId = "(type)";

  /// <summary>Classifies every covered type and member of the reference pack.</summary>
  public static IReadOnlyList<TypeRows> Classify(WinFormsMapping mapping, GdiPlusMapping drawing, WinFormsReference reference) {
    var toolkit = new Toolkit(reference.Toolkit);
    var types = Surface(reference).OrderBy(WinFormsApiUses.Key, StringComparer.Ordinal).ToList();
    var collections = Collections(mapping, drawing, toolkit, types);
    var dotted = Dotted(mapping, reference);
    var result = types.Select(t => Classify(mapping, drawing, toolkit, t, collections.TryGetValue(WinFormsApiUses.Key(t), out var via) ? via : null, dotted)).ToList();

    // A member WinForms declares on a base (TextBoxBase.SelectionStart, Control.ClientSize) is there on some or all
    // NativeForms counterparts of the types deriving from it.
    var targets = types.Zip(result).Where(p => p.Second.Target is not null && toolkit.Resolve(p.Second.Target) is not null)
      .Select(p => (Type: p.First, Target: toolkit.Resolve(p.Second.Target!)!)).ToList();
    for (var i = 0; i < types.Count; ++i) {
      var members = OwnMembers(types[i]).Where(static m => !m.IsStatic && m.DeclaredAccessibility == Accessibility.Public).ToDictionary(WinFormsApiUses.Id, StringComparer.Ordinal);
      var rows = result[i].Members.ToList();
      var own = result[i].Self.Status == Status.Mapped;
      for (var r = 0; r < rows.Count; ++r) {
        if (rows[r] is not { Status: Status.Missing, Detail: null } row || !members.TryGetValue(row.Id, out var member))
          continue;
        var below = targets.Where(t => Derives(t.Type, types[i])).ToList();
        var derived = below.Select(t => t.Target).Distinct<INamedTypeSymbol>(SymbolEqualityComparer.Default).ToList();
        var having = derived.Where(t => toolkit.Find(t, member) is { Status: Status.Mapped }).ToHashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);
        var on = having.Select(t => $"`{Short(t.ToDisplayString())}`").Order(StringComparer.Ordinal).ToList();
        if (!own && on.Count > 0 && on.Count == derived.Count)
          rows[r] = row with { Status = Status.Mapped, Detail = "on the counterpart of every derived type: " + Few(on) };
        else if (on.Count > 0)
          rows[r] = row with {
            Detail = "NativeForms has it only on " + Few(on),
            On = below.Where(t => having.Contains(t.Target)).Select(t => WinFormsApiUses.Key(t.Type)).ToHashSet(StringComparer.Ordinal),
          };
      }
      result[i] = result[i] with { Members = rows };
    }

    return result;

    static string Few(List<string> names) => names.Count > 4 ? string.Join(", ", names.Take(4)) + $" and {names.Count - 4} more" : string.Join(", ", names);
  }

  private static bool Derives(INamedTypeSymbol type, INamedTypeSymbol root) {
    for (var t = type.BaseType; t is not null; t = t.BaseType)
      if (SymbolEqualityComparer.Default.Equals(t, root))
        return true;
    return false;
  }

  /// <summary>
  /// The counterparts of WinForms types NativeForms has under another shape, found through a property that returns
  /// them: <c>ComboBox.Items</c> is a <c>ComboBox.ObjectCollection</c>, and the toolkit's <c>ComboBox.Items</c>
  /// returns its counterpart. The first property in type order decides.
  /// </summary>
  private static Dictionary<string, (INamedTypeSymbol Target, string Via)> Collections(WinFormsMapping mapping, GdiPlusMapping drawing, Toolkit toolkit, IReadOnlyList<INamedTypeSymbol> types) {
    var found = new Dictionary<string, (INamedTypeSymbol, string)>(StringComparer.Ordinal);
    foreach (var type in types) {
      var name = WinFormsApiUses.Key(type);
      var (targetName, _) = TargetName(mapping, GdiPlusMapping.IsDrawingType(name) ? drawing.FindType(name) : null, name);
      if (targetName is null || toolkit.Resolve(targetName) is not { } target)
        continue;
      foreach (var property in OwnMembers(type).OfType<IPropertySymbol>().Where(static p => !p.IsIndexer && p.DeclaredAccessibility == Accessibility.Public))
        if (property.Type is INamedTypeSymbol returned && WinFormsApiUses.IsCovered(returned) && returned.TypeKind is TypeKind.Class or TypeKind.Struct
            && TargetName(mapping, null, WinFormsApiUses.Key(returned)).Target is var own && (own is null || toolkit.Resolve(own) is null)
            && toolkit.Property(target, property.Name) is { Type: INamedTypeSymbol { TypeKind: not TypeKind.Error } other } && other.SpecialType == SpecialType.None)
          found.TryAdd(WinFormsApiUses.Key(returned), (other, $"{type.Name}.{property.Name}"));
    }

    return found;
  }

  /// <summary>Every covered type of the reference pack, nested ones included.</summary>
  internal static IEnumerable<INamedTypeSymbol> Surface(WinFormsReference reference) {
    var assemblies = reference.WinForms.References.Select(reference.WinForms.GetAssemblyOrModuleSymbol).OfType<IAssemblySymbol>()
      .Where(a => WinFormsApiUses.Assemblies.Contains(a.Name)).GroupBy(a => a.Name).Select(g => g.First());
    foreach (var assembly in assemblies)
      foreach (var type in Types(assembly.GlobalNamespace))
        yield return type;

    static IEnumerable<INamedTypeSymbol> Types(INamespaceOrTypeSymbol container) {
      foreach (var member in container.GetMembers()) {
        if (member is INamespaceSymbol ns) {
          foreach (var t in Types(ns))
            yield return t;
        } else if (member is INamedTypeSymbol type && WinFormsApiUses.IsCovered(type)) {
          yield return type;
          foreach (var nested in Types(type))
            yield return nested;
        }
      }
    }
  }

  /// <summary>The members of a type the report lists: its own, without nested types and enum plumbing.</summary>
  internal static IEnumerable<ISymbol> OwnMembers(INamedTypeSymbol type)
    => type.TypeKind == TypeKind.Delegate ? [] : type.GetMembers().Where(WinFormsApiUses.IsCovered);

  /// <summary>
  /// The mapping rows of methods called on a property (<c>Items.AddRange</c>, <c>Images.SetKeyName</c>): the WinForms
  /// type the row is on, the property and the method.
  /// </summary>
  private static List<(INamedTypeSymbol Type, string Property, string Method)> Dotted(WinFormsMapping mapping, WinFormsReference reference) {
    var dotted = new List<(INamedTypeSymbol, string, string)>();
    foreach (var map in mapping.Types.Where(static t => !t.IsThirdParty))
      if (reference.Source(map.Source.Contains('.', StringComparison.Ordinal) ? map.Source : Forms + map.Source) is { } type)
        foreach (var method in map.Methods.Where(static m => m.Kind != WinFormsMemberKind.Unsupported && m.Source.Contains('.', StringComparison.Ordinal)))
          dotted.Add((type, method.Source[..method.Source.IndexOf('.')], method.Source[(method.Source.IndexOf('.') + 1)..]));
    return dotted;
  }

  private static TypeRows Classify(WinFormsMapping mapping, GdiPlusMapping drawing, Toolkit toolkit, INamedTypeSymbol type, (INamedTypeSymbol Target, string Via)? collection,
    List<(INamedTypeSymbol Type, string Property, string Method)> dotted) {
    var name = WinFormsApiUses.Key(type);
    var rows = new List<Row>();
    var scope = OutOfScopeType(type);
    var gdi = GdiPlusMapping.IsDrawingType(name) ? drawing.FindType(name) : null;
    var (targetName, typeDetail) = TargetName(mapping, gdi, name);
    var target = targetName is null ? null : toolkit.Resolve(targetName);
    if (target is null && collection is { } via) {
      (targetName, target) = (via.Target.ToDisplayString(), via.Target);
      typeDetail = $"through `{via.Via}`";
    }
    Row self;
    if (Rewrite(name, null, TypeId) is { } typeRewrite)
      self = new(name, TypeId, Status.Rewritten, typeRewrite);
    else if (target is not null || targetName is not null && type.TypeKind == TypeKind.Delegate && toolkit.ResolvesDelegate(targetName))
      self = new(name, TypeId, Status.Mapped, targetName == name ? null : $"→ `{Short(targetName!)}`" + (collection is not null && typeDetail is not null ? $" ({typeDetail})" : ""));
    else if ((scope ?? OutOfScopeBase(name) ?? OutOfScopeTypeName(name)) is { } typeScope)
      self = new(name, TypeId, Status.OutOfScope, typeScope);
    else
      self = new(name, TypeId, Status.Missing, typeDetail ?? (targetName is null ? "no NativeForms counterpart" : $"no `{Short(targetName)}` in NativeForms"));

    var enumMap = type.TypeKind == TypeKind.Enum ? mapping.FindEnum(name) : null;
    var derived = DerivationTarget(name) is { } derivation ? toolkit.Resolve(derivation) : null;
    foreach (var member in OwnMembers(type).OrderBy(WinFormsApiUses.Id, StringComparer.Ordinal)) {
      var id = WinFormsApiUses.Id(member);
      var row = Classify(mapping, gdi, toolkit, type, name, member, id, target, derived, enumMap, scope);
      if (member is IPropertySymbol && row.Status != Status.Mapped
          && dotted.Where(d => d.Property == member.Name && (SymbolEqualityComparer.Default.Equals(d.Type, type) || Derives(d.Type, type))).Select(static d => d.Method).ToHashSet(StringComparer.Ordinal) is { Count: > 0 } then)
        row = row with { Then = then };
      // Reading works where NativeForms has no setter; the assignments are a row of their own.
      if (row is { Status: Status.Missing, Detail: ReadOnly }) {
        rows.Add(row with { Status = Status.Mapped, Detail = "read-only in NativeForms; assigning it is the next row" });
        rows.Add(OutOfScope(type, member, id + WinFormsApiUses.SetSuffix) is { } scoped
            ? row with { Id = id + WinFormsApiUses.SetSuffix, Status = Status.OutOfScope, Detail = scoped }
            : row with { Id = id + WinFormsApiUses.SetSuffix, Detail = "an assignment: NativeForms has no setter" });
      } else
        rows.Add(row);
    }

    return new(name, type.ContainingNamespace.ToDisplayString(), targetName, self, rows);
  }

  private static Row Classify(WinFormsMapping mapping, GdiPlusTypeMap? gdi, Toolkit toolkit, INamedTypeSymbol type, string name, ISymbol member, string id,
    INamedTypeSymbol? target, INamedTypeSymbol? derived, WinFormsEnumMap? enumMap, string? typeScope) {
    Row Make(Status status, string? detail) => new(name, id, status, detail);

    // The mapping table first: what it says, the importer does.
    var map = member switch {
      IEventSymbol => mapping.FindEvent(name, member.Name),
      IPropertySymbol or IFieldSymbol => mapping.FindProperty(name, member.Name),
      IMethodSymbol { MethodKind: MethodKind.Ordinary } => mapping.FindMethod(name, member.Name),
      _ => null,
    };
    if (map is not null && type.TypeKind != TypeKind.Enum && mapping.FindType(name) is not null) {
      var note = map.Note is null ? null : Plain(map.Note);
      return map.Kind switch {
        WinFormsMemberKind.Same => Make(Status.Mapped, null),
        WinFormsMemberKind.Rename => Make(Status.Mapped, $"→ `{map.Target}`"),
        WinFormsMemberKind.Convert => Make(Status.Mapped, map.Target == map.Source ? "converted value" : $"→ `{map.Target}`, converted value"),
        WinFormsMemberKind.Compat => Make(Status.Mapped, $"from `{WinFormsMapping.CompatPackage}`"),
        WinFormsMemberKind.Translate => Make(Status.Rewritten, "translated" + (note is null ? "" : ": " + note)),
        WinFormsMemberKind.Drop => Make(Status.Rewritten, "dropped" + (note is null ? "" : ": " + note)),
        _ => Make(Status.Missing, "unsupported in the mapping" + (note is null ? "" : ": " + note)),
      };
    }

    if (Rewrite(name, member.Name, id) is { } rewrite)
      return Make(Status.Rewritten, rewrite);

    // GDI+ (#470): the table decides on methods and properties by name (every overload shares the row); constructors,
    // operators and what the table lets through compile against the shim, as in WinFormsRewriter.DrawingUse.
    if (gdi is not null) {
      var row = member is IMethodSymbol { MethodKind: not MethodKind.Ordinary } ? null : gdi.Members.FirstOrDefault(m => m.Source == member.Name);
      string? why = null;
      if (row is { IsMapped: false })
        why = row.Note is { } no ? Plain(no) : "unsupported in the GDI+ table";
      else if (gdi.Target is null)
        why = gdi.Note is { } typeNote ? Plain(typeNote) : "no GDI+ shim for the type";
      else if (member is IMethodSymbol { Parameters: [{ Type.SpecialType: SpecialType.System_IntPtr }, ..] } && OutOfScope(type, member, id) is { } handle)
        return Make(Status.OutOfScope, handle);
      else if (target is not null && toolkit.Find(target, member) is { } shim)
        return Make(shim.Status, shim.Detail ?? (row?.Note is { } gdiNote ? Plain(gdiNote) : null));
      else if (row is { IsMapped: true })
        return Make(Status.Mapped, row.Note is { } okNote ? Plain(okNote) : null);
      else
        why = member is IMethodSymbol { MethodKind: not MethodKind.Ordinary } || gdi.AllMembers ? $"`{Short(gdi.Target)}` has no such member" : "not in the GDI+ table";
      return (OutOfScope(type, member, id) ?? typeScope) is { } scoped ? Make(Status.OutOfScope, scoped) : Make(Status.Missing, why);
    }

    if (enumMap is not null && member is IFieldSymbol) {
      var value = enumMap.Map(member.Name);
      if (value is not null)
        return Make(Status.Mapped, value == member.Name ? null : $"→ `{value}`");
      if (enumMap.Members.Any(m => m.Key == member.Name))
        return OutOfScope(type, member, id) is { } enumScope ? Make(Status.OutOfScope, enumScope) : Make(Status.Missing, "no NativeForms value");
    }

    if (OutOfScopeAhead(name, id) is { } ahead)
      return Make(Status.OutOfScope, ahead);

    if (target is not null && toolkit.Find(target, member) is { } found)
      return Make(found.Status, found.Detail);

    // A class deriving from Control, ScrollableControl or ContainerControl derives from OwnerDrawnControl, Panel or UserControl instead.
    var protectedUse = member.DeclaredAccessibility is Accessibility.Protected or Accessibility.ProtectedOrInternal;
    if (protectedUse && derived is not null && toolkit.Find(derived, member) is { } inherited)
      return Make(inherited.Status, inherited.Detail);

    // An override of OnX(e) the toolkit does not let override runs from its X event (WinFormsRewriter.Custom).
    if (protectedUse && member is IMethodSymbol { ReturnsVoid: true, Parameters: [_], IsVirtual: true } relay && relay.Name.StartsWith("On", StringComparison.Ordinal)
        && (derived ?? target) is { } host) {
      if (toolkit.HasPublicEvent(host, relay.Name[2..]))
        return Make(Status.Rewritten, $"an override runs from the `{relay.Name[2..]}` event");
      if (mapping.FindEvent(name, relay.Name[2..]) is { Kind: WinFormsMemberKind.Rename, Target: { } renamed } && toolkit.HasPublicEvent(host, renamed))
        return Make(Status.Rewritten, $"an override runs from the `{renamed}` event");
    }

    if ((OutOfScope(type, member, id) ?? typeScope) is { } reason)
      return Make(Status.OutOfScope, reason);

    if (protectedUse && WinFormsRewriter.NativeOnly.TryGetValue(member.Name, out var native))
      return Make(Status.Missing, Plain(native));

    return Make(Status.Missing, target is null ? null : toolkit.Near(target, member));
  }

  /// <summary>What a project's class derives from instead of a WinForms base the toolkit spells differently (WinFormsRewriter.Custom).</summary>
  private static string? DerivationTarget(string type) => type switch {
    "System.Windows.Forms.Control" => "Hawkynt.NativeForms.OwnerDrawnControl",
    "System.Windows.Forms.ScrollableControl" => "Hawkynt.NativeForms.Panel",
    "System.Windows.Forms.ContainerControl" => "Hawkynt.NativeForms.UserControl",
    _ => null,
  };

  private static (string? Target, string? Detail) TargetName(WinFormsMapping mapping, GdiPlusTypeMap? gdi, string name) {
    if (gdi is not null)
      return (gdi.Target, gdi.Target is null ? gdi.Note is { } note ? Plain(note) : "no GDI+ shim" : null);
    if (name.StartsWith("System.Windows.Forms.", StringComparison.Ordinal))
      return (WinFormsRewriter.FormsTarget(mapping, name), null);
    if (name.StartsWith("System.Drawing.Printing.", StringComparison.Ordinal))
      return (WinFormsRewriter.PrintingType(name[(name.LastIndexOf('.') + 1)..]), null);
    if (GdiPlusMapping.IsDrawingType(name))
      return (null, "not in the GDI+ table");

    return (null, null);
  }

  private const string ReadOnly = "read-only in NativeForms";

  /// <summary>A name without the toolkit's root namespace.</summary>
  internal static string Short(string name)
    => name.Replace("global::", "", StringComparison.Ordinal).Replace("Hawkynt.NativeForms.", "", StringComparison.Ordinal);

  /// <summary>A note on one line, without a trailing full stop's line break.</summary>
  private static string Plain(string note) => note.ReplaceLineEndings(" ").Trim();
}
