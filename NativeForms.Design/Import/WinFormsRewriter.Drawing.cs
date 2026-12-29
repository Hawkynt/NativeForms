using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Hawkynt.NativeForms.Design;

// GDI+ painting code (#470). In hand-written C#, a member that draws (it names a GDI+ type or reads a
// System.Drawing.Graphics) has every GDI+ name written as the compatibility package's shim type, and each
// e.Graphics read as one Graphics wrapped around the toolkit's IGraphics for the whole call. A member that
// uses a GDI+ type or member the table does not map is kept under #if WINFORMS_ORIGINAL, naming what it uses.
internal sealed partial class WinFormsRewriter {
  private const string Shim = GdiPlusMapping.ShimNamespace;
  private const string DrawingGraphics = "System.Drawing.Graphics";

  /// <summary>Whether a type is GDI+'s <c>Graphics</c>, also where it is declared nullable, as <c>PrintPageEventArgs.Graphics</c> is.</summary>
  private static bool IsGraphics(ITypeSymbol? type) => type?.ToDisplayString().TrimEnd('?') == DrawingGraphics;
  private static readonly GdiPlusMapping Drawing = GdiPlusMapping.Default;
  private bool _drawing;
  private string? _drawingMethod;

  /// <summary>The methods whose drawing was converted; <see cref="ImportDiagnostics"/> keeps one whole when it does not compile.</summary>
  internal List<string> DrawingMethods { get; } = [];

  /// <summary>What the report says about each of <see cref="DrawingMethods"/>, taken back when the method is kept whole.</summary>
  internal Dictionary<string, List<MigrationItem>> DrawingItems { get; } = new(StringComparer.Ordinal);

  /// <summary>The shim type of a GDI+ type in hand-written code, or <see langword="null"/>.</summary>
  private string? DrawingTarget(string type) {
    if (designer || Drawing.FindType(type) is not { Target: { } target } || target == type)
      return null;

    // A colour is a colour outside drawing code; only drawing code reads it from the theme.
    return type == "System.Drawing.SystemColors" && !_drawing ? null : target;
  }

  /// <summary>
  /// A member that draws, visited with its GDI+ names converted, or kept when it uses what the table does not
  /// map; <see langword="null"/> for a member that does not draw.
  /// </summary>
  private SyntaxNode? DrawingMember<T>(T node, string name, Func<T, SyntaxNode?> visit) where T : MemberDeclarationSyntax {
    if (designer || _drawing)
      return null;

    var (draws, missing) = this.DrawingUse(node);
    draws |= node.DescendantNodes().OfType<MemberAccessExpressionSyntax>().Any(this.IsChartingSurface);
    var uncreatable = this.UnconvertedImageCreations(node).ToList();
    if (!draws && uncreatable.Count == 0)
      return null;
    missing.UnionWith(uncreatable);
    var reason = $"GDI+ members without a NativeForms counterpart: {string.Join(", ", missing)}.";
    // Without its constructor the form would not even build its controls: convert the rest and let the compiler check point at what is left.
    if (missing.Count > 0 && node is ConstructorDeclarationSyntax)
      this.Record(node, name, reason + " Port these by hand.", MigrationOutcome.NeedsAttention);
    else if (missing.Count > 0)
      return this.KeepOriginal(node, name, reason);

    if (node is MethodDeclarationSyntax && !this.DrawingItems.ContainsKey(name)) {
      this.DrawingMethods.Add(name);
      this.DrawingItems[name] = [];
      _drawingMethod = name;
    }
    _drawing = true;
    try {
      return visit(node);
    } finally {
      _drawing = false;
      _drawingMethod = null;
    }
  }

