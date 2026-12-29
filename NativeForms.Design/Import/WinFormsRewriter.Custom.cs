using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Hawkynt.NativeForms.Design;

// Controls a project derives from WinForms controls (class RoundButton : Button) and the designer
// attributes on them and on user controls (#472). The bases become toolkit types; each override is
// kept when the toolkit base has the same overridable member, relayed from the toolkit's event of the
// same name when it has only the event, and kept under #if WINFORMS_ORIGINAL otherwise.
internal sealed partial class WinFormsRewriter {
  private const string DesignerAttributes = "global::" + Components + ".";

  /// <summary>The toolkit's types, to see which members a converted control can override.</summary>
  private static readonly Lazy<CSharpCompilation> ToolkitTypes = new(() =>
    CSharpCompilation.Create("Toolkit", [], [.. WinFormsConverter.Platform.Value, ImportDiagnostics.Toolkit]));

  /// <summary>Overrides of WinForms members that have no toolkit counterpart, and what to use instead.</summary>
  internal static readonly Dictionary<string, string> NativeOnly = new(StringComparer.Ordinal) {
    ["CreateParams"] = "NativeForms creates the platform widgets itself and has no window styles; set the toolkit property the style stood for.",
    ["OnNotifyMessage"] = "NativeForms controls have no window messages.",
    ["CreateHandle"] = "The toolkit creates and destroys the native peer; use OnHandleCreated and OnHandleDestroyed.",
    ["DestroyHandle"] = "The toolkit creates and destroys the native peer; use OnHandleCreated and OnHandleDestroyed.",
    ["ProcessKeyPreview"] = "NativeForms has no message-based key preprocessing; handle KeyDown (with KeyPreview on the form).",
    ["OnPaintBackground"] = "A form or native control paints its own background, so NativeForms has no OnPaintBackground to override there; draw it at the start of a Paint handler.",
  };

  /// <summary>Overridable WinForms methods the toolkit names otherwise: an override (and its <c>base</c> call) takes the toolkit's name.</summary>
  internal static readonly Dictionary<string, string> RenamedOverrides = new(StringComparer.Ordinal) {
    ["OnContextMenuChanged"] = "OnContextMenuStripChanged",
    ["OnSelectedGridItemChanged"] = "OnSelectedRowChanged",
  };

  /// <summary>
  /// Keep the override as it is, keep it and note what needs a look (<see cref="KeepNoted"/>), relay it from the
  /// toolkit's event, or keep the original under the guard and report it.
  /// </summary>
  private enum OverrideKind { Keep, KeepNoted, Relay, Report, Rename }

  /// <summary>What becomes of a member that overrides a WinForms member; <see langword="null"/> for any other member.</summary>
  private (OverrideKind Kind, string Detail)? OverrideOf(ISymbol member) {
    var overridden = member switch {
      IMethodSymbol { IsOverride: true } m => (ISymbol?)m.OverriddenMethod,
      IPropertySymbol { IsOverride: true } p => p.OverriddenProperty,
      _ => null,
    };
    // What a component inherits from the .NET base classes (Site, GetService, InitializeLifetimeService): the toolkit's
    // components derive from neither (#1175).
    if (overridden?.ContainingType.ToDisplayString() is "System.ComponentModel.Component" or "System.MarshalByRefObject"
        && this.ToolkitBase(member.ContainingType) is { } component && !Overridable(component, member.Name, member is IMethodSymbol inherited ? inherited.Parameters.Length : -1))
      return (OverrideKind.Report, $"The toolkit's {component.Name} has no overridable {member.Name}: its components have no sites, services or remoting.");
    // An override of the project's own member stays: that member is converted where it is declared.
    if (overridden is null || overridden.Locations.Any(l => l.IsInSource) || overridden.ContainingNamespace?.ToDisplayString() != Forms
        || this.ToolkitBase(member.ContainingType) is not { } toolkit)
      return null;

    var name = member.Name;
    var parameters = member is IMethodSymbol method ? method.Parameters.Length : -1;
    // A method the toolkit knows by another name overrides that one.
    if (member is IMethodSymbol && RenamedOverrides.TryGetValue(name, out var renamed) && Overridable(toolkit, renamed, parameters))
      return (OverrideKind.Rename, renamed);

    for (var t = toolkit; t is not null; t = t.BaseType)
      if (OverridableHere(t, name, parameters))
        return name == "WndProc" && member is IMethodSymbol wndProc && this.UncoveredMessage(wndProc, IsOwnerDrawn(toolkit)) is { } why
          ? (IsOwnerDrawn(toolkit) ? OverrideKind.Report : OverrideKind.KeepNoted, why)
          : name == "SetVisibleCore" && Derives(toolkit, "Form")
            ? (OverrideKind.KeepNoted, "Show, ShowDialog and Application.Run show a NativeForms form's window without asking SetVisibleCore; only an assignment to Visible runs it.")
            : (OverrideKind.Keep, $"Overrides {t.Name}.{name}.");

    if (NativeOnly.TryGetValue(name, out var reason))
      return (OverrideKind.Report, reason);
    if (member is IMethodSymbol { ReturnsVoid: true, Parameters: [_] } && name.StartsWith("On", StringComparison.Ordinal)) {
      if (ToolkitEvent(toolkit, name[2..]) is not null)
        return (OverrideKind.Relay, name[2..]);
      // An event the toolkit raises under another name (WebBrowser.FileDownload is DownloadStarting): relayed from that one.
      if (Mapping.FindEvent(overridden.ContainingType.ToDisplayString(), name[2..]) is { Kind: WinFormsMemberKind.Rename, Target: { } renamedEvent }
          && ToolkitEvent(toolkit, renamedEvent) is not null)
        return (OverrideKind.Relay, renamedEvent);
    }
    return (OverrideKind.Report, $"The toolkit's {toolkit.Name} has no overridable {name} and no {(name.StartsWith("On", StringComparison.Ordinal) ? name[2..] : name)} event.");
  }

