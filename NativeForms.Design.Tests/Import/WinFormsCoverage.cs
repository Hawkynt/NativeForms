using System.Text;
using Hawkynt.NativeForms.ComponentModel;
using Microsoft.CodeAnalysis;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>Renders <c>docs/winforms-import.md</c> from the mapping and the WinForms reference assemblies.</summary>
internal static partial class WinFormsCoverage {
  /// <summary>How completely one type carries over.</summary>
  internal enum Status { Mapped, Partial, Unsupported }

  /// <summary>One designable WinForms member and what happens to it.</summary>
  internal sealed record Member(string Name, WinFormsMemberMap? Map) {
    public bool IsHandled => this.Map is { Kind: not WinFormsMemberKind.Unsupported };
  }

  /// <summary>What the table does with one type's own members.</summary>
  internal sealed record TypeCoverage(WinFormsTypeMap Type, Status Status, IReadOnlyList<Member> Properties, IReadOnlyList<Member> Events, IReadOnlyList<WinFormsMemberMap> Methods);

  /// <summary>
  /// The coverage of a type: the properties and events it declares that the WinForms designer offers, plus
  /// any the table lists for it. A collection property counts as handled when the table maps a method on
  /// it (<c>Items.AddRange</c>).
  /// </summary>
  public static TypeCoverage Of(WinFormsTypeMap type, WinFormsReference reference) {
    var (properties, events) = WinFormsMappingValidator.IsOutsideReferencePack(type) || reference.Source(type.Source) is not { } source
      ? ([], [])
      : WinFormsReference.Designable(source);

    var propertyNames = properties.Select(p => p.Name).Concat(type.Properties.Select(p => p.Source)).Distinct().Order(StringComparer.Ordinal);
    var eventNames = events.Select(e => e.Name).Concat(type.Events.Select(e => e.Source)).Distinct().Order(StringComparer.Ordinal);
    var props = propertyNames.Select(n => new Member(n, type.Properties.FirstOrDefault(p => p.Source == n)
      ?? type.Methods.FirstOrDefault(m => m.Source.StartsWith(n + ".", StringComparison.Ordinal) && m.IsMapped))).ToList();
    var evs = eventNames.Select(n => new Member(n, type.Events.FirstOrDefault(e => e.Source == n))).ToList();

    var status = !type.IsSupported ? Status.Unsupported
      : props.Concat(evs).All(m => m.IsHandled) ? Status.Mapped
      : Status.Partial;
    return new(type, status, props, evs, type.Methods);
  }

  /// <summary>
  /// The members still <em>not mapped yet</em> although the toolkit type has one of the same name and kind
  /// that the table could map as it is (#467): a property of the same type (an enum through its enum map,
  /// a font, image or cursor through their conversions) that the designer offers, or an event whose
  /// handler takes the same arguments. Each is <c>Type.Member</c>.
  /// </summary>
  public static IReadOnlyList<string> UnmappedCounterparts(WinFormsMapping mapping, DesignerCatalog catalog, WinFormsReference reference) {
    var found = new List<string>();
    foreach (var type in mapping.Types.Where(t => t.IsSupported && !WinFormsMappingValidator.IsOutsideReferencePack(t))) {
      if (reference.Source(type.Source) is not { } source || reference.Target(type.Target!) is not { } target)
        continue;

      var info = type.IsBase ? null : catalog.Types.FirstOrDefault(t => t.FullName == target.ToDisplayString());
      var coverage = Of(type, reference);
      foreach (var member in coverage.Properties.Where(m => m.Map is null))
        if (WinFormsReference.Property(source, member.Name) is { } from && WinFormsReference.Property(target, member.Name) is { } to
            && (to.SetMethod is { DeclaredAccessibility: Accessibility.Public } || from.SetMethod is null)
            && (info is null || info.FindProperty(member.Name) is not null) && SameValue(mapping, from.Type, to.Type))
          found.Add($"{type.Name}.{member.Name}");

      foreach (var member in coverage.Events.Where(m => m.Map is null))
        if (WinFormsReference.Event(source, member.Name) is { } from && WinFormsReference.Event(target, member.Name) is { } to
            && (info is null || info.FindEvent(member.Name) is not null) && WinFormsReference.ArgsOf(from) == WinFormsReference.ArgsOf(to))
          found.Add($"{type.Name}.{member.Name}");
    }

    return found;
  }

