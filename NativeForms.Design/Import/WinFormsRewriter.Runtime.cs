using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Hawkynt.NativeForms.Design;

// The code-behind runtime API (#471). Most of it carries over by name: Application, MessageBox, Clipboard, Cursor,
// Screen, SystemInformation, SendKeys and the Control members exist in the toolkit under WinForms' names. What
// differs in shape is rewritten here; the compatibility package serves what is too WinForms-specific for the toolkit.
internal sealed partial class WinFormsRewriter {
  /// <summary>Static members the compatibility package adds to a toolkit type, by WinForms type.</summary>
  private static readonly (string Type, string Member, string Note)[] CompatStatics = [
    (Forms + ".Application", "UseWaitCursor", "Sets UseWaitCursor on every open form."),
    (Forms + ".Application", "CommonAppDataRegistry", "The machine's registry key for the application; Windows only, Application.CommonAppDataPath elsewhere."),
    (Forms + ".Application", "UserAppDataRegistry", "The user's registry key for the application; Windows only, Application.UserAppDataPath elsewhere."),
    (Forms + ".Application", "VisualStyleState", "Where visual styles apply; VisualStyleRenderer.IsSupported follows the client area."),
  ];

  /// <summary>A runtime member whose shape differs, rewritten; or <see langword="null"/> to go on as usual.</summary>
  private ExpressionSyntax? RuntimeMember(MemberAccessExpressionSyntax node, string? type, string name) {
    foreach (var (owner, member, note) in CompatStatics)
      if (type == owner && name == member) {
        _imports.Add(WinFormsMapping.CompatNamespace);
        this.UsesCompat = true;
        this.Record(node, Simple(owner) + "." + member, $"Served by {WinFormsMapping.CompatPackage}. {note}");
        return null;
      }

    // Day.Default, the calendar's first day of the week by the culture, is the culture's own (#771).
    if (type == Forms + ".Day" && name == "Default") {
      this.Record(node, "Day.Default", "The culture's first day of the week.");
      return ParseExpression("global::System.Globalization.CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek").WithTriviaFrom(node);
    }

    // Drawing a cursor on a GDI+ Graphics is the package's extension member (#769).
    if (name is "Draw" or "DrawStretched" && model.GetSymbolInfo(node).Symbol is IMethodSymbol { ContainingType: { } cursor } && cursor.ToDisplayString() == Forms + ".Cursor") {
      _imports.Add(WinFormsMapping.CompatNamespace);
      this.UsesCompat = true;
      return null;
    }

    // The owner-draw arguments' DrawText(TextFormatFlags) is the package's extension member (#765).
    if (name == "DrawText" && model.GetSymbolInfo(node).Symbol is IMethodSymbol { Parameters: [{ Type.Name: "TextFormatFlags" }], ContainingType: { } drawn }
        && drawn.ToDisplayString() is Forms + ".DrawListViewItemEventArgs" or Forms + ".DrawListViewSubItemEventArgs" or Forms + ".DrawListViewColumnHeaderEventArgs") {
      _imports.Add(WinFormsMapping.CompatNamespace);
      this.UsesCompat = true;
      return null;
    }

    // KeyEventArgs.Modifiers is Keys in WinForms and the modifier flags in the toolkit: read the modifier bits of KeyData.
    if (model.GetSymbolInfo(node).Symbol is IPropertySymbol { ContainingType: { } args } property
        && args.ToDisplayString() == Forms + ".KeyEventArgs" && !IsWritten(node)) {
      var receiver = this.Visit(node.Expression)!.ToString();
      switch (property.Name) {
        case "Modifiers":
          this.Record(node, "KeyEventArgs.Modifiers", "Read the modifier bits of KeyData.");
          return ParseExpression($"({receiver}.KeyData & global::{Toolkit}.Keys.Modifiers)").WithTriviaFrom(node);
        case "KeyValue":
          this.Record(node, "KeyEventArgs.KeyValue", "Read the key code as a number.");
          return ParseExpression($"(int){receiver}.KeyCode").WithTriviaFrom(node);
      }
    }

    // WinForms' SubItems start with the item's own text, as the toolkit's Cells do; its SubItems are the texts after it (#765).
    if (model.GetSymbolInfo(node).Symbol is IPropertySymbol { Name: "SubItems", ContainingType: { } item } && item.ToDisplayString() == Forms + ".ListViewItem") {
      this.Record(node, "ListViewItem.SubItems", "Use Cells: the item's cells, its own text first, as WinForms' SubItems.");
      return ((MemberAccessExpressionSyntax)base.VisitMemberAccessExpression(node)!).WithName(IdentifierName("Cells").WithTriviaFrom(node.Name));
    }

    // The WebBrowser navigation arguments carry a Uri; the toolkit's WebView ones the address as a string (#578).
    if (model.GetSymbolInfo(node).Symbol is IPropertySymbol { Name: "Url", ContainingType: { } navigation }
        && navigation.ToDisplayString() is Forms + ".WebBrowserNavigatedEventArgs" or Forms + ".WebBrowserNavigatingEventArgs" or Forms + ".WebBrowserDocumentCompletedEventArgs"
        && !IsWritten(node)) {
      this.Record(node, navigation.Name + ".Url", "Make a Uri of the address the toolkit passes as a string.");
      return ParseExpression($"new global::System.Uri({this.Visit(node.Expression)}.Url, global::System.UriKind.RelativeOrAbsolute)").WithTriviaFrom(node);
    }

    return null;
  }

