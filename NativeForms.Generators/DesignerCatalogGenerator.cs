using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace NativeForms.Generators;

/// <summary>
/// Emits the design-time catalog behind <c>[GenerateDesignerCatalog]</c>: for every public, non-abstract,
/// non-generic <c>Control</c> or <c>Component</c> with a public parameterless constructor in the
/// catalogued assemblies, a factory, the browsable settable properties and the browsable events, all as
/// delegates resolved from the Roslyn symbol model at compile time. The designer therefore never asks the
/// runtime what a type looks like, and an app that never opts in pays nothing.
/// </summary>
/// <remarks>
/// Descriptions come from the XML documentation: a source symbol's own comment, or, for a referenced
/// assembly (whose comments the command-line compiler does not load), its documentation file passed in
/// as an <c>AdditionalFiles</c> item.
/// </remarks>
[Generator]
public sealed class DesignerCatalogGenerator : IIncrementalGenerator {
  private const string MarkerAttribute = "Hawkynt.NativeForms.ComponentModel.GenerateDesignerCatalogAttribute";
  private const string ControlType = "Hawkynt.NativeForms.Control";
  private const string ComponentType = "Hawkynt.NativeForms.ComponentModel.Component";
  private const string Model = "global::Hawkynt.NativeForms.ComponentModel.";
  private const string DefaultMemberCategory = "Misc";

  private static readonly DiagnosticDescriptor _MustBePartial = new(
      "NFG010",
      "[GenerateDesignerCatalog] requires a non-nested partial class",
      "'{0}' is marked [GenerateDesignerCatalog] but is not a non-nested partial class, so no catalog was generated",
      "NativeForms",
      DiagnosticSeverity.Error,
      isEnabledByDefault: true);

  private static readonly DiagnosticDescriptor _DefaultDoesNotFit = new(
      "NFG011",
      "[DesignerDefault] value does not fit the property",
      "[DesignerDefault] on '{0}.{1}' is {2}, which is not a value of the property type '{3}'; the default is taken from a fresh instance instead",
      "NativeForms",
      DiagnosticSeverity.Warning,
      isEnabledByDefault: true);

  private static readonly DiagnosticDescriptor _ExtenderWithoutAccessors = new(
      "NFG012",
      "[DesignerProvideProperty] names no Get/Set pair",
      "[DesignerProvideProperty(\"{1}\")] on '{0}' needs public instance methods Get{1}({2}) and Set{1}({2}, value) of the same value type; the extender property is left out of the catalog",
      "NativeForms",
      DiagnosticSeverity.Warning,
      isEnabledByDefault: true);

  private static readonly SymbolDisplayFormat _FullName = SymbolDisplayFormat.FullyQualifiedFormat
      .WithMiscellaneousOptions(SymbolDisplayMiscellaneousOptions.EscapeKeywordIdentifiers | SymbolDisplayMiscellaneousOptions.UseSpecialTypes);

  private static readonly SymbolDisplayFormat _PlainName = new(
      typeQualificationStyle: SymbolDisplayTypeQualificationStyle.NameAndContainingTypesAndNamespaces,
      genericsOptions: SymbolDisplayGenericsOptions.IncludeTypeParameters);

  /// <inheritdoc/>
  public void Initialize(IncrementalGeneratorInitializationContext context) {
    var targets = context.SyntaxProvider.ForAttributeWithMetadataName(
        MarkerAttribute,
        predicate: static (node, _) => node is ClassDeclarationSyntax,
        transform: static (ctx, _) => (INamedTypeSymbol)ctx.TargetSymbol);

    var docs = context.AdditionalTextsProvider
        .Where(static text => text.Path.EndsWith(".xml", StringComparison.OrdinalIgnoreCase))
        .Select(static (text, ct) => ReadDocumentationFile(text.GetText(ct)?.ToString()))
        .Collect();

    context.RegisterSourceOutput(targets.Combine(docs), static (spc, pair) => Emit(spc, pair.Left, pair.Right));
  }

  // --- Emission ------------------------------------------------------------------------------------

  private static void Emit(SourceProductionContext spc, INamedTypeSymbol target, ImmutableArray<Dictionary<string, string>> files) {
    var declaredPartial = false;
    foreach (var reference in target.DeclaringSyntaxReferences)
      if (reference.GetSyntax() is ClassDeclarationSyntax c && c.Modifiers.Any(m => m.IsKind(SyntaxKind.PartialKeyword)))
        declaredPartial = true;

    if (target.ContainingType is not null || !declaredPartial) {
      spc.ReportDiagnostic(Diagnostic.Create(_MustBePartial, target.Locations.Length > 0 ? target.Locations[0] : Location.None, target.Name));
      return;
    }

    var docs = new Dictionary<string, string>(StringComparer.Ordinal);
    foreach (var file in files)
      foreach (var entry in file)
        docs[entry.Key] = entry.Value;

    var catalog = new CatalogBuilder(spc, docs, PartBases(target));
    foreach (var assembly in CataloguedAssemblies(target))
      catalog.AddAssembly(assembly);

    spc.AddSource(target.Name + ".DesignerCatalog.g.cs", SourceText.From(catalog.Render(target), Encoding.UTF8));
  }

