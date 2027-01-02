using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Hawkynt.NativeForms.Design;

// System.Windows.Forms.DataVisualization.Charting ships as a package of its own, outside the reference pack, so
// its types never resolve. The chart's element graph is resolved from the syntax instead: the declared or created
// type of a local or field, then the member that leads to the next element (chart1.ChartAreas[0].AxisX is an Axis).
internal sealed partial class WinFormsRewriter {
  private const string ChartingSource = Forms + ".DataVisualization.Charting";
  private const string ChartingTarget = Toolkit + ".Charting";

  /// <summary>Text whose presence in any converted file turns the chart rewrites on.</summary>
  internal const string ChartingMarker = "DataVisualization.Charting";

  /// <summary>
  /// Whether a file of the project names the DataVisualization namespace. Only then do simple names such as
  /// <c>Series</c> or <c>Title</c> mean chart types, and the project needs the charting package.
  /// </summary>
  internal bool Charting { get; init; }

  /// <summary>Whether sources bring the chart control themselves, so its types are not the package's (#1097).</summary>
  internal static bool DeclaresChart(IReadOnlySet<string> declared) => declared.Contains(ChartingSource + ".Chart");

  internal static bool IsChartingSource(string? type) => type?.StartsWith(ChartingSource + ".", StringComparison.Ordinal) == true;

  /// <summary>The simple DataVisualization type name a type written in the source names, or <see langword="null"/>.</summary>
  private string? ChartingName(TypeSyntax? syntax) {
    if (!this.Charting || syntax is null)
      return null;

    var written = syntax.ToString().Replace("global::", "", StringComparison.Ordinal);
    if (IsChartingSource(written))
      return Simple(written);
    return syntax is IdentifierNameSyntax && IsChartingSource(Mapping.FindType(written)?.Source) ? written : null;
  }

