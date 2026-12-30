using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Hawkynt.NativeForms.Design;

internal static partial class WinFormsLegacy {
  private sealed partial class ClassModel {
    /// <summary>The Click handler subscriptions each tool bar button gets in place of ButtonClick: event and method.</summary>
    public readonly Dictionary<string, List<(string Event, string Method)>> ButtonHandlers = new(StringComparer.Ordinal);

    private void AnalyzeToolBars(Project project) {
      foreach (var bar in this.Fields.Where(f => f.Value == Kind.ToolBar).Select(f => f.Key).ToList()) {
        var arrows = Flag(this.Value(bar, "DropDownArrows")) == true;
        var buttons = this.ChildrenOf(bar).Where(b => this.KindOfField(b) == Kind.ToolBarButton).ToList();
        foreach (var button in buttons)
          switch (Member(this.Value(button, "Style"))) {
            case "Separator":
              this.FieldTypes[button] = "ToolStripSeparator";
              break;
            case "DropDownButton":
              this.FieldTypes[button] = arrows ? "ToolStripSplitButton" : "ToolStripDropDownButton";
              break;
          }

        var clickable = buttons.Where(b => this.FieldTypes.GetValueOrDefault(b) != "ToolStripSeparator").ToList();
        foreach (var handler in this.Handlers.GetValueOrDefault((bar, "ButtonClick")) ?? []) {
          var split = this.Split(project, bar, handler, clickable);
          foreach (var button in clickable) {
            var method = split is null ? this.Adapter(button, "Click", handler, bar) : split.GetValueOrDefault(button);
            if (method is null)
              continue;
            var @event = this.FieldTypes.GetValueOrDefault(button) == "ToolStripSplitButton" ? "ButtonClick" : "Click";
            this.Subscribe(button, @event, method);
          }
        }
        foreach (var handler in this.Handlers.GetValueOrDefault((bar, "ButtonDropDown")) ?? [])
          foreach (var button in clickable.Where(b => this.FieldTypes.GetValueOrDefault(b) is "ToolStripSplitButton" or "ToolStripDropDownButton"))
            this.Subscribe(button, "DropDownOpening", this.Adapter(button, "DropDownOpening", handler, bar));
      }
    }

    private void Subscribe(string item, string @event, string method) {
      if (!this.ButtonHandlers.TryGetValue(item, out var list))
        this.ButtonHandlers[item] = list = [];
      list.Add((@event, method));
    }

    /// <summary>A handler that calls a ButtonClick or PanelClick handler for one item, with the item as e.ClickedItem.</summary>
    public string Adapter(string item, string @event, string handler, string owner) {
      var name = this.Fresh(item + "_" + @event);
      this.Generated.Add($"private void {name}(object sender, System.EventArgs e) => this.{handler}(this.{owner}, new {Forms}ToolStripItemClickedEventArgs(this.{item}));");
      return name;
    }