  private static bool SameValue(WinFormsMapping mapping, ITypeSymbol from, ITypeSymbol to) {
    var (source, target) = (WinFormsMappingValidator.Plain(from), WinFormsMappingValidator.Plain(to));
    if (source.TypeKind == TypeKind.Enum)
      return mapping.FindEnum(source.ToDisplayString())?.Target == target.ToDisplayString();

    return (source.Name, target.Name) switch {
      ("Image" or "Bitmap", "IImage") or ("Font", "Font") or ("Cursor", "Cursor") => true,
      var (a, b) => a == b && target.TypeKind != TypeKind.Enum,
    };
  }

  public static string Render(WinFormsMapping mapping, WinFormsReference reference) {
    var all = mapping.Types.Select(t => Of(t, reference)).ToList();
    var placed = all.Where(c => !c.Type.IsBase).OrderBy(c => c.Type.Name, StringComparer.Ordinal).ToList();
    var bases = all.Where(c => c.Type.IsBase).ToList();
    var members = all.SelectMany(c => c.Properties.Concat(c.Events)).ToList();
    int Tier(WinFormsTier tier) => members.Count(m => m.Map?.Tier == tier);
    var text = new StringBuilder();
    text.Append($"""
      # Importing WinForms: the mapping

      <!-- Generated from WinFormsMapping (NativeForms.Design/Import) by WinFormsMappingTests; do not edit.
           Regenerate with NATIVEFORMS_REGENERATE_DOCS=1 after changing the table. -->

      How System.Windows.Forms maps to NativeForms (#235): the table every step of the WinForms importer (#178)
      reads. Mapping version {mapping.Version}; the WinForms side is checked against
      `Microsoft.WindowsDesktop.App.Ref` {reference.Version}, the NativeForms side against the toolkit catalog
      and assembly. The catalog lists what the designer can set: a member WinForms only reads
      (`DataGridView.SelectedRows`) maps onto a toolkit getter, and one WinForms sets needs a toolkit setter.

      A type's own members are the properties and events it declares that the WinForms designer offers (plus
      any the table lists, such as `Name`); inherited ones are counted where they are declared.

      - **mapped**: every own member carries over, or is dropped without a visible difference;
      - **partial**: some own members have no counterpart yet (listed under the type);
      - **unsupported**: NativeForms has no such type, and the fallback applies.

      Every member ends in one tier, in this order of preference (#434, principle 7):

      - **native**: the toolkit has it, under the same name, renamed, or with a converted value (listed as
        *mapped*);
      - **translate**: a rule rewrites it into toolkit code, in `InitializeComponent` and in code-behind: other
        members, several statements, or an event subscription through an adapter that hands the original
        handler the arguments it expects (listed as *translated*, with the rule);
      - **compat**: it keeps its WinForms shape and the `{WinFormsMapping.CompatPackage}` package serves it on top
        of the toolkit; a converted project references the package only when it uses such a member;
      - **drop**: left out, with the reason nothing visible or behavioural is lost.

      *Unsupported* members and those *not mapped yet* are temporary; a test keeps the counts from getting worse
      (`WinFormsCoverage.baseline`).

      Fallbacks (owner decision on #177): a control becomes a **placeholder** panel that names the original
      type, so the layout survives; other code is kept under **`#if WINFORMS_ORIGINAL`**; a **shim** stands in
      only where its behaviour is clear.

      ## Summary

      | Status | Types |
      | --- | ---: |
      | mapped | {placed.Count(c => c.Status == Status.Mapped)} |
      | partial | {placed.Count(c => c.Status == Status.Partial)} |
      | unsupported | {placed.Count(c => c.Status == Status.Unsupported)} |

      | Tier | Members |
      | --- | ---: |
      | native | {Tier(WinFormsTier.Native)} |
      | translate | {Tier(WinFormsTier.Translate)} |
      | compat | {Tier(WinFormsTier.Compat)} |
      | drop | {Tier(WinFormsTier.Drop)} |
      | unsupported | {Tier(WinFormsTier.Unsupported)} |
      | not mapped yet | {members.Count(m => m.Map is null)} |

      | WinForms | NativeForms | Status | Properties | Events |
      | --- | --- | --- | ---: | ---: |

      """);
    foreach (var c in placed)
      text.Append($"| `{c.Type.Name}` | {Code(c.Type.Target)} | {Name(c.Status)} | {Count(c.Properties)} | {Count(c.Events)} |\n");

    text.Append("""

      ## Missing in NativeForms

      | WinForms | Fallback | Why |
      | --- | --- | --- |

      """);
    foreach (var c in placed.Where(c => c.Status == Status.Unsupported))
      text.Append($"| `{c.Type.Name}` | {Name(c.Type.Fallback)} | {c.Type.Note} |\n");

    AppendDefaults(text, mapping);

    text.Append("\n## Controls and components\n");
    foreach (var c in placed.Where(c => c.Type.IsSupported))
      AppendType(text, c);

    text.Append("\n## Base types\n\nMembers declared here apply to every type that derives from them.\n");
    foreach (var c in bases)
      AppendType(text, c);

    text.Append("""

      ## Enums

      | WinForms | NativeForms | Mapped to another member | Without equivalent |
      | --- | --- | --- | --- |

      """);
    foreach (var e in mapping.Enums.OrderBy(e => e.Source, StringComparer.Ordinal)) {
      var renamed = e.Members.Where(m => m.Value is not null && m.Value != m.Key).Select(m => $"`{m.Key}` → `{m.Value}`");
      var lost = e.Members.Where(m => m.Value is null).Select(m => $"`{m.Key}`");
      text.Append($"| `{e.Source}` | `{e.Target}` | {Join(renamed)} | {Join(lost)} |\n");
    }

    AppendDrawing(text, GdiPlusMapping.Default);
    return text.ToString();
  }