  /// <summary>Whether <paramref name="toolkit"/> or a base of it declares an overridable <paramref name="name"/> taking <paramref name="parameters"/> arguments (-1: a property).</summary>
  private static bool Overridable(INamedTypeSymbol toolkit, string name, int parameters) {
    for (var t = toolkit; t is not null; t = t.BaseType)
      if (OverridableHere(t, name, parameters))
        return true;
    return false;
  }

  /// <summary>Whether <paramref name="toolkit"/> is or derives from the type named <paramref name="name"/>, with or without its namespace.</summary>
  private static bool Derives(INamedTypeSymbol toolkit, string name) {
    for (var t = toolkit; t is not null; t = t.BaseType)
      if (t.Name == name || t.ToDisplayString() == name)
        return true;
    return false;
  }

  private static bool OverridableHere(INamedTypeSymbol t, string name, int parameters)
    => t.GetMembers(name).Any(m => m.IsVirtual || m.IsAbstract || m.IsOverride)
      && t.GetMembers(name).Any(m => !m.IsSealed && m.DeclaredAccessibility is Accessibility.Protected or Accessibility.ProtectedOrInternal or Accessibility.Public
        && (m is IMethodSymbol tm ? tm.Parameters.Length == parameters : parameters < 0));

  /// <summary>Whether a toolkit type paints itself, so its <c>WndProc</c> gets only the canvas input.</summary>
  private static bool IsOwnerDrawn(INamedTypeSymbol toolkit) {
    for (var t = toolkit; t is not null; t = t.BaseType)
      if (t.Name == "OwnerDrawnControl")
        return true;
    return false;
  }

  /// <summary>The messages an owner-drawn control's <c>WndProc</c> receives: the key, character, button, move and vertical wheel messages.</summary>
  private static bool InMessageModel(long msg) => msg is 0x0100 or 0x0101 or 0x0102 or 0x0104 or 0x0105 or 0x0106 or >= 0x0200 and <= 0x020D;

  /// <summary>
  /// Why a <c>WndProc</c> override needs more than the toolkit's message model, or <see langword="null"/> when every
  /// test of <c>m.Msg</c> compares it with a constant of the model (<c>==</c>, <c>!=</c>, <c>switch</c> cases,
  /// constant patterns with or without a <c>when</c> guard, through casts to an enum). The model is all an owner-drawn
  /// control gets; a form or native control gets every message on Win32 and the model on GTK and Cocoa.
  /// </summary>
  private string? UncoveredMessage(IMethodSymbol method, bool ownerDrawn) {
    if (method.Parameters is not [var parameter])
      return null;

    var scope = Derives(method.ContainingType, Forms + ".NativeWindow")
      ? "NativeForms gives a NativeWindow the messages of the control whose handle it has: every one of a form or native control on Win32, but only the key, character, pointer and vertical wheel messages on GTK and Cocoa and for owner-drawn controls"
      : ownerDrawn
      ? "NativeForms gives an owner-drawn control's WndProc only its key, character, pointer and vertical wheel messages"
      : "NativeForms gives a form's or native control's WndProc every message on Win32, but only its key, character, pointer and vertical wheel messages on GTK and Cocoa";
    foreach (var reference in method.DeclaringSyntaxReferences) {
      var declaration = reference.GetSyntax();
      var semantic = declaration.SyntaxTree == model.SyntaxTree ? model : model.Compilation.GetSemanticModel(declaration.SyntaxTree);
      foreach (var node in declaration.DescendantNodes()) {
        if (node is not MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Msg" } access
            || !SymbolEqualityComparer.Default.Equals(semantic.GetSymbolInfo(access.Expression).Symbol, parameter))
          continue;

        if (this.MessagesTested(access, semantic) is not { } tested)
          return scope + $"; this override uses {parameter.Name}.Msg other than to compare it with a constant.";
        foreach (var msg in tested)
          if (!InMessageModel(msg))
            return scope + $"; this override also handles 0x{msg:X4}.";
      }
    }

    return null;
  }

  /// <summary>The constants <paramref name="access"/> (an <c>m.Msg</c>) is compared with, or <see langword="null"/> when it is used otherwise.</summary>
  private List<long>? MessagesTested(ExpressionSyntax access, SemanticModel semantic) {
    SyntaxNode node = access;
    while (node.Parent is CastExpressionSyntax or ParenthesizedExpressionSyntax)
      node = node.Parent;

    long? Constant(SyntaxNode? expression) => expression is ExpressionSyntax e && semantic.GetConstantValue(e) is { HasValue: true, Value: { } value }
      && value is not string and not bool ? System.Convert.ToInt64(value, System.Globalization.CultureInfo.InvariantCulture) : null;

    List<long>? Patterns(PatternSyntax pattern, List<long> into) {
      switch (pattern) {
        case ConstantPatternSyntax constant when Constant(constant.Expression) is { } value:
          into.Add(value);
          return into;
        case BinaryPatternSyntax { RawKind: (int)SyntaxKind.OrPattern } or:
          return Patterns(or.Left, into) is null ? null : Patterns(or.Right, into);
        case DiscardPatternSyntax:
          return into;
        default:
          return null;
      }
    }

    switch (node.Parent) {
      case BinaryExpressionSyntax binary when binary.IsKind(SyntaxKind.EqualsExpression) || binary.IsKind(SyntaxKind.NotEqualsExpression):
        return Constant(binary.Left == node ? binary.Right : binary.Left) is { } other ? [other] : null;
      case SwitchStatementSyntax statement when statement.Expression == node: {
        List<long> labels = [];
        foreach (var label in statement.Sections.SelectMany(section => section.Labels))
          switch (label) {
            case CaseSwitchLabelSyntax @case when Constant(@case.Value) is { } value:
              labels.Add(value);
              break;
            case CasePatternSwitchLabelSyntax patterned when Patterns(patterned.Pattern, labels) is not null:
              break;
            case DefaultSwitchLabelSyntax:
              break;
            default:
              return null;
          }

        return labels;
      }

      case SwitchExpressionSyntax expression when expression.GoverningExpression == node: {
        List<long> arms = [];
        foreach (var arm in expression.Arms)
          if (Patterns(arm.Pattern, arms) is null)
            return null;
        return arms;
      }

      case IsPatternExpressionSyntax test when test.Expression == node:
        return Patterns(test.Pattern, []);
      default:
        return null;
    }
  }