  /// <summary>
  /// WinForms' keyed indexers of the list view's collections as the toolkit's lookups: <c>Items[key]</c> is
  /// <c>Items.ItemByKey(key)</c> and <c>Columns[key]</c> <c>Columns.ColumnByKey(key)</c>, since the toolkit's collections
  /// are observable lists with an index-only indexer (#765).
  /// </summary>
  public override SyntaxNode? VisitElementAccessExpression(ElementAccessExpressionSyntax node) {
    if (model.GetSymbolInfo(node).Symbol is IPropertySymbol { IsIndexer: true, Parameters: [{ Type.SpecialType: SpecialType.System_String }], ContainingType: { } collection }
        && KeyedLookup(collection.ToDisplayString()) is { } lookup && !IsWritten(node)) {
      this.Record(node, Simple(collection.ToDisplayString()) + "[string]", $"Use {lookup}: the toolkit's collection is indexed by position only.");
      var receiver = (ExpressionSyntax)this.Visit(node.Expression)!;
      var key = (ArgumentSyntax)this.Visit(node.ArgumentList.Arguments[0])!;
      return InvocationExpression(MemberAccessExpression(SyntaxKind.SimpleMemberAccessExpression, receiver, IdentifierName(lookup)), ArgumentList(SingletonSeparatedList(key)))
        .WithTriviaFrom(node);
    }

    return base.VisitElementAccessExpression(node);
  }

  private static string? KeyedLookup(string collection) => collection switch {
    Forms + ".ListView.ListViewItemCollection" => "ItemByKey",
    Forms + ".ListView.ColumnHeaderCollection" => "ColumnByKey",
    Forms + ".ListViewGroupCollection" => "GroupByKey",
    _ => null,
  };

  /// <summary>
  /// <c>new ListViewItem(text, imageKey)</c> (and with a group) as the label with <c>ImageKey</c> (and <c>Group</c>) set:
  /// the toolkit's two-string constructor takes a sub-item text instead (#765). <see langword="null"/> for the others,
  /// which the toolkit has with WinForms' meaning.
  /// </summary>
  private ObjectCreationExpressionSyntax? ListViewItemCreation(ObjectCreationExpressionSyntax node, ObjectCreationExpressionSyntax result) {
    if (model.GetSymbolInfo(node).Symbol is not IMethodSymbol { Parameters: [{ Name: "text" }, { Name: "imageKey" }, ..] parameters }
        || result.ArgumentList?.Arguments is not { } arguments || arguments.Count != parameters.Length)
      return null;

    this.Record(node, "ListViewItem", "Set ImageKey: the toolkit's ListViewItem(string, string) takes the second column's text.");
    var set = new List<string> { $"ImageKey = {arguments[1].Expression}" };
    if (arguments.Count == 3)
      set.Add($"Group = {arguments[2].Expression}");
    if (result.Initializer is { } initializer)
      set.AddRange(initializer.Expressions.Select(static e => e.ToString()));
    return ((ObjectCreationExpressionSyntax)ParseExpression($"new {result.Type}({arguments[0]}) {{ {string.Join(", ", set)} }}")).WithTriviaFrom(node);
  }

  /// <summary>
  /// A GDI+ <c>Graphics</c> handed to a list's or tree's draw or measure arguments, or to a strip renderer's arguments,
  /// in converted drawing code, as the surface of the package's Graphics, and a handler's <c>e.Graphics</c> as it is:
  /// the toolkit's arguments paint on an <c>IGraphics</c> (#765, #770). <see langword="null"/>
  /// for any other creation, and outside drawing code, where <c>e.Graphics</c> already is the surface.
  /// </summary>
  private ObjectCreationExpressionSyntax? SurfaceArguments(ObjectCreationExpressionSyntax node, ObjectCreationExpressionSyntax result, string? source) {
    if (!_drawing || source is null || !TakesSurface(source)
        || node.ArgumentList is not { } original || result.ArgumentList is not { } visited || original.Arguments.Count != visited.Arguments.Count)
      return null;

    var arguments = visited.Arguments;
    for (var i = 0; i < arguments.Count; ++i) {
      var graphics = original.Arguments[i].Expression;
      if (!IsGraphics(model.GetTypeInfo(graphics).Type))
        continue;

      arguments = arguments.Replace(arguments[i], arguments[i].WithExpression(this.SurfaceOf(graphics, arguments[i].Expression)));
    }
    return result.WithArgumentList(visited.WithArguments(arguments));
  }