  /// <summary>Whether the member draws, and the GDI+ types and members it uses that have no counterpart.</summary>
  private (bool Draws, SortedSet<string> Missing) DrawingUse(SyntaxNode member) {
    var draws = false;
    var missing = new SortedSet<string>(StringComparer.Ordinal);
    foreach (var name in member.DescendantNodes().OfType<SimpleNameSyntax>()) {
      var info = model.GetSymbolInfo(name);
      var symbol = info.Symbol ?? info.CandidateSymbols.FirstOrDefault();
      switch (symbol) {
        case INamedTypeSymbol type when GdiPlusMapping.IsDrawingType(type.OriginalDefinition.ToDisplayString()): {
          var full = type.OriginalDefinition.ToDisplayString();
          var map = Drawing.FindType(full);
          if (map is not { IsSupported: true })
            missing.Add(full);
          draws |= map is not null && Draws(map);
          break;
        }
        case IMethodSymbol or IPropertySymbol or IFieldSymbol or IEventSymbol when symbol.ContainingType is { } owner: {
          var full = owner.OriginalDefinition.ToDisplayString();
          if (GdiPlusMapping.IsDrawingType(full) && Drawing.FindType(full) is { } map) {
            if (!map.IsSupported)
              missing.Add(full);
            else if (symbol is not IMethodSymbol { MethodKind: not MethodKind.Ordinary } && !map.Maps(symbol.Name))
              missing.Add($"{map.Name}.{symbol.Name}");
            draws |= Draws(map);
            break;
          }

          var type = symbol switch { IMethodSymbol m => m.ReturnType, IPropertySymbol p => p.Type, _ => null };
          if (!IsGraphics(type))
            break;
          draws = true;
          // A member the project declares itself returns the converted Graphics already.
          if (IsOwn(owner))
            break;
          // The surface an event hands to its handler and a control's CreateGraphics become a Graphics; nothing else does.
          if (symbol is not IPropertySymbol { Name: "Graphics" } && !IsCreateGraphics(symbol))
            missing.Add($"{owner.Name}.{symbol.Name}");
          break;
        }
      }
    }
    return (draws, missing);
  }

  /// <summary>Whether using the type means the member draws: a shim type, or one with no counterpart; not a colour, point or font.</summary>
  private static bool Draws(GdiPlusTypeMap map) => map.Target is null || map.Target.StartsWith(Shim + ".", StringComparison.Ordinal);

  /// <summary>
  /// A member of a GDI+ type converted to a toolkit type (<c>Font.Height</c> on the toolkit's font) that the package
  /// serves as an extension member: the file imports the package's namespace, and the project references it.
  /// </summary>
  private void DrawingCompatMember(MemberAccessExpressionSyntax node) {
    if (designer || model.GetSymbolInfo(node).Symbol is not { ContainingType: { } owner } symbol
        || symbol is not (IPropertySymbol or IMethodSymbol { MethodKind: MethodKind.Ordinary }))
      return;
    if (Drawing.FindType(owner.OriginalDefinition.ToDisplayString()) is not { Target: { } target } map || target.StartsWith(Shim + ".", StringComparison.Ordinal)
        || map.Members.FirstOrDefault(m => m.Source == symbol.Name) is not { Tier: WinFormsTier.Compat })
      return;
    _imports.Add(WinFormsMapping.CompatNamespace);
    this.UsesCompat = true;
  }

  /// <summary>
  /// <c>new Bitmap(…)</c> of a file, a stream, a resource or another image, as the package's <c>Bitmaps</c>: the loaded
  /// image, or an off-screen bitmap with the image drawn on it; over the caller's pixels, an off-screen bitmap that
  /// takes them up; <see langword="null"/> for any other constructor.
  /// </summary>
  private ExpressionSyntax? BitmapCreation(BaseObjectCreationExpressionSyntax node, BaseObjectCreationExpressionSyntax result) {
    if (designer || node.ArgumentList?.Arguments is not { Count: > 0 } original || result.ArgumentList?.Arguments is not { Count: > 0 } visited)
      return null;
    if (this.BitmapLoad(original) is not { } method)
      return null;

    // The flag of (string, bool) and (Stream, bool) asks for colour management, which NativeForms does not apply.
    var arguments = method is "Create" or "FromResource" ? string.Join(", ", visited) : visited[0].ToString();
    this.Record(node, "Bitmap", method == "Create"
      ? original.Count == 5
        ? "Use Bitmaps.Create: an off-screen bitmap that takes up the pixels in memory when it is drawn or read, without their transparency; call Bitmaps.Refresh(bitmap) after writing there when a control shows it."
        : "Use Bitmaps.Create: an off-screen bitmap with the image drawn on it; transparent parts come out white."
      : $"Use Bitmaps.{method}: the loaded image, which never changes; set pixels on a Bitmaps.Create copy.");
    return ParseExpression($"global::{Shim}.Bitmaps.{method}({arguments})").WithTriviaFrom(node);
  }

