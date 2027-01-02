using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Hawkynt.NativeForms.Design;

// The translate and compat tiers (#512). A Translate member's rule (WinFormsTranslation) is filled in for
// an assignment, a read, an event subscription or a call, in InitializeComponent and in code-behind alike; a
// Compat member keeps its shape and brings in the compatibility package's namespace.
internal sealed partial class WinFormsRewriter {
  private const string Receiver = "__target";
  private const string Value = "__value";

  /// <summary>Whether the file uses a member of the compatibility package, so the project needs its reference.</summary>
  internal bool UsesCompat { get; private set; }

  /// <summary>Whether the conversion of the removed controls (<see cref="WinFormsLegacy"/>) kept a member the compatibility package serves in the file.</summary>
  internal bool LegacyCompat { get; init; }

  private enum Use { Read, Assign, Subscribe, Unsubscribe, Call }

  /// <summary>
  /// The mapping of a member used in a translate or compat tier, or <see langword="null"/>. The owner is the
  /// receiver's type (its nearest WinForms base for a user's own form), or, without a semantic model, the
  /// designer field's type; <see langword="null"/> receiver means <c>this</c>.
  /// </summary>
  private (WinFormsMemberMap Map, ISymbol? Symbol)? TierMember(ExpressionSyntax? receiver, SyntaxNode member, string name, Use use) {
    var symbol = model.GetSymbolInfo(member).Symbol;
    symbol ??= model.GetSymbolInfo(member).CandidateSymbols.FirstOrDefault();
    if (symbol is not null and not (IPropertySymbol or IEventSymbol or IMethodSymbol) || symbol is { IsStatic: true })
      return null;

    var owner = this.TierOwner(receiver, member, symbol);
    if (owner is null)
      return null;

    WinFormsMemberMap? map = symbol switch {
      IEventSymbol => Mapping.FindEvent(owner, name),
      IMethodSymbol => Mapping.FindMethod(owner, name),
      IPropertySymbol => Mapping.FindProperty(owner, name),
      _ => use switch {
        Use.Subscribe or Use.Unsubscribe => Mapping.FindEvent(owner, name),
        Use.Call => Mapping.FindMethod(owner, name),
        _ => Mapping.FindProperty(owner, name),
      },
    };
    return map is { Tier: WinFormsTier.Translate or WinFormsTier.Compat } ? (map, symbol) : null;
  }

  private string? TierOwner(ExpressionSyntax? receiver, SyntaxNode member, ISymbol? symbol) {
    var type = receiver is null
      ? model.GetEnclosingSymbol(member.SpanStart)?.ContainingType
      : model.GetTypeInfo(receiver).Type as INamedTypeSymbol;
    if (this.MappedOwner(type) is { } mapped)
      return mapped;

    if (symbol is not null)
      return symbol.ContainingType is { } declaring && declaring.ContainingNamespace?.ToDisplayString() == Forms ? declaring.ToDisplayString() : null;

    // No reference pack: the designer's own fields, and the form or user control itself.
    if (receiver is null or ThisExpressionSyntax)
      return designer ? (userControl ? "UserControl" : "Form") : null;
    return this.ThirdPartyOwner(receiver) ?? this.Owner(receiver);
  }

  /// <summary>The nearest type of the chain the mapping knows.</summary>
  private string? MappedOwner(INamedTypeSymbol? type) {
    for (var t = type; t is not null; t = t.BaseType) {
      // A third-party type is known by name only: its assembly is not referenced, so it does not resolve.
      if (this.ThirdParty(t) is { } thirdParty)
        return thirdParty;
      if (t.TypeKind == TypeKind.Error)
        break;
      if (t.ContainingNamespace?.ToDisplayString() == Forms && Mapping.FindType(t.ToDisplayString()) is { } found)
        return found.Source;
    }

    return null;
  }

  /// <summary>Reports a switch NativeForms keeps without its effect (<see cref="WinFormsMemberMap.Loss"/>) where it may be on.</summary>
  private void NoteLoss(AssignmentExpressionSyntax node) {
    if (this.Charting && !node.Right.IsKind(SyntaxKind.FalseLiteralExpression) && Member(node.Left) is var (receiver, name, member)
        && this.TierOwner(receiver, member, model.GetSymbolInfo(member).Symbol) is { } owner && Mapping.FindProperty(owner, name)?.Loss is { } loss)
      this.Record(node, $"{Simple(owner)}.{name}", loss, MigrationOutcome.Fallback);
  }

