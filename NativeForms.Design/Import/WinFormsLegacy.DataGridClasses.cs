using System.Collections.Frozen;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Hawkynt.NativeForms.Design;

// Classes deriving from DataGrid, and the grids code sets up itself (#1124).
internal static partial class WinFormsLegacy {
  private const string NoCaption = "A DataGridView has no caption; put a Label above the grid.";
  private const string OneTable = "DataGridView shows one table and does not navigate to related rows.";
  private const string Painted = "DataGridView draws and edits its cells itself; handle CellBeginEdit, CellPainting or EditingControlShowing.";
  private const string Scrolled = "DataGridView scrolls itself; use its ScrollBars, FirstDisplayedScrollingRowIndex and Scroll.";

  /// <summary>Members of a DataGrid that only InitializeComponent's rules can restructure, or that DataGridView has nothing for, and what to do in code.</summary>
  private static readonly FrozenDictionary<string, string> GridLosses = new Dictionary<string, string>(StringComparer.Ordinal) {
    ["CaptionText"] = NoCaption, ["CaptionVisible"] = NoCaption, ["CaptionBackColor"] = NoCaption, ["CaptionForeColor"] = NoCaption, ["CaptionFont"] = NoCaption,
    ["CaptionVisibleChanged"] = NoCaption,
    ["AllowSorting"] = "Set the SortMode of each column.",
    ["PreferredColumnWidth"] = "Set the Width of each column.",
    ["TableStyles"] = "Only a table style InitializeComponent sets up, or a new one held in a local variable of the method that adds it, is folded into the grid. Set its settings on the grid and add its column styles to Columns.",
    ["VertScrollBar"] = Scrolled, ["HorizScrollBar"] = Scrolled, ["GridHScrolled"] = Scrolled, ["GridVScrolled"] = Scrolled,
    ["ListManager"] = "DataGridView has no CurrencyManager; use SelectedRowIndex, or the Position of a BindingSource as the DataSource.",
    ["ColumnStartedEditing"] = Painted, ["CreateGridColumn"] = Painted,
    ["Expand"] = OneTable, ["Collapse"] = OneTable, ["IsExpanded"] = OneTable, ["NavigateTo"] = OneTable, ["NavigateBack"] = OneTable,
    ["Navigate"] = OneTable, ["BackButtonClick"] = OneTable, ["ShowParentDetailsButtonClick"] = OneTable,
  }.ToFrozenDictionary(StringComparer.Ordinal);

  /// <summary>Overridable DataGrid members no DataGridView member stands for, and why.</summary>
  private static readonly FrozenDictionary<string, string> GridOverrides = new Dictionary<string, string>(StringComparer.Ordinal) {
    ["OnNavigate"] = OneTable, ["OnBackButtonClicked"] = OneTable, ["OnShowParentDetailsButtonClicked"] = OneTable, ["OnAllowNavigationChanged"] = OneTable,
    ["OnParentRowsLabelStyleChanged"] = OneTable, ["OnParentRowsVisibleChanged"] = OneTable,
    ["OnCaptionVisibleChanged"] = NoCaption, ["OnFlatModeChanged"] = "DataGridView is drawn flat, in the theme, and has no FlatMode.",
    ["ColumnStartedEditing"] = Painted, ["CreateGridColumn"] = Painted,
    ["GridHScrolled"] = Scrolled, ["GridVScrolled"] = Scrolled,
    ["ProcessGridKey"] = "Override OnKeyDown, which gets every key the grid does.",
  }.ToFrozenDictionary(StringComparer.Ordinal);

  /// <summary>Whether a class deriving from a kind has the members it inherits translated, with and without <c>this</c>.</summary>
  private static bool IsInheritable(Kind kind) => IsStrip(kind) || kind == Kind.DataGrid;

  private static bool IsColumn(Kind kind) => kind is Kind.ColumnStyle or Kind.TextColumn or Kind.BoolColumn;

  private sealed partial class Rewriter {
    /// <summary>The new table styles of the block visited that are added to a grid, which stand for the grid itself: variable → grid.</summary>
    private Dictionary<string, string> _styles = new(StringComparer.Ordinal);

