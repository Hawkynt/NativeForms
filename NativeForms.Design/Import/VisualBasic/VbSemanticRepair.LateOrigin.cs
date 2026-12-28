using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Hawkynt.NativeForms.Design.VisualBasic;

internal static partial class VbSemanticRepair {
  /// <summary>What an expression of the type <c>Object</c> can hold, read from every place of the project that gives it a value.</summary>
  private sealed class Origin {
    /// <summary>The static types of the values; a value may be of a derived type.</summary>
    internal HashSet<ITypeSymbol> Types { get; } = new(SymbolEqualityComparer.Default);
    private readonly HashSet<ITypeSymbol> _created = new(SymbolEqualityComparer.Default);
    private readonly HashSet<ITypeSymbol> _declared = new(SymbolEqualityComparer.Default);
    /// <summary>Whether values may also come from a place the project does not show.</summary>
    internal bool Open { get; set; }
    /// <summary>Whether a value comes from a member that is itself bound late and not decided yet.</summary>
    internal bool Pending { get; set; }
    /// <summary>The ProgID of a COM object the expression can hold; empty where the code does not say which.</summary>
    internal string? Com { get; set; }
    /// <summary>A type the project names and nobody declares, as of a package that is missing.</summary>
    internal string? Missing { get; set; }

    /// <param name="type">The type of a value.</param>
    /// <param name="created">Whether the value is made with <c>New</c>, so it cannot be of a derived type.</param>
    internal void Add(ITypeSymbol type, bool created = false) {
      this.Types.Add(type);
      (created ? _created : _declared).Add(type);
    }

    /// <summary>Whether no value of a type is of one derived from it.</summary>
    internal bool IsExact(ITypeSymbol type) => _created.Contains(type) && !_declared.Contains(type) && !this.Open && !this.Pending;

    internal void Add(Origin other) {
      _created.UnionWith(other._created);
      _declared.UnionWith(other._declared);
      this.Types.UnionWith(other.Types);
      this.Open |= other.Open;
      this.Pending |= other.Pending;
      this.Com = string.IsNullOrEmpty(this.Com) ? other.Com ?? this.Com : this.Com;
      this.Missing ??= other.Missing;
    }
  }

  /// <summary>
  /// Follows <c>Object</c> values through the project: assignments, arguments, results, the elements of untyped
  /// collections, and the sender of the events a handler is subscribed to.
  /// </summary>
  private sealed class LateFlow {
    /// <summary>A value some code stores: the expression, the elements of the expression, or only a type.</summary>
    private readonly record struct Source(ExpressionSyntax? Value, bool Elements = false, ITypeSymbol? Type = null, bool Open = false);

    private readonly CSharpCompilation _compilation;
    private readonly CancellationToken _token;
    private readonly bool _library;
    private readonly Dictionary<SyntaxTree, SemanticModel> _models = [];
    private readonly Dictionary<ISymbol, List<Source>> _values = new(SymbolEqualityComparer.Default);
    /// <summary>What code puts into the collection a variable holds.</summary>
    private readonly Dictionary<ISymbol, List<Source>> _elements = new(SymbolEqualityComparer.Default);
    private readonly Dictionary<ISymbol, List<(IEventSymbol? Event, ExpressionSyntax? Sender, ITypeSymbol? This)>> _subscriptions = new(SymbolEqualityComparer.Default);
    /// <summary>The arguments the project raises its own events with.</summary>
    private readonly Dictionary<ISymbol, List<ArgumentListSyntax>> _raised = new(SymbolEqualityComparer.Default);
    private readonly HashSet<ISymbol> _handedOver = new(SymbolEqualityComparer.Default);
    private readonly HashSet<ISymbol> _shared = new(SymbolEqualityComparer.Default);
    private readonly HashSet<ITypeSymbol> _boxed = new(SymbolEqualityComparer.Default);
    private readonly HashSet<ITypeSymbol> _used = new(SymbolEqualityComparer.Default);

    /// <summary>The types of the values the project turns into an <c>Object</c> somewhere.</summary>
    internal IReadOnlySet<ITypeSymbol> Boxed => _boxed;
    /// <summary>The types of all expressions of the project.</summary>
    internal IReadOnlySet<ITypeSymbol> Used => _used;