    /// <summary>
    /// Splits a ButtonClick handler that only tells the buttons apart (<c>if (e.Button == b1) … else if …</c>, a
    /// <c>switch</c> on <c>Buttons.IndexOf(e.Button)</c>, or on the button's Text or Tag) into one method per
    /// branch; <see langword="null"/> when it does more than that, uses <c>e</c> or <c>sender</c> in a branch, or is
    /// used anywhere else.
    /// </summary>
    private Dictionary<string, string>? Split(Project project, string bar, string handler, IReadOnlyList<string> buttons) {
      if (this.Method(handler) is not ({ } tree, { Body: { } body, ParameterList.Parameters: [var senderParameter, var argsParameter] } method))
        return null;
      var uses = this.Parts.Sum(p => p.Type.DescendantNodes().OfType<IdentifierNameSyntax>().Count(i => i.Identifier.ValueText == handler));
      if (uses != 1)
        return null;

      var sender = senderParameter.Identifier.ValueText;
      var e = argsParameter.Identifier.ValueText;
      List<(List<string> Buttons, List<StatementSyntax> Body)> branches = [];
      var statements = body.Statements.ToList();
      string? index = null;
      if (statements is [LocalDeclarationStatementSyntax { Declaration.Variables: [{ Initializer.Value: var initial } local] }, SwitchStatementSyntax]
          && this.IndexOfButton(initial, bar, e)) {
        index = local.Identifier.ValueText;
        statements.RemoveAt(0);
      }

      switch (statements) {
        case [IfStatementSyntax chain]:
          for (StatementSyntax? current = chain; current is not null;) {
            if (current is not IfStatementSyntax branch)
              return null;
            var matched = this.ButtonTest(branch.Condition, e);
            if (matched is null)
              return null;
            branches.Add((matched, Body(branch.Statement)));
            current = branch.Else?.Statement;
          }
          break;
        case [SwitchStatementSyntax { Expression: var on } choice]:
          Func<ExpressionSyntax, string?> label;
          if (index is not null && on is IdentifierNameSyntax { Identifier.ValueText: var name } && name == index || index is null && this.IndexOfButton(on, bar, e))
            label = l => l is LiteralExpressionSyntax { Token.Value: int i } && i >= 0 && i < this.ChildrenOf(bar).Count() ? this.ChildrenOf(bar).ElementAt(i) : null;
          else if (ButtonMember(on, e) is { } member)
            label = l => Text(l) is { } text ? buttons.SingleOrDefault(b => Text(this.Value(b, member)) == text) : null;
          else
            return null;

          foreach (var section in choice.Sections) {
            var sectionBody = section.Statements.ToList();
            if (sectionBody is [.., BreakStatementSyntax])
              sectionBody.RemoveAt(sectionBody.Count - 1);
            if (sectionBody.Count == 1 && sectionBody[0] is BlockSyntax block)
              sectionBody = [.. block.Statements];
            if (section.Labels.Any(l => l is DefaultSwitchLabelSyntax)) {
              if (sectionBody.Count > 0)
                return null;
              continue;
            }
            List<string> matched = [];
            foreach (var caseLabel in section.Labels)
              if (caseLabel is CaseSwitchLabelSyntax { Value: var v } && label(v) is { } button)
                matched.Add(button);
              else
                return null;
            branches.Add((matched, sectionBody));
          }
          break;
        default:
          return null;
      }

      if (branches.Any(b => b.Body.Any(s => s.DescendantNodesAndSelf().OfType<IdentifierNameSyntax>().Any(i => i.Identifier.ValueText == e || i.Identifier.ValueText == sender)
          || s.DescendantNodesAndSelf().OfType<BreakStatementSyntax>().Any(br => !br.Ancestors().TakeWhile(a => a != s.Parent).Any(a => a is ForStatementSyntax or ForEachStatementSyntax or WhileStatementSyntax or DoStatementSyntax or SwitchStatementSyntax)))))
        return null;

      Dictionary<string, string> methods = new(StringComparer.Ordinal);
      List<string> members = [];
      var modifiers = string.Join(' ', method.Modifiers.Where(m => !m.IsKind(SyntaxKind.AsyncKeyword)).Select(m => m.ValueText));
      var async = method.Modifiers.Any(SyntaxKind.AsyncKeyword) ? "async " : "";
      foreach (var (matched, statementsOfBranch) in branches) {
        var name = this.Fresh(matched[0] + "_Click");
        var bodyText = string.Concat(statementsOfBranch.Select(s => "  " + s.ToString().TrimStart() + "\n"));
        members.Add($"{(modifiers.Length > 0 ? modifiers + " " : "")}{async}void {name}(object sender, System.EventArgs e) {{\n{bodyText}}}");
        foreach (var button in matched)
          methods.TryAdd(button, name);
      }
      // Buttons without a branch did nothing.
      foreach (var button in buttons.Where(b => !methods.ContainsKey(b)))
        methods[button] = null!;
      foreach (var button in buttons.Where(b => methods[b] is null).ToList())
        methods.Remove(button);
      this.Generated.AddRange(members);
      this.Replacements[handler] = string.Join("\n", members);
      project.Report.Add(new(tree.FilePath, method.GetLocation().GetLineSpan().StartLinePosition.Line + 1, handler, MigrationOutcome.Adjusted,
        $"ButtonClick split into a Click handler per button: {string.Join(", ", methods.Select(m => $"{m.Key} → {m.Value}"))}."));
      return methods;

      static List<StatementSyntax> Body(StatementSyntax statement) => statement is BlockSyntax block ? [.. block.Statements] : [statement];
    }

