using System.Collections.Frozen;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Hawkynt.NativeForms.Design;

/// <summary>Where a member of a FrameworkExtensions chart or diagram goes when it does not keep its name on the type its owner becomes.</summary>
/// <param name="Path">The members to write instead, one after the other (<c>Series.Clear</c>).</param>
internal sealed record FrameworkMember(string? Path = null) {
  /// <summary>What a read becomes, <c>{0}</c> standing for the object; <see langword="null"/> reads the member as it is written.</summary>
  public string? Read { get; init; }

  /// <summary>The member an assignment sets where that is another one than a read gets.</summary>
  public string? Write { get; init; }

  /// <summary>For a member whose value may be <see langword="null"/>: the one that takes a plain value, for an assignment of one.</summary>
  public string? Plain { get; init; }

  /// <summary>For a list the toolkit owns and only fills: the extension member that takes and returns a <c>List&lt;T&gt;</c>.</summary>
  public string? List { get; init; }

  /// <summary>For a setting that changes nothing in the original either: what it is. An assignment goes, a read becomes <see cref="Read"/>.</summary>
  public string? Dropped { get; init; }
}

/// <summary>
/// Which toolkit type and member each public name of the FrameworkExtensions charts and diagrams becomes (#557). Only the
/// names that change are listed; one that is not keeps its name, on the type or as an extension member of the packages.
/// </summary>
internal static class FrameworkControlsTable {
  private const string Forms = "System.Windows.Forms.";
  private const string Charts = Forms + "Charting.";
  private const string Diagrams = Charts + "Diagrams.";
  private const string Chart = FrameworkControls.Charting + ".";
  private const string ChartCompat = FrameworkControls.ChartingCompat + ".";
  private const string Diagram = FrameworkControls.Diagrams + ".";
  private const string DiagramCompat = FrameworkControls.DiagramsCompat + ".";

  /// <summary>The types that get another simple name, or a home of their own.</summary>
  private static readonly FrozenDictionary<string, string> Types = new Dictionary<string, string>(StringComparer.Ordinal) {
    [Forms + "SimpleChart"] = Chart + "Chart",
    [Forms + "ChartDataPoint"] = Chart + "ChartPoint",
    [Forms + "ChartDataPointCollection"] = Chart + "ChartPointCollection",
    [Forms + "ChartDataPointEventArgs"] = Chart + "ChartPointEventArgs",
    [Forms + "LegendPosition"] = Chart + "ChartDocking",
    [Charts + "AdvancedChart"] = Chart + "Chart",
    [Charts + "ChartClickEventArgs"] = Chart + "ChartPointEventArgs",
    [Charts + "ChartHoverEventArgs"] = Chart + "ChartPointEventArgs",
    [Charts + "ChartDataSeries"] = Chart + "ChartSeries",
    [Charts + "AdvancedChartType"] = Chart + "ChartType",
    [Charts + "ChartLegendPosition"] = Chart + "ChartDocking",
    [Charts + "AdvancedMarkerStyle"] = Chart + "ChartMarkerStyle",
    [Charts + "HierarchicalLayout"] = Chart + "TreemapLayout",
    [Charts + "FlowDirection"] = ChartCompat + "ChartFlowDirection",
    [Charts + "GanttTask"] = ChartCompat + "GanttTaskData",
    [Charts + "TimelineEvent"] = ChartCompat + "TimelineEventData",
    [Charts + "MapRegion"] = ChartCompat + "MapRegionData",
    [Charts + "ChartRenderer"] = ChartCompat + "GraphicsChartRenderer",
    [Charts + "ChartRenderContext"] = ChartCompat + "GraphicsChartRenderContext",
    [Charts + "Renderers.SeasonalPeriod"] = Chart + "SeasonalPeriod",
    [Diagrams + "DiagramRenderer"] = DiagramCompat + "GraphicsDiagramRenderer",
    [Diagrams + "DiagramRenderContext"] = DiagramCompat + "GraphicsDiagramRenderContext",
    [Diagrams + "DiagramHitTestResult"] = DiagramCompat + "GraphicsDiagramHitTestResult",
    [Diagrams + "DiagramLegendItem"] = DiagramCompat + "GraphicsDiagramLegendItem",
    [Diagrams + "DiagramFlowDirection"] = DiagramCompat + "DiagramFlowDirection",
    // Its two collections are the control's own.
    [Diagrams + "DiagramNetworkData"] = Diagram + "DiagramControl",
  }.ToFrozenDictionary(StringComparer.Ordinal);