    /// <summary>
    /// The table styles a block creates and adds to a grid (<c>var style = new DataGridTableStyle(); …;
    /// this.TableStyles.Add(style);</c>), where it is the grid's only one there.
    /// </summary>
    private Dictionary<string, string> StylesOf(BlockSyntax block) {
      var added = block.Statements.Select(Expression).OfType<InvocationExpressionSyntax>()
        .Select(i => i is { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Add" or "AddRange", Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "TableStyles", Expression: var grid } }, ArgumentList.Arguments: [var only] }
          && this.KindOf(grid) == Kind.DataGrid && (grid is ThisExpressionSyntax || _class?.FieldOf(grid) is not null && !this.Shadowed(grid)) ? (Grid: grid.WithoutTrivia().ToString(), Style: Elements(only.Expression) is { } items ? items.ToList() : [only.Expression]) : default)
        .Where(a => a.Grid is not null).GroupBy(a => a.Grid, StringComparer.Ordinal).Where(g => g.Sum(a => a.Style.Count) == 1).ToList();
      if (added.Count == 0)
        return _styles;

      var styles = new Dictionary<string, string>(_styles, StringComparer.Ordinal);
      foreach (var group in added)
        if (group.Single(a => a.Style.Count == 1).Style[0] is IdentifierNameSyntax { Identifier.ValueText: var name }
            && block.Statements.OfType<LocalDeclarationStatementSyntax>().Any(l => l.Declaration.Variables is [{ Initializer.Value: ObjectCreationExpressionSyntax { ArgumentList: null or { Arguments.Count: 0 } } created } variable]
              && variable.Identifier.ValueText == name && project.TypeKind(created.Type, _usesForms) == Kind.TableStyle))
          styles[name] = group.Key;
      return styles;
    }

    /// <summary>The declaration of a table style that stands for its grid, <c>var style = this;</c>, and what its initializer sets as statements.</summary>
    private IEnumerable<StatementSyntax>? StyleDeclaration(StatementSyntax statement) {
      if (statement is not LocalDeclarationStatementSyntax { Declaration.Variables: [{ Initializer.Value: ObjectCreationExpressionSyntax created } variable] } local
          || !_styles.TryGetValue(variable.Identifier.ValueText, out var grid) || project.TypeKind(created.Type, _usesForms) != Kind.TableStyle)
        return null;
      _line = statement.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
      var name = variable.Identifier.ValueText;
      this.Record(statement, name, $"The table style is folded into {grid}.");
      var indent = Indent(statement);
      return [
        local.ReplaceNode(created, ParseExpression(grid)).WithTrailingTrivia(LineFeed),
        .. (created.Initializer?.Expressions.OfType<AssignmentExpressionSyntax>() ?? [])
          .SelectMany(a => a.Right is InitializerExpressionSyntax items ? items.Expressions.Select(i => $"{name}.{a.Left}.Add({i.WithoutTrivia()});") : [$"{name}.{a.WithoutTrivia()};"])
          .Select(s => ParseStatement(s).WithLeadingTrivia(indent).WithTrailingTrivia(LineFeed)),
      ];
    }

    /// <summary>
    /// The member of a removed grid a statement sets, subscribes to or calls that has no counterpart; with it, why, and
    /// whether that only leaves out what a DataGridView does anyway.
    /// </summary>
    private (string Item, string Reason, bool Harmless)? Lost(ExpressionSyntax? expression) {
      var target = expression switch {
        AssignmentExpressionSyntax assignment => assignment.Left,
        InvocationExpressionSyntax call => call.Expression,
        _ => null,
      };
      for (; target is MemberAccessExpressionSyntax access; target = access.Expression) {
        var name = access.Name.Identifier.ValueText;
        var kind = this.OwnerKind(access);
        if (kind == Kind.TableStyle && Name(access.Expression) is { } style && _styles.ContainsKey(style) && name == "MappingName")
          return ("DataGridTableStyle.MappingName", "The grid has this one table style, which applies whatever it shows.", true);
        if (kind is not (Kind.DataGrid or Kind.TableStyle) || _class is { } model && model.FieldOf(access.Expression) is { } field && model.Redirects.ContainsKey((field, name)))
          continue;
        if (name == "TableStyles" && expression is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: var called }, ArgumentList.Arguments: var arguments }
            && (called == "Clear" || arguments is [{ Expression: var added }] && (Elements(added)?.SingleOrDefault() ?? added) is IdentifierNameSyntax { Identifier.ValueText: var held } && _styles.ContainsKey(held)))
          return ("DataGrid.TableStyles." + called, "The table style is folded into the grid.", true);
        if (GridLosses.TryGetValue(name, out var reason))
          return ($"{Source(kind)}.{name}", reason, false);
        var map = expression is InvocationExpressionSyntax && access == ((InvocationExpressionSyntax)expression).Expression ? Mapping.FindMethod(Source(kind), name) : Mapping.FindProperty(Source(kind), name) ?? Mapping.FindEvent(Source(kind), name);
        if (map is { Kind: WinFormsMemberKind.Drop })
          return ($"{Source(kind)}.{name}", map.Note ?? "DataGridView has no such setting.", expression is AssignmentExpressionSyntax || name is "ResetLinkColor" or "ResetLinkHoverColor" or "SubObjectsSiteChange");
      }
      return null;

