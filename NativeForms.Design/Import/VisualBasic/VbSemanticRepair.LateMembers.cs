using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Hawkynt.NativeForms.Design.VisualBasic;

internal static partial class VbSemanticRepair {
  /// <summary>The class a converted file gets for the members several types share, <c>file</c>-local so no project file changes.</summary>
  private const string LateClass = "LateMembers";

  /// <summary>How code uses a member of an <c>Object</c>.</summary>
  internal enum LateUse { Read, Call, Write, Other }

  /// <summary>A report entry for a line that later rounds may still move.</summary>
  private sealed record LateEntry(string Path, string Text, int Line, string Item, string Detail, OpenCall? Open = null);

  /// <summary>What binds one member of an <c>Object</c>: a type to cast to, or the types a generated method tells apart.</summary>
  private sealed record LateBinding(ITypeSymbol? Cast, IReadOnlyList<(ITypeSymbol Type, ISymbol Member)> Arms, bool Wait, string Reason) {
    /// <summary>Whether the object can also come from code the project does not contain.</summary>
    internal bool IsGuess { get; init; }
  }

  /// <summary>A member called on an <c>Object</c> that a project referencing this one may hand over.</summary>
  /// <param name="Path">The converted file.</param>
  /// <param name="Line">Its line, from 1.</param>
  /// <param name="Item">The call, as the report names it.</param>
  /// <param name="Name">The member.</param>
  /// <param name="Use">What the code does with it.</param>
  /// <param name="Count">The number of arguments.</param>
  /// <param name="Types">The types the converted code finds it on.</param>
  internal sealed record OpenCall(string Path, int Line, string Item, string Name, LateUse Use, int Count, IReadOnlyList<string> Types);

  /// <summary>
  /// The types a project turns into an <c>Object</c> that have the member a library it references calls on one, and that
  /// the library does not know.
  /// </summary>
  internal static List<(OpenCall Call, IReadOnlyList<string> Types)> Unknown(IReadOnlyList<OpenCall> calls, IEnumerable<string> sources, IEnumerable<string> referenced, CancellationToken token) {
    var metadata = WinFormsConverter.DesktopReferences().Append(ImportDiagnostics.Compat).ToList();
    metadata.Add(CSharpCompilation.Create(ReferencedProjects, referenced.Select(s => CSharpSyntaxTree.ParseText(s, Parse, cancellationToken: token)), metadata, new(OutputKind.DynamicallyLinkedLibrary, allowUnsafe: true)).ToMetadataReference());
    var compilation = CSharpCompilation.Create("Referencing", sources.Select(s => CSharpSyntaxTree.ParseText(s, Parse, cancellationToken: token)), metadata, new(OutputKind.DynamicallyLinkedLibrary, allowUnsafe: true));
    var flow = new LateFlow(compilation, library: false, token);
    var binder = new LateBinder(compilation, flow, token);
    var own = flow.Boxed.Where(t => SymbolEqualityComparer.Default.Equals(t.ContainingAssembly, compilation.Assembly) && !t.IsAnonymousType).ToList();
    var result = new List<(OpenCall, IReadOnlyList<string>)>();
    foreach (var call in calls) {
      ISymbol? hidden = null;
      var types = own.Where(t => binder.Member(t, call.Name, call.Use, call.Count, ref hidden) is not null && !Bases(t).Any(b => call.Types.Contains(b.ToDisplayString())))
        .Select(LateBinder.Named).Distinct().Order(StringComparer.Ordinal).ToList();
      if (types.Count > 0)
        result.Add((call, types));
    }
    return result;

    static IEnumerable<ITypeSymbol> Bases(ITypeSymbol type) {
      for (var t = type; t is not null; t = t.BaseType)
        yield return t;
      foreach (var implemented in type.AllInterfaces)
        yield return implemented;
    }
  }

  /// <summary>
  /// Binds the members Visual Basic looks up at run time (<c>sender.Left</c>) without reflection: a variable whose values
  /// all have one type is declared with it, a value of one type is cast, and for several types the file gets a method that
  /// tells them apart. What the project does not decide stays as it is and is reported with the reason.
  /// </summary>
  /// <returns>Whether anything changed.</returns>
  private static bool BindLateMembers(Dictionary<string, string> files, CSharpCompilation compilation, Dictionary<SyntaxTree, List<Diagnostic>> diagnostics, bool library,
      Dictionary<string, string> reasons, List<LateEntry> entries, CancellationToken token) {
    var uses = diagnostics.SelectMany(t => t.Value.Select(e => LateAccess(t.Key, e, compilation, token)).OfType<ExpressionSyntax>()).Distinct().ToList();
    var indexed = compilation.SyntaxTrees.Where(t => t.GetCompilationUnitRoot(token).Usings.Any(u => u.Name?.ToString() == LateBoundNamespace))
      .SelectMany(t => t.GetRoot(token).DescendantNodes().OfType<InvocationExpressionSyntax>().Where(IsLateIndex)).ToList();
    reasons.Clear();
    if (uses.Count == 0 && indexed.Count == 0)
      return false;
    var flow = new LateFlow(compilation, library, token);
    var binder = new LateBinder(compilation, flow, token);
    var changed = false;
    foreach (var patient in new[] { true, false }) {
      foreach (var group in uses.Concat(indexed).GroupBy(u => u.SyntaxTree)) {
        var fixer = new Fixer(compilation.GetSemanticModel(group.Key), group.Key, [], token);
        var notes = fixer.BindLate(binder, group.OrderBy(u => u.SpanStart), patient, reasons);
        if (fixer.Apply() is not { } text)
          continue;
        files[group.Key.FilePath] = text;
        // The lines move with every later round; the entry finds its line again through the text it was made for.
        var (_, moved) = LineMatch.Map(Lines(group.Key.GetText(token).ToString()), Lines(text));
        foreach (var (line, item, detail) in notes)
          entries.Add(new(group.Key.FilePath, text, line < moved.Length ? moved[line] : line, item, detail, fixer.OpenCalls.GetValueOrDefault((line, item))));
        changed = true;
      }
      if (changed)
        return true;
    }
    return false;
  }