  /// <summary>The target's own assembly, or the assemblies of the types named in the attribute.</summary>
  private static List<IAssemblySymbol> CataloguedAssemblies(INamedTypeSymbol target) {
    var result = new List<IAssemblySymbol>();
    foreach (var attribute in target.GetAttributes()) {
      if (attribute.AttributeClass?.ToDisplayString() != MarkerAttribute)
        continue;

      foreach (var argument in attribute.ConstructorArguments) {
        var values = argument.Kind == TypedConstantKind.Array ? argument.Values : ImmutableArray.Create(argument);
        foreach (var value in values)
          if (value.Value is ITypeSymbol type && type.ContainingAssembly is { } assembly
              && !result.Contains(assembly, SymbolEqualityComparer.Default))
            result.Add(assembly);
      }
    }

    if (result.Count == 0)
      result.Add(target.ContainingAssembly);

    return result;
  }

  /// <summary>The base types the attribute's <c>Parts</c> names.</summary>
  private static List<INamedTypeSymbol> PartBases(INamedTypeSymbol target) {
    var result = new List<INamedTypeSymbol>();
    foreach (var attribute in target.GetAttributes())
      if (attribute.AttributeClass?.ToDisplayString() == MarkerAttribute)
        foreach (var argument in attribute.NamedArguments)
          if (argument is { Key: "Parts", Value: { Kind: TypedConstantKind.Array, IsNull: false } })
            foreach (var value in argument.Value.Values)
              if (value.Value is INamedTypeSymbol type)
                result.Add(type);

    return result;
  }

  /// <summary>Collects types and their shared member entries, then renders the generated file.</summary>
  private sealed class CatalogBuilder(SourceProductionContext spc, Dictionary<string, string> docs, List<INamedTypeSymbol> partBases) {
    private readonly List<string> _parts = [];
    private readonly List<(INamedTypeSymbol Type, List<int> Properties, List<int> Events, List<string> Extenders)> _types = [];
    private readonly Dictionary<ISymbol, int> _propertyIndex = new(SymbolEqualityComparer.Default);
    private readonly Dictionary<ISymbol, int> _eventIndex = new(SymbolEqualityComparer.Default);
    private readonly List<string> _propertyEntries = [];
    private readonly List<string> _eventEntries = [];
    private readonly SortedSet<string> _enums = new(StringComparer.Ordinal);

    public void AddAssembly(IAssemblySymbol assembly) {
      var types = new List<INamedTypeSymbol>();
      foreach (var type in AllTypes(assembly.GlobalNamespace)) {
        if (!IsEffectivelyPublic(type))
          continue;

        if (type.TypeKind == TypeKind.Enum)
          _enums.Add(type.ToDisplayString(_PlainName));
        else if (IsDesignable(type))
          types.Add(type);
      }

      types.Sort(static (a, b) => string.CompareOrdinal(a.ToDisplayString(_PlainName), b.ToDisplayString(_PlainName)));
      foreach (var type in types)
        _types.Add((type, this.CollectProperties(type), this.CollectEvents(type), this.CollectExtenders(type)));

      if (partBases.Count == 0)
        return;

      var parts = new List<INamedTypeSymbol>();
      foreach (var type in AllTypes(assembly.GlobalNamespace))
        if (type is { TypeKind: TypeKind.Class, IsAbstract: false, IsStatic: false, Arity: 0 } && IsEffectivelyPublic(type) && !IsObsolete(type)
            && (this.IsPart(type) || IsDesignable(type) && this.CollectMembers(type).Count > 0))
          parts.Add(type);

      parts.Sort(static (a, b) => string.CompareOrdinal(a.ToDisplayString(_PlainName), b.ToDisplayString(_PlainName)));
      foreach (var type in parts)
        _parts.Add(this.PartEntry(type));
    }

    /// <summary>Whether a type is one of the attribute's <c>Parts</c> or derives from one.</summary>
    private bool IsPart(ITypeSymbol type) {
      for (ITypeSymbol? current = type; current is not null; current = current.BaseType)
        foreach (var part in partBases)
          if (SymbolEqualityComparer.Default.Equals(current, part))
            return true;

      return false;
    }

    /// <summary>The part type a collection holds (<c>ICollection&lt;ChartSeries&gt;</c>), or <see langword="null"/>.</summary>
    private INamedTypeSymbol? ElementOf(ITypeSymbol type) {
      foreach (var i in type.AllInterfaces)
        if (i.OriginalDefinition.SpecialType == SpecialType.System_Collections_Generic_ICollection_T && i.TypeArguments[0] is INamedTypeSymbol element && this.IsPart(element))
          return element;

      return null;
    }

