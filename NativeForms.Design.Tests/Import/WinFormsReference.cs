using System.Reflection;
using Hawkynt.NativeForms.ComponentModel;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>
/// Both sides of the WinForms mapping as Roslyn symbols: WinForms from the
/// <c>Microsoft.WindowsDesktop.App.Ref</c> reference assemblies the test project downloads, NativeForms from
/// the toolkit assembly. Metadata only; nothing of WinForms is loaded or run.
/// </summary>
internal sealed class WinFormsReference {
  private static readonly Lazy<WinFormsReference> _instance = new(static () => new());

  private WinFormsReference() {
    var metadata = typeof(WinFormsReference).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().ToDictionary(a => a.Key, a => a.Value);
    this.Folder = metadata["WindowsDesktopRef"]!;
    this.Version = metadata["WindowsDesktopRefVersion"]!;
    if (!File.Exists(Path.Combine(this.Folder, "System.Windows.Forms.dll")))
      throw new InvalidOperationException($"The WinForms reference assemblies are missing at {this.Folder}; restore the test project.");

    // The platform's own assemblies resolve what the reference assemblies point at (Component, Color);
    // a name both have comes from the reference pack.
    var platform = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator).Where(File.Exists).ToList();
    var winForms = Directory.GetFiles(this.Folder, "*.dll").ToList();
    var names = winForms.Select(Path.GetFileName).ToHashSet(StringComparer.OrdinalIgnoreCase);
    this.WinForms = CSharpCompilation.Create("WinForms", references: winForms.Concat(platform.Where(p => !names.Contains(Path.GetFileName(p)))).Select(static p => MetadataReference.CreateFromFile(p)));

