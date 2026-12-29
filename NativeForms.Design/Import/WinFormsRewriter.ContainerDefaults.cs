using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Hawkynt.NativeForms.Design;

// A converted container lays its children out as Windows Forms does: a table keeps its cells (#1083), and children keep the
// margins they start with there (#1139). A container says so where it is created, so children, styles and visibility that
// code changes later follow the same rules. Of a plain container only the auto-size counts margins: it says so there.
internal sealed partial class WinFormsRewriter {
  private const string TableCellsReason = "Keep the cells of Windows Forms: a child keeps its own size unless it is anchored or docked, a hidden one takes no cell, and a track without a style is auto-sized.";
  private const string SpacingReason = "Keep the spacing of Windows Forms: a child without a Margin has the one it starts with there, 3 on every side for most.";
  private const string MarginReason = "Reads 0 where no Margin was assigned, unless the container is a table or has ChildSpacing = ContainerSpacing.WindowsForms, as converted flow panels, group boxes and auto-sized containers have. Windows Forms starts most controls with 3.";
  private const string WindowsFormsSpacing = $"global::{Toolkit}.ContainerSpacing.WindowsForms";
  private const string SpacingOverride = $"global::{Toolkit}.ContainerSpacing DefaultChildSpacing";

  private const string StripSpacingReason = "Keep the spacing of Windows Forms: an item without a Margin has the one it starts with there, and the row is as high as there.";
  private const string StripPaddingReason = "Keep the padding a strip starts with in Windows Forms.";
  private const string PaddingOverride = $"global::{Toolkit}.Padding DefaultPadding";

  /// <summary>What containers of a Windows Forms class start with there and not in the toolkit.</summary>
  /// <param name="Type">The Windows Forms class.</param>
  /// <param name="Member">The member to set.</param>
  /// <param name="Value">Its value.</param>
  /// <param name="Override">The type and name of the member a derived class overrides instead.</param>
  /// <param name="Reason">What the report says.</param>
  /// <param name="InDesigner">Whether the designer's statements get it here; <see cref="WinFormsDefaults"/> writes the others there.</param>
  private sealed record ContainerDefault(string Type, string Member, string Value, string Override, string Reason, bool InDesigner = true);

  private static readonly ContainerDefault[] _containerDefaults = [
    new(Forms + ".TableLayoutPanel", "CellLayout", $"global::{Toolkit}.TableLayoutPanelCellLayout.WindowsForms", $"global::{Toolkit}.TableLayoutPanelCellLayout DefaultCellLayout", TableCellsReason),
    new(Forms + ".FlowLayoutPanel", "ChildSpacing", WindowsFormsSpacing, SpacingOverride, SpacingReason),
    new(Forms + ".GroupBox", "ChildSpacing", WindowsFormsSpacing, SpacingOverride, SpacingReason),
    new(Forms + ".GroupBox", "Padding", $"new global::{Toolkit}.Padding(3)", PaddingOverride, "Keep the padding of 3 a group box starts with in Windows Forms.", InDesigner: false),
    ..Strip("ToolStrip", "0, 0, 1, 0"),
    Grip("ToolStrip"),
    ..Strip("BindingNavigator", "0, 0, 1, 0"),
    Grip("BindingNavigator"),
    ..Strip("MenuStrip", "6, 2, 0, 2"),
    ..Strip("StatusStrip", "1, 0, 14, 0"),
  ];

  private static ContainerDefault[] Strip(string type, string padding) => [
    new($"{Forms}.{type}", "ChildSpacing", WindowsFormsSpacing, SpacingOverride, StripSpacingReason),
    new($"{Forms}.{type}", "Padding", $"new global::{Toolkit}.Padding({padding})", PaddingOverride, StripPaddingReason, InDesigner: false),
  ];

  private static ContainerDefault Grip(string type) => new($"{Forms}.{type}", "GripStyle", $"global::{Toolkit}.ToolStripGripStyle.Visible",
    $"global::{Toolkit}.ToolStripGripStyle DefaultGripStyle", "Show the grip a tool strip starts with in Windows Forms; its items start behind it.", InDesigner: false);

  /// <summary>The strips that were a <c>MainMenu</c>, <c>ToolBar</c> or <c>StatusBar</c>, by <see cref="StripKey"/>: those had
  /// other metrics than the strips of Windows Forms and keep the toolkit's.</summary>
  internal IReadOnlySet<string> RemovedBars { get; init; } = new HashSet<string>();

