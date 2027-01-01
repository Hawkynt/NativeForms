using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Hawkynt.NativeForms.Design;

// UseVisualStyleBackColor decides in Windows Forms whether a button of the standard style shows its BackColor: setting the
// colour turns the switch off, and turning it on again brings the theme's face back (#1197). NativeForms has only the colour,
// so one the switch hides goes. A flat or popup button, and a check box or radio button that does not look like one, shows
// its BackColor whatever the switch says.
internal sealed partial class WinFormsRewriter {
  private const string BackColour = "BackColor";
  private const string BackColourSwitch = "UseVisualStyleBackColor";

  /// <summary>One place that sets (or, without a <paramref name="Value"/>, reads) a member that decides about a button's face.</summary>
  private readonly record struct ButtonLook(string Name, ExpressionSyntax? Value, SemanticModel Model, bool Designer) {
    /// <summary>What the switch is set to, or <see langword="null"/> where only the running program knows.</summary>
    public bool? On => this.Value is { } value && this.Model.GetConstantValue(value) is { HasValue: true, Value: bool on } ? on : null;
  }

  /// <summary>The colour or switch an assignment sets on a button.</summary>
  /// <param name="Name"><c>BackColor</c> or <c>UseVisualStyleBackColor</c>.</param>
  /// <param name="Key">The button (<see cref="ButtonKey(ExpressionSyntax?, SemanticModel)"/>).</param>
  /// <param name="Shows">Whether the switch decides about the face; <see langword="null"/> where the code changes the style or appearance.</param>
  /// <param name="Looks">Everything the class does to the face of that button.</param>
  private readonly record struct ButtonMember(string Name, string Key, bool? Shows, ButtonLook[] Looks) {
    /// <summary>Whether the code reads the colour.</summary>
    public bool IsRead => this.Looks.Any(static l => l is { Name: BackColour, Value: null });

    /// <summary>The settings of the switch that can hide a colour or show it again: what InitializeComponent does counts only for a colour of its own.</summary>
    public IEnumerable<ButtonLook> Switches {
      get {
        var own = this.Looks.Any(static l => l is { Name: BackColour, Value: not null, Designer: true });
        return this.Looks.Where(l => l.Name == BackColourSwitch && (!l.Designer || own && l.On == true));
      }
    }
  }

  private Dictionary<INamedTypeSymbol, ILookup<string, ButtonLook>>? _buttonLooks;

  /// <summary>Whether the assignment gives a button in InitializeComponent a colour it does not show, or the classic grey.</summary>
  private bool IsHiddenButtonColour(AssignmentExpressionSyntax node) {
    if (!_initializing || node.Parent is not { Parent: BlockSyntax block } statement || this.ButtonSetting(node) is not { Name: BackColour, Shows: true } button)
      return false;

    bool? on = false;
    foreach (var later in block.Statements.SkipWhile(s => s != statement).Skip(1))
      foreach (var set in later.DescendantNodes().OfType<AssignmentExpressionSyntax>())
        if (Member(set.Left) is var (receiver, name, _) && name is BackColour or BackColourSwitch && ButtonKey(receiver, model) == button.Key)
          on = set.Parent?.Parent != block ? null : name == BackColour ? false : new ButtonLook(name, set.Right, model, true).On;

    var item = button.Key.Length == 0 ? BackColour : button.Key + "." + BackColour;
    if (on == true) {
      this.Record(node, item, "Left out: UseVisualStyleBackColor is turned on after it, so Windows Forms shows the theme's face and not this colour."
        + (button.IsRead ? " The code reads the colour: it gets the one of the parent now." : ""), button.IsRead ? MigrationOutcome.NeedsAttention : MigrationOutcome.Adjusted);
      return true;
    }

    // Code that compares the colour goes on finding the one that was set.
    if (on != false || button.IsRead || !IsControlColour(node.Right))
      return false;

    this.Record(node, item, "Left out: SystemColors.Control is the default colour, so the button keeps the platform's face. Windows Forms draws a plain grey one; set another BackColor to paint the face.");
    return true;
  }

  /// <summary>Whether an assignment in code-behind gives a button the theme's face back.</summary>
  private bool IsButtonColourReset(AssignmentExpressionSyntax node)
    => !_initializing && this.ButtonSetting(node) is { Shows: true } button && (button.Name == BackColour
      ? IsControlColour(node.Right) && !button.IsRead
      : button.Looks.Any(static l => l is { Name: BackColour, Value: not null }) && button.Switches.All(static l => l.On == true));

  /// <summary>What to do about a switch in code-behind that goes although it changes what a button shows, or <see langword="null"/>.</summary>
  private string? LostButtonSwitch(AssignmentExpressionSyntax node)
    => !_initializing && this.ButtonSetting(node) is { Name: BackColourSwitch, Shows: not false } button
       && button.Looks.Any(static l => l is { Name: BackColour, Value: not null }) && button.Switches.Any(static l => l.On != false)
      ? "NativeForms has no such switch, and the button has a BackColor. Call ResetBackColor() where it is turned on, and set the BackColor again where it is turned off."
      : null;

