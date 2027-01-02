using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Hawkynt.NativeForms.Design;

/// <summary>An element as code sees it.</summary>
/// <param name="Kind">Its type in WPF.</param>
/// <param name="Type">The control it became.</param>
/// <param name="Element">The element; <see langword="null"/> where only its type is known.</param>
/// <param name="Name">Its field.</param>
internal sealed record CodeElement(string Kind, string Type, ViewElement? Element = null, string? Name = null);

/// <summary>What a property of a control holds in place of the one of WPF.</summary>
internal enum CodeValue {
  /// <summary>The same under another name.</summary>
  Same,

  /// <summary>A caption with a mnemonic, where WPF has any object with an access key.</summary>
  Caption,

  /// <summary>The same without a mnemonic.</summary>
  PlainCaption,

  /// <summary>A <c>bool</c>, where WPF has one that can be <see langword="null"/>.</summary>
  Check,
  Visible,
  Colour,
}

/// <summary>
/// The elements of a view for <see cref="WpfCode"/> (#491): which control each became, and how its members are called there.
/// <c>docs/designer.md</c> ("WPF code") has the table.
/// </summary>
/// <param name="view">The view.</param>
/// <param name="others">The types that have a name of WPF and are not its.</param>
internal sealed class WpfElements(MarkupView view, HashSet<string> others) {
  private static readonly string[] _captions = ["Label", "Button", "CheckBox", "RadioButton", "ToolStripButton"];
  private static readonly string[] _plain = ["ToolStripStatusLabel", "TabPage", "Expander"];
  private static readonly string[] _checks = ["CheckBox", "RadioButton", "ToolStripMenuItem", "ToolStripButton"];
  private static readonly string[] _lists = ["ComboBox", "ListBox"];

  /// <summary>What takes the colour of what is around it while it has none.</summary>
  private static readonly string[] _clear = ["Label", "LinkLabel", "CheckBox", "RadioButton", "Panel", "TableLayoutPanel", "FlowLayoutPanel", "GroupBox", "PictureBox"];

  /// <summary>WPF leaves no room around a control by itself.</summary>
  private const string _close = "Margin = new Padding(0)";

  /// <summary>The controls code can make, with what they need to be as in WPF.</summary>
  private static readonly Dictionary<string, string[]> _made = new(StringComparer.Ordinal) {
    ["TextBlock"] = ["AutoSize = true", _close, "UseMnemonic = false"], ["Label"] = ["AutoSize = true", _close],
    ["Button"] = ["AutoSize = true", _close], ["CheckBox"] = ["AutoSize = true", _close], ["RadioButton"] = ["AutoSize = true", _close],
    ["TextBox"] = [_close], ["PasswordBox"] = [_close, "PasswordChar = '*'"], ["ListBox"] = [_close], ["ComboBox"] = [_close], ["MenuItem"] = [],
  };

  internal MarkupView View => view;

  /// <summary>Whether a type is one of the project, or of another namespace.</summary>
  internal bool IsOther(string type) => others.Contains(type);

  /// <summary>An element by its name.</summary>
  internal CodeElement? Find(string name) => view.Elements.GetValueOrDefault(name);

  /// <summary>The view itself.</summary>
  internal CodeElement Self { get; } = new(view.UserControl ? "UserControl" : "Window", view.UserControl ? "UserControl" : "Form");

  /// <summary>The control a type of WPF is in this view; <see langword="null"/> where it is none, or not always the same one.</summary>
  internal string? TypeOf(string kind) {
    var types = view.Kinds.Where(k => k.Kind == kind).Select(static k => k.Type).Distinct().ToArray();
    return types.Length switch {
      1 => types[0],
      2 when types.Contains("Label") && types.Contains("LinkLabel") => "Label",
      0 => Default(kind),
      _ => null,
    };
  }

  private static string? Default(string kind) => kind switch {
    "FrameworkElement" or "UIElement" or "Control" => "Control",
    "Window" => "Form",
    "Panel" => "Panel",
    "MenuItem" => "ToolStripMenuItem",
    "TabItem" => "TabPage",
    "StatusBarItem" => "ToolStripStatusLabel",
    _ => WpfMapping.Default.Find(kind) is { Kind: WpfElementKind.Control } map ? map.Target : null,
  };

  /// <summary>Whether an object of another type of WPF is the same control, so that a test for the type would take it too.</summary>
  /// <param name="kind">The type.</param>
  /// <param name="tested">The types the file tests for.</param>
  internal bool IsShared(string kind, IEnumerable<string> tested)
    => this.TypeOf(kind) is { } type && type != "Control" && view.Kinds.Select(static k => k.Kind).Concat(tested).Any(k => k != kind && this.TypeOf(k) is { } other && (other == type || type == "Label" && other == "LinkLabel"));