  /// <summary>Whether <paramref name="source"/> is one of the arguments that carry a surface to paint on.</summary>
  private static bool TakesSurface(string source)
    => source is Forms + ".DrawItemEventArgs" or Forms + ".StatusBarDrawItemEventArgs" or Forms + ".MeasureItemEventArgs" or Forms + ".DrawListViewItemEventArgs"
         or Forms + ".DrawListViewSubItemEventArgs" or Forms + ".DrawListViewColumnHeaderEventArgs" or Forms + ".DrawTreeNodeEventArgs"
       || IsStripRenderArguments(source);

  /// <summary>Whether <paramref name="type"/> is one of the arguments a strip renderer paints from (<c>ToolStripItemTextRenderEventArgs</c>, …).</summary>
  private static bool IsStripRenderArguments(string type)
    => type.StartsWith(Forms + ".ToolStrip", StringComparison.Ordinal) && type.EndsWith("RenderEventArgs", StringComparison.Ordinal);

  /// <summary>
  /// The toolkit surface of a GDI+ <c>Graphics</c> argument in converted drawing code: a handler's own
  /// <c>e.Graphics</c> as it is, any other Graphics (<paramref name="converted"/>, the package's) by its <c>Surface</c>.
  /// </summary>
  private ExpressionSyntax SurfaceOf(ExpressionSyntax original, ExpressionSyntax converted) {
    if (original is MemberAccessExpressionSyntax access && IsSurface(model, access))
      return ((ExpressionSyntax)base.VisitMemberAccessExpression(access)!).WithTriviaFrom(converted);

    var receiver = converted.WithoutTrivia();
    var text = receiver is IdentifierNameSyntax or MemberAccessExpressionSyntax or InvocationExpressionSyntax ? $"{receiver}" : $"({receiver})";
    return ParseExpression(text + ".Surface").WithTriviaFrom(converted);
  }

  // ControlStyles the toolkit's canvas always has: it paints through OnPaint, double-buffered, and repaints when resized.
  private const int CanvasStyles = 0x2 /* UserPaint */ | 0x10 /* ResizeRedraw */ | 0x2000 /* AllPaintingInWmPaint */
    | 0x10000 /* DoubleBuffer */ | 0x20000 /* OptimizedDoubleBuffer */;

  /// <summary><c>GetStyle</c> of a style the toolkit's canvas always has, as <see langword="true"/>; or <see langword="null"/> (#578).</summary>
  private ExpressionSyntax? ControlStyleQuery(InvocationExpressionSyntax node) {
    if (model.GetSymbolInfo(node).Symbol is not IMethodSymbol { Name: "GetStyle", ContainingType: { } owner } || owner.ToDisplayString() != Forms + ".Control"
        || node.ArgumentList.Arguments is not [var flag])
      return null;
    if (model.GetConstantValue(flag.Expression) is not { HasValue: true, Value: int styles } || (styles & ~CanvasStyles) != 0) {
      this.Record(node, "GetStyle", "NativeForms has no ControlStyles. Only UserPaint, ResizeRedraw, AllPaintingInWmPaint, DoubleBuffer and OptimizedDoubleBuffer, which its canvas always has, convert.", MigrationOutcome.NeedsAttention);
      return null;
    }
    this.Record(node, "GetStyle", "NativeForms has no ControlStyles: an owner-drawn control always paints itself through OnPaint, double-buffered, and repaints when resized.");
    return LiteralExpression(SyntaxKind.TrueLiteralExpression).WithTriviaFrom(node);
  }

  /// <summary>
  /// <c>timer.SynchronizingObject = this</c>, of a timer, a file watcher or a process: a control goes in as the package's
  /// <c>SynchronizeInvoke</c>, whose events come on the UI thread (#1168). <see langword="null"/> for any other assignment.
  /// </summary>
  private AssignmentExpressionSyntax? SynchronizingObject(AssignmentExpressionSyntax node, AssignmentExpressionSyntax visited) {
    if (!node.IsKind(SyntaxKind.SimpleAssignmentExpression) || DesignValue.LastIdentifier(node.Left) != "SynchronizingObject"
        || model.GetSymbolInfo(node.Left).Symbol is not IPropertySymbol { Type: var type } || type.ToDisplayString().TrimEnd('?') != "System.ComponentModel.ISynchronizeInvoke"
        || !Derives(model.GetTypeInfo(node.Right).Type, Forms + ".Control"))
      return null;

    this.Record(node, "SynchronizingObject", "Hand the control in as SynchronizeInvoke: the events come on the UI thread.");
    this.UsesCompat = true;
    return visited.WithRight(ParseExpression($"new global::{WinFormsMapping.CompatNamespace}.SynchronizeInvoke({visited.Right.WithoutTrivia()})").WithTriviaFrom(node.Right));
  }