  private static IEventSymbol? ToolkitEvent(INamedTypeSymbol toolkit, string name) {
    for (var t = toolkit; t is not null; t = t.BaseType)
      if (t.GetMembers(name).OfType<IEventSymbol>().FirstOrDefault(e => e.DeclaredAccessibility == Accessibility.Public) is { } found)
        return found;
    return null;
  }

  /// <summary>The WinForms type a project's class derives from, the nearest one outside the project.</summary>
  private static INamedTypeSymbol? FormsBase(INamedTypeSymbol type) {
    for (var b = type.BaseType; b is not null; b = b.BaseType)
      if (!b.Locations.Any(l => l.IsInSource))
        return b.ContainingNamespace?.ToDisplayString() == Forms ? b : null;
    return null;
  }

  /// <summary>The toolkit type a WinForms base becomes in a base list: a bare <c>Control</c> paints itself, so it is an owner-drawn control.</summary>
  private string? ToolkitBaseName(INamedTypeSymbol formsBase) => formsBase.Name switch {
    "Control" => "OwnerDrawnControl",
    "ScrollableControl" => "Panel",
    "ContainerControl" or "UserControl" => "UserControl",
    var name => this.Mapping.FindType(formsBase.ToDisplayString())?.Target ?? name,
  };

  private INamedTypeSymbol? ToolkitBase(INamedTypeSymbol type)
    => FormsBase(type) is { } formsBase && this.ToolkitBaseName(formsBase) is { } name ? ToolkitTypes.Value.GetTypeByMetadataName(Toolkit + "." + name) : null;

  /// <summary>The base list entry of a class that derives directly from a WinForms base the toolkit spells differently.</summary>
  private SyntaxNode? CustomBase(SimpleBaseTypeSyntax node) {
    if (node.Parent?.Parent is not ClassDeclarationSyntax || node.Parent is BaseListSyntax list && list.Types[0] != node
        || model.GetTypeInfo(node.Type).Type is not INamedTypeSymbol { Name: "Control" or "ScrollableControl" or "ContainerControl" } type
        || type.ContainingNamespace?.ToDisplayString() != Forms || this.ToolkitBaseName(type) is not { } target)
      return null;
    this.Record(node, type.Name, target switch {
      "OwnerDrawnControl" => "Derive from OwnerDrawnControl: a control that paints itself is owner-drawn in NativeForms.",
      "UserControl" => "Derive from UserControl: the NativeForms container that keeps an active control, as ContainerControl does.",
      _ => $"Derive from {target}: NativeForms scrolls and contains controls in panels.",
    });
    _imports.Add(Toolkit);
    return node.WithType(IdentifierName(target).WithTriviaFrom(node.Type));
  }