  private static bool IsLateIndex(InvocationExpressionSyntax call)
    => call is { Expression: MemberAccessExpressionSyntax { Expression: IdentifierNameSyntax { Identifier.ValueText: "LateBound" }, Name.Identifier.ValueText: "Index" or "SetIndex" }, ArgumentList.Arguments.Count: > 1 };

  private static string[] Lines(string text) => text.Split('\n');

  /// <summary>The member access on an <c>Object</c> an error is about: <c>o.M</c>, or <c>.M</c> of <c>o?.M</c>.</summary>
  private static ExpressionSyntax? LateAccess(SyntaxTree tree, Diagnostic error, CSharpCompilation compilation, CancellationToken token) {
    // An extension method of that name (Enumerable.Sum) turns the missing member into another error.
    if (error.Id is not ("CS1061" or "CS1929" or "CS0411" or "CS1501" or "CS1503" or "CS7036"))
      return null;
    var node = tree.GetRoot(token).FindNode(error.Location.SourceSpan, getInnermostNodeForTie: true).FirstAncestorOrSelf<ExpressionSyntax>(n => n is MemberAccessExpressionSyntax or MemberBindingExpressionSyntax or InvocationExpressionSyntax);
    // CS1929 is about the receiver, which can be a call or a member itself: o.Name.Contains("x").
    if (error.Id == "CS1929" && node?.Span == error.Location.SourceSpan && node.Parent is MemberAccessExpressionSyntax member && member.Expression == node)
      node = member;
    else if (node is InvocationExpressionSyntax call)
      node = call.Expression;
    return LateReceiver(node) is { } receiver && LateMember(node!) is not (nameof(ToString) or nameof(Equals) or nameof(GetHashCode) or nameof(GetType) or nameof(ReferenceEquals)) && compilation.GetSemanticModel(tree).GetTypeInfo(receiver, token).Type?.SpecialType == SpecialType.System_Object ? node : null;
  }

  private static ExpressionSyntax? LateReceiver(ExpressionSyntax? access) => access switch {
    MemberAccessExpressionSyntax member => member.Expression,
    MemberBindingExpressionSyntax binding => binding.Ancestors().OfType<ConditionalAccessExpressionSyntax>().FirstOrDefault(c => c.WhenNotNull.Span.Contains(binding.Span))?.Expression,
    _ => null,
  };

  private static string LateMember(ExpressionSyntax access) => (access as MemberAccessExpressionSyntax)?.Name.Identifier.ValueText ?? ((MemberBindingExpressionSyntax)access).Name.Identifier.ValueText;

  /// <summary>Decides which types a late-bound member can belong to.</summary>
  private sealed class LateBinder(CSharpCompilation compilation, LateFlow flow, CancellationToken token) {
    internal LateFlow Flow => flow;

    /// <summary>Whether a handler around the code asks for the exception Visual Basic throws.</summary>
    private static bool IsCaughtByType(SyntaxNode code) => code.Ancestors().OfType<TryStatementSyntax>().Any(t => t.Block.Span.Contains(code.Span) && t.Catches.Any(c => c.Declaration?.Type.ToString().EndsWith("MissingMemberException", StringComparison.Ordinal) == true));

    /// <summary>The arguments of a use, the value it stores last.</summary>
    internal static (LateUse Use, ArgumentListSyntax? Arguments) UseOf(ExpressionSyntax access) => access.Parent switch {
      InvocationExpressionSyntax call when call.Expression == access => (call.Parent is AssignmentExpressionSyntax assignment && assignment.Left == call ? LateUse.Other : LateUse.Call, call.ArgumentList),
      AssignmentExpressionSyntax assignment when assignment.Left == access => (LateUse.Write, null),
      _ => (LateUse.Read, null),
    };

