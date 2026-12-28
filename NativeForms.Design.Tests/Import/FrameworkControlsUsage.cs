using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>Application code that uses every public name of an API given as declarations: reads, writes, calls, subscribes, creates and overrides.</summary>
internal static class FrameworkControlsUsage {
  private static readonly SymbolDisplayFormat Full = SymbolDisplayFormat.FullyQualifiedFormat.WithMiscellaneousOptions(SymbolDisplayMiscellaneousOptions.UseSpecialTypes | SymbolDisplayMiscellaneousOptions.EscapeKeywordIdentifiers);

  /// <summary>One file per type, by a file name that says which.</summary>
  internal static Dictionary<string, string> Create(string api, IEnumerable<MetadataReference> references) {
    var library = CSharpCompilation.Create("Api", [CSharpSyntaxTree.ParseText(api)], references, new(OutputKind.DynamicallyLinkedLibrary));
    var files = new Dictionary<string, string>();
    foreach (var type in Types(library.Assembly.GlobalNamespace))
      files[type.ToDisplayString().Replace('.', '_') + ".cs"] = type.TypeKind == TypeKind.Enum ? Enum(type) : Class(type);
    return files;
  }

  private static IEnumerable<INamedTypeSymbol> Types(INamespaceSymbol space)
    => space.GetTypeMembers().Where(static t => t.DeclaredAccessibility == Accessibility.Public).Concat(space.GetNamespaceMembers().SelectMany(Types));

  private static string Id(INamedTypeSymbol type) => type.ToDisplayString().Replace("System.Windows.Forms.", "", StringComparison.Ordinal).Replace('.', '_');

  private static string Name(ITypeSymbol type) => type.ToDisplayString(Full);

  private static IEnumerable<INamedTypeSymbol> Lineage(INamedTypeSymbol type) {
    for (INamedTypeSymbol? t = type; t is not null; t = t.BaseType)
      yield return t;
  }

  private static string Argument(IParameterSymbol parameter) => $"default({Name(parameter.Type)})";

  private static string Enum(INamedTypeSymbol type) {
    var members = type.GetMembers().OfType<IFieldSymbol>().Select(f => $"{Name(type)}.{f.Name}").ToArray();
    return $$"""
      static class Uses_{{Id(type)}} {
        static readonly {{Name(type)}}[] All = { {{string.Join(", ", members)}} };
        static int Number({{Name(type)}} value) {
          switch (value) {
      {{string.Concat(members.Select((m, i) => $"      case {m}:\n        return {i};\n"))}}      default:
              return -1;
          }
        }
      }
      """;
  }

  private static string Class(INamedTypeSymbol type) {
    var code = new StringBuilder();
    var name = Name(type);
    var id = Id(type);
    code.AppendLine($"static class Uses_{id} {{");
    code.AppendLine($"  static void Members({name} x) {{");
    var n = 0;
    foreach (var member in type.GetMembers().Where(static m => m is { DeclaredAccessibility: Accessibility.Public, IsOverride: false }))
      switch (member) {
        case IPropertySymbol property:
          code.AppendLine($"    {Name(property.Type)} v{n} = x.{property.Name};");
          if (property.SetMethod is not null) {
            code.AppendLine($"    x.{property.Name} = v{n};");
            if (property.Type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T, TypeArguments: [var plain] })
              code.AppendLine($"    x.{property.Name} = default({Name(plain)});");
          }
          ++n;
          break;
        case IEventSymbol e:
          code.AppendLine($"    x.{e.Name} += On{e.Name};");
          code.AppendLine($"    x.{e.Name} -= On{e.Name};");
          break;
        case IMethodSymbol { MethodKind: MethodKind.Ordinary } method: {
          var target = method.IsStatic ? name : "x";
          for (var count = method.Parameters.Count(static p => !p.IsOptional); count <= method.Parameters.Length; ++count)
            code.AppendLine($"    {(method.ReturnsVoid ? "" : $"{Name(method.ReturnType)} v{n++} = ")}{target}.{method.Name}({string.Join(", ", method.Parameters.Take(count).Select(Argument))});");
          break;
        }
      }
    code.AppendLine("  }");