  private static readonly string[] _DrawingAreas = ["shapes", "text", "images", "transforms", "clipping", "paths", "gradients", "hatches", "compositing", "pens and brushes", "state", "visual styles"];

  /// <summary>The GDI+ table (#470): what painting code becomes, by area, then type by type.</summary>
  private static void AppendDrawing(StringBuilder text, GdiPlusMapping drawing) {
    text.Append($"""

      ## GDI+ drawing

      Painting code in code-behind (#470): a method, constructor, property or field that names a GDI+ type
      (`System.Drawing`, `System.Drawing.Drawing2D`, `System.Drawing.Text`, `TextRenderer`, `ControlPaint`,
      `System.Windows.Forms.VisualStyles`) or
      reads a `System.Drawing.Graphics` has every such name written as the shim type in
      `{GdiPlusMapping.ShimNamespace}` (package `{WinFormsMapping.CompatPackage}`), which draws through the
      toolkit's `IGraphics`. A handler's `e.Graphics` becomes one `Graphics` around the toolkit's surface for the
      whole call (`using var __graphics = new Graphics(e.Graphics);`), so transforms, clips and saved states last
      as long as they do in WinForms; an expression-bodied member wraps the surface where it reads it.
      `Color`, `Point`, `Size`, `Rectangle` and their `F` variants stay `System.Drawing`'s; `SystemColors`,
      `SystemBrushes` and `SystemPens` read the NativeForms theme in drawing code, while designer files keep
      `System.Drawing.SystemColors`.

      Pens, brushes, string formats, paths, matrices and regions hold no native resource: `using` blocks and
      `Dispose` calls stay as they are and cost nothing, and a pen or brush that is never disposed leaks nothing.
      The shared ones (`Pens.Red`, `SystemBrushes.Control`) cannot be changed, as in GDI+.

      A member that uses a type or member listed as unsupported below, or one the table does not list, is kept
      under `#if WINFORMS_ORIGINAL` and reported with its file and line, naming what it uses. A converted method
      whose drawing then fails on a toolkit member (a `DataGridView` method NativeForms lacks) is kept whole the
      same way, and the project references the package only when converted drawing is compiled.

      | Area | Types | Mapped members | Unsupported members | Unsupported types |
      | --- | ---: | ---: | ---: | --- |

      """);
    foreach (var area in _DrawingAreas) {
      var types = drawing.Types.Where(t => t.Area == area).ToList();
      var members = drawing.Types.SelectMany(t => t.Members.Where(m => m.Area == area)).ToList();
      text.Append($"| {area} | {types.Count(t => t.IsSupported)} | {members.Count(m => m.IsMapped)} | {members.Count(m => !m.IsMapped)} | {Join(types.Where(t => !t.IsSupported).Select(t => $"`{t.Name}`"))} |\n");
    }

    foreach (var area in _DrawingAreas) {
      text.Append($"\n### {char.ToUpperInvariant(area[0])}{area[1..]}\n");
      foreach (var type in drawing.Types.Where(t => t.Area == area)) {
        text.Append($"\n- `{type.Source}` → {(type.Target is null ? "unsupported" : $"`{type.Target}`")}{(type.Note is null ? "" : ": " + type.Note)}\n");
        if (!type.IsSupported)
          continue;
        var unsupported = type.Members.Where(m => !m.IsMapped).ToList();
        if (type.AllMembers)
          text.Append(unsupported.Count == 0 ? "  - mapped: every member\n" : "  - mapped: every member but those below\n");
        else
          foreach (var group in type.Members.Where(m => m.IsMapped).GroupBy(m => m.Area))
            AppendGroup(text, group.Key == type.Area ? "mapped" : $"mapped ({group.Key})", group.Select(m => $"`{m.Source}`"));
        foreach (var group in unsupported.GroupBy(m => m.Area)) {
          text.Append(group.Key == type.Area ? "  - unsupported:\n" : $"  - unsupported ({group.Key}):\n");
          foreach (var m in group)
            text.Append($"    - `{m.Source}`{(m.Note is null ? "" : ": " + m.Note)}\n");
        }
      }
    }
  }

