using System.Diagnostics.CodeAnalysis;
using System.Drawing;
using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Hawkynt.NativeForms.Design;

/// <summary>The members of elements in code (#491): <c>Content</c>, <c>IsChecked</c>, <c>Visibility</c>, <c>Children</c> and their like.</summary>
internal sealed partial class WpfCode {
  /// <summary>The class with what the converted code needs for them.</summary>
  internal const string Helper = "NativeFormsElements";

  /// <summary>The code of <see cref="Helper"/>.</summary>
  /// <param name="followsUser">Whether the project shows numbers and dates as the user has them, and not as in en-US.</param>
  internal static string HelperSource(bool followsUser) => $$"""
    using Hawkynt.NativeForms;

    /// <summary>What the code of the converted views needs for the contents of WPF's elements.</summary>
    internal static class {{Helper}} {
      /// <summary>A content as a caption: as WPF writes it, its access key _x as the mnemonic &amp;x, or without one.</summary>
      internal static string Caption(object value, bool hasKey = true) {
        if (value is Control)
          throw new System.ArgumentException("A control is no caption.", nameof(value));
        var text = Written(value);
        var result = new System.Text.StringBuilder(text.Length + 1);
        var key = hasKey;
        for (var i = 0; i < text.Length; ++i)
          if (text[i] == '_' && i + 1 < text.Length) {
            if (text[i + 1] == '_') {
              result.Append('_');
              ++i;
            } else if (key) {
              result.Append('&');
              key = false;
            }
          } else if (text[i] == '&' && hasKey)
            result.Append("&&");
          else
            result.Append(text[i]);
        return result.ToString();
      }

      [System.Obsolete("A control is no caption.", true)]
      internal static string Caption(Control value, bool hasKey = true) => throw new System.ArgumentException("A control is no caption.", nameof(value));

      /// <summary>The content a caption stands for; null without one.</summary>
      internal static object Content(string caption, bool hasKey = true) {
        if (string.IsNullOrEmpty(caption))
          return null;
        var result = new System.Text.StringBuilder(caption.Length + 1);
        for (var i = 0; i < caption.Length; ++i)
          if (caption[i] == '_' && i + 1 < caption.Length)
            result.Append("__");
          else if (caption[i] == '&' && hasKey && i + 1 < caption.Length)
            result.Append(caption[i + 1] == '&' ? caption[++i] : '_');
          else
            result.Append(caption[i]);
        return result.ToString();
      }

      /// <summary>Puts a control below the others of a converted StackPanel, or beside them.</summary>
      internal static void Stack(TableLayoutPanel panel, Control child, bool across) {
        var at = 0;
        foreach (Control other in panel.Controls)
          at = System.Math.Max(at, 1 + (across ? panel.GetColumn(other) : panel.GetRow(other)));
        panel.SuspendLayout();
        panel.CellLayout = TableLayoutPanelCellLayout.WindowsForms;
        // The last track has the rest of the room.
        if (across) {
          while (panel.ColumnStyles.Count < at)
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
          if (at == panel.ColumnStyles.Count || panel.ColumnStyles[at].SizeType != SizeType.AutoSize) {
            panel.ColumnStyles.Insert(at, new ColumnStyle(SizeType.AutoSize));
            panel.ColumnCount = System.Math.Max(panel.ColumnCount + 1, panel.ColumnStyles.Count);
          }
        } else {
          while (panel.RowStyles.Count < at)
            panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
          if (at == panel.RowStyles.Count || panel.RowStyles[at].SizeType != SizeType.AutoSize) {
            panel.RowStyles.Insert(at, new RowStyle(SizeType.AutoSize));
            panel.RowCount = System.Math.Max(panel.RowCount + 1, panel.RowStyles.Count);
          }
        }

        child.Anchor = across ? AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left : AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top;
        panel.Controls.Add(child, across ? at : 0, across ? 0 : at);
        panel.ResumeLayout(true);
      }

      private static string Written(object value) => value switch {
        null => "",
        string text => text,
        System.DateTime date => date.ToString(date.TimeOfDay == System.TimeSpan.Zero ? "d" : "g", _culture),
        System.IFormattable number => number.ToString(null, _culture),
        _ => value.ToString() ?? "",
      };

      /// <summary>{{(followsUser ? "The project sets WPF's culture to that of the user." : "WPF writes numbers and dates as in en-US unless it is told otherwise.")}}</summary>
      private static readonly System.Globalization.CultureInfo _culture = Culture();

      private static System.Globalization.CultureInfo Culture() {
        try {
          return {{(followsUser ? "System.Globalization.CultureInfo.CurrentCulture" : "System.Globalization.CultureInfo.GetCultureInfo(\"en-US\")")}};
        } catch (System.Globalization.CultureNotFoundException) {
          return System.Globalization.CultureInfo.InvariantCulture;
        }
      }
    }
    """;