    /// <summary>The read-only properties that lead to another part or to a collection of parts.</summary>
    private List<IPropertySymbol> CollectMembers(INamedTypeSymbol type) {
      var seen = new HashSet<string>(StringComparer.Ordinal);
      var result = new List<IPropertySymbol>();
      for (var current = type; current is not null && current.SpecialType != SpecialType.System_Object; current = current.BaseType)
        foreach (var member in current.GetMembers())
          if (member is IPropertySymbol { IsStatic: false, IsIndexer: false, DeclaredAccessibility: Accessibility.Public, GetMethod.DeclaredAccessibility: Accessibility.Public } property
              && seen.Add(property.Name) && property.SetMethod is not { DeclaredAccessibility: Accessibility.Public } && !IsObsolete(property)
              && (this.IsPart(property.Type) || this.ElementOf(property.Type) is not null))
            result.Add(property);

      result.Sort(static (a, b) => string.CompareOrdinal(a.Name, b.Name));
      return result;
    }

    private string PartEntry(INamedTypeSymbol type) {
      var typeName = type.ToDisplayString(_FullName);
      var constructible = type.InstanceConstructors.Any(static c => c.DeclaredAccessibility == Accessibility.Public && c.Parameters.Length == 0);
      var sb = new StringBuilder();
      sb.Append("new ").Append(Model).Append("DesignerPartInfo(").Append(Quote(type.ToDisplayString(_PlainName))).Append(", typeof(").Append(typeName).Append("), ")
        .Append(constructible ? "static () => new " + typeName + "()" : "null").Append(", new ").Append(Model).Append("DesignerPropertyInfo[] {");
      // What code can set counts here, not what a property grid shows: a hidden property still has its effect.
      AppendIndices(sb, "__DesignerMembers.P", this.CollectProperties(type, browsableOnly: false));
      sb.Append(" }, new ").Append(Model).Append("DesignerPartMember[] {");
      foreach (var member in this.CollectMembers(type)) {
        sb.Append(" new(").Append(Quote(member.Name)).Append(", static o => ((").Append(member.ContainingType.ToDisplayString(_FullName)).Append(")o).").Append(Escape(member.Name));
        if (this.ElementOf(member.Type) is { } element) {
          var elementName = element.ToDisplayString(_FullName);
          sb.Append(", typeof(").Append(elementName).Append("), static (c, v) => ((global::System.Collections.Generic.ICollection<").Append(elementName).Append(">)c).Add((").Append(elementName)
            .Append(")v), static c => ((global::System.Collections.Generic.ICollection<").Append(elementName).Append(">)c).Clear()");
        }

        sb.Append("),");
      }

      return sb.Append(" })").ToString();
    }

    /// <summary>
    /// The extender properties a provider declares with <c>[DesignerProvideProperty(name, typeof(T))]</c>, its own
    /// and inherited ones, each read and written through its public <c>Get</c><i>name</i>(T) and
    /// <c>Set</c><i>name</i>(T, value) methods.
    /// </summary>
    private List<string> CollectExtenders(INamedTypeSymbol type) {
      var result = new List<string>();
      var seen = new HashSet<string>(StringComparer.Ordinal);
      for (var current = type; current is not null && current.SpecialType != SpecialType.System_Object; current = current.BaseType)
        foreach (var attribute in current.GetAttributes()) {
          if (attribute.AttributeClass?.Name != "DesignerProvidePropertyAttribute" || attribute.ConstructorArguments.Length < 2
              || attribute.ConstructorArguments[0].Value is not string name || attribute.ConstructorArguments[1].Value is not INamedTypeSymbol extendee
              || !seen.Add(name))
            continue;

          if (this.ExtenderEntry(type, name, extendee) is { } entry)
            result.Add(entry);
          else
            spc.ReportDiagnostic(Diagnostic.Create(_ExtenderWithoutAccessors,
                current.Locations.Length > 0 && current.Locations[0].IsInSource ? current.Locations[0] : Location.None,
                type.Name, name, extendee.Name));
        }

      result.Sort(StringComparer.Ordinal);
      return result;
    }

