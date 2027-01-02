using Microsoft.CodeAnalysis;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>A member a WPF type declares, as XAML can set it.</summary>
internal enum WpfMemberForm { Property, Attached, Event }

/// <summary>
/// WPF's side of the mapping: the types a XAML file can name without a prefix and the members they declare, from the reference
/// assemblies the WinForms mapping is checked against too. Metadata only.
/// </summary>
internal sealed class WpfReference {
  /// <summary>One type.</summary>
  /// <param name="Name">Its name in XAML.</param>
  /// <param name="Symbol">The type.</param>
  /// <param name="IsElement">Whether an element can create it; else it is a base type or only the owner of attached members.</param>
  /// <param name="Members">What it declares itself.</param>
  internal sealed record Type(string Name, INamedTypeSymbol Symbol, bool IsElement, IReadOnlyList<(string Name, WpfMemberForm Form)> Members) {
    /// <summary>The names of its base types, the nearest first, its own name included.</summary>
    internal IEnumerable<string> Bases => Chain(this.Symbol).Select(static t => t.Name).Skip(1).Prepend(this.Name);
    internal bool Is(string name) => this.Bases.Contains(name);
    internal bool IsExtension => this.Is("MarkupExtension");
    internal bool IsConverter => this.Symbol.AllInterfaces.Any(static i => i.Name is "IValueConverter" or "IMultiValueConverter");
  }

  private static readonly Lazy<WpfReference> _instance = new(static () => new());
  private static readonly string[] _assemblies = ["PresentationFramework", "PresentationCore", "WindowsBase"];