    foreach (var e in type.GetMembers().OfType<IEventSymbol>())
      code.AppendLine($"  static void On{e.Name}(object sender, {Name(((INamedTypeSymbol)e.Type).TypeArguments[0])} e) {{ }}");

    if (!type.IsAbstract) {
      code.AppendLine("  static void Create() {");
      foreach (var constructor in type.InstanceConstructors.Where(static c => c.DeclaredAccessibility == Accessibility.Public))
        for (var count = constructor.Parameters.Count(static p => !p.IsOptional && !p.IsParams); count <= constructor.Parameters.Length; ++count)
          code.AppendLine($"    var c{n++} = new {name}({string.Join(", ", constructor.Parameters.Take(count).Select(Argument))});");
      var settable = type.GetMembers().OfType<IPropertySymbol>().Where(static p => p is { DeclaredAccessibility: Accessibility.Public, SetMethod.DeclaredAccessibility: Accessibility.Public }).ToArray();
      if (settable.Length > 0 && type.InstanceConstructors.Any(static c => c is { DeclaredAccessibility: Accessibility.Public, Parameters.Length: 0 }))
        code.AppendLine($"    var i = new {name} {{ {string.Join(", ", settable.Select(p => $"{p.Name} = default({Name(p.Type)})"))} }};");
      code.AppendLine("  }");
    }

    code.AppendLine("}");
    if (type.IsSealed || type.InstanceConstructors.All(static c => c.DeclaredAccessibility == Accessibility.Internal))
      return code.ToString();

    var protecteds = type.GetMembers().OfType<IMethodSymbol>().Where(static m => m is { MethodKind: MethodKind.Ordinary, DeclaredAccessibility: Accessibility.Protected }).ToArray();
    var overridable = Lineage(type).SelectMany(static t => t.GetMembers()).Where(m => SymbolEqualityComparer.Default.Equals(m.ContainingType, type) || m.IsAbstract).Where(static m => (m.IsVirtual || m.IsAbstract) && m is IPropertySymbol or IMethodSymbol { MethodKind: MethodKind.Ordinary, IsOverride: false }).Where(static m => m.IsVirtual || m.IsAbstract).ToArray();
    if (type.BaseType is { Name: "List" })
      code.AppendLine($"class Own_{id} : {name} {{ Own_{id}() : base(default({Name(type.InstanceConstructors.Single().Parameters.Single().Type)})) {{ }} }}");
    if (protecteds.Length + overridable.Length == 0)
      return code.ToString();
    code.AppendLine($"class Own_{id} : {name} {{");
    foreach (var member in overridable) {
      var access = member.DeclaredAccessibility == Accessibility.Public ? "public" : "protected";
      if (member is IPropertySymbol property)
        code.AppendLine($"  {access} override {Name(property.Type)} {property.Name} => {(property.IsAbstract ? $"default({Name(property.Type)})" : "base." + property.Name)};");
      else if (member is IMethodSymbol method) {
        var call = $"base.{method.Name}({string.Join(", ", method.Parameters.Select(static p => p.Name))});";
        code.AppendLine($"  {access} override {Name(method.ReturnType)} {method.Name}({string.Join(", ", method.Parameters.Select(static p => $"{Name(p.Type)} {p.Name}"))}) {{ {(method.IsAbstract ? "" : method.ReturnsVoid ? call : "return " + call)} }}");
      }
    }

    code.AppendLine("  void Helpers() {");
    foreach (var method in protecteds.Where(static m => m is { IsVirtual: false, IsOverride: false, IsAbstract: false, IsGenericMethod: false }))
      code.AppendLine($"    {method.Name}({string.Join(", ", method.Parameters.Select(Argument))});");
    code.AppendLine("  }");
    code.AppendLine("}");
    return code.ToString();
  }
}