    internal LateBinding Bind(ExpressionSyntax access, bool patient) {
      var receiver = LateReceiver(access)!;
      var name = LateMember(access);
      var origin = flow.Of(receiver);
      if (origin.Com is { } com)
        return Undecided("The object is a COM object" + (com.Length > 0 ? " (" + com + ")" : "") + ", whose members only IDispatch can find; NativeAOT has no counterpart. " + VbRuntime.ComReplacement(com));
      if (origin.Pending && patient)
        return new(null, [], true, "");
      var (use, arguments) = UseOf(access);
      var count = arguments?.Arguments.Count ?? 0;

      var hidden = default(ISymbol);
      var arms = new List<(ITypeSymbol Type, ISymbol Member)>();
      foreach (var type in origin.Types)
        if (this.Member(type, name, use, count, ref hidden) is { } own)
          arms.Add((type, own));
        else if (!origin.IsExact(type))
          // The value can be of a derived type that has the member.
          arms.AddRange(this.Known(name, use, count, ref hidden).Where(k => Fixer.Derives(k.Type, type)));
      var guessed = origin.Open || origin.Pending || origin.Types.Count == 0;
      if (guessed) {
        var known = this.Known(name, use, count, ref hidden).ToList();
        // Which types become an Object is known for this project's code; a referenced one hands out any of its own.
        var boxed = known.Where(k => flow.Boxed.Contains(k.Type) || k.Type.ContainingAssembly?.Name == ReferencedProjects).ToList();
        arms.AddRange(boxed.Count > 0 || arms.Count > 0 ? boxed : known);
      }
      // x.Items(point) cannot read a list by a point: Visual Basic throws there, so it is no type the code is meant for.
      if (count > 0 && arms.Any(a => Indexes(a.Member)))
        arms.RemoveAll(a => a.Member is not IMethodSymbol && !Indexes(a.Member));
      // A function is no text: Visual Basic finds no method that takes it.
      if (arguments is not null)
        for (var i = 0; i < count; ++i)
          if (arguments.Arguments[i].Expression is AnonymousFunctionExpressionSyntax)
            arms.RemoveAll(a => a.Member is IMethodSymbol && !Members(a.Type).OfType<IMethodSymbol>().Any(m => m.Name == a.Member.Name && Takes(m, count)
              && (m.Parameters.ElementAtOrDefault(i) ?? m.Parameters[^1]).Type is { } taken && (taken.TypeKind == TypeKind.Delegate || taken.SpecialType is SpecialType.System_Object or SpecialType.System_Delegate || taken.Name == "Expression")));
      if (arms.Count == 0)
        return Undecided(origin.Missing is { } missing ? $"The object comes from '{missing}', which the project does not contain. Add the reference and cast the object to its type."
          : hidden is not null ? $"{hidden.ContainingType.Name}.{hidden.Name} is not public; Visual Basic finds only public members at run time, so the original throws a MissingMemberException here."
          : origin.Types.Count > 0 && !origin.Open ? $"'{name}' is no member of {Listed(origin.Types)}, which is what the object holds here; the original throws a MissingMemberException."
          : arguments?.Arguments.Any(a => a.Expression is AnonymousFunctionExpressionSyntax) == true ? $"No type the project declares or uses has a method '{name}' that takes a function. Visual Basic finds no extension methods at run time, so the original throws a MissingMemberException here; cast the object to its type."
          : $"No type the project declares or uses has a public member '{name}' that fits. Cast the object to the type that declares it.");

      arms = this.Merged(arms, name, use, count, origin.IsExact);
      // A cast stands in the class of the use, the type tests in a class of their own.
      var within = arms.Count == 1 ? flow.Model(access).GetEnclosingSymbol(access.SpanStart, token)?.ContainingType ?? (ISymbol)compilation.Assembly : compilation.Assembly;
      if (arms.FirstOrDefault(a => !IsNameable(a.Type) || !compilation.IsSymbolAccessibleWithin(a.Type, within)) is { Type: { } unnamed })
        return Undecided(unnamed.IsAnonymousType ? "The object is of an anonymous type, which no cast can name. Give it a class or a tuple type." : $"The type {unnamed.Name} is not accessible here; make it internal or public and cast the object to it.");
      foreach (var (type, member) in arms)
        if (use is LateUse.Call or LateUse.Other && this.Ambiguity(type, member, arguments!) is { } ambiguity)
          return Undecided(ambiguity);
      if (arms.Count == 1 && !IsCaughtByType(access))
        return new(arms[0].Type, arms, false, guessed ? $"{Named(arms[0].Type)} is the only type of the project that fits; another one throws an InvalidCastException." : "") { IsGuess = guessed };
      return new(null, arms, false, $"The member is one of {Listed(arms.Select(a => a.Type))}; an object of any other type throws a MissingMemberException, as in Visual Basic.") { IsGuess = guessed };

      bool Indexes(ISymbol member) {
        if (member is IMethodSymbol)
          return true;
        var type = (member as IPropertySymbol)?.Type ?? ((IFieldSymbol)member).Type;
        var given = arguments!.Arguments.Select(a => flow.Model(a).GetTypeInfo(a.Expression, token).Type).ToList();
        if (type is IArrayTypeSymbol)
          return given.All(g => Converts(g, compilation.GetSpecialType(SpecialType.System_Int32)));
        var indexers = Members(type).OfType<IPropertySymbol>().Where(p => p.IsIndexer && p.Parameters.Length == given.Count).ToList();
        return indexers.Count == 0 || indexers.Any(p => p.Parameters.Zip(given).All(x => Converts(x.Second, x.First.Type)));
      }

      bool Converts(ITypeSymbol? from, ITypeSymbol to) => from is null or IErrorTypeSymbol || from.SpecialType is SpecialType.System_Object or SpecialType.System_String or SpecialType.System_Boolean || compilation.ClassifyConversion(from, to).Exists;
    }

    /// <summary>The one type an indexed <c>Object</c> holds, when C# can index it with these arguments.</summary>
    internal ITypeSymbol? Indexed(ExpressionSyntax target, List<ExpressionSyntax> indices, bool stores) {
      if (flow.Model(target).GetTypeInfo(target, token).Type is not { } declared || declared is IErrorTypeSymbol)
        return null;
      if (declared.SpecialType != SpecialType.System_Object)
        return Takes(declared) ? declared : null;
      var origin = flow.Of(target);
      if (origin.Open || origin.Pending || origin.Com is not null)
        return null;
      return origin.Types.Where(t => IsIndexed(t)).ToList() is [{ IsValueType: false } type] && IsNameable(type) && Takes(type) ? type : null;

      bool Takes(ITypeSymbol type) {
        if (type is IArrayTypeSymbol array)
          return array.Rank == indices.Count;
        var indexers = Members(type).OfType<IPropertySymbol>().Where(p => p.IsIndexer && p.DeclaredAccessibility == Accessibility.Public && p.Parameters.Length == indices.Count && (!stores || p.SetMethod is not null)).ToList();
        // Which of several indexers it is shows only when no index is an Object.
        return indexers.Count == 1 || indexers.Count > 1 && indices.All(i => flow.Model(i).GetTypeInfo(i, token).Type is { } own && own is not IErrorTypeSymbol && own.SpecialType != SpecialType.System_Object);
      }
    }