    private string? ExtenderEntry(INamedTypeSymbol type, string name, INamedTypeSymbol extendee) {
      IMethodSymbol? getter = null, setter = null;
      for (var current = type; current is not null && (getter is null || setter is null); current = current.BaseType)
        foreach (var member in current.GetMembers()) {
          if (member is not IMethodSymbol { IsStatic: false, DeclaredAccessibility: Accessibility.Public, MethodKind: MethodKind.Ordinary, Arity: 0 } method)
            continue;

          if (getter is null && method.Name == "Get" + name && method.Parameters.Length == 1 && !method.ReturnsVoid && Accepts(method.Parameters[0], extendee))
            getter = method;
          else if (setter is null && method.Name == "Set" + name && method.Parameters.Length == 2 && Accepts(method.Parameters[0], extendee))
            setter = method;
        }

      if (getter is null || setter is null
          || !SymbolEqualityComparer.Default.Equals(Unwrap(getter.ReturnType.WithNullableAnnotation(NullableAnnotation.None)), Unwrap(setter.Parameters[1].Type.WithNullableAnnotation(NullableAnnotation.None))))
        return null;

      var owner = type.ToDisplayString(_FullName);
      var getterArgument = getter.Parameters[0].Type.ToDisplayString(_FullName);
      var setterArgument = setter.Parameters[0].Type.ToDisplayString(_FullName);
      var valueType = setter.Parameters[1].Type.WithNullableAnnotation(NullableAnnotation.None).ToDisplayString(_FullName);
      var underlying = Unwrap(setter.Parameters[1].Type);
      if (underlying.TypeKind == TypeKind.Enum)
        _enums.Add(underlying.ToDisplayString(_PlainName));

      var description = Describe(setter, docs) ?? Describe(getter, docs);
      var sb = new StringBuilder();
      sb.Append("new ").Append(Model).Append("DesignerExtenderInfo(")
        .Append(Quote(name)).Append(", typeof(").Append(Unwrap(getter.ReturnType).WithNullableAnnotation(NullableAnnotation.None).ToDisplayString(_FullName)).Append("), ")
        .Append("typeof(").Append(extendee.ToDisplayString(_FullName)).Append("), ")
        .Append("static (p, c) => ((").Append(owner).Append(")p).").Append(Escape(getter.Name)).Append("((").Append(getterArgument).Append(")c), ")
        .Append("static (p, c, v) => ((").Append(owner).Append(")p).").Append(Escape(setter.Name)).Append("((").Append(setterArgument).Append(")c, (").Append(valueType).Append(")v!), ")
        .Append(Quote(StringArgument(setter, "DesignerCategoryAttribute") ?? DefaultMemberCategory)).Append(", ")
        .Append(description is null ? "null" : Quote(description)).Append(')');
      return sb.ToString();
    }

    /// <summary>Whether a parameter takes the extended type: the type itself or one of its bases.</summary>
    private static bool Accepts(IParameterSymbol parameter, INamedTypeSymbol extendee) {
      if (parameter.RefKind != RefKind.None)
        return false;

      for (ITypeSymbol? current = extendee; current is not null; current = current.BaseType)
        if (SymbolEqualityComparer.Default.Equals(current, parameter.Type.WithNullableAnnotation(NullableAnnotation.None)))
          return true;

      return false;
    }

    private List<int> CollectProperties(INamedTypeSymbol type, bool browsableOnly = true) {
      var seen = new HashSet<string>(StringComparer.Ordinal);
      var chosen = new List<IPropertySymbol>();
      for (var current = type; current is not null && current.SpecialType != SpecialType.System_Object; current = current.BaseType)
        foreach (var member in current.GetMembers()) {
          if (member is not IPropertySymbol { IsStatic: false, IsIndexer: false, DeclaredAccessibility: Accessibility.Public } property
              || !seen.Add(property.Name))
            continue;

          // The most-derived public declaration decides: an override that hides the member, or a `new`
          // read-only redeclaration, removes it rather than falling back to the base's.
          if (IsDesignableProperty(property, browsableOnly))
            chosen.Add(property);
        }

      chosen.Sort(static (a, b) => string.CompareOrdinal(a.Name, b.Name));
      var indices = new List<int>(chosen.Count);
      foreach (var property in chosen)
        indices.Add(this.PropertyEntry(property));

      return indices;
    }

    private List<int> CollectEvents(INamedTypeSymbol type) {
      var seen = new HashSet<string>(StringComparer.Ordinal);
      var chosen = new List<IEventSymbol>();
      for (var current = type; current is not null && current.SpecialType != SpecialType.System_Object; current = current.BaseType)
        foreach (var member in current.GetMembers()) {
          if (member is not IEventSymbol { IsStatic: false, DeclaredAccessibility: Accessibility.Public } e || !seen.Add(e.Name))
            continue;

          if (IsBrowsable(e) && e.Type is INamedTypeSymbol { DelegateInvokeMethod: not null })
            chosen.Add(e);
        }

      chosen.Sort(static (a, b) => string.CompareOrdinal(a.Name, b.Name));
      var indices = new List<int>(chosen.Count);
      foreach (var e in chosen)
        indices.Add(this.EventEntry(e));

      return indices;
    }

    private int PropertyEntry(IPropertySymbol property) {
      if (_propertyIndex.TryGetValue(property, out var index))
        return index;

      var owner = property.ContainingType.ToDisplayString(_FullName);
      var propertyType = property.Type.WithNullableAnnotation(NullableAnnotation.None).ToDisplayString(_FullName);
      var name = Escape(property.Name);
      var underlying = Unwrap(property.Type);
      if (underlying.TypeKind == TypeKind.Enum)
        _enums.Add(underlying.ToDisplayString(_PlainName));

      var category = StringArgument(property, "DesignerCategoryAttribute") ?? DefaultMemberCategory;
      var description = Describe(property, docs);
      var (hasDefault, defaultValue) = this.DefaultOf(property);

      var sb = new StringBuilder();
      sb.Append("new ").Append(Model).Append("DesignerPropertyInfo(")
        .Append(Quote(property.Name)).Append(", typeof(").Append(propertyType).Append("), ")
        .Append("static o => ((").Append(owner).Append(")o).").Append(name).Append(", ")
        .Append("static (o, v) => ((").Append(owner).Append(")o).").Append(name).Append(" = (").Append(propertyType).Append(")v!, ")
        .Append(Quote(category)).Append(", ")
        .Append(description is null ? "null" : Quote(description)).Append(", ")
        .Append(hasDefault ? "true" : "false").Append(", ")
        .Append(defaultValue).Append(')');

      index = _propertyEntries.Count;
      _propertyEntries.Add(sb.ToString());
      _propertyIndex.Add(property, index);
      return index;
    }