  /// <summary>The defaults the importer writes out because the toolkit starts with another value (#546).</summary>
  private static void AppendDefaults(StringBuilder text, WinFormsMapping mapping) {
    text.Append("""

      ## Defaults written out

      The WinForms designer leaves out every value that equals WinForms' default. Where NativeForms starts
      with another value, the importer writes WinForms' default into `InitializeComponent` for each control
      that does not set the member, so the form keeps its behaviour and the designer shows the value as set.
      A row with a condition applies only to a control that sets one of those members.

      | WinForms | Member | WinForms default, written out | NativeForms default | Only when set |
      | --- | --- | --- | --- | --- |

      """);
    foreach (var type in mapping.Types)
      foreach (var p in type.Properties.Where(p => p.WinFormsDefault is not null))
        text.Append($"| `{type.Name}` | `{p.Source}`{(p.Target is { } target && target != p.Source ? $" → `{target}`" : "")} | `{p.WinFormsDefault!.Replace("System.Windows.Forms.", "", StringComparison.Ordinal)}` | {ToolkitDefault(type, p)} | {Join(p.WinFormsDefaultWhen.Select(w => $"`{w}`"))} |\n");
  }

  /// <summary>What a fresh toolkit control reports for the member, as the toolkit catalog has it.</summary>
  private static string ToolkitDefault(WinFormsTypeMap type, WinFormsMemberMap member) {
    if (type.Target is not { } target || ToolkitCatalog.Catalog.Find(target) is not { } info || info.FindProperty(member.Target ?? member.Source) is not { } property)
      return "–";

    return info.GetDefaultValue(property) switch {
      null => "`null`",
      bool b => b ? "`true`" : "`false`",
      Enum e => $"`{e.GetType().Name}.{e}`",
      System.Drawing.Point p => $"`({p.X}, {p.Y})`",
      var v => $"`{string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0}", v)}`",
    };
  }

  private static void AppendType(StringBuilder text, TypeCoverage c) {
    var type = c.Type;
    text.Append($"\n### `{type.Name}`{(type.Target is null ? "" : $" → `{type.Target}`")}{(type.IsBase ? "" : $" ({Name(c.Status)})")}\n");
    var about = new List<string>();
    if (type.Base is { } @base && @base != "System.ComponentModel.Component")
      about.Add($"Derives from `{@base[(@base.LastIndexOf('.') + 1)..]}`{(type.InheritsMembers ? "" : "; its members do not carry over")}.");
    if (type.Note is { } note)
      about.Add(note);
    if (about.Count > 0)
      text.Append('\n').Append(string.Join(' ', about)).Append('\n');

    AppendMembers(text, "Properties", c.Properties);
    AppendMembers(text, "Events", c.Events);
    if (c.Methods.Count > 0) {
      text.Append("\n- Methods:\n");
      AppendGroup(text, "mapped", c.Methods.Where(m => m.Tier == WinFormsTier.Native && m.Note is null).Select(m => Describe(m.Source, m)));
      AppendNotes(text, "mapped with a difference", c.Methods.Where(m => m.Tier == WinFormsTier.Native && m.Note is not null));
      AppendNotes(text, "translated", c.Methods.Where(m => m.Tier == WinFormsTier.Translate));
      AppendNotes(text, "compat", c.Methods.Where(m => m.Tier == WinFormsTier.Compat));
      AppendNotes(text, "dropped", c.Methods.Where(m => m.Kind == WinFormsMemberKind.Drop));
      AppendNotes(text, "unsupported", c.Methods.Where(m => m.Kind == WinFormsMemberKind.Unsupported));
    }
  }

  private static void AppendMembers(StringBuilder text, string label, IReadOnlyList<Member> members) {
    if (members.Count == 0)
      return;

    text.Append($"\n- {label}:\n");
    AppendGroup(text, "mapped", members.Where(m => m.Map is { Tier: WinFormsTier.Native, Note: null }).Select(m => Describe(m.Name, m.Map!)));
    AppendNotes(text, "mapped with a difference", members.Where(m => m.Map is { Tier: WinFormsTier.Native, Note: not null }).Select(m => m.Map!));
    AppendNotes(text, "translated", members.Where(m => m.Map is { Tier: WinFormsTier.Translate }).Select(m => m.Map!));
    AppendNotes(text, "compat", members.Where(m => m.Map is { Tier: WinFormsTier.Compat }).Select(m => m.Map!));
    AppendNotes(text, "dropped", members.Where(m => m.Map is { Kind: WinFormsMemberKind.Drop }).Select(m => m.Map!));
    AppendNotes(text, "unsupported", members.Where(m => m.Map is { Kind: WinFormsMemberKind.Unsupported }).Select(m => m.Map!));
    AppendGroup(text, "not mapped yet", members.Where(m => m.Map is null).Select(m => $"`{m.Name}`"));
  }

  private static void AppendGroup(StringBuilder text, string heading, IEnumerable<string> items) {
    if (string.Join(", ", items) is { Length: > 0 } list)
      text.Append($"  - {heading}: {list}\n");
  }

  /// <summary>Members with a note (why dropped or unsupported, what a mapping loses), one line each.</summary>
  private static void AppendNotes(StringBuilder text, string heading, IEnumerable<WinFormsMemberMap> members) {
    var list = members.ToList();
    if (list.Count == 0)
      return;

    text.Append($"  - {heading}:\n");
    foreach (var m in list)
      text.Append($"    - {(m.IsMapped ? Describe(m.Source, m with { Note = null }) : $"`{m.Source}`")}{(m.Kind == WinFormsMemberKind.Unsupported ? $" ({Name(m.Fallback)})" : "")}{(m.Note is null ? "" : ": " + m.Note)}\n");
  }

  /// <summary>A mapped member; a collection property filled by a method names it (<c>Items</c> through <c>Items.AddRange</c>).</summary>
  private static string Describe(string name, WinFormsMemberMap m) {
    var details = new List<string>();
    if (m.Source != name)
      details.Add($"through `{m.Source}`");
    if (m.Kind == WinFormsMemberKind.Rename)
      details.Add($"→ `{m.Target}`");
    if (m.Kind == WinFormsMemberKind.Convert)
      details.Add(m.Conversion == WinFormsConversion.EventArgs ? $"handler takes `{m.Args}`" : m.Conversion.ToString().ToLowerInvariant());
    if (m.Translation is { } rule) {
      if (rule.Set is { } set)
        details.Add($"set: `{set}`");
      if (rule.Get is { } get)
        details.Add($"read: `{get}`");
      if (rule.Event is { } e)
        details.Add($"on `{e}`" + (rule.Args is { } args ? $", handler gets `{args}`" : ""));
      if (rule.Call is { } call)
        details.Add($"call: `{call}`");
      if (rule.Structure is { } structure)
        details.Add(structure);
    }
    if (m.Kind == WinFormsMemberKind.Compat)
      details.Add($"from `{WinFormsMapping.CompatPackage}`" + (m.Target == m.Source ? "" : $" as `{m.Target}`"));
    if (m.WinFormsDefault is { } winFormsDefault)
      details.Add($"WinForms default `{winFormsDefault}` written out");

    // Rules name toolkit types in full, so converted code cannot pick up a user's own type; the page does not.
    return details.Count == 0 ? $"`{name}`" : $"`{name}` ({string.Join("; ", details).Replace("global::Hawkynt.NativeForms.", "", StringComparison.Ordinal)})";
  }

  private static string Count(IReadOnlyList<Member> members) => members.Count == 0 ? "–" : $"{members.Count(m => m.IsHandled)}/{members.Count}";

  private static string Join(IEnumerable<string> items) => string.Join(", ", items) is { Length: > 0 } s ? s : "–";

  private static string Code(string? name) => name is null ? "–" : $"`{name}`";

  private static string Name(Status status) => status.ToString().ToLowerInvariant();

  private static string Name(WinFormsFallback fallback) => fallback switch {
    WinFormsFallback.Placeholder => "placeholder",
    WinFormsFallback.ConditionalCode => "`#if WINFORMS_ORIGINAL`",
    WinFormsFallback.Shim => "shim",
    _ => "none",
  };
}