    var toolkit = platform.ToHashSet(StringComparer.OrdinalIgnoreCase);
    toolkit.Add(typeof(Control).Assembly.Location);
    toolkit.Add(typeof(WinForms.ControlCompat).Assembly.Location);
    toolkit.Add(typeof(Charting.Chart).Assembly.Location);
    toolkit.Add(typeof(Diagrams.DiagramControl).Assembly.Location);
    toolkit.Add(typeof(Charting.WinForms.ChartExtensions).Assembly.Location);
    toolkit.Add(typeof(Diagrams.WinForms.GraphicsDiagramRenderer).Assembly.Location);
    this.Toolkit = CSharpCompilation.Create("Toolkit", references: toolkit.Select(static p => MetadataReference.CreateFromFile(p)));
  }

  /// <summary>The shared instance.</summary>
  public static WinFormsReference Instance => _instance.Value;

  /// <summary>The reference pack's folder.</summary>
  public string Folder { get; }

  /// <summary>The reference pack's version.</summary>
  public string Version { get; }

  /// <summary>A compilation that sees System.Windows.Forms.</summary>
  public CSharpCompilation WinForms { get; }

  /// <summary>A compilation that sees the toolkit.</summary>
  public CSharpCompilation Toolkit { get; }

  /// <summary>A WinForms type by full name.</summary>
  public INamedTypeSymbol? Source(string fullName) => this.WinForms.GetTypeByMetadataName(fullName);

  /// <summary>A toolkit type by its name in <c>Hawkynt.NativeForms</c> (<c>Button</c>, <c>Printing.PrintDocument</c>) or by full name.</summary>
  public INamedTypeSymbol? Target(string name)
    => this.Toolkit.GetTypeByMetadataName(name.StartsWith("Hawkynt.", StringComparison.Ordinal) || name.StartsWith("System.", StringComparison.Ordinal) ? name : "Hawkynt.NativeForms." + name);

  /// <summary>A property of a type or its base types.</summary>
  public static IPropertySymbol? Property(ITypeSymbol type, string name) => Member<IPropertySymbol>(type, name);

  /// <summary>An event of a type or its base types.</summary>
  public static IEventSymbol? Event(ITypeSymbol type, string name) => Member<IEventSymbol>(type, name);

  /// <summary>
  /// Whether a method path resolves: <c>SuspendLayout</c>, <c>Items.AddRange</c> (a property, then a method
  /// of its type or interfaces), or <c>ISupportInitialize.BeginInit</c> (an interface the type implements).
  /// </summary>
  public static bool HasMethod(ITypeSymbol type, string path) {
    var parts = path.Split('.');
    if (parts is ["ISupportInitialize", var initMethod])
      return type.AllInterfaces.Any(i => i.ToDisplayString() == "System.ComponentModel.ISupportInitialize" && i.GetMembers(initMethod).Any());

    var current = type;
    foreach (var part in parts[..^1]) {
      if (Property(current, part)?.Type is not { } next)
        return false;

      current = next;
    }

    var method = parts[^1];
    for (var t = current; t is not null; t = t.BaseType)
      if (t.GetMembers(method).OfType<IMethodSymbol>().Any(m => m.DeclaredAccessibility == Accessibility.Public))
        return true;

    return current.AllInterfaces.Any(i => i.GetMembers(method).OfType<IMethodSymbol>().Any());
  }

  /// <summary>The argument type of an event's handler (<c>MouseEventArgs</c>), by simple name.</summary>
  public static string? ArgsOf(IEventSymbol e) => (e.Type as INamedTypeSymbol)?.DelegateInvokeMethod?.Parameters.LastOrDefault()?.Type.Name;

  /// <summary>
  /// Whether a handler of <paramref name="source"/> binds to <paramref name="target"/> unchanged: the toolkit's
  /// arguments derive from the WinForms ones (Closing's CancelEventArgs and FormClosing's FormClosingEventArgs).
  /// </summary>
  public static bool HandlerBinds(IEventSymbol source, IEventSymbol target) {
    var from = (source.Type as INamedTypeSymbol)?.DelegateInvokeMethod?.Parameters.LastOrDefault()?.Type.ToDisplayString();
    for (var t = (target.Type as INamedTypeSymbol)?.DelegateInvokeMethod?.Parameters.LastOrDefault()?.Type; t is not null; t = t.BaseType)
      if (t.ToDisplayString() == from)
        return true;
    return false;
  }

  /// <summary>
  /// The properties and events a type declares that the WinForms designer offers: public, settable (or a
  /// collection the designer fills), not hidden, and not already offered by a base type.
  /// </summary>
  public static (IReadOnlyList<IPropertySymbol> Properties, IReadOnlyList<IEventSymbol> Events) Designable(INamedTypeSymbol type) {
    var properties = type.GetMembers().OfType<IPropertySymbol>()
      .Where(p => p.DeclaredAccessibility == Accessibility.Public && !p.IsStatic && !p.IsIndexer
        && (p.SetMethod is { DeclaredAccessibility: Accessibility.Public } || IsContent(p)) && !IsHidden(p) && !IsOfferedByBase(p))
      .OrderBy(p => p.Name, StringComparer.Ordinal).ToList();
    var events = type.GetMembers().OfType<IEventSymbol>()
      .Where(e => e.DeclaredAccessibility == Accessibility.Public && !e.IsStatic && !IsHidden(e) && !IsOfferedByBase(e))
      .OrderBy(e => e.Name, StringComparer.Ordinal).ToList();
    return (properties, events);
  }

  internal static bool IsHidden(ISymbol symbol) => symbol.GetAttributes().Any(a => a.AttributeClass?.Name switch {
    "BrowsableAttribute" => a.ConstructorArguments is [{ Value: false }],
    "EditorBrowsableAttribute" => a.ConstructorArguments is [{ Value: 1 }],
    "ObsoleteAttribute" => true,
    _ => false,
  });

  private static bool IsContent(IPropertySymbol property)
    => property.GetAttributes().Any(a => a.AttributeClass?.Name == "DesignerSerializationVisibilityAttribute" && a.ConstructorArguments is [{ Value: 2 }]);

  private static bool IsOfferedByBase(ISymbol symbol) {
    for (var b = symbol.ContainingType.BaseType; b is not null; b = b.BaseType)
      if (b.GetMembers(symbol.Name).Any(m => m.DeclaredAccessibility == Accessibility.Public && !IsHidden(m)))
        return true;

    return false;
  }

  private static T? Member<T>(ITypeSymbol type, string name) where T : class, ISymbol {
    for (var t = type; t is not null; t = t.BaseType)
      if (t.GetMembers(name).OfType<T>().FirstOrDefault(m => m.DeclaredAccessibility == Accessibility.Public) is { } member)
        return member;

    return null;
  }
}

