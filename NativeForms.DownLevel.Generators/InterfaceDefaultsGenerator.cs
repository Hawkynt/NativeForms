using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace NativeForms.DownLevel.Generators;

/// <summary>
/// Supplies, on frameworks without default interface members, the members a toolkit interface would
/// otherwise have implemented itself.
/// </summary>
/// <remarks>
/// <para>
/// From .NET Core 3.0 and .NET Standard 2.1 the backend and drawing interfaces give optional members a
/// body, so an implementer writes only what it does differently. .NET Framework and .NET Standard 2.0
/// cannot load such an interface, so there those members are abstract, and this generator gives every
/// implementing class an explicit implementation of each one it leaves out, forwarding to the matching
/// <c>Hawkynt.NativeForms.InterfaceDefaults.Interface_Member</c> — the same body, moved.
/// </para>
/// <para>
/// Every unimplemented method and property is forwarded (events and setters get empty accessors, as
/// their defaults are all empty). The forwarder is looked up by name only when the generated code
/// compiles, so a member that has no default on the newer frameworks either surfaces there as the
/// usual missing-member error or here as a missing forwarder. An implementing class must be
/// <see langword="partial"/>.
/// </para>
/// </remarks>
[Generator]
public sealed class InterfaceDefaultsGenerator : IIncrementalGenerator {
  private const string DefaultsName = "Hawkynt.NativeForms.InterfaceDefaults";
  private const string ToolkitNamespace = "Hawkynt.NativeForms";

  /// <inheritdoc/>
  public void Initialize(IncrementalGeneratorInitializationContext context) {
    var downLevel = context.ParseOptionsProvider.Select(static (options, _) => {
      var symbols = options.PreprocessorSymbolNames.ToList();
      return !symbols.Contains("NETCOREAPP3_0_OR_GREATER") && !symbols.Contains("NETSTANDARD2_1_OR_GREATER");
    });

    var types = context.SyntaxProvider.CreateSyntaxProvider(
        predicate: static (node, _) => node is ClassDeclarationSyntax { BaseList: not null } or StructDeclarationSyntax { BaseList: not null },
        transform: static (ctx, _) => ctx.SemanticModel.GetDeclaredSymbol((TypeDeclarationSyntax)ctx.Node) as INamedTypeSymbol)
      .Where(static t => t is not null)
      .Collect();

    var input = types.Combine(downLevel);
    context.RegisterSourceOutput(input, static (spc, pair) => {
      var (all, isDownLevel) = pair;
      if (!isDownLevel)
        return;

      var seen = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);
      foreach (var type in all) {
        if (type is null || !seen.Add(type) || type.TypeKind == TypeKind.Interface)
          continue;

        var source = Generate(type);
        if (source is not null)
          spc.AddSource(Emit.HintName(type, ".InterfaceDefaults.g.cs"), SourceText.From(source, Encoding.UTF8));
      }
    });
  }

  private static string? Generate(INamedTypeSymbol type) {
    var members = new StringBuilder();
    // Only the interfaces this type adds: those a base class already implements got their members
    // there (generated or written), and an explicit implementation here would not even compile.
    var inherited = new HashSet<INamedTypeSymbol>(type.BaseType?.AllInterfaces ?? ImmutableArray<INamedTypeSymbol>.Empty, SymbolEqualityComparer.Default);
    foreach (var face in type.AllInterfaces) {
      if (inherited.Contains(face))
        continue;

      if (!face.ContainingNamespace.ToDisplayString().StartsWith(ToolkitNamespace, System.StringComparison.Ordinal))
        continue;

      var faceName = face.ToDisplayString(Emit.TypeFormat);
      foreach (var member in face.GetMembers()) {
        if (!member.IsAbstract || type.FindImplementationForInterfaceMember(member) is not null)
          continue;

        var forwarder = face.Name + "_" + member.Name;
        switch (member) {
          case IMethodSymbol { MethodKind: MethodKind.Ordinary } method:
            var parameters = string.Join(", ", method.Parameters.Select(p => Emit.RefKind(p.RefKind) + p.Type.ToDisplayString(Emit.TypeFormat) + " @" + p.Name));
            var arguments = string.Join(string.Empty, method.Parameters.Select(p => ", " + Emit.RefKind(p.RefKind) + "@" + p.Name));
            members.Append("  ").Append(method.ReturnType.ToDisplayString(Emit.TypeFormat)).Append(' ')
              .Append(faceName).Append('.').Append(method.Name).Append('(').Append(parameters).Append(')')
              .Append(" => global::").Append(DefaultsName).Append('.').Append(forwarder).Append("(this").Append(arguments).AppendLine(");");
            break;
          case IPropertySymbol { IsIndexer: false, SetMethod: null } property:
            members.Append("  ").Append(property.Type.ToDisplayString(Emit.TypeFormat)).Append(' ')
              .Append(faceName).Append('.').Append(property.Name)
              .Append(" => global::").Append(DefaultsName).Append('.').Append(forwarder).AppendLine("(this);");
            break;
          case IPropertySymbol { IsIndexer: false, GetMethod: not null, SetMethod.IsInitOnly: false } property:
            members.Append("  ").Append(property.Type.ToDisplayString(Emit.TypeFormat)).Append(' ')
              .Append(faceName).Append('.').Append(property.Name)
              .Append(" { get => global::").Append(DefaultsName).Append('.').Append(forwarder).AppendLine("(this); set { } }");
            break;
          case IEventSymbol @event:
            members.Append("  event ").Append(@event.Type.ToDisplayString(Emit.TypeFormat)).Append(' ')
              .Append(faceName).Append('.').Append(@event.Name).AppendLine(" { add { } remove { } }");
            break;
        }
      }
    }

    if (members.Length == 0)
      return null;

    var chain = Emit.Containers(type, out var notPartial);
    var declaredPartial = type.DeclaringSyntaxReferences.Select(r => r.GetSyntax()).OfType<TypeDeclarationSyntax>()
      .Any(d => d.Modifiers.Any(m => m.ValueText == "partial"));
    if (chain is null || !declaredPartial)
      return $"#error {notPartial ?? type.ToDisplayString()} needs default interface members on this framework but is not partial\n";

    chain.Add(type);
    var sb = new StringBuilder();
    sb.AppendLine("// <auto-generated/>");
    sb.AppendLine("#nullable enable");
    var depth = Emit.Open(sb, type, chain);
    sb.Append(members);
    Emit.Close(sb, depth);
    return sb.ToString();
  }
}
