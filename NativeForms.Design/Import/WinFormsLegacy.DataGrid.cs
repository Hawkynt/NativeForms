using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Hawkynt.NativeForms.Design;

internal static partial class WinFormsLegacy {
  /// <summary>The height of a DataGrid's caption, which becomes a Label above the grid.</summary>
  internal const int CaptionHeight = 18;

  /// <summary>The width DataGrid gives a column that sets none (PreferredColumnWidth).</summary>
  private const int ColumnWidth = 75;

  private sealed partial class ClassModel {
    /// <summary>The table style folded into each grid: style → grid.</summary>
    public readonly Dictionary<string, string> Folded = new(StringComparer.Ordinal);

    /// <summary>The caption label of each grid.</summary>
    public readonly Dictionary<string, string> Captions = new(StringComparer.Ordinal);

    private void AnalyzeGrids(Project project) {
      foreach (var (grid, _) in this.Fields.Where(f => f.Value == Kind.DataGrid).ToList()) {
        var styles = this.ChildrenOf(grid).Where(s => this.KindOfField(s) == Kind.TableStyle).ToList();
        var member = Text(this.Value(grid, "DataMember")) ?? "";
        var chosen = styles.FirstOrDefault(s => string.Equals(Text(this.Value(s, "MappingName")), member, StringComparison.OrdinalIgnoreCase)) ?? styles.FirstOrDefault();
        foreach (var style in styles) {
          this.Removed.Add(style);
          if (style != chosen) {
            project.KeepGrids("TableStyles for several tables");
            this.Report(project, style, MigrationOutcome.NeedsAttention, $"Only one table style applies to a DataGridView; {style} (for \"{Text(this.Value(style, "MappingName"))}\") is left out.");
          }
        }
        if (chosen is not null) {
          this.Folded[chosen] = grid;
          foreach (var column in this.ChildrenOf(chosen))
            this.FieldTypes[column] = this.KindOfField(column) == Kind.BoolColumn ? "DataGridViewCheckBoxColumn" : "DataGridViewTextBoxColumn";
          foreach (var column in this.ChildrenOf(chosen).Where(c => this.KindOfField(c) == Kind.None))
            this.Report(project, column, MigrationOutcome.NeedsAttention, $"{column} is a column style of its own type; it becomes a text column. Set its ValueSelector.");
        }

        var caption = this.Fresh(grid + "Caption");
        this.Captions[grid] = caption;
        this.NewFields.Add((caption, "Label", grid));
        foreach (var (from, to) in (ReadOnlySpan<(string, string)>)[("CaptionText", "Text"), ("CaptionVisible", "Visible"), ("CaptionBackColor", "BackColor"), ("CaptionForeColor", "ForeColor"), ("CaptionFont", "Font"), ("CaptionVisibleChanged", "VisibleChanged")])
          this.Redirects[(grid, from)] = (caption, to);
      }
    }

    private void Report(Project project, string field, MigrationOutcome outcome, string reason) {
      var line = this.Initialize!.Body!.Statements.FirstOrDefault(s => s.DescendantNodes().OfType<IdentifierNameSyntax>().Any(i => i.Identifier.ValueText == field)) ?? (SyntaxNode)this.Initialize;
      project.Report.Add(new(this.Initialize.SyntaxTree.FilePath, line.GetLocation().GetLineSpan().StartLinePosition.Line + 1, field, outcome, reason));
    }

    /// <summary>A setting of the grid, its table style or the default.</summary>
    public ExpressionSyntax? GridValue(string grid, string member)
      => this.Folded.FirstOrDefault(f => f.Value == grid).Key is { } style && this.Value(style, member) is { } own ? own : this.Value(grid, member);
  }

  /// <summary>The protected members of DataGrid a class deriving from it calls, and the DataGridView members they are (#762).</summary>
  private static readonly Dictionary<string, string> GridCalls = new(StringComparer.Ordinal) {
    ["CancelEditing"] = "CancelEdit",
    ["ResetSelection"] = "ClearSelection",
    ["RowHeaderClick"] = "RowHeaderMouseClick",
  };

  /// <summary>A DataMember like <c>Customers.Orders</c>, the rows of another list's current one: only the kept grid follows that list.</summary>
  private const string Relation = "a relation as the DataMember";