  /// <summary>Enum members with another name.</summary>
  private static readonly FrozenDictionary<string, string> Values = new Dictionary<string, string>(StringComparer.Ordinal) {
    [Charts + "AdvancedChartType.GroupedBar"] = "Bar",
    [Charts + "AdvancedChartType.GroupedColumn"] = "Column",
    [Charts + "AdvancedChartType.MultiLine"] = "Line",
    [Charts + "ChartColorPalette.Default"] = "Theme",
    [Charts + "ChartColorPalette.Gradient"] = "Theme",
    [Charts + "ChartColorPalette.Category20"] = "Theme",
    [Charts + "ChartColorPalette.Pastel"] = "Soft",
    [Charts + "ChartColorPalette.Bright"] = "Vivid",
    [Charts + "ChartDataLabelPosition.Inside"] = "Center",
    [Charts + "ChartDataLabelPosition.Outside"] = "Top",
    [Charts + "ChartDataLabelPosition.Auto"] = "Top",
    [Charts + "LegendSymbolType.Gradient"] = "Rectangle",
    [Charts + "LegendSymbolType.Dashed"] = "Line",
    [Charts + "LegendSymbolType.Dotted"] = "Line",
    [Charts + "ChartHitTestElement.Series"] = "DataPoint",
    [Charts + "ChartHitTestElement.GridLine"] = "PlotArea",
    [Diagrams + "DiagramNodeShape.Custom"] = "Actor",
  }.ToFrozenDictionary(StringComparer.Ordinal);