/// <summary>Checks a <see cref="WinFormsMapping"/> against both sides; every problem is one line.</summary>
internal static partial class WinFormsMappingValidator {
  /// <summary>Same-meaning properties whose types differ by name only.</summary>
  private static readonly HashSet<(string Source, string Target)> _compatible = [
    ("IButtonControl", "Button"),   // AcceptButton, CancelButton: NativeForms buttons are the only button controls.
    ("Object", "IEnumerable"),      // DataSource
    ("DataGridViewRow", "DataGridViewRowTemplate"), // RowTemplate: NativeForms rows are items, so the template is no row.
    ("ContextMenu", "ContextMenuStrip"), // Control.ContextMenu: the .NET Framework menu becomes the strip (#468).
    ("ObjectCollection", "ObservableList"), // A grid combo column's Items: Add, AddRange, Insert, Remove, Clear and the indexer carry over.
    ("ContainerControl", "Control"), // ErrorProvider.ContainerControl: the form or user control the designer assigns is a Control (#769).
    ("StatusBarPanelCollection", "ToolStripItemCollection"), // StatusBar.Panels: the panels are the status strip's labels (#762).
    ("ToolBarButtonCollection", "ToolStripItemCollection"), // ToolBar.Buttons: the buttons are the tool strip's items (#762).
  ];

  public static IReadOnlyList<string> Validate(WinFormsMapping mapping, DesignerCatalog catalog, WinFormsReference reference) {
    var problems = new List<string>();
    foreach (var type in mapping.Types)
      ValidateSourceSide(mapping, type, reference, problems);

    foreach (var type in mapping.Types.Where(t => t.IsSupported))
      ValidateTargetSide(mapping, type, catalog, reference, problems);

    foreach (var e in mapping.Enums)
      ValidateEnum(e, reference, problems);

    foreach (var type in mapping.Types.Where(t => !IsOutsideReferencePack(t)))
      ValidateDefaults(type, reference, problems);

    return problems;
  }

  /// <summary>WinForms types from outside the reference pack (a separate package), checked by name only.</summary>
  public static bool IsOutsideReferencePack(WinFormsTypeMap type) => IsOutsideReferencePack(type.Source) || type.IsThirdParty;

  /// <summary>Whether a WinForms type or enum name is from outside the reference pack.</summary>
  public static bool IsOutsideReferencePack(string source)
    => source.StartsWith("System.Windows.Forms.DataVisualization.", StringComparison.Ordinal);

  private static void ValidateSourceSide(WinFormsMapping mapping, WinFormsTypeMap type, WinFormsReference reference, List<string> problems) {
    if (type.Base is { } @base && mapping.FindType(@base) is null)
      problems.Add($"{type.Source}: the base {@base} has no entry.");

    foreach (var m in type.Properties.Concat(type.Events).Concat(type.Methods))
      CheckKind(type, m, problems);

    if (IsOutsideReferencePack(type))
      return;

    if (reference.Source(type.Source) is not { } source) {
      problems.Add($"{type.Source}: no such WinForms type.");
      return;
    }

    var actualBase = source.BaseType?.ToDisplayString(SymbolDisplayFormat.CSharpErrorMessageFormat.WithMiscellaneousOptions(SymbolDisplayMiscellaneousOptions.None));
    if (type.Base != (type.Source == "System.ComponentModel.Component" ? null : actualBase))
      problems.Add($"{type.Source}: the base is {actualBase}, not {type.Base ?? "(none)"}.");

    foreach (var p in type.Properties)
      if (WinFormsReference.Property(source, p.Source) is null)
        problems.Add($"{type.Name}.{p.Source}: no such WinForms property.");

    foreach (var e in type.Events)
      if (WinFormsReference.Event(source, e.Source) is null)
        problems.Add($"{type.Name}.{e.Source}: no such WinForms event.");

    foreach (var m in type.Methods)
      if (!WinFormsReference.HasMethod(source, m.Source))
        problems.Add($"{type.Name}.{m.Source}: no such WinForms method.");
  }

