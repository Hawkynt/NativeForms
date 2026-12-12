using Microsoft.CodeAnalysis;
using Hawkynt.NativeForms.ComponentModel;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Hawkynt.NativeForms.Design;

/// <summary>
/// A data binding of the designed form, kept in <c>InitializeComponent</c> as one <c>Bind</c> statement in
/// the toolkit's lambda form (<see cref="BindingExtensions"/>), against a view-model member the code-behind
/// declares. The designer never creates the view model; it only writes the statement.
/// </summary>
/// <remarks>
/// <para>A one-way binding (<see cref="BindingMode.OneWay"/>, <see cref="BindingMode.OneTime"/>) is written
/// as <c>this.nameLabel.Bind(this.ViewModel, nameof(PersonViewModel.Name), m =&gt; m.Name, (c, v) =&gt; c.Text = v);</c>.
/// A binding that writes back (<see cref="BindingMode.TwoWay"/>, <see cref="BindingMode.OneWayToSource"/>)
/// adds the write-back, the read of the control and its change event:
/// <c>(m, v) =&gt; m.Name = v, c =&gt; c.Text, (c, h) =&gt; c.TextChanged += h, (c, h) =&gt; c.TextChanged -= h, BindingMode.TwoWay</c>.</para>
/// <para>Any other shape of <c>Bind</c> statement is kept verbatim and listed in
/// <see cref="DesignDocument.UnmodeledBindings"/>.</para>
/// </remarks>
/// <param name="Target">The bound component, or <see cref="DesignDocument.RootName"/> for the form.</param>
/// <param name="TargetProperty">The control property the value goes to (<c>Text</c>).</param>
/// <param name="Source">The member of the designed type that holds the view model (<c>ViewModel</c>).</param>
/// <param name="SourcePath">The property path on the view model (<c>Name</c>, <c>Address.City</c>); its first
/// segment is the property whose change notifications refresh the control.</param>
/// <param name="Mode">The flow direction.</param>
/// <param name="SourceType">The view model's type for <c>nameof(SourceType.Property)</c>, or <see langword="null"/>
/// to name the property with a string literal.</param>
/// <param name="TargetChangedEvent">The control event that reports edits, for the modes that write back;
/// <see langword="null"/> means <c>TargetProperty + "Changed"</c> (<c>TextChanged</c>).</param>
/// <param name="Converter">A method of the designed type that converts the source value for the control
/// (<c>this.FormatName(m.Name)</c>), or <see langword="null"/>.</param>
/// <param name="ConvertBack">A method that converts an edited control value for the source, or <see langword="null"/>.</param>
/// <param name="DefaultValue">The <c>defaultValue:</c> argument as code, or <see langword="null"/>.</param>
/// <param name="NullReplacement">The <c>nullReplacement:</c> argument as code, or <see langword="null"/>.</param>
public sealed record DesignBinding(
  string Target,
  string TargetProperty,
  string Source,
  string SourcePath,
  BindingMode Mode = BindingMode.OneWay,
  string? SourceType = null,
  string? TargetChangedEvent = null,
  string? Converter = null,
  string? ConvertBack = null,
  string? DefaultValue = null,
  string? NullReplacement = null) {
  /// <summary>Whether the mode writes control edits back to the source.</summary>
  public bool WritesBack => this.Mode is BindingMode.TwoWay or BindingMode.OneWayToSource;

  /// <summary>The change event the binding listens to on the control when it writes back.</summary>
  public string ChangedEvent => this.TargetChangedEvent ?? this.TargetProperty + "Changed";

  /// <summary>The view-model property whose change notifications refresh the control.</summary>
  public string SourceProperty => this.SourcePath.Split('.')[0];

  /// <summary>Checks the names and expressions before the binding is written.</summary>
  /// <exception cref="ArgumentException">A name is not an identifier or an expression does not parse.</exception>
  internal void Validate() {
    ArgumentNullException.ThrowIfNull(this.Target);
    CodeNames.ThrowIfInvalid(this.TargetProperty, nameof(this.TargetProperty));
    CodeNames.ThrowIfInvalid(this.Source, nameof(this.Source));
    CodeNames.ThrowIfInvalidPath(this.SourcePath, nameof(this.SourcePath));
    if (this.SourceType is not null)
      CodeNames.ThrowIfInvalidType(this.SourceType, nameof(this.SourceType));
    if (this.TargetChangedEvent is not null)
      CodeNames.ThrowIfInvalid(this.TargetChangedEvent, nameof(this.TargetChangedEvent));
    if (this.Converter is not null)
      CodeNames.ThrowIfInvalid(this.Converter, nameof(this.Converter));
    if (this.ConvertBack is not null)
      CodeNames.ThrowIfInvalid(this.ConvertBack, nameof(this.ConvertBack));
    if (!Enum.IsDefined(this.Mode))
      throw new ArgumentException($"'{this.Mode}' is not a binding mode.", nameof(this.Mode));

    ThrowIfNotExpression(this.DefaultValue, nameof(this.DefaultValue));
    ThrowIfNotExpression(this.NullReplacement, nameof(this.NullReplacement));
  }

  private static void ThrowIfNotExpression(string? code, string parameter) {
    if (code is null)
      return;

    var expression = SyntaxFactory.ParseExpression(code);
    if (code.Trim().Length == 0 || expression.ContainsDiagnostics || expression.FullSpan.Length != code.Length)
      throw new ArgumentException($"'{code}' is not an expression.", parameter);
  }

  /// <summary>
  /// The statement's code. <paramref name="reference"/> writes a member of the designed type
  /// (<c>this.x</c> or <c>x</c>); <paramref name="target"/> is the target as code.
  /// </summary>
  internal string Render(Func<string, string> reference, string target) {
    var name = this.SourceType is { } type ? $"nameof({type}.{CodeNames.Escape(this.SourceProperty)})" : SymbolDisplay.FormatLiteral(this.SourceProperty, true);
    var path = CodeNames.EscapePath(this.SourcePath);
    var get = this.Converter is { } converter ? $"m => {reference(converter)}(m.{path})" : $"m => m.{path}";
    var property = CodeNames.Escape(this.TargetProperty);
    var parts = new List<string> { reference(this.Source), name, get, $"(c, v) => c.{property} = v" };
    if (this.WritesBack) {
      var back = this.ConvertBack is { } convertBack ? $"{reference(convertBack)}(v)" : "v";
      var changed = CodeNames.Escape(this.ChangedEvent);
      parts.Add($"(m, v) => m.{path} = {back}");
      parts.Add($"c => c.{property}");
      parts.Add($"(c, h) => c.{changed} += h");
      parts.Add($"(c, h) => c.{changed} -= h");
      parts.Add("BindingMode." + this.Mode);
    } else if (this.Mode != BindingMode.OneWay)
      parts.Add("BindingMode." + this.Mode);

    if (this.DefaultValue is { } fallback)
      parts.Add("defaultValue: " + fallback.Trim());
    if (this.NullReplacement is { } replacement)
      parts.Add("nullReplacement: " + replacement.Trim());

    return $"{target}.Bind({string.Join(", ", parts)});";
  }

  /// <summary>
  /// Reads a <c>Bind</c> call in the shape <see cref="Render"/> writes, with any parameter names; anything
  /// else gives <see langword="null"/>.
  /// </summary>
  /// <param name="invocation">The call.</param>
  /// <param name="target">The component it is called on.</param>
  /// <param name="member">Names a member of the designed type that is no component (<c>this.ViewModel</c>,
  /// <c>ViewModel</c>), or gives <see langword="null"/>.</param>
  internal static DesignBinding? TryParse(InvocationExpressionSyntax invocation, string target, Func<ExpressionSyntax, string?> member) {
    List<ExpressionSyntax> positional = [];
    string? defaultValue = null, nullReplacement = null;
    ExpressionSyntax? namedMode = null;
    foreach (var argument in invocation.ArgumentList.Arguments) {
      if (!argument.RefKindKeyword.IsKind(SyntaxKind.None))
        return null;

      switch (argument.NameColon?.Name.Identifier.ValueText) {
        case null when defaultValue is null && nullReplacement is null && namedMode is null:
          positional.Add(argument.Expression);
          break;
        case "defaultValue" when defaultValue is null:
          defaultValue = argument.Expression.ToString();
          break;
        case "nullReplacement" when nullReplacement is null:
          nullReplacement = argument.Expression.ToString();
          break;
        case "mode" when namedMode is null:
          namedMode = argument.Expression;
          break;
        default:
          return null;
      }
    }

    var writesBack = positional.Count is 8 or 9;
    if (!writesBack && positional.Count is not (4 or 5))
      return null;

    var modeExpression = positional.Count is 5 or 9 ? positional[^1] : namedMode;
    if (modeExpression is not null && namedMode is not null && positional.Count is 5 or 9)
      return null;

    var mode = writesBack ? BindingMode.TwoWay : BindingMode.OneWay;
    if (modeExpression is not null) {
      if (modeExpression is not MemberAccessExpressionSyntax { Name: IdentifierNameSyntax modeName }
          || !Enum.TryParse<BindingMode>(modeName.Identifier.ValueText, out mode)
          || !DesignValue.LastIdentifier(((MemberAccessExpressionSyntax)modeExpression).Expression).Equals("BindingMode", StringComparison.Ordinal))
        return null;
    }

    if ((mode is BindingMode.TwoWay or BindingMode.OneWayToSource) != writesBack)
      return null;

    if (member(positional[0]) is not { } source)
      return null;

    // The notification name: nameof(Type.Property), nameof(Property) or "Property".
    string? sourceType = null;
    string property;
    switch (positional[1]) {
      case InvocationExpressionSyntax { Expression: IdentifierNameSyntax { Identifier.ValueText: "nameof" }, ArgumentList.Arguments: [var only] }:
        if (only.Expression is MemberAccessExpressionSyntax { Name: IdentifierNameSyntax last } qualified) {
          sourceType = qualified.Expression.ToString();
          property = last.Identifier.ValueText;
        } else if (only.Expression is IdentifierNameSyntax bare)
          property = bare.Identifier.ValueText;
        else
          return null;

        break;
      case LiteralExpressionSyntax literal when literal.IsKind(SyntaxKind.StringLiteralExpression):
        property = literal.Token.ValueText;
        break;
      default:
        return null;
    }

    // m => m.Path, or m => this.Convert(m.Path).
    if (positional[2] is not SimpleLambdaExpressionSyntax { Body: ExpressionSyntax getBody } get)
      return null;

    string? converter = null;
    if (getBody is InvocationExpressionSyntax { ArgumentList.Arguments: [{ NameColon: null } convertedArgument] } convert && member(convert.Expression) is { } converterName) {
      converter = converterName;
      getBody = convertedArgument.Expression;
    }

    if (PathOn(getBody, get.Parameter.Identifier.ValueText) is not { } path || path.Split('.')[0] != property)
      return null;

    // (c, v) => c.Property = v.
    if (Setter(positional[3]) is not var (targetProperty, _) || targetProperty is null)
      return null;

    string? changedEvent = null, convertBack = null;
    if (writesBack) {
      // (m, v) => m.Path = v, or = this.ConvertBack(v).
      if (positional[4] is not ParenthesizedLambdaExpressionSyntax { ParameterList.Parameters: [var m, var v], Body: AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.SimpleAssignmentExpression } write }
          || PathOn(write.Left, m.Identifier.ValueText) != path)
        return null;

      var written = write.Right;
      if (written is InvocationExpressionSyntax { ArgumentList.Arguments: [{ NameColon: null } backArgument] } back && member(back.Expression) is { } backName) {
        convertBack = backName;
        written = backArgument.Expression;
      }

      if (written is not IdentifierNameSyntax writtenValue || writtenValue.Identifier.ValueText != v.Identifier.ValueText)
        return null;

      // c => c.Property.
      if (positional[5] is not SimpleLambdaExpressionSyntax { Body: ExpressionSyntax read } getTarget
          || PathOn(read, getTarget.Parameter.Identifier.ValueText) != targetProperty)
        return null;

      // (c, h) => c.Changed += h and (c, h) => c.Changed -= h.
      var subscribed = Subscription(positional[6], SyntaxKind.AddAssignmentExpression);
      var unsubscribed = Subscription(positional[7], SyntaxKind.SubtractAssignmentExpression);
      if (subscribed is null || subscribed != unsubscribed)
        return null;

      changedEvent = subscribed == targetProperty + "Changed" ? null : subscribed;
    }

    return new(target, targetProperty, source, path, mode, sourceType, changedEvent, converter, convertBack, defaultValue, nullReplacement);
  }

  /// <summary>The member path of <c>p.A.B</c> on the lambda parameter <paramref name="parameter"/>.</summary>
  private static string? PathOn(ExpressionSyntax expression, string parameter) {
    List<string> segments = [];
    var current = expression;
    while (current is MemberAccessExpressionSyntax { RawKind: (int)SyntaxKind.SimpleMemberAccessExpression, Name: IdentifierNameSyntax name } access) {
      segments.Insert(0, name.Identifier.ValueText);
      current = access.Expression;
    }

    return current is IdentifierNameSyntax root && root.Identifier.ValueText == parameter && segments.Count > 0 ? string.Join('.', segments) : null;
  }

  /// <summary>The property of <c>(c, v) =&gt; c.Property = v</c>.</summary>
  private static (string? Property, string? Value)? Setter(ExpressionSyntax expression)
    => expression is ParenthesizedLambdaExpressionSyntax { ParameterList.Parameters: [var c, var v], Body: AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.SimpleAssignmentExpression } assignment }
       && assignment.Right is IdentifierNameSyntax value && value.Identifier.ValueText == v.Identifier.ValueText
       && PathOn(assignment.Left, c.Identifier.ValueText) is { } property && !property.Contains('.')
        ? (property, value.Identifier.ValueText)
        : null;

  /// <summary>The event of <c>(c, h) =&gt; c.Event += h</c> (or <c>-=</c>).</summary>
  private static string? Subscription(ExpressionSyntax expression, SyntaxKind kind) {
    if (expression is not ParenthesizedLambdaExpressionSyntax { ParameterList.Parameters: [var c, var h], Body: AssignmentExpressionSyntax assignment }
        || !assignment.IsKind(kind)
        || assignment.Right is not IdentifierNameSyntax handler
        || handler.Identifier.ValueText != h.Identifier.ValueText)
      return null;

    return PathOn(assignment.Left, c.Identifier.ValueText) is { } name && !name.Contains('.') ? name : null;
  }
}