  private static readonly FrozenDictionary<string, FrameworkMember> Members = new Dictionary<string, FrameworkMember>(StringComparer.Ordinal) {
    [Forms + "SimpleChart.AddSeries"] = new("AddTypedSeries"),
    [Forms + "SimpleChart.Clear"] = new("Series.Clear"),
    [Forms + "ChartSeries.ChartType"] = new("OwnChartType") { Write = "ChartType" },
    [Forms + "ChartSeries.DataPoints"] = new("Points"),
    [Forms + "ChartSeries.AddPoint"] = new("AddNamedPoint"),
    [Forms + "ChartDataPoint.Label"] = new("AxisLabel"),
    [Forms + "ChartDataPoint.Color"] = new("OptionalColor") { Plain = "Color" },

    [Charts + "AdvancedChart.AddSeries"] = new("AddTypedSeries"),
    [Charts + "AdvancedChart.Clear"] = new("Series.Clear"),
    [Charts + "AdvancedChart.Refresh"] = new("Redraw"),
    [Charts + "AdvancedChart.TriggerAnimation"] = new("Animate"),
    [Charts + "AdvancedChart.Legend"] = new("DefaultLegend"),
    [Charts + "AdvancedChart.SelectionChanged"] = new("FrameworkEvents.SelectionChanged"),
    [Charts + "AdvancedChart.ZoomChanged"] = new("FrameworkEvents.ZoomChanged"),
    [Charts + "AdvancedChart.CustomRenderer"] = new() { Read = "({0}.CustomRenderer as global::" + ChartCompat + "GraphicsChartRenderer)" },
    [Charts + "AdvancedChart.TooltipTrigger"] = new() { Dropped = "The tip shows while the pointer rests on a point, as in the original whatever this says.", Read = "global::" + ChartCompat + "ChartTooltipTrigger.Hover" },
    [Charts + "ChartDataSeries.ChartTypeOverride"] = new("ChartType"),
    [Charts + "ChartDataSeries.AddPoint"] = new("AddNamedPoint"),
    [Charts + "ChartPoint.Label"] = new("AxisLabel"),
    [Charts + "ChartPoint.Color"] = new("OptionalColor") { Plain = "Color" },
    [Charts + "ChartAxis.Interval"] = new("OptionalInterval") { Plain = "Interval" },
    [Charts + "ChartAxis.LabelPosition"] = Unread("global::" + ChartCompat + "ChartAxisLabelPosition.Outside"),
    [Charts + "ChartAxis.LabelAngle"] = Unread("0"),
    [Charts + "ChartAxis.CrossingValue"] = Unread("0d"),
    [Charts + "ChartAxis.ShowMinorTicks"] = Unread("false"),
    [Charts + "ChartAxis.MinorTickCount"] = Unread("4"),
    [Charts + "ChartAxis.MinorTickLength"] = Unread("3"),
    [Charts + "ChartAxis.LogarithmicBase10"] = Unread("true"),
    [Charts + "ChartLegend.MaxColumns"] = Unread("1"),
    [Charts + "AdvancedChart.TitleFont"] = OrFont("TitleFont", "{0}.Font"),
    [Charts + "AdvancedChart.SubtitleFont"] = OrFont("SubtitleFont", "{0}.Font"),
    [Charts + "ChartAxis.TitleFont"] = OrFont("TitleFont"),
    [Charts + "ChartAxis.LabelFont"] = OrFont("LabelFont"),
    [Charts + "ChartLegend.Font"] = OrFont("Font"),
    [Diagrams + "DiagramControl.TitleFont"] = OrFont("TitleFont", "{0}.Font"),
    [Diagrams + "DiagramControl.SubtitleFont"] = OrFont("SubtitleFont", "{0}.Font"),
    [Charts + "ChartLegend.Orientation"] = new() { Read = "{0}.Orientation.GetValueOrDefault(global::" + Chart + "ChartOrientation.Vertical)" },
    [Charts + "ChartHitTestResult.AdditionalInfo"] = new("Object"),

    [Diagrams + "DiagramControl.TriggerAnimation"] = new("Animate"),
    [Diagrams + "DiagramControl.NetworkData"] = new() { Read = "{0}" },
    [Diagrams + "DiagramControl.CustomRenderer"] = new() { Read = "({0}.CustomRenderer as global::" + DiagramCompat + "GraphicsDiagramRenderer)" },
    [Diagrams + "Renderers.NetworkTopologyDiagramRenderer.Layout"] = new("Arrangement"),
    [Diagrams + "DiagramElementEventArgs.ElementTypeName"] = new() { Read = "{0}.Element.GetType().Name" },
    [Diagrams + "DiagramHierarchyNode.Children"] = new() { List = "ChildList" },
    [Diagrams + "DiagramClassNode.Fields"] = new() { List = "FieldList" },
    [Diagrams + "DiagramClassNode.Methods"] = new() { List = "MethodList" },
    [Diagrams + "DiagramUseCase.ExtensionPoints"] = new() { List = "ExtensionPointList" },
    [Diagrams + "DiagramComponent.ProvidedInterfaces"] = new() { List = "ProvidedInterfaceList" },
    [Diagrams + "DiagramComponent.RequiredInterfaces"] = new() { List = "RequiredInterfaceList" },
    [Diagrams + "DiagramDeploymentNode.ArtifactIds"] = new() { List = "ArtifactIdList" },
    [Diagrams + "DiagramPackage.ContainedElements"] = new() { List = "ContainedElementList" },
    [Diagrams + "DiagramEntity.Attributes"] = new() { List = "AttributeList" },
    [Diagrams + "DiagramSetIntersection.SetIds"] = new() { List = "SetIdList" },
    [Diagrams + "DiagramJourneyStage.Actions"] = new() { List = "ActionList" },
    [Diagrams + "DiagramGitCommit.ParentIds"] = new() { List = "ParentIdList" },
    [Diagrams + "DiagramSignal.Transitions"] = new() { List = "TransitionList" },
  }.ToFrozenDictionary(StringComparer.Ordinal);