  private readonly WpfElements _elements;
  private readonly WpfElements.FileTypes _file;
  private bool _isOfItem;

  /// <summary>The text blocks the code writes a text into that could have an <c>&amp;</c>.</summary>
  private HashSet<string> Texts { get; } = new(StringComparer.Ordinal);

  // --- types ---

  /// <summary>The name of a type of WPF, or of what could be one.</summary>
  internal static string? TypeName(SyntaxNode type) => type is NullableTypeSyntax { ElementType: var inner } ? TypeName(inner) : NameOf(type);

  /// <summary>The control a type is, where the code names it.</summary>
  private string? ElementType(ExpressionSyntax node, string name) {
    // The type and not the property of the window.
    if (name == "WindowState" && node.Parent is MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Normal" or "Minimized" or "Maximized" } access && access.Expression == node)
      return "FormWindowState";
    if (!IsType(node))
      return null;
    if (name == "Thickness")
      return "Padding";
    if (node.Parent is ObjectCreationExpressionSyntax made && made.Type == node)
      return this.IsOther(name) || WpfElements.MadeWith(name) is null ? null : WpfElements.Made(name).Type;
    if (this.TypeOf(name) is not { } type || WpfElements.IsTested(node) && type != name && _elements.IsShared(name, _file.Tested))
      return null;
    return type == "Control" && _isOfItem ? null : type;
  }

  /// <summary>Whether a name is that of a type by its place.</summary>
  private static bool IsType(ExpressionSyntax node) => WpfElements.IsTested(node) || node.Parent switch {
    CastExpressionSyntax cast => cast.Type == node,
    ForEachStatementSyntax loop => loop.Type == node,
    ObjectCreationExpressionSyntax or VariableDeclarationSyntax or ParameterSyntax or TypeArgumentListSyntax or ArrayTypeSyntax or NullableTypeSyntax or PropertyDeclarationSyntax or MethodDeclarationSyntax
      or LocalFunctionStatementSyntax or DefaultExpressionSyntax or DeclarationExpressionSyntax or TupleElementSyntax => true,
    _ => false,
  };

  private bool IsOther(string type) => _own.Contains(type) || _elements.IsOther(type);

  private string? TypeOf(string kind) => this.IsOther(kind) ? null : _elements.TypeOf(kind);

  private CodeElement? Typed(string? kind) => kind is not null && this.TypeOf(kind) is { } type ? new(kind, type) : null;

  /// <summary>The element an expression is; <see langword="null"/> when that is not known.</summary>
  private CodeElement? ElementOf(ExpressionSyntax? node) {
    switch (node) {
      case ParenthesizedExpressionSyntax inner:
        return this.ElementOf(inner.Expression);
      case ThisExpressionSyntax:
        return _elements.Self;
      case IdentifierNameSyntax { Identifier.ValueText: var name }:
        return _file.Variables.TryGetValue(name, out var kind) ? this.Variable(name, kind) : _own.Contains(name) ? null : _elements.Find(name);
      case MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax, Name.Identifier.ValueText: var name }:
        return _elements.Find(name) ?? (_file.Variables.TryGetValue(name, out var member) ? this.Variable(name, member) : null);
      case CastExpressionSyntax cast:
        return this.Typed(TypeName(cast.Type));
      case BinaryExpressionSyntax { RawKind: (int)SyntaxKind.AsExpression, Right: var type }:
        return this.Typed(TypeName(type));
      case ObjectCreationExpressionSyntax { Type: var type } when TypeName(type) is { } made && !this.IsOther(made) && WpfElements.MadeWith(made) is not null:
        return WpfElements.Made(made);
      case ElementAccessExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Children", Expression: var panel } } when this.ElementOf(panel) is { } holder && WpfElements.IsPanel(holder):
        return new("UIElement", "Control");
      default:
        return null;
    }
  }