    private static LateBinding Undecided(string reason) => new(null, [], false, reason);

    private static string Listed(IEnumerable<ITypeSymbol> types) => string.Join(", ", types.Select(Named).Distinct().Order(StringComparer.Ordinal));

    internal static string Named(ITypeSymbol type) => type.WithNullableAnnotation(NullableAnnotation.None).ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat);

    private static bool IsNameable(ITypeSymbol type) => type switch {
      IArrayTypeSymbol array => IsNameable(array.ElementType),
      INamedTypeSymbol named => !named.IsAnonymousType && named.TypeArguments.All(IsNameable),
      _ => type.TypeKind is not (TypeKind.TypeParameter or TypeKind.Error or TypeKind.Pointer or TypeKind.FunctionPointer),
    };

    private readonly Dictionary<(string Name, LateUse Use, int Count), (List<(ITypeSymbol Type, ISymbol Member)> Found, ISymbol? Hidden)> _known = [];

    /// <summary>The types of the project and of the projects it references, and those of its libraries that its code uses, that have a member.</summary>
    private List<(ITypeSymbol Type, ISymbol Member)> Known(string name, LateUse use, int count, ref ISymbol? hidden) {
      if (!_known.TryGetValue((name.ToUpperInvariant(), use, count), out var known)) {
        known.Found = [];
        foreach (var type in this.Candidates())
          if (this.Member(type, name, use, count, ref known.Hidden) is { } member)
            known.Found.Add((type, member));
        _known[(name.ToUpperInvariant(), use, count)] = known;
      }
      hidden ??= known.Hidden;
      return known.Found;
    }

    private List<ITypeSymbol>? _candidates;

    private List<ITypeSymbol> Candidates() {
      if (_candidates is not null)
        return _candidates;
      _candidates = [];
      var pending = new Stack<INamespaceOrTypeSymbol>([compilation.Assembly.GlobalNamespace, .. compilation.References.Select(compilation.GetAssemblyOrModuleSymbol).OfType<IAssemblySymbol>().Where(a => a.Name == ReferencedProjects).Select(a => a.GlobalNamespace)]);
      while (pending.TryPop(out var container))
        foreach (var member in container.GetMembers()) {
          token.ThrowIfCancellationRequested();
          if (member is INamespaceOrTypeSymbol inner)
            pending.Push(inner);
          if (member is INamedTypeSymbol { TypeKind: TypeKind.Class or TypeKind.Struct, IsStatic: false, IsGenericType: false } type && type.Name != LateClass && (compilation.IsSymbolAccessibleWithin(type, compilation.Assembly) || flow.Boxed.Contains(type)))
            _candidates.Add(type);
        }
      _candidates.AddRange(flow.Boxed.Concat(flow.Used).Where(t => !SymbolEqualityComparer.Default.Equals(t.ContainingAssembly, compilation.Assembly) && !(t is INamedTypeSymbol { IsUnboundGenericType: true } or INamedTypeSymbol { IsDefinition: true, IsGenericType: true })
        && !t.IsStatic && t.TypeKind is TypeKind.Class or TypeKind.Struct or TypeKind.Array));
      return _candidates = [.. _candidates.Distinct<ITypeSymbol>(SymbolEqualityComparer.Default)];
    }

    /// <summary>The public member a type has under a name in any case; <paramref name="hidden"/> takes one that is not public.</summary>
    internal ISymbol? Member(ITypeSymbol type, string name, LateUse use, int count, ref ISymbol? hidden) {
      foreach (var member in Members(type).Where(m => m.Name.Equals(name, StringComparison.OrdinalIgnoreCase)
                 || m.ContainingType.Name.Equals(name, StringComparison.OrdinalIgnoreCase) && m.Name.TrimEnd('_') == m.ContainingType.Name + NamesakeSuffix
                 || count > 0 && m is IMethodSymbol && m.Name.Equals("Get" + name, StringComparison.OrdinalIgnoreCase))) {
        if (!Fits(member, use, count))
          continue;
        if (member.DeclaredAccessibility == Accessibility.Public)
          return member;
        hidden ??= member;
      }
      return null;
    }

    private static IEnumerable<ISymbol> Members(ITypeSymbol type) {
      for (var t = type; t is not null && t.SpecialType != SpecialType.System_Object; t = t.BaseType)
        foreach (var member in t.GetMembers())
          yield return member;
      if (type.TypeKind == TypeKind.Interface)
        foreach (var member in type.AllInterfaces.SelectMany(i => i.GetMembers()))
          yield return member;
    }

    private static bool Fits(ISymbol member, LateUse use, int count) => member switch {
      IFieldSymbol { IsImplicitlyDeclared: false } field => use == LateUse.Write ? !field.IsReadOnly && !field.IsConst : count == 0 || IsIndexed(field.Type),
      IPropertySymbol { IsIndexer: false } property => use == LateUse.Write ? property.SetMethod is { IsInitOnly: false } set && set.DeclaredAccessibility == property.DeclaredAccessibility
        : property.GetMethod is { } get && get.DeclaredAccessibility == property.DeclaredAccessibility && (count == 0 || IsIndexed(property.Type)),
      IMethodSymbol { MethodKind: MethodKind.Ordinary, IsGenericMethod: false } method => use != LateUse.Write && Takes(method, count),
      _ => false,
    };