  /// <summary>Static members, by the full member to write.</summary>
  private static readonly FrozenDictionary<string, string> Statics = new Dictionary<string, string>(StringComparer.Ordinal) {
    [Charts + "AdvancedChart.RegisterRenderer"] = Chart + "ChartRenderers.Register",
    [Charts + "AdvancedChart.GetRenderer"] = ChartCompat + "GraphicsChartRenderer.Registered",
    [Diagrams + "DiagramControl.RegisterRenderer"] = Diagram + "DiagramRenderers.Register",
    [Diagrams + "DiagramControl.GetRenderer"] = DiagramCompat + "GraphicsDiagramRenderer.Registered",
  }.ToFrozenDictionary(StringComparer.Ordinal);

  /// <summary>
  /// The settings of the original's renderers the toolkit's have no equivalent for, each with the value the original starts
  /// with: an assignment goes, a read gets that value.
  /// </summary>
  private static readonly FrozenDictionary<string, string> Looks = new Dictionary<string, string>(StringComparer.Ordinal) {
    [Charts + "Diagrams.Renderers.ActivityDiagramRenderer.ActivityHeight"] = "40f",
    [Charts + "Diagrams.Renderers.ActivityDiagramRenderer.ActivityWidth"] = "100f",
    [Charts + "Diagrams.Renderers.ChordDiagramRenderer.GroupGap"] = "3f",
    [Charts + "Diagrams.Renderers.ClassDiagramRenderer.ClassWidth"] = "150f",
    [Charts + "Diagrams.Renderers.ClassDiagramRenderer.HeaderHeight"] = "25f",
    [Charts + "Diagrams.Renderers.ClassDiagramRenderer.MemberLineHeight"] = "18f",
    [Charts + "Diagrams.Renderers.ComponentDiagramRenderer.ComponentHeight"] = "60f",
    [Charts + "Diagrams.Renderers.ComponentDiagramRenderer.ComponentWidth"] = "120f",
    [Charts + "Diagrams.Renderers.DecisionTreeDiagramRenderer.DecisionSize"] = "40f",
    [Charts + "Diagrams.Renderers.DecisionTreeDiagramRenderer.OutcomeHeight"] = "30f",
    [Charts + "Diagrams.Renderers.DecisionTreeDiagramRenderer.OutcomeWidth"] = "80f",
    [Charts + "Diagrams.Renderers.DecisionTreeDiagramRenderer.VerticalSpacing"] = "50f",
    [Charts + "Diagrams.Renderers.DeploymentDiagramRenderer.NodeHeight"] = "100f",
    [Charts + "Diagrams.Renderers.DeploymentDiagramRenderer.NodeWidth"] = "150f",
    [Charts + "Diagrams.Renderers.FishboneDiagramRenderer.BoneAngle"] = "60f",
    [Charts + "Diagrams.Renderers.MindMapDiagramRenderer.MinRadius"] = "80f",
    [Charts + "Diagrams.Renderers.MindMapDiagramRenderer.RadiusIncrement"] = "100f",
    [Charts + "Diagrams.Renderers.NetworkDiagramRenderer.MaxNodeSize"] = "30f",
    [Charts + "Diagrams.Renderers.NetworkDiagramRenderer.MinNodeSize"] = "10f",
    [Charts + "Diagrams.Renderers.OrgChartDiagramRenderer.LevelSpacing"] = "40f",
    [Charts + "Diagrams.Renderers.OrgChartDiagramRenderer.NodeHeight"] = "60f",
    [Charts + "Diagrams.Renderers.OrgChartDiagramRenderer.NodeWidth"] = "120f",
    [Charts + "Diagrams.Renderers.OrgChartDiagramRenderer.SiblingSpacing"] = "20f",
    [Charts + "Diagrams.Renderers.PackageDiagramRenderer.PackageHeight"] = "80f",
    [Charts + "Diagrams.Renderers.PackageDiagramRenderer.PackageWidth"] = "120f",
    [Charts + "Diagrams.Renderers.SankeyDiagramRenderer.NodePadding"] = "10f",
    [Charts + "Diagrams.Renderers.SankeyDiagramRenderer.NodeWidth"] = "20f",
    [Charts + "Diagrams.Renderers.SequenceDiagramRenderer.ActivationWidth"] = "12f",
    [Charts + "Diagrams.Renderers.SequenceDiagramRenderer.HeaderHeight"] = "40f",
    [Charts + "Diagrams.Renderers.SequenceDiagramRenderer.LifelineSpacing"] = "120f",
    [Charts + "Diagrams.Renderers.SequenceDiagramRenderer.MessageSpacing"] = "40f",
    [Charts + "Diagrams.Renderers.StateDiagramRenderer.StateHeight"] = "50f",
    [Charts + "Diagrams.Renderers.StateDiagramRenderer.StateWidth"] = "100f",
    [Charts + "Diagrams.Renderers.TimingDiagramRenderer.RowHeight"] = "60f",
    [Charts + "Diagrams.Renderers.UseCaseDiagramRenderer.ActorSize"] = "40f",
    [Charts + "Diagrams.Renderers.UseCaseDiagramRenderer.UseCaseHeight"] = "50f",
    [Charts + "Diagrams.Renderers.UseCaseDiagramRenderer.UseCaseWidth"] = "120f",
    [Charts + "Diagrams.Renderers.WBSDiagramRenderer.HorizontalSpacing"] = "15f",
    [Charts + "Diagrams.Renderers.WBSDiagramRenderer.NodeHeight"] = "50f",
    [Charts + "Diagrams.Renderers.WBSDiagramRenderer.NodeWidth"] = "100f",
    [Charts + "Diagrams.Renderers.WBSDiagramRenderer.VerticalSpacing"] = "30f",
    [Charts + "Renderers.CalendarHeatmapRenderer.ColorSteps"] = "5",
    [Charts + "Renderers.CandlestickRenderer.BearishColor"] = "global::System.Drawing.Color.FromArgb(231, 76, 60)",
    [Charts + "Renderers.CandlestickRenderer.BullishColor"] = "global::System.Drawing.Color.FromArgb(38, 166, 91)",
    [Charts + "Renderers.FunnelChartRenderer.NeckHeight"] = "0.4f",
    [Charts + "Renderers.FunnelChartRenderer.NeckWidth"] = "0.3f",
    [Charts + "Renderers.GanttChartRenderer.CompletedColor"] = "global::System.Drawing.Color.FromArgb(38, 166, 91)",
    [Charts + "Renderers.GanttChartRenderer.RemainingColor"] = "global::System.Drawing.Color.FromArgb(189, 195, 199)",
    [Charts + "Renderers.GanttChartRenderer.ShowDependencies"] = "true",
    [Charts + "Renderers.GaugeChartRenderer.ArcThickness"] = "0.15f",
    [Charts + "Renderers.GaugeChartRenderer.StartAngle"] = "135f",
    [Charts + "Renderers.GaugeChartRenderer.SweepAngle"] = "270f",
    [Charts + "Renderers.HeatmapRenderer.CellPadding"] = "1",
    [Charts + "Renderers.IconArrayRenderer.TotalIcons"] = "100",
    [Charts + "Renderers.KagiChartRenderer.YangColor"] = "global::System.Drawing.Color.FromArgb(38, 166, 91)",
    [Charts + "Renderers.KagiChartRenderer.YinColor"] = "global::System.Drawing.Color.FromArgb(231, 76, 60)",
    [Charts + "Renderers.OHLCRenderer.BearishColor"] = "global::System.Drawing.Color.FromArgb(231, 76, 60)",
    [Charts + "Renderers.OHLCRenderer.BullishColor"] = "global::System.Drawing.Color.FromArgb(38, 166, 91)",
    [Charts + "Renderers.PointFigureRenderer.OColor"] = "global::System.Drawing.Color.FromArgb(231, 76, 60)",
    [Charts + "Renderers.PointFigureRenderer.XColor"] = "global::System.Drawing.Color.FromArgb(38, 166, 91)",
    [Charts + "Renderers.RenkoChartRenderer.BearishColor"] = "global::System.Drawing.Color.FromArgb(231, 76, 60)",
    [Charts + "Renderers.RenkoChartRenderer.BullishColor"] = "global::System.Drawing.Color.FromArgb(38, 166, 91)",
    [Charts + "Renderers.TimelineChartRenderer.AlternatePosition"] = "true",
    [Charts + "Renderers.TimelineChartRenderer.AxisColor"] = "global::System.Drawing.Color.Gray",
    [Charts + "Renderers.TreemapRenderer.Padding"] = "2",
    [Charts + "Renderers.WaterfallChartRenderer.NegativeColor"] = "global::System.Drawing.Color.FromArgb(231, 76, 60)",
    [Charts + "Renderers.WaterfallChartRenderer.PositiveColor"] = "global::System.Drawing.Color.FromArgb(38, 166, 91)",
    [Charts + "Renderers.WaterfallChartRenderer.TotalColor"] = "global::System.Drawing.Color.FromArgb(52, 73, 94)",
  }.ToFrozenDictionary(StringComparer.Ordinal);

