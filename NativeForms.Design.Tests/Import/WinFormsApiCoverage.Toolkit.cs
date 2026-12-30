using Microsoft.CodeAnalysis;

namespace Hawkynt.NativeForms.Design.Tests;

internal static partial class WinFormsApiCoverage {
  /// <summary>
  /// The NativeForms side: the toolkit, the compatibility package and the charting package as Roslyn symbols. A
  /// WinForms member is mapped when its counterpart type, a base type or an extension block on one of them has a
  /// member of the same name and kind, as static or as instance as the WinForms one, that takes the same number
  /// of arguments; a protected virtual one needs a counterpart that can be overridden.
  /// </summary>
  internal sealed class Toolkit {
    private readonly Compilation _compilation;
    private readonly Dictionary<string, List<ISymbol>> _extensions = new(StringComparer.Ordinal);

    public Toolkit(Compilation compilation) {
      _compilation = compilation;
      foreach (var assembly in compilation.References.Select(compilation.GetAssemblyOrModuleSymbol).OfType<IAssemblySymbol>()
                 .Where(a => a.Name.StartsWith("Hawkynt.NativeForms", StringComparison.Ordinal)))
        foreach (var type in Types(assembly.GlobalNamespace).Where(t => t.IsStatic))
          foreach (var member in type.GetMembers()) {
            if (member is IMethodSymbol { IsExtensionMethod: true, Parameters: [var receiver, ..] } method)
              Add(receiver.Type, method);
            else if (member is INamedTypeSymbol { IsExtension: true, ExtensionParameter: { } parameter } block)
              foreach (var extension in block.GetMembers().Where(m => m is IPropertySymbol or IMethodSymbol { MethodKind: MethodKind.Ordinary } or IEventSymbol))
                Add(parameter.Type, extension);
          }

      void Add(ITypeSymbol receiver, ISymbol member) {
        var key = receiver.OriginalDefinition.ToDisplayString();
        if (!_extensions.TryGetValue(key, out var list))
          _extensions[key] = list = [];
        list.Add(member);
      }

      static IEnumerable<INamedTypeSymbol> Types(INamespaceSymbol ns) {
        foreach (var type in ns.GetTypeMembers())
          yield return type;
        foreach (var inner in ns.GetNamespaceMembers())
          foreach (var type in Types(inner))
            yield return type;
      }
    }

    /// <summary>A type by full name; a nested one may be written with dots (<c>Hawkynt.NativeForms.ListView.ListViewItemCollection</c>).</summary>
    public INamedTypeSymbol? Resolve(string name) {
      name = name.Replace("global::", "", StringComparison.Ordinal);
      if (name.Contains('<', StringComparison.Ordinal))
        return null;
      if (_compilation.GetTypeByMetadataName(name) is { } direct)
        return direct;

      var parts = name.Split('.');
      for (var split = parts.Length - 1; split > 0; --split) {
        if (_compilation.GetTypeByMetadataName(string.Join('.', parts[..split])) is not { } outer)
          continue;
        INamedTypeSymbol? current = outer;
        foreach (var part in parts[split..])
          current = current?.GetTypeMembers(part).FirstOrDefault();
        return current;
      }

      return null;
    }

    /// <summary>Whether a delegate's counterpart exists: <c>System.Action</c>, or <c>EventHandler&lt;T&gt;</c> over a type that does.</summary>
    public bool ResolvesDelegate(string name) {
      name = name.Replace("global::", "", StringComparison.Ordinal);
      const string handler = "System.EventHandler<";
      return name.StartsWith(handler, StringComparison.Ordinal) ? this.Resolve(name[handler.Length..^1]) is not null : this.Resolve(name) is not null;
    }

    /// <summary>The counterpart of <paramref name="member"/> on <paramref name="target"/>, or <see langword="null"/>.</summary>
    public (Status Status, string? Detail)? Find(INamedTypeSymbol target, ISymbol member) {
      var candidates = this.Candidates(target, member).Where(c => SameKind(member, c)).ToList();
      if (candidates.Count == 0)
        return null;

      var fitting = candidates.Where(c => Fits(member, c)).ToList();
      if (fitting.Count == 0)
        return null;

      var extension = fitting.All(c => c.ContainingType is { IsExtension: true } || c is IMethodSymbol { IsExtensionMethod: true });
      var detail = extension ? $"from `{WinFormsMapping.CompatPackage}`" : null;
      if (member is IPropertySymbol { SetMethod.DeclaredAccessibility: Accessibility.Public or Accessibility.Protected, IsReadOnly: false }
          && fitting.All(static c => c is IPropertySymbol { ReturnsByRef: false, SetMethod: null or { DeclaredAccessibility: not (Accessibility.Public or Accessibility.Protected) } } or IFieldSymbol { IsReadOnly: true } or IFieldSymbol { IsConst: true }))
        return (Status.Missing, ReadOnly);

      return (Status.Mapped, detail);
    }

    /// <summary>What NativeForms has under the name, when it does not fit: another kind, or other parameters.</summary>
    public string? Near(INamedTypeSymbol target, ISymbol member) {
      var named = this.Candidates(target, member).ToList();
      if (named.Count == 0)
        return null;
      if (member is IMethodSymbol { MethodKind: MethodKind.Constructor })
        return named.All(static c => c.DeclaredAccessibility != Accessibility.Public) ? "NativeForms' constructors are protected" : "NativeForms' constructors take other arguments";
      if (named.Any(c => SameKind(member, c)))
        return member.IsVirtual || member.IsAbstract ? "NativeForms has it with other parameters or not overridable"
          : "NativeForms has it with other parameters";

      return $"NativeForms has a {Kind(named[0])} of that name";
    }

