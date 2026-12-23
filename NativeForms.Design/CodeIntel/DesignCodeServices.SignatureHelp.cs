using Hawkynt.NativeForms.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Hawkynt.NativeForms.Design;

// Parameter info from Roslyn's public API (its signature-help providers are internal): the argument list around
// the caret, the overloads the call can mean, the one that fits the arguments typed so far, and the parameter
// the caret is in.
public sealed partial class DesignCodeServices {
  private static readonly SymbolDisplayFormat _TypeFormat = SymbolDisplayFormat.MinimallyQualifiedFormat
    .AddMiscellaneousOptions(SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);

  private void AttachSignatureHelp()
    => this.Editor.SignatureHelpSource = (request, token) => new(Task.Run(() => this.SignatureHelpAsync(request.Snapshot, request.CaretOffset, token), token));

  private void DetachSignatureHelp() => this.Editor.SignatureHelpSource = null;

  /// <summary>The overloads of the call, indexer, attribute or generic name whose argument list holds the caret.</summary>
  internal async Task<SignatureHelp?> SignatureHelpAsync(TextSnapshot snapshot, int caret, CancellationToken cancellationToken) {
    if (this.DocumentAt(snapshot) is not { } document
        || await document.GetSyntaxRootAsync(cancellationToken) is not { } root
        || await document.GetSemanticModelAsync(cancellationToken) is not { } model)
      return null;

    if (FindArgumentList(root, caret) is not { } site)
      return null;

    var candidates = Candidates(model, site.Owner, caret);
    if (candidates.Count == 0)
      return null;

    var generic = site.Owner is GenericNameSyntax;
    var index = site.Separators.Count(s => s.SpanStart < caret);
    var arguments = site.Arguments;
    var name = index < arguments.Count ? NameOf(arguments[index]) : null;

    // Overloads that can take an argument at the caret's position, fewest parameters first.
    var fitting = candidates.Where(c => Parameters(c, generic).Count > index || !generic && IsParams(c) || name is not null).ToList();
    if (fitting.Count == 0)
      fitting = candidates;
    fitting = [.. fitting.Select((c, i) => (Symbol: c, Order: i)).OrderBy(c => Parameters(c.Symbol, generic).Count).ThenBy(c => c.Order).Select(c => c.Symbol)];

    var chosen = generic ? fitting[0] : Chosen(model, site, fitting);
    var active = generic ? index : ActiveParameter(chosen, index, name);
    var signatures = fitting.Select(s => Signature(s, model, caret, generic)).ToList();
    return new SignatureHelp(signatures, fitting.IndexOf(chosen), active);
  }

  /// <summary>Where the arguments go: the list's owner, its arguments' syntax and the separating commas.</summary>
  private sealed record ArgumentSite(SyntaxNode Owner, IReadOnlyList<SyntaxNode> Arguments, IReadOnlyList<SyntaxToken> Separators);

  /// <summary>The innermost argument list whose parentheses (or brackets, angle brackets) enclose the caret.</summary>
  private static ArgumentSite? FindArgumentList(SyntaxNode root, int caret) {
    var token = root.FindToken(caret);
    if (token.SpanStart >= caret)
      token = token.GetPreviousToken();

    for (var node = token.Parent; node is not null; node = node.Parent) {
      var (open, close, site) = node switch {
        ArgumentListSyntax list => (list.OpenParenToken, list.CloseParenToken, new ArgumentSite(list.Parent!, list.Arguments, list.Arguments.GetSeparators().ToList())),
        BracketedArgumentListSyntax list => (list.OpenBracketToken, list.CloseBracketToken, new ArgumentSite(list.Parent!, list.Arguments, list.Arguments.GetSeparators().ToList())),
        AttributeArgumentListSyntax list => (list.OpenParenToken, list.CloseParenToken, new ArgumentSite(list.Parent!, list.Arguments, list.Arguments.GetSeparators().ToList())),
        TypeArgumentListSyntax list => (list.LessThanToken, list.GreaterThanToken, new ArgumentSite(list.Parent!, list.Arguments, list.Arguments.GetSeparators().ToList())),
        _ => (default, default, null),
      };
      if (site is not null && caret > open.SpanStart && (close.IsMissing || caret <= close.SpanStart))
        return site;

      // A call's list ends at a statement; the caret beyond it is not in one.
      if (node is StatementSyntax or MemberDeclarationSyntax)
        break;
    }

    return null;
  }