    private int EventEntry(IEventSymbol e) {
      if (_eventIndex.TryGetValue(e, out var index))
        return index;

      var handler = (INamedTypeSymbol)e.Type;
      var parameters = handler.DelegateInvokeMethod!.Parameters;
      var arguments = parameters.Length == 0
          ? "System.EventArgs"
          : parameters[parameters.Length - 1].Type.WithNullableAnnotation(NullableAnnotation.None).ToDisplayString(_PlainName);
      var category = StringArgument(e, "DesignerCategoryAttribute") ?? DefaultMemberCategory;
      var description = Describe(e, docs);

      var sb = new StringBuilder();
      sb.Append("new ").Append(Model).Append("DesignerEventInfo(")
        .Append(Quote(e.Name)).Append(", typeof(")
        .Append(handler.WithNullableAnnotation(NullableAnnotation.None).ToDisplayString(_FullName)).Append("), ")
        .Append(Quote(arguments)).Append(", ")
        .Append(Quote(category)).Append(", ")
        .Append(description is null ? "null" : Quote(description)).Append(')');

      index = _eventEntries.Count;
      _eventEntries.Add(sb.ToString());
      _eventIndex.Add(e, index);
      return index;
    }

    /// <summary>The <c>[DesignerDefault]</c> value as a C# expression of the property's type, or "none".</summary>
    private (bool Has, string Expression) DefaultOf(IPropertySymbol property) {
      var attribute = FindAttribute(property, "DesignerDefaultAttribute");
      if (attribute is null || attribute.ConstructorArguments.Length == 0)
        return (false, "null");

      var argument = attribute.ConstructorArguments[0];
      if (DefaultExpression(argument, property.Type) is { } expression)
        return (true, expression);

      spc.ReportDiagnostic(Diagnostic.Create(
          _DefaultDoesNotFit,
          property.Locations.Length > 0 && property.Locations[0].IsInSource ? property.Locations[0] : Location.None,
          property.ContainingType.Name,
          property.Name,
          argument.IsNull ? "null" : argument.Type?.ToDisplayString() ?? "an unsupported value",
          property.Type.ToDisplayString()));
      return (false, "null");
    }

    public string Render(INamedTypeSymbol target) {
      var sb = new StringBuilder();
      sb.AppendLine("// <auto-generated/>");
      sb.AppendLine("#nullable enable");

      var hasNamespace = !target.ContainingNamespace.IsGlobalNamespace;
      if (hasNamespace) {
        sb.Append("namespace ").Append(target.ContainingNamespace.ToDisplayString()).AppendLine();
        sb.AppendLine("{");
      }

      sb.Append("    partial class ").Append(target.Name).AppendLine();
      sb.AppendLine("    {");
      sb.Append("        private static ").Append(Model).AppendLine("DesignerCatalog? __designerCatalog;");
      sb.AppendLine();
      sb.AppendLine("        /// <summary>The design-time catalog: toolbox types with their properties and events (source-generated).</summary>");
      sb.Append("        public static ").Append(Model).AppendLine("DesignerCatalog Catalog => __designerCatalog ??= new(");
      sb.Append("            new ").Append(Model).AppendLine("DesignerTypeInfo[]");
      sb.AppendLine("            {");
      for (var i = 0; i < _types.Count; ++i)
        sb.Append("                __DesignerType").Append(i.ToString(CultureInfo.InvariantCulture)).AppendLine("(),");

      sb.AppendLine("            },");
      sb.AppendLine("            new string[]");
      sb.AppendLine("            {");
      foreach (var name in _enums)
        sb.Append("                ").Append(Quote(name)).AppendLine(",");

      sb.AppendLine("            },");
      sb.Append("            new ").Append(Model).AppendLine("DesignerPartInfo[]");
      sb.AppendLine("            {");
      foreach (var part in _parts)
        sb.Append("                ").Append(part).AppendLine(",");

      sb.AppendLine("            });");

      for (var i = 0; i < _types.Count; ++i)
        this.RenderType(sb, i);

      sb.AppendLine();
      sb.AppendLine("        private static class __DesignerMembers");
      sb.AppendLine("        {");
      for (var i = 0; i < _propertyEntries.Count; ++i)
        sb.Append("            internal static readonly ").Append(Model).Append("DesignerPropertyInfo P")
          .Append(i.ToString(CultureInfo.InvariantCulture)).Append(" = ").Append(_propertyEntries[i]).AppendLine(";");

      for (var i = 0; i < _eventEntries.Count; ++i)
        sb.Append("            internal static readonly ").Append(Model).Append("DesignerEventInfo E")
          .Append(i.ToString(CultureInfo.InvariantCulture)).Append(" = ").Append(_eventEntries[i]).AppendLine(";");

      sb.AppendLine("        }");
      sb.AppendLine("    }");
      if (hasNamespace)
        sb.AppendLine("}");

      return sb.ToString();
    }