    /// <summary>A public instance property of the type or a base.</summary>
    public IPropertySymbol? Property(INamedTypeSymbol target, string name)
      => this.Chain(target).SelectMany(t => t.GetMembers(name)).OfType<IPropertySymbol>().FirstOrDefault(static p => !p.IsStatic && p.DeclaredAccessibility == Accessibility.Public);

    /// <summary>Whether the type or a base raises a public event of that name.</summary>
    public bool HasPublicEvent(INamedTypeSymbol target, string name)
      => this.Chain(target).Any(t => t.GetMembers(name).Any(static m => m is IEventSymbol { DeclaredAccessibility: Accessibility.Public }));

    private IEnumerable<ISymbol> Candidates(INamedTypeSymbol target, ISymbol member) {
      if (member is IMethodSymbol { MethodKind: MethodKind.Constructor })
        return target.InstanceConstructors;
      if (member is IPropertySymbol { IsIndexer: true })
        return this.Chain(target).SelectMany(static t => t.GetMembers().OfType<IPropertySymbol>().Where(static p => p.IsIndexer));

      return this.Chain(target).SelectMany(t => t.GetMembers(member.Name)
        .Concat(_extensions.GetValueOrDefault(t.OriginalDefinition.ToDisplayString())?.Where(e => e.Name == member.Name) ?? []));
    }

    private IEnumerable<INamedTypeSymbol> Chain(INamedTypeSymbol target) {
      for (var t = target; t is not null; t = t.BaseType)
        yield return t;
      foreach (var i in target.AllInterfaces)
        yield return i;
    }

    private static bool SameKind(ISymbol member, ISymbol candidate) {
      if (candidate.DeclaredAccessibility is not (Accessibility.Public or Accessibility.Protected or Accessibility.ProtectedOrInternal))
        return false;
      // An abstract class's constructor runs only from a derived class's, so a protected one serves a public one.
      if (member.DeclaredAccessibility == Accessibility.Public && candidate.DeclaredAccessibility != Accessibility.Public
          && candidate is not IMethodSymbol { MethodKind: MethodKind.Constructor, ContainingType.IsAbstract: true })
        return false;

      return (member, candidate) switch {
        (IFieldSymbol { ContainingType.TypeKind: TypeKind.Enum }, IFieldSymbol { ContainingType.TypeKind: TypeKind.Enum }) => true,
        (IFieldSymbol { IsConst: true }, IFieldSymbol { IsConst: true } or IPropertySymbol { IsStatic: true }) => true,
        (IPropertySymbol { IsIndexer: true }, IPropertySymbol { IsIndexer: true }) => true,
        (IPropertySymbol { IsIndexer: false } or IFieldSymbol, IPropertySymbol { IsIndexer: false } or IFieldSymbol) => Static(member) == Static(candidate),
        (IEventSymbol, IEventSymbol) => Static(member) == Static(candidate),
        (IMethodSymbol { MethodKind: MethodKind.Constructor }, IMethodSymbol { MethodKind: MethodKind.Constructor }) => true,
        (IMethodSymbol { MethodKind: MethodKind.UserDefinedOperator or MethodKind.Conversion }, IMethodSymbol { MethodKind: MethodKind.UserDefinedOperator or MethodKind.Conversion }) => true,
        (IMethodSymbol { MethodKind: MethodKind.Ordinary }, IMethodSymbol { MethodKind: MethodKind.Ordinary }) => Static(member) == Static(candidate),
        _ => false,
      };
    }

    // A static member of an extension block (extension(Application)) is called on the type, as WinForms' static one.
    private static bool Static(ISymbol symbol) => symbol.IsStatic && !(symbol is IMethodSymbol { IsExtensionMethod: true });

    private static bool Fits(ISymbol member, ISymbol candidate) {
      var (parameters, others) = (Parameters(member), Parameters(candidate));
      if (parameters is not null && others is not null) {
        var required = others.Count(static p => !p.IsOptional && !p.IsParams);
        var accepts = others.Any(static p => p.IsParams) ? int.MaxValue : others.Count;
        if (parameters.Count < required || parameters.Count > accepts)
          return false;
      }

      // A protected virtual member is used by overriding it.
      if (member is IMethodSymbol or IPropertySymbol or IEventSymbol && member.DeclaredAccessibility == Accessibility.Protected && (member.IsVirtual || member.IsAbstract))
        return (candidate.IsVirtual || candidate.IsAbstract || candidate.IsOverride) && !candidate.IsSealed;

      return true;
    }

    private static IReadOnlyList<IParameterSymbol>? Parameters(ISymbol symbol) => symbol switch {
      IMethodSymbol { IsExtensionMethod: true } method when !method.IsStatic || method.ReducedFrom is not null => method.Parameters,
      IMethodSymbol { IsExtensionMethod: true } method => [.. method.Parameters.Skip(1)],
      IMethodSymbol method => method.Parameters,
      IPropertySymbol { IsIndexer: true } indexer => indexer.Parameters,
      _ => null,
    };

    private static string Kind(ISymbol symbol) => symbol switch {
      IPropertySymbol => "property",
      IFieldSymbol => "field",
      IEventSymbol => "event",
      IMethodSymbol { MethodKind: MethodKind.Constructor } => "constructor",
      IMethodSymbol => "method",
      _ => "member",
    };
  }
}