  /// <summary>The symbols the list's owner can mean: methods, constructors, indexers, generic types or methods.</summary>
  private static List<ISymbol> Candidates(SemanticModel model, SyntaxNode owner, int position) {
    IEnumerable<ISymbol> symbols = owner switch {
      InvocationExpressionSyntax call => Invocable(model, call),
      BaseObjectCreationExpressionSyntax creation => Constructors(CreatedType(model, creation)),
      ConstructorInitializerSyntax initializer => Constructors(InitializedType(model, initializer)),
      PrimaryConstructorBaseTypeSyntax primary => Constructors(model.GetTypeInfo(primary.Type).Type as INamedTypeSymbol),
      ElementAccessExpressionSyntax access => Indexers(model.GetTypeInfo(access.Expression).Type),
      ElementBindingExpressionSyntax => [],
      AttributeSyntax attribute => Constructors(AttributeType(model, attribute)),
      GenericNameSyntax generic => Generic(model, generic),
      _ => [],
    };

    return [.. symbols.Where(s => model.IsAccessible(position, s)).Distinct(SymbolEqualityComparer.Default)];
  }

  private static IEnumerable<ISymbol> Invocable(SemanticModel model, InvocationExpressionSyntax call) {
    var group = model.GetMemberGroup(call.Expression);
    if (group.Length > 0)
      return group.OfType<IMethodSymbol>();

    var info = model.GetSymbolInfo(call.Expression);
    if (info.Symbol is IMethodSymbol method)
      return [method];

    // A delegate called: its Invoke.
    return model.GetTypeInfo(call.Expression).Type is INamedTypeSymbol { DelegateInvokeMethod: { } invoke } ? [invoke] : info.CandidateSymbols.OfType<IMethodSymbol>();
  }

  private static INamedTypeSymbol? CreatedType(SemanticModel model, BaseObjectCreationExpressionSyntax creation) => creation switch {
    ObjectCreationExpressionSyntax explicitType => model.GetSymbolInfo(explicitType.Type).Symbol as INamedTypeSymbol
      ?? model.GetTypeInfo(explicitType).Type as INamedTypeSymbol,
    _ => model.GetTypeInfo(creation).ConvertedType as INamedTypeSymbol ?? model.GetTypeInfo(creation).Type as INamedTypeSymbol,
  };

  private static INamedTypeSymbol? InitializedType(SemanticModel model, ConstructorInitializerSyntax initializer) {
    var type = initializer.FirstAncestorOrSelf<BaseTypeDeclarationSyntax>() is { } declaration ? model.GetDeclaredSymbol(declaration) as INamedTypeSymbol : null;
    return initializer.IsKind(SyntaxKind.BaseConstructorInitializer) ? type?.BaseType : type;
  }

  private static INamedTypeSymbol? AttributeType(SemanticModel model, AttributeSyntax attribute) {
    var info = model.GetSymbolInfo(attribute);
    return (info.Symbol ?? info.CandidateSymbols.FirstOrDefault()) is IMethodSymbol constructor ? constructor.ContainingType : null;
  }

  private static IEnumerable<ISymbol> Constructors(INamedTypeSymbol? type)
    => type is null or { TypeKind: TypeKind.Error } ? [] : type.InstanceConstructors.Where(c => !(c.IsImplicitlyDeclared && type.TypeKind == TypeKind.Struct && type.InstanceConstructors.Length > 1));