    private void RenderType(StringBuilder sb, int index) {
      var (type, properties, events, extenders) = _types[index];
      var fullName = type.ToDisplayString(_PlainName);
      var typeName = type.ToDisplayString(_FullName);
      var isControl = DerivesFrom(type, ControlType);
      var category = OwnStringArgument(type, "DesignerCategoryAttribute") ?? (isControl ? "Controls" : "Components");
      var toolbox = OwnBoolArgument(type, "DesignerBrowsableAttribute") ?? true;
      var icon = OwnStringArgument(type, "DesignerIconAttribute") ?? type.Name;
      string? defaultEvent = null;
      for (var t = type; t is not null && defaultEvent is null; t = t.BaseType)
        defaultEvent = OwnStringArgument(t, "DesignerDefaultEventAttribute");

      sb.AppendLine();
      sb.Append("        private static ").Append(Model).Append("DesignerTypeInfo __DesignerType")
        .Append(index.ToString(CultureInfo.InvariantCulture)).AppendLine("() => new(");
      sb.Append("            ").Append(Quote(fullName)).Append(", typeof(").Append(typeName).Append("), ")
        .Append(Quote(category)).Append(", ").Append(Quote(icon)).Append(", ")
        .Append(toolbox ? "true" : "false").AppendLine(",");
      sb.Append("            static () => new ").Append(typeName).AppendLine("(),");
      sb.Append("            new ").Append(Model).Append("DesignerPropertyInfo[] {");
      AppendIndices(sb, "__DesignerMembers.P", properties);
      sb.AppendLine(" },");
      sb.Append("            new ").Append(Model).Append("DesignerEventInfo[] {");
      AppendIndices(sb, "__DesignerMembers.E", events);
      if (extenders.Count == 0) {
        sb.Append(" })");
      } else {
        sb.AppendLine(" },");
        sb.Append("            new ").Append(Model).AppendLine("DesignerExtenderInfo[]");
        sb.AppendLine("            {");
        foreach (var extender in extenders)
          sb.Append("                ").Append(extender).AppendLine(",");

        sb.Append("            })");
      }

      if (defaultEvent is not null)
        sb.Append(" { DefaultEvent = ").Append(Quote(defaultEvent)).Append(" }");
      sb.AppendLine(";");
    }

    private static void AppendIndices(StringBuilder sb, string prefix, List<int> indices) {
      for (var i = 0; i < indices.Count; ++i)
        sb.Append(i == 0 ? " " : ", ").Append(prefix).Append(indices[i].ToString(CultureInfo.InvariantCulture));
    }
  }

  // --- Selection rules -----------------------------------------------------------------------------

  private static IEnumerable<INamedTypeSymbol> AllTypes(INamespaceSymbol ns) {
    foreach (var member in ns.GetMembers()) {
      if (member is INamespaceSymbol child) {
        foreach (var type in AllTypes(child))
          yield return type;
      } else if (member is INamedTypeSymbol type) {
        foreach (var nested in WithNested(type))
          yield return nested;
      }
    }
  }

  private static IEnumerable<INamedTypeSymbol> WithNested(INamedTypeSymbol type) {
    yield return type;
    foreach (var nested in type.GetTypeMembers())
      foreach (var inner in WithNested(nested))
        yield return inner;
  }

  private static bool IsEffectivelyPublic(INamedTypeSymbol type) {
    for (ISymbol? current = type; current is INamedTypeSymbol named; current = named.ContainingType)
      if (named.DeclaredAccessibility != Accessibility.Public)
        return false;

    return true;
  }

  /// <summary>A type the designer can place: a concrete, non-generic control or component it can construct.</summary>
  private static bool IsDesignable(INamedTypeSymbol type) {
    if (type.TypeKind != TypeKind.Class || type.IsAbstract || type.IsStatic || IsObsolete(type))
      return false;

    for (var current = type; current is not null; current = current.ContainingType)
      if (current.Arity > 0)
        return false;

    if (!DerivesFrom(type, ControlType) && !DerivesFrom(type, ComponentType))
      return false;

    foreach (var constructor in type.InstanceConstructors)
      if (constructor.DeclaredAccessibility == Accessibility.Public && constructor.Parameters.Length == 0)
        return true;

    return false;
  }

  private static bool DerivesFrom(INamedTypeSymbol type, string baseName) {
    for (var current = type.BaseType; current is not null; current = current.BaseType)
      if (current.ToDisplayString() == baseName)
        return true;

    return false;
  }