  /// <summary>The DataGrid types the compatibility package serves (#762); a file naming one needs it.</summary>
  private static readonly HashSet<string> GridCompatTypes = new(StringComparer.Ordinal) { "DataGridCell", "DataGridLineStyle", "DataGridParentRowsLabelStyle" };

  private sealed partial class Rewriter {
    /// <summary>
    /// <c>grid[row, column]</c> is the value of the cell at <c>[column, row]</c>, <c>grid[cell]</c> that of the
    /// DataGridCell, and <c>grid.TableStyles[i]</c> the grid itself, which its table style is folded into (#762).
    /// </summary>
    private ExpressionSyntax? GridElement(ElementAccessExpressionSyntax node) {
      switch (node) {
        case { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "TableStyles" } styles } when this.KindOf(styles.Expression) == Kind.DataGrid:
          this.Record(node, "DataGrid.TableStyles[index]", "The table style is folded into the grid, so it is the grid.");
          return ((ExpressionSyntax)this.Visit(styles.Expression)!).WithTriviaFrom(node);
        case { ArgumentList.Arguments: [var row, var column] } when this.KindOf(node.Expression) == Kind.DataGrid:
          this.Record(node, "DataGrid[row, column]", "The value of the cell at [column, row].");
          return ParseExpression($"{this.Visit(node.Expression)}[{this.Visit(column.Expression)}, {this.Visit(row.Expression)}].Value").WithTriviaFrom(node);
        case { ArgumentList.Arguments: [var cell] } when this.KindOf(node.Expression) == Kind.DataGrid:
          var at = this.Visit(cell.Expression)!.ToString();
          this.Record(node, "DataGrid[cell]", "The value of the cell at the DataGridCell's column and row.");
          return ParseExpression($"{this.Visit(node.Expression)}[({at}).ColumnNumber, ({at}).RowNumber].Value").WithTriviaFrom(node);
        default:
          return null;
      }
    }

    /// <summary>A reference to a table style folded into a grid, which is the grid (#762).</summary>
    private ExpressionSyntax? FoldedStyle(ExpressionSyntax node) {
      if (_class is not { } model || model.FieldOf(node) is not { } field || !model.Folded.TryGetValue(field, out var grid) || this.Shadowed(node)
          || node.Parent is AssignmentExpressionSyntax { Left: var left } && left == node || node.Parent is MemberAccessExpressionSyntax { Name: var member } && member == node)
        return null;
      this.Record(node, field, $"The table style is folded into {grid}.");
      return ParseExpression($"this.{grid}").WithTriviaFrom(node);
    }