  /// <summary>
  /// Whether the statement assigns a property the mapping drops (#626: <c>DataGridView.ImeMode</c> in a user
  /// control's constructor), or subscribes or unsubscribes an event it drops (#770: <c>MenuStart += …</c>, with or
  /// without a receiver), so it goes and the report keeps it, as InitializeComponent's do. A receiver or value that
  /// may have side effects (a call, a creation) keeps the statement for the compiler check to report; a handler
  /// lambda or a delegate creation runs nothing when subscribed.
  /// </summary>
  private bool IsDroppedAssignment(ExpressionStatementSyntax statement) {
    if (statement.Expression is not AssignmentExpressionSyntax { Left: var left, Right: var value } assignment
        || Member(left) is not var (receiver, name, node)
        || receiver is not null && !IsPure(receiver) && !this.IsChartElement(receiver))
      return false;
    if (this.IsHiddenButtonColour(assignment))
      return true;
    if (this.IsButtonColourReset(assignment))
      return false; // TranslateStatement writes it
    if (_initializing && this.IsFontReset(assignment)) {
      this.Record(statement, "Font", "Left out: a control takes the font of its parent anyway.");
      return true;
    }

    var subscription = assignment.Kind() is SyntaxKind.AddAssignmentExpression or SyntaxKind.SubtractAssignmentExpression;
    if (!subscription && !assignment.IsKind(SyntaxKind.SimpleAssignmentExpression) || !(IsPure(value) || subscription && IsHandler(value)))
      return false;

    var symbol = model.GetSymbolInfo(node).Symbol;
    if ((subscription ? symbol is not IEventSymbol { IsStatic: false } : symbol is not (null or IPropertySymbol { IsStatic: false }))
        || symbol?.ContainingType?.ContainingNamespace?.ToDisplayString() is { } declared && declared != Forms
        || this.TierOwner(receiver, node, symbol) is not { } owner
        || (subscription ? Mapping.FindEvent(owner, name) : Mapping.FindProperty(owner, name)) is not { Kind: WinFormsMemberKind.Drop } map)
      return false;

    if (this.LostButtonSwitch(assignment) is { } lost)
      this.Record(statement, $"{Simple(owner)}.{name}", lost, MigrationOutcome.NeedsAttention);
    else
      this.Record(statement, $"{Simple(owner)}.{name}", "Dropped: " + (map.Note ?? "NativeForms has no such setting."));
    return true;

    static bool IsHandler(ExpressionSyntax expression) => expression switch {
      AnonymousFunctionExpressionSyntax => true,
      ObjectCreationExpressionSyntax { ArgumentList.Arguments: [{ Expression: var target }], Initializer: null } => IsPure(target),
      _ => false,
    };

    // An enum parsed from a text is as good as its name.
    static bool IsPure(ExpressionSyntax expression) => expression.DescendantNodesAndSelf().All(static n => n
      is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Parse" }, ArgumentList.Arguments: [{ Expression: TypeOfExpressionSyntax }, ..] } or ArgumentListSyntax or ArgumentSyntax
      or LiteralExpressionSyntax or IdentifierNameSyntax or MemberAccessExpressionSyntax or QualifiedNameSyntax or AliasQualifiedNameSyntax
      or ThisExpressionSyntax or BaseExpressionSyntax or ParenthesizedExpressionSyntax or CastExpressionSyntax or PredefinedTypeSyntax
      or BinaryExpressionSyntax or DefaultExpressionSyntax or TypeOfExpressionSyntax or GenericNameSyntax or TypeArgumentListSyntax
      or PrefixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.UnaryMinusExpression or (int)SyntaxKind.LogicalNotExpression or (int)SyntaxKind.BitwiseNotExpression });