  private WpfReference() {
    var compilation = WinFormsReference.Instance.WinForms;
    var assemblies = compilation.References.Select(compilation.GetAssemblyOrModuleSymbol).OfType<IAssemblySymbol>().Where(static a => _assemblies.Contains(a.Name)).ToArray();
    var spaces = assemblies.SelectMany(static a => a.GetAttributes())
      .Where(static a => a.AttributeClass?.Name == "XmlnsDefinitionAttribute" && a.ConstructorArguments[0].Value is string uri && uri.EndsWith("/xaml/presentation", StringComparison.Ordinal))
      .Select(static a => (string)a.ConstructorArguments[1].Value!).ToHashSet(StringComparer.Ordinal);
    var types = assemblies.SelectMany(static a => Types(a.GlobalNamespace))
      .Where(t => t is { DeclaredAccessibility: Accessibility.Public, TypeKind: TypeKind.Class, ContainingType: null, IsGenericType: false } && spaces.Contains(t.ContainingNamespace.ToDisplayString()))
      .Where(static t => !Chain(t).Any(static b => b.Name is "EventArgs" or "Attribute" or "Exception" or "TypeConverter" or "AutomationPeer" or "ValueSerializer")).ToArray();
    var elements = types.Where(IsElement).ToHashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);
    var bases = elements.SelectMany(Chain).ToHashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);
    // {Binding} is written without the Extension; an element of the same name keeps it.
    var names = types.Select(static t => t.Name).ToHashSet(StringComparer.Ordinal);
    var language = compilation.GetTypeByMetadataName("System.Windows.Markup.NullExtension")!.ContainingNamespace;
    this.All = [.. types.Where(static t => !t.Name.EndsWith("Collection", StringComparison.Ordinal))
      .Select(t => new Type(t.Name.EndsWith("Extension", StringComparison.Ordinal) && t.Name != "MarkupExtension" && !names.Contains(t.Name[..^9]) ? t.Name[..^9] : t.Name, t, elements.Contains(t), Members(t).ToArray()))
      .Where(t => t.IsElement || t.Members.Any(m => m.Form == WpfMemberForm.Attached || bases.Contains(t.Symbol)))
      .Concat(((string[])["ArrayExtension", "NullExtension", "Reference", "StaticExtension", "TypeExtension"]).Select(n => language.GetTypeMembers(n).Single())
        .Select(static t => new Type("x:" + (t.Name.EndsWith("Extension", StringComparison.Ordinal) ? t.Name[..^9] : t.Name), t, true, [])))
      .OrderBy(static t => t.Name, StringComparer.Ordinal)];
    this.Names = types.SelectMany(Chain).Select(static t => t.Name).Concat(this.All.Select(static t => t.Name)).ToHashSet(StringComparer.Ordinal);
  }

  /// <summary>The shared instance.</summary>
  internal static WpfReference Instance => _instance.Value;

  /// <summary>Every type, by name.</summary>
  internal IReadOnlyList<Type> All { get; }

  /// <summary>The names of the types and of everything they derive from.</summary>
  internal IReadOnlySet<string> Names { get; }

  internal Type? Find(string name) => this.All.FirstOrDefault(t => t.Name == name);

  private static bool IsElement(INamedTypeSymbol type)
    => type is { IsAbstract: false, IsStatic: false } && type.InstanceConstructors.Any(static c => c is { DeclaredAccessibility: Accessibility.Public, Parameters.IsEmpty: true })
      && (Chain(type).Any(static b => b.Name is "DependencyObject" or "MarkupExtension" or "SetterBase" or "FrameworkTemplate" or "ResourceDictionary" or "Style" or "ValidationRule" or "GroupStyle")
        || type.AllInterfaces.Any(static i => i.Name is "IValueConverter" or "IMultiValueConverter" or "ISupportInitialize" or "ICommand")
        || type.Name is "CommandBinding" or "SortDescription" or "PropertyGroupDescription" or "PropertyPath" or "DataTemplateSelector" or "StyleSelector");

  private static IEnumerable<(string, WpfMemberForm)> Members(INamedTypeSymbol type) {
    var own = type.GetMembers();
    foreach (var property in own.OfType<IPropertySymbol>().Where(static p => p is { DeclaredAccessibility: Accessibility.Public, IsStatic: false, IsIndexer: false, IsOverride: false } && !p.Name.Contains('.')))
      if (property.SetMethod is { DeclaredAccessibility: Accessibility.Public } || property.Type.AllInterfaces.Any(static i => i.Name == "IList") && property.Type.SpecialType != SpecialType.System_String)
        yield return (property.Name, WpfMemberForm.Property);
    foreach (var routed in own.OfType<IEventSymbol>().Where(static e => e is { DeclaredAccessibility: Accessibility.Public, IsStatic: false }))
      yield return (routed.Name, WpfMemberForm.Event);
    foreach (var set in own.OfType<IMethodSymbol>().Where(static m => m is { DeclaredAccessibility: Accessibility.Public, IsStatic: true }))
      if (set.Name.StartsWith("Set", StringComparison.Ordinal) && set.Parameters.Length == 2 && type.GetMembers(set.Name[3..] + "Property").Length > 0)
        yield return (set.Name[3..], WpfMemberForm.Attached);
      else if (set.Name.StartsWith("Add", StringComparison.Ordinal) && set.Name.EndsWith("Handler", StringComparison.Ordinal) && set.Name.Length > "AddHandler".Length && set.Parameters.Length == 2
          && own.OfType<IEventSymbol>().All(e => e.Name != set.Name[3..^7]))
        yield return (set.Name[3..^7], WpfMemberForm.Event);
      // A collection to fill, such as VisualStateGroups.
      else if (set.Name.StartsWith("Get", StringComparison.Ordinal) && set.Parameters.Length == 1 && set.ReturnType.AllInterfaces.Append(set.ReturnType).Any(static i => i.Name == "IList") && type.GetMembers("Set" + set.Name[3..]).IsEmpty)
        yield return (set.Name[3..], WpfMemberForm.Attached);
  }

  private static IEnumerable<INamedTypeSymbol> Types(INamespaceSymbol space) => space.GetTypeMembers().Concat(space.GetNamespaceMembers().SelectMany(Types));

  private static IEnumerable<INamedTypeSymbol> Chain(INamedTypeSymbol type) {
    for (var t = type; t is not null && t.SpecialType != SpecialType.System_Object; t = t.BaseType)
      yield return t;
  }
}