    /// <summary>Whether an expression is <c>bar.Buttons.IndexOf(e.Button)</c>.</summary>
    private bool IndexOfButton(ExpressionSyntax expression, string bar, string e)
      => expression is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "IndexOf", Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Buttons" } buttons }, ArgumentList.Arguments: [var argument] }
        && this.FieldOf(buttons.Expression) == bar && IsArgsButton(argument.Expression, e);

    private static bool IsArgsButton(ExpressionSyntax expression, string e)
      => expression is MemberAccessExpressionSyntax { Expression: IdentifierNameSyntax { Identifier.ValueText: var name }, Name.Identifier.ValueText: "Button" } && name == e;

    /// <summary>The member a switch reads off the clicked button: <c>e.Button.Text</c>, <c>e.Button.Tag</c>, <c>e.Button.Tag.ToString()</c>, <c>(string)e.Button.Tag</c>.</summary>
    private static string? ButtonMember(ExpressionSyntax expression, string e) => expression switch {
      MemberAccessExpressionSyntax { Name.Identifier.ValueText: ("Text" or "Tag") and var member } access when IsArgsButton(access.Expression, e) => member,
      CastExpressionSyntax cast => ButtonMember(cast.Expression, e),
      ParenthesizedExpressionSyntax p => ButtonMember(p.Expression, e),
      InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "ToString", Expression: var tag }, ArgumentList.Arguments.Count: 0 } => ButtonMember(tag, e),
      _ => null,
    };

    /// <summary>The buttons <c>e.Button == b</c> (or <c>b == e.Button</c>, joined with <c>||</c>) tests for.</summary>
    private List<string>? ButtonTest(ExpressionSyntax condition, string e) {
      switch (condition) {
        case ParenthesizedExpressionSyntax p:
          return this.ButtonTest(p.Expression, e);
        case BinaryExpressionSyntax { RawKind: (int)SyntaxKind.LogicalOrExpression } or:
          return this.ButtonTest(or.Left, e) is { } left && this.ButtonTest(or.Right, e) is { } right ? [.. left, .. right] : null;
        case BinaryExpressionSyntax { RawKind: (int)SyntaxKind.EqualsExpression, Left: var a, Right: var b }:
          var button = IsArgsButton(a, e) ? this.FieldOf(b) : IsArgsButton(b, e) ? this.FieldOf(a) : null;
          return button is not null && this.KindOfField(button) == Kind.ToolBarButton ? [button] : null;
        case InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Equals", Expression: var a }, ArgumentList.Arguments: [var b] }:
          return this.ButtonTest(SyntaxFactory.BinaryExpression(SyntaxKind.EqualsExpression, a, b.Expression), e);
        default:
          return null;
      }
    }
  }

  private sealed partial class Rewriter {
    private IEnumerable<string>? DesignerToolBar(StatementSyntax statement, ClassModel model, string field, string member, AssignmentExpressionSyntax? assignment) {
      var kind = model.KindOfField(field);
      var value = assignment is { RawKind: (int)SyntaxKind.SimpleAssignmentExpression } ? assignment.Right : null;
      switch (kind) {
        case Kind.ToolBar or Kind.StatusBar when member.Length == 0 && value is ObjectCreationExpressionSyntax:
          List<string> created = [statement.ToString()];
          if (model.Value(field, "Dock") is null)
            created.Add($"this.{field}.Dock = {Forms}DockStyle.{(kind == Kind.ToolBar ? "Top" : "Bottom")};");
          if (kind == Kind.StatusBar)
            created.AddRange(this.StatusBarCreated(model, field));
          return created;
        case Kind.ToolBar:
          switch (member) {
            case "ImageList" when value is not null:
              this.Record(statement, $"{field}.ImageList", "Each button gets the image list.");
              return model.ChildrenOf(field).Where(b => model.FieldTypes.GetValueOrDefault(b) != "ToolStripSeparator").Select(b => $"this.{b}.ImageList = {value};");
            case "ShowToolTips" or "DropDownArrows":
              return [];
            case "ButtonClick" or "ButtonDropDown" when assignment is not null:
              if (assignment.IsKind(SyntaxKind.AddAssignmentExpression))
                this.Record(statement, $"{field}.{member}", member == "ButtonClick" ? "Each button raises Click." : "Each drop-down button raises DropDownOpening.");
              return [];
            case "Buttons.Add" or "Buttons.AddRange":
              var added = this.ButtonsAdded(statement, model).ToList();
              // The text goes under the image unless the bar says Right: a button with both shows them stacked.
              if (Member(model.Value(field, "TextAlign")) != "Right")
                foreach (var button in model.ChildrenOf(field).Where(b => model.FieldTypes.GetValueOrDefault(b) != "ToolStripSeparator"
                           && (model.Value(b, "ImageIndex") ?? model.Value(b, "ImageKey")) is not null && model.Value(b, "Text") is not null))
                  added.Add($"this.{button}.TextImageRelation = {Forms}TextImageRelation.ImageAboveText;");
              return added;
            case "Appearance" or "TextAlign":
              this.Record(statement, $"{field}.{member}", member == "Appearance"
                ? "Left out: the strip draws its buttons flat, in the theme."
                : "Each button with an image and text shows the text under the image unless TextAlign is Right.");
              return [];
            case "ButtonSize" when value is not null:
              this.Record(statement, $"{field}.ButtonSize", "Each button but the separators gets that size.");
              return model.ChildrenOf(field).Where(b => model.FieldTypes.GetValueOrDefault(b) != "ToolStripSeparator" && Member(model.Value(b, "Style")) != "Separator")
                .SelectMany(b => new[] { $"this.{b}.AutoSize = false;", $"this.{b}.Size = {value};" });
          }
          return null;
        case Kind.ToolBarButton:
          var type = model.FieldTypes.GetValueOrDefault(field);
          if (type == "ToolStripSeparator" && member is not ("" or "Visible" or "Enabled" or "Tag" or "Name"))
            return [];
          switch (member) {
            case "" when value is ObjectCreationExpressionSyntax && type != "ToolStripSeparator":
              return [statement.ToString(), $"this.{field}.AutoToolTip = false;"];
            case "Style":
              var style = Member(value);
              this.Record(statement, $"{field}.Style", style switch {
                "ToggleButton" => "Checks on click.",
                "Separator" => "A ToolStripSeparator.",
                "DropDownButton" => $"A {type}.",
                _ => "A ToolStripButton.",
              });
              return style == "ToggleButton" ? [$"this.{field}.CheckOnClick = true;"] : [];
            case "DropDownMenu" when value is not null:
              return type is "ToolStripSplitButton" or "ToolStripDropDownButton" ? [$"this.{field}.DropDown = {value};"] : [];
            case "ToolTipText" when model.OwnerOf(field) is { } bar && Flag(model.Value(bar, "ShowToolTips")) != true:
              this.Record(statement, $"{field}.ToolTipText", $"Left out: {bar}.ShowToolTips is not set, so WinForms showed no tool tip.");
              return [];
          }
          return null;
        default:
          return null;
      }
    }

    /// <summary>The items' AddRange, followed by the Click handlers of the buttons it adds.</summary>
    private IEnumerable<string> ButtonsAdded(StatementSyntax statement, ClassModel model) {
      List<string> lines = [statement.WithoutTrivia().ToString()];
      var invocation = (InvocationExpressionSyntax)((ExpressionStatementSyntax)statement).Expression;
      foreach (var item in invocation.ArgumentList.Arguments.SelectMany(a => Elements(a.Expression) ?? [a.Expression]).Select(model.FieldOf).OfType<string>())
        foreach (var (@event, method) in model.ButtonHandlers.GetValueOrDefault(item) ?? [])
          lines.Add($"this.{item}.{@event} += new System.EventHandler(this.{method});");
      return lines;
    }
  }
}