    /// <summary>Whether <c>x(i)</c> can read an element of a value: an array, a type with an indexer, or an <c>Object</c>.</summary>
    private static bool IsIndexed(ITypeSymbol type) {
      if (type.TypeKind == TypeKind.Array || type.SpecialType is SpecialType.System_Object or SpecialType.System_String)
        return true;
      return Members(type).Any(m => m is IPropertySymbol { IsIndexer: true });
    }

    private static bool Takes(IMethodSymbol method, int count) => count >= method.Parameters.Count(p => !p.IsOptional && !p.IsParams) && (count <= method.Parameters.Length || method.Parameters is [.., { IsParams: true }]);

    /// <summary>
    /// One arm for the types that share a member, under the type that declares it, and a derived type that declares its
    /// own before the type it derives from.
    /// </summary>
    private List<(ITypeSymbol Type, ISymbol Member)> Merged(List<(ITypeSymbol Type, ISymbol Member)> arms, string name, LateUse use, int count, Func<ITypeSymbol, bool> isExact) {
      var groups = arms.GroupBy(a => Root(a.Member), SymbolEqualityComparer.Default)
        .Select(g => g.Select(a => a.Type).Distinct<ITypeSymbol>(SymbolEqualityComparer.Default).ToList() is [{ } single] ? (Type: single, Member: (ISymbol)g.Key!) : (Type: Shared(g.Key!, g.Select(a => a.Type)), Member: (ISymbol)g.Key!)).ToList();
      // A derived type with a member of its own hides the base's from late binding, too.
      foreach (var (type, member) in groups.Where(g => !isExact(g.Type)).ToList()) {
        ISymbol? hidden = null;
        foreach (var known in this.Known(name, use, count, ref hidden))
          if (Root(known.Member) is var root && Fixer.Derives(known.Type, type) && !groups.Any(g => SymbolEqualityComparer.Default.Equals(g.Member, root)))
            groups.Add(((ITypeSymbol)root.ContainingType, root));
      }
      var ordered = new List<(ITypeSymbol Type, ISymbol Member)>();
      foreach (var arm in groups.OrderByDescending(g => Depth(g.Type)).ThenBy(g => g.Type.ToDisplayString(), StringComparer.Ordinal))
        if (!ordered.Any(o => SymbolEqualityComparer.Default.Equals(o.Type, arm.Type)))
          ordered.Add(arm);
      return ordered;
    }

    private static int Depth(ITypeSymbol type) {
      var depth = type.TypeKind == TypeKind.Interface ? -1 : 0;
      for (var t = type.BaseType; t is not null; t = t.BaseType)
        ++depth;
      return depth;
    }

    /// <summary>The type several types take a member from; the declaring one, unless code cannot name it.</summary>
    private static ITypeSymbol Shared(ISymbol member, IEnumerable<ITypeSymbol> types) {
      if (member.ContainingType is { DeclaredAccessibility: Accessibility.Public or Accessibility.Internal } declaring)
        return declaring;
      return types.First();
    }

    /// <summary>The first declaration of an overridden member.</summary>
    private static ISymbol Root(ISymbol member) {
      while (true) {
        ISymbol? overridden = member switch { IPropertySymbol property => property.OverriddenProperty, IMethodSymbol method => method.OverriddenMethod, _ => null };
        if (overridden is null || overridden.ContainingType.SpecialType == SpecialType.System_Object)
          return member;
        member = overridden;
      }
    }

