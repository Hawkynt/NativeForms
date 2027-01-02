using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Hawkynt.NativeForms.Design;

internal static partial class WinFormsLegacy {
  private sealed partial class ClassModel {
    /// <summary>The label that shows a StatusBar's Text when it shows no panels.</summary>
    public readonly Dictionary<string, string> StatusText = new(StringComparer.Ordinal);

    private void AnalyzeStatusBars(Project project) {
      // A bar the code creates itself is the compatibility package's to switch, as one held in a local is (#1020).
      foreach (var (bar, _) in this.Fields.Where(f => f.Value == Kind.StatusBar && this.Created.Contains(f.Key)).ToList()) {
        if (Flag(this.Value(bar, "ShowPanels")) != true) {
          var label = this.Fresh(bar + "Text");
          this.NewFields.Add((label, "ToolStripStatusLabel", bar));
          this.StatusText[bar] = label;
          this.Redirects[(bar, "Text")] = (label, "Text");
        }

        if (project.KeepsPanels)
          continue; // the compatibility package calls the handler for every button (#1135)
        var panels = this.ChildrenOf(bar).Where(p => this.KindOfField(p) == Kind.StatusBarPanel).ToList();
        foreach (var handler in this.Handlers.GetValueOrDefault((bar, "PanelClick")) ?? [])
          foreach (var panel in panels)
            this.Subscribe(panel, "Click", this.Adapter(panel, "Click", handler, bar));
      }
    }
  }

  private sealed partial class Rewriter {
    /// <summary>The width of a fixed-width panel: its Width (100 unless set) raised to its MinWidth (10 unless set); <see langword="null"/> where either is not a number.</summary>
    private static int? PanelWidth(ClassModel model, string panel) {
      var width = model.Value(panel, "Width") is { } w ? Number(w) : 100;
      var minimum = model.Value(panel, "MinWidth") is { } m ? Number(m) : 10;
      return width is { } fixedWidth && minimum is { } min ? Math.Max(fixedWidth, min) : null;
    }

    /// <summary>What switches a status bar between its text and its panels in code.</summary>
    private const string StatusBarCompat = "global::" + WinFormsMapping.CompatNamespace + ".StatusBarCompat";

    /// <summary>The label that shows the Text of the bar whose member is accessed, when it is a bar of InitializeComponent without panels.</summary>
    private string? TextLabelOf(MemberAccessExpressionSyntax access)
      => _class is { } model && this.KindOf(access.Expression) == Kind.StatusBar && !this.Shadowed(access.Expression)
        && model.FieldOf(access.Expression) is { } bar ? model.StatusText.GetValueOrDefault(bar) : null;

    /// <summary>A statement that sets the label's own member of a panel's name, which no rule translates again.</summary>
    private string Successor(string statement) {
      _successorStatements.Add(SyntaxFactory.ParseStatement(statement).ToString());
      return statement;
    }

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
            case "PanelClick" when assignment is not null && project.KeepsPanels:
              return null;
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
                  lines.Add(this.Successor($"this.{panel}.BorderStyle = {Forms}Border3DStyle.{(border == "Raised" ? "RaisedInner" : "SunkenOuter")};"));
                }
                if (model.StatusText.ContainsKey(field))
                  lines.Add($"this.{panel}.Visible = false;");
              }
              return lines;
          }
          return null;
        case Kind.StatusBarPanel:
          switch (member) {
            case "" when value is ObjectCreationExpressionSyntax:
              // A panel keeps its Width (100 unless set, never under MinWidth) unless it springs or fits its contents.
              if (Member(model.Value(field, "AutoSize")) is not (null or "None"))
                return null;
              List<string> created = [statement.ToString(), this.Successor($"this.{field}.AutoSize = false;")];
              if (PanelWidth(model, field) is { } width)
                created.Add($"this.{field}.Width = {width.ToString(CultureInfo.InvariantCulture)};");
              return created;
            case "Width" or "MinWidth":
              var fixedWidth = Member(model.Value(field, "AutoSize")) is null or "None";
              if (fixedWidth && PanelWidth(model, field) is null)
                return member == "Width" ? null : [];
              this.Record(statement, $"{field}.{member}", fixedWidth
                ? $"The label's Width is {PanelWidth(model, field)!.Value.ToString(CultureInfo.InvariantCulture)}, the panel's Width raised to its MinWidth."
                : "The label sizes itself, so its width is left to the strip.");
              return [];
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