  /// <summary>The <c>Bitmaps</c> method a <c>new Bitmap(…)</c> of a file, stream, resource, image or pixels becomes, or <see langword="null"/>.</summary>
  private string? BitmapLoad(SeparatedSyntaxList<ArgumentSyntax> original) {
    var type = model.GetTypeInfo(original[0].Expression).Type;
    return type switch {
      { SpecialType: SpecialType.System_String } when original.Count <= 2 => "FromFile",
      _ when Derives(type, "System.IO.Stream") && original.Count <= 2 => "FromStream",
      _ when Derives(type, "System.Drawing.Image") && original.Count <= 3 => "Create",
      _ when Derives(type, "System.Type") && original.Count == 2 => "FromResource",
      { SpecialType: SpecialType.System_Int32 } when original.Count == 5 => "Create",
      _ => null,
    };
  }

  /// <summary>Whether <c>new Bitmap(…)</c> is an empty off-screen bitmap: (width, height), alone or with a pixel format or a surface.</summary>
  private bool IsEmptyBitmap(SeparatedSyntaxList<ArgumentSyntax> arguments)
    => arguments.Count is 2 or 3
      && model.GetTypeInfo(arguments[0].Expression).Type?.SpecialType == SpecialType.System_Int32
      && model.GetTypeInfo(arguments[1].Expression).Type?.SpecialType == SpecialType.System_Int32
      && (arguments.Count == 2 || model.GetTypeInfo(arguments[2].Expression).Type?.ToDisplayString() is "System.Drawing.Imaging.PixelFormat" or "System.Drawing.Graphics");

  /// <summary><c>Bitmap b = new(8, 4)</c>: a target-typed <c>new</c> of an image converts as the named one does; any other keeps its type from the target.</summary>
  public override SyntaxNode? VisitImplicitObjectCreationExpression(ImplicitObjectCreationExpressionSyntax node) {
    var result = (ImplicitObjectCreationExpressionSyntax)base.VisitImplicitObjectCreationExpression(node)!;
    var source = model.GetTypeInfo(node).Type?.ToDisplayString();
    return this.ImageCreation(node, result, source) ?? this.ContainerDefaults(node, result, source);
  }

  /// <summary>
  /// <c>new Bitmap(…)</c> or <c>new Icon(…)</c> as the package's factory, in drawing code or not: a toolkit image is an
  /// interface, so a plain <c>new</c> of it would not compile. A bitmap of a pixel format or for a surface is 32-bit
  /// and at 96 DPI whatever was asked.
  /// </summary>
  private ExpressionSyntax? ImageCreation(BaseObjectCreationExpressionSyntax node, BaseObjectCreationExpressionSyntax result, string? source)
    => source switch {
      "System.Drawing.Bitmap" when !designer && node.ArgumentList is { } sides && this.IsEmptyBitmap(sides.Arguments)
        => ParseExpression($"global::{Shim}.Bitmaps.Create({string.Join(", ", result.ArgumentList!.Arguments)})").WithTriviaFrom(node),
      "System.Drawing.Bitmap" => this.BitmapCreation(node, result),
      "System.Drawing.Icon" => this.IconCreation(node, result),
      _ => null,
    };