  /// <summary>Whether a method answers an event of a part of a menu or bar, which is no control here.</summary>
  internal bool IsOfItem(string method)
    => view.Events.Any(e => e.Method == method && e.Target != "this" && view.Types.GetValueOrDefault(e.Target) is { } type && !IsControl(type));

  private static bool IsControl(string type) => !type.StartsWith("ToolStrip", StringComparison.Ordinal) && type is not ("TreeNode" or "ColumnHeader" or "DataGridViewColumn" or "Popup" or "ContextMenuStrip");

  /// <summary>What a control made in code starts with; <see langword="null"/> for one the import does not make there.</summary>
  internal static string[]? MadeWith(string kind) => _made.GetValueOrDefault(kind);

  /// <summary>The control of an element made in code.</summary>
  internal static CodeElement Made(string kind) => new(kind, Default(kind)!);

  /// <summary>Whether a check box can be neither checked nor unchecked; of one that is not known, whether any here can.</summary>
  internal bool HasThreeStates(CodeElement element, bool inCode)
    => element.Type == "CheckBox" && (inCode || (element.Element is { } known ? known.Has("IsThreeState") : view.Kinds.Any(static k => k.HasThreeStates)));

  /// <summary>The property that stands for one of WPF, and what it holds; no name where there is none.</summary>
  internal static (string? Name, CodeValue Value) Member(CodeElement element, string name) {
    var type = element.Type;
    var isItem = type.StartsWith("ToolStrip", StringComparison.Ordinal);
    return name switch {
      "Content" when _captions.Contains(type) && HasText(element, name) => ("Text", CodeValue.Caption),
      "Content" when type == "ToolStripStatusLabel" && HasText(element, name) => ("Text", CodeValue.PlainCaption),
      "Header" when type is "GroupBox" or "ToolStripMenuItem" && HasText(element, name) => ("Text", CodeValue.Caption),
      "Header" when _plain.Contains(type) && HasText(element, name) => ("Text", CodeValue.PlainCaption),
      "Title" when type == "Form" => ("Text", CodeValue.Same),
      "Password" when element.Kind == "PasswordBox" => ("Text", CodeValue.Same),
      "IsChecked" when _checks.Contains(type) => ("Checked", CodeValue.Check),
      "Visibility" when (IsControl(type) || isItem) && type is not ("Form" or "TabPage") => ("Visible", CodeValue.Visible),
      "IsVisible" when (IsControl(type) || isItem) && type != "TabPage" => ("Visible", CodeValue.Same),
      "IsEnabled" when IsControl(type) || isItem => ("Enabled", CodeValue.Same),
      "IsFocused" when IsControl(type) => ("Focused", CodeValue.Same),
      "IsReadOnly" when type is "TextBox" or "RichTextBox" or "DataGridView" => ("ReadOnly", CodeValue.Same),
      "IsExpanded" when type == "Expander" => ("Expanded", CodeValue.Same),
      "IsThreeState" when type == "CheckBox" => ("ThreeState", CodeValue.Same),
      "IsCheckable" when type == "ToolStripMenuItem" => ("CheckOnClick", CodeValue.Same),
      "Topmost" when type == "Form" => ("TopMost", CodeValue.Same),
      "DisplayMemberPath" when _lists.Contains(type) => ("DisplayMember", CodeValue.Same),
      "SelectedValuePath" when _lists.Contains(type) => ("ValueMember", CodeValue.Same),
      "Items" when type == "ToolStripMenuItem" => ("DropDownItems", CodeValue.Same),
      "Background" when IsControl(type) && type != "TabPage" => ("BackColor", CodeValue.Colour),
      "Foreground" when IsControl(type) && type != "TabPage" => ("ForeColor", CodeValue.Colour),
      _ => default,
    };
  }

  /// <summary>Whether an element shows a text or nothing; what else is in it stays in it here.</summary>
  private static bool HasText(CodeElement element, string member)
    => element.Element is not { } known || known.Caption(member) is not null || known.Parts(member).Count == 0 && (member == "Header" || known.Children.Count == 0);

  /// <summary>Whether a control keeps the colour it has from the theme, which would undo what code sets.</summary>
  internal bool FollowsTheme(CodeElement element, string property) => element.Name is { } name && view.Follows($"this.{name}.{property}");

  /// <summary>Whether a control without a colour shows what is behind it.</summary>
  internal static bool IsClear(CodeElement element) => _clear.Contains(element.Type);

  /// <summary>Whether a list takes its items from another one.</summary>
  internal static bool IsList(CodeElement element) => _lists.Contains(element.Type);

