using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Hawkynt.NativeForms.Design;

internal static partial class WinFormsLegacy {
  private sealed partial class ClassModel {
    /// <summary>The label that shows a StatusBar's Text when it shows no panels.</summary>
    public readonly Dictionary<string, string> StatusText = new(StringComparer.Ordinal);

    private void AnalyzeStatusBars() {
      foreach (var (bar, _) in this.Fields.Where(f => f.Value == Kind.StatusBar).ToList()) {
        if (Flag(this.Value(bar, "ShowPanels")) != true) {
          var label = this.Fresh(bar + "Text");
          this.NewFields.Add((label, "ToolStripStatusLabel", bar));
          this.StatusText[bar] = label;
          this.Redirects[(bar, "Text")] = (label, "Text");
        }

        var panels = this.ChildrenOf(bar).Where(p => this.KindOfField(p) == Kind.StatusBarPanel).ToList();
        foreach (var handler in this.Handlers.GetValueOrDefault((bar, "PanelClick")) ?? [])
          foreach (var panel in panels)
            this.Subscribe(panel, "Click", this.Adapter(panel, "Click", handler, bar));
      }
    }
  }

  private sealed partial class Rewriter {
    /// <summary>After a StatusBar is created: the label for its Text when it shows no panels.</summary>
    private IEnumerable<string> StatusBarCreated(ClassModel model, string bar) {
      if (!model.StatusText.TryGetValue(bar, out var label))
        return [];
      return [
        $"this.{label} = new {Forms}ToolStripStatusLabel();",
        $"this.{label}.Spring = true;",
        $"this.{bar}.Items.Add(this.{label});",
      ];
    }

    private IEnumerable<string>? DesignerStatusBar(StatementSyntax statement, ClassModel model, string field, string member, AssignmentExpressionSyntax? assignment) {
      var value = assignment is { RawKind: (int)SyntaxKind.SimpleAssignmentExpression } ? assignment.Right : null;
      switch (model.KindOfField(field)) {
        case Kind.StatusBar:
          switch (member) {
            case "ShowPanels":
              this.Record(statement, $"{field}.ShowPanels", model.StatusText.TryGetValue(field, out var text)
                ? $"The bar's Text is shown by {text}; the panels are hidden." : "The panels are the strip's labels.");
              return [];
            case "Text" when value is not null && model.StatusText.TryGetValue(field, out var label):
              this.Record(statement, $"{field}.Text", $"Shown by {label}, a spring ToolStripStatusLabel.");
              return [$"this.{label}.Text = {value};"];
            case "PanelClick" when assignment is not null:
              this.Record(statement, $"{field}.PanelClick", "Each panel raises Click; the handler gets the panel as e.ClickedItem.");
              return [];
            case "Panels.Add" or "Panels.AddRange":
              var lines = this.ButtonsAdded(statement, model).ToList();
              var invocation = (InvocationExpressionSyntax)((ExpressionStatementSyntax)statement).Expression;
              foreach (var panel in invocation.ArgumentList.Arguments.SelectMany(a => Elements(a.Expression) ?? [a.Expression]).Select(model.FieldOf).OfType<string>()) {
                var border = Member(model.Value(panel, "BorderStyle")) ?? "Sunken";
                if (border != "None") {
                  lines.Add($"this.{panel}.BorderSides = {Forms}ToolStripStatusLabelBorderSides.All;");
                  lines.Add($"this.{panel}.BorderStyle = {Forms}Border3DStyle.{(border == "Raised" ? "RaisedInner" : "SunkenOuter")};");
                }
                if (model.StatusText.ContainsKey(field))
                  lines.Add($"this.{panel}.Visible = false;");
              }
              return lines;
          }
          return null;
        case Kind.StatusBarPanel:
          switch (member) {
            case "AutoSize":
              var size = Member(value);
              this.Record(statement, $"{field}.AutoSize", size == "Spring" ? "The label springs." : "The label is as wide as its text.");
              return size == "Spring" ? [$"this.{field}.Spring = true;"] : [];
            case "BorderStyle":
              return [];
          }
          return null;
        default:
          return null;
      }
    }
  }
}