  private static void CheckKind(WinFormsTypeMap type, WinFormsMemberMap m, List<string> problems) {
    var where = $"{type.Name}.{m.Source}";
    if (m.IsMapped && m.Kind != WinFormsMemberKind.Translate && string.IsNullOrEmpty(m.Target))
      problems.Add($"{where}: a {m.Kind} mapping needs a target.");
    if ((m.Kind == WinFormsMemberKind.Translate) != (m.Translation is not null))
      problems.Add($"{where}: a translation rule goes with a Translate mapping.");
    if (m.Kind == WinFormsMemberKind.Translate && m.Target is not null)
      problems.Add($"{where}: a Translate mapping names its code in the rule, not as a target.");
    if (!m.IsMapped && (m.Target is not null || string.IsNullOrWhiteSpace(m.Note)))
      problems.Add($"{where}: a {m.Kind} mapping has no target and needs a reason.");
    if (m.Kind == WinFormsMemberKind.Unsupported && m.Fallback == WinFormsFallback.None)
      problems.Add($"{where}: an unsupported member needs a fallback.");
    if (m.Kind == WinFormsMemberKind.Convert && m.Conversion == WinFormsConversion.None)
      problems.Add($"{where}: a conversion needs its kind.");
    if ((m.Conversion == WinFormsConversion.EventArgs) != (m.Args is not null))
      problems.Add($"{where}: handler arguments go with an EventArgs conversion.");
  }

  /// <summary>An element with settings of its own (Chart.BorderSkin) that the toolkit keeps out of its designer on purpose; for a type outside the reference pack nothing else tells.</summary>
  private static bool IsHiddenElement(IPropertySymbol property)
    => property.Type is INamedTypeSymbol { TypeKind: TypeKind.Class } type && type.ContainingNamespace.ToDisplayString().StartsWith("Hawkynt.", StringComparison.Ordinal)
      && property.GetAttributes().Any(static a => a.AttributeClass?.Name == "DesignerBrowsableAttribute" && a.ConstructorArguments is [{ Value: false }]);