  private static IEnumerable<ISymbol> Indexers(ITypeSymbol? type) {
    for (var current = type; current is not null; current = current.BaseType) {
      var indexers = current.GetMembers().OfType<IPropertySymbol>().Where(p => p.IsIndexer).ToList();
      if (indexers.Count > 0)
        return indexers;
    }

    return [];
  }

  private static IEnumerable<ISymbol> Generic(SemanticModel model, GenericNameSyntax generic) {
    var info = model.GetSymbolInfo(generic);
    var arity = generic.TypeArgumentList.Arguments.Count;
    var found = info.Symbol is { } symbol ? [symbol] : info.CandidateSymbols.ToList();
    if (found.Count == 0)
      found = [.. model.LookupSymbols(generic.SpanStart, name: generic.Identifier.ValueText)
        .Where(s => s is INamedTypeSymbol { Arity: > 0 } or IMethodSymbol { Arity: > 0 })];

    return found.Select(s => s is IMethodSymbol m ? m.OriginalDefinition : s is INamedTypeSymbol t ? t.OriginalDefinition : s)
      .Where(s => TypeParameters(s).Count >= arity);
  }

  private static IReadOnlyList<ITypeParameterSymbol> TypeParameters(ISymbol symbol) => symbol switch {
    IMethodSymbol method => method.TypeParameters,
    INamedTypeSymbol type => type.TypeParameters,
    _ => [],
  };

  /// <summary>The parameters an overload shows: a generic name's type parameters, else its parameters.</summary>
  private static IReadOnlyList<ISymbol> Parameters(ISymbol symbol, bool generic = false) => symbol switch {
    _ when generic => TypeParameters(symbol),
    IMethodSymbol method => method.Parameters,
    IPropertySymbol property => property.Parameters,
    _ => TypeParameters(symbol),
  };

  private static bool IsParams(ISymbol symbol) => Parameters(symbol) is { Count: > 0 } parameters && parameters[^1] is IParameterSymbol { IsParams: true };

  private static string? NameOf(SyntaxNode argument) => argument switch {
    ArgumentSyntax { NameColon: { } colon } => colon.Name.Identifier.ValueText,
    AttributeArgumentSyntax { NameColon: { } colon } => colon.Name.Identifier.ValueText,
    _ => null,
  };

  /// <summary>
  /// The overload the call resolves to, else the one whose parameters take most of the arguments typed so far
  /// (fewest parameters on a tie).
  /// </summary>
  private static ISymbol Chosen(SemanticModel model, ArgumentSite site, List<ISymbol> overloads) {
    if (model.GetSymbolInfo(site.Owner).Symbol is { } resolved
        && overloads.FirstOrDefault(o => SymbolEqualityComparer.Default.Equals(o, resolved) || SymbolEqualityComparer.Default.Equals(o, resolved.OriginalDefinition)) is { } match)
      return match;

    var best = overloads[0];
    var bestScore = int.MinValue;
    foreach (var overload in overloads) {
      var score = Score(model, site, overload);
      if (score > bestScore) {
        best = overload;
        bestScore = score;
      }
    }

    return best;
  }

  private static int Score(SemanticModel model, ArgumentSite site, ISymbol overload) {
    var parameters = Parameters(overload);
    var score = 0;
    for (var i = 0; i < site.Arguments.Count; ++i) {
      if (site.Arguments[i] is not ArgumentSyntax { Expression: { IsMissing: false } expression } argument)
        continue;

      var parameter = NameOf(argument) is { } name
        ? parameters.OfType<IParameterSymbol>().FirstOrDefault(p => p.Name == name)
        : i < parameters.Count ? parameters[i] as IParameterSymbol : IsParams(overload) ? parameters[^1] as IParameterSymbol : null;
      if (parameter is null) {
        score -= 100;
        continue;
      }

      var type = parameter.IsParams && i >= parameters.Count - 1 && parameter.Type is IArrayTypeSymbol array && !model.ClassifyConversion(expression, parameter.Type).IsImplicit
        ? array.ElementType
        : parameter.Type;
      score += model.ClassifyConversion(expression, type).IsImplicit ? 1 : -1;
    }

    return score;
  }