  /// <summary>A property the designer can show and write: public get and set, a value type it can hold, browsable.</summary>
  private static bool IsDesignableProperty(IPropertySymbol property, bool browsableOnly) {
    if (property.GetMethod is not { DeclaredAccessibility: Accessibility.Public }
        || property.SetMethod is not { DeclaredAccessibility: Accessibility.Public, IsInitOnly: false }
        || property.ReturnsByRef || property.ReturnsByRefReadonly)
      return false;

    var type = property.Type;
    if (type.TypeKind is TypeKind.Delegate or TypeKind.Pointer or TypeKind.FunctionPointer or TypeKind.TypeParameter
        || type.IsRefLikeType)
      return false;

    return browsableOnly ? IsBrowsable(property) : !IsObsolete(property);
  }

  /// <summary>
  /// Browsable and not <c>[Obsolete]</c>: the designer should not offer what the author is retiring, and
  /// touching it would put an obsolescence warning (or error) into the generated file.
  /// </summary>
  private static bool IsBrowsable(ISymbol member) {
    if (IsObsolete(member))
      return false;

    var attribute = FindAttribute(member, "DesignerBrowsableAttribute");
    return attribute is null || attribute.ConstructorArguments.Length == 0 || attribute.ConstructorArguments[0].Value is not false;
  }

  private static bool IsObsolete(ISymbol symbol) {
    foreach (var attribute in symbol.GetAttributes())
      if (attribute.AttributeClass?.ToDisplayString() == "System.ObsoleteAttribute")
        return true;

    return false;
  }

  /// <summary>An attribute on the member or, failing that, on the member it overrides, nearest first.</summary>
  private static AttributeData? FindAttribute(ISymbol member, string attributeName) {
    for (var current = member; current is not null; current = Overridden(current))
      foreach (var attribute in current.GetAttributes())
        if (attribute.AttributeClass?.Name == attributeName)
          return attribute;

    return null;
  }

  private static ISymbol? Overridden(ISymbol member) => member switch {
    IPropertySymbol p => p.OverriddenProperty,
    IEventSymbol e => e.OverriddenEvent,
    _ => null,
  };

  private static string? StringArgument(ISymbol member, string attributeName)
      => FindAttribute(member, attributeName) is { ConstructorArguments.Length: > 0 } a ? a.ConstructorArguments[0].Value as string : null;

  private static string? OwnStringArgument(ISymbol symbol, string attributeName) {
    foreach (var attribute in symbol.GetAttributes())
      if (attribute.AttributeClass?.Name == attributeName && attribute.ConstructorArguments.Length > 0)
        return attribute.ConstructorArguments[0].Value as string;

    return null;
  }

  private static bool? OwnBoolArgument(ISymbol symbol, string attributeName) {
    foreach (var attribute in symbol.GetAttributes())
      if (attribute.AttributeClass?.Name == attributeName && attribute.ConstructorArguments.Length > 0)
        return attribute.ConstructorArguments[0].Value as bool?;

    return null;
  }

  // --- Default values ------------------------------------------------------------------------------

  /// <summary>
  /// The attribute argument as an expression that boxes to the property's own type, or <see langword="null"/>
  /// when it is not a value of that type: <c>[DesignerDefault(0)]</c> on a <c>double</c> must box a
  /// <c>double</c>, or the default never equals the property's value.
  /// </summary>
  private static string? DefaultExpression(TypedConstant argument, ITypeSymbol propertyType) {
    var target = Unwrap(propertyType);
    var nullable = !ReferenceEquals(target, propertyType) || propertyType.IsReferenceType;

    if (argument.IsNull)
      return nullable ? "null" : null;

    if (argument.Kind is not (TypedConstantKind.Primitive or TypedConstantKind.Enum) || argument.Type is null)
      return null;

    var literal = Literal(argument.Value);
    if (literal is null)
      return null;

    if (target.SpecialType == SpecialType.System_Object)
      return argument.Kind == TypedConstantKind.Enum ? $"({argument.Type.ToDisplayString(_FullName)})({literal})" : literal;

    var cast = $"({target.ToDisplayString(_FullName)})({literal})";
    if (argument.Kind == TypedConstantKind.Enum)
      return SymbolEqualityComparer.Default.Equals(argument.Type, target) ? cast : null;

    if (SymbolEqualityComparer.Default.Equals(argument.Type, target))
      return cast;

    return IsNumeric(argument.Type) && IsNumeric(target) ? cast : null;
  }

  private static string? Literal(object? value) => value switch {
    double d when double.IsNaN(d) => "double.NaN",
    double d when double.IsPositiveInfinity(d) => "double.PositiveInfinity",
    double d when double.IsNegativeInfinity(d) => "double.NegativeInfinity",
    float f when float.IsNaN(f) => "float.NaN",
    float f when float.IsPositiveInfinity(f) => "float.PositiveInfinity",
    float f when float.IsNegativeInfinity(f) => "float.NegativeInfinity",
    double d => d.ToString("R", CultureInfo.InvariantCulture) + "D",
    float f => f.ToString("R", CultureInfo.InvariantCulture) + "F",
    null => null,
    _ => SymbolDisplay.FormatPrimitive(value, quoteStrings: true, useHexadecimalNumbers: false),
  };