  private CodeElement? Variable(string name, string? kind) => this.Typed(kind) is { } element ? element with { Name = null } : null;

  /// <summary>The member of an element an expression is.</summary>
  private bool IsMember(ExpressionSyntax node, [NotNullWhen(true)] out CodeElement? element, [NotNullWhen(true)] out string? property, out CodeValue value, out string target) {
    (element, property, value, target) = (null, null, default, "");
    switch (Bare(node)) {
      case MemberAccessExpressionSyntax { Expression: var owner, Name: IdentifierNameSyntax { Identifier.ValueText: var name } }:
        if (this.ElementOf(owner) is not { } found)
          return false;
        (property, value) = WpfElements.Member(element = found, name);
        target = property is null ? "" : this.Operand(owner) + ".";
        break;
      // The view's own; its other members have the names of types or of those of a form.
      case IdentifierNameSyntax { Identifier.ValueText: "Title" or "Topmost" or "IsEnabled" or "Background" or "Foreground" } own when !_own.Contains(own.Identifier.ValueText) && _elements.Find(own.Identifier.ValueText) is null && !IsNamePart(own):
        (property, value) = WpfElements.Member(element = _elements.Self, own.Identifier.ValueText);
        break;
      default:
        return false;
    }

    return property is not null;
  }

  /// <summary>Whether an identifier is the name of a member of something else.</summary>
  private static bool IsNamePart(IdentifierNameSyntax node) => node.Parent switch {
    MemberAccessExpressionSyntax access => access.Name == node,
    MemberBindingExpressionSyntax or NameColonSyntax or NameEqualsSyntax or QualifiedNameSyntax or VariableDeclarationSyntax or ParameterSyntax or CastExpressionSyntax or ObjectCreationExpressionSyntax => true,
    AssignmentExpressionSyntax { Parent: InitializerExpressionSyntax } assignment => assignment.Left == node,
    _ => false,
  };

  private bool IsCheck(ExpressionSyntax node, out string target, out bool hasThreeStates) {
    hasThreeStates = false;
    if (!this.IsMember(node, out var element, out _, out var value, out target) || value != CodeValue.Check)
      return false;
    hasThreeStates = _elements.HasThreeStates(element, _file.HasThreeStates);
    return true;
  }

  // --- reading ---