  private static int ActiveParameter(ISymbol overload, int index, string? name) {
    var parameters = Parameters(overload);
    if (name is not null)
      for (var i = 0; i < parameters.Count; ++i)
        if (parameters[i].Name == name)
          return i;

    return parameters.Count > 0 && index >= parameters.Count && IsParams(overload) ? parameters.Count - 1 : index;
  }

  /// <summary>An overload's label, with each parameter's label as it appears in it, and the XML documentation.</summary>
  private static CodeSignature Signature(ISymbol symbol, SemanticModel model, int position, bool generic) {
    string Type(ITypeSymbol type) => type.ToMinimalDisplayString(model, position, _TypeFormat);

    var xml = symbol.GetDocumentationCommentXml(expandIncludes: true);
    var parameters = Parameters(symbol, generic);
    var labels = parameters.Select(p => p switch {
      IParameterSymbol parameter => ParameterLabel(parameter, Type),
      _ => p.Name,
    }).ToList();

    generic |= symbol is INamedTypeSymbol;
    var (open, close) = generic ? ("<", ">") : symbol is IPropertySymbol ? ("[", "]") : ("(", ")");
    var head = symbol switch {
      _ when generic && symbol is IMethodSymbol method => $"{Type(method.ReturnType)} {method.Name}",
      _ when generic => symbol.Name,
      IMethodSymbol { MethodKind: MethodKind.Constructor } constructor => Type(constructor.ContainingType),
      IMethodSymbol { MethodKind: MethodKind.DelegateInvoke } invoke => $"{Type(invoke.ReturnType)} {Type(invoke.ContainingType)}",
      IMethodSymbol method => $"{Type(method.ReturnType)} {Type(method.ContainingType)}.{method.Name}{TypeParameterList(method)}",
      IPropertySymbol indexer => $"{Type(indexer.Type)} {Type(indexer.ContainingType)}.this",
      _ => symbol.Name,
    };

    var documented = parameters.Zip(labels, (p, label) => new CodeSignatureParameter(label,
      p is ITypeParameterSymbol ? DocumentationText.TypeParameter(xml, p.Name) : DocumentationText.Parameter(xml, p.Name))).ToList();
    return new CodeSignature(head + open + string.Join(", ", labels) + close, documented, DocumentationText.Summary(xml));
  }

  private static string TypeParameterList(IMethodSymbol method)
    => method.TypeParameters.Length == 0 ? "" : "<" + string.Join(", ", method.TypeArguments.Select(t => t.Name)) + ">";

  private static string ParameterLabel(IParameterSymbol parameter, Func<ITypeSymbol, string> type) {
    var modifier = parameter switch {
      { IsParams: true } => "params ",
      { RefKind: RefKind.Ref } => "ref ",
      { RefKind: RefKind.Out } => "out ",
      { RefKind: RefKind.In } => "in ",
      { RefKind: RefKind.RefReadOnlyParameter } => "ref readonly ",
      _ => "",
    };
    var label = $"{modifier}{type(parameter.Type)} {parameter.Name}";
    if (parameter.HasExplicitDefaultValue)
      label += " = " + DefaultValue(parameter);

    return label;
  }

  private static string DefaultValue(IParameterSymbol parameter) {
    var value = parameter.ExplicitDefaultValue;
    if (value is null)
      return parameter.Type.IsValueType && parameter.Type.OriginalDefinition.SpecialType != SpecialType.System_Nullable_T ? "default" : "null";

    if (parameter.Type is INamedTypeSymbol { TypeKind: TypeKind.Enum } enumType
        && enumType.GetMembers().OfType<IFieldSymbol>().FirstOrDefault(f => f.HasConstantValue && Equals(f.ConstantValue, value)) is { } member)
      return $"{enumType.Name}.{member.Name}";

    return SymbolDisplay.FormatPrimitive(value, quoteStrings: true, useHexadecimalNumbers: false) ?? "null";
  }
}