      static string? Name(ExpressionSyntax expression) => (expression as IdentifierNameSyntax)?.Identifier.ValueText;
    }

    /// <summary>
    /// A statement on a removed grid that has no counterpart: left out where nothing is lost and in InitializeComponent,
    /// else kept under <c>#if WINFORMS_ORIGINAL</c>. <see langword="null"/> for any other statement.
    /// </summary>
    private IReadOnlyList<StatementSyntax>? Lose(StatementSyntax statement) {
      if (this.Lost(Expression(statement)) is not var (item, reason, harmless))
        return null;
      if (!harmless && !_designer)
        project.KeepGrids(item[(item.LastIndexOf('.') + 1)..]);
      this.Record(statement, item, (harmless || _designer ? "Left out: " : $"Statement kept under #if {WinFormsFallbacks.OriginalSymbol}: ") + reason, harmless ? MigrationOutcome.Adjusted : MigrationOutcome.NeedsAttention);
      return harmless || _designer ? [] : [(StatementSyntax)Guarded(statement)];
    }

    /// <summary>A statement or member between <c>#if WINFORMS_ORIGINAL</c> and <c>#endif</c>.</summary>
    private static SyntaxNode Guarded(SyntaxNode node) {
      var leading = node.GetLeadingTrivia();
      var startsLine = leading.Any(SyntaxKind.EndOfLineTrivia) || node.GetFirstToken().GetPreviousToken() is var previous && (previous.RawKind == 0 || previous.TrailingTrivia.Any(SyntaxKind.EndOfLineTrivia));
      var last = node.GetTrailingTrivia().ToFullString().TrimEnd();
      return node.WithLeadingTrivia(leading.AddRange(ParseLeadingTrivia((startsLine ? "" : "\n") + (startsLine && leading.LastOrDefault().IsKind(SyntaxKind.WhitespaceTrivia) ? "\n" : "") + $"#if {WinFormsFallbacks.OriginalSymbol}\n")))
        .WithTrailingTrivia(ParseLeadingTrivia(last + "\n#endif\n"));
    }

    /// <summary>An override of a DataGrid member nothing on DataGridView stands for, kept as it is for reference; <see langword="null"/> for any other member.</summary>
    private SyntaxNode? LostOverride(MethodDeclarationSyntax node) {
      if (!node.Modifiers.Any(SyntaxKind.OverrideKeyword) || project.BaseKind(_class) != Kind.DataGrid || !GridOverrides.TryGetValue(node.Identifier.ValueText, out var reason))
        return null;
      project.KeepGrids(node.Identifier.ValueText);
      this.Record(node, node.Identifier.ValueText, $"Override kept under #if {WinFormsFallbacks.OriginalSymbol}: {reason}", MigrationOutcome.NeedsAttention);
      return Guarded(node);
    }
  }
}
