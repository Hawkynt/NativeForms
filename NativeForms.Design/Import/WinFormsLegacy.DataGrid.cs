using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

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
          if (style != chosen)
            this.Report(project, style, MigrationOutcome.NeedsAttention, $"Only one table style applies to a DataGridView; {style} (for \"{Text(this.Value(style, "MappingName"))}\") is left out.");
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
        foreach (var (from, to) in (ReadOnlySpan<(string, string)>)[("CaptionText", "Text"), ("CaptionVisible", "Visible"), ("CaptionBackColor", "BackColor"), ("CaptionForeColor", "ForeColor"), ("CaptionFont", "Font")])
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

  private sealed partial class Rewriter {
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
          return columns.Select(c => $"this.{grid}.Columns.Add(this.{c});");
        case "GridLineStyle":
          return this.GridStatement(statement, model, grid, member, ((AssignmentExpressionSyntax)((ExpressionStatementSyntax)statement).Expression).Right) ?? [];
        default:
          this.Record(statement, $"{style}.{member}", $"The table style applies to {grid}.");
          return [statement.WithoutTrivia().ToString().Replace($"this.{style}.", $"this.{grid}.", StringComparison.Ordinal)];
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
            or "DataMember" or "AllowSorting" or "PreferredColumnWidth":
          return [];
        case "GridLineStyle":
          this.Record(statement, $"{grid}.GridLineStyle", Member(value) == "None" ? "No grid lines." : "Grid lines are shown.");
          return Member(value) == "None" ? [$"this.{grid}.ShowGridLines = false;"] : [];
        case "DataSource" when value is not null && Text(model.Value(grid, "DataMember")) is { Length: > 0 } table:
          if (table.Contains('.', StringComparison.Ordinal)) {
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
    private IEnumerable<string>? Code(StatementSyntax statement) {
      switch (statement) {
        case ExpressionStatementSyntax { Expression: InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "SetDataBinding" } call, ArgumentList.Arguments: [var source, var member] } }
            when this.KindOf(call.Expression) == Kind.DataGrid:
          var table = Text(member.Expression);
          this.Record(statement, "DataGrid.SetDataBinding", table is { Length: > 0 } ? $"DataSource is the table \"{table}\"." : "DataSource is the data source.");
          return [table is { Length: > 0 } || member.Expression is not LiteralExpressionSyntax
            ? $"{call.Expression}.DataSource = ((System.Data.DataSet)({source})).Tables[{member}];"
            : $"{call.Expression}.DataSource = {source};"];
        case ExpressionStatementSyntax { Expression: AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.SimpleAssignmentExpression, Left: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "CurrentCell" } left, Right: ObjectCreationExpressionSyntax { ArgumentList.Arguments: [var row, var column] } } }
            when this.KindOf(left.Expression) == Kind.DataGrid:
          this.Record(statement, "DataGrid.CurrentCell", "Selects the row and makes the column current.");
          return [$"{left.Expression}.SelectedRowIndex = {row};", $"{left.Expression}.CurrentColumnIndex = {column};"];
        default:
          return null;
      }
    }
  }
}