    /// <summary>
    /// A protected DataGrid member a class deriving from it calls or subscribes to on itself, renamed to its DataGridView member
    /// (<c>CancelEditing</c> is <c>CancelEdit</c>), or <see langword="null"/> (#762).
    /// </summary>
    private string? GridCall(SimpleNameSyntax name, SyntaxNode call) {
      if (call.Parent switch {
            InvocationExpressionSyntax invocation => invocation.Expression != call,
            AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.AddAssignmentExpression or (int)SyntaxKind.SubtractAssignmentExpression } subscription => subscription.Left != call,
            _ => true,
          } || !GridCalls.TryGetValue(name.Identifier.ValueText, out var target)
          || project.BaseKind(_class) != Kind.DataGrid)
        return null;
      this.Record(call, "DataGrid." + name.Identifier.ValueText, $"Calls {target}, DataGridView's counterpart.");
      return target;
    }

    /// <summary>
    /// <c>DataGrid.HitTestInfo</c> and <c>DataGrid.HitTestType</c> written in code, as DataGridView's hit-test info and
    /// parts: <c>None</c>, <c>Cell</c>, <c>ColumnHeader</c> and <c>RowHeader</c> keep their names; the caption, the
    /// parent rows and the dividers are no part of a DataGridView and stay reported (#762).
    /// </summary>
    private ExpressionSyntax? HitTestNested(MemberAccessExpressionSyntax node) {
      if (this.GridNested(node) is { } type)
        return ParseExpression("global::" + Successors[type]).WithTriviaFrom(node);
      if (this.GridNested(node.Expression) != "DataGrid.HitTestType")
        return null;
      var part = node.Name.Identifier.ValueText;
      if (part is "None" or "Cell" or "ColumnHeader" or "RowHeader")
        return ParseExpression($"global::{Successors["DataGrid.HitTestType"]}.{part}").WithTriviaFrom(node);
      project.KeepGrids("HitTestType." + part);
      this.Record(node, "DataGrid.HitTestType." + part, "A DataGridView has no such part: the caption is a Label of its own, there are no parent rows, and a divider is in its header.", MigrationOutcome.NeedsAttention);
      return null;
    }

    /// <summary>The nested DataGrid type an expression names (<c>DataGrid.HitTestType</c>, qualified or not), or <see langword="null"/>.</summary>
    private string? GridNested(ExpressionSyntax expression) {
      var written = expression.ToString().Replace("global::", "", StringComparison.Ordinal);
      if (written.StartsWith(Forms, StringComparison.Ordinal))
        written = written[Forms.Length..];
      else if (!_usesForms || project.Declared.Contains("DataGrid"))
        return null;
      return written is "DataGrid.HitTestInfo" or "DataGrid.HitTestType" ? written : null;
    }

    private IEnumerable<string>? DesignerGrid(StatementSyntax statement, ClassModel model, string field, string member, AssignmentExpressionSyntax? assignment) {
      var value = assignment is { RawKind: (int)SyntaxKind.SimpleAssignmentExpression } ? assignment.Right : null;

      if (member is "Controls.Add" or "Controls.AddRange" && statement is ExpressionStatementSyntax { Expression: InvocationExpressionSyntax invocation }) {
        var captions = invocation.ArgumentList.Arguments.SelectMany(a => Elements(a.Expression) ?? [a.Expression]).Select(model.FieldOf).OfType<string>()
          .Where(model.Captions.ContainsKey).Select(g => model.Captions[g]).ToList();
        if (captions.Count == 0)
          return null;
        var owner = field.Length == 0 ? "this" : $"this.{field}";
        return [statement.WithoutTrivia().ToString(), .. captions.Select(c => $"{owner}.Controls.Add(this.{c});")];
      }

      switch (model.KindOfField(field)) {
        case Kind.DataGrid:
          return this.GridStatement(statement, model, field, member, value);
        case Kind.TextColumn or Kind.BoolColumn or Kind.ColumnStyle:
          return this.ColumnStatement(statement, model, field, member, value);
        default:
          return null;
      }
    }

    /// <summary>A statement of the table style folded into <paramref name="grid"/>.</summary>
    private IEnumerable<string> StyleStatement(StatementSyntax statement, ClassModel model, string style, string grid, string member) {
      switch (member) {
        case "" or "DataGrid" or "MappingName" or "AllowSorting" or "PreferredColumnWidth":
          return [];
        case "GridColumnStyles.Add" or "GridColumnStyles.AddRange":
          var invocation = (InvocationExpressionSyntax)((ExpressionStatementSyntax)statement).Expression;
          var columns = invocation.ArgumentList.Arguments.SelectMany(a => Elements(a.Expression) ?? [a.Expression]).Select(model.FieldOf).OfType<string>().ToList();
          this.Record(statement, $"{style}.GridColumnStyles", $"The columns of {grid}.");
          // The table shows the style's columns only.
          return [$"this.{grid}.AutoGenerateColumns = false;", .. columns.Select(c => $"this.{grid}.Columns.Add(this.{c});")];
        case "GridLineStyle":
          return this.GridStatement(statement, model, grid, member, ((AssignmentExpressionSyntax)((ExpressionStatementSyntax)statement).Expression).Right) ?? [];
        default:
          this.Record(statement, $"{style}.{member}", $"The table style applies to {grid}.");
          var moved = statement.WithoutTrivia().ToString().Replace($"this.{style}.", $"this.{grid}.", StringComparison.Ordinal);
          // The table style's own rows first: its BackColor is the cells', its change events the grid's (#762).
          switch (Mapping.FindProperty(Source(Kind.TableStyle), member) ?? Mapping.FindEvent(Source(Kind.TableStyle), member)) {
            case { Translation.Set: { } set } when statement is ExpressionStatementSyntax { Expression: AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.SimpleAssignmentExpression } assignment }:
              return set.Replace("{target}", $"this.{grid}", StringComparison.Ordinal).Replace("{value}", assignment.Right.ToString(), StringComparison.Ordinal)
                .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(s => s + ";");
            case { Kind: WinFormsMemberKind.Rename, Target: { } target } when target != member && Mapping.FindProperty(Source(Kind.DataGrid), member) is null && Mapping.FindEvent(Source(Kind.DataGrid), member) is null:
              return [moved.Replace($"this.{grid}.{member}", $"this.{grid}.{target}", StringComparison.Ordinal)];
          }
          return [moved];
      }
    }

    private IEnumerable<string>? GridStatement(StatementSyntax statement, ClassModel model, string grid, string member, ExpressionSyntax? value) {
      var caption = model.Captions[grid];
      switch (member) {
        case "" when value is ObjectCreationExpressionSyntax:
          List<string> lines = [statement.WithoutTrivia().ToString(), $"this.{caption} = new {Forms}Label();"];
          lines.Add($"this.{caption}.Text = {model.Value(grid, "CaptionText")?.ToString() ?? "\"\""};");
          lines.Add($"this.{caption}.BackColor = {model.Value(grid, "CaptionBackColor")?.ToString() ?? "System.Drawing.SystemColors.ActiveCaption"};");
          lines.Add($"this.{caption}.ForeColor = {model.Value(grid, "CaptionForeColor")?.ToString() ?? "System.Drawing.SystemColors.ActiveCaptionText"};");
          if (model.Value(grid, "CaptionFont") is { } font)
            lines.Add($"this.{caption}.Font = {font};");
          if (Flag(model.Value(grid, "CaptionVisible")) == false)
            lines.Add($"this.{caption}.Visible = false;");
          if (model.Value(grid, "Dock") is not null)
            lines.Add($"this.{caption}.Dock = {Forms}DockStyle.Top;");
          if (model.Value(grid, "Anchor") is { } anchor)
            lines.Add($"this.{caption}.Anchor = {Forms}AnchorStyles.Top | {Forms}AnchorStyles.Left{(anchor.ToString().Contains("Right", StringComparison.Ordinal) ? $" | {Forms}AnchorStyles.Right" : "")};");
          this.Record(statement, grid, $"The caption is the Label {caption} above the grid.");
          return lines;
        case "CaptionText" or "CaptionVisible" or "CaptionBackColor" or "CaptionForeColor" or "CaptionFont" or "TableStyles.Add" or "TableStyles.AddRange"
            or "AllowSorting" or "PreferredColumnWidth":
          return [];
        // The code sets the data source; the table waits for it.
        case "DataMember" when Text(value) is { Length: > 0 } waiting && model.Value(grid, "DataSource") is null:
          if (waiting.Contains('.', StringComparison.Ordinal))
            project.KeepGrids(Relation);
          this.Record(statement, $"{grid}.DataMember", $"The table \"{waiting}\" of the data set the code binds.");
          return [statement.WithoutTrivia().ToString()];
        case "DataMember":
          return [];
        case "GridLineStyle":
          this.Record(statement, $"{grid}.GridLineStyle", Member(value) == "None" ? "No grid lines." : "Grid lines are shown.");
          return Member(value) == "None" ? [$"this.{grid}.ShowGridLines = false;"] : [];
        case "DataSource" when value is not null && Text(model.Value(grid, "DataMember")) is { Length: > 0 } table:
          if (table.Contains('.', StringComparison.Ordinal)) {
            project.KeepGrids(Relation);
            this.Record(statement, $"{grid}.DataMember", $"\"{table}\" names a relation; DataGridView shows one table, so bind the child table yourself.", MigrationOutcome.NeedsAttention);
            return null;
          }
          this.Record(statement, $"{grid}.DataSource", $"The table \"{table}\" of the data set.");
          return [$"this.{grid}.DataSource = {value}.Tables[\"{table}\"];"];
        case "Location" when value is ObjectCreationExpressionSyntax { ArgumentList.Arguments: [var x, var y] } && Number(y.Expression) is { } top && this.Shown(model, grid):
          return [
            $"this.{grid}.Location = new System.Drawing.Point({x}, {(top + CaptionHeight).ToString(CultureInfo.InvariantCulture)});",
            $"this.{caption}.Location = {value};",
          ];
        case "Size" when value is ObjectCreationExpressionSyntax { ArgumentList.Arguments: [var width, var height] } && Number(height.Expression) is { } h:
          return this.Shown(model, grid) && h > CaptionHeight ? [
            $"this.{grid}.Size = new System.Drawing.Size({width}, {(h - CaptionHeight).ToString(CultureInfo.InvariantCulture)});",
            $"this.{caption}.Size = new System.Drawing.Size({width}, {CaptionHeight.ToString(CultureInfo.InvariantCulture)});",
          ] : [statement.WithoutTrivia().ToString(), $"this.{caption}.Size = new System.Drawing.Size({width}, {CaptionHeight.ToString(CultureInfo.InvariantCulture)});"];
      }
      return null;
    }

    /// <summary>Whether a grid shows its caption inside its own bounds, which the label then takes from the top.</summary>
    private bool Shown(ClassModel model, string grid) => Flag(model.Value(grid, "CaptionVisible")) != false && model.Value(grid, "Dock") is null;

    private IEnumerable<string>? ColumnStatement(StatementSyntax statement, ClassModel model, string column, string member, ExpressionSyntax? value) {
      var grid = model.Folded.FirstOrDefault(f => model.ChildrenOf(f.Key).Contains(column)).Value;
      switch (member) {
        case "MappingName" when grid is not null && Text(value) is { } name:
          return this.Binding(statement, model, grid, column, name);
        case "NullText" or "Format" or "FormatInfo" or "TrueValue" or "FalseValue" or "NullValue" or "AllowNull" or "MappingName":
          return [];
        case "Alignment":
          var alignment = Member(value) switch { "Center" => "MiddleCenter", "Right" => "MiddleRight", _ => "MiddleLeft" };
          return [$"this.{column}.Alignment = global::Hawkynt.NativeForms.Drawing.ContentAlignment.{alignment};"];
        default:
          return null;
      }
    }

    /// <summary>The selectors that bind a column to the field <paramref name="name"/> of a DataRow or DataRowView row.</summary>
    private IEnumerable<string> Binding(StatementSyntax statement, ClassModel model, string grid, string column, string name) {
      const string Row = "(__item is global::System.Data.DataRowView __view ? __view.Row : __item as global::System.Data.DataRow) is { } __row";
      var key = SymbolDisplay.FormatLiteral(name, quote: true);
      var has = $"{Row} && __row.Table.Columns.Contains({key})";
      List<string> lines = [];
      if (model.KindOfField(column) == Kind.BoolColumn) {
        var on = model.Value(column, "TrueValue")?.ToString() ?? "true";
        var off = model.Value(column, "FalseValue")?.ToString() ?? "false";
        lines.Add($"this.{column}.ValueSelector = static __item => {has} ? __row[{key}] : null;");
        lines.Add($"this.{column}.CheckedSelector = static __item => {has} && global::System.Object.Equals(__row[{key}], {on});");
        lines.Add($"this.{column}.CheckedSetter = static (__item, __checked) => _ = {has} ? __row[{key}] = __checked ? (object){on} : {off} : null;");
      } else {
        var nullText = model.Value(column, "NullText")?.ToString() ?? "\"(null)\"";
        var cell = model.Value(column, "Format") is { } format && Text(format) is not ""
          ? $"(__row[{key}] is global::System.IFormattable __value ? __value.ToString({format}, null) : __row[{key}])"
          : $"__row[{key}]";
        lines.Add($"this.{column}.ValueSelector = static __item => {has} ? (__row.IsNull({key}) ? {nullText} : {cell}) : null;");
        lines.Add($"this.{column}.TextSetter = static (__item, __text) => _ = {has} ? __row[{key}] = __text : null;");
      }
      if (model.Value(column, "Width") is null)
        lines.Add($"this.{column}.Width = {model.GridValue(grid, "PreferredColumnWidth")?.ToString() ?? ColumnWidth.ToString(CultureInfo.InvariantCulture)};");
      if (Flag(model.GridValue(grid, "AllowSorting")) != false && Flag(model.Value(grid, "AllowSorting")) != false)
        lines.Add($"this.{column}.SortMode = {Forms}DataGridViewColumnSortMode.Automatic;");
      this.Record(statement, $"{column}.MappingName", $"The column reads \"{name}\" from each row.");
      return lines;
    }

    /// <summary>Statements of any method that change shape: SetDataBinding, CurrentCell.</summary>
    private IEnumerable<string>? Code(ExpressionSyntax? expression, SyntaxNode statement) {
      switch (expression) {
        case InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "SetDataBinding" } call, ArgumentList.Arguments: [var source, var member] }
            when this.KindOf(call.Expression) == Kind.DataGrid:
          var table = Text(member.Expression);
          if (table?.Contains('.') == true)
            project.KeepGrids(Relation);
          this.Record(statement, "DataGrid.SetDataBinding", table is { Length: 0 } ? "DataSource is the data source." : "DataSource and the DataMember that names its table.");
          return table is { Length: 0 } && (_class?.FieldOf(call.Expression) is not { } bound || Text(_class.Value(bound, "DataMember")) is null or "")
            ? [$"{call.Expression}.DataSource = {source};"]
            : [$"{call.Expression}.DataSource = {source};", $"{call.Expression}.DataMember = {member};"];
        case AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.SimpleAssignmentExpression, Left: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "CurrentCell" } left, Right: ObjectCreationExpressionSyntax { ArgumentList.Arguments: [var row, var column] } }
            when this.KindOf(left.Expression) == Kind.DataGrid:
          this.Record(statement, "DataGrid.CurrentCell", "Selects the row and makes the column current.");
          return [$"{left.Expression}.SelectedRowIndex = {row};", $"{left.Expression}.CurrentColumnIndex = {column};"];
        case AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.SimpleAssignmentExpression, Left: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "DataMember" } path, Right: var relation }
            when Text(relation)?.Contains('.') == true && this.KindOf(path.Expression) == Kind.DataGrid:
          project.KeepGrids(Relation);
          return null;
        // A column code creates binds by name through the compatibility package; the ones of InitializeComponent have their selectors.
        case AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.SimpleAssignmentExpression, Left: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "MappingName" or "NullText" or "Format" } setting, Right: var set }
            when !_designer && IsColumn(this.KindOf(setting.Expression)): {
          var name = setting.Name.Identifier.ValueText;
          this.UsesCompat |= name == "MappingName";
          this.Record(statement, "DataGridColumnStyle." + name, name == "MappingName" ? $"Served by {WinFormsMapping.CompatPackage}: the column reads and writes the field of this name." : "Set on the column's DefaultCellStyle.");
          return [name == "MappingName" ? statement.WithoutTrivia().ToString()
            : $"{setting.Expression}.DefaultCellStyle = {setting.Expression}.DefaultCellStyle with {{ {(name == "Format" ? "Format" : "NullValue")} = {set} }};"];
        }
        // A column's change events are its grid's column events, for this column (#762).
        case AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.AddAssignmentExpression, Left: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "WidthChanged" or "ReadOnlyChanged" or "AlignmentChanged" or "HeaderTextChanged" } changed, Right: var handler }
            when this.KindOf(changed.Expression) is Kind.ColumnStyle or Kind.TextColumn or Kind.BoolColumn:
          var state = changed.Name.Identifier.ValueText == "ReadOnlyChanged";
          var raised = state ? "ColumnStateChanged" : "Column" + changed.Name.Identifier.ValueText;
          var method = handler is ObjectCreationExpressionSyntax { ArgumentList.Arguments: [var only] } ? only.Expression : handler;
          this.Record(statement, "DataGridColumnStyle." + changed.Name.Identifier.ValueText, $"The handler runs from the grid's {raised} for this column.");
          return [$"{{ var __column = {changed.Expression}; if (__column.DataGridView is {{ }} __grid) __grid.{raised} += (__sender, __e) => {{ if (__e.Column == __column{(!state ? "" : " && __e.StateChanged == global::Hawkynt.NativeForms.DataGridViewElementStates.ReadOnly")}) {method}(__column, global::System.EventArgs.Empty); }}; }}"];
        default:
          return null;
      }
    }
  }
}