  private static void ValidateTargetSide(WinFormsMapping mapping, WinFormsTypeMap type, DesignerCatalog catalog, WinFormsReference reference, List<string> problems) {
    if (reference.Target(type.Target!) is not { } target) {
      problems.Add($"{type.Source}: no toolkit type {type.Target}.");
      return;
    }

    // A catalogued control must offer every mapped member the WinForms designer offers in the catalog, so the
    // designer can show it. The catalog lists settable properties only: a member WinForms just reads (SelectedRows)
    // maps onto a getter, one only code sets (CurrentCell) needs no catalog entry, and a member WinForms sets needs
    // a toolkit setter.
    var info = catalog.Types.FirstOrDefault(t => t.FullName == target.ToDisplayString());
    var source = IsOutsideReferencePack(type) ? null : reference.Source(type.Source);
    ValidateTiers(mapping, type, target, reference, problems);
    foreach (var p in mapping.Effective(type.Source, static t => t.Properties).Where(p => p.Tier == WinFormsTier.Native)) {
      var where = $"{type.Name}.{p.Source} → {type.Target}.{p.Target}";
      var targetProperty = WinFormsReference.Property(target, p.Target!);
      var sourceProperty = source is null ? null : WinFormsReference.Property(source, p.Source);
      if (targetProperty is null)
        problems.Add($"{where}: no such toolkit property.");
      else if (!IsSettable(targetProperty)) {
        if (sourceProperty is not null && IsSettable(sourceProperty))
          problems.Add($"{where}: WinForms sets it, the toolkit's has no setter.");
      } else if (info is not null && !type.IsBase && (sourceProperty ?? InheritedProperty(mapping, type, p.Source, reference)) is var offered
                 && (offered is null ? !IsHiddenElement(targetProperty) : IsOfferedByDesigner(offered)) && info.FindProperty(p.Target!) is null)
        problems.Add($"{where}: not in the toolkit catalog.");

      if (sourceProperty is null || targetProperty is null)
        continue;

      CheckValue(mapping, where, p, sourceProperty.Type, targetProperty.Type, problems);
    }

    foreach (var e in mapping.Effective(type.Source, static t => t.Events).Where(e => e.Tier == WinFormsTier.Native)) {
      var where = $"{type.Name}.{e.Source} → {type.Target}.{e.Target}";
      var targetEvent = WinFormsReference.Event(target, e.Target!);
      if (targetEvent is null) {
        problems.Add($"{where}: no such toolkit event.");
        continue;
      }

      if (info is not null && !type.IsBase && info.FindEvent(e.Target!) is null)
        problems.Add($"{where}: not in the toolkit catalog.");

      if (source is null || WinFormsReference.Event(source, e.Source) is not { } sourceEvent)
        continue;

      var (from, to) = (WinFormsReference.ArgsOf(sourceEvent), WinFormsReference.ArgsOf(targetEvent));
      var expected = e.Conversion == WinFormsConversion.EventArgs ? e.Args : from;
      if (to != expected && !(e.Conversion != WinFormsConversion.EventArgs && WinFormsReference.HandlerBinds(sourceEvent, targetEvent)))
        problems.Add($"{where}: the handler takes {to}, the table says {expected}.");
    }

    foreach (var m in mapping.Effective(type.Source, static t => t.Methods).Where(m => m.Tier == WinFormsTier.Native))
      if (!WinFormsReference.HasMethod(target, m.Target!))
        problems.Add($"{type.Name}.{m.Source} → {type.Target}.{m.Target}: no such toolkit method.");
  }

  /// <summary>Whether the WinForms designer offers the property: settable and not hidden from it (<c>CurrentCell</c> is
  /// set by code only, so the toolkit's need not be in the catalog).</summary>
  /// <summary>
  /// The WinForms property a third-party type inherits a row for from a WinForms base (<c>KryptonForm</c> takes
  /// <c>ContainerControl.ActiveControl</c>), so the designer check sees whether WinForms' designer offers it; <see langword="null"/>
  /// for a type of the reference pack or a member no WinForms base declares.
  /// </summary>
  private static IPropertySymbol? InheritedProperty(WinFormsMapping mapping, WinFormsTypeMap type, string name, WinFormsReference reference) {
    if (!IsOutsideReferencePack(type))
      return null;

    foreach (var t in mapping.Lineage(type.Source))
      if (!IsOutsideReferencePack(t) && reference.Source(t.Source) is { } declared && WinFormsReference.Property(declared, name) is { } property)
        return property;

    return null;
  }

  private static bool IsOfferedByDesigner(IPropertySymbol property) => IsSettable(property) && !WinFormsReference.IsHidden(property);

  /// <summary>Whether code outside the type can assign the property: a public setter that is not init-only.</summary>
  private static bool IsSettable(IPropertySymbol property) => property.SetMethod is { DeclaredAccessibility: Accessibility.Public, IsInitOnly: false };