  /// <summary>A member that is read; <see langword="null"/> for one that stays as it is.</summary>
  private ExpressionSyntax? Read(ExpressionSyntax node) {
    if (node is MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Value", Expression: var checkedValue } && this.IsCheck(checkedValue, out var box, out _))
      return Code(box + "Checked", node);
    if (this.Controls(node) is { } controls)
      return controls;
    if (!this.IsMember(node, out var element, out var property, out var value, out var target))
      return null;

    return value switch {
      CodeValue.Same => Code(target + property, node),
      CodeValue.Caption => Code($"{Helper}.Content({target}{property})", node),
      CodeValue.PlainCaption => Code($"{Helper}.Content({target}{property}, false)", node),
      CodeValue.Check => Code(_elements.HasThreeStates(element, _file.HasThreeStates) ? $"({target}CheckState == CheckState.Indeterminate ? (bool?)null : {target}Checked)" : $"((bool?){target}Checked)", node),
      _ => null,
    };
  }

  /// <summary>The controls of a panel, for what its children can do as well.</summary>
  private ExpressionSyntax? Controls(ExpressionSyntax node)
    => node is MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Children", Expression: var panel } && this.ElementOf(panel) is { } element && WpfElements.IsPanel(element)
      && node.Parent switch {
        MemberAccessExpressionSyntax { Name.Identifier.ValueText: var used } => used is "Clear" or "Count" or "Remove" or "RemoveAt" or "Contains" or "IndexOf",
        ElementAccessExpressionSyntax or ForEachStatementSyntax => true,
        _ => false,
      } ? Code(this.Operand(panel) + ".Controls", node) : null;

  /// <summary>A comparison of a member with a constant.</summary>
  private ExpressionSyntax? Compared(BinaryExpressionSyntax node) {
    var isEqual = node.IsKind(SyntaxKind.EqualsExpression);
    if (node.IsKind(SyntaxKind.CoalesceExpression) && node.Right.Kind() is SyntaxKind.FalseLiteralExpression or SyntaxKind.TrueLiteralExpression && this.IsCheck(node.Left, out var given, out var hasThree))
      return !hasThree ? Code(given + "Checked", node) : node.Right.IsKind(SyntaxKind.FalseLiteralExpression) ? Code($"({given}CheckState == CheckState.Checked)", node) : Code($"{given}Checked", node);
    if (!isEqual && !node.IsKind(SyntaxKind.NotEqualsExpression))
      return null;

    foreach (var (side, other) in new[] { (node.Left, node.Right), (node.Right, node.Left) }) {
      if (this.IsCheck(side, out var target, out var hasThreeStates)) {
        if (hasThreeStates && other.Kind() switch { SyntaxKind.TrueLiteralExpression => "Checked", SyntaxKind.FalseLiteralExpression => "Unchecked", SyntaxKind.NullLiteralExpression => "Indeterminate", _ => null } is { } state)
          return Code($"({target}CheckState {node.OperatorToken.Text} CheckState.{state})", node);
        if (!hasThreeStates && other.Kind() is SyntaxKind.TrueLiteralExpression or SyntaxKind.FalseLiteralExpression)
          return Code($"{(isEqual == other.IsKind(SyntaxKind.TrueLiteralExpression) ? "" : "!")}{target}Checked", node);
      } else if (this.IsMember(side, out _, out var property, out var value, out target)) {
        if (value == CodeValue.Visible && IsVisibility(other, out var shown))
          return Code($"{(isEqual == (shown == "Visible") ? "" : "!")}{target}{property}", node);
        // The same literal is the same object in WPF.
        if (value is CodeValue.Caption or CodeValue.PlainCaption && other is LiteralExpressionSyntax { RawKind: (int)SyntaxKind.StringLiteralExpression }) {
          var text = Code($"(string){this.Read(Bare(side))!.WithoutTrivia()}", side);
          return side == node.Left ? node.Update(text, node.OperatorToken, other) : node.Update(other, node.OperatorToken, text);
        }
      }
    }

    return null;
  }

  private bool IsVisibility(ExpressionSyntax node, [NotNullWhen(true)] out string? state) {
    state = Bare(node) is MemberAccessExpressionSyntax { Name.Identifier.ValueText: ("Visible" or "Hidden" or "Collapsed") and var name, Expression: var type } && this.IsWpf(type, "Visibility") ? name : null;
    return state is not null;
  }

  /// <summary>What comes after <c>?.</c>: a <c>bool</c> can be <see langword="null"/> there by itself.</summary>
  public override SyntaxNode? VisitMemberBindingExpression(MemberBindingExpressionSyntax node) {
    if (node.Ancestors().OfType<ConditionalAccessExpressionSyntax>().FirstOrDefault(c => c.WhenNotNull.Span.Contains(node.Span)) is { } access && this.ElementOf(access.Expression) is { } element
        && WpfElements.Member(element, node.Name.Identifier.ValueText) is ({ } property, (CodeValue.Same or CodeValue.Check) and var value)
        && (value == CodeValue.Same || access.WhenNotNull == node && !_elements.HasThreeStates(element, _file.HasThreeStates)))
      return node.WithName(SyntaxFactory.IdentifierName(property).WithTriviaFrom(node.Name));
    return base.VisitMemberBindingExpression(node);
  }

  // --- writing ---

  /// <summary>An assignment to a member of an element; <see langword="null"/> for one that stays as it is.</summary>
  private ExpressionSyntax? Written(AssignmentExpressionSyntax node) {
    if (node.Kind() is SyntaxKind.AddAssignmentExpression or SyntaxKind.SubtractAssignmentExpression && this.EventOf(node.Left) is { } renamed)
      return node.Update(renamed, node.OperatorToken, (ExpressionSyntax)this.Visit(node.Right));

    CodeElement? element;
    string? property;
    CodeValue value;
    var target = "";
    if (node is { Left: IdentifierNameSyntax { Identifier.ValueText: var name }, Parent: InitializerExpressionSyntax { Parent: ObjectCreationExpressionSyntax made } }) {
      if ((element = this.ElementOf(made)) is null)
        return null;
      (property, value) = WpfElements.Member(element, name);
      if (property is null)
        return null;
    } else if (!this.IsMember(node.Left, out element, out property, out value, out target))
      return this.PlainText(node);

    var isSimple = node.IsKind(SyntaxKind.SimpleAssignmentExpression);
    if (!isSimple && value != CodeValue.Same && !(value is CodeValue.Caption or CodeValue.PlainCaption && node.IsKind(SyntaxKind.AddAssignmentExpression)))
      return null;

    string? right;
    switch (value) {
      case CodeValue.Same:
        return node.Update(Code(target + property, node.Left), node.OperatorToken, (ExpressionSyntax)this.Visit(node.Right));

      case CodeValue.Caption or CodeValue.PlainCaption when !isSimple:
        var whole = value == CodeValue.Caption ? "" : ", false";
        return Code($"{target}{property} = {Helper}.Caption({Helper}.Content({target}{property}{whole}) + {this.Parenthesized(node.Right)}{whole})", node);

      case CodeValue.Caption or CodeValue.PlainCaption:
        right = this.Caption(node.Right, value == CodeValue.Caption);
        break;

      case CodeValue.Check:
        var hasThreeStates = _elements.HasThreeStates(element, _file.HasThreeStates);
        if (node.Right.IsKind(SyntaxKind.NullLiteralExpression))
          (property, right) = element.Type == "CheckBox" ? ("CheckState", "CheckState.Indeterminate") : (property, "false");
        else if (node.Right.Kind() is SyntaxKind.TrueLiteralExpression or SyntaxKind.FalseLiteralExpression)
          right = node.Right.WithoutTrivia().ToString();
        else if (hasThreeStates)
          (property, right) = ("CheckState", $"((bool?){this.Parenthesized(node.Right)}) switch {{ true => CheckState.Checked, false => CheckState.Unchecked, _ => CheckState.Indeterminate }}");
        else
          right = $"{(Bare(node.Right) is InvocationExpressionSyntax or IdentifierNameSyntax ? this.Visit(Bare(node.Right)).WithoutTrivia().ToString() : this.Parenthesized(node.Right))} == true";
        break;

      case CodeValue.Visible:
        right = this.Shown(node.Right);
        break;

      default:
        right = _elements.FollowsTheme(element, property) ? null : this.Colour(node.Right, element, property);
        break;
    }

    return right is null ? null : node.Update(Code(target + property, node.Left), node.OperatorToken, Code(right, node.Right));
  }

  private string Parenthesized(ExpressionSyntax node) => $"({this.Visit(Bare(node)).WithoutTrivia()})";

  private ExpressionSyntax? EventOf(ExpressionSyntax node) => node switch {
    IdentifierNameSyntax { Identifier.ValueText: var name } when !_own.Contains(name) && _elements.Find(name) is null && WpfElements.Event(_elements.Self, name) is { } own => Code(own, node),
    MemberAccessExpressionSyntax { Name.Identifier.ValueText: var name, Expression: var owner } when this.ElementOf(owner) is { } element && WpfElements.Event(element, name) is { } other => Code($"{this.Operand(owner)}.{other}", node),
    _ => null,
  };

  /// <summary>A content as a caption.</summary>
  private string? Caption(ExpressionSyntax node, bool hasKey) => Bare(node) switch {
    LiteralExpressionSyntax { RawKind: (int)SyntaxKind.NullLiteralExpression } => "\"\"",
    LiteralExpressionSyntax { RawKind: (int)SyntaxKind.StringLiteralExpression, Token.ValueText: var text } => text.AsSpan().IndexOfAny('_', '&') < 0 ? node.WithoutTrivia().ToString()
      : SymbolDisplay.FormatLiteral(hasKey ? MarkupView.AccessKey(text) : MarkupView.AccessKey(text, false).Replace("&&", "&", StringComparison.Ordinal), true),
    ConditionalExpressionSyntax choice when this.Caption(choice.WhenTrue, hasKey) is { } yes && this.Caption(choice.WhenFalse, hasKey) is { } no => $"{this.Visit(choice.Condition).WithoutTrivia()} ? {yes} : {no}",
    // An element in another one.
    ObjectCreationExpressionSyntax { Type: var type } when TypeName(type) is { } made && !this.IsOther(made) && (this.TypeOf(made) is not null || WpfElements.MadeWith(made) is not null) => null,
    var other when this.ElementOf(other) is not null => null,
    _ => $"{Helper}.Caption({this.Visit(node).WithoutTrivia()}{(hasKey ? "" : ", false")})",
  };

  /// <summary>A visibility as a <c>bool</c>.</summary>
  private string? Shown(ExpressionSyntax node) {
    if (this.IsVisibility(node, out var state)) {
      if (state == "Hidden")
        this.Notes.Add("Visibility.Hidden takes the control out of its panel here, which leaves no gap.");
      return state == "Visible" ? "true" : "false";
    }

    return Bare(node) switch {
      ConditionalExpressionSyntax choice when this.Shown(choice.WhenTrue) is { } yes && this.Shown(choice.WhenFalse) is { } no => $"{this.Visit(choice.Condition).WithoutTrivia()} ? {yes} : {no}",
      AssignmentExpressionSyntax other when this.IsMember(other.Left, out _, out _, out var value, out _) && value == CodeValue.Visible && this.Written(other) is { } assigned => assigned.WithoutTrivia().ToString(),
      var other when this.IsMember(other, out _, out var property, out var value, out var target) && value == CodeValue.Visible => target + property,
      _ => null,
    };
  }

  /// <summary>A brush as a colour; <see langword="null"/> for one that has several, or is not known.</summary>
  private string? Colour(ExpressionSyntax node, CodeElement element, string property) {
    switch (Bare(node)) {
      case LiteralExpressionSyntax { RawKind: (int)SyntaxKind.NullLiteralExpression }:
        return Nothing();
      case ConditionalExpressionSyntax choice when this.Colour(choice.WhenTrue, element, property) is { } yes && this.Colour(choice.WhenFalse, element, property) is { } no:
        return $"{this.Visit(choice.Condition).WithoutTrivia()} ? {yes} : {no}";
      case MemberAccessExpressionSyntax { Name.Identifier.ValueText: var name, Expression: var type } when this.IsMedia(type, "Brushes"):
        return Known(name);
      case ObjectCreationExpressionSyntax { ArgumentList.Arguments: [{ Expression: var colour }], Initializer: null, Type: var type } when this.IsMedia(type, "SolidColorBrush"):
        return colour switch {
          MemberAccessExpressionSyntax { Name.Identifier.ValueText: var name, Expression: var colours } when this.IsMedia(colours, "Colors") => Known(name),
          InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: ("FromRgb" or "FromArgb") and var how, Expression: var owner }, ArgumentList.Arguments: var parts } when this.IsMedia(owner, "Color")
            && (how == "FromRgb" ? parts.Count == 3 : parts.Count == 4 && parts[0].Expression is LiteralExpressionSyntax { Token.Value: 255 })
            => $"System.Drawing.Color.FromArgb({string.Join(", ", parts.Skip(parts.Count - 3).Select(p => this.Visit(p).WithoutTrivia()))})",
          _ => null,
        };
      default:
        return null;
    }

