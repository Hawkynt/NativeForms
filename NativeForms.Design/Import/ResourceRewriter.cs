using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Hawkynt.NativeForms.Design;

/// <summary>Replace recognized resource calls before the WinForms API fallback pass.</summary>
internal sealed class ResourceRewriter(string file, FormResources? form, Dictionary<string, string> properties, IReadOnlyDictionary<string, string> managers,
    IReadOnlySet<string> forms, MigrationReport report) : CSharpSyntaxRewriter {
  private const string Drawing = "global::Hawkynt.NativeForms.Drawing.";
  private readonly Dictionary<string, ImportedImages> _lists = new(StringComparer.Ordinal);
  private readonly Dictionary<(string Field, int Index), string> _keys = [];
  // The size each image list has at the statement being rewritten: 16 × 16 from its constructor, then
  // what ImageSize assignments set, so an ImageStream of another size can set it before its images.
  private readonly Dictionary<string, (int Width, int Height)> _sizes = new(StringComparer.Ordinal);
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
          _lists.TryAdd(DesignValue.LastIdentifier(assignment.Left), new(ImageList.DefaultImageSize.Width, ImageList.DefaultImageSize.Height, [], true));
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
    // The constructor (new ImageList(this.components) included) and ImageSize carry over as written.
    if (_lists.ContainsKey(field) && assignment.Right is ObjectCreationExpressionSyntax creation && DesignValue.LastIdentifier(creation.Type) == "ImageList") {
      _sizes[field] = (ImageList.DefaultImageSize.Width, ImageList.DefaultImageSize.Height);
      return null;
    }
    var owner = left is MemberAccessExpressionSyntax access ? access.Expression.ToString() : "this";
    if (left is MemberAccessExpressionSyntax property && _lists.TryGetValue(DesignValue.LastIdentifier(property.Expression), out var images)) {
      var name = DesignValue.LastIdentifier(property.Expression);
      if (field == "ImageStream" && images.Keys.Count > 0) {
        var lines = new List<string>();
        // The stream brings its own size, as setting ImageStream does in WinForms.
        if (_sizes.GetValueOrDefault(name, (ImageList.DefaultImageSize.Width, ImageList.DefaultImageSize.Height)) != (images.Width, images.Height))
          lines.Add($"{owner}.ImageSize = new global::System.Drawing.Size({images.Width}, {images.Height});");
        _sizes[name] = (images.Width, images.Height);
        for (var i = 0; i < images.Keys.Count; ++i) {
          var key = _keys.GetValueOrDefault((name, i));
          var arg = string.IsNullOrEmpty(key) ? "" : SymbolDisplay.FormatLiteral(key, true) + ", ";
          lines.Add($"{owner}.AddPng({arg}{images.Keys[i]});");
        }
        return lines.ToArray();
      }
      if (field == "ImageSize" && DesignValue.Classify(assignment.Right, new(static _ => false, ToolkitCatalog.IsEnumType)) is { } value
          && DesignValueConverter.TryConvert(value, typeof(System.Drawing.Size), null, out var converted) && converted is System.Drawing.Size { Width: > 0, Height: > 0 } pixels)
        _sizes[name] = (pixels.Width, pixels.Height);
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

  // A ResourceManager the code builds itself over a converted .resx (#608): the converted project embeds
  // no manifest resources, so the manager reads the generated accessor's tables instead.
  public override SyntaxNode? VisitObjectCreationExpression(ObjectCreationExpressionSyntax node) {
    if (managers.Count == 0 || DesignValue.LastIdentifier(node.Type) != "ResourceManager" || node.ArgumentList?.Arguments is not [var first, ..] arguments)
      return base.VisitObjectCreationExpression(node);
    var name = first.Expression switch {
      LiteralExpressionSyntax { Token.Value: string literal } when arguments.Count is 2 or 3 => literal,
      TypeOfExpressionSyntax type when arguments.Count == 1 => managers.Keys.Where(k => k.EndsWith("." + DesignValue.LastIdentifier(type.Type), StringComparison.Ordinal)).Take(2).ToList() is [var only] ? only : null,
      _ => null,
    };
    var item = $"new ResourceManager({first})";
    if (name is not null && managers.TryGetValue(name, out var accessor)) {
      this.Record(node, item, "Reads the resources generated from the .resx by name; no manifest resource is embedded.");
      return ParseExpression(accessor + ".ResourceManager").WithTriviaFrom(node);
    }
    this.Record(node, item, "No converted .resx has this name, and converted .resx files are not embedded as manifest resources. Read the generated resource class instead.",
      MigrationOutcome.NeedsAttention);
    return base.VisitObjectCreationExpression(node);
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