  /// <summary>
  /// The DataVisualization type an expression has, or <see langword="null"/>: a simple name such as <c>Axis</c>,
  /// or an element type and <c>[]</c> for one of the chart's collections.
  /// </summary>
  private string? ChartingType(ExpressionSyntax? expression) {
    switch (expression) {
      case ParenthesizedExpressionSyntax p:
        return this.ChartingType(p.Expression);
      case CastExpressionSyntax c:
        return this.ChartingName(c.Type);
      case ObjectCreationExpressionSyntax o:
        return this.ChartingName(o.Type);
      case ElementAccessExpressionSyntax e:
        return this.ChartingType(e.Expression) is { } collection && collection.EndsWith("[]", StringComparison.Ordinal) ? collection[..^2] : null;
      case MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax, Name: var field }:
        return this.ChartingVariable(field);
      case MemberAccessExpressionSyntax m:
        return this.ChartingType(m.Expression) is { } owner ? ChartingMember(owner, m.Name.Identifier.ValueText) : null;
      case InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Expression: var receiver, Name: var method } }:
        return (method.Identifier.ValueText, this.ChartingType(receiver)) switch {
          ("HitTest", "Chart") => "HitTestResult",
          ("Add", { } list) when list.EndsWith("[]", StringComparison.Ordinal) => list[..^2],
          _ => null,
        };
      case IdentifierNameSyntax i:
        return this.ChartingVariable(i);
      default:
        return null;
    }
  }

  private string? ChartingVariable(SimpleNameSyntax name) {
    var symbol = model.GetSymbolInfo(name).Symbol;
    if (symbol is ILocalSymbol or IFieldSymbol or IParameterSymbol)
      foreach (var reference in symbol.DeclaringSyntaxReferences)
        switch (reference.GetSyntax()) {
          case VariableDeclaratorSyntax { Parent: VariableDeclarationSyntax declaration } declarator:
            return declaration.Type.IsVar ? this.ChartingType(declarator.Initializer?.Value) : this.ChartingName(declaration.Type);
          case ParameterSyntax parameter:
            return this.ChartingName(parameter.Type);
          case ForEachStatementSyntax { Type.IsVar: false } each:
            return this.ChartingName(each.Type);
          case ForEachStatementSyntax each when this.ChartingType(each.Expression) is { } all && all.EndsWith("[]", StringComparison.Ordinal):
            return all[..^2];
          case SingleVariableDesignationSyntax { Parent: DeclarationPatternSyntax pattern }:
            return this.ChartingName(pattern.Type);
        }
    return symbol is null && _fields.TryGetValue(name.Identifier.ValueText, out var type) && IsChartingSource(type) ? Simple(type) : null;
  }

  /// <summary>The element a member of a DataVisualization type leads to.</summary>
  private static string? ChartingMember(string owner, string member) => (owner, member) switch {
    ("Chart", "ChartAreas") => "ChartArea[]",
    ("Chart", "Series") => "Series[]",
    ("Chart", "Legends") => "Legend[]",
    ("Chart", "Titles") => "Title[]",
    ("Chart" or "Border3DAnnotation", "BorderSkin") => "BorderSkin",
    ("Chart" or "AnnotationGroup", "Annotations") => "Annotation[]",
    ("Chart", "Images") => "NamedImage[]",
    ("PolylineAnnotation" or "PolygonAnnotation", "GraphicsPathPoints") => "AnnotationPathPoint[]",
    ("AnnotationPositionChangingEventArgs", "Annotation") => "Annotation",
    (_, "AxisX" or "AxisY") when owner.EndsWith("Annotation", StringComparison.Ordinal) || owner == "AnnotationGroup" => "Axis",
    (_, "AnchorDataPoint") => "DataPoint",
    (_, "AnnotationGroup") => "AnnotationGroup",
    (_, "SmartLabelStyle") => "SmartLabelStyle",
    ("Series", "EmptyPointStyle") => "DataPoint",
    ("ChartPaintEventArgs", "ChartGraphics") => "ChartGraphics",
    ("ChartPaintEventArgs", "Chart") => "Chart",
    ("ChartPaintEventArgs", "Position") => "ElementPosition",
    ("ToolTipEventArgs", "HitTestResult") => "HitTestResult",
    ("Chart", "Printing") => "PrintingManager",
    ("Chart", "Serializer") => "ChartSerializer",
    ("Chart", "DataManipulator") => "DataManipulator",
    ("DataManipulator", "Statistics") => "StatisticFormula",
    ("ChartArea", "AxisX" or "AxisY" or "AxisX2" or "AxisY2") => "Axis",
    ("ChartArea", "Area3DStyle") => "ChartArea3DStyle",
    ("ChartArea", "Position" or "InnerPlotPosition") or ("Legend" or "Title", "Position") => "ElementPosition",
    ("Legend", "CustomItems") => "LegendItem[]",
    ("Legend", "CellColumns") => "LegendCellColumn[]",
    ("LegendItem", "Cells") => "LegendCell[]",
    ("LegendCell" or "LegendCellColumn", "Margins") => "Margins",
    ("ChartArea", "CursorX" or "CursorY") => "Cursor",
    ("ChartArea", "Axes") => "Axis[]",
    ("Axis", "ScaleView") => "AxisScaleView",
    ("Axis", "ScrollBar") => "AxisScrollBar",
    ("Axis", "ScaleBreakStyle") => "AxisScaleBreakStyle",
    ("ViewEventArgs" or "CursorEventArgs" or "ScrollBarEventArgs" or "AxisScrollBar" or "HitTestResult", "Axis") => "Axis",
    ("ViewEventArgs" or "CursorEventArgs" or "ScrollBarEventArgs" or "AxisScrollBar" or "HitTestResult", "ChartArea") => "ChartArea",
    ("HitTestResult", "Series") => "Series",
    ("Axis", "StripLines") => "StripLine[]",
    ("Axis", "CustomLabels") => "CustomLabel[]",
    ("Axis", "MajorGrid" or "MinorGrid") => "Grid",
    ("Axis", "MajorTickMark" or "MinorTickMark") => "TickMark",
    ("Axis", "LabelStyle") => "LabelStyle",
    ("Series", "Points") => "DataPoint[]",
    _ => null,
  };

  /// <summary>
  /// A chart element named by indexing the chart's collections with values (<c>chart1.ChartAreas["Default"].AxisX</c>):
  /// getting it changes nothing, so a dropped setting on it can go whole.
  /// </summary>
  private bool IsChartElement(ExpressionSyntax receiver)
    => this.Charting && this.ChartingType(receiver) is not null
      && receiver.DescendantNodesAndSelf().All(static n => n is not (InvocationExpressionSyntax or BaseObjectCreationExpressionSyntax or AssignmentExpressionSyntax or AwaitExpressionSyntax
        or PostfixUnaryExpressionSyntax or PrefixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.PreIncrementExpression or (int)SyntaxKind.PreDecrementExpression }));

  /// <summary>The owner of a chart member for the tier rules, or <see langword="null"/>.</summary>
  private string? ChartingOwner(ExpressionSyntax expression)
    => this.ChartingType(expression) is { } type && !type.EndsWith("[]", StringComparison.Ordinal) ? ChartingSource + "." + type : null;

  /// <summary>A renamed member of a chart element, or <see langword="null"/>.</summary>
  private SyntaxNode? ChartingRename(MemberAccessExpressionSyntax node) {
    if (!this.Charting || this.ChartingOwner(node.Expression) is not { } owner)
      return null;

    var name = node.Name.Identifier.ValueText;
    var map = node.Parent is InvocationExpressionSyntax call && call.Expression == node
      ? Mapping.FindMethod(owner, name)
      : Mapping.FindProperty(owner, name) ?? Mapping.FindEvent(owner, name);
    if (map is not { Kind: WinFormsMemberKind.Rename, Target: { } renamed })
      return null;

    this.Record(node, name, $"Renamed to {renamed}.");
    return ((MemberAccessExpressionSyntax)base.VisitMemberAccessExpression(node)!).WithName(IdentifierName(renamed).WithTriviaFrom(node.Name));
  }

  /// <summary>A renamed member set by the initializer of a chart element (<c>new Series { BorderWidth = 2 }</c>), or <see langword="null"/>.</summary>
  private SyntaxNode? ChartingRename(IdentifierNameSyntax node) {
    if (!this.Charting || node.Parent is not AssignmentExpressionSyntax { Parent: InitializerExpressionSyntax { Parent: ObjectCreationExpressionSyntax creation } } set || set.Left != node
        || this.ChartingName(creation.Type) is not { } created
        || Mapping.FindProperty(ChartingSource + "." + created, node.Identifier.ValueText) is not { Kind: WinFormsMemberKind.Rename, Target: { } renamed })
      return null;

    this.Record(node, node.Identifier.ValueText, $"Renamed to {renamed}.");
    return IdentifierName(renamed).WithTriviaFrom(node);
  }

  /// <summary><c>e.ChartGraphics.Graphics</c>, the GDI+ surface of a chart's paint handler, whose type never resolves.</summary>
  private bool IsChartingSurface(MemberAccessExpressionSyntax node)
    => this.Charting && node.Name.Identifier.ValueText == "Graphics" && this.ChartingType(node.Expression) == "ChartGraphics";

  /// <summary>
  /// <c>SaveImage</c> with a GDI+ image format, whose encoders are the compatibility package's: the chart hands its
  /// picture to them. <see langword="null"/> for any other call.
  /// </summary>
  private SyntaxNode? ChartingSave(InvocationExpressionSyntax node, InvocationExpressionSyntax visited) {
    if (!this.Charting || node.Expression is not MemberAccessExpressionSyntax { Name.Identifier.ValueText: "SaveImage" } call || this.ChartingType(call.Expression) != "Chart"
        || node.ArgumentList.Arguments is not [_, { Expression: var format }] || visited.ArgumentList.Arguments is not [_, var converted]
        || model.GetTypeInfo(format).Type?.ToDisplayString() != "System.Drawing.Imaging.ImageFormat")
      return null;

    _imports.Add(WinFormsMapping.CompatNamespace);
    this.UsesCompat = true;
    this.Record(node, "SaveImage", "The picture is written by the encoder of the image format.");
    var write = ParseExpression($"(__picture, __stream) => __picture.Save(__stream, {converted.Expression.WithoutTrivia()})");
    return visited.WithArgumentList(visited.ArgumentList.ReplaceNode(converted.Expression, write.WithLeadingTrivia(converted.Expression.GetLeadingTrivia())));
  }

  /// <summary>
  /// <c>chart.Series.Add("Sales")</c> and the like for areas, legends and titles, which create the element: created with the
  /// defaults of DataVisualization, a title with its text. <see langword="null"/> for any other call.
  /// </summary>
  private InvocationExpressionSyntax? ChartingAdd(InvocationExpressionSyntax node) {
    if (!this.Charting || node is not { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Add" } method, ArgumentList.Arguments: [{ Expression: var name } argument] }
        || this.ChartingType(method.Expression) is not { } list || (list == "Series[]" ? "ChartSeries" : list == "ChartArea[]" ? "ChartArea" : list == "Legend[]" ? "ChartLegend" : list == "Title[]" ? "ChartTitle" : null) is not { } target
        || model.GetTypeInfo(name).Type?.SpecialType != SpecialType.System_String)
      return null;

    var type = list[..^2];
    var defaults = (ChartingDefaults(type) ?? []).Select(static d => d.Target.Replace(".MajorGrid.Enabled = true", " = { MajorGrid = { Enabled = true } }", StringComparison.Ordinal))
      .Concat(this.TypeDefaults(node, type, [], "") is { Length: > 0 } own ? ["Options = { " + string.Join(", ", own) + " }"] : []).ToArray();
    this.Record(node, type, defaults.Length == 0 ? "Created with its text." : "Keep the DataVisualization look: " + string.Join(", ", defaults) + ".");
    var visited = ((ArgumentSyntax)this.Visit(argument)!).WithoutTrivia();
    var created = ParseExpression($"new global::{ChartingTarget}.{target}({visited})" + (defaults.Length == 0 ? "" : " { " + string.Join(", ", defaults) + " }"));
    var call = (ExpressionSyntax)this.Visit(method.Expression)!;
    return InvocationExpression(method.WithExpression(call).WithName(IdentifierName(node.Parent is ExpressionStatementSyntax ? "Add" : "Append")), ArgumentList(SingletonSeparatedList(Argument(created)))).WithTriviaFrom(node);
  }

  /// <summary>
  /// <c>Enum.Parse(typeof(SeriesChartType), "Point")</c> and <c>Enum.TryParse&lt;MarkerStyle&gt;(…)</c>, whose names are not all
  /// those of the charting package: read by <c>ChartNames</c>, which knows both. <see langword="null"/> for any other call.
  /// </summary>
  private InvocationExpressionSyntax? ChartingParse(InvocationExpressionSyntax node) {
    if (!this.Charting || node.Expression is not MemberAccessExpressionSyntax { Name: { Identifier.ValueText: "Parse" or "TryParse" } method, Expression: var receiver }
        || this.SourceType(receiver) is not { } source || source != "System.Enum" && !IsChartingSource(source))
      return null;

    var arguments = node.ArgumentList.Arguments;
    var type = method is GenericNameSyntax { TypeArgumentList.Arguments: [var given] } ? given
      : method.Identifier.ValueText == "Parse" && arguments is [{ Expression: TypeOfExpressionSyntax { Type: var asked } }, _, ..] ? asked : null;
    var asks = type is null ? null : this.SourceType(type) is { } full && IsChartingSource(full) ? full : IsChartingSource(type.ToString()) ? type.ToString() : null;
    if (asks is null || Simple(asks) is not ("SeriesChartType" or "MarkerStyle" or "ChartDashStyle" or "ChartImageFormat" or "ChartColorPalette" or "LegendItemOrder")
        || Mapping.FindEnum(asks) is not { } map)
      return null;

    this.Record(node, method.Identifier.ValueText + " " + Simple(asks), $"Read by ChartNames, which knows the names of {Simple(asks)} and of {map.Target}.");
    var visited = ArgumentList(SeparatedList(arguments.Skip(method is GenericNameSyntax ? 0 : 1).Select(a => ((ArgumentSyntax)this.Visit(a)!).WithoutTrivia())))
      .NormalizeWhitespace();
    return InvocationExpression(ParseExpression($"global::{ChartingTarget}.ChartNames.{method.Identifier.ValueText}<global::{map.Target}>"), visited).WithTriviaFrom(node);
  }

  /// <summary>
  /// <c>annotation.GraphicsPath.AddPolygon(points)</c>, which draws on in the path of a line annotation: the shape as a
  /// path of its own, whose points the annotation takes over. <see langword="null"/> for any other call.
  /// </summary>
  private string[]? ChartingPathCall(ExpressionSyntax expression) {
    if (!this.Charting || expression is not InvocationExpressionSyntax {
          Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: var shape, Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "GraphicsPath", Expression: var annotation } },
          ArgumentList.Arguments: var arguments,
        } || this.ChartingType(annotation) is not ("PolylineAnnotation" or "PolygonAnnotation"))
      return null;

    bool? joins = shape switch {
      "AddLine" or "AddLines" or "AddArc" or "AddBezier" or "AddBeziers" or "AddCurve" => true,
      "AddPolygon" or "AddRectangle" or "AddRectangles" or "AddEllipse" or "AddPie" or "AddClosedCurve" or "AddString" => false,
      _ => null,
    };
    var target = this.Visit(annotation)!.WithoutTrivia();
    if (shape == "Reset") {
      this.Record(expression, "GraphicsPath.Reset", "Clears PathPoints.");
      return [$"{target}.PathPoints.Clear();"];
    }
    if (joins is not { } connect)
      return null;

    this.UsesCompat = true;
    this.Record(expression, "GraphicsPath." + shape, "The shape is a path of its own, and its points are added to PathPoints.");
    return [$"using (var __path = new global::{Shim}.GraphicsPath()) {{ __path.{shape}({string.Join(", ", arguments.Select(a => this.Visit(a)!.WithoutTrivia()))}); {target}.AddPath(__path.PathPoints, __path.PathTypes{(connect ? ", true" : "")}); }}"];
  }

  /// <summary>
  /// <c>chart.Printing.PrintPaint(g, bounds)</c> in converted drawing code: the chart draws on the toolkit's surface, not
  /// on the compatibility package's Graphics around it. <see langword="null"/> for any other call.
  /// </summary>
  private InvocationExpressionSyntax? ChartingPrint(InvocationExpressionSyntax node, InvocationExpressionSyntax visited) {
    if (!this.Charting || !_drawing || node.Expression is not MemberAccessExpressionSyntax { Name.Identifier.ValueText: "PrintPaint" } call || this.ChartingType(call.Expression) != "PrintingManager"
        || node.ArgumentList.Arguments is not [var graphics, _] || visited.ArgumentList.Arguments is not [var converted, _])
      return null;

    return visited.WithArgumentList(visited.ArgumentList.ReplaceNode(converted.Expression, this.SurfaceOf(graphics.Expression, converted.Expression)));
  }

  /// <summary>
  /// A GDI+ StringAlignment set to or compared with a legend's alignment, which is the charting package's own, or
  /// <see langword="null"/>.
  /// </summary>
  private SyntaxNode? ChartingAlignment(MemberAccessExpressionSyntax node) {
    if (!this.Charting || node.Expression.ToString() is not { } written || Simple(written) != "StringAlignment")
      return null;

    ExpressionSyntax? other = null;
    SyntaxNode child = node;
    for (var at = node.Parent; at is ExpressionSyntax && other is null; child = at, at = at.Parent)
      switch (at) {
        case AssignmentExpressionSyntax set when set.Right == child:
          other = set.Left;
          break;
        case BinaryExpressionSyntax { RawKind: (int)SyntaxKind.EqualsExpression or (int)SyntaxKind.NotEqualsExpression } equality:
          other = equality.Left == child ? equality.Right : equality.Left;
          break;
        case ParenthesizedExpressionSyntax or ConditionalExpressionSyntax:
          break;
        default:
          return null;
      }

    var owner = other switch {
      MemberAccessExpressionSyntax { Name.Identifier.ValueText: var name } member when IsAlignment(name) => this.ChartingOwner(member.Expression),
      IdentifierNameSyntax { Identifier.ValueText: var name, Parent.Parent: InitializerExpressionSyntax { Parent: ObjectCreationExpressionSyntax creation } }
        when IsAlignment(name) && this.ChartingName(creation.Type) is { } created => ChartingSource + "." + created,
      _ => null,
    };
    return owner is null ? null : ParseExpression($"global::{ChartingTarget}.ChartAlignment.{node.Name}").WithTriviaFrom(node);
  }

  private static bool IsAlignment(string member) => member is "Alignment" or "TitleAlignment" or "HeaderAlignment" or "TextAlignment" or "TextLineAlignment";

  /// <summary>
  /// A GDI+ StringAlignment that is not written out (parsed from a list, held in a variable) and set to one of a chart
  /// element, as the charting package's with the same value; <see langword="null"/> for any other assignment.
  /// </summary>
  private SyntaxNode? ChartingAlignment(AssignmentExpressionSyntax node, AssignmentExpressionSyntax visited) {
    if (!this.Charting || node.Left is not MemberAccessExpressionSyntax { Name.Identifier.ValueText: var name } member || !IsAlignment(name)
        || node.Right.DescendantNodesAndSelf().OfType<MemberAccessExpressionSyntax>().Any(m => this.ChartingAlignment(m) is not null)
        || model.GetTypeInfo(node.Right).Type?.ToDisplayString() != "System.Drawing.StringAlignment" || this.ChartingOwner(member.Expression) is null)
      return null;

    this.Record(node, name, $"Cast to {ChartingTarget}.ChartAlignment, which has the same values.");
    return visited.WithRight(ParseExpression($"(global::{ChartingTarget}.ChartAlignment)({visited.Right.WithoutTrivia()})").WithTriviaFrom(visited.Right));
  }

  /// <summary>
  /// A font read from a chart element, which has none of its own until one is set: then the default font stands in, as
  /// in DataVisualization. <see langword="null"/> for any other member.
  /// </summary>
  private SyntaxNode? ChartingFont(MemberAccessExpressionSyntax node) {
    if (!this.Charting || node.Name.Identifier.ValueText is not ("Font" or "TitleFont" or "HeaderFont") || !IsRead(node)
        || node.Parent is BinaryExpressionSyntax { RawKind: (int)SyntaxKind.EqualsExpression or (int)SyntaxKind.NotEqualsExpression or (int)SyntaxKind.CoalesceExpression } or IsPatternExpressionSyntax
        || node.Parent is AssignmentExpressionSyntax { Left: MemberAccessExpressionSyntax target } && this.ChartingOwner(target.Expression) is not null
        || this.ChartingOwner(node.Expression) is not { } owner || Simple(owner) == "Chart" || Mapping.FindProperty(owner, node.Name.Identifier.ValueText) is not { Conversion: WinFormsConversion.Font })
      return null;

    this.Record(node, node.Name.Identifier.ValueText, "None until it is set; the default font stands in.");
    if (node.Parent is MemberAccessExpressionSyntax) {
      // Font.Name, Font.Size and the like are the package's.
      _imports.Add(WinFormsMapping.CompatNamespace);
      this.UsesCompat = true;
    }
    return ParseExpression($"({base.VisitMemberAccessExpression(node)!.WithoutTrivia()} ?? global::{Toolkit}.Control.DefaultFont)").WithTriviaFrom(node);
  }

  /// <summary>
  /// A colour read from a chart element, which has none of its own until one is set: then black stands in, as in
  /// DataVisualization, and for the brush or pen of a series the colour of its palette. <see langword="null"/> for any other member.
  /// </summary>
  private SyntaxNode? ChartingColor(MemberAccessExpressionSyntax node) {
    var name = node.Name.Identifier.ValueText;
    if (!this.Charting || name is not ("Color" or "ForeColor" or "TitleForeColor" or "LabelForeColor" or "LineColor") || !IsRead(node)
        || node.Parent is BinaryExpressionSyntax or IsPatternExpressionSyntax or MemberAccessExpressionSyntax
        || node.Parent is AssignmentExpressionSyntax { Left: MemberAccessExpressionSyntax target } && this.ChartingOwner(target.Expression) is not null
        || this.ChartingOwner(node.Expression) is not { } owner || Mapping.FindProperty(owner, name) is null)
      return null;

    if (name == "Color") {
      if (Simple(owner) != "Series" || node.Parent?.Parent?.Parent is not ObjectCreationExpressionSyntax { Type: var made } || Simple(made.ToString()) is not ("SolidBrush" or "Pen"))
        return null;

      this.Record(node, name, "The colour the series is drawn in, from the palette when it has none of its own.");
      return ParseExpression($"{((ExpressionSyntax)this.Visit(node.Expression)!).WithoutTrivia()}.EffectiveColor").WithTriviaFrom(node);
    }

    // The element is read twice; one that a call returns is left alone.
    if (Simple(owner) is not ("Axis" or "LabelStyle" or "Title" or "Legend" or "Grid" or "TickMark" or "StripLine" or "Series" or "DataPoint")
        || node.DescendantNodes().Any(static n => n is InvocationExpressionSyntax or AssignmentExpressionSyntax or PostfixUnaryExpressionSyntax or PrefixUnaryExpressionSyntax))
      return null;

    this.Record(node, name, "Empty until it is set; black stands in.");
    var read = base.VisitMemberAccessExpression(node)!.WithoutTrivia();
    return ParseExpression($"({read}.IsEmpty ? global::System.Drawing.Color.Black : {read})").WithTriviaFrom(node);
  }

  /// <summary>
  /// The DataVisualization defaults that differ from the charting package's, for a chart element: a column chart in
  /// the BrightPastel palette with no implicit legend, thin series without markers and grid lines on both axes. Each
  /// is the WinForms member a later statement may set instead, and the NativeForms assignment.
  /// </summary>
  private static (string Source, string Target)[]? ChartingDefaults(string type) => type switch {
    "Chart" => [
      ("ChartType", $"ChartType = global::{ChartingTarget}.ChartType.Column"),
      ("Palette", $"ColorPalette = global::{ChartingTarget}.ChartColorPalette.BrightPastel"),
      ("ShowLegend", "ShowLegend = false"),
      ("BarsAtXValues", "BarsAtXValues = true"),
      ("StepsFromMinimum", "StepsFromMinimum = true"),
      ("ShowEmptyAxes", "ShowEmptyAxes = false"),
    ],
    "Series" => [
      ("BorderWidth", "LineWidth = 1"),
      ("MarkerStyle", $"MarkerStyle = global::{ChartingTarget}.ChartMarkerStyle.None"),
      ("MarkerSize", "MarkerSize = 5"),
    ],
    "ChartArea" => [("AxisX.MajorGrid.Enabled", "XAxis.MajorGrid.Enabled = true")],
    "Legend" => [("Alignment", $"Alignment = global::{ChartingTarget}.ChartAlignment.Near")],
    "LegendItem" => [
      ("BorderColor", "BorderColor = global::System.Drawing.Color.Black"),
      ("BorderWidth", "BorderWidth = 1"),
    ],
    "Title" => [],
    _ => null,
  };

  /// <summary>
  /// The defaults of a series that depend on its type: a funnel or pyramid shows its values by height, the latter from its
  /// base up, a stock chart labels closing prices, point and figure columns follow the high and the low, and areas, ranges,
  /// radars and bubbles are filled in their full colour.
  /// </summary>
  private string[] TypeDefaults(SyntaxNode creation, string type, IEnumerable<AssignmentExpressionSyntax> settings, string prefix) {
    if (type != "Series")
      return [];

    var own = (settings.LastOrDefault(a => a.Left.ToString() == prefix + "ChartType")?.Right as MemberAccessExpressionSyntax)?.Name.Identifier.ValueText switch {
      "Funnel" or "Pyramid" => (string[])[$"StageLayout = global::{ChartingTarget}.ChartStageLayout.Height"],
      "Stock" or "Candlestick" => [$"LabelPrice = global::{ChartingTarget}.ChartPriceValue.Close"],
      "PointAndFigure" => ["UsedHighValue = 0", "UsedLowValue = 1"],
      { } written when _filledTypes.Contains(written) => ["SolidFill = true"],
      _ => [],
    };
    return own is ["SolidFill = true"] || !this.MayBecomeFilled(creation) ? own : [.. own, "SolidFill = true"];
  }

  private static readonly HashSet<string> _filledTypes = new(["Area", "SplineArea", "StackedArea", "StackedArea100", "Range", "SplineRange", "Radar", "Bubble"], StringComparer.Ordinal);

  /// <summary>
  /// Whether the class gives a series a type later on, beside the statements that create it, which may be one that is
  /// filled: a type of these, or one that is only known at run time.
  /// </summary>
  private bool MayBecomeFilled(SyntaxNode creation) {
    if (creation.FirstAncestorOrSelf<TypeDeclarationSyntax>() is not { } type)
      return false;

    var block = creation.FirstAncestorOrSelf<BlockSyntax>();
    var parts = model.GetDeclaredSymbol(type)?.DeclaringSyntaxReferences.Select(static r => r.GetSyntax()) ?? [type];
    return parts.SelectMany(static p => p.DescendantNodes().OfType<AssignmentExpressionSyntax>())
      .Any(a => DesignValue.LastIdentifier(a.Left) == "ChartType" && a.FirstAncestorOrSelf<BlockSyntax>() != block
        && (a.Right is not MemberAccessExpressionSyntax { Name.Identifier.ValueText: var name } right || !right.Expression.ToString().EndsWith("SeriesChartType", StringComparison.Ordinal) || _filledTypes.Contains(name)));
  }

  /// <summary>
  /// The line widths to set to 1: a DataVisualization line is one pixel wide but not drawn before it has a dash style,
  /// the charting package's is a line of no width.
  /// </summary>
  private static IEnumerable<string> BorderWidths(string type, IEnumerable<AssignmentExpressionSyntax> settings, string prefix) {
    if (type == "Series") // its line has a width among the defaults
      yield break;

    var all = settings.ToArray();
    foreach (var (dash, width) in ((string, string)[])[("BorderDashStyle", "BorderWidth"), ("BorderlineDashStyle", "BorderlineWidth"), ("BorderSkin.BorderDashStyle", "BorderSkin.BorderWidth")])
      if (all.Any(a => a.Left.ToString() == prefix + dash && a.Right is not MemberAccessExpressionSyntax { Name.Identifier.ValueText: "NotSet" })
          && all.All(a => a.Left.ToString() != prefix + width))
        yield return width;
  }

  /// <summary>
  /// The statements that restore the DataVisualization defaults after a designer statement creating a chart
  /// element, but for the members a later statement of the block sets anyway.
  /// </summary>
  private IEnumerable<StatementSyntax> ChartingDefaults(StatementSyntax statement) {
    if (!this.Charting)
      return [];

    var (target, creation) = statement switch {
      ExpressionStatementSyntax { Expression: AssignmentExpressionSyntax { Left: var left, Right: ObjectCreationExpressionSyntax right } } => (left.ToString(), right),
      LocalDeclarationStatementSyntax { Declaration.Variables: [{ Initializer.Value: ObjectCreationExpressionSyntax value } variable] } => (variable.Identifier.ValueText, value),
      _ => (null, null),
    };
    if (target is null || this.ChartingName(creation?.Type) is not { } type || ChartingDefaults(type) is not { } defaults)
      return [];

    var settings = statement.Parent is BlockSyntax block
      ? block.Statements.SkipWhile(s => s != statement).Skip(1).OfType<ExpressionStatementSyntax>()
        .Select(s => s.Expression).OfType<AssignmentExpressionSyntax>().ToArray()
      : [];
    var later = settings.Select(a => a.Left.ToString()).ToHashSet(StringComparer.Ordinal);
    var statements = defaults.Where(d => !later.Contains(target + "." + d.Source)).Select(d => $"{target}.{d.Target};")
      .Concat(BorderWidths(type, settings, target + ".").Select(w => $"{target}.{w} = 1;"))
      .Concat(this.TypeDefaults(statement, type, settings, target + ".").Select(d => $"{target}.Options.{d};")).ToArray();
    if (statements.Length == 0)
      return [];

    this.Record(statement, type, "Keep the DataVisualization look: " + string.Join(" ", statements));
    var indent = statement.GetLeadingTrivia().LastOrDefault(t => t.IsKind(SyntaxKind.WhitespaceTrivia));
    return statements.Select(d => ParseStatement(d + "\n").WithLeadingTrivia(indent));
  }

  /// <summary>The object initializer members that restore the DataVisualization defaults for a chart element created in code.</summary>
  private ObjectCreationExpressionSyntax ChartingDefaults(ObjectCreationExpressionSyntax original, ObjectCreationExpressionSyntax result) {
    if (!this.Charting || _initializing || this.ChartingName(original.Type) is not { } type || ChartingDefaults(type) is not { } defaults)
      return result;

    var init = result.Initializer;
    var set = init?.Expressions.OfType<AssignmentExpressionSyntax>().Select(a => a.Left.ToString()).ToHashSet(StringComparer.Ordinal) ?? [];
    var members = defaults.Where(d => !set.Contains(d.Source) && !set.Contains(d.Target[..d.Target.IndexOf(' ')]))
      .Select(d => d.Target.Replace(".MajorGrid.Enabled = true", " = { MajorGrid = { Enabled = true } }", StringComparison.Ordinal))
      .Concat(BorderWidths(type, original.Initializer?.Expressions.OfType<AssignmentExpressionSyntax>() ?? [], "").Where(static w => !w.Contains('.')).Select(static w => w + " = 1"))
      .Concat(this.TypeDefaults(original, type, original.Initializer?.Expressions.OfType<AssignmentExpressionSyntax>() ?? [], "") is { Length: > 0 } own ? ["Options = { " + string.Join(", ", own) + " }"] : []).ToArray();
    if (members.Length == 0)
      return result;

    this.Record(original, type, "Keep the DataVisualization look: " + string.Join(", ", members) + ".");
    return (ObjectCreationExpressionSyntax)WithMembers(result, members);
  }

  /// <summary>A creation whose object initializer starts with these member assignments.</summary>
  private static BaseObjectCreationExpressionSyntax WithMembers(BaseObjectCreationExpressionSyntax result, params string[] members) {
    var init = result.Initializer;
    var comma = Token(SyntaxKind.CommaToken).WithTrailingTrivia(Space);
    var expressions = members.Select(m => ParseExpression(m));
    if (init is null || init.Expressions.Count == 0) {
      var created = InitializerExpression(SyntaxKind.ObjectInitializerExpression,
          SeparatedList(expressions, Enumerable.Repeat(comma, members.Length - 1)))
        .WithOpenBraceToken(Token(SyntaxKind.OpenBraceToken).WithLeadingTrivia(Space).WithTrailingTrivia(Space))
        .WithCloseBraceToken(Token(SyntaxKind.CloseBraceToken).WithLeadingTrivia(Space));
      var call = result.ArgumentList ?? ArgumentList();
      var bare = result is ObjectCreationExpressionSyntax named ? named.WithType(named.Type.WithoutTrailingTrivia()) : result;
      return bare.WithArgumentList(call.WithoutTrailingTrivia()).WithInitializer(created).WithTrailingTrivia(result.GetTrailingTrivia());
    }
    var all = SeparatedList(expressions.Concat(init.Expressions), Enumerable.Repeat(comma, members.Length).Concat(init.Expressions.GetSeparators()));
    return result.WithInitializer(init.WithExpressions(all));
  }
}