  /// <summary>A font the toolkit has as <c>Font?</c>, where the original has a reference that may be <see langword="null"/>: read as the font drawn with.</summary>
  private static FrameworkMember OrFont(string name, string font = "global::System.Drawing.SystemFonts.DefaultFont") => new() { Read = "({0}." + name + " ?? " + font + ")" };

  private static FrameworkMember Unread(string value) => new() { Dropped = "It changes nothing in the original either.", Read = value };

  private static readonly Lazy<CSharpCompilation> Toolkit = new(() => CSharpCompilation.Create("FrameworkControlsTarget",
    references: [.. WinFormsConverter.Platform.Value, ImportDiagnostics.Toolkit, ImportDiagnostics.Compat, .. FrameworkControls.References]));

  /// <summary>The extension members of the packages: receiver type and member, and the namespace to import.</summary>
  private static readonly Lazy<FrozenDictionary<(string Receiver, string Member), string>> Extensions = new(() => {
    var found = new Dictionary<(string, string), string>();
    foreach (var name in (string[])[ChartCompat + "ChartExtensions", DiagramCompat + "DiagramExtensions", WinFormsMapping.CompatNamespace + ".ImageExportCompat"]) {
      var type = Toolkit.Value.GetTypeByMetadataName(name) ?? throw new InvalidOperationException($"{name} is missing.");
      foreach (var block in type.GetTypeMembers().Where(static t => t.IsExtension))
        foreach (var member in block.GetMembers().Where(static m => m is IPropertySymbol or IMethodSymbol { MethodKind: MethodKind.Ordinary }))
          found.TryAdd((block.ExtensionParameter!.Type.ToDisplayString(NullableFlowState.None, SymbolDisplayFormat.CSharpErrorMessageFormat), member.Name), type.ContainingNamespace.ToDisplayString());
    }

    return found.ToFrozenDictionary();
  });

