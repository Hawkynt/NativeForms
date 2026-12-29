using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

// Writes the type tables of the XAML front end (NativeForms.Design/Import/Xaml/Types) from the frameworks' own assemblies:
// names, base types, content properties, properties, attached properties, events, collection items and enumeration values.
// dotnet run --project tests/xaml-model/types -- <folder>
var packages = Environment.GetEnvironmentVariable("NUGET_PACKAGES") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".nuget", "packages");
var platform = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator).Where(p => Path.GetFileName(p).StartsWith("System.", StringComparison.Ordinal) || p.EndsWith("netstandard.dll", StringComparison.Ordinal)).ToArray();
string Package(string id, string version, string path) => Path.Combine(packages, id, version, path);
string[] Reference(string folder) => Directory.GetFiles(folder, "*.dll");

var output = args[0];
Write("wpf", "Microsoft.WindowsDesktop.App.Ref 10.0.10", ["System.Windows.DependencyObject"],
  Reference(Package("microsoft.windowsdesktop.app.ref", "10.0.10", "ref/net10.0")),
  name => name is "PresentationFramework" or "WindowsFormsIntegration" or "PresentationCore" or "WindowsBase" or "System.Xaml", null);
Write("winui", "Microsoft.WindowsAppSDK.WinUI 1.8.251105000, then types only Microsoft.Windows.SDK.Contracts 10.0.26100.9457 has", ["Microsoft.UI.Xaml.DependencyObject", "Windows.UI.Xaml.DependencyObject"],
  [Package("microsoft.windowsappsdk.winui", "1.8.251105000", "metadata/Microsoft.UI.Xaml.winmd"), .. Directory.GetFiles(Package("microsoft.windows.sdk.contracts", "10.0.26100.9457", "ref/netstandard2.0"), "*.winmd")],
  name => name is "Microsoft.UI.Xaml" or "Windows.Foundation.UniversalApiContract",
  space => space.StartsWith("Microsoft.UI.Xaml", StringComparison.Ordinal) || space.StartsWith("Windows.UI.Xaml", StringComparison.Ordinal));
Write("maui", "Microsoft.Maui.Controls.Core 10.0.20, then types only Xamarin.Forms 5.0.0.2662 has", ["Microsoft.Maui.Controls.BindableObject", "Xamarin.Forms.BindableObject"],
  [Package("microsoft.maui.controls.core", "10.0.20", "lib/net10.0/Microsoft.Maui.Controls.dll"), Package("microsoft.maui.core", "10.0.20", "lib/net10.0/Microsoft.Maui.dll"),
    Package("microsoft.maui.graphics", "10.0.20", "lib/net10.0/Microsoft.Maui.Graphics.dll"), Package("microsoft.maui.controls.xaml", "10.0.20", "lib/net10.0/Microsoft.Maui.Controls.Xaml.dll"),
    Package("xamarin.forms", "5.0.0.2662", "lib/netstandard2.0/Xamarin.Forms.Core.dll"), Package("xamarin.forms", "5.0.0.2662", "lib/netstandard2.0/Xamarin.Forms.Xaml.dll")],
  name => name is "Microsoft.Maui.Controls" or "Microsoft.Maui" or "Microsoft.Maui.Graphics" or "Microsoft.Maui.Controls.Xaml" or "Xamarin.Forms.Core" or "Xamarin.Forms.Xaml",
  null);