  /// <summary>The removed bars a source creates or derives from.</summary>
  internal static HashSet<string> RemovedBarsOf(string code, CSharpParseOptions? options) {
    var keys = new HashSet<string>(StringComparer.Ordinal);
    if (!code.Contains("MainMenu", StringComparison.Ordinal) && !code.Contains("ToolBar", StringComparison.Ordinal) && !code.Contains("StatusBar", StringComparison.Ordinal))
      return keys;

    foreach (var node in CSharpSyntaxTree.ParseText(code, options).GetRoot().DescendantNodes())
      if (node switch {
        ObjectCreationExpressionSyntax creation => creation.Type,
        ImplicitObjectCreationExpressionSyntax { Parent.Parent.Parent: VariableDeclarationSyntax declaration } => declaration.Type,
        ClassDeclarationSyntax { BaseList.Types: [var first, ..] } => first.Type,
        _ => null,
      } is { } type && Simple(type.ToString()) is "MainMenu" or "ToolBar" or "StatusBar")
        keys.Add(StripKey(node));

    return keys;
  }

  /// <summary>What names a created strip across the conversion of the removed bars: its variable, else the member that creates it.</summary>
  private static string StripKey(SyntaxNode node) => node switch {
    ClassDeclarationSyntax type => type.Identifier.ValueText,
    { Parent: AssignmentExpressionSyntax { Left: var left } } => Simple(left.ToString()),
    { Parent: EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax variable } } => variable.Identifier.ValueText,
    { Parent: EqualsValueClauseSyntax { Parent: PropertyDeclarationSyntax property } } => property.Identifier.ValueText,
    _ => "in " + (node.FirstAncestorOrSelf<MethodDeclarationSyntax>()?.Identifier.ValueText ?? node.FirstAncestorOrSelf<TypeDeclarationSyntax>()?.Identifier.ValueText),
  };

  /// <summary>The defaults of what <paramref name="node"/> creates or derives from, none for a removed bar.</summary>
  private IEnumerable<ContainerDefault> DefaultsOf(string? type, SyntaxNode node)
    => type is null || RemovedBars.Count > 0 && type.EndsWith("Strip", StringComparison.Ordinal) && RemovedBars.Contains(StripKey(node)) ? [] : _containerDefaults.Where(d => d.Type == type);

  /// <summary>The assignments after a statement that creates a container in the designer, or that auto-sizes one anywhere.</summary>
  private IEnumerable<StatementSyntax> ContainerStatements(StatementSyntax statement) {
    var indent = statement.GetLeadingTrivia().LastOrDefault(t => t.IsKind(SyntaxKind.WhitespaceTrivia));
    if (statement is ExpressionStatementSyntax { Expression: AssignmentExpressionSyntax assignment } && this.AutoSizes(assignment)) {
      this.Record(statement, assignment.Left.ToString(), SpacingReason);
      var receiver = assignment.Left is MemberAccessExpressionSyntax access ? ((ExpressionSyntax)this.Visit(access.Expression)!).WithoutTrivia() + "." : "";
      return [ParseStatement($"{receiver}ChildSpacing = {WindowsFormsSpacing};\n").WithLeadingTrivia(indent)];
    }

    if (!_initializing || CreatedBy(statement) is not { Target: var target, Creation: var creation })
      return [];

    var type = model.GetTypeInfo(creation).Type?.ToDisplayString();
    var defaults = this.DefaultsOf(type, creation).Where(d => d.InDesigner).ToArray();
    foreach (var item in defaults)
      this.Record(statement, Simple(item.Type), item.Reason);
    return defaults.Select(d => ParseStatement($"{target}.{d.Member} = {d.Value};\n").WithLeadingTrivia(indent));
  }

  private static (string Target, BaseObjectCreationExpressionSyntax Creation)? CreatedBy(StatementSyntax? statement) => statement switch {
    ExpressionStatementSyntax { Expression: AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.SimpleAssignmentExpression, Left: var left, Right: BaseObjectCreationExpressionSyntax right } }
      => (left.ToString(), right),
    LocalDeclarationStatementSyntax { Declaration.Variables: [{ Initializer.Value: BaseObjectCreationExpressionSyntax value } variable] } => (variable.Identifier.ValueText, value),
    _ => null,
  };

  /// <summary>The container created in code, with the members in its initializer.</summary>
  private BaseObjectCreationExpressionSyntax ContainerDefaults(BaseObjectCreationExpressionSyntax original, BaseObjectCreationExpressionSyntax result, string? source) {
    var own = _initializing && CreatedBy(original.FirstAncestorOrSelf<StatementSyntax>()) is { Creation: var assigned } && assigned == original;
    var set = original.Initializer?.Expressions.OfType<AssignmentExpressionSyntax>().ToArray() ?? [];
    var members = new List<string>();
    foreach (var item in this.DefaultsOf(source, original))
      if (!own && !set.Any(a => a.Left.ToString() == item.Member)) {
        this.Record(original, Simple(item.Type), item.Reason);
        members.Add($"{item.Member} = {item.Value}");
      }
    if (set.FirstOrDefault(this.AutoSizes) is { } sized) {
      this.Record(sized, "AutoSize", SpacingReason);
      members.Add($"ChildSpacing = {WindowsFormsSpacing}");
    }

    return members.Count == 0 ? result : WithMembers(result, [.. members]);
  }

  /// <summary>Whether this turns the auto-size of a panel, user control or form on: the containers without a default of their own.</summary>
  private bool AutoSizes(AssignmentExpressionSyntax assignment) {
    if (!assignment.IsKind(SyntaxKind.SimpleAssignmentExpression) || assignment.Right.IsKind(SyntaxKind.FalseLiteralExpression)
        || assignment.Left is not (IdentifierNameSyntax { Identifier.ValueText: "AutoSize" } or MemberAccessExpressionSyntax { Name.Identifier.ValueText: "AutoSize" })
        || model.GetSymbolInfo(assignment.Left).Symbol is not IPropertySymbol property || !IsFormsProperty(property))
      return false;

    var receiver = assignment switch {
      { Left: MemberAccessExpressionSyntax access } => IsPlain(access.Expression) ? model.GetTypeInfo(access.Expression).Type : null,
      { Parent: InitializerExpressionSyntax { Parent: BaseObjectCreationExpressionSyntax creation } } => model.GetTypeInfo(creation).Type,
      _ => assignment.FirstAncestorOrSelf<ClassDeclarationSyntax>() is { } owner ? model.GetDeclaredSymbol(owner) : null,
    };
    return (Derives(receiver, Forms + ".Panel") || Derives(receiver, Forms + ".UserControl") || Derives(receiver, Forms + ".Form"))
      && !_containerDefaults.Any(d => Derives(receiver, d.Type));
  }

  /// <summary>A class deriving from such a container starts with the defaults wherever it is created.</summary>
  private ClassDeclarationSyntax ContainerDefaults(ClassDeclarationSyntax original, ClassDeclarationSyntax rewritten) {
    if (model.GetDeclaredSymbol(original) is not { } type || original.BaseList is null
        || type.DeclaringSyntaxReferences.Select(r => r.GetSyntax()).OfType<ClassDeclarationSyntax>().First(c => c.BaseList is not null) != original)
      return rewritten;

    var source = type.BaseType?.ToDisplayString();
    var defaults = this.DefaultsOf(source, original).Where(d => type.GetMembers(d.Override[(d.Override.LastIndexOf(' ') + 1)..]).IsEmpty).ToArray();
    if (defaults.Length == 0)
      return rewritten;

    var outer = original.GetLeadingTrivia().LastOrDefault(t => t.IsKind(SyntaxKind.WhitespaceTrivia)).ToString();
    var indent = original.Members.FirstOrDefault()?.GetLeadingTrivia().LastOrDefault(t => t.IsKind(SyntaxKind.WhitespaceTrivia)).ToString() ?? outer + "  ";
    var members = new List<MemberDeclarationSyntax>();
    foreach (var item in defaults) {
      this.Record(original, type.Name, item.Reason);
      members.Add(ParseMemberDeclaration($"protected override {item.Override} => {item.Value};")!
        .WithLeadingTrivia(Whitespace(indent)).WithTrailingTrivia(LineFeed));
    }

    if (!rewritten.OpenBraceToken.TrailingTrivia.Any(SyntaxKind.EndOfLineTrivia))
      rewritten = rewritten.WithOpenBraceToken(rewritten.OpenBraceToken.WithTrailingTrivia(LineFeed));
    if (rewritten.Members.Count == 0 && rewritten.CloseBraceToken.LeadingTrivia.Count == 0)
      rewritten = rewritten.WithCloseBraceToken(rewritten.CloseBraceToken.WithLeadingTrivia(Whitespace(outer)));
    return rewritten.WithMembers(rewritten.Members.InsertRange(0, members));
  }

  /// <summary>Reports a read of a control's <c>Margin</c>: outside the containers above it answers the toolkit's default.</summary>
  private void MarginRead(ExpressionSyntax node, string name) {
    if (name == "Margin" && model.GetSymbolInfo(node).Symbol is IPropertySymbol { ContainingType: var owner } && owner.ToDisplayString() == Forms + ".Control")
      this.Record(node, "Control.Margin", MarginReason);
  }
}