  /// <summary>Applies <see cref="OverrideOf"/> to a method; <see langword="null"/> when the method is no override of a WinForms member.</summary>
  private SyntaxNode? CustomOverride(MethodDeclarationSyntax node) {
    if (this.TypedOverride(node) is { } typed)
      return typed;
    if (model.GetDeclaredSymbol(node) is not { } symbol || this.OverrideOf(symbol) is not var (kind, detail))
      return null;

    switch (kind) {
      case OverrideKind.Report:
        return this.KeepOriginal(node, node.Identifier.ValueText, detail);
      case OverrideKind.Keep:
        return null;
      case OverrideKind.KeepNoted:
        this.Record(node, node.Identifier.ValueText, detail + " The override is kept: check what it does where those messages never come.", MigrationOutcome.NeedsAttention);
        return null;
      case OverrideKind.Rename:
        return this.RenamedOverride(node, detail);
    }

    this.Record(node, node.Identifier.ValueText,
      $"The toolkit raises {detail} instead of calling an overridable {node.Identifier.ValueText}; the constructor relays the event to the method.");
    var visited = (MethodDeclarationSyntax)base.VisitMethodDeclaration(node)!;
    var sealedClass = node.Parent is ClassDeclarationSyntax c && c.Modifiers.Any(SyntaxKind.SealedKeyword) || node.Modifiers.Any(SyntaxKind.SealedKeyword);
    var modifiers = new List<SyntaxToken>();
    foreach (var token in visited.Modifiers)
      if (token.IsKind(SyntaxKind.OverrideKeyword)) {
        if (!sealedClass)
          modifiers.Add(Token(token.LeadingTrivia, SyntaxKind.VirtualKeyword, token.TrailingTrivia));
      } else if (!token.IsKind(SyntaxKind.SealedKeyword))
        modifiers.Add(token);

    var name = node.Identifier.ValueText;
    bool IsBaseCall(StatementSyntax s) => s is ExpressionStatementSyntax {
      Expression: InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Expression: BaseExpressionSyntax, Name.Identifier.ValueText: var called } },
    } && called == name;

    visited = visited.WithModifiers(TokenList(modifiers));
    if (visited.Body is { } body)
      visited = visited.WithBody(body.RemoveNodes(body.Statements.Where(IsBaseCall), SyntaxRemoveOptions.KeepNoTrivia)!);
    else if (visited.ExpressionBody is { Expression: InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Expression: BaseExpressionSyntax } } })
      visited = visited.WithExpressionBody(null).WithSemicolonToken(default).WithBody(Block().WithTrailingTrivia(visited.SemicolonToken.TrailingTrivia));
    return visited;
  }

  /// <summary>
  /// An override whose types differ from the toolkit's method (#1175). It returns the type itself where Windows Forms
  /// returns <see cref="object"/> (<c>ListViewItem.Clone</c>, <c>TreeNode.Clone</c>), and so does each <c>return</c>; and
  /// it takes the toolkit's base type where Windows Forms has a more derived one (<c>ToolStripItem.OnParentChanged</c>).
  /// Also for an override of the project's own; <see langword="null"/> when the types agree.
  /// </summary>
  private SyntaxNode? TypedOverride(MethodDeclarationSyntax node) {
    if (model.GetDeclaredSymbol(node) is not { IsOverride: true } symbol || this.ToolkitBase(symbol.ContainingType) is not { } toolkit)
      return null;
    var root = symbol;
    while (root.OverriddenMethod is { } next)
      root = next;
    if (root.ContainingNamespace?.ToDisplayString() != Forms)
      return null;
    IMethodSymbol? counterpart = null;
    for (var t = toolkit; t is not null && counterpart is null; t = t.BaseType)
      counterpart = t.GetMembers(symbol.Name).OfType<IMethodSymbol>().FirstOrDefault(m => (m.IsVirtual || m.IsOverride || m.IsAbstract) && m.Parameters.Length == symbol.Parameters.Length);
    if (counterpart is null)
      return null;

    var returns = symbol.ReturnType.SpecialType == SpecialType.System_Object && counterpart.ReturnType.SpecialType is not (SpecialType.System_Object or SpecialType.System_Void);
    var wider = Enumerable.Range(0, symbol.Parameters.Length).Where(i => this.IsWider(symbol.Parameters[i].Type, counterpart.Parameters[i].Type)).ToList();
    if (!returns && wider.Count == 0)
      return null;

    var owner = counterpart.ContainingType.Name + "." + symbol.Name;
    var visited = (MethodDeclarationSyntax)base.VisitMethodDeclaration(node)!;
    if (wider.Count > 0) {
      this.Record(node, symbol.Name, $"Takes {string.Join(", ", wider.Select(i => counterpart.Parameters[i].Type.Name).Distinct())}, as the toolkit's {owner} does.");
      visited = visited.WithParameterList(visited.ParameterList.ReplaceNodes(wider.Select(i => visited.ParameterList.Parameters[i].Type!),
        (old, _) => ToolkitName(counterpart.Parameters[visited.ParameterList.Parameters.IndexOf((ParameterSyntax)old.Parent!)].Type, old is NullableTypeSyntax).WithTriviaFrom(old)));
    }

    if (!returns)
      return visited;
    var returned = ToolkitName(counterpart.ReturnType, false);
    this.Record(node, symbol.Name, $"Returns {counterpart.ReturnType.Name}, as the toolkit's {owner} does.");
    visited = visited.WithReturnType(returned.WithTriviaFrom(visited.ReturnType));
    if (visited.ExpressionBody is { } arrow)
      return visited.WithExpressionBody(arrow.WithExpression(Typed(arrow.Expression)));
    return visited.ReplaceNodes(
      visited.DescendantNodes(static n => n is not (AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax)).OfType<ReturnStatementSyntax>().Where(static r => r.Expression is not null),
      (_, r) => r.WithExpression(Typed(r.Expression!)));

    ExpressionSyntax Typed(ExpressionSyntax value) => value is LiteralExpressionSyntax or ThrowExpressionSyntax ? value
      : CastExpression(returned, value is IdentifierNameSyntax or InvocationExpressionSyntax or CastExpressionSyntax or MemberAccessExpressionSyntax or ObjectCreationExpressionSyntax
          ? value.WithoutTrivia() : ParenthesizedExpression(value.WithoutTrivia())).WithTriviaFrom(value);

    static TypeSyntax ToolkitName(ITypeSymbol type, bool nullable)
      => ParseTypeName("global::" + type.WithNullableAnnotation(NullableAnnotation.None).ToDisplayString() + (nullable ? "?" : ""));
  }

  /// <summary>Whether the toolkit's parameter is a base class of what the Windows Forms type <paramref name="source"/> becomes.</summary>
  private bool IsWider(ITypeSymbol source, ITypeSymbol toolkit) {
    if (source.ContainingNamespace?.ToDisplayString() != Forms || toolkit.SpecialType == SpecialType.System_Object
        || FormsTarget(this.Mapping, source.WithNullableAnnotation(NullableAnnotation.None).ToDisplayString()) is not { } name)
      return false;
    for (var t = ToolkitTypes.Value.GetTypeByMetadataName(name)?.BaseType; t is not null; t = t.BaseType)
      if (SymbolEqualityComparer.Default.Equals(t, toolkit))
        return true;
    return false;
  }

  /// <summary>An override of a method the mapping renames: it overrides <paramref name="target"/>, and its <c>base</c> calls call that.</summary>
  private SyntaxNode RenamedOverride(MethodDeclarationSyntax node, string target) {
    var name = node.Identifier.ValueText;
    this.Record(node, name, $"Overrides {target}, the toolkit's name for {name}.");
    var visited = (MethodDeclarationSyntax)base.VisitMethodDeclaration(node)!;
    var baseCalls = visited.DescendantNodes().OfType<MemberAccessExpressionSyntax>()
      .Where(a => a.Expression is BaseExpressionSyntax && a.Name.Identifier.ValueText == name).ToList();
    visited = visited.ReplaceNodes(baseCalls, (_, a) => a.WithName(IdentifierName(target).WithTriviaFrom(a.Name)));
    return visited.WithIdentifier(Identifier(target).WithTriviaFrom(visited.Identifier));
  }

  public override SyntaxNode? VisitPropertyDeclaration(PropertyDeclarationSyntax node) {
    if (model.GetDeclaredSymbol(node) is { } symbol && this.OverrideOf(symbol) is (OverrideKind.Report, var detail))
      return this.KeepOriginal(node, node.Identifier.ValueText, detail);
    var visited = this.DrawingMember(node, node.Identifier.ValueText, base.VisitPropertyDeclaration) ?? base.VisitPropertyDeclaration(node);
    return visited is PropertyDeclarationSyntax property ? this.DesignerAttributesOf(node, property) : visited;
  }

  public override SyntaxNode? VisitEventDeclaration(EventDeclarationSyntax node)
    => this.DesignerAttributesOf(node, (EventDeclarationSyntax)base.VisitEventDeclaration(node)!);

  public override SyntaxNode? VisitEventFieldDeclaration(EventFieldDeclarationSyntax node)
    => this.DesignerAttributesOf(node, (EventFieldDeclarationSyntax)base.VisitEventFieldDeclaration(node)!);

  /// <summary>The project class's members relayed from toolkit events (<see cref="OverrideKind.Relay"/>), across all its parts.</summary>
  private List<(string Method, string Event)> Relays(INamedTypeSymbol type) {
    List<(string, string)> result = [];
    foreach (var member in type.GetMembers().OfType<IMethodSymbol>())
      if (this.OverrideOf(member) is (OverrideKind.Relay, var e))
        result.Add((member.Name, e));
    return result;
  }

  /// <summary>Adds the relays of <see cref="Relays"/> to the constructors this part declares, or a constructor when the class has none.</summary>
  private ClassDeclarationSyntax AddRelays(ClassDeclarationSyntax original, ClassDeclarationSyntax rewritten) {
    if (model.GetDeclaredSymbol(original) is not { } type || this.Relays(type) is not { Count: > 0 } relays)
      return rewritten;

    // Written in the file's own layout: its member indentation and brace style.
    var memberIndent = original.Members.FirstOrDefault()?.GetLeadingTrivia().LastOrDefault(t => t.IsKind(SyntaxKind.WhitespaceTrivia)).ToString() ?? "  ";
    var classIndent = original.GetLeadingTrivia().LastOrDefault(t => t.IsKind(SyntaxKind.WhitespaceTrivia)).ToString();
    var step = memberIndent.Length > classIndent.Length ? memberIndent[classIndent.Length..] : "  ";
    var lines = relays.Select(r => $"this.{r.Event} += (_, e) => this.{r.Method}(e);").ToList();
    var constructors = rewritten.Members.OfType<ConstructorDeclarationSyntax>()
      .Where(c => !c.Modifiers.Any(SyntaxKind.StaticKeyword) && c.Initializer is not { RawKind: (int)SyntaxKind.ThisConstructorInitializer }).ToList();
    if (constructors.Count > 0)
      return rewritten.ReplaceNodes(constructors, (_, c) => {
        var body = c.Body ?? Block(ExpressionStatement(c.ExpressionBody!.Expression));
        var indent = (c.GetLeadingTrivia().LastOrDefault(t => t.IsKind(SyntaxKind.WhitespaceTrivia)).ToString() ?? "") + step;
        var relayed = lines.Select(l => ParseStatement(indent + l + "\n")).Concat(body.Statements);
        return c.WithExpressionBody(null).WithSemicolonToken(default).WithBody(body.WithStatements(List(relayed)));
      });

    if (type.InstanceConstructors.Any(c => !c.IsImplicitlyDeclared) || type.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax() != original)
      return rewritten;

    var allman = original.OpenBraceToken.LeadingTrivia.Any(t => t.IsKind(SyntaxKind.WhitespaceTrivia)) || original.BaseList?.GetTrailingTrivia().Any(t => t.IsKind(SyntaxKind.EndOfLineTrivia)) == true
      || original.Identifier.TrailingTrivia.Any(t => t.IsKind(SyntaxKind.EndOfLineTrivia));
    var access = type.IsAbstract ? "protected" : "public";
    var code = new System.Text.StringBuilder();
    code.Append(memberIndent).Append(access).Append(' ').Append(type.Name).Append("()").Append(allman ? "\n" + memberIndent + "{\n" : " {\n");
    foreach (var (method, e) in relays)
      code.Append(memberIndent).Append(step).Append($"this.{e} += (_, e) => this.{method}(e);\n");
    code.Append(memberIndent).Append('}');
    var constructor = ParseMemberDeclaration(code.ToString())!.WithTrailingTrivia(LineFeed, LineFeed);
    return rewritten.WithMembers(rewritten.Members.Insert(0, constructor));
  }

  /// <summary>
  /// Gives a class derived from <c>ListViewItem</c> or <c>TreeNode</c> that has state of its own a <c>CreateCloneInstance</c>
  /// that runs its parameterless constructor, as Windows Forms' <c>Clone</c> does: the toolkit has no reflection to do so
  /// and would copy the fields, subscribers of the class's events included (#1175). A class without such a constructor
  /// cannot be cloned in Windows Forms.
  /// </summary>
  private ClassDeclarationSyntax AddCloneInstance(ClassDeclarationSyntax original, ClassDeclarationSyntax rewritten) {
    if (model.GetDeclaredSymbol(original) is not { IsAbstract: false } type || FormsBase(type)?.Name is not ("ListViewItem" or "TreeNode")
        || FormsBase(type) is not { } formsBase || type.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax() != original
        || !type.InstanceConstructors.Any(static c => c.Parameters.Length == 0 && c.DeclaredAccessibility == Accessibility.Public))
      return rewritten;

    var state = false;
    for (var t = type; t is not null && !SymbolEqualityComparer.Default.Equals(t, formsBase); t = t.BaseType)
      state |= t.GetMembers().Any(static m => m is IFieldSymbol { IsStatic: false, IsConst: false } or IEventSymbol { IsStatic: false });
    if (!state)
      return rewritten;

    var indent = original.Members.FirstOrDefault()?.GetLeadingTrivia().LastOrDefault(static t => t.IsKind(SyntaxKind.WhitespaceTrivia)).ToString() is { Length: > 0 } own ? own
      : original.GetLeadingTrivia().LastOrDefault(static t => t.IsKind(SyntaxKind.WhitespaceTrivia)) + "  ";
    var name = type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat);
    var created = type.IsSealed ? $"new {name}()" : $"this.GetType() == typeof({name}) ? new {name}() : base.CreateCloneInstance()";
    this.Record(original, type.Name + ".Clone", "CreateCloneInstance runs the parameterless constructor for a copy, as Windows Forms does.");
    return rewritten.AddMembers(ParseMemberDeclaration($"\n{indent}protected override global::{Toolkit}.{formsBase.Name} CreateCloneInstance() => {created};\n")!);
  }

  /// <summary>The toolkit controls whose <c>OnPaint</c> starts with <c>OnPaintBackground</c>, as Windows Forms paints it first.</summary>
  private static readonly HashSet<string> PaintsBackgroundFirst = new(StringComparer.Ordinal) { "Panel", "Label", "CheckBox", "RadioButton", "GroupBox", "ListView" };

  /// <summary>
  /// An <c>OnPaintBackground</c> override on an owner-drawn base: Windows Forms paints the background before <c>OnPaint</c>,
  /// whether or not <c>OnPaint</c> calls its base. A toolkit panel does so too; the other controls of
  /// <see cref="PaintsBackgroundFirst"/> do it from their own <c>OnPaint</c>; otherwise, or when the class's <c>OnPaint</c> skips its base, the class's <c>OnPaint</c> calls
  /// <c>OnPaintBackground</c> first, and a class with no <c>OnPaint</c> gets one that does. Only the first class of the
  /// project's chain to override <c>OnPaintBackground</c> does it: virtual dispatch reaches the overrides below it.
  /// </summary>
  private ClassDeclarationSyntax PaintBackgroundFirst(ClassDeclarationSyntax original, ClassDeclarationSyntax rewritten) {
    static bool IsPaintOverride(MethodDeclarationSyntax m, string name)
      => m.Identifier.ValueText == name && m.Modifiers.Any(SyntaxKind.OverrideKeyword) && m.ParameterList.Parameters.Count == 1;

    if (original.Members.OfType<MethodDeclarationSyntax>().FirstOrDefault(m => IsPaintOverride(m, "OnPaintBackground")) is not { } background
        || model.GetDeclaredSymbol(original) is not { } type || model.GetDeclaredSymbol(background) is not { } symbol
        || this.OverrideOf(symbol) is not (OverrideKind.Keep, _) || this.ToolkitBase(type) is not { } toolkit)
      return rewritten;
    for (var b = type.BaseType; b is not null && b.Locations.Any(l => l.IsInSource); b = b.BaseType)
      if (b.GetMembers("OnPaintBackground").Any(m => m.IsOverride))
        return rewritten;

    var (routes, panel) = (false, false);
    for (var t = toolkit; t is not null && !routes; t = t.BaseType) {
      routes = PaintsBackgroundFirst.Contains(t.Name) && t.ContainingNamespace?.ToDisplayString() == Toolkit;
      panel = routes && t.Name == "Panel";
    }

    if (panel)
      return rewritten;

    if (rewritten.Members.OfType<MethodDeclarationSyntax>().FirstOrDefault(m => IsPaintOverride(m, "OnPaint")) is { } paint) {
      var callsBase = paint.DescendantNodes().OfType<InvocationExpressionSyntax>()
        .Any(i => i.Expression is MemberAccessExpressionSyntax { Expression: BaseExpressionSyntax, Name.Identifier.ValueText: "OnPaint" });
      if (routes && callsBase)
        return rewritten;

      var argument = paint.ParameterList.Parameters[0].Identifier.ValueText;
      var indent = paint.GetLeadingTrivia().LastOrDefault(t => t.IsKind(SyntaxKind.WhitespaceTrivia)).ToString();
      var step = original.Members.FirstOrDefault()?.GetLeadingTrivia().LastOrDefault(t => t.IsKind(SyntaxKind.WhitespaceTrivia)).ToString() is { } member
        && original.GetLeadingTrivia().LastOrDefault(t => t.IsKind(SyntaxKind.WhitespaceTrivia)).ToString() is var outer && member.Length > outer.Length ? member[outer.Length..] : "  ";
      var first = ParseStatement($"{indent}{step}this.OnPaintBackground({argument});\n");
      MethodDeclarationSyntax painted;
      if (paint.Body is { Statements.Count: > 0 } body)
        painted = paint.WithBody(body.WithStatements(body.Statements.Insert(0, first)));
      else if (paint.Body is { } empty)
        painted = paint.WithBody(empty.WithStatements(SingletonList(first))
          .WithOpenBraceToken(empty.OpenBraceToken.WithTrailingTrivia(LineFeed))
          .WithCloseBraceToken(empty.CloseBraceToken.WithLeadingTrivia(Whitespace(indent))));
      else {
        var expression = ParseStatement($"{indent}{step}{paint.ExpressionBody!.Expression.WithoutTrivia()};\n");
        painted = paint.WithExpressionBody(null).WithSemicolonToken(default)
          .WithBody(Block(first, expression).WithOpenBraceToken(Token(TriviaList(Space), SyntaxKind.OpenBraceToken, TriviaList(LineFeed)))
            .WithCloseBraceToken(Token(TriviaList(Whitespace(indent)), SyntaxKind.CloseBraceToken, paint.SemicolonToken.TrailingTrivia)));
        painted = painted.WithParameterList(painted.ParameterList.WithTrailingTrivia());
      }

      this.Record(background, "OnPaintBackground", "Windows Forms paints the background before OnPaint; the converted OnPaint calls OnPaintBackground first.");
      return rewritten.ReplaceNode(paint, painted);
    }

    if (routes || type.GetMembers("OnPaint").Any(m => m.IsOverride))
      return rewritten;

    _imports.Add(Toolkit);
    var memberIndent = original.Members.FirstOrDefault()?.GetLeadingTrivia().LastOrDefault(t => t.IsKind(SyntaxKind.WhitespaceTrivia)).ToString() ?? "  ";
    var classIndent = original.GetLeadingTrivia().LastOrDefault(t => t.IsKind(SyntaxKind.WhitespaceTrivia)).ToString();
    var inner = memberIndent.Length > classIndent.Length ? memberIndent[classIndent.Length..] : "  ";
    var added = ParseMemberDeclaration(
      $"{memberIndent}protected override void OnPaint(PaintEventArgs e) {{\n{memberIndent}{inner}this.OnPaintBackground(e);\n{memberIndent}{inner}base.OnPaint(e);\n{memberIndent}}}\n")!
      .WithLeadingTrivia(LineFeed, Whitespace(memberIndent));
    this.Record(background, "OnPaintBackground", "Windows Forms paints the background before OnPaint; an OnPaint override calls OnPaintBackground first.");
    return rewritten.AddMembers(added);
  }

  /// <summary><c>SetStyle</c>, <c>UpdateStyles</c>, <c>DoubleBuffered</c> and <c>ResizeRedraw</c> of a project's control: the toolkit's canvas does what they ask for.</summary>
  private bool IsControlStyle(ExpressionStatementSyntax statement) {
    var member = statement.Expression switch {
      InvocationExpressionSyntax invocation => model.GetSymbolInfo(invocation).Symbol,
      AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.SimpleAssignmentExpression } assignment => model.GetSymbolInfo(assignment.Left).Symbol,
      _ => null,
    };
    if (member is not { Name: "SetStyle" or "UpdateStyles" or "DoubleBuffered" or "ResizeRedraw" } || member.ContainingType?.ToDisplayString() != Forms + ".Control")
      return false;
    this.Record(statement, member.Name, "NativeForms has no ControlStyles: an owner-drawn control always paints itself through OnPaint, double-buffered, and repaints when resized.");
    return true;
  }

  /// <summary>Translates the designer attributes of a member onto the ones the NativeForms designer reads.</summary>
  /// <remarks>A class the project selects into a property grid keeps them as written: the <c>[GridEditable]</c>
  /// generator reads <c>System.ComponentModel</c>'s <c>[Category]</c>, <c>[Browsable]</c> and <c>[Description]</c>.</remarks>
  private T DesignerAttributesOf<T>(T original, T visited) where T : MemberDeclarationSyntax {
    if (original.AttributeLists.Count == 0 || this.DescribedForPropertyGrid(original.Parent))
      return visited;

    var leading = visited.GetLeadingTrivia();
    var hasDocumentation = leading.Any(t => t.IsKind(SyntaxKind.SingleLineDocumentationCommentTrivia) || t.IsKind(SyntaxKind.MultiLineDocumentationCommentTrivia));
    var hidden = original.AttributeLists.SelectMany(l => l.Attributes).Any(a => this.AttributeName(a) == "Browsable" && a.ArgumentList?.Arguments is [{ Expression: LiteralExpressionSyntax { RawKind: (int)SyntaxKind.FalseLiteralExpression } }]);
    string? description = null;
    var lists = new List<AttributeListSyntax>();
    var changed = false;
    for (var i = 0; i < original.AttributeLists.Count; ++i) {
      var list = original.AttributeLists[i];
      var kept = new List<AttributeSyntax>();
      for (var j = 0; j < list.Attributes.Count; ++j) {
        var attribute = list.Attributes[j];
        var written = visited.AttributeLists[i].Attributes[j];
        var translated = list.Target is null ? this.DesignerAttribute(attribute, written, hasDocumentation || description is not null, hidden, ref description) : written;
        changed |= translated != written;
        if (translated is not null)
          kept.Add(translated);
      }

      if (kept.Count > 0)
        lists.Add(visited.AttributeLists[i].WithAttributes(SeparatedList(kept)));
    }

    if (!changed)
      return visited;

    var result = (T)visited.WithAttributeLists(List(lists));
    var indent = leading.LastOrDefault(t => t.IsKind(SyntaxKind.WhitespaceTrivia));
    if (description is not null) {
      var summary = ParseLeadingTrivia($"/// <summary>{EscapeXml(description)}</summary>\n");
      leading = leading.AddRange(summary);
      if (indent != default)
        leading = leading.Add(indent);
    }
    return result.WithLeadingTrivia(leading);
  }

  private bool DescribedForPropertyGrid(SyntaxNode? type)
    => this.Described is { Count: > 0 } described && type is BaseTypeDeclarationSyntax declaration
       && model.GetDeclaredSymbol(declaration) is { } symbol && described.Contains(symbol.ToDisplayString());

  private static string EscapeXml(string text) => text.Replace("&", "&amp;", StringComparison.Ordinal).Replace("<", "&lt;", StringComparison.Ordinal).Replace(">", "&gt;", StringComparison.Ordinal);

  /// <summary>The written name of an attribute that is a WinForms designer attribute, without <c>Attribute</c>; <see langword="null"/> for any other.</summary>
  private string? AttributeName(AttributeSyntax attribute) {
    var type = (model.GetSymbolInfo(attribute).Symbol as IMethodSymbol)?.ContainingType ?? model.GetTypeInfo(attribute).Type as INamedTypeSymbol;
    string name;
    if (type is { TypeKind: not TypeKind.Error }) {
      if (type.Locations.Any(l => l.IsInSource) || type.ContainingNamespace?.ToDisplayString() is not ("System.ComponentModel" or "System.Drawing" or Forms))
        return null;
      name = type.Name;
    } else
      name = DesignValue.LastIdentifier(attribute.Name);
    return name.EndsWith("Attribute", StringComparison.Ordinal) ? name[..^"Attribute".Length] : name;
  }

  private AttributeSyntax? DesignerAttribute(AttributeSyntax attribute, AttributeSyntax written, bool documented, bool hidden, ref string? description) {
    var name = this.AttributeName(attribute);
    var arguments = written.ArgumentList?.Arguments ?? default;
    AttributeSyntax As(string target, string reason) {
      this.Record(attribute, name!, reason);
      return written.WithName(ParseName(DesignerAttributes + target));
    }
    AttributeSyntax? Drop(string reason, MigrationOutcome outcome = MigrationOutcome.Adjusted) {
      this.Record(attribute, name!, reason, outcome);
      return null;
    }
    AttributeSyntax Keep(string reason) {
      this.Record(attribute, name!, reason, MigrationOutcome.NeedsAttention);
      return written;
    }

    switch (name) {
      case "Category":
        return As("DesignerCategory", "Use DesignerCategory: the NativeForms designer groups the property grid and the toolbox by it.");
      case "Browsable":
        return As("DesignerBrowsable", "Use DesignerBrowsable: the NativeForms designer lists only browsable members.");
      case "DefaultEvent":
        return As("DesignerDefaultEvent", "Use DesignerDefaultEvent: a double-click in the NativeForms designer opens that event.");
      case "DefaultValue" when arguments.Count == 1:
        return As("DesignerDefault", "Use DesignerDefault: the NativeForms designer does not write a property at that value.");
      case "DefaultValue":
        return Drop("The NativeForms designer takes the value a new instance has as the default; a value given as type and text has no attribute form.");
      case "ToolboxItem" when arguments is [{ Expression: LiteralExpressionSyntax { RawKind: (int)SyntaxKind.FalseLiteralExpression } }]:
        return As("DesignerBrowsable", "Use DesignerBrowsable(false): the NativeForms toolbox leaves the type out.");
      case "ToolboxItem":
        return Drop("The NativeForms toolbox lists every public control of the project with a parameterless constructor.");
      case "ToolboxBitmap":
        return Drop("The NativeForms toolbox picks the icon named by DesignerIcon, the type's name by default; add one to choose another.");
      case "DesignerSerializationVisibility" when arguments is [{ Expression: var visibility }] && DesignValue.LastIdentifier(visibility) == "Hidden" && !hidden:
        return As("DesignerBrowsable", "The NativeForms designer writes every browsable property; DesignerBrowsable(false) keeps a run-time property out of the designer file.")
          .WithArgumentList(ParseAttributeArgumentList("(false)"));
      case "DesignerSerializationVisibility":
        return Drop("The NativeForms designer writes every browsable property that differs from its default, and collections by their items.");
      case "Description" when arguments is [{ Expression: LiteralExpressionSyntax { RawKind: (int)SyntaxKind.StringLiteralExpression } text }]:
        if (!documented)
          description = (string)text.Token.Value!;
        return Drop(documented
          ? "The NativeForms designer shows the XML documentation summary, which the member already has."
          : "The NativeForms designer shows the XML documentation summary; the description became the summary.");
      case "DefaultProperty":
        return Drop("The NativeForms property grid has no preselected property.");
      case "DesignerCategory":
        return Drop("Only Visual Studio reads it, to choose between its designer and its code editor.");
      case "Designer":
        return Drop("The NativeForms designer does not load custom designers; it designs the control as its toolkit base.", MigrationOutcome.NeedsAttention);
      case "Editor":
        return Drop("The NativeForms property grid does not load custom editors; it edits the value as text or with its own editors.", MigrationOutcome.NeedsAttention);
      case "TypeConverter":
        return Keep("Kept for run-time conversions. The NativeForms property grid converts values itself and does not run type converters.");
      case "Localizable" when arguments is [{ Expression: LiteralExpressionSyntax { RawKind: (int)SyntaxKind.TrueLiteralExpression } }]:
        return Keep("Kept. The NativeForms designer writes culture values for the toolkit's text properties only (docs/designer.md, Localization).");
      default:
        return written;
    }
  }
}