  /// <summary>
  /// The image constructors in the member the importer cannot turn into the package's <c>Bitmaps</c>: a toolkit image
  /// is an interface, so such a <c>new</c> would not compile anywhere, in drawing code or not.
  /// </summary>
  private IEnumerable<string> UnconvertedImageCreations(SyntaxNode member) {
    foreach (var creation in member.DescendantNodes().OfType<BaseObjectCreationExpressionSyntax>()) {
      if (model.GetSymbolInfo(creation).Symbol is not IMethodSymbol { ContainingType: { } owner } constructor)
        continue;
      var arguments = creation.ArgumentList?.Arguments ?? default;
      var converts = owner.ToDisplayString() switch {
        "System.Drawing.Bitmap" => this.IsEmptyBitmap(arguments) || arguments.Count > 0 && this.BitmapLoad(arguments) is not null,
        "System.Drawing.Icon" => this.IconLoad(arguments) is not null,
        "System.Drawing.Image" => false,
        _ => true,
      };
      if (!converts)
        yield return $"{owner.Name}..ctor({string.Join(", ", constructor.Parameters.Select(static p => p.Type.Name))})";
    }
  }

  /// <summary>The <c>Icons</c> method a <c>new Icon(…)</c> of a file, stream, resource or icon becomes, or <see langword="null"/>.</summary>
  private string? IconLoad(SeparatedSyntaxList<ArgumentSyntax> original) {
    if (original.Count is < 1 or > 3)
      return null;
    var type = model.GetTypeInfo(original[0].Expression).Type;
    return type switch {
      { SpecialType: SpecialType.System_String } => "FromFile",
      _ when Derives(type, "System.Type") && original.Count == 2 => "FromResource",
      _ when Derives(type, "System.IO.Stream") => "FromStream",
      _ when Derives(type, "System.Drawing.Icon") && original.Count >= 2 => "Create",
      _ => null,
    };
  }

  /// <summary>
  /// <c>new Icon(…)</c> of a file, a stream or another icon, with or without a size, as the package's <c>Icons</c>:
  /// the loaded entry closest to the size, or the icon scaled; <see langword="null"/> for any other constructor.
  /// </summary>
  private ExpressionSyntax? IconCreation(BaseObjectCreationExpressionSyntax node, BaseObjectCreationExpressionSyntax result) {
    if (designer || node.ArgumentList?.Arguments is not { Count: >= 1 and <= 3 } original || result.ArgumentList?.Arguments is not { } visited)
      return null;
    if (this.IconLoad(original) is not { } method)
      return null;

    this.Record(node, "Icon", method == "Create"
      ? "Use Icons.Create: the icon scaled to the size, as a NativeForms icon holds one picture."
      : $"Use Icons.{method}: the loaded entry closest to the size, which never changes.");
    this.UsesCompat = true;
    return ParseExpression($"global::{Shim}.Icons.{method}({string.Join(", ", visited)})").WithTriviaFrom(node);
  }

  /// <summary>
  /// <c>TypeDescriptor.GetConverter(…)</c> of a font, image, icon or image format as the package's converter: the type
  /// carries none here, so the lookup would find one that converts nothing. <see langword="null"/> for any other call.
  /// </summary>
  private ExpressionSyntax? GdiPlusConverter(InvocationExpressionSyntax node) {
    if (designer || node.ArgumentList.Arguments is not [{ Expression: var asked }]
        || model.GetSymbolInfo(node).Symbol is not IMethodSymbol { Name: "GetConverter" } method || method.ContainingType.ToDisplayString() != "System.ComponentModel.TypeDescriptor")
      return null;

    var type = asked is TypeOfExpressionSyntax named ? model.GetTypeInfo(named.Type).Type
      : asked is IdentifierNameSyntax or MemberAccessExpressionSyntax ? model.GetTypeInfo(asked).Type : null;
    var converter = type switch {
      _ when Derives(type, "System.Drawing.Font") => "FontConverter",
      _ when Derives(type, "System.Drawing.Image") => "ImageConverter",
      _ when Derives(type, "System.Drawing.Icon") => "IconConverter",
      _ when Derives(type, "System.Drawing.Imaging.ImageFormat") => "ImageFormatConverter",
      _ => null,
    };
    if (converter is null)
      return null;

    this.Record(node, "TypeDescriptor.GetConverter", $"Use the package's {converter}: nothing is looked up by reflection.");
    this.UsesCompat = true;
    return ParseExpression($"new global::{Shim}.{converter}()").WithTriviaFrom(node);
  }