  private static void CheckValue(WinFormsMapping mapping, string where, WinFormsMemberMap p, ITypeSymbol from, ITypeSymbol to, List<string> problems) {
    var (fromName, toName) = (Plain(from).Name, Plain(to).Name);
    switch (p.Conversion) {
      case WinFormsConversion.Enum:
        if (from.TypeKind != TypeKind.Enum)
          problems.Add($"{where}: {fromName} is not an enum.");
        else if (mapping.FindEnum(from.ToDisplayString()) is not { } map)
          problems.Add($"{where}: no enum map for {from.ToDisplayString()}.");
        else if (map.Target != Plain(to).ToDisplayString())
          problems.Add($"{where}: the enum map goes to {map.Target}, the property is {Plain(to).ToDisplayString()}.");
        break;
      case WinFormsConversion.None:
        // A framework enum both sides use (Environment.SpecialFolder) carries its values over as they are.
        if (from.TypeKind == TypeKind.Enum && !IsSharedFrameworkType(from, to))
          problems.Add($"{where}: {fromName} is an enum and needs the Enum conversion.");
        else if (fromName != toName && !_compatible.Contains((fromName, toName)))
          problems.Add($"{where}: {fromName} and {toName} differ and need a conversion.");
        break;
      case WinFormsConversion.Font when toName != "Font":
      case WinFormsConversion.Image when toName != "IImage":
      case WinFormsConversion.Cursor when toName != "Cursor":
      case WinFormsConversion.Uri when toName != "String":
      case WinFormsConversion.Shortcut when toName != "Keys" || fromName != "Shortcut":
        problems.Add($"{where}: a {p.Conversion} conversion cannot produce {toName}.");
        break;
    }
  }

  /// <summary>Whether both sides name the same type from outside Windows Forms and the toolkit.</summary>
  private static bool IsSharedFrameworkType(ITypeSymbol from, ITypeSymbol to) {
    var name = Plain(from).ToDisplayString();
    return name == Plain(to).ToDisplayString()
        && name.StartsWith("System.", StringComparison.Ordinal)
        && !name.StartsWith("System.Windows.Forms.", StringComparison.Ordinal);
  }

  internal static ITypeSymbol Plain(ITypeSymbol type)
    => type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } n ? n.TypeArguments[0] : type.WithNullableAnnotation(NullableAnnotation.NotAnnotated);

  private static void ValidateEnum(WinFormsEnumMap map, WinFormsReference reference, List<string> problems) {
    var source = reference.Source(map.Source);
    var target = reference.Target(map.Target);
    if (!WinFormsMapping.IsFramework(map.Source) || IsOutsideReferencePack(map.Source)) {
      // A third-party enum (#473) or one of the DataVisualization package is known by the names its mapping lists; only the toolkit side is checked.
      if (target is not { TypeKind: TypeKind.Enum }) {
        problems.Add($"{map.Source}: no toolkit enum {map.Target}.");
        return;
      }

      var members = target.GetMembers().OfType<IFieldSymbol>().Where(f => f.IsConst).Select(f => f.Name).ToHashSet();
      foreach (var twice in map.Members.GroupBy(m => m.Key).Where(g => g.Count() > 1))
        problems.Add($"{map.Source}.{twice.Key}: listed twice.");
      foreach (var (from, to) in map.Members)
        if (to is not null && !members.Contains(to))
          problems.Add($"{map.Source}.{from} → {map.Target}.{to}: no such toolkit member.");
      return;
    }

    if (source is not { TypeKind: TypeKind.Enum }) {
      problems.Add($"{map.Source}: no such WinForms enum.");
      return;
    }

    if (target is not { TypeKind: TypeKind.Enum }) {
      problems.Add($"{map.Source}: no toolkit enum {map.Target}.");
      return;
    }

    var sourceMembers = source.GetMembers().OfType<IFieldSymbol>().Where(f => f.IsConst).Select(f => f.Name).ToList();
    var listed = map.Members.Select(m => m.Key).ToList();
    foreach (var missing in sourceMembers.Except(listed))
      problems.Add($"{map.Source}.{missing}: not listed.");
    foreach (var extra in listed.Except(sourceMembers))
      problems.Add($"{map.Source}.{extra}: no such member.");
    foreach (var twice in listed.GroupBy(m => m).Where(g => g.Count() > 1))
      problems.Add($"{map.Source}.{twice.Key}: listed twice.");

    var targetMembers = target.GetMembers().OfType<IFieldSymbol>().Where(f => f.IsConst).Select(f => f.Name).ToHashSet();
    foreach (var (from, to) in map.Members)
      if (to is not null && !targetMembers.Contains(to))
        problems.Add($"{map.Source}.{from} → {map.Target}.{to}: no such toolkit member.");
  }
}
