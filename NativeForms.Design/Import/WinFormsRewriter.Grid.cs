using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Hawkynt.NativeForms.Design;

internal sealed partial class WinFormsRewriter {
  private string? GridStatement(ExpressionSyntax expression) {
    if (expression is AssignmentExpressionSyntax { Left: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "DataSource" } left } set
        && this.Owner(left.Expression) == "DataGridView" && model.GetTypeInfo(set.Right).Type?.ToDisplayString() == "System.Data.DataTable") {
      this.Record(set, "DataSource", "Bind DataTable rows. Create columns from the schema when the grid has no explicit columns.");
      return $$"""
        {
          var __grid = {{this.Visit(left.Expression)}};
          var __table = {{this.Visit(set.Right)}};
          if (__table != null && __grid.Columns.Count == 0)
            foreach (global::System.Data.DataColumn __column in __table.Columns)
              __grid.Columns.Add(new global::Hawkynt.NativeForms.DataGridViewColumn(__column.Caption,
                __item => __item is global::System.Data.DataRow __row ? __row[__column.ColumnName] : null));
          __grid.DataSource = __table?.Rows;
        }
        """;
    }
    if (expression is not InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax {
        Name.Identifier.ValueText: "Add", Expression: MemberAccessExpressionSyntax collection } } invocation
        || this.Owner(collection.Expression) != "DataGridView")
      return null;

    var arguments = invocation.ArgumentList.Arguments;
    var receiver = this.Visit(collection.Expression);
    switch (collection.Name.Identifier.ValueText) {
      case "Columns" when arguments is [var key, var header]:
        this.Record(invocation, "Columns.Add", "Use the column name for DataRow and the insertion index for unbound rows.");
        return $$"""
          {
            var __grid = {{receiver}};
            var __key = {{this.Visit(key.Expression)}};
            var __index = __grid.Columns.Count;
            __grid.Columns.Add(new global::Hawkynt.NativeForms.DataGridViewColumn({{this.Visit(header.Expression)}}, __item => __item switch {
              global::System.Data.DataRow __row when __row.Table.Columns.Contains(__key) => __row[__key],
              global::System.Data.DataRow __row when __index < __row.Table.Columns.Count => __row[__index],
              object[] __cells when __index < __cells.Length => __cells[__index],
              _ => null
            }));
          }
          """;
      case "Rows":
        this.Record(invocation, "Rows.Add", "Store unbound cell values as an object array in Items.");
        if (arguments.Count == 0)
          return $"{receiver}.Items.Add(new object[{receiver}.Columns.Count]);";
        if (arguments is [var only]) {
          var type = model.GetTypeInfo(only.Expression).Type;
          if (type?.SpecialType == SpecialType.System_Int32)
            return $"{{ var __grid = {receiver}; var __count = {this.Visit(only.Expression)}; for (int __row = 0; __row < __count; __row++) __grid.Items.Add(new object[__grid.Columns.Count]); }}";
          if (type is IArrayTypeSymbol)
            return $"{receiver}.Items.Add({this.Visit(only.Expression)});";
        }
        return $"{receiver}.Items.Add(new object[] {{ {string.Join(", ", arguments.Select(a => this.Visit(a.Expression)))} }});";
      default:
        return null;
    }
  }
}
