using System.Collections.Generic;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace NativeForms.DownLevel.Generators;

/// <summary>What both generators need to reopen a member's declaring types in a generated file.</summary>
internal static class Emit {
  /// <summary>Fully qualified, keeping nullable annotations, so the generated file needs no usings.</summary>
  internal static readonly SymbolDisplayFormat TypeFormat = SymbolDisplayFormat.FullyQualifiedFormat
    .AddMiscellaneousOptions(SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);

  /// <summary>
  /// The types enclosing <paramref name="member"/>, outermost first, or <see langword="null"/> with the
  /// name of the first one that is not declared <see langword="partial"/> and so cannot be reopened.
  /// </summary>
  internal static List<INamedTypeSymbol>? Containers(ISymbol member, out string? notPartial) {
    var chain = new List<INamedTypeSymbol>();
    for (var type = member.ContainingType; type is not null; type = type.ContainingType)
      chain.Insert(0, type);

    notPartial = null;
    foreach (var type in chain) {
      var partial = type.DeclaringSyntaxReferences
        .Select(r => r.GetSyntax())
        .OfType<TypeDeclarationSyntax>()
        .Any(d => d.Modifiers.Any(m => m.ValueText == "partial"));
      if (!partial) {
        notPartial = type.ToDisplayString();
        return null;
      }
    }

    return chain;
  }

  /// <summary>Opens the namespace and every enclosing type; returns how many braces to close.</summary>
  internal static int Open(StringBuilder sb, ISymbol member, List<INamedTypeSymbol> chain) {
    var ns = member.ContainingNamespace;
    var depth = 0;
    if (ns is { IsGlobalNamespace: false }) {
      sb.Append("namespace ").Append(ns.ToDisplayString()).AppendLine(" {");
      ++depth;
    }

    foreach (var type in chain) {
      var kind = type.TypeKind switch {
        TypeKind.Struct => type.IsRecord ? "record struct" : "struct",
        TypeKind.Interface => "interface",
        _ => type.IsRecord ? "record" : "class",
      };
      // A type declared unsafe lets its members use pointer types without saying so; the generated
      // part must be unsafe too for the same signatures to compile in it.
      if (IsDeclaredUnsafe(type))
        sb.Append("unsafe ");
      sb.Append("partial ").Append(kind).Append(' ').Append(type.Name);
      if (type.TypeParameters.Length > 0)
        sb.Append('<').Append(string.Join(", ", type.TypeParameters.Select(p => p.Name))).Append('>');
      sb.AppendLine(" {");
      ++depth;
    }

    return depth;
  }

  /// <summary>Whether a referenced assembly defines the type where this compilation can use it.</summary>
  internal static bool HasAccessibleType(Compilation compilation, string metadataName)
    => compilation.GetTypesByMetadataName(metadataName)
      .Any(t => !SymbolEqualityComparer.Default.Equals(t.ContainingAssembly, compilation.Assembly)
             && compilation.IsSymbolAccessibleWithin(t, compilation.Assembly));

  /// <summary>Whether any declaration of the symbol carries the <see langword="unsafe"/> modifier.</summary>
  internal static bool IsDeclaredUnsafe(ISymbol symbol)
    => symbol.DeclaringSyntaxReferences.Select(r => r.GetSyntax())
      .OfType<Microsoft.CodeAnalysis.CSharp.Syntax.MemberDeclarationSyntax>()
      .Any(d => d.Modifiers.Any(m => m.ValueText == "unsafe"));

  internal static void Close(StringBuilder sb, int depth) {
    for (var i = 0; i < depth; ++i)
      sb.AppendLine("}");
  }

  internal static string Accessibility(Accessibility accessibility) => accessibility switch {
    Microsoft.CodeAnalysis.Accessibility.Public => "public",
    Microsoft.CodeAnalysis.Accessibility.Internal => "internal",
    Microsoft.CodeAnalysis.Accessibility.Protected => "protected",
    Microsoft.CodeAnalysis.Accessibility.ProtectedOrInternal => "protected internal",
    Microsoft.CodeAnalysis.Accessibility.ProtectedAndInternal => "private protected",
    _ => "private",
  };

  internal static string RefKind(RefKind kind) => kind switch {
    Microsoft.CodeAnalysis.RefKind.Ref => "ref ",
    Microsoft.CodeAnalysis.RefKind.Out => "out ",
    Microsoft.CodeAnalysis.RefKind.In => "in ",
    _ => string.Empty,
  };

  internal static string HintName(ISymbol member, string suffix) {
    // The whole signature, so overloads get files of their own.
    var name = member.ToDisplayString();
    var sb = new StringBuilder(name.Length + suffix.Length);
    foreach (var c in name)
      sb.Append(char.IsLetterOrDigit(c) || c == '.' ? c : '_');
    return sb.Append(suffix).ToString();
  }
}