void Write(string file, string source, string[] roots, string[] assemblies, Func<string, bool> own, Func<string, bool>? spaces) {
  var compilation = CSharpCompilation.Create("types", references: assemblies.Concat(platform.Where(p => !assemblies.Any(a => Path.GetFileName(a) == Path.GetFileName(p)))).Select(p => MetadataReference.CreateFromFile(p)));
  var order = compilation.References.Select(compilation.GetAssemblyOrModuleSymbol).OfType<IAssemblySymbol>().Where(a => own(a.Name))
    .OrderBy(a => Array.FindIndex(assemblies, p => Path.GetFileNameWithoutExtension(p) == a.Name)).ToArray();
  // The namespaces the framework's default XAML namespace covers.
  var mapped = order.SelectMany(a => a.GetAttributes()).Where(a => a.AttributeClass?.Name == "XmlnsDefinitionAttribute" && a.ConstructorArguments is [{ Value: string uri }, { Value: string }, ..]
      && (uri.EndsWith("/xaml/presentation", StringComparison.Ordinal) || uri.EndsWith("/dotnet/2021/maui", StringComparison.Ordinal) || uri.EndsWith("/2014/forms", StringComparison.Ordinal)))
    .Select(a => (string)a.ConstructorArguments[1].Value!).ToHashSet(StringComparer.Ordinal);
  bool InNamespace(INamedTypeSymbol type) => type.ContainingNamespace.ToDisplayString() is var space && (spaces?.Invoke(space) ?? mapped.Contains(space));

  var all = order.SelectMany(a => Types(a.GlobalNamespace)).Where(t => t is { DeclaredAccessibility: Accessibility.Public, ContainingType: null }).ToArray();
  var pending = new Queue<INamedTypeSymbol>(all.Where(t => InNamespace(t) && t.TypeKind == TypeKind.Class && !t.IsStatic
    && (Bases(t).Any(b => roots.Contains(b.ToDisplayString()) || b.Name is "MarkupExtension" or "SetterBase" or "TriggerBase" or "FrameworkTemplate" or "ElementTemplate")
      || t.InstanceConstructors.Any(c => c.Parameters.IsEmpty && c.DeclaredAccessibility == Accessibility.Public)
      || t.AllInterfaces.Any(i => i.Name == "IMarkupExtension"))
    && !Bases(t).Any(b => b.Name is "EventArgs" or "Attribute" or "Exception" or "TypeConverter" or "AutomationPeer")));
  foreach (var owner in all.Where(t => InNamespace(t) && t.TypeKind == TypeKind.Class && Attached(t).Any()))
    pending.Enqueue(owner);

  var written = new Dictionary<string, INamedTypeSymbol>(StringComparer.Ordinal);
  while (pending.TryDequeue(out var type)) {
    // WinUI's metadata names the system's types by an assembly that is not the one that has them.
    if (type.TypeKind == TypeKind.Error)
      type = order.Select(a => a.GetTypeByMetadataName(type.ToDisplayString())).FirstOrDefault(t => t is not null) ?? type;
    if (!own(type.ContainingAssembly?.Name ?? "") || Bases(type).Any(b => b.Name is "Delegate" or "AutomationPeer")
        || !written.TryAdd(Name(type), type))
      continue;
    if (type.BaseType is { } parent)
      pending.Enqueue(parent);
    foreach (var member in Properties(type).Select(p => p.Type).Concat(Attached(type).Select(a => a.Type)))
      foreach (var used in Named(member))
        pending.Enqueue(used);
    if (type.TypeKind != TypeKind.Enum && Item(type) is { } item)
      foreach (var used in Named(item))
        pending.Enqueue(used);
  }

  var text = new StringBuilder($"# {source}\n# Written by tests/xaml-model/types; see XamlDialect for the format.\n");
  foreach (var (name, type) in written.OrderBy(t => t.Key, StringComparer.Ordinal))
    text.Append(Line(name, type)).Append('\n');
  Directory.CreateDirectory(output);
  File.WriteAllText(Path.Combine(output, file + ".txt"), text.ToString());
  Console.WriteLine($"{file}: {written.Count} types, {text.Length} characters");

  string Line(string name, INamedTypeSymbol type) {
    if (type.TypeKind == TypeKind.Enum)
      return $"{(type.GetAttributes().Any(a => a.AttributeClass?.Name == "FlagsAttribute") ? "flags" : "enum")} {name};{string.Join(';', Values(type))}";

    var parts = new List<string> { type.BaseType is { SpecialType: SpecialType.None } parent && parent.Name is not ("ValueType" or "MarshalByRefObject") ? $"{name}:{Name(parent)}" : name };
    var attributes = type.GetAttributes();
    if (attributes.FirstOrDefault(a => a.AttributeClass?.Name == "ContentPropertyAttribute") is { } content
        && (content.ConstructorArguments.Select(c => c.Value).Concat(content.NamedArguments.Select(n => n.Value.Value)).OfType<string>().FirstOrDefault() is { Length: > 0 } property))
      parts.Add("=" + property);
    if (attributes.Any(a => a.AttributeClass?.Name == "TrimSurroundingWhitespaceAttribute"))
      parts.Add("!trim");
    if (attributes.Any(a => a.AttributeClass?.Name == "WhitespaceSignificantCollectionAttribute"))
      parts.Add("!space");
    if (Item(type) is { } item && !type.AllInterfaces.Any(i => i.Name is "IDictionary") && type.Name != "ResourceDictionary")
      parts.Add("*" + Name(item));
    parts.AddRange(attributes.Where(a => a.AttributeClass?.Name == "ContentWrapperAttribute").Select(a => "~" + ((INamedTypeSymbol)a.ConstructorArguments[0].Value!).Name));
    // What a markup extension's values without a name set, in order.
    if (Bases(type).Any(b => b.Name == "MarkupExtension") && type.InstanceConstructors.Where(c => c.DeclaredAccessibility == Accessibility.Public).MaxBy(c => c.Parameters.Length) is { Parameters.Length: > 0 } longest)
      parts.Add("^" + string.Join(',', longest.Parameters.Select(p => char.ToUpperInvariant(p.Name[0]) + p.Name[1..])));
    parts.AddRange(Properties(type).Select(p => $"{p.Name} {Name(p.Type)}"));
    parts.AddRange(Attached(type).Select(a => $"@{a.Name} {Name(a.Type)}"));
    // An attached event has a static AddXHandler instead.
    parts.AddRange(type.GetMembers().OfType<IEventSymbol>().Where(e => e is { DeclaredAccessibility: Accessibility.Public, IsStatic: false }).Select(e => e.Name)
      .Concat(type.GetMembers().OfType<IMethodSymbol>().Where(m => m is { DeclaredAccessibility: Accessibility.Public, IsStatic: true } && m.Name.StartsWith("Add", StringComparison.Ordinal)
        && m.Name.EndsWith("Handler", StringComparison.Ordinal) && m.Name.Length > "AddHandler".Length).Select(m => m.Name[3..^7])).Distinct().Select(e => "+" + e));
    return string.Join(';', parts);
  }
}