    /// <summary>
    /// Why a call cannot be bound now: Visual Basic picks an overload by the types the arguments have at run time, C# by
    /// the types they are declared with. The two agree unless an overload takes a type derived from the declared one.
    /// </summary>
    private string? Ambiguity(ITypeSymbol type, ISymbol member, ArgumentListSyntax arguments) {
      if (member is not IMethodSymbol)
        return null;
      var overloads = Members(type).OfType<IMethodSymbol>().Where(m => m.Name == member.Name && m.DeclaredAccessibility == Accessibility.Public && Takes(m, arguments.Arguments.Count)).ToList();
      if (overloads.Count < 2)
        return null;
      for (var i = 0; i < arguments.Arguments.Count; ++i) {
        var argument = arguments.Arguments[i];
        if (flow.Model(argument).GetTypeInfo(argument.Expression, token).Type is not { } declared || declared is IErrorTypeSymbol)
          continue;
        var taken = overloads.Select(m => m.Parameters.ElementAtOrDefault(i)?.Type).OfType<ITypeSymbol>().Distinct<ITypeSymbol>(SymbolEqualityComparer.Default).ToList();
        if (taken.Count > 1 && taken.Any(t => !SymbolEqualityComparer.Default.Equals(t, declared) && (declared.SpecialType == SpecialType.System_Object || Fixer.Derives(t, declared))))
          return $"{type.Name}.{member.Name} has several overloads, and Visual Basic picks one by the type '{argument}' has at run time. Cast the argument and the object.";
      }
      return null;
    }
  }

  private sealed partial class Fixer {
    private readonly Dictionary<string, string> _lateMethods = new(StringComparer.Ordinal);
    private readonly List<string> _lateSources = [];

    /// <summary>The calls bound to the types this project knows, by the line and item of their entry.</summary>
    internal Dictionary<(int Line, string Item), OpenCall> OpenCalls { get; } = [];
    private readonly HashSet<ISymbol> _declared = new(SymbolEqualityComparer.Default);

    /// <summary>Binds the uses that can be decided; the line, item and text of each entry come back for the report.</summary>
    internal List<(int Line, string Item, string Detail)> BindLate(LateBinder binder, IEnumerable<ExpressionSyntax> uses, bool patient, Dictionary<string, string> reasons) {
      var notes = new List<(int, string, string)>();
      foreach (var access in uses) {
        if (access is InvocationExpressionSyntax index) {
          this.BindIndex(binder, index, notes);
          continue;
        }
        var binding = binder.Bind(access, patient);
        if (binding.Wait)
          continue;
        var line = access.GetLocation().GetLineSpan().StartLinePosition.Line;
        var receiver = LateReceiver(access)!;
        var item = "Late binding: " + receiver + "." + LateMember(access);
        var key = tree.FilePath + "|" + access;
        if (binding.Arms.Count == 0) {
          reasons[key] = binding.Reason;
          continue;
        }
        if (binding.IsGuess)
          this.OpenCalls.TryAdd((line, item), new(tree.FilePath, 0, item, LateMember(access), LateBinder.UseOf(access).Use, LateBinder.UseOf(access).Arguments?.Arguments.Count ?? 0, [.. binding.Arms.Select(a => a.Type.ToDisplayString())]));
        // A method without parentheses is called; left alone, C# would make a delegate of it.
        if (binding.Cast is not null && binding.Arms[0].Member is IMethodSymbol && LateBinder.UseOf(access).Use == LateUse.Read)
          this.Replace(new TextSpan(access.Span.End, 0), "()");
        if (this.Declare(binder.Flow, receiver, binding, notes)) {
          this.MarkLate(access);
          continue;
        }
        if (binding.Cast is { } type) {
          var place = LateFlow.Unwrapped(receiver);
          var name = type.ToMinimalDisplayString(model, receiver.SpanStart);
          // Visual Basic changes a structure in its box; a cast would change a copy.
          var text = type.IsValueType && binding.Arms[0].Member is var member && (LateBinder.UseOf(access).Use == LateUse.Write || member is IMethodSymbol { IsReadOnly: false, DeclaringSyntaxReferences.Length: > 0 })
            ? "global::System.Runtime.CompilerServices.Unsafe.Unbox<" + name + ">(" + place + ")" : "((" + name + ")" + Operand(place) + ")";
          if (this.Replace(receiver, text)) {
            this.KeepUntyped(binder.Flow, access);
            this.MarkLate(access);
          }
          if (_changes.Any(c => c.Span == receiver.Span))
            notes.Add((line, item, $"Visual Basic binds the member at run time; the object is cast to {LateBinder.Named(type)}. {binding.Reason}".TrimEnd()));
          continue;
        }
        if (this.TellApart(access, receiver, binding) is { } reason)
          reasons[key] = reason;
        else
          notes.Add((line, item, "Visual Basic binds the member at run time; the method " + LateClass + "." + LateMember(access) + " at the end of the file tells the types apart. " + binding.Reason));
      }
      if (_lateSources.Count > 0)
        this.WriteLateClass();
      return notes;
    }

    /// <summary>Marks a member that was bound late: what is computed with it widens (<see cref="VbArithmetic"/>).</summary>
    private void MarkLate(ExpressionSyntax access) {
      if (access is MemberAccessExpressionSyntax { Name.SpanStart: var start })
        this.Replace(new TextSpan(start, 0), VbArithmetic.LateMark);
    }

    /// <summary>
    /// <c>o(i)</c> on an <c>Object</c> that holds one type: its own indexer, which the compatibility package cannot know
    /// for a type of the project.
    /// </summary>
    private void BindIndex(LateBinder binder, InvocationExpressionSyntax call, List<(int, string, string)> notes) {
      var arguments = call.ArgumentList.Arguments;
      var target = arguments[0].Expression;
      var stores = arguments.Count == 3 && ((MemberAccessExpressionSyntax)call.Expression).Name.Identifier.ValueText == "SetIndex" && arguments[1].Expression is CollectionExpressionSyntax && call.Parent is ExpressionStatementSyntax;
      if (!stores && ((MemberAccessExpressionSyntax)call.Expression).Name.Identifier.ValueText == "SetIndex")
        return;
      var indices = stores ? ((CollectionExpressionSyntax)arguments[1].Expression).Elements.OfType<ExpressionElementSyntax>().Select(e => e.Expression).ToList() : arguments.Skip(1).Select(a => a.Expression).ToList();
      if (binder.Indexed(target, indices, stores) is not { } type)
        return;
      var typed = SymbolEqualityComparer.Default.Equals(model.GetTypeInfo(target, token).Type, type);
      if (!typed && this.Declare(binder.Flow, target, new(type, [], false, ""), notes))
        return;
      var place = (typed ? Operand(target) : "((" + type.ToMinimalDisplayString(model, call.SpanStart) + ")" + Operand(LateFlow.Unwrapped(target)) + ")") + "[" + string.Join(", ", indices) + "]";
      if (this.Replace(call, stores ? place + " = " + arguments[2] : place)) {
        this.KeepUntyped(binder.Flow, call);
        if (!typed)
          notes.Add((call.GetLocation().GetLineSpan().StartLinePosition.Line, "Late binding: " + target + "(" + string.Join(", ", indices) + ")", $"Visual Basic finds the default property at run time; the object is cast to {LateBinder.Named(type)}."));
      }
    }

    /// <summary>
    /// A variable that starts with what a late-bound member returns is an <c>Object</c> in Visual Basic; <c>var</c> would
    /// give it the member's type, which other values stored in it need not have.
    /// </summary>
    private void KeepUntyped(LateFlow flow, ExpressionSyntax access) {
      SyntaxNode value = access;
      while (value.Parent is InvocationExpressionSyntax or MemberAccessExpressionSyntax or ElementAccessExpressionSyntax or ParenthesizedExpressionSyntax)
        value = value.Parent;
      if (value.Parent is EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax { Parent: VariableDeclarationSyntax { Type: { IsVar: true } type } } declarator }
          && model.GetDeclaredSymbol(declarator, token) is { } variable && !flow.IsStoredOnce(variable))
        this.Replace(type, "object");
    }

    /// <summary>Declares a variable with the one type it holds, instead of casting it wherever it is used.</summary>
    private bool Declare(LateFlow flow, ExpressionSyntax receiver, LateBinding binding, List<(int, string, string)> notes) {
      if (binding.Cast is null || model.GetSymbolInfo(receiver, token).Symbol is not { DeclaringSyntaxReferences: [var reference] } variable || reference.SyntaxTree != tree)
        return false;
      if (_declared.Contains(variable))
        return true;
      if (flow.Declarable(variable) is not { IsAnonymousType: false } type || !model.Compilation.ClassifyConversion(type, binding.Cast).IsImplicit
          || reference.GetSyntax(token) is not VariableDeclaratorSyntax { Parent: VariableDeclarationSyntax { Variables.Count: 1 } declaration } declarator)
        return false;
      // A test for a type the declared one can never be does not compile.
      foreach (var use in _root.DescendantNodes().OfType<IdentifierNameSyntax>().Where(i => i.Identifier.ValueText == variable.Name && SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(i, token).Symbol, variable))) {
        var tested = use.Parent switch {
          CastExpressionSyntax cast => (SyntaxNode)cast.Type,
          BinaryExpressionSyntax { RawKind: (int)SyntaxKind.IsExpression or (int)SyntaxKind.AsExpression } test => test.Right,
          IsPatternExpressionSyntax { Pattern: not (ConstantPatternSyntax or UnaryPatternSyntax { Pattern: ConstantPatternSyntax }) } => use,
          _ => null,
        };
        if (tested == use || tested is not null && model.GetTypeInfo(tested, token).Type is { } other && !model.Compilation.ClassifyConversion(type, other).Exists)
          return false;
      }
      if (!this.Replace(declaration.Type, type.WithNullableAnnotation(NullableAnnotation.None).ToMinimalDisplayString(model, declaration.SpanStart)))
        return false;
      _declared.Add(variable);
      notes.Add((declarator.GetLocation().GetLineSpan().StartLinePosition.Line, "Late binding: " + variable.Name, $"Every value the project stores in '{variable.Name}' is of the type {LateBinder.Named(type)}; it is declared with this type instead of Object."));
      return true;
    }

    // ---- Several types ----------------------------------------------------------------------------------

    /// <summary>Calls a method of the file that tells the types apart.</summary>
    /// <returns>Why it cannot; null when it did.</returns>
    private string? TellApart(ExpressionSyntax access, ExpressionSyntax receiver, LateBinding binding) {
      if (access is not MemberAccessExpressionSyntax)
        return "Several types have the member, and '?.' keeps the call from being told apart. " + binding.Reason;
      var (use, arguments) = LateBinder.UseOf(access);
      if (use == LateUse.Other)
        return "Several types have the member, and an element of it is assigned. " + binding.Reason;
      if (arguments?.Arguments.Any(a => a.NameColon is not null || a.RefKindKeyword.RawKind != 0) == true
          || binding.Arms.Any(a => a.Member is IMethodSymbol { Parameters: var parameters } && parameters.Any(p => p.RefKind != RefKind.None)))
        return "Several types have the member, and an argument is named or passed ByRef. " + binding.Reason;
      var whole = access.Parent is InvocationExpressionSyntax ? (ExpressionSyntax)access.Parent : access;
      if (whole.Parent is ArgumentSyntax argument && (argument.RefKindKeyword.RawKind != 0 || this.CandidateParametersOf(argument).Any(p => p.RefKind != RefKind.None)))
        return "Several types have the member, and it is passed ByRef, which writes it back. " + binding.Reason;
      var name = LateMember(access);
      var target = LateFlow.Unwrapped(receiver).ToString();
      if (use == LateUse.Write) {
        var assignment = (AssignmentExpressionSyntax)access.Parent!;
        if (assignment.Parent is not ExpressionStatementSyntax)
          return "Several types have the member, and its assignment is part of an expression. " + binding.Reason;
        var op = assignment.OperatorToken.Text[..^1];
        var type = op.Length == 0 ? this.ParameterType(assignment.Right) : "object";
        var write = this.LateMethod("Set" + name, name, [type], binding, use);
        if (op.Length == 0)
          return this.Replace(assignment, LateClass + "." + write + "(" + target + ", " + assignment.Right + ")") ? null : "";
        if (LateName(op) is null || LateFlow.Unwrapped(receiver) is not (IdentifierNameSyntax or MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax }))
          return "Several types have the member, and the assignment evaluates the object twice. " + binding.Reason;
        var read = LateClass + "." + this.LateMethod(name, name, [], binding, LateUse.Read) + "(" + target + ")";
        // The converter writes += beside a text only for &=.
        var result = op == "+" && IsString(model.GetTypeInfo(assignment.Right, token).Type) ? "LateBound.Text(" + read + ") + " + Operand(assignment.Right) : this.Late(op, read, assignment.Right);
        return this.Replace(assignment, LateClass + "." + write + "(" + target + ", " + result + ")") ? null : "";
      }
      var types = arguments?.Arguments.Select(a => this.ParameterType(a.Expression)).ToList() ?? [];
      var method = this.LateMethod(name, name, types, binding, use);
      return this.Replace(whole, LateClass + "." + method + "(" + string.Join(", ", (arguments?.Arguments.Select(a => a.ToString()) ?? []).Prepend(target)) + ")") ? null : "";
    }

    private IEnumerable<IParameterSymbol> CandidateParametersOf(ArgumentSyntax argument)
      => argument.Parent is ArgumentListSyntax { Parent: { } call } list ? Candidates(model.GetSymbolInfo(call, token)).Select(m => m.Parameters.ElementAtOrDefault(list.Arguments.IndexOf(argument))).OfType<IParameterSymbol>() : [];

    /// <summary>The type a method at the end of the file can declare for an argument.</summary>
    private string ParameterType(ExpressionSyntax value) {
      if (model.GetTypeInfo(value, token).Type is not { } type || type is IErrorTypeSymbol or ITypeParameterSymbol || type.SpecialType is SpecialType.System_Object or SpecialType.System_Void || !model.IsAccessible(_root.FullSpan.End, type) || type is INamedTypeSymbol { IsAnonymousType: true })
        return "object";
      return type.WithNullableAnnotation(NullableAnnotation.None).ToMinimalDisplayString(model, _root.FullSpan.End);
    }

    /// <summary>The method that tells the types apart, written once for the same types.</summary>
    private string LateMethod(string wanted, string member, IReadOnlyList<string> types, LateBinding binding, LateUse use) {
      var parameters = string.Concat(types.Select((t, i) => ", " + t + " " + (use == LateUse.Write ? "value" : "argument" + (types.Count == 1 ? "" : i + 1))));
      var arguments = string.Join(", ", types.Select((_, i) => use == LateUse.Write ? "value" : "argument" + (types.Count == 1 ? "" : i + 1)));
      var body = new StringBuilder();
      var locals = new HashSet<string>(StringComparer.Ordinal) { "target", "value", "argument" };
      foreach (var (type, symbol) in binding.Arms) {
        var spelled = type.WithNullableAnnotation(NullableAnnotation.None).ToMinimalDisplayString(model, _root.FullSpan.End);
        var local = LocalName(type);
        for (var i = 2; !locals.Add(local); ++i)
          local = LocalName(type) + i;
        var place = type.IsValueType && use == LateUse.Write ? "global::System.Runtime.CompilerServices.Unsafe.Unbox<" + spelled + ">(target)" : symbol.IsStatic ? spelled : local;
        var test = place == local ? "    if (target is " + spelled + " " + local + ")" : "    if (target is " + spelled + ")";
        if (use == LateUse.Write) {
          body.Append(test).Append(" {\r\n      ").Append(place).Append('.').Append(symbol.Name).Append(" = value;\r\n      return;\r\n    }\r\n");
          continue;
        }
        var call = place + "." + symbol.Name + (symbol is IMethodSymbol ? "(" + arguments + ")" : types.Count > 0 ? "[" + arguments + "]" : "");
        if (symbol is IMethodSymbol { ReturnsVoid: true })
          body.Append(test).Append(" {\r\n      ").Append(call).Append(";\r\n      return null;\r\n    }\r\n");
        else
          body.Append(test).Append("\r\n      return ").Append(call).Append(";\r\n");
      }
      var signature = "(object target" + parameters + ") {\r\n" + body + "    throw LateBound.Missing(target, \"" + member + "\");\r\n  }\r\n";
      if (_lateMethods.TryGetValue(wanted + signature, out var existing))
        return existing;
      _usings.Add(LateBoundNamespace);
      // An earlier round may have written the same method.
      if (_root.Members.OfType<ClassDeclarationSyntax>().Where(c => c.Identifier.ValueText == LateClass).SelectMany(c => c.Members).OfType<MethodDeclarationSyntax>()
            .FirstOrDefault(m => (m.ParameterList + " " + m.Body).TrimEnd() == signature.TrimEnd()) is { } written)
        return _lateMethods[wanted + signature] = written.Identifier.Text;
      var taken = _root.Members.OfType<ClassDeclarationSyntax>().Where(c => c.Identifier.ValueText == LateClass).SelectMany(c => c.Members).OfType<MethodDeclarationSyntax>().Select(m => m.Identifier.ValueText).Concat(_lateMethods.Values).ToHashSet(StringComparer.Ordinal);
      var name = wanted;
      for (var i = 2; taken.Contains(name) || name == LateClass; ++i)
        name = wanted + i;
      _lateMethods[wanted + signature] = name;
      _lateSources.Add("  internal static " + (use == LateUse.Write ? "void " : "object ") + CSharpWriter.Name(name) + signature);
      return CSharpWriter.Name(name);
    }

    private static string LocalName(ITypeSymbol type) {
      var name = type is IArrayTypeSymbol ? "array" : char.ToLowerInvariant(type.Name[0]) + type.Name[1..];
      return SyntaxFacts.GetKeywordKind(name) != SyntaxKind.None || SyntaxFacts.GetContextualKeywordKind(name) != SyntaxKind.None ? "typed" : name;
    }

    private void WriteLateClass() {
      var source = string.Join("\r\n", _lateSources);
      if (_root.Members.OfType<ClassDeclarationSyntax>().FirstOrDefault(c => c.Identifier.ValueText == LateClass) is { } existing)
        _changes.Add(new(new(existing.CloseBraceToken.SpanStart, 0), "\r\n" + source));
      else
        _changes.Add(new(new(_root.FullSpan.End, 0), (_root.ToFullString().EndsWith('\n') ? "" : "\r\n") + "\r\n/// <summary>Members Visual Basic finds at run time, for the types an Object of this file can hold.</summary>\r\nfile static class " + LateClass + " {\r\n" + source + "}\r\n"));
    }
  }
}