  private static bool Derives(ITypeSymbol? type, string name) {
    for (var t = type; t is not null; t = t.BaseType)
      if (t.ToDisplayString() == name)
        return true;
    return false;
  }

  /// <summary><c>e.Graphics</c> as the package's Graphics: the handler's local, or a new one around the surface where there is none.</summary>
  private ExpressionSyntax? DrawingSurface(MemberAccessExpressionSyntax node) {
    if (!_drawing || !IsSurface(model, node) && !this.IsChartingSurface(node))
      return null;
    if (this.SurfaceLocal(node.Expression) is { } local)
      return IdentifierName(local).WithTriviaFrom(node);
    return ParseExpression($"new global::{Shim}.Graphics({this.Visit(node.Expression)}.Graphics)").WithTriviaFrom(node);
  }

  /// <summary>
  /// GDI+'s in-place image edits, <c>image.RotateFlip(type)</c>, <c>bitmap.MakeTransparent([colour])</c>,
  /// <c>bitmap.ApplyEffect(effect[, area])</c> and <c>bitmap.ConvertFormat(format, …)</c>, as a statement on an image the
  /// code can assign: <c>image = image.RotateFlipped(type)</c>, as a NativeForms image never changes and the package
  /// makes the edited copy. Any other receiver is left to the compiler check; <c>ApplyEffect</c> and
  /// <c>ConvertFormat</c> then edit an off-screen bitmap in place.
  /// </summary>
  private ExpressionSyntax? InPlaceImageEdit(InvocationExpressionSyntax node) {
    // GDI+'s edits return nothing, so the call is a statement or a void member's expression body.
    if (node.Parent is not (ExpressionStatementSyntax or ArrowExpressionClauseSyntax) || node.Expression is not MemberAccessExpressionSyntax { Name.Identifier.ValueText: "RotateFlip" or "MakeTransparent" or "ApplyEffect" or "ConvertFormat" } access
        || model.GetSymbolInfo(node).Symbol is not IMethodSymbol method || !IsGdiPlusImage(method) || !this.IsAssignableChain(access.Expression))
      return null;

    var arguments = (ArgumentListSyntax)this.Visit(node.ArgumentList)!;
    var edit = method.Name switch { "RotateFlip" => "RotateFlipped", "ApplyEffect" => "WithEffect", "ConvertFormat" => "WithFormat", _ => "MadeTransparent" };
    return this.ImageCopyAssigned(node, access, edit, arguments.WithoutTrivia());
  }

  /// <summary>
  /// GDI+'s <c>image.Palette = palette</c> as a statement on an image the code can assign:
  /// <c>image = image.WithPalette(palette)</c>, the recoloured copy, or the off-screen bitmap itself with its palette set.
  /// </summary>
  private ExpressionSyntax? InPlacePalette(AssignmentExpressionSyntax node)
    => node.IsKind(SyntaxKind.SimpleAssignmentExpression) && node.Parent is ExpressionStatementSyntax or ArrowExpressionClauseSyntax
       && node.Left is MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Palette" } access
       && model.GetSymbolInfo(access).Symbol is IPropertySymbol property && IsGdiPlusImage(property) && this.IsAssignableChain(access.Expression)
      ? this.ImageCopyAssigned(node, access, "WithPalette", ArgumentList(SingletonSeparatedList(Argument(((ExpressionSyntax)this.Visit(node.Right)!).WithoutTrivia()))))
      : null;

  private ExpressionSyntax ImageCopyAssigned(ExpressionSyntax node, MemberAccessExpressionSyntax access, string edit, ArgumentListSyntax arguments) {
    var receiver = ((ExpressionSyntax)this.Visit(access.Expression)!).WithoutTrivia();
    var member = access.Name.Identifier.ValueText;
    this.Record(node, member, $"An image never changes: {member} assigns the edited copy {edit} makes; dispose the old one where the code owns it.");
    _imports.Add(WinFormsMapping.CompatNamespace);
    this.UsesCompat = true;
    return ParseExpression($"{receiver} = {receiver}.{edit}{arguments}").WithTriviaFrom(node);
  }