// A value that is not one more than the one before follows its name, as in C#.
static IEnumerable<string> Values(INamedTypeSymbol type) {
  var next = 0L;
  foreach (var field in type.GetMembers().OfType<IFieldSymbol>().Where(f => f.HasConstantValue)) {
    var value = field.ConstantValue is ulong or uint ? (long)Convert.ToUInt64(field.ConstantValue) : Convert.ToInt64(field.ConstantValue);
    yield return value == next ? field.Name : $"{field.Name}={value}";
    next = value + 1;
  }
}

static IEnumerable<INamedTypeSymbol> Types(INamespaceSymbol space)
  => space.GetTypeMembers().Concat(space.GetNamespaceMembers().SelectMany(Types));

static IEnumerable<INamedTypeSymbol> Bases(INamedTypeSymbol type) {
  for (var t = type; t is not null; t = t.BaseType)
    yield return t;
}

static IEnumerable<IPropertySymbol> Properties(INamedTypeSymbol type)
  => type.TypeKind is TypeKind.Enum ? [] : type.GetMembers().OfType<IPropertySymbol>().Where(p => p is { DeclaredAccessibility: Accessibility.Public, IsStatic: false, IsIndexer: false, IsOverride: false }
    && !p.Name.Contains('.') && (p.SetMethod is { DeclaredAccessibility: Accessibility.Public } || p.Type is INamedTypeSymbol t && Item(t) is not null))
    // MAUI's parser hands an attribute to a constructor's parameter, whose property may be a base's: Style.TargetType, Trigger.TargetType.
    .Concat(type.InstanceConstructors.Where(c => c.DeclaredAccessibility == Accessibility.Public).SelectMany(c => c.Parameters)
      .SelectMany(q => Bases(type).SelectMany(b => b.GetMembers()).OfType<IPropertySymbol>()
        .Where(p => p is { DeclaredAccessibility: Accessibility.Public, IsStatic: false, IsIndexer: false, SetMethod: not { DeclaredAccessibility: Accessibility.Public } } && p.Name.Equals(q.Name, StringComparison.OrdinalIgnoreCase))))
    .DistinctBy(p => p.Name);

// An attached property is a static SetX with the target and the value, or a GetX alone where the value is a collection.
static IEnumerable<(string Name, ITypeSymbol Type)> Attached(INamedTypeSymbol type)
  => type.TypeKind != TypeKind.Class ? [] : type.GetMembers().OfType<IMethodSymbol>()
    .Where(m => m is { IsStatic: true, DeclaredAccessibility: Accessibility.Public } && m.Name.Length > 3
      && (m.Name.StartsWith("Set", StringComparison.Ordinal) && m.Parameters.Length == 2 && m.ReturnsVoid
          && type.GetMembers(m.Name[3..] + "Property").Length > 0
        || m.Name.StartsWith("Get", StringComparison.Ordinal) && m.Parameters.Length == 1 && m.ReturnType is INamedTypeSymbol t && Item(t) is not null
          && (type.GetMembers(m.Name[3..] + "Property").Length > 0 || Bases(type).Any(b => b.Name == "DependencyObject"))))
    .Select(m => (Name: m.Name[3..], Type: m.Name[0] == 'S' ? m.Parameters[1].Type : m.ReturnType)).DistinctBy(a => a.Name);

static ITypeSymbol? Item(INamedTypeSymbol type) {
  if (type.SpecialType == SpecialType.System_String || type.TypeKind == TypeKind.Enum)
    return null;
  if (type.AllInterfaces.Append(type).FirstOrDefault(i => i.Name is "IList" or "ICollection" or "IVector" && i.TypeArguments.Length == 1) is { } generic)
    return generic.TypeArguments[0];
  if (!type.AllInterfaces.Append(type).Any(i => i.Name is "IList" or "IAddChild"))
    return null;
  var add = Bases(type).SelectMany(b => b.GetMembers("Add")).OfType<IMethodSymbol>().FirstOrDefault(m => m.DeclaredAccessibility == Accessibility.Public && m.Parameters.Length == 1);
  return type.AllInterfaces.Append(type).Any(i => i.Name == "IList") ? add?.Parameters[0].Type : null;
}

static IEnumerable<INamedTypeSymbol> Named(ITypeSymbol type)
  => type is INamedTypeSymbol named ? named.TypeArguments.SelectMany(Named).Append(named) : [];

static string Name(ITypeSymbol type) => type switch {
  IArrayTypeSymbol array => Name(array.ElementType) + "[]",
  INamedTypeSymbol { Name: "Nullable" or "IReference", TypeArguments: [var inner] } => Name(inner) + "?",
  INamedTypeSymbol { TypeArguments.Length: > 0 } named => $"{named.Name}<{string.Join(',', named.TypeArguments.Select(Name))}>",
  _ => type.Name,
};