    static string Simple(string type) => type[(type.LastIndexOf('.') + 1)..];
  }

  /// <summary><c>control.Font = null</c>, which gives a control its parent's font again; a NativeForms font is never null.</summary>
  private bool IsFontReset(AssignmentExpressionSyntax node)
    => node is { RawKind: (int)SyntaxKind.SimpleAssignmentExpression, Right.RawKind: (int)SyntaxKind.NullLiteralExpression, Parent: ExpressionStatementSyntax }
      && model.GetSymbolInfo(node.Left).Symbol is IPropertySymbol { Name: "Font", ContainingType: { } owner } && owner.ToDisplayString() == Forms + ".Control";

  /// <summary>A statement that uses a Translate member, as the statements its rule makes, or <see langword="null"/> to leave it as it is.</summary>
  private string[]? TranslateStatement(ExpressionStatementSyntax statement) {
    if (this.IsCellStyleCall(statement.Expression))
      return null; // written back where the style came from (WinFormsRewriter.CellStyles)
    if (statement.Expression is AssignmentExpressionSyntax colour && this.IsButtonColourReset(colour)) {
      this.Record(statement, colour.Left.ToString(), "Use ResetBackColor: it gives the button the theme's face back.");
      return [Member(colour.Left) is { Receiver: { } button } ? $"{this.Visit(button)!.WithoutTrivia()}.ResetBackColor();" : "ResetBackColor();"];
    }
    if (this.ChartingPathCall(statement.Expression) is { } path)
      return path;
    switch (statement.Expression) {
      case AssignmentExpressionSyntax assignment when Member(assignment.Left) is var (receiver, name, node): {
        var use = assignment.Kind() switch {
          SyntaxKind.SimpleAssignmentExpression => Use.Assign,
          SyntaxKind.AddAssignmentExpression => Use.Subscribe,
          SyntaxKind.SubtractAssignmentExpression => Use.Unsubscribe,
          _ => Use.Read,
        };
        if (this.TierMember(receiver, node, name, use) is not ({ Kind: WinFormsMemberKind.Translate, Translation: { } rule } map, var symbol))
          return null;

        return use switch {
          Use.Assign when rule.Set is { } set => this.Translated(statement, map, set, receiver, assignment.Right, []),
          Use.Subscribe when symbol is not IPropertySymbol && rule.Event is { } e => this.Adapter(statement, map, rule, e, receiver, assignment.Right, symbol as IEventSymbol),
          Use.Unsubscribe when rule.Event is not null => this.Untranslated(statement, map,
            "The handler was subscribed through an adapter, which this cannot remove; keep the adapter in a field and remove that."),
          _ => this.Untranslated(statement, map, $"The rule has no translation for this use of {map.Source}."),
        };
      }
      case InvocationExpressionSyntax { Expression: var callee } invocation when Member(callee) is var (receiver, name, node):
        if (this.TierMember(receiver, node, name, Use.Call) is not ({ Kind: WinFormsMemberKind.Translate, Translation: { } callRule } method, _))
          return null;
        return callRule.Call is { } call
          ? this.Translated(statement, method, call, receiver, null, [.. invocation.ArgumentList.Arguments.Select(a => a.Expression)])
          : this.Untranslated(statement, method, $"The rule has no translation for calling {method.Source}.");
      default:
        return null;
    }
  }

  /// <summary>A call of a Translate method outside a statement of its own (an expression body), as its rule's expression, or <see langword="null"/>.</summary>
  private ExpressionSyntax? TranslateCall(InvocationExpressionSyntax node) {
    if (node.Parent is ExpressionStatementSyntax || Member(node.Expression) is not var (receiver, name, member)
        || this.TierMember(receiver, member, name, Use.Call) is not ({ Kind: WinFormsMemberKind.Translate, Translation: { Call: { } call } } map, _))
      return null;

    var statements = this.Translated(node, map, call, receiver, null, [.. node.ArgumentList.Arguments.Select(a => a.Expression)]);
    if (statements is [var single] && ParseStatement(single) is ExpressionStatementSyntax { Expression: var expression })
      return expression.WithTriviaFrom(node);
    if (statements is not null)
      this.Untranslated(node, map, $"The rule for {map.Source} makes statements; call it from a statement of its own.");
    return null;
  }

  /// <summary>A read of a Translate property, as its rule's expression, or <see langword="null"/>.</summary>
  private ExpressionSyntax? TranslateRead(ExpressionSyntax node, ExpressionSyntax? receiver, string name) {
    if (IsWritten(node) || node.Parent is InvocationExpressionSyntax call && call.Expression == node)
      return null;
    if (this.TierMember(receiver, node, name, Use.Read) is not ({ Kind: WinFormsMemberKind.Translate, Translation: { } rule } map, var symbol)
        || symbol is IEventSymbol or IMethodSymbol)
      return null;
    if (rule.Get is not { } get) {
      this.Record(node, map.Source, $"The rule has no translation for reading {map.Source}. {map.Note}".TrimEnd(), MigrationOutcome.NeedsAttention);
      return null;
    }

    var target = receiver is null ? "this" : this.Visit(receiver)!.ToString();
    if (!IsPlain(receiver) && Count(get, "target") > 1)
      return null; // no local to evaluate the receiver once in an expression; the compiler check reports it
    this.Record(node, map.Source, Describe(map, "read"));
    return ParseExpression(Fill(get, n => n == "target" ? target : null)!).WithTriviaFrom(node);
  }

  /// <summary>A Compat member: the package's namespace and reference, and <c>this.</c> for an implicit receiver.</summary>
  private ExpressionSyntax? CompatMember(ExpressionSyntax node, ExpressionSyntax? receiver, string name) {
    var use = node.Parent switch {
      AssignmentExpressionSyntax a when a.Left == node && a.IsKind(SyntaxKind.AddAssignmentExpression) => Use.Subscribe,
      AssignmentExpressionSyntax a when a.Left == node && a.IsKind(SyntaxKind.SubtractAssignmentExpression) => Use.Unsubscribe,
      InvocationExpressionSyntax call when call.Expression == node => Use.Call,
      _ => Use.Read,
    };
    if (this.TierMember(receiver, node, name, use) is not ({ Kind: WinFormsMemberKind.Compat, Target: { } target } map, _))
      return null;

    _imports.Add(WinFormsMapping.CompatNamespace);
    this.UsesCompat = true;
    this.Record(node, map.Source, Describe(map, "use"));
    var renamed = IdentifierName(target);
    return node switch {
      MemberAccessExpressionSyntax access => ((MemberAccessExpressionSyntax)base.VisitMemberAccessExpression(access)!).WithName(renamed.WithTriviaFrom(access.Name)),
      _ => MemberAccessExpression(SyntaxKind.SimpleMemberAccessExpression, ThisExpression(), renamed).WithTriviaFrom(node),
    };
  }

  private string[]? Translated(SyntaxNode statement, WinFormsMemberMap map, string template, ExpressionSyntax? receiver, ExpressionSyntax? value, ExpressionSyntax[] arguments) {
    var target = receiver is null ? "this" : this.Visit(receiver)!.ToString();
    var valueText = value is null ? null : this.Visit(value)!.ToString();
    var parts = value is ObjectCreationExpressionSyntax { ArgumentList.Arguments: var created } ? created.Select(a => this.Visit(a.Expression)!.ToString()).ToArray() : [];
    var args = arguments.Select(a => this.Visit(a)!.ToString()).ToArray();
    var takes = Placeholder.Matches(template).Select(m => m.Groups[1].Value).Where(n => char.IsAsciiDigit(n[0])).Select(n => int.Parse(n, System.Globalization.CultureInfo.InvariantCulture) + 1).DefaultIfEmpty(0).Max();
    if (value is null && args.Length != takes)
      return this.Untranslated(statement, map, $"The rule for {map.Source} takes {takes} argument(s); this call passes {args.Length}. {map.Note}".TrimEnd());

    // A receiver or value written more than once is evaluated once, into a local, unless it is a plain name or constant.
    List<string> locals = [];
    if (!_initializing && !IsPlain(receiver) && Count(template, "target") > 1) {
      locals.Add($"var {Receiver} = {target};");
      target = Receiver;
    }
    if (!_initializing && value is not null && !IsPlain(value) && Count(template, "value") > 1) {
      locals.Add($"var {Value} = {valueText};");
      valueText = Value;
    }
    for (var i = 0; i < args.Length; ++i)
      if (!_initializing && !IsPlain(arguments[i]) && Count(template, i.ToString(System.Globalization.CultureInfo.InvariantCulture)) > 1) {
        locals.Add($"var {Value}{i} = {args[i]};");
        args[i] = Value + i;
      }

    var filled = Fill(template, n => n switch {
      "target" => target,
      "value" => valueText,
      _ when n.StartsWith("value.", StringComparison.Ordinal) => int.Parse(n[6..], System.Globalization.CultureInfo.InvariantCulture) is var i && i < parts.Length ? parts[i] : null,
      _ when char.IsAsciiDigit(n[0]) => int.Parse(n, System.Globalization.CultureInfo.InvariantCulture) is var i && i < args.Length ? args[i] : null,
      _ => null,
    });
    if (filled is null)
      return this.Untranslated(statement, map, $"The rule for {map.Source} needs the value written as a constructor call with its arguments.");

    this.Record(statement, map.Source, Describe(map, "write"));
    var statements = Split(filled);
    return locals.Count == 0 ? statements : ["{ " + string.Join(' ', [.. locals, .. statements]) + " }"];
  }

  private string[]? Adapter(StatementSyntax statement, WinFormsMemberMap map, WinFormsTranslation rule, string e, ExpressionSyntax? receiver, ExpressionSyntax right, IEventSymbol? original) {
    var target = receiver is null ? "this" : this.Visit(receiver)!.ToString();
    var handler = right is ObjectCreationExpressionSyntax { ArgumentList.Arguments: [var method] } ? method.Expression : right;
    var visited = this.Visit(handler)!.ToString();
    if (handler is AnonymousFunctionExpressionSyntax) {
      // A lambda cannot be invoked as it is: give it the delegate type its arguments make.
      var args = original?.Type is INamedTypeSymbol { DelegateInvokeMethod.Parameters: [.., var last] } ? this.TargetType(last.Type.ToDisplayString()) ?? last.Type.ToDisplayString() : null;
      if (args is null)
        return this.Untranslated(statement, map, $"The handler of {map.Source} is a lambda whose arguments could not be resolved.");
      visited = $"((global::System.EventHandler<global::{args}>)({visited}))";
    }

    var arguments = Fill(rule.Args ?? "{e}", n => n switch { "target" => target, "sender" => "__sender", "e" => "__e", _ => null })!;
    this.Record(statement, map.Source, Describe(map, "subscription"));
    // A vendor's own delegate can leave out the sender (FATabStrip.TabStripItemClosing): the method it names tells.
    var info = model.GetSymbolInfo(handler);
    var alone = (info.Symbol ?? info.CandidateSymbols.FirstOrDefault()) is IMethodSymbol { Parameters.Length: 1 };
    return [$"{target}.{e} += (__sender, __e) => {visited}({(alone ? "" : "__sender, ")}{arguments});"];
  }

  /// <summary>
  /// A constructor call of a third-party type whose mapping has a <c>new</c> method with a rule, as that rule's
  /// expression, or <see langword="null"/>. A call with another number of arguments is left to the compiler check.
  /// </summary>
  private ExpressionSyntax? TranslateCreation(ObjectCreationExpressionSyntax node, string? source) {
    if (source is null || node.ArgumentList is not { Arguments.Count: > 0 } arguments || node.Initializer is not null || WinFormsMapping.IsFramework(source)
        || Mapping.FindMethod(source, "new") is not { Kind: WinFormsMemberKind.Translate, Translation.Call: { } call } map
        || this.Translated(node, map, call, null, null, [.. arguments.Arguments.Select(a => a.Expression)]) is not [var single]
        || ParseStatement(single) is not ExpressionStatementSyntax { Expression: var expression })
      return null;

    this.MappedThirdParty(node.Type, source, Mapping.FindType(source)!.FullTarget!);
    return expression.WithTriviaFrom(node);
  }

  private string[]? Untranslated(SyntaxNode statement, WinFormsMemberMap map, string reason) {
    this.Record(statement, map.Source, $"{reason} {map.Note}".TrimEnd(), MigrationOutcome.NeedsAttention);
    return null;
  }

  private static string Describe(WinFormsMemberMap map, string use) => map.Kind == WinFormsMemberKind.Compat
    ? $"Served by {WinFormsMapping.CompatPackage}. {map.Note}".TrimEnd()
    : $"Translated the {use} of {map.Source}. {map.Note}".TrimEnd();

  /// <summary>The receiver, member name and member node of <c>x.Member</c> or an implicit <c>Member</c>.</summary>
  private static (ExpressionSyntax? Receiver, string Name, ExpressionSyntax Node)? Member(ExpressionSyntax expression) => expression switch {
    MemberAccessExpressionSyntax { RawKind: (int)SyntaxKind.SimpleMemberAccessExpression } access => (access.Expression, access.Name.Identifier.ValueText, access),
    IdentifierNameSyntax identifier => (null, identifier.Identifier.ValueText, identifier),
    _ => null,
  };

  private static bool IsWritten(ExpressionSyntax node)
    => node.Parent is AssignmentExpressionSyntax assignment && assignment.Left == node
       || node.Parent is PrefixUnaryExpressionSyntax or PostfixUnaryExpressionSyntax
       || node.Parent is ArgumentSyntax { RefKindKeyword.RawKind: not 0 };

  /// <summary>A plain name or constant, which is the same however often it is written.</summary>
  private static bool IsPlain(ExpressionSyntax? expression) => expression switch {
    null or ThisExpressionSyntax or BaseExpressionSyntax or LiteralExpressionSyntax or IdentifierNameSyntax or DefaultExpressionSyntax or TypeOfExpressionSyntax => true,
    MemberAccessExpressionSyntax access => IsPlain(access.Expression),
    ParenthesizedExpressionSyntax p => IsPlain(p.Expression),
    PrefixUnaryExpressionSyntax u => u.Operand is LiteralExpressionSyntax,
    CastExpressionSyntax c => IsPlain(c.Expression),
    _ => false,
  };

  /// <summary>
  /// Whether the statement calls a method the mapping drops on its owner (#770: <c>PerformAutoScale()</c> on a user
  /// control, whose form scales it), so it goes and the report keeps it. A receiver or argument that is not a plain
  /// name or constant keeps the statement for the compiler check to report.
  /// </summary>
  private bool IsDroppedCall(ExpressionStatementSyntax statement) {
    if (this.IsDroppedInitialization(statement))
      return true;

    if (statement.Expression is not InvocationExpressionSyntax { Expression: var callee, ArgumentList.Arguments: var arguments }
        || Member(callee) is not var (receiver, name, node) || !IsPlain(receiver) && !(receiver is not null && this.IsChartElement(receiver)) || arguments.Any(static a => !IsPlain(a.Expression)))
      return false;

    var method = model.GetSymbolInfo(node).Symbol as IMethodSymbol;
    if (method is null ? receiver is null || !this.IsChartElement(receiver) : method.IsStatic || method.ContainingType?.ContainingNamespace?.ToDisplayString() != Forms)
      return false;
    if (this.TierOwner(receiver, node, method) is not { } owner || Mapping.FindMethod(owner, name) is not { Kind: WinFormsMemberKind.Drop } map)
      return false;

    this.Record(statement, $"{owner[(owner.LastIndexOf('.') + 1)..]}.{name}", "Dropped: " + (map.Note ?? "NativeForms has no such call."));
    return true;
  }

  /// <summary>
  /// Whether the statement is <c>((ISupportInitialize)(this.box)).BeginInit()</c> or <c>EndInit()</c>, or the call without
  /// the cast, on a component that has the method from WinForms only, itself or through its base (#1173): such a cast
  /// builds, and throws when it runs.
  /// </summary>
  private bool IsDroppedInitialization(ExpressionStatementSyntax statement) {
    if (statement.Expression is not InvocationExpressionSyntax {
          ArgumentList.Arguments.Count: 0,
          Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "BeginInit" or "EndInit" } call,
        })
      return false;

    var cast = call.Expression is ParenthesizedExpressionSyntax { Expression: CastExpressionSyntax c } && Simple(c.Type.ToString()) == "ISupportInitialize" ? c : null;
    var component = cast?.Expression ?? call.Expression;
    if (!IsPlain(component) || cast is null && model.GetSymbolInfo(call).Symbol is { ContainingType.DeclaringSyntaxReferences.IsEmpty: false })
      return false;

    var type = model.GetTypeInfo(component).Type as INamedTypeSymbol;
    var known = type;
    for (; known is { DeclaringSyntaxReferences.IsEmpty: false }; known = known.BaseType)
      if (cast is not null && known.Interfaces.Any(static i => i.Name == "ISupportInitialize" || i.AllInterfaces.Any(static b => b.Name == "ISupportInitialize")))
        return false; // the project's own, which stays

    // Without the reference pack the base is known by its name only.
    var owner = this.MappedOwner(type) ?? (known is { TypeKind: TypeKind.Error } ? Mapping.FindType(known.Name)?.Source : null);
    var name = call.Name.Identifier.ValueText;
    if (owner is null || Mapping.FindMethod(owner, "ISupportInitialize." + name) is not { Kind: WinFormsMemberKind.Drop } map)
      return false;

    this.Record(statement, $"{Simple(owner)}.{name}", "Dropped: " + (map.Note ?? "NativeForms has no such call."));
    return true;
  }

  private static readonly Regex Placeholder = new(@"\{(target|value(?:\.\d+)?|\d+|sender|e)\}", RegexOptions.CultureInvariant);

  private static int Count(string template, string name) => Placeholder.Matches(template).Count(m => m.Groups[1].Value == name);

  /// <summary>A template with its placeholders filled in, or <see langword="null"/> when one has no value.</summary>
  private static string? Fill(string template, Func<string, string?> value) {
    var missing = false;
    var filled = Placeholder.Replace(template, m => value(m.Groups[1].Value) ?? (missing = true).ToString());
    return missing ? null : filled;
  }

  /// <summary>The statements of a template, each ending in <c>;</c>.</summary>
  private static string[] Split(string statements) => [.. ((BlockSyntax)ParseStatement("{" + statements + "}")).Statements.Select(s => s.ToString())];
}