  /// <summary>The full name of the toolkit type an original one becomes.</summary>
  internal static string TypeName(INamedTypeSymbol type) {
    var name = type.OriginalDefinition.ToDisplayString(NullableFlowState.None, SymbolDisplayFormat.CSharpErrorMessageFormat);
    if (Types.TryGetValue(name, out var target))
      return target;
    if (name.StartsWith(Diagrams + "Renderers.", StringComparison.Ordinal))
      return DiagramCompat + name[Diagrams.Length..];
    if (name.StartsWith(Diagrams, StringComparison.Ordinal))
      return Element(type) is { } element ? $"{Diagram}DiagramCollection<global::{TypeName(element)}>" : Diagram + name[Diagrams.Length..];
    if (name.StartsWith(Charts + "Renderers.", StringComparison.Ordinal))
      return ChartCompat + name[Charts.Length..];

    var simple = type.Name;
    return (Toolkit.Value.GetTypeByMetadataName(ChartCompat + simple) is not null ? ChartCompat : Chart) + simple;
  }

  /// <summary>What a list of the original holds, or <see langword="null"/> for a type that is none.</summary>
  internal static INamedTypeSymbol? Element(INamedTypeSymbol type)
    => type.BaseType is { Name: "List", TypeArguments: [INamedTypeSymbol element] } ? element : null;

