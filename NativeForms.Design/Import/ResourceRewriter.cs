using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Hawkynt.NativeForms.Design;

/// <summary>Replace recognized resource calls before the WinForms API fallback pass.</summary>
internal sealed class ResourceRewriter(string file, FormResources? form, Dictionary<string, string> properties, IReadOnlySet<string> forms, MigrationReport report) : CSharpSyntaxRewriter {
  private const string Drawing = "global::Hawkynt.NativeForms.Drawing.";
  private readonly Dictionary<string, ImportedImages> _lists = new(StringComparer.Ordinal);
  private readonly Dictionary<(string Field, int Index), string> _keys = [];
  private readonly HashSet<string> _managers = new(StringComparer.Ordinal);
  private readonly Dictionary<string, string> _fieldTypes = new(StringComparer.Ordinal);
  private int _icon;

  internal string Rewrite(CompilationUnitSyntax root) {
    var before = root.ToFullString();
    foreach (var declaration in root.DescendantNodes().OfType<FieldDeclarationSyntax>())
      foreach (var variable in declaration.Declaration.Variables)
        _fieldTypes[variable.Identifier.ValueText] = DesignValue.LastIdentifier(declaration.Declaration.Type);
    var initialize = root.DescendantNodes().OfType<MethodDeclarationSyntax>().FirstOrDefault(m => m.Identifier.ValueText == "InitializeComponent");
    if (form is not null && initialize?.Body is { } body) {
      foreach (var variable in body.Statements.OfType<LocalDeclarationStatementSyntax>().SelectMany(s => s.Declaration.Variables))
        if (variable.Initializer?.Value is ObjectCreationExpressionSyntax manager && DesignValue.LastIdentifier(manager.Type) == "ComponentResourceManager")
          _managers.Add(variable.Identifier.ValueText);
      foreach (var statement in body.Statements.OfType<ExpressionStatementSyntax>()) {
        if (statement.Expression is AssignmentExpressionSyntax { Right: ObjectCreationExpressionSyntax imageList } assignment
            && imageList.Type.ToString().Replace("global::", "", StringComparison.Ordinal) is "System.Windows.Forms.ImageList" or "ImageList")
          _lists.TryAdd(DesignValue.LastIdentifier(assignment.Left), new(16, 16, [], true));
        if (statement.Expression is AssignmentExpressionSyntax { Left: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "ImageSize" } size } dimensions
            && _lists.TryGetValue(DesignValue.LastIdentifier(size.Expression), out var list) && list.Keys.Count == 0
            && DesignValue.Classify(dimensions.Right, new(static _ => false, ToolkitCatalog.IsEnumType)) is { } value
            && DesignValueConverter.TryConvert(value, typeof(System.Drawing.Size), null, out var converted) && converted is System.Drawing.Size { Width: > 0, Height: > 0 } pixels)
          _lists[DesignValue.LastIdentifier(size.Expression)] = list with { Width = pixels.Width, Height = pixels.Height };
        if (statement.Expression is AssignmentExpressionSyntax { Left: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "ImageStream" } left } set
            && this.ResourceKey(set.Right) is { } key && form.Images.TryGetValue(key, out var images) && images.IsList)
          _lists[DesignValue.LastIdentifier(left.Expression)] = images;
        if (statement.Expression is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax {
              Name.Identifier.ValueText: "SetKeyName", Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Images" } owner },
            ArgumentList.Arguments: [{ Expression: LiteralExpressionSyntax { Token.Value: int index } }, { Expression: LiteralExpressionSyntax { Token.Value: string name } }] })
          _keys[(DesignValue.LastIdentifier(owner.Expression), index)] = name;
      }
    }
    var result = this.Visit(root)!.ToFullString();
    return result == before ? before : result.ReplaceLineEndings(before.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n");
  }

  public override SyntaxNode? VisitBlock(BlockSyntax node) {
    if (form is null || node.Parent is not MethodDeclarationSyntax { Identifier.ValueText: "InitializeComponent" })
      return base.VisitBlock(node);

    var output = new List<StatementSyntax>();
    foreach (var statement in node.Statements) {
      if (statement is not ExpressionStatementSyntax expression || this.RewriteOperation(expression.Expression) is not { } replacements) {
        output.Add((StatementSyntax)this.Visit(statement)!);
        continue;
      }

      if (replacements.Length == 0) {
        if (statement.GetLeadingTrivia().Any(t => !t.IsKind(SyntaxKind.WhitespaceTrivia) && !t.IsKind(SyntaxKind.EndOfLineTrivia)))
          output.Add(EmptyStatement().WithTriviaFrom(statement));
        continue;
      }
      var indent = statement.GetLeadingTrivia().LastOrDefault(t => t.IsKind(SyntaxKind.WhitespaceTrivia)).ToFullString();
      for (var i = 0; i < replacements.Length; i++) {
        var parsed = ParseStatement(replacements[i]);
        var leading = i == 0 ? statement.GetLeadingTrivia() : TriviaList(Whitespace(indent));
        output.Add(parsed
          .WithLeadingTrivia(leading.AddRange(parsed.GetLeadingTrivia()))
          .WithTrailingTrivia(i == replacements.Length - 1 ? statement.GetTrailingTrivia() : TriviaList(LineFeed)));
      }
    }
    // Leave the manager available if an unrecognized expression still needs it.
    foreach (var manager in _managers)
      if (!output.SelectMany(s => s.DescendantNodes().OfType<IdentifierNameSyntax>()).Any(i => i.Identifier.ValueText == manager))
        output.RemoveAll(s => s is LocalDeclarationStatementSyntax { Declaration.Variables: [var v] } && v.Identifier.ValueText == manager);
    return node.WithStatements(List(output));
  }

  private string[]? RewriteOperation(ExpressionSyntax expression) {
    if (form is null)
      return null;
    if (expression is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax call } invocation) {
      if (call.Name.Identifier.ValueText == "ApplyResources" && _managers.Contains(call.Expression.ToString())
          && invocation.ArgumentList.Arguments is [var target, { Expression: LiteralExpressionSyntax { Token.Value: string name } }, ..]) {
        var lines = new List<string>();
        foreach (var entry in form.Data.Entries.Where(e => e.Name.StartsWith(name + ".", StringComparison.Ordinal))) {
          if (DesignLocalization.Parse(entry.Name) is not (_, var member) || DesignResourceValue.FromEntry(entry) is not { } value) {
            this.Record(expression, entry.Name, "Check the original resource converter.", MigrationOutcome.NeedsAttention);
            continue;
          }
          lines.Add($"{target.Expression}.{CodeNames.EscapePath(member)} = {value.Code};");
          form.Data.Remove(entry.Name);
        }
        foreach (var (key, asset) in form.Images.Where(pair => pair.Key.StartsWith(name + ".", StringComparison.Ordinal)))
          if (DesignLocalization.Parse(key) is (_, var member) && !asset.IsList && asset.Keys.Count == 1)
            lines.AddRange(this.ImageAssignment(target.Expression.ToString(), member, asset.Keys[0]));
        this.Record(expression, name, $"Moved {lines.Count} neutral settings to InitializeComponent.");
        return lines.ToArray();
      }

      if (call.Name.Identifier.ValueText == "SetKeyName" && call.Expression is MemberAccessExpressionSyntax items
          && _lists.GetValueOrDefault(DesignValue.LastIdentifier(items.Expression)) is { Keys.Count: > 0 })
        return [];
    }

    if (expression is not AssignmentExpressionSyntax assignment || !assignment.IsKind(SyntaxKind.SimpleAssignmentExpression))
      return null;
    var left = assignment.Left;
    var field = DesignValue.LastIdentifier(left);
    if (_lists.TryGetValue(field, out var list) && assignment.Right is ObjectCreationExpressionSyntax creation && DesignValue.LastIdentifier(creation.Type) == "ImageList")
      return [$"{left} = new global::Hawkynt.NativeForms.ImageList(new global::System.Drawing.Size({list.Width}, {list.Height}));"];
    var owner = left is MemberAccessExpressionSyntax access ? access.Expression.ToString() : "this";
    if (left is MemberAccessExpressionSyntax property && _lists.TryGetValue(DesignValue.LastIdentifier(property.Expression), out var images)) {
      if (field == "ImageStream" && images.Keys.Count > 0) {
        var lines = new List<string>();
        for (var i = 0; i < images.Keys.Count; ++i) {
          var key = _keys.GetValueOrDefault((DesignValue.LastIdentifier(property.Expression), i));
          var arg = string.IsNullOrEmpty(key) ? "" : SymbolDisplay.FormatLiteral(key, true) + ", ";
          lines.Add($"{owner}.AddPng({arg}{images.Keys[i]});");
        }
        return lines.ToArray();
      }
      if (field == "ImageSize") {
        this.Record(assignment, field, "Size is fixed in the constructor.");
        return [];
      }
    }
    if (this.ResourceKey(assignment.Right) is { } resource) {
      if (form.Images.TryGetValue(resource, out var image) && !image.IsList && image.Keys.Count == 1)
        return this.ImageAssignment(owner, field, image.Keys[0]);
      if (form.Data.Find(resource) is { } entry && DesignResourceValue.FromEntry(entry) is { } value) {
        this.Record(expression, resource, "Use the neutral property value in the form.");
        return [$"{left} = {value.Code};"];
      }
      this.Record(assignment, resource, "Unrecognized resource. Original assignment preserved for manual conversion.", MigrationOutcome.NeedsAttention);
      return [$"\n#if {WinFormsFallbacks.OriginalSymbol}\n{assignment};\n#endif\n;"];
    }
    if (field == "Icon" && this.ImageProperty(assignment.Right) is { } icon)
      return this.ImageAssignment(owner, field, icon);
    return null;
  }

  private string[] ImageAssignment(string owner, string member, string source) {
    if (member == "Icon" && this.IsForm(owner)) {
      var temp = "__icon" + _icon++;
      return [$"var {temp} = {Drawing}ImageDecoder.Decode({source});", $"{owner}.SetIcon({temp}.Width, {temp}.Height, {temp}.Frames[0].Argb);"];
    }
    return [$"{owner}.{CodeNames.EscapePath(member)} = {Drawing}AnimatedImage.Decode({source});"];
  }

  // Form.Icon takes decoded pixels; every other component's Icon (ErrorProvider, NotifyIcon, ...) is an image property.
  private bool IsForm(string owner)
    => owner == "this" || _fieldTypes.TryGetValue(owner.StartsWith("this.", StringComparison.Ordinal) ? owner[5..] : owner, out var type) && forms.Contains(type);

  private string? ResourceKey(ExpressionSyntax value) {
    while (value is ParenthesizedExpressionSyntax or CastExpressionSyntax)
      value = value is ParenthesizedExpressionSyntax p ? p.Expression : ((CastExpressionSyntax)value).Expression;
    return value is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "GetObject" or "GetString" } call,
        ArgumentList.Arguments: [{ Expression: LiteralExpressionSyntax { Token.Value: string key } }, ..] } && _managers.Contains(call.Expression.ToString())
      ? key : null;
  }

  public override SyntaxNode? VisitMemberAccessExpression(MemberAccessExpressionSyntax node) {
    if (this.ImageProperty(node) is { } source)
      return ParseExpression($"{Drawing}AnimatedImage.Decode({source})").WithTriviaFrom(node);
    return base.VisitMemberAccessExpression(node);
  }

  private string? ImageProperty(ExpressionSyntax value) {
    if (value is not MemberAccessExpressionSyntax)
      return null;
    var text = value.ToString().Replace("global::", "", StringComparison.Ordinal);
    if (properties.TryGetValue(text, out var source))
      return source;
    var matches = properties.Where(p => p.Key.EndsWith("." + text, StringComparison.Ordinal)).Take(2).ToList();
    return matches.Count == 1 ? matches[0].Value : null;
  }

  private void Record(SyntaxNode node, string key, string reason, MigrationOutcome outcome = MigrationOutcome.Adjusted)
    => report.Add(new(file, node.GetLocation().GetLineSpan().StartLinePosition.Line + 1, key, outcome, reason) { Original = node.ToString() });
}