    string? Nothing() => property == "ForeColor" || WpfElements.IsClear(element) ? "System.Drawing.Color.Empty" : element.Type == "Button" ? "System.Drawing.Color.Transparent" : null;
    string? Known(string name) => name == "Transparent" ? property == "ForeColor" ? null : Nothing()
      : Enum.TryParse<KnownColor>(name, out var colour) && !Color.FromKnownColor(colour).IsSystemColor ? "System.Drawing.Color." + name : null;
  }

  private bool IsMedia(SyntaxNode node, string type) => node is IdentifierNameSyntax { Identifier.ValueText: var name } ? name == type && !_own.Contains(type) : Text(node) == "System.Windows.Media." + type;

  /// <summary>Notes a text block that gets a text from code: it has no access keys.</summary>
  private ExpressionSyntax? PlainText(AssignmentExpressionSyntax node) {
    if (node.Left is MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Text", Expression: var owner } && this.ElementOf(owner) is { Kind: "TextBlock", Type: "Label", Name: { } name }
        && (node.Right is not LiteralExpressionSyntax literal || literal.Token.ValueText.Contains('&')))
      this.Texts.Add(name);
    return null;
  }

  // --- statements and calls ---

  /// <summary>A statement that is another one here.</summary>
  private StatementSyntax? Statement(ExpressionStatementSyntax node) {
    var code = node.Expression switch {
      AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.SimpleAssignmentExpression, Left: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "ItemsSource", Expression: var list }, Right: var items } when this.ElementOf(list) is { } element && WpfElements.IsList(element)
        => $"{this.Operand(list)}.SetDataSource({this.Visit(items).WithoutTrivia()}, false)",
      InvocationExpressionSyntax { ArgumentList.Arguments: [{ Expression: var child }], Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Add", Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Children", Expression: var panel } } } when this.ElementOf(panel) is { } holder
        => this.Added(holder, this.Operand(panel), child),
      InvocationExpressionSyntax { ArgumentList.Arguments: [{ Expression: var child }, { Expression: var at }], Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: ("SetLeft" or "SetTop") and var side, Expression: var canvas } } when this.IsWpf(canvas, "Canvas")
        => $"{this.Operand(child)}.{side[3..]} = {(at is LiteralExpressionSyntax { Token.Value: int whole } ? whole.ToString(CultureInfo.InvariantCulture) : $"(int)System.Math.Round((double){this.Parenthesized(at)})")}",
      _ => null,
    };
    return code is null ? null : node.WithExpression(Code(code, node.Expression));
  }

  private string? Added(CodeElement panel, string target, ExpressionSyntax child) => panel switch {
    { Kind: "StackPanel" or "VirtualizingStackPanel", Element: { } known } => $"{Helper}.Stack({target}, {this.Visit(child).WithoutTrivia()}, {(known.Get("Orientation") == "Horizontal" ? "true" : "false")})",
    { Kind: "WrapPanel" or "Canvas", Element: not null } => $"{target}.Controls.Add({this.Visit(child).WithoutTrivia()})",
    _ => null,
  };

  /// <summary>A call that is another expression here.</summary>
  private ExpressionSyntax? Called(InvocationExpressionSyntax node, ExpressionSyntax target, string member) => member switch {
    "GetValueOrDefault" when node.ArgumentList.Arguments.Count == 0 && this.IsCheck(target, out var box, out var hasThreeStates) => Code(hasThreeStates ? $"({box}CheckState == CheckState.Checked)" : box + "Checked", node),
    "GetLeft" or "GetTop" when node.ArgumentList.Arguments is [{ Expression: var child }] && this.IsWpf(target, "Canvas") => Code($"((double){this.Operand(child)}.{member[3..]})", node),
    _ => null,
  };

  /// <summary>A control made in code: as large as what it shows, unless the code gives it a size.</summary>
  public override SyntaxNode? VisitObjectCreationExpression(ObjectCreationExpressionSyntax node) {
    var result = (ObjectCreationExpressionSyntax)base.VisitObjectCreationExpression(node)!;
    if (TypeName(node.Type) is not { } kind || this.IsOther(kind) || WpfElements.MadeWith(kind) is not { Length: > 0 } settings || node.ArgumentList?.Arguments.Count > 0)
      return result;

    var set = node.Initializer?.Expressions.OfType<AssignmentExpressionSyntax>().Select(static a => a.Left.ToString()).ToHashSet() ?? [];
    var name = node.Parent switch {
      EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax variable } => variable.Identifier.ValueText,
      AssignmentExpressionSyntax { Left: MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax, Name: var own } } => own.Identifier.ValueText,
      AssignmentExpressionSyntax assignment => assignment.Left.ToString(),
      _ => "",
    };
    var isSized = set.Contains("Width") || set.Contains("Height") || _file.Sized.Contains(name);
    var more = settings.Where(s => s.Split(' ')[0] is var member && !set.Contains(member) && !(isSized && member == "AutoSize")).Select(static s => SyntaxFactory.ParseExpression(s)).ToArray();
    if (more.Length == 0)
      return result;
    if (result.Initializer is { } given)
      return result.WithInitializer(given.WithExpressions(given.Expressions.InsertRange(0, more.Select(static m => m.WithLeadingTrivia(SyntaxFactory.Space)))));
    return Code($"new {result.Type.WithoutTrivia()} {{ {string.Join(", ", more.Select(static m => m.ToString()))} }}", node);
  }
}