    internal LateFlow(CSharpCompilation compilation, bool library, CancellationToken token) {
      _compilation = compilation;
      _library = library;
      _token = token;
      foreach (var tree in compilation.SyntaxTrees)
        this.Read(tree);
    }

    internal SemanticModel Model(SyntaxNode node) => _models.TryGetValue(node.SyntaxTree, out var model) ? model : _models[node.SyntaxTree] = _compilation.GetSemanticModel(node.SyntaxTree);

    private static void Add<T>(Dictionary<ISymbol, List<T>> map, ISymbol? key, T value) {
      if (key is null)
        return;
      key = key.OriginalDefinition;
      (map.TryGetValue(key, out var list) ? list : map[key] = []).Add(value);
    }

    private ISymbol? Symbol(SyntaxNode node) {
      var info = this.Model(node).GetSymbolInfo(node, _token);
      return info.Symbol ?? (info.CandidateSymbols.Length == 1 ? info.CandidateSymbols[0] : null);
    }

    private static bool IsUntyped(ITypeSymbol? type) => type?.SpecialType == SpecialType.System_Object;

    // ---- Reading the project ----------------------------------------------------------------------------

    private void Read(SyntaxTree tree) {
      foreach (var node in tree.GetRoot(_token).DescendantNodes()) {
        _token.ThrowIfCancellationRequested();
        if (node is ExpressionSyntax expression)
          this.Note(expression);
        switch (node) {
          case VariableDeclaratorSyntax { Initializer.Value: { } value }:
            this.Store(this.Model(node).GetDeclaredSymbol(node, _token), value);
            break;
          case PropertyDeclarationSyntax property:
            if (property.Initializer?.Value is { } initial)
              this.Store(this.Model(node).GetDeclaredSymbol(property, _token), initial);
            if (property.ExpressionBody is { } arrow)
              this.Store(this.Model(node).GetDeclaredSymbol(property, _token), arrow.Expression);
            break;
          case MethodDeclarationSyntax { ExpressionBody.Expression: { } body }:
            this.Store(this.Model(node).GetDeclaredSymbol(node, _token), body);
            break;
          case AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.AddAssignmentExpression } subscription when this.Symbol(subscription.Left) is IEventSymbol @event:
            this.Subscribe(@event, (subscription.Left as MemberAccessExpressionSyntax)?.Expression, subscription);
            break;
          case AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.SimpleAssignmentExpression or (int)SyntaxKind.CoalesceAssignmentExpression } assignment:
            if (assignment.Left is ElementAccessExpressionSyntax element)
              Add(_elements, this.Symbol(element.Expression), new(assignment.Right));
            else if (assignment.Right is InitializerExpressionSyntax)
              break;
            else
              this.Store(this.Symbol(assignment.Left), assignment.Right);
            break;
          case ForEachStatementSyntax loop:
            Add(_values, this.Model(loop).GetDeclaredSymbol(loop, _token), new(loop.Expression, Elements: true));
            break;
          case ReturnStatementSyntax { Expression: { } result }:
            for (var owner = this.Model(node).GetEnclosingSymbol(node.SpanStart, _token) as IMethodSymbol; owner is not null; owner = owner.OverriddenMethod)
              this.Store(owner.AssociatedSymbol ?? owner, result);
            break;
          case ArgumentListSyntax list:
            this.Arguments(list);
            break;
        }
      }
    }

    private void Note(ExpressionSyntax expression) {
      var info = this.Model(expression).GetTypeInfo(expression, _token);
      // A method that becomes a delegate is called with arguments nobody can read here, unless it handles an event.
      if (info is { Type: null, ConvertedType.TypeKind: TypeKind.Delegate } && !this.Handles(expression) && this.Symbol(expression) is IMethodSymbol handedOver)
        _handedOver.Add(handedOver.OriginalDefinition);
      if (info.Type is not { } type || type is IErrorTypeSymbol or IDynamicTypeSymbol || IsUntyped(type) || type.SpecialType == SpecialType.System_Void)
        return;
      _used.Add(type.OriginalDefinition);
      if (IsUntyped(info.ConvertedType))
        _boxed.Add(type);
    }

    private bool Handles(ExpressionSyntax method) {
      SyntaxNode? node = method;
      while (node.Parent is ParenthesizedExpressionSyntax or ArgumentSyntax or ArgumentListSyntax or BaseObjectCreationExpressionSyntax || node.Parent is MemberAccessExpressionSyntax access && access.Name == node)
        node = node.Parent;
      return node.Parent is AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.AddAssignmentExpression or (int)SyntaxKind.SubtractAssignmentExpression } subscription && this.Symbol(subscription.Left) is IEventSymbol;
    }

    private void Store(ISymbol? place, ExpressionSyntax value) {
      if (place is null)
        return;
      Add(_values, place, new(value));
      // What a collection starts with.
      if (value is BaseObjectCreationExpressionSyntax { Initializer.Expressions: { Count: > 0 } items })
        foreach (var item in items.Where(i => i is not AssignmentExpressionSyntax))
          Add(_elements, place, new(item is InitializerExpressionSyntax { Expressions: [.., { } last] } ? last : item));
      else if (value is ArrayCreationExpressionSyntax { Initializer.Expressions: var elements })
        foreach (var element in elements)
          Add(_elements, place, new(element));
      else if (value is ImplicitArrayCreationExpressionSyntax { Initializer.Expressions: var inferred })
        foreach (var element in inferred)
          Add(_elements, place, new(element));
    }

    private void Subscribe(IEventSymbol @event, ExpressionSyntax? sender, AssignmentExpressionSyntax subscription) {
      var handler = subscription.Right;
      while (handler is ParenthesizedExpressionSyntax or BaseObjectCreationExpressionSyntax { ArgumentList.Arguments.Count: 1 })
        handler = handler is ParenthesizedExpressionSyntax inner ? inner.Expression : ((BaseObjectCreationExpressionSyntax)handler).ArgumentList!.Arguments[0].Expression;
      Add(_subscriptions, this.Symbol(handler), (@event, sender, this.Model(subscription).GetEnclosingSymbol(subscription.SpanStart, _token)?.ContainingType));
    }

    private void Arguments(ArgumentListSyntax list) {
      if (list.Parent is not (InvocationExpressionSyntax or BaseObjectCreationExpressionSyntax or ConstructorInitializerSyntax) || this.Symbol(list.Parent) is not IMethodSymbol method)
        return;
      if (method.MethodKind == MethodKind.DelegateInvoke) {
        var raised = list.Parent is InvocationExpressionSyntax call ? call.Expression switch {
          MemberBindingExpressionSyntax => call.FirstAncestorOrSelf<ConditionalAccessExpressionSyntax>()?.Expression,
          MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Invoke" } access => access.Expression,
          var direct => direct,
        } : null;
        if (raised is not null)
          Add(_raised, this.Symbol(raised), list);
        return;
      }
      foreach (var (argument, parameter) in Pairs(list, method)) {
        Add(_values, parameter, new(argument.Expression));
        if (parameter.RefKind != RefKind.None && this.Symbol(argument.Expression) is { } variable) {
          _shared.Add(variable.OriginalDefinition);
          Add(_values, variable, new(null, Open: true));
        }
      }
      // What is put into a collection that is not generic.
      if (list.Parent is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Expression: var collection } } && method.DeclaringSyntaxReferences.Length == 0 && Kept(method, list) is { } kept)
        Add(_elements, this.Symbol(collection), kept);
    }

    /// <summary>The argument a method of the base library stores in its collection.</summary>
    private static Source? Kept(IMethodSymbol method, ArgumentListSyntax list) => method.Name switch {
      "Add" when method.ContainingType.Name is "Collection" or "ObjectCollection" => new(list.Arguments[0].Expression),
      "Add" or "Insert" or "Push" or "Enqueue" or "AddFirst" or "AddLast" or "TryAdd" when list.Arguments.Count > 0 => new(list.Arguments[^1].Expression),
      "AddRange" when list.Arguments.Count > 0 => new(list.Arguments[^1].Expression, Elements: true),
      _ => null,
    };

    private static IEnumerable<(ArgumentSyntax Argument, IParameterSymbol Parameter)> Pairs(ArgumentListSyntax list, IMethodSymbol method) {
      method = method.ReducedFrom is null ? method.OriginalDefinition : method;
      for (var i = 0; i < list.Arguments.Count; ++i) {
        var argument = list.Arguments[i];
        var parameter = argument.NameColon is { Name.Identifier.ValueText: var name } ? method.Parameters.FirstOrDefault(p => p.Name == name)
          : i < method.Parameters.Length ? method.Parameters[i] : method.Parameters is [.., { IsParams: true } rest] ? rest : null;
        if (parameter is not null)
          yield return (argument, parameter);
      }
    }

    // ---- Asking -----------------------------------------------------------------------------------------

    /// <summary>What an expression can hold.</summary>
    internal Origin Of(ExpressionSyntax value) => this.Of(value, new(SymbolEqualityComparer.Default));

    private Origin Of(ExpressionSyntax value, HashSet<ISymbol> seen) {
      var origin = new Origin();
      value = Unwrapped(value);
      if (value.Kind() is SyntaxKind.NullLiteralExpression or SyntaxKind.DefaultLiteralExpression)
        return origin;
      if (value is CastExpressionSyntax cast && IsUntyped(this.Model(cast).GetTypeInfo(cast, _token).Type))
        return this.Of(cast.Expression, seen);
      var type = this.Model(value).GetTypeInfo(value, _token).Type;
      if (type is null or IErrorTypeSymbol)
        return this.Unbound(value, type as IErrorTypeSymbol, seen);
      if (!IsUntyped(type)) {
        origin.Add(type, value is BaseObjectCreationExpressionSyntax);
        return origin;
      }
      switch (value) {
        case ConditionalExpressionSyntax conditional:
          origin.Add(this.Of(conditional.WhenTrue, seen));
          origin.Add(this.Of(conditional.WhenFalse, seen));
          return origin;
        case BinaryExpressionSyntax { RawKind: (int)SyntaxKind.CoalesceExpression } coalesce:
          origin.Add(this.Of(coalesce.Left, seen));
          origin.Add(this.Of(coalesce.Right, seen));
          return origin;
        case AssignmentExpressionSyntax assignment:
          return this.Of(assignment.Right, seen);
        case ObjectCreationExpressionSyntax:
          // An Object of its own has no members to bind late.
          return origin;
        case ElementAccessExpressionSyntax element:
          return this.Elements(element.Expression, seen);
        case ConditionalAccessExpressionSyntax { WhenNotNull: InvocationExpressionSyntax or MemberBindingExpressionSyntax } access:
          return this.Of(access.WhenNotNull, seen);
        case InvocationExpressionSyntax call:
          return this.Returned(call, seen);
      }
      return this.Symbol(value) is { } symbol ? this.Of(symbol, seen) : Unknown();
    }

    private static Origin Unknown() => new() { Open = true };

    internal static ExpressionSyntax Unwrapped(ExpressionSyntax value) => value switch {
      ParenthesizedExpressionSyntax inner => Unwrapped(inner.Expression),
      PostfixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.SuppressNullableWarningExpression } sure => Unwrapped(sure.Operand),
      _ => value,
    };

    /// <summary>An expression the compiler has no type for: a member of an <c>Object</c>, or of a type that is missing.</summary>
    private Origin Unbound(ExpressionSyntax value, IErrorTypeSymbol? type, HashSet<ISymbol> seen) {
      var receiver = value switch {
        InvocationExpressionSyntax call => call.Expression is MemberAccessExpressionSyntax member ? member.Expression : null,
        MemberAccessExpressionSyntax member => member.Expression,
        ElementAccessExpressionSyntax element => element.Expression,
        _ => null,
      };
      if (receiver is not null && this.Model(receiver).GetTypeInfo(receiver, _token).Type is var holder) {
        if (IsUntyped(holder)) {
          var origin = this.Of(receiver, seen);
          return new() { Com = origin.Com, Pending = origin.Com is null, Missing = origin.Missing };
        }
        if (holder is null or IErrorTypeSymbol && this.Model(receiver).GetSymbolInfo(receiver, _token).Symbol is not (INamespaceOrTypeSymbol and not IErrorTypeSymbol))
          return this.Unbound(Unwrapped(receiver), holder as IErrorTypeSymbol, seen);
      }
      // var x = o.M(): the local has no type yet, what it is given has an origin.
      if (receiver is null && this.Symbol(value) is ILocalSymbol local && _values.TryGetValue(local, out var given) && given.Any(g => g.Value is not null && this.Model(g.Value).GetTypeInfo(g.Value, _token).Type is null or IErrorTypeSymbol { Name.Length: 0 }))
        return this.Of(local, seen);
      return new() { Open = true, Missing = type is { Name.Length: > 0 } ? type.Name : null };
    }

    private Origin Returned(InvocationExpressionSyntax call, HashSet<ISymbol> seen) {
      if (this.Symbol(call) is not IMethodSymbol method)
        return Unknown();
      var arguments = call.ArgumentList.Arguments;
      var receiver = (call.Expression as MemberAccessExpressionSyntax)?.Expression;
      if (method.DeclaringSyntaxReferences.Length > 0)
        return this.Of(method, seen);
      var origin = new Origin();
      switch (method.ContainingType.Name, method.Name) {
        case ("Interaction", "CreateObject" or "GetObject"):
          origin.Com = arguments.Select(a => a.Expression).OfType<LiteralExpressionSyntax>().LastOrDefault()?.Token.ValueText ?? "";
          return origin;
        case ("Marshal", "GetActiveObject" or "BindToMoniker" or "GetObjectForIUnknown" or "GetTypedObjectForIUnknown"):
          origin.Com = (arguments.FirstOrDefault()?.Expression as LiteralExpressionSyntax)?.Token.ValueText ?? "";
          return origin;
        case ("Interaction", "IIf") when arguments.Count == 3:
          origin.Add(this.Of(arguments[1].Expression, seen));
          origin.Add(this.Of(arguments[2].Expression, seen));
          return origin;
        case ("Activator", "CreateInstance") when arguments is [{ Expression: TypeOfExpressionSyntax created }, ..] && this.Model(call).GetTypeInfo(created.Type, _token).Type is { } made and not IErrorTypeSymbol:
          origin.Add(made);
          return origin;
        case ("Activator", "CreateInstance") when arguments.Count > 0 && this.ProgId(arguments[0].Expression) is { } program:
          origin.Com = program;
          return origin;
        case ("LateBound", "Index") when arguments.Count > 0:
          return this.Elements(arguments[0].Expression, seen);
        case ("LateBound", "Concatenate" or "Text"):
          origin.Add(_compilation.GetSpecialType(SpecialType.System_String));
          return origin;
        case ("LateBound", _):
          // Arithmetic makes numbers, whose members nothing calls.
          return origin;
        case (_, "Clone") when receiver is not null:
          return this.Of(receiver, seen);
        case (_, "Peek" or "Pop" or "Dequeue" or "GetValue" or "GetByIndex") when receiver is not null:
          return this.Elements(receiver, seen);
      }
      return Unknown();
    }

    /// <summary>
    /// The ProgID of <c>Type.GetTypeFromProgID("…")</c>, written in place or stored in a variable; empty where the code does
    /// not say which, <see langword="null"/> for any other type.
    /// </summary>
    private string? ProgId(ExpressionSyntax type) {
      type = Unwrapped(type);
      if (type is not InvocationExpressionSyntax && this.Symbol(type) is ILocalSymbol or IFieldSymbol && _values.TryGetValue(this.Symbol(type)!.OriginalDefinition, out var stored))
        return stored.Select(v => v.Value).OfType<InvocationExpressionSyntax>().Select(this.ProgId).FirstOrDefault(p => p is not null);
      return type is InvocationExpressionSyntax call && this.Symbol(call) is IMethodSymbol { Name: "GetTypeFromProgID" or "GetTypeFromCLSID", ContainingType.Name: "Type" } method
        ? method.Name == "GetTypeFromProgID" ? (call.ArgumentList.Arguments.FirstOrDefault()?.Expression as LiteralExpressionSyntax)?.Token.ValueText ?? "" : "" : null;
    }

    /// <summary>The elements of a collection or array.</summary>
    private Origin Elements(ExpressionSyntax collection, HashSet<ISymbol> seen) {
      collection = Unwrapped(collection);
      var origin = new Origin();
      var type = this.Model(collection).GetTypeInfo(collection, _token).Type;
      if (type is null or IErrorTypeSymbol)
        return this.Unbound(collection, type as IErrorTypeSymbol, seen);
      if (IsUntyped(type)) {
        var held = this.Of(collection, seen);
        origin.Com = held.Com;
        origin.Pending = held.Pending;
        origin.Open = held.Open || held.Types.Count == 0 && held.Com is null;
        foreach (var known in held.Types)
          if (ElementOf(known) is { } typed && !IsUntyped(typed))
            origin.Add(typed);
          else
            origin.Open = true;
        return origin;
      }
      if (ElementOf(type) is { } item && !IsUntyped(item)) {
        origin.Add(item);
        return origin;
      }
      if (this.Symbol(collection) is not { } symbol || !seen.Add(symbol))
        return Unknown();
      if (!_elements.TryGetValue(symbol.OriginalDefinition, out var stored)) {
        origin.Open = true;
        return origin;
      }
      foreach (var source in stored)
        origin.Add(source.Value is null ? Unknown() : source.Elements ? this.Elements(source.Value, seen) : this.Of(source.Value, seen));
      // A collection that is handed over can be filled elsewhere.
      if (!_values.TryGetValue(symbol.OriginalDefinition, out var made) ? symbol is not IPropertySymbol : made.Any(m => m.Value is null || Unwrapped(m.Value) is not (BaseObjectCreationExpressionSyntax or ArrayCreationExpressionSyntax or ImplicitArrayCreationExpressionSyntax or LiteralExpressionSyntax)))
        origin.Open = true;
      return origin;
    }

    /// <summary>The element type of a typed sequence, or of a collection whose indexer says it, as <c>Controls</c>.</summary>
    private static ITypeSymbol? ElementOf(ITypeSymbol type) {
      if (type is IArrayTypeSymbol array)
        return array.ElementType;
      if (type.SpecialType == SpecialType.System_String)
        return null;
      var sequences = type.AllInterfaces.Append(type).OfType<INamedTypeSymbol>().Where(i => i.OriginalDefinition.SpecialType == SpecialType.System_Collections_Generic_IEnumerable_T).ToList();
      if (sequences.Count == 1)
        return sequences[0].TypeArguments[0];
      for (var t = type; t is not null; t = t.BaseType)
        if (t.GetMembers().OfType<IPropertySymbol>().FirstOrDefault(p => p is { IsIndexer: true, Parameters: [{ Type.SpecialType: SpecialType.System_Int32 }] }) is { } indexer)
          return indexer.Type;
      return null;
    }

    private Origin Of(ISymbol symbol, HashSet<ISymbol> seen) {
      symbol = symbol.OriginalDefinition;
      var origin = new Origin();
      if (!seen.Add(symbol))
        return origin;
      var stored = _values.GetValueOrDefault(symbol);
      switch (symbol) {
        case IParameterSymbol parameter:
          this.Parameter(parameter, origin, seen);
          break;
        case IPropertySymbol { DeclaringSyntaxReferences.Length: 0 } or IFieldSymbol { DeclaringSyntaxReferences.Length: 0 }:
          // Tag and its like: what the project stores in it. SelectedItem and its like: what the project never stores.
          origin.Open = stored is null;
          break;
        case IMethodSymbol { IsAbstract: true } or IPropertySymbol { IsAbstract: true }:
          break;
        case ILocalSymbol or IFieldSymbol or IPropertySymbol or IMethodSymbol:
          // Without a value anywhere, it is Nothing, or what the compiler cannot see fills it.
          origin.Open = stored is null || symbol is not IMethodSymbol && this.IsReachableElsewhere(symbol);
          break;
        default:
          return Unknown();
      }
      foreach (var source in stored ?? [])
        if (source.Type is { } type)
          origin.Add(type);
        else if (source.Value is null)
          origin.Open |= source.Open;
        else
          origin.Add(source.Elements ? this.Elements(source.Value, seen) : this.Of(source.Value, seen));
      return origin;
    }

    /// <summary>Whether code outside the project can store into a symbol: only a library's visible members.</summary>
    private bool IsReachableElsewhere(ISymbol symbol) {
      if (!_library)
        return false;
      for (var s = symbol; s is not null and not INamespaceSymbol; s = s.ContainingSymbol)
        if (s is not ILocalSymbol and not IParameterSymbol && s.DeclaredAccessibility is not (Accessibility.Public or Accessibility.Protected or Accessibility.ProtectedOrInternal))
          return false;
      return symbol is not ILocalSymbol;
    }

    private void Parameter(IParameterSymbol parameter, Origin origin, HashSet<ISymbol> seen) {
      if (parameter.ContainingSymbol is not IMethodSymbol method) {
        origin.Open = true;
        return;
      }
      origin.Open = _handedOver.Contains(method.OriginalDefinition);
      var subscriptions = _subscriptions.GetValueOrDefault(method.OriginalDefinition);
      if (subscriptions is null) {
        origin.Open |= !_values.ContainsKey(parameter) || this.IsReachableElsewhere(method) || method.IsOverride || !method.ContainingType.AllInterfaces.IsEmpty && Implements(method);
        return;
      }
      foreach (var (@event, sender, own) in subscriptions) {
        if (_raised.TryGetValue(@event!.OriginalDefinition, out var raised) && !@event.OriginalDefinition.DeclaringSyntaxReferences.IsEmpty) {
          foreach (var list in raised)
            if (parameter.Ordinal < list.Arguments.Count && sender is not null && Unwrapped(list.Arguments[parameter.Ordinal].Expression) is ThisExpressionSyntax)
              // Me is the object the handler is attached to.
              origin.Add(this.Of(sender, seen));
            else if (parameter.Ordinal < list.Arguments.Count)
              origin.Add(this.Of(list.Arguments[parameter.Ordinal].Expression, seen));
          continue;
        }
        // An event of the base library names the object that raises it first.
        if (parameter.Ordinal != 0 || @event.IsStatic || (@event.Type as INamedTypeSymbol)?.DelegateInvokeMethod is not { Parameters: [{ Type.SpecialType: SpecialType.System_Object }, ..] }) {
          origin.Open = true;
          continue;
        }
        if (sender is null or ThisExpressionSyntax or BaseExpressionSyntax) {
          if (own is not null)
            origin.Add(own);
        } else
          origin.Add(this.Of(sender, seen));
      }
    }

    private static bool Implements(IMethodSymbol method)
      => method.ContainingType.AllInterfaces.SelectMany(i => i.GetMembers().OfType<IMethodSymbol>()).Any(m => SymbolEqualityComparer.Default.Equals(method.ContainingType.FindImplementationForInterfaceMember(m), method));

    // ---- Declarations -----------------------------------------------------------------------------------

    /// <summary>Whether code stores a value in a variable only where it is declared.</summary>
    internal bool IsStoredOnce(ISymbol variable) => !_shared.Contains(variable) && _values.GetValueOrDefault(variable) is null or [_];

    /// <summary>
    /// The one type a variable of the type <c>Object</c> can be declared with: every value stored in it has this type
    /// or a derived one, and it is a local or a private field that no call takes by reference.
    /// </summary>
    internal ITypeSymbol? Declarable(ISymbol symbol) {
      if (symbol is not (ILocalSymbol { IsForEach: false } or IFieldSymbol { DeclaredAccessibility: Accessibility.Private, IsConst: false }) || _shared.Contains(symbol) || !_values.TryGetValue(symbol, out var stored))
        return null;
      ITypeSymbol? common = null;
      foreach (var source in stored) {
        if (source.Value is null || source.Elements)
          return null;
        var value = Unwrapped(source.Value);
        if (value.Kind() is SyntaxKind.NullLiteralExpression or SyntaxKind.DefaultLiteralExpression)
          continue;
        if (this.Model(value).GetTypeInfo(value, _token).Type is not { IsReferenceType: true, TypeKind: not (TypeKind.Error or TypeKind.Dynamic or TypeKind.TypeParameter) } type || IsUntyped(type))
          return null;
        if (common is null || _compilation.ClassifyConversion(common, type).IsImplicit)
          common = type;
        else if (!_compilation.ClassifyConversion(type, common).IsImplicit)
          return null;
      }
      return common;
    }
  }
}
