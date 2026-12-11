using Microsoft.CodeAnalysis;

namespace Hawkynt.NativeForms.Design;

/// <summary>A member of the designed type that can be a binding source, with the properties it offers.</summary>
/// <param name="Name">The field or property name (<c>ViewModel</c>).</param>
/// <param name="TypeName">Its type as C# would write it (<c>PersonViewModel</c>).</param>
/// <param name="Properties">The readable public instance properties of that type, with their types.</param>
public sealed record DesignBindingSource(string Name, string TypeName, IReadOnlyList<(string Name, string TypeName, bool IsWritable)> Properties);

/// <summary>
/// Finds the binding sources of a designed type on Roslyn's semantic model (#220): its fields and
/// properties, declared in any part of the type, whose type notifies changes
/// (<c>INotifyPropertyChanged</c>, which <c>ObservableObject</c> implements). The designer offers them as
/// the source of a <see cref="DesignBinding"/>; it never instantiates them.
/// </summary>
public static class DesignBindingSources {
  /// <summary>The binding sources of a type in a compilation.</summary>
  /// <param name="compilation">The project's compilation, from the workspace's snapshot.</param>
  /// <param name="metadataName">The designed type's metadata name (<c>Sample.PersonForm</c>).</param>
  /// <returns>The sources in declaration order; empty when the type is not found.</returns>
  public static IReadOnlyList<DesignBindingSource> Find(Compilation compilation, string metadataName) {
    ArgumentNullException.ThrowIfNull(compilation);
    ArgumentNullException.ThrowIfNull(metadataName);
    if (compilation.GetTypeByMetadataName(metadataName) is not { } type)
      return [];

    var notifying = compilation.GetTypeByMetadataName("System.ComponentModel.INotifyPropertyChanged");
    List<DesignBindingSource> sources = [];
    foreach (var member in type.GetMembers()) {
      if (member.IsStatic || member.IsImplicitlyDeclared)
        continue;

      var memberType = member switch {
        IFieldSymbol field => field.Type,
        IPropertySymbol { IsIndexer: false, GetMethod: not null } property => property.Type,
        _ => null,
      };
      if (memberType is not INamedTypeSymbol named || !Notifies(named, notifying))
        continue;

      List<(string, string, bool)> properties = [];
      for (var t = named; t is not null && t.SpecialType != SpecialType.System_Object; t = t.BaseType)
        foreach (var p in t.GetMembers().OfType<IPropertySymbol>())
          if (!p.IsStatic && !p.IsIndexer && p.DeclaredAccessibility == Accessibility.Public && p.GetMethod is not null && !properties.Exists(x => x.Item1 == p.Name))
            properties.Add((p.Name, p.Type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat), p.SetMethod is { DeclaredAccessibility: Accessibility.Public }));

      sources.Add(new(member.Name, named.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat), properties));
    }

    return sources;
  }

  private static bool Notifies(INamedTypeSymbol type, INamedTypeSymbol? notifying)
    => notifying is not null && (SymbolEqualityComparer.Default.Equals(type, notifying) || type.AllInterfaces.Any(i => SymbolEqualityComparer.Default.Equals(i, notifying)));
}