  /// <summary>Whether something is a panel, whose <c>Children</c> are its controls.</summary>
  internal static bool IsPanel(CodeElement element) => element.Kind is "Grid" or "StackPanel" or "VirtualizingStackPanel" or "DockPanel" or "UniformGrid" or "WrapPanel" or "Canvas" or "Panel" && element.Type is "TableLayoutPanel" or "FlowLayoutPanel" or "Panel";

  /// <summary>An event of WPF under its name here.</summary>
  internal static string? Event(CodeElement element, string name) => (element.Type, name) switch {
    ("ComboBox" or "ListBox" or "ListView" or "TabControl", "SelectionChanged") => "SelectedIndexChanged",
    ("Form" or "UserControl", "Loaded") => "Load",
    ("Form", "ContentRendered") => "Shown",
    ("Form", "Closing") => "FormClosing",
    ("Form", "Closed") => "FormClosed",
    _ => null,
  };

  // --- the file ---

  /// <summary>What a file says about the types in it.</summary>
  /// <param name="Variables">The variables, parameters and members by name, with their type in WPF; <see langword="null"/> where that is not known or not the same everywhere.</param>
  /// <param name="Tested">The types it tests for.</param>
  /// <param name="Sized">The variables whose width or height it sets.</param>
  /// <param name="HasThreeStates">Whether it gives a check box a third state.</param>
  internal sealed record FileTypes(Dictionary<string, string?> Variables, HashSet<string> Tested, HashSet<string> Sized, bool HasThreeStates);

  /// <summary>Reads the types in a file.</summary>
  internal static FileTypes TypesIn(SyntaxNode root) {
    var result = new FileTypes(new(StringComparer.Ordinal), new(StringComparer.Ordinal), new(StringComparer.Ordinal), root.DescendantTokens().Any(static t => t.ValueText == "IsThreeState"));
    foreach (var node in root.DescendantNodes())
      switch (node) {
        case VariableDeclarationSyntax { Type: var type, Variables: var variables }:
          foreach (var variable in variables)
            Note(variable.Identifier.ValueText, type.IsVar ? Given(variable.Initializer?.Value) : WpfCode.TypeName(type));
          break;
        case ParameterSyntax parameter:
          Note(parameter.Identifier.ValueText, parameter.Type is null ? null : WpfCode.TypeName(parameter.Type));
          break;
        case ForEachStatementSyntax loop:
          Note(loop.Identifier.ValueText, loop.Type.IsVar ? null : WpfCode.TypeName(loop.Type));
          break;
        case PropertyDeclarationSyntax property:
          Note(property.Identifier.ValueText, WpfCode.TypeName(property.Type));
          break;
        case DeclarationPatternSyntax { Type: var type, Designation: var designation }:
          if (designation is SingleVariableDesignationSyntax matched)
            Note(matched.Identifier.ValueText, WpfCode.TypeName(type));
          break;
        case DeclarationExpressionSyntax { Type: var type, Designation: SingleVariableDesignationSyntax single }:
          Note(single.Identifier.ValueText, WpfCode.TypeName(type));
          break;
        case AssignmentExpressionSyntax { Left: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Width" or "Height", Expression: var sized } }:
          result.Sized.Add(sized is MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax, Name: var own } ? own.Identifier.ValueText : sized.ToString());
          break;
      }

    foreach (var type in root.DescendantNodes().OfType<ExpressionSyntax>().Where(IsTested))
      if (WpfCode.TypeName(type) is { } name)
        result.Tested.Add(name);
    return result;

    // A variable of this name without a type that is known hides the others.
    void Note(string name, string? kind) => result.Variables[name] = result.Variables.TryGetValue(name, out var other) && other != kind ? null : kind;
  }

  /// <summary>The type an expression says it has.</summary>
  private static string? Given(ExpressionSyntax? value) => value switch {
    ParenthesizedExpressionSyntax inner => Given(inner.Expression),
    CastExpressionSyntax cast => WpfCode.TypeName(cast.Type),
    BinaryExpressionSyntax { RawKind: (int)SyntaxKind.AsExpression, Right: var type } => WpfCode.TypeName(type),
    ObjectCreationExpressionSyntax made => WpfCode.TypeName(made.Type),
    _ => null,
  };

  /// <summary>Whether something is the type of a test.</summary>
  internal static bool IsTested(ExpressionSyntax node) => node.Parent switch {
    BinaryExpressionSyntax { RawKind: (int)SyntaxKind.IsExpression or (int)SyntaxKind.AsExpression } test => test.Right == node,
    DeclarationPatternSyntax or TypePatternSyntax or RecursivePatternSyntax or TypeOfExpressionSyntax => true,
    ConstantPatternSyntax => node is IdentifierNameSyntax or MemberAccessExpressionSyntax,
    _ => false,
  };
}
