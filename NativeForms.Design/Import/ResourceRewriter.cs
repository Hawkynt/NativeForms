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
  private readonly HashSet<string> _undecoded = new(StringComparer.Ordinal);
  private readonly HashSet<string> _read = new(StringComparer.Ordinal);
  private int _icon;

  /// <summary>The accessor properties of byte-array resources, which read as an array where the code uses them.</summary>
  internal IReadOnlySet<string> ByteProperties { get; init; } = new HashSet<string>();

  /// <summary>The resources of the form class of a name, for a manager over it outside <c>InitializeComponent</c>.</summary>
  internal Func<string, FormResources?> FormNamed { get; init; } = static _ => null;

  internal string Rewrite(CompilationUnitSyntax root) {
    var before = root.ToFullString();
    foreach (var declaration in root.DescendantNodes().OfType<FieldDeclarationSyntax>())
      foreach (var variable in declaration.Declaration.Variables)
        _fieldTypes[variable.Identifier.ValueText] = DesignValue.LastIdentifier(declaration.Declaration.Type);
    var initialize = root.DescendantNodes().OfType<MethodDeclarationSyntax>().FirstOrDefault(m => m.Identifier.ValueText == "InitializeComponent");
    if (form is not null && initialize?.Body is { } body) {
      foreach (var variable in body.Statements.OfType<LocalDeclarationStatementSyntax>().SelectMany(s => s.Declaration.Variables))
        // ComponentResourceManager since Visual Studio 2005; a plain ResourceManager(typeof(Form1)) before.
        if (variable.Initializer?.Value is ObjectCreationExpressionSyntax manager && DesignValue.LastIdentifier(manager.Type) is "ComponentResourceManager" or "ResourceManager")
          _managers.Add(variable.Identifier.ValueText);
      // Rows the designer reads by name (collection items: tree.Nodes, pick.Items1) are not properties for
      // ApplyResources, which skips what it cannot assign; they are converted where they are read.
      foreach (var read in body.DescendantNodes().OfType<InvocationExpressionSyntax>())
        if (this.ResourceKey(read) is { } name)
          _read.Add(name);
      foreach (var statement in body.Statements.OfType<ExpressionStatementSyntax>()) {
        if (statement.Expression is AssignmentExpressionSyntax { Right: ObjectCreationExpressionSyntax imageList } assignment
            && imageList.Type.ToString().Replace("global::", "", StringComparison.Ordinal) is "System.Windows.Forms.ImageList" or "ImageList")
          _lists.TryAdd(DesignValue.LastIdentifier(assignment.Left), new(ImageList.DefaultImageSize.Width, ImageList.DefaultImageSize.Height, [], true));
        if (statement.Expression is AssignmentExpressionSyntax { Left: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "ImageStream" } left } set
            && this.ResourceKey(set.Right) is { } key) {
          if (form.Images.TryGetValue(key, out var images) && images.IsList)
            _lists[DesignValue.LastIdentifier(left.Expression)] = images;
          else
            _undecoded.Add(DesignValue.LastIdentifier(left.Expression));
        }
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
    if (form is null || node.Parent is not MethodDeclarationSyntax { Identifier.ValueText: "InitializeComponent" }) {
      var visited = (BlockSyntax)base.VisitBlock(node)!;
      // A manager over a form is in the way once every read of it became a value.
      var idle = node.Statements.OfType<LocalDeclarationStatementSyntax>().Where(s => s.Declaration.Variables is [var v] && this.FormOf(v) is not null
        && IsRead(node, v.Identifier.ValueText) && !IsRead(visited, v.Identifier.ValueText)).Select(s => s.Declaration.Variables[0].Identifier.ValueText).ToHashSet(StringComparer.Ordinal);
      return idle.Count == 0 ? visited
        : visited.WithStatements(List(visited.Statements.Where(s => s is not LocalDeclarationStatementSyntax { Declaration.Variables: [var v] } || !idle.Contains(v.Identifier.ValueText))));
    }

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
        foreach (var entry in form.Data.Entries.Where(e => e.Name.StartsWith(name + ".", StringComparison.Ordinal) && !_read.Contains(e.Name))) {
          if (DesignLocalization.Parse(entry.Name) is not (_, var member)
              || (DesignResourceValue.FromEntry(entry)?.Code ?? this.SerializedCode(expression, entry)) is not { } code) {
            this.Record(expression, entry.Name, "Check the original resource converter.", MigrationOutcome.NeedsAttention);
            continue;
          }
          lines.Add($"{target.Expression}.{CodeNames.EscapePath(member)} = {code};");
          form.Data.Remove(entry.Name);
        }
        foreach (var (key, asset) in form.Images.Where(pair => pair.Key.StartsWith(name + ".", StringComparison.Ordinal) && !_read.Contains(pair.Key)))
          if (DesignLocalization.Parse(key) is (_, var member) && !asset.IsList && asset.Keys.Count == 1)
            lines.AddRange(this.ImageAssignment(target.Expression.ToString(), member, asset.Keys[0]));
        this.Record(expression, name, $"Moved {lines.Count} neutral settings to InitializeComponent.");
        return lines.ToArray();
      }

      if (call.Name.Identifier.ValueText == "SetKeyName" && call.Expression is MemberAccessExpressionSyntax items) {
        var named = DesignValue.LastIdentifier(items.Expression);
        if (_lists.GetValueOrDefault(named) is { Keys.Count: > 0 })
          return [];
        // The images did not convert, so there is no entry to name.
        if (_undecoded.Contains(named)) {
          this.Record(expression, named + ".ImageStream", "The image list stream did not convert; its key names stay with it.", MigrationOutcome.NeedsAttention);
          return [$"\n#if {WinFormsFallbacks.OriginalSymbol}\n{expression};\n#endif\n;"];
        }
      }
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
      if (form.Data.Find(resource) is { } serialized && this.SerializedCode(expression, serialized) is { } code) {
        form.Data.Remove(resource);
        return [$"{left} = {code};"];
      }
      this.Record(assignment, resource, "Unrecognized resource. Original assignment preserved for manual conversion.", MigrationOutcome.NeedsAttention);
      return [$"\n#if {WinFormsFallbacks.OriginalSymbol}\n{assignment};\n#endif\n;"];
    }
    if (field == "Icon" && this.ImageProperty(assignment.Right) is { } icon)
      return this.ImageAssignment(owner, field, icon);
    return null;
  }

  private const string IconLocal = "__icon";

  /// <summary>
  /// Whether a statement is one of the two a form's icon becomes: the decoded icon's local, or the form's
  /// <c>SetIcon</c> call that reads it. They are designer code the import wrote, so they stay together in
  /// <c>InitializeComponent</c> however the hand-written statements around them move.
  /// </summary>
  internal static bool IsIconStatement(StatementSyntax statement) => statement switch {
    LocalDeclarationStatementSyntax { Declaration.Variables: [{ Identifier.ValueText: var name, Initializer.Value: InvocationExpressionSyntax {
        Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Decode", Expression: var decoder } } }] }
      => name.StartsWith(IconLocal, StringComparison.Ordinal) && DesignValue.LastIdentifier(decoder) == "ImageDecoder",
    ExpressionStatementSyntax { Expression: InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "SetIcon" },
        ArgumentList.Arguments: [{ Expression: MemberAccessExpressionSyntax { Expression: IdentifierNameSyntax local } }, ..] } }
      => local.Identifier.ValueText.StartsWith(IconLocal, StringComparison.Ordinal),
    _ => false,
  };

  /// <summary>
  /// Whether <paramref name="statement"/> is a local the resource import wrote from a serialized value (a list
  /// item, a tree node): its initializer creates a toolkit type. It is designer code the import wrote, so it
  /// stays in <c>InitializeComponent</c> with the <c>AddRange</c> that reads it.
  /// </summary>
  internal static bool IsSerializedLocal(StatementSyntax statement)
    => statement is LocalDeclarationStatementSyntax { Declaration.Variables: [{ Initializer.Value: var value }] }
      && Unwrapped(value) is ObjectCreationExpressionSyntax { Type: var type }
      && type.ToString().StartsWith("global::Hawkynt.NativeForms.", StringComparison.Ordinal);

  private static ExpressionSyntax Unwrapped(ExpressionSyntax value) => value switch {
    ParenthesizedExpressionSyntax p => Unwrapped(p.Expression),
    CastExpressionSyntax c => Unwrapped(c.Expression),
    _ => value,
  };

  private string[] ImageAssignment(string owner, string member, string source) {
    if (member == "Cursor")
      return [$"{owner}.Cursor = global::Hawkynt.NativeForms.Cursor.FromBytes({source});"];
    if (member == "Icon" && this.IsForm(owner)) {
      var temp = IconLocal + _icon++;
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
    if (managers.Count == 0 || DesignValue.LastIdentifier(node.Type) != "ResourceManager" || node.ArgumentList?.Arguments is not [var first, ..] arguments
        || first.Expression is TypeOfExpressionSyntax over && this.FormNamed(DesignValue.LastIdentifier(over.Type)) is not null)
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

  /// <summary>
  /// A serialized object as code (a tree node, a list item, a string array, a value type), with a report
  /// entry and one for each thing it leaves out, or <see langword="null"/> with the reason reported.
  /// </summary>
  private string? SerializedCode(SyntaxNode at, ResxEntry entry) {
    if (entry is not { Kind: ResxValueKind.Serialized, Value: { } text })
      return null;
    try {
      var payload = System.Convert.FromBase64String(text);
      if (SerializedValues.TypeOf(payload) is { } type && LegacyImages.DataMember(type) is not null)
        return null; // An image the resource pass could not read; it has reported why.
      var decoded = SerializedValues.Decode(payload);
      this.Record(at, entry.Name, $"Wrote the serialized {decoded.TypeName} as code.");
      foreach (var note in decoded.Notes)
        this.Record(at, entry.Name, note.Detail, note.Outcome);
      return decoded.Code;
    } catch (FormatException e) {
      this.Record(at, entry.Name, "Serialized value kept in the .resx. " + e.Message, MigrationOutcome.NeedsAttention);
      return null;
    }
  }

  private static bool IsRead(BlockSyntax block, string manager) => block.DescendantNodes().OfType<IdentifierNameSyntax>().Any(i => i.Identifier.ValueText == manager);

  /// <summary>The resources of the form a <c>new ComponentResourceManager(typeof(Form1))</c> is over, or <see langword="null"/>.</summary>
  private FormResources? FormOf(VariableDeclaratorSyntax? manager)
    => manager?.Initializer?.Value is BaseObjectCreationExpressionSyntax { ArgumentList.Arguments: [{ Expression: TypeOfExpressionSyntax type }] } creation
      && DesignValue.LastIdentifier((creation as ObjectCreationExpressionSyntax)?.Type ?? ((VariableDeclarationSyntax)manager.Parent!).Type) is "ComponentResourceManager" or "ResourceManager"
      ? this.FormNamed(DesignValue.LastIdentifier(type.Type)) : null;

  /// <summary>
  /// A form resource read by code outside <c>InitializeComponent</c> through a manager of its own (#755), as its value:
  /// the converted project embeds no form resources, so the read would fail when the form opens.
  /// </summary>
  private ExpressionSyntax? CodeResource(ExpressionSyntax node) {
    var value = Unwrapped(node);
    if (value is not InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "GetObject" or "GetString" or "GetStream", Expression: var receiver },
          ArgumentList.Arguments: [{ Expression: var argument }, ..] })
      return null;
    var name = DesignValue.LastIdentifier(receiver);
    var scope = (SyntaxNode?)node.Ancestors().OfType<BaseMethodDeclarationSyntax>().FirstOrDefault() ?? node.Ancestors().OfType<AccessorDeclarationSyntax>().FirstOrDefault();
    var manager = scope?.DescendantNodes().OfType<VariableDeclaratorSyntax>().FirstOrDefault(v => v.Identifier.ValueText == name)
      ?? node.Ancestors().OfType<TypeDeclarationSyntax>().SelectMany(t => t.Members).OfType<FieldDeclarationSyntax>().SelectMany(f => f.Declaration.Variables).FirstOrDefault(v => v.Identifier.ValueText == name);
    if (this.FormOf(manager) is not { } resources)
      return null;

    if (argument is LiteralExpressionSyntax { Token.Value: string key }) {
      if (resources.Images.TryGetValue(key, out var image) && !image.IsList && image.Keys.Count == 1) {
        this.Record(node, key, "Use the typed image bytes.");
        return ParseExpression($"{Drawing}AnimatedImage.Decode({image.Keys[0]})").WithTriviaFrom(node);
      }
      if (resources.Entries.FirstOrDefault(e => e.Name == key) is { } entry && (DesignResourceValue.FromEntry(entry)?.Code ?? this.SerializedCode(node, entry)) is { } code) {
        if (entry.Kind != ResxValueKind.Serialized)
          this.Record(node, key, "Use the neutral value of the form's resources.");
        return Operand(code).WithTriviaFrom(node);
      }
    }
    if (node == value)
      this.Record(node, argument.ToString(), "Reads the form's resources by name, which the converted project does not embed: the call fails when it runs. Use the value itself.", MigrationOutcome.NeedsAttention);
    return null;
  }

  /// <summary>A resource read inside an expression (an AddRange element, a local's initializer), as its value.</summary>
  private ExpressionSyntax? NestedResource(ExpressionSyntax node) {
    if (node.Ancestors().OfType<MethodDeclarationSyntax>().FirstOrDefault()?.Identifier.ValueText != "InitializeComponent")
      return this.CodeResource(node);
    if (form is null || this.ResourceKey(node) is not { } key)
      return null;
    if (form.Images.TryGetValue(key, out var image) && !image.IsList && image.Keys.Count == 1) {
      this.Record(node, key, "Use the typed image bytes.");
      return ParseExpression($"{Drawing}AnimatedImage.Decode({image.Keys[0]})").WithTriviaFrom(node);
    }
    if (form.Data.Find(key) is not { } entry)
      return null;
    var code = DesignResourceValue.FromEntry(entry)?.Code ?? this.SerializedCode(node, entry);
    if (code is null)
      return null;
    if (entry.Kind != ResxValueKind.Serialized)
      this.Record(node, key, "Use the neutral value in the form.");
    form.Data.Remove(key);
    return Operand(code).WithTriviaFrom(node);
  }

  /// <summary>Code as an expression that can stand anywhere, in parentheses where it needs them.</summary>
  private static ExpressionSyntax Operand(string code)
    => ParseExpression(code) is var value && value is ObjectCreationExpressionSyntax or LiteralExpressionSyntax or ArrayCreationExpressionSyntax or MemberAccessExpressionSyntax or InvocationExpressionSyntax
      ? value : ParenthesizedExpression(value);

  public override SyntaxNode? VisitCastExpression(CastExpressionSyntax node) => this.NestedResource(node) ?? base.VisitCastExpression(node);

  public override SyntaxNode? VisitParenthesizedExpression(ParenthesizedExpressionSyntax node) => this.NestedResource(node) ?? base.VisitParenthesizedExpression(node);

  public override SyntaxNode? VisitInvocationExpression(InvocationExpressionSyntax node) {
    // Resources.Close.Clone(): decoding the resource makes an image of its own, so there is nothing left to copy (#1030).
    if (node is { ArgumentList.Arguments.Count: 0, Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Clone", Expression: var image } } && this.ImageProperty(image) is not null)
      return this.Visit(image)!.WithTriviaFrom(node);
    return this.NestedResource(node) ?? base.VisitInvocationExpression(node);
  }

  public override SyntaxNode? VisitMemberAccessExpression(MemberAccessExpressionSyntax node) {
    if (this.ImageProperty(node) is { } source)
      return ParseExpression($"{Drawing}AnimatedImage.Decode({source})").WithTriviaFrom(node);
    // The generated accessor returns the data as a span; WinForms' returns an array.
    if (this.ByteProperties.Count > 0 && node.Parent is not MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Length" or "ToArray" } && Accessor(node, this.ByteProperties) is not null) {
      this.Record(node, node.ToString(), "The resource's data is a span; copied into the byte array the code expects.");
      return ParseExpression(node.WithoutTrivia() + ".ToArray()").WithTriviaFrom(node);
    }
    return base.VisitMemberAccessExpression(node);
  }

  private string? ImageProperty(ExpressionSyntax value)
    => value is MemberAccessExpressionSyntax && Accessor(value, properties.Keys) is { } key ? properties[key] : null;

  /// <summary>
  /// The accessor property (full name) an expression reads, or <see langword="null"/>: the one its text names in full,
  /// else the only one that ends in it. When a project has several classes of the name (<c>Resources</c> in two
  /// namespaces), the namespace the code is in decides, from the innermost out, then its using directives.
  /// </summary>
  private static string? Accessor(ExpressionSyntax value, IEnumerable<string> known) {
    var text = value.ToString().Replace("global::", "", StringComparison.Ordinal);
    var suffix = "." + text;
    var matches = known.Where(k => k == text || k.EndsWith(suffix, StringComparison.Ordinal)).ToList();
    if (matches.Count <= 1 || matches.Contains(text))
      return matches.Count == 0 ? null : matches.Contains(text) ? text : matches[0];

    var scopes = value.Ancestors().OfType<BaseNamespaceDeclarationSyntax>().Select(n => n.Name.ToString()).ToList();
    var enclosing = new List<string>();
    for (var name = string.Join('.', Enumerable.Reverse(scopes)); name.Length > 0; name = name.LastIndexOf('.') is > 0 and var dot ? name[..dot] : "")
      enclosing.Add(name);
    foreach (var name in enclosing)
      if (matches.Contains(name + suffix))
        return name + suffix;

    var usings = value.Ancestors().SelectMany(n => n switch {
      BaseNamespaceDeclarationSyntax scope => scope.Usings,
      CompilationUnitSyntax unit => unit.Usings,
      _ => default,
    }).Where(u => u.Alias is null && u.Name is not null).Select(u => u.Name!.ToString().Replace("global::", "", StringComparison.Ordinal)).ToList();
    var imported = matches.Where(m => usings.Any(u => m == u + suffix || enclosing.Any(e => m == e + "." + u + suffix))).Take(2).ToList();
    return imported.Count == 1 ? imported[0] : null;
  }

  private void Record(SyntaxNode node, string key, string reason, MigrationOutcome outcome = MigrationOutcome.Adjusted)
    => report.Add(new(file, node.GetLocation().GetLineSpan().StartLinePosition.Line + 1, key, outcome, reason) { Original = node.ToString() });
}