  private ButtonMember? ButtonSetting(AssignmentExpressionSyntax node) {
    if (!node.IsKind(SyntaxKind.SimpleAssignmentExpression) || node.Parent is not ExpressionStatementSyntax
        || Member(node.Left) is not var (receiver, name, member) || name is not (BackColour or BackColourSwitch)
        || this.TierOwner(receiver, member, model.GetSymbolInfo(member).Symbol) is not { } owner || Simple(owner) is not ("Button" or "CheckBox" or "RadioButton")
        || ButtonKey(receiver, model) is not { } key
        || node.FirstAncestorOrSelf<TypeDeclarationSyntax>() is not { } declaration || model.GetDeclaredSymbol(declaration) is not { } type)
      return null;

    _buttonLooks ??= new(SymbolEqualityComparer.Default);
    if (!_buttonLooks.TryGetValue(type, out var all))
      _buttonLooks.Add(type, all = this.ButtonLooks(type));
    ButtonLook[] looks = [.. all[key]];

    var styled = Every("FlatStyle", "Standard", "Standard", "System", "Flat", "Popup");
    var button = Simple(owner) == "Button" ? true : Every("Appearance", "Normal", "Button", "Button", "Normal", "Normal");
    return new(name, key, styled == false || button == false ? false : styled is null || button is null ? null : true, looks);

    // Whether all the values are the first two names (true), the last two (false), or some of each or unknown (null).
    bool? Every(string of, string unset, string yes, string yesToo, string no, string noToo) {
      string[] names = [.. looks.Where(l => l.Name == of && l.Value is not null).Select(static l => DesignValue.LastIdentifier(l.Value!)).DefaultIfEmpty(unset)];
      return names.All(n => n == yes || n == yesToo) ? true : names.All(n => n == no || n == noToo) ? false : null;
    }
  }

  private ILookup<string, ButtonLook> ButtonLooks(INamedTypeSymbol type) {
    var found = new List<(string Key, ButtonLook Look)>();
    foreach (var part in type.DeclaringSyntaxReferences) {
      var of = part.SyntaxTree == model.SyntaxTree ? model : model.Compilation.GetSemanticModel(part.SyntaxTree);
      foreach (var node in part.GetSyntax().DescendantNodes().OfType<ExpressionSyntax>()) {
        if (node.Parent is MemberAccessExpressionSyntax outer && outer.Name == node || Member(node) is not var (receiver, name, _)
            || name is not (BackColour or BackColourSwitch or "FlatStyle" or "Appearance"))
          continue;

        var value = node.Parent is AssignmentExpressionSyntax set && set.Left == node ? set.Right : null;
        var key = receiver is null && value?.Parent is { Parent: InitializerExpressionSyntax { Parent: BaseObjectCreationExpressionSyntax creation } }
          ? creation.Parent switch {
            AssignmentExpressionSyntax { Left: var left } => ButtonKey(left, of),
            EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax variable } => ButtonKey(variable.Identifier.ValueText, of.GetDeclaredSymbol(variable)),
            _ => null,
          }
          : ButtonKey(receiver, of);
        if (key is not null)
          found.Add((key, new(name, value, of, node.FirstAncestorOrSelf<MethodDeclarationSyntax>()?.Identifier.ValueText == "InitializeComponent")));
      }
    }

    return found.ToLookup(static f => f.Key, static f => f.Look, StringComparer.Ordinal);
  }

  /// <summary>A name for the button that is the same all over the class: empty for the class itself, <see langword="null"/> where it has none.</summary>
  private static string? ButtonKey(ExpressionSyntax? receiver, SemanticModel of) => receiver switch {
    null or ThisExpressionSyntax or BaseExpressionSyntax => "",
    ParenthesizedExpressionSyntax inner => ButtonKey(inner.Expression, of),
    CastExpressionSyntax cast => ButtonKey(cast.Expression, of),
    IdentifierNameSyntax name => ButtonKey(name.Identifier.ValueText, of.GetSymbolInfo(name).Symbol),
    MemberAccessExpressionSyntax { Expression: var outer, Name.Identifier.ValueText: var name } => ButtonKey(outer, of) switch {
      null => null,
      "" => name,
      var before => before + "." + name,
    },
    _ => null,
  };

  // A local or a parameter is another one in each method.
  private static string ButtonKey(string name, ISymbol? symbol)
    => symbol is ILocalSymbol or IParameterSymbol ? $"{name}@{symbol.Locations[0].SourceTree?.FilePath}:{symbol.Locations[0].SourceSpan.Start}" : name;

  /// <summary>Whether the value is the default colour of a button: <c>SystemColors.Control</c> under any of its names.</summary>
  private static bool IsControlColour(ExpressionSyntax value) => value switch {
    ParenthesizedExpressionSyntax inner => IsControlColour(inner.Expression),
    InvocationExpressionSyntax { ArgumentList.Arguments: [{ Expression: MemberAccessExpressionSyntax known }] } call
      => DesignValue.LastIdentifier(call.Expression) == "FromKnownColor" && known.Name.Identifier.ValueText is "Control" or "ButtonFace",
    MemberAccessExpressionSyntax { Expression: var owner, Name.Identifier.ValueText: "Control" or "ButtonFace" } => DesignValue.LastIdentifier(owner) == "SystemColors",
    _ => false,
  };
}