  /// <summary>The name of an enum member's counterpart.</summary>
  internal static string Value(IFieldSymbol member)
    => Values.GetValueOrDefault($"{member.ContainingType.ToDisplayString()}.{member.Name}", member.Name);

  /// <summary>The static member another one becomes, in full, or <see langword="null"/>.</summary>
  internal static string? Static(ISymbol member) => Statics.GetValueOrDefault(Key(member));

  /// <summary>
  /// What becomes of a member, and the namespace its extension member needs; <see langword="null"/> for one the toolkit
  /// has nothing for.
  /// </summary>
  internal static (FrameworkMember Member, string? Import)? Find(ISymbol member) {
    var listed = Members.GetValueOrDefault(Key(member));
    if (listed?.Dropped is not null)
      return (listed, null);

    var owner = TypeName(member.ContainingType);
    var first = (listed?.Path ?? member.Name) is var path && path.IndexOf('.') is var dot and > 0 ? path[..dot] : path;
    if (Has(owner, first))
      return (listed ?? new(), null);
    if (Import(owner, first) is { } import)
      return (listed ?? new(), import);
    if (listed?.Read is not null)
      return (listed, null);
    if (Looks.GetValueOrDefault(Key(member)) is { } value)
      return (new() { Dropped = "A detail of the original's drawing; the toolkit's renderer of this type has its own look.", Read = value }, null);
    return null;
  }

  /// <summary>Whether a list of the original becomes one with <c>List&lt;T&gt;</c>'s own methods.</summary>
  internal static bool IsList(INamedTypeSymbol collection) {
    for (INamedTypeSymbol? t = Find(TypeName(collection)); t is not null; t = t.BaseType)
      if (t.Name == "List")
        return true;
    return false;
  }

  /// <summary>Whether application code can create a type as it did the original.</summary>
  internal static bool CanCreate(INamedTypeSymbol type)
    => type.Name != "DiagramElementEventArgs" && Find(TypeName(type)) is { } target
      && (target.IsAbstract || target.InstanceConstructors.Any(static c => c.DeclaredAccessibility == Accessibility.Public));

  private static string Key(ISymbol member) => $"{member.ContainingType.OriginalDefinition.ToDisplayString()}.{member.Name}";

  private static INamedTypeSymbol? Find(string type) => Toolkit.Value.GetTypeByMetadataName(type.IndexOf('<') is var i and > 0 ? type[..i] + "`1" : type);

  private static bool Has(string type, string member) {
    for (var t = Find(type); t is not null; t = t.BaseType)
      if (t.GetMembers(member).Any(static m => m.DeclaredAccessibility is Accessibility.Public or Accessibility.Protected or Accessibility.ProtectedOrInternal))
        return true;
    return false;
  }

  /// <summary>The namespace of an extension member of a type, or <see langword="null"/>.</summary>
  internal static string? Import(string type, string member) {
    if (Extensions.Value.TryGetValue((type.Replace("global::", "", StringComparison.Ordinal), member), out var exact))
      return exact;
    for (var t = Find(type); t is not null; t = t.BaseType)
      if (Extensions.Value.TryGetValue((t.ToDisplayString(NullableFlowState.None, SymbolDisplayFormat.CSharpErrorMessageFormat), member), out var import))
        return import;
    return null;
  }
}