  /// <summary>
  /// <c>Invoke</c>/<c>BeginInvoke(Delegate, params object[])</c> with a void delegate of one to three parameters, as the
  /// toolkit's generic overload: the arguments are evaluated at the call, each cast to its parameter's type (#578).
  /// </summary>
  private ExpressionSyntax? InvokeWithArguments(InvocationExpressionSyntax node) {
    if (node.Expression is not (IdentifierNameSyntax or MemberAccessExpressionSyntax)
        || model.GetSymbolInfo(node).Symbol is not IMethodSymbol { Parameters: [{ Type.Name: "Delegate" }, { IsParams: true }], ContainingType: { } owner } invoked
        || invoked.Name is not ("Invoke" or "BeginInvoke") || owner.ToDisplayString() != Forms + ".Control"
        || invoked.Name == "Invoke" && node.Parent is not ExpressionStatementSyntax
        || node.ArgumentList.Arguments.Count < 2
        || model.GetTypeInfo(node.ArgumentList.Arguments[0].Expression).Type is not INamedTypeSymbol { DelegateInvokeMethod: { ReturnsVoid: true, Parameters: { Length: >= 1 and <= 3 } parameters } })
      return null;

    var name = invoked.Name;
    var callback = node.ArgumentList.Arguments[0];
    var rest = node.ArgumentList.Arguments.Skip(1).Select(a => a.Expression).ToList();
    List<ExpressionSyntax> values = rest is [ArrayCreationExpressionSyntax { Initializer: { } array }] ? [.. array.Expressions]
      : rest is [ImplicitArrayCreationExpressionSyntax { Initializer: { } implicitArray }] ? [.. implicitArray.Expressions]
      : rest;
    if (values.Count != parameters.Length)
      return null;

    var method = callback.Expression is ObjectCreationExpressionSyntax { ArgumentList.Arguments: [var target] } creation && model.GetTypeInfo(creation).Type?.TypeKind == TypeKind.Delegate
      ? this.Visit(target.Expression)!.ToString()
      : $"{this.Visit(callback.Expression)}.Invoke";
    var arguments = new List<string> { method };
    for (var i = 0; i < values.Count; ++i) {
      var value = this.Visit(values[i])!.ToString();
      var type = parameters[i].Type;
      arguments.Add(SymbolEqualityComparer.Default.Equals(model.GetTypeInfo(values[i]).Type, type) ? value
        : values[i] is IdentifierNameSyntax or LiteralExpressionSyntax or MemberAccessExpressionSyntax or ThisExpressionSyntax ? $"({this.TypeText(type)}){value}"
        : $"({this.TypeText(type)})({value})");
    }
    this.Record(node, name, "Pass the arguments to the NativeForms generic overload; each is evaluated at the call.");
    var receiver = node.Expression is MemberAccessExpressionSyntax access ? this.Visit(access.Expression) + "." : "";
    return ParseExpression($"{receiver}{name}({string.Join(", ", arguments)})").WithTriviaFrom(node);
  }

  /// <summary>
  /// <c>ImageList.Draw(g, …)</c> in converted drawing code with the package's Graphics handed in as its surface, and a
  /// handler's <c>e.Graphics</c> as it is: the toolkit's list paints on an <c>IGraphics</c> (#765). <see langword="null"/>
  /// for any other call, and outside drawing code, where <c>e.Graphics</c> already is the surface.
  /// </summary>
  private InvocationExpressionSyntax? ImageListDraw(InvocationExpressionSyntax node, InvocationExpressionSyntax visited) {
    if (!_drawing || model.GetSymbolInfo(node).Symbol is not IMethodSymbol { Name: "Draw", ContainingType: var owner, Parameters: [{ Type: var first }, ..] }
        || owner.ToDisplayString() != Forms + ".ImageList" || !IsGraphics(first)
        || node.ArgumentList.Arguments is not [var graphics, ..] || visited.ArgumentList.Arguments is not [var converted, ..])
      return null;

    var arguments = visited.ArgumentList.Arguments;
    return visited.WithArgumentList(visited.ArgumentList.WithArguments(
      arguments.Replace(converted, converted.WithExpression(this.SurfaceOf(graphics.Expression, converted.Expression)))));
  }

  /// <summary>A type as the converted code names it.</summary>
  private string TypeText(ITypeSymbol type)
    => type is INamedTypeSymbol { IsGenericType: false, SpecialType: SpecialType.None } named && this.TargetType(named.ToDisplayString()) is { } target
      ? "global::" + target
      : type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
}