  private static ITypeSymbol Unwrap(ITypeSymbol type)
      => type is INamedTypeSymbol { ConstructedFrom.SpecialType: SpecialType.System_Nullable_T } n ? n.TypeArguments[0] : type;

  private static bool IsNumeric(ITypeSymbol type) => type.SpecialType
      is SpecialType.System_Byte or SpecialType.System_SByte
      or SpecialType.System_Int16 or SpecialType.System_UInt16
      or SpecialType.System_Int32 or SpecialType.System_UInt32
      or SpecialType.System_Int64 or SpecialType.System_UInt64
      or SpecialType.System_Single or SpecialType.System_Double or SpecialType.System_Decimal;

  // --- Documentation -------------------------------------------------------------------------------

  /// <summary>Member id → summary text, from one compiler-written XML documentation file.</summary>
  private static Dictionary<string, string> ReadDocumentationFile(string? text) {
    var result = new Dictionary<string, string>(StringComparer.Ordinal);
    if (string.IsNullOrEmpty(text))
      return result;

    try {
      var root = XDocument.Parse(text).Root;
      if (root?.Name.LocalName != "doc")
        return result;

      foreach (var member in root.Descendants("member"))
        if (member.Attribute("name")?.Value is { } id && Summary(member) is { } summary)
          result[id] = summary;
    } catch (System.Xml.XmlException) {
      // Not a documentation file after all; it simply contributes nothing.
    }

    return result;
  }

  /// <summary>
  /// A member's summary as plain text: its own comment when the compiler has it (source symbols), the
  /// referenced assembly's documentation file otherwise, and the overridden member's when it only says
  /// <c>&lt;inheritdoc/&gt;</c>.
  /// </summary>
  private static string? Describe(ISymbol member, Dictionary<string, string> docs) {
    for (var current = member; current is not null; current = Overridden(current)) {
      var xml = current.GetDocumentationCommentXml(expandIncludes: true);
      if (!string.IsNullOrWhiteSpace(xml)) {
        try {
          if (Summary(XElement.Parse(xml)) is { } summary)
            return summary;
        } catch (System.Xml.XmlException) {
          // A malformed comment describes nothing; fall through to the file.
        }
      }

      if (current.GetDocumentationCommentId() is { } id && docs.TryGetValue(id, out var fromFile))
        return fromFile;
    }

    return null;
  }

  private static string? Summary(XElement member) {
    var summary = member.Element("summary");
    if (summary is null)
      return null;

    var sb = new StringBuilder();
    AppendText(sb, summary);
    var text = CollapseWhitespace(sb.ToString());
    return text.Length == 0 ? null : text;
  }

  private static void AppendText(StringBuilder sb, XElement element) {
    foreach (var node in element.Nodes()) {
      switch (node) {
        case XText text:
          sb.Append(text.Value);
          break;
        case XElement { Name.LocalName: "see" or "seealso" } see when see.Attribute("langword")?.Value is { } word:
          sb.Append(word);
          break;
        case XElement { Name.LocalName: "see" or "seealso" } see when see.Attribute("cref")?.Value is { } cref && !see.Nodes().Any():
          sb.Append(CrefName(cref));
          break;
        case XElement { Name.LocalName: "paramref" or "typeparamref" } reference:
          sb.Append(reference.Attribute("name")?.Value);
          break;
        case XElement child:
          AppendText(sb, child);
          break;
      }
    }
  }

  /// <summary><c>T:Hawkynt.NativeForms.Button</c> → <c>Button</c>; <c>M:A.B.C(System.Int32)</c> → <c>C</c>.</summary>
  private static string CrefName(string cref) {
    var colon = cref.IndexOf(':');
    var name = colon is 1 ? cref.Substring(2) : cref;
    var paren = name.IndexOf('(');
    if (paren >= 0)
      name = name.Substring(0, paren);

    var dot = name.LastIndexOf('.');
    if (dot >= 0)
      name = name.Substring(dot + 1);

    var tick = name.IndexOf('`');
    return tick >= 0 ? name.Substring(0, tick) : name;
  }

  private static string CollapseWhitespace(string text) {
    var sb = new StringBuilder(text.Length);
    var pendingSpace = false;
    foreach (var c in text) {
      if (char.IsWhiteSpace(c)) {
        pendingSpace = sb.Length > 0;
        continue;
      }

      if (pendingSpace)
        sb.Append(' ');

      pendingSpace = false;
      sb.Append(c);
    }

    return sb.ToString();
  }

  // --- Text helpers --------------------------------------------------------------------------------

  private static string Escape(string name) => SyntaxFacts.GetKeywordKind(name) != SyntaxKind.None ? "@" + name : name;

  private static string Quote(string value) => SymbolDisplay.FormatLiteral(value, quote: true);
}