  private static bool IsGdiPlusImage(ISymbol member) => member.ContainingType.ToDisplayString() is "System.Drawing.Image" or "System.Drawing.Bitmap";

  // Only a plain chain of names: the receiver is read and written once each, so it must have no side effects.
  private bool IsAssignableChain(ExpressionSyntax expression) {
    return IsChain(expression) && model.GetSymbolInfo(expression).Symbol switch {
      ILocalSymbol { IsUsing: false, IsForEach: false, IsConst: false } or IParameterSymbol { RefKind: RefKind.None } => true,
      IFieldSymbol { IsReadOnly: false, IsConst: false } => true,
      IPropertySymbol { SetMethod: not null } => true,
      _ => false,
    };

    static bool IsChain(ExpressionSyntax expression) => expression switch {
      IdentifierNameSyntax => true,
      MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax } => true,
      MemberAccessExpressionSyntax { Expression: var inner } => IsChain(inner),
      _ => false,
    };
  }

  /// <summary>
  /// In converted drawing code, a call of a WinForms method that is handed a <c>Graphics</c> where the toolkit's takes an
  /// <c>IGraphics</c> (<c>Label.DrawImage(g, image, r, align)</c> from a derived label): each such argument as its surface.
  /// </summary>
  private InvocationExpressionSyntax? SurfaceCall(InvocationExpressionSyntax node, InvocationExpressionSyntax visited) {
    if (!_drawing || model.GetSymbolInfo(node).Symbol is not IMethodSymbol { ContainingType: { } owner } method || owner.ContainingNamespace?.ToDisplayString() != Forms
        || !TakesSurface(method) || this.ToolkitBaseName(owner) is not { } name || ToolkitTypes.Value.GetTypeByMetadataName(Toolkit + "." + name) is not { } toolkit
        || !toolkit.GetMembers(method.Name).OfType<IMethodSymbol>().Any(TakesSurface))
      return null;

    var arguments = visited.ArgumentList.Arguments;
    for (var i = 0; i < arguments.Count; ++i) {
      var graphics = node.ArgumentList.Arguments[i].Expression;
      if (IsGraphics(model.GetTypeInfo(graphics).Type))
        arguments = arguments.Replace(arguments[i], arguments[i].WithExpression(this.SurfaceOf(graphics, arguments[i].Expression)));
    }
    return visited.WithArgumentList(visited.ArgumentList.WithArguments(arguments));

    static bool TakesSurface(IMethodSymbol m) => m.Parameters.Any(p => p.Type.Name == "IGraphics" || IsGraphics(p.Type));
  }

  /// <summary>A control's <c>CreateGraphics()</c> as the package's Graphics around the toolkit's <c>ControlGraphics</c>, which it disposes with itself.</summary>
  private ExpressionSyntax? CreatedGraphics(InvocationExpressionSyntax node) {
    if (!_drawing || node.ArgumentList.Arguments.Count != 0 || !IsCreateGraphics(model.GetSymbolInfo(node).Symbol))
      return null;
    var visited = (InvocationExpressionSyntax)base.VisitInvocationExpression(node)!;
    return ParseExpression($"new global::{Shim}.Graphics({visited.WithoutTrivia()})").WithTriviaFrom(node);
  }

  private static bool IsCreateGraphics(ISymbol? symbol)
    => symbol is IMethodSymbol { Name: "CreateGraphics", Parameters.Length: 0, ReturnType: var type, ContainingType: var owner }
       && IsGraphics(type) && !GdiPlusMapping.IsDrawingType(owner.OriginalDefinition.ToDisplayString());

  /// <summary>Whether the solution declares the type, here or in a project this one references.</summary>
  private static bool IsOwn(INamedTypeSymbol type) => type.Locations.Any(static l => l.IsInSource) || type.ContainingAssembly?.Name == WinFormsConverter.ReferencedProjects;

  private static bool IsSurface(SemanticModel model, MemberAccessExpressionSyntax node)
    => node.Name.Identifier.ValueText == "Graphics"
       && model.GetSymbolInfo(node).Symbol is IPropertySymbol { Type: var type, ContainingType: var owner } && !IsOwn(owner)
       && IsGraphics(type) && !GdiPlusMapping.IsDrawingType(owner.OriginalDefinition.ToDisplayString());

  /// <summary>The local a block-bodied handler wraps its parameter's surface in, or <see langword="null"/> when it has no block to hold it.</summary>
  private string? SurfaceLocal(ExpressionSyntax receiver) {
    if (receiver is MemberAccessExpressionSyntax { Expression: IdentifierNameSyntax paint } && this.ChartingType(receiver) == "ChartGraphics")
      receiver = paint;
    if (receiver is not IdentifierNameSyntax || model.GetSymbolInfo(receiver).Symbol is not IParameterSymbol parameter
        || parameter.ContainingSymbol.DeclaringSyntaxReferences is not [var reference] || Body(reference.GetSyntax()) is null)
      return null;
    return parameter.Name == "e" ? "__graphics" : $"__{parameter.Name}Graphics";
  }

  private static BlockSyntax? Body(SyntaxNode function) => function switch {
    BaseMethodDeclarationSyntax m => m.Body,
    LocalFunctionStatementSyntax l => l.Body,
    AnonymousFunctionExpressionSyntax a => a.Block,
    AccessorDeclarationSyntax a => a.Body,
    _ => null,
  };

  /// <summary>The statements that open a function's block: one Graphics per parameter whose surface it draws on, disposed when the call ends.</summary>
  private IEnumerable<StatementSyntax> SurfaceLocals(BlockSyntax original) {
    if (!_drawing || original.Parent is null || Body(original.Parent) != original)
      yield break;

    var seen = new HashSet<string>(StringComparer.Ordinal);
    foreach (var access in original.DescendantNodes().OfType<MemberAccessExpressionSyntax>()) {
      // The chart's surface is on the event's ChartGraphics, or on one handed to the method.
      var through = this.IsChartingSurface(access) ? access.Expression as MemberAccessExpressionSyntax : null;
      if (!this.IsChartingSurface(access) && !IsSurface(model, access) || this.SurfaceLocal(access.Expression) is not { } local
          || model.GetSymbolInfo(through?.Expression ?? access.Expression).Symbol is not IParameterSymbol parameter
          || parameter.ContainingSymbol.DeclaringSyntaxReferences[0].GetSyntax() != original.Parent || !seen.Add(local))
        continue;
      yield return ParseStatement($"using var {local} = new global::{Shim}.Graphics({parameter.Name}{(through is null ? "" : ".ChartGraphics")}.Graphics);");
    }
  }

  public override SyntaxNode? VisitConstructorDeclaration(ConstructorDeclarationSyntax node)
    => this.DrawingMember(node, node.Identifier.ValueText, base.VisitConstructorDeclaration) ?? base.VisitConstructorDeclaration(node);

  public override SyntaxNode? VisitFieldDeclaration(FieldDeclarationSyntax node)
    => this.DrawingMember(node, string.Join(", ", node.Declaration.Variables.Select(v => v.Identifier.ValueText)), base.VisitFieldDeclaration)
       ?? base.VisitFieldDeclaration(node);

  /// <summary>Whether a using directive only brings in GDI+ names the conversion writes in full.</summary>
  private bool DrawingNamespace(UsingDirectiveSyntax node)
    => !designer && node.Alias is null && node.StaticKeyword.IsKind(SyntaxKind.None)
       && node.Name?.ToString() is "System.Drawing.Drawing2D" or "System.Drawing.Text" or "System.Drawing.Imaging" or "System.Drawing.Imaging.Effects" or "System.Windows.Forms.VisualStyles";
}
