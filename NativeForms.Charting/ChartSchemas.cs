using System.Drawing;
using System.Globalization;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Charting;

/// <summary>
/// What a chart and its parts consist of in a file, under the names DataVisualization writes, so that its files and
/// templates can be read. What only NativeForms has keeps its own name. The defaults are those of DataVisualization
/// where they differ, so a file says what a chart has beyond them.
/// </summary>
internal static class ChartSchemas {
  private static readonly ChartKind<double> Number = ChartKinds.Number;
  private static readonly ChartKind<int> Whole = ChartKinds.Whole;
  private static readonly ChartKind<bool> Flag = ChartKinds.Flag;
  private static readonly ChartKind<Color> Paint = ChartKinds.Paint;
  private static readonly ChartKind<Font> Letters = ChartKinds.Letters;

  public static readonly ChartKind<ChartLineStyle> Dash = ChartKinds.Choice(also: [("NotSet", ChartLineStyle.Solid)]);
  private static readonly ChartKind<ChartGradientStyle> Gradient = ChartKinds.Choice<ChartGradientStyle>();
  private static readonly ChartKind<ChartHatchStyle> Hatch = ChartKinds.Choice<ChartHatchStyle>();
  private static readonly ChartKind<ChartImageWrapMode> Wrap = ChartKinds.Choice<ChartImageWrapMode>();
  private static readonly ChartKind<ChartImageAlignmentStyle> ImageAlignment = ChartKinds.Choice<ChartImageAlignmentStyle>();
  private static readonly ChartKind<ChartMarkerStyle> Marker = ChartKinds.Choice([("Star5", ChartMarkerStyle.Star)], [("Star4", ChartMarkerStyle.Star), ("Star6", ChartMarkerStyle.Star), ("Star10", ChartMarkerStyle.Star)]);
  private static readonly ChartKind<ChartIntervalType> Unit = ChartKinds.Choice<ChartIntervalType>();
  private static readonly ChartKind<ChartAlignment> Side = ChartKinds.Choice<ChartAlignment>();
  private static readonly ChartKind<ContentAlignment> Corner = ChartKinds.Choice<ContentAlignment>();
  private static readonly ChartKind<ChartDocking> Dock = ChartKinds.Choice<ChartDocking>();
  private static readonly ChartKind<ChartTextOrientation> Turn = ChartKinds.Choice<ChartTextOrientation>();
  private static readonly ChartKind<ChartLineCapStyle> Cap = ChartKinds.Choice<ChartLineCapStyle>();
  private static readonly ChartKind<LegendSeparatorStyle> Separator = ChartKinds.Choice<LegendSeparatorStyle>();
  private static readonly ChartKind<ChartValueType> Values = ChartKinds.Choice<ChartValueType>();

  private static readonly ChartKind<ChartType> Types = ChartKinds.Choice(
    [("Point", ChartType.Scatter), ("StepLine", ChartType.Step), ("Doughnut", ChartType.Donut), ("Stock", ChartType.OHLC), ("Range", ChartType.RangeArea), ("PointAndFigure", ChartType.PointFigure)],
    [("FastPoint", ChartType.Scatter), ("FastLine", ChartType.Line)]);

  #region Shared

  /// <summary>Gradient, pattern and image of a surface.</summary>
  private static ChartSchema<T> Surface<T>(this ChartSchema<T> schema, Func<T, ChartSurfaceStyle?> find, Func<T, ChartSurfaceStyle> get) where T : class => schema
    .Value("BackGradientStyle", Gradient, o => find(o)?.Gradient ?? default, (o, v) => get(o).Gradient = v)
    .Value("BackSecondaryColor", Paint, o => find(o)?.Secondary ?? default, (o, v) => get(o).Secondary = v)
    .Value("BackHatchStyle", Hatch, o => find(o)?.Hatch ?? default, (o, v) => get(o).Hatch = v)
    .Text("BackImage", o => find(o)?.Image?.Name ?? string.Empty, (o, v) => get(o).OwnImage.Name = v)
    .Value("BackImageTransparentColor", Paint, o => find(o)?.Image?.Transparent ?? default, (o, v) => get(o).OwnImage.Transparent = v)
    .Value("BackImageWrapMode", Wrap, o => find(o)?.Image?.Wrap ?? default, (o, v) => get(o).OwnImage.Wrap = v)
    .Value("BackImageAlignment", ImageAlignment, o => find(o)?.Image?.Alignment ?? default, (o, v) => get(o).OwnImage.Alignment = v);

  private static ChartSchema<T> SurfaceAndShadow<T>(this ChartSchema<T> schema) where T : ChartSurfaceElement => schema
    .Surface(static o => o.Surface, static o => o.OwnSurface)
    .Value("ShadowColor", Paint, static o => o.ShadowColor, static (o, v) => o.ShadowColor = v)
    .Value("ShadowOffset", Whole, static o => o.ShadowOffset, static (o, v) => o.ShadowOffset = v);

  private static ChartSchema<T> Named<T>(this ChartSchema<T> schema) where T : ChartNamedElement
    => schema.Text("Name", static o => o.Name, static (o, v) => o.Name = v ?? string.Empty);

  private static ChartSchema<T> Intervals<T>(this ChartSchema<T> schema) where T : ChartIntervalElement => schema
    .Value("Interval", Number, static o => o.Interval, static (o, v) => o.Interval = v)
    .Value("IntervalOffset", Number, static o => o.IntervalOffset, static (o, v) => o.IntervalOffset = v)
    .Value("IntervalType", Unit, static o => o.IntervalType, static (o, v) => o.IntervalType = v)
    .Value("IntervalOffsetType", Unit, static o => o.IntervalOffsetType, static (o, v) => o.IntervalOffsetType = v);

  private static ChartSchema<T> Lines<T>(this ChartSchema<T> schema) where T : ChartGrid => schema
    .Value("Enabled", Flag, static o => o.Enabled, static (o, v) => o.Enabled = v)
    .Value("LineColor", Paint, static o => o.LineColor, static (o, v) => o.LineColor = v)
    .Value("LineWidth", Whole, static o => o.LineWidth, static (o, v) => o.LineWidth = v)
    .Value("LineDashStyle", Dash, static o => o.LineDashStyle, static (o, v) => o.LineDashStyle = v)
    .Intervals();

  // An automatic place reads as the one the last layout found; the file must not make it a fixed one.
  private static readonly ChartSchema Place = new ChartSchema<ChartElementPosition>("ElementPosition", static () => new())
    .Value("X", ChartKinds.Single, static o => o.Auto ? 0 : o.X, static (o, v) => o.X = v)
    .Value("Y", ChartKinds.Single, static o => o.Auto ? 0 : o.Y, static (o, v) => o.Y = v)
    .Value("Width", ChartKinds.Single, static o => o.Auto ? 0 : o.Width, static (o, v) => o.Width = v)
    .Value("Height", ChartKinds.Single, static o => o.Auto ? 0 : o.Height, static (o, v) => o.Height = v)
    .Value("Auto", Flag, static o => o.Auto, static (o, v) => o.Auto = v);

  private static readonly ChartSchema SmartLabels = new ChartSchema<ChartSmartLabelStyle>("SmartLabelStyle", static () => new())
    .Value("Enabled", Flag, static o => o.Enabled, static (o, v) => o.Enabled = v)
    .Value("IsMarkerOverlappingAllowed", Flag, static o => o.IsMarkerOverlappingAllowed, static (o, v) => o.IsMarkerOverlappingAllowed = v)
    .Value("IsOverlappedHidden", Flag, static o => o.IsOverlappedHidden, static (o, v) => o.IsOverlappedHidden = v)
    .Value("MovingDirection", ChartKinds.Choice<ChartLabelAlignmentStyles>(), static o => o.MovingDirection, static (o, v) => o.MovingDirection = v)
    .Value("MinMovingDistance", Number, static o => o.MinMovingDistance, static (o, v) => o.MinMovingDistance = v)
    .Value("MaxMovingDistance", Number, static o => o.MaxMovingDistance, static (o, v) => o.MaxMovingDistance = v)
    .Value("AllowOutsidePlotArea", ChartKinds.Choice<ChartLabelOutsidePlotAreaStyle>(), static o => o.AllowOutsidePlotArea, static (o, v) => o.AllowOutsidePlotArea = v)
    .Value("CalloutStyle", ChartKinds.Choice<ChartLabelCalloutStyle>(), static o => o.CalloutStyle, static (o, v) => o.CalloutStyle = v)
    .Value("CalloutLineColor", Paint, static o => o.CalloutLineColor, static (o, v) => o.CalloutLineColor = v)
    .Value("CalloutLineDashStyle", Dash, static o => o.CalloutLineDashStyle, static (o, v) => o.CalloutLineDashStyle = v)
    .Value("CalloutBackColor", Paint, static o => o.CalloutBackColor, static (o, v) => o.CalloutBackColor = v)
    .Value("CalloutLineWidth", Whole, static o => o.CalloutLineWidth, static (o, v) => o.CalloutLineWidth = v)
    .Value("CalloutLineAnchorCapStyle", Cap, static o => o.CalloutLineAnchorCapStyle, static (o, v) => o.CalloutLineAnchorCapStyle = v);

  private static readonly ChartSchema Skin = new ChartSchema<ChartBorderSkin>("BorderSkin", static () => new())
    .Value("SkinStyle", ChartKinds.Choice<ChartBorderSkinStyle>(), static o => o.SkinStyle, static (o, v) => o.SkinStyle = v)
    .Value("PageColor", Paint, static o => o.PageColor, static (o, v) => o.PageColor = v)
    .Value("BackColor", Paint, static o => o.BackColor, static (o, v) => o.BackColor = v)
    .Surface(static o => o.Surface, static o => o.OwnSurface)
    .Value("BorderColor", Paint, static o => o.BorderColor, static (o, v) => o.BorderColor = v)
    .Text("BorderDashStyle", static o => o.BorderWidth > 0 ? "Solid" : null, static (o, v) => o.BorderWidth = v is null or "NotSet" ? 0 : Math.Max(1, o.BorderWidth))
    .Text("BorderWidth", static o => o.BorderWidth > 0 ? Whole.Write(o.BorderWidth) : null, static (o, v) => o.BorderWidth = o.BorderWidth > 0 && v is not null ? Whole.Read(v) : 0);

  #endregion

  #region Points and series

  /// <summary>The look a series and its points share, each value of which can be left unset.</summary>
  private static ChartSchema<T> Look<T>(this ChartSchema<T> schema, Func<T, ChartLook?> find, Func<T, ChartLook> get) where T : class => schema
    .Maybe("BackGradientStyle", Gradient, o => find(o)?.Gradient, (o, v) => get(o).Gradient = v)
    .Maybe("BackSecondaryColor", Paint, o => find(o)?.Secondary, (o, v) => get(o).Secondary = v)
    .Maybe("BackHatchStyle", Hatch, o => find(o)?.Hatch, (o, v) => get(o).Hatch = v)
    .Text("BackImage", o => find(o)?.Image?.Name, (o, v) => get(o).OwnImage.Name = v)
    .Maybe("BackImageTransparentColor", Paint, o => find(o)?.Image?.Transparent, (o, v) => get(o).OwnImage.Transparent = v)
    .Maybe("BackImageWrapMode", Wrap, o => find(o)?.Image?.Wrap, (o, v) => get(o).OwnImage.Wrap = v)
    .Maybe("BackImageAlignment", ImageAlignment, o => find(o)?.Image?.Alignment, (o, v) => get(o).OwnImage.Alignment = v)
    .Text("MarkerImage", o => find(o)?.MarkerImage, (o, v) => get(o).MarkerImage = v)
    .Maybe("MarkerImageTransparentColor", Paint, o => find(o)?.MarkerImageTransparent, (o, v) => get(o).MarkerImageTransparent = v)
    .Text("LegendToolTip", o => find(o)?.LegendToolTip, (o, v) => get(o).LegendToolTip = v)
    .Text("LabelToolTip", o => find(o)?.LabelToolTip, (o, v) => get(o).LabelToolTip = v)
    .Maybe("MarkerBorderColor", Paint, o => find(o)?.MarkerBorderColor, (o, v) => get(o).MarkerBorderColor = v)
    .Maybe("MarkerBorderWidth", Whole, o => find(o)?.MarkerBorderWidth, (o, v) => get(o).MarkerBorderWidth = v)
    .Maybe("LabelAngle", Whole, o => find(o)?.LabelAngle, (o, v) => get(o).LabelAngle = v)
    .Maybe("LabelBackColor", Paint, o => find(o)?.LabelBackColor, (o, v) => get(o).LabelBackColor = v)
    .Maybe("LabelBorderColor", Paint, o => find(o)?.LabelBorderColor, (o, v) => get(o).LabelBorderColor = v)
    .Maybe("LabelBorderWidth", Whole, o => find(o)?.LabelBorderWidth, (o, v) => get(o).LabelBorderWidth = v)
    .Maybe("LabelBorderDashStyle", Dash, o => find(o)?.LabelBorderDash, (o, v) => get(o).LabelBorderDash = v);

  /// <summary>What every point has; its data come before its look, which most points have none of.</summary>
  private static ChartSchema<T> Point<T>(this ChartSchema<T> schema) where T : ChartPoint => schema
    .Value("XValue", Number, static o => o.XValue, static (o, v) => o.XValue = v)
    .Text("YValues", static o => ChartKinds.WriteNumbers(o.YValues), static (o, v) => o.YValues = ChartKinds.ReadNumbers(v))
    .Value("IsEmpty", Flag, static o => o.IsEmpty, static (o, v) => o.IsEmpty = v)
    .Text("Label", static o => o.Label, static (o, v) => o.Label = v)
    .Text("AxisLabel", static o => o.AxisLabel, static (o, v) => o.AxisLabel = v)
    .Text("LegendText", static o => o.LegendText, static (o, v) => o.LegendText = v)
    .Text("ToolTip", static o => o.ToolTip, static (o, v) => o.ToolTip = v)
    .Value("Color", Paint, static o => o.Color, static (o, v) => o.Color = v)
    .Maybe("MarkerStyle", Marker, static o => o.MarkerStyle, static (o, v) => o.MarkerStyle = v)
    .Value("IsValueShownAsLabel", Flag, static o => o.IsValueShownAsLabel, static (o, v) => o.IsValueShownAsLabel = v)
    .Without("Name")
    .Look(static o => o.Look is not null)
    .Maybe("IsVisibleInLegend", Flag, static o => o.Look?.InLegend, static (o, v) => o.OwnLook.InLegend = v)
    .Look(static o => o.Look, static o => o.OwnLook)
    .Maybe("BorderColor", Paint, static o => o.Look?.BorderColor, static (o, v) => o.OwnLook.BorderColor = v)
    .Maybe("BorderWidth", Whole, static o => o.Look?.BorderWidth, static (o, v) => o.OwnLook.BorderWidth = v)
    .Maybe("BorderDashStyle", Dash, static o => o.Look?.BorderDash, static (o, v) => o.OwnLook.BorderDash = v)
    .Maybe("MarkerSize", Whole, static o => o.Look?.MarkerSize, static (o, v) => o.OwnLook.MarkerSize = v)
    .Maybe("MarkerColor", Paint, static o => o.Look?.MarkerColor, static (o, v) => o.OwnLook.MarkerColor = v)
    .Text("LabelFormat", static o => o.Look?.LabelFormat, static (o, v) => o.OwnLook.LabelFormat = v)
    .Maybe("LabelForeColor", Paint, static o => o.Look?.LabelForeColor, static (o, v) => o.OwnLook.LabelForeColor = v)
    .Maybe("Font", Letters, static o => o.Look?.Font, static (o, v) => o.OwnLook.Font = v)
    .Text("CustomProperties", static o => o.CustomProperties, static (o, v) => o.CustomProperties = v ?? string.Empty)
    .Maybe("DrawingStyle", ChartKinds.Choice<ChartBarDrawingStyle>(), static o => o.IsCustomPropertySet("DrawingStyle") ? null : o.Look?.Drawing, static (o, v) => o.OwnLook.Drawing = v)
    .Maybe("LabelPlacement", ChartKinds.Choice<ChartLabelPlacement>(), static o => HasPlacement(o) ? null : o.Look?.LabelPlacement, static (o, v) => o.OwnLook.LabelPlacement = v)
    .Maybe("PieLabelStyle", ChartKinds.Choice<ChartPieLabelStyle>(), static o => o.IsCustomPropertySet("PieLabelStyle") ? null : o.Look?.PieLabels, static (o, v) => o.OwnLook.PieLabels = v)
    .Maybe("Exploded", Flag, static o => o.IsCustomPropertySet("Exploded") ? null : o.Look?.Exploded, static (o, v) => o.OwnLook.Exploded = v);

  private static bool HasPlacement(ChartPoint point) => point.IsCustomPropertySet("LabelStyle") || point.IsCustomPropertySet("BarLabelStyle");

  private static readonly ChartSchema[] Points = [
    new ChartSchema<ChartPoint>("DataPoint", static () => new()).Point(),
    new ChartSchema<ChartNode>("ChartNode", static () => new())
      .Text("Id", static o => o.Id, static (o, v) => o.Id = v ?? string.Empty)
      .Text("ParentId", static o => o.ParentId, static (o, v) => o.ParentId = v).Point(),
    new ChartSchema<ChartCell>("ChartCell", static () => new(0, 0, 0))
      .Value("Row", Whole, static o => o.Row, static (o, v) => o.Row = v)
      .Text("RowLabel", static o => o.RowLabel, static (o, v) => o.RowLabel = v).Point(),
    new ChartSchema<MapRegion>("MapRegion", static () => new(string.Empty, 0))
      .Text("Outline", static o => string.Join(";", o.Outline.Select(static p => Culture.Format(CultureInfo.InvariantCulture, $"{p.X:R},{p.Y:R}"))), static (o, v) => o.Outline = ReadOutline(v)).Point(),
    new ChartSchema<GanttTask>("GanttTask", static () => new(string.Empty, string.Empty, default, default) { IsMilestone = false })
      .Text("Id", static o => o.Id, static (o, v) => o.Id = v ?? string.Empty)
      .Value("Progress", Number, static o => o.Progress, static (o, v) => o.Progress = v)
      .Value("IsMilestone", Flag, static o => o.IsMilestone, static (o, v) => o.IsMilestone = v)
      .Text("Dependencies", static o => ChartKinds.WriteTexts(o.Dependencies), static (o, v) => o.Dependencies = ChartKinds.ReadTexts(v)).Point(),
    new ChartSchema<TimelineEvent>("TimelineEvent", static () => new(default, string.Empty))
      .Text("Description", static o => o.Description, static (o, v) => o.Description = v).Point(),
    new ChartSchema<ChartLink>("ChartLink", static () => new(string.Empty, string.Empty, 0))
      .Text("Source", static o => o.Source, static (o, v) => o.Source = v ?? string.Empty)
      .Text("Target", static o => o.Target, static (o, v) => o.Target = v ?? string.Empty).Point(),
    new ChartSchema<SetOverlap>("SetOverlap", static () => new(0))
      .Text("Sets", static o => ChartKinds.WriteTexts(o.Sets), static (o, v) => o.Sets = ChartKinds.ReadTexts(v)).Point(),
    new ChartSchema<SampledPoint>("SampledPoint", static () => new(0, []))
      .Text("Samples", static o => ChartKinds.WriteNumbers(o.Sorted), static (o, v) => o.Sorted = ChartKinds.ReadNumbers(v)).Point(),
    new ChartSchema<ChartTotal>("ChartTotal", static () => new(string.Empty)).Point(),
  ];

  private static readonly ChartSchema EmptyPoints = new ChartSchema<ChartPoint>("DataPointCustomProperties", static () => new()).Point();

  private static PointF[] ReadOutline(string? text)
    => string.IsNullOrEmpty(text) ? [] : Array.ConvertAll(text.Split(';'), static p => ChartKinds.ReadNumbers(p) is [var x, var y] ? new PointF((float)x, (float)y) : throw new FormatException($"'{p}' is no point."));

  private static readonly ChartSchema Options = new ChartSchema<ChartSeriesOptions>("ChartSeriesOptions", static () => new())
    .Value("HoleRatio", Number, static o => o.HoleRatio, static (o, v) => o.HoleRatio = v)
    .Value("Columns", Whole, static o => o.Columns, static (o, v) => o.Columns = v)
    .Value("UnitValue", Number, static o => o.UnitValue, static (o, v) => o.UnitValue = v)
    .Value("Bands", Whole, static o => o.Bands, static (o, v) => o.Bands = v)
    .Value("LowColor", Paint, static o => o.LowColor, static (o, v) => o.LowColor = v)
    .Value("CenterX", Number, static o => o.CenterX, static (o, v) => o.CenterX = v)
    .Value("CenterY", Number, static o => o.CenterY, static (o, v) => o.CenterY = v)
    .Text("QuadrantNames", static o => ChartKinds.WriteTexts(o.QuadrantNames), static (o, v) => o.QuadrantNames = v is null ? null : ChartKinds.ReadTexts(v))
    .Value("Levels", Whole, static o => o.Levels, static (o, v) => o.Levels = v)
    .Value("Period", ChartKinds.Choice<SeasonalPeriod>(), static o => o.Period, static (o, v) => o.Period = v)
    .Value("Turns", Number, static o => o.Turns, static (o, v) => o.Turns = v)
    .Value("ShowToday", Flag, static o => o.ShowToday, static (o, v) => o.ShowToday = v)
    .Value("BoxSize", Number, static o => o.BoxSize, static (o, v) => o.BoxSize = v)
    .Value("ReversalAmount", Number, static o => o.ReversalAmount, static (o, v) => o.ReversalAmount = v)
    .Value("LinesInBreak", Whole, static o => o.LinesInBreak, static (o, v) => o.LinesInBreak = v)
    .Value("UsedYValue", Whole, static o => o.UsedYValue, static (o, v) => o.UsedYValue = v)
    .Value("MinFontSize", Number, static o => o.MinFontSize, static (o, v) => o.MinFontSize = v)
    .Value("MaxFontSize", Number, static o => o.MaxFontSize, static (o, v) => o.MaxFontSize = v)
    .Value("TreemapLayout", ChartKinds.Choice<TreemapLayout>(), static o => o.TreemapLayout, static (o, v) => o.TreemapLayout = v)
    .Value("RisingColor", Paint, static o => o.RisingColor, static (o, v) => o.RisingColor = v)
    .Value("FallingColor", Paint, static o => o.FallingColor, static (o, v) => o.FallingColor = v)
    .Value("NeckWidth", Number, static o => o.NeckWidth, static (o, v) => o.NeckWidth = v)
    .Value("NeckHeight", Number, static o => o.NeckHeight, static (o, v) => o.NeckHeight = v)
    .Value("StartAngle", Number, static o => o.StartAngle, static (o, v) => o.StartAngle = v)
    .Value("SweepAngle", Number, static o => o.SweepAngle, static (o, v) => o.SweepAngle = v)
    .Value("ArcThickness", Number, static o => o.ArcThickness, static (o, v) => o.ArcThickness = v)
    .Value("CellGap", Whole, static o => o.CellGap, static (o, v) => o.CellGap = v)
    .Value("SymbolCount", Whole, static o => o.SymbolCount, static (o, v) => o.SymbolCount = v)
    .Value("CompletedColor", Paint, static o => o.CompletedColor, static (o, v) => o.CompletedColor = v)
    .Value("RemainingColor", Paint, static o => o.RemainingColor, static (o, v) => o.RemainingColor = v)
    .Value("ShowDependencies", Flag, static o => o.ShowDependencies, static (o, v) => o.ShowDependencies = v)
    .Value("LineColor", Paint, static o => o.LineColor, static (o, v) => o.LineColor = v)
    .Value("AlternateSides", Flag, static o => o.AlternateSides, static (o, v) => o.AlternateSides = v)
    .Value("PointWidth", Number, static o => o.PointWidth, static (o, v) => o.PointWidth = v)
    .Value("PixelPointWidth", Whole, static o => o.PixelPointWidth, static (o, v) => o.PixelPointWidth = v)
    .Value("MinPixelPointWidth", Whole, static o => o.MinPixelPointWidth, static (o, v) => o.MinPixelPointWidth = v)
    .Value("MaxPixelPointWidth", Whole, static o => o.MaxPixelPointWidth, static (o, v) => o.MaxPixelPointWidth = v)
    .Value("PixelPointDepth", Whole, static o => o.PixelPointDepth, static (o, v) => o.PixelPointDepth = v)
    .Value("PixelPointGapDepth", Whole, static o => o.PixelPointGapDepth, static (o, v) => o.PixelPointGapDepth = v)
    .Value("DrawSideBySide", Flag, static o => o.DrawSideBySide, static (o, v) => o.DrawSideBySide = v)
    .Text("StackedGroupName", static o => o.StackedGroupName, static (o, v) => o.StackedGroupName = v ?? string.Empty)
    .Value("DrawingStyle", ChartKinds.Choice<ChartBarDrawingStyle>(), static o => o.DrawingStyle, static (o, v) => o.DrawingStyle = v)
    .Value("LabelPlacement", ChartKinds.Choice<ChartLabelPlacement>(), static o => o.LabelPlacement, static (o, v) => o.LabelPlacement = v)
    .Value("LineTension", Number, static o => o.LineTension, static (o, v) => o.LineTension = v)
    .Value("SolidFill", Flag, static o => o.SolidFill, static (o, v) => o.SolidFill = v)
    .Value("ShowMarkerLines", Flag, static o => o.ShowMarkerLines, static (o, v) => o.ShowMarkerLines = v)
    .Value("PieStartAngle", Number, static o => o.PieStartAngle, static (o, v) => o.PieStartAngle = v)
    .Value("PieDrawingStyle", ChartKinds.Choice<ChartPieDrawingStyle>(), static o => o.PieDrawingStyle, static (o, v) => o.PieDrawingStyle = v)
    .Value("PieLabelStyle", ChartKinds.Choice<ChartPieLabelStyle>(), static o => o.PieLabelStyle, static (o, v) => o.PieLabelStyle = v)
    .Value("PieLineColor", Paint, static o => o.PieLineColor, static (o, v) => o.PieLineColor = v)
    .Value("LabelsRadialLineSize", Number, static o => o.LabelsRadialLineSize, static (o, v) => o.LabelsRadialLineSize = v)
    .Value("LabelsHorizontalLineSize", Number, static o => o.LabelsHorizontalLineSize, static (o, v) => o.LabelsHorizontalLineSize = v)
    .Value("Exploded", Flag, static o => o.Exploded, static (o, v) => o.Exploded = v)
    .Value("CollectedThreshold", Number, static o => o.CollectedThreshold, static (o, v) => o.CollectedThreshold = v)
    .Value("CollectedThresholdUsePercent", Flag, static o => o.CollectedThresholdUsePercent, static (o, v) => o.CollectedThresholdUsePercent = v)
    .Value("CollectedColor", Paint, static o => o.CollectedColor, static (o, v) => o.CollectedColor = v)
    .Text("CollectedLabel", static o => o.CollectedLabel, static (o, v) => o.CollectedLabel = v ?? string.Empty)
    .Text("CollectedLegendText", static o => o.CollectedLegendText, static (o, v) => o.CollectedLegendText = v ?? string.Empty)
    .Text("CollectedToolTip", static o => o.CollectedToolTip, static (o, v) => o.CollectedToolTip = v ?? string.Empty)
    .Value("CollectedSliceExploded", Flag, static o => o.CollectedSliceExploded, static (o, v) => o.CollectedSliceExploded = v)
    .Value("RadarDrawingStyle", ChartKinds.Choice<ChartRadarDrawingStyle>(), static o => o.RadarDrawingStyle, static (o, v) => o.RadarDrawingStyle = v)
    .Text("RoundWeb", static o => o.RoundWeb?.ToString(), static (o, v) => o.RoundWeb = bool.TryParse(v, out var round) ? round : null)
    .Value("CircularLabelsStyle", ChartKinds.Choice<ChartCircularLabelsStyle>(), static o => o.CircularLabelsStyle, static (o, v) => o.CircularLabelsStyle = v)
    .Value("BubbleMaxSize", Number, static o => o.BubbleMaxSize, static (o, v) => o.BubbleMaxSize = v)
    .Value("BubbleMinSize", Number, static o => o.BubbleMinSize, static (o, v) => o.BubbleMinSize = v)
    .Value("BubbleScaleMin", Number, static o => o.BubbleScaleMin, static (o, v) => o.BubbleScaleMin = v)
    .Value("BubbleScaleMax", Number, static o => o.BubbleScaleMax, static (o, v) => o.BubbleScaleMax = v)
    .Value("BubbleUseSizeForLabel", Flag, static o => o.BubbleUseSizeForLabel, static (o, v) => o.BubbleUseSizeForLabel = v)
    .Value("ShowAverage", Flag, static o => o.ShowAverage, static (o, v) => o.ShowAverage = v)
    .Value("ShowMedian", Flag, static o => o.ShowMedian, static (o, v) => o.ShowMedian = v)
    .Value("ShowUnusualValues", Flag, static o => o.ShowUnusualValues, static (o, v) => o.ShowUnusualValues = v)
    .Text("BoxPlotSeries", static o => o.BoxPlotSeries, static (o, v) => o.BoxPlotSeries = v ?? string.Empty)
    .Value("BoxPlotPercentile", Number, static o => o.BoxPlotPercentile, static (o, v) => o.BoxPlotPercentile = v)
    .Value("BoxPlotWhiskerPercentile", Number, static o => o.BoxPlotWhiskerPercentile, static (o, v) => o.BoxPlotWhiskerPercentile = v)
    .Text("ErrorBarSeries", static o => o.ErrorBarSeries, static (o, v) => o.ErrorBarSeries = v ?? string.Empty)
    .Text("ErrorBarType", static o => o.ErrorBarType?.ToString(), static (o, v) => o.ErrorBarType = Enum.TryParse<ChartErrorBarType>(v, true, out var type) && Enum.IsDefined(type) ? type : null)
    .Value("ErrorBarAmount", Number, static o => o.ErrorBarAmount, static (o, v) => o.ErrorBarAmount = v)
    .Value("ErrorBarStyle", ChartKinds.Choice<ChartErrorBarStyle>(), static o => o.ErrorBarStyle, static (o, v) => o.ErrorBarStyle = v)
    .Value("ErrorBarCenterMarkerStyle", ChartKinds.Choice<ChartMarkerStyle>(), static o => o.ErrorBarCenterMarkerStyle, static (o, v) => o.ErrorBarCenterMarkerStyle = v)
    .Value("ErrorBarCenterLine", Flag, static o => o.ErrorBarCenterLine, static (o, v) => o.ErrorBarCenterLine = v)
    .Value("MinPieSize", Number, static o => o.MinPieSize, static (o, v) => o.MinPieSize = v)
    .Value("StageLayout", ChartKinds.Choice<ChartStageLayout>(), static o => o.StageLayout, static (o, v) => o.StageLayout = v)
    .Value("StageBase", ChartKinds.Choice<ChartStageBase>(), static o => o.StageBase, static (o, v) => o.StageBase = v)
    .Value("StageTilt", Whole, static o => o.StageTilt, static (o, v) => o.StageTilt = v)
    .Value("StageGap", Number, static o => o.StageGap, static (o, v) => o.StageGap = v)
    .Value("MinStageHeight", Number, static o => o.MinStageHeight, static (o, v) => o.MinStageHeight = v)
    .Value("WeighsBySurface", Flag, static o => o.WeighsBySurface, static (o, v) => o.WeighsBySurface = v)
    .Value("StageLabelStyle", ChartKinds.Choice<ChartStageLabelStyle>(), static o => o.StageLabelStyle, static (o, v) => o.StageLabelStyle = v)
    .Value("StageLabelsLeft", Flag, static o => o.StageLabelsLeft, static (o, v) => o.StageLabelsLeft = v)
    .Value("StageLabelAlignment", ChartKinds.Choice<ChartLabelPlacement>(), static o => o.StageLabelAlignment, static (o, v) => o.StageLabelAlignment = v)
    .Value("OpenCloseStyle", ChartKinds.Choice<ChartOpenCloseStyle>(), static o => o.OpenCloseStyle, static (o, v) => o.OpenCloseStyle = v)
    .Value("OpenCloseMarks", ChartKinds.Choice<ChartOpenCloseMarks>(), static o => o.OpenCloseMarks, static (o, v) => o.OpenCloseMarks = v)
    .Text("LabelPrice", static o => o.LabelPrice?.ToString(), static (o, v) => o.LabelPrice = Enum.TryParse<ChartPriceValue>(v, true, out var price) && Enum.IsDefined(price) ? price : null)
    .Value("UsedHighValue", Whole, static o => o.UsedHighValue, static (o, v) => o.UsedHighValue = v)
    .Value("UsedLowValue", Whole, static o => o.UsedLowValue, static (o, v) => o.UsedLowValue = v)
    .Value("ProportionalSymbols", Flag, static o => o.ProportionalSymbols, static (o, v) => o.ProportionalSymbols = v);

  private static readonly ChartSchema Series = new ChartSchema<ChartSeries>("Series", static () => new() { ChartType = ChartType.Column, LineWidth = 1, MarkerStyle = ChartMarkerStyle.None, MarkerSize = 5 })
    .Named()
    .Value("ChartType", Types, static o => o.ChartType ?? o.Chart?.ChartType ?? ChartType.Column, static (o, v) => o.ChartType = v)
    .Reference("ChartArea", static o => o.ChartArea, static (o, v) => o.ChartArea = v)
    .Reference("Legend", static o => o.Legend, static (o, v) => o.Legend = v)
    .Text("LegendText", static o => o.LegendText, static (o, v) => o.LegendText = v)
    .Value("IsVisibleInLegend", Flag, static o => o.IsVisibleInLegend, static (o, v) => o.IsVisibleInLegend = v)
    .Value("Enabled", Flag, static o => o.Visible, static (o, v) => o.Visible = v)
    .Value("Color", Paint, static o => o.Color, static (o, v) => o.Color = v)
    .Value("BorderColor", Paint, static o => o.BorderColor, static (o, v) => o.BorderColor = v)
    .Value("BorderWidth", Whole, static o => o.LineWidth, static (o, v) => o.LineWidth = v)
    .Value("BorderDashStyle", Dash, static o => o.LineStyle, static (o, v) => o.LineStyle = v)
    .Value("YValuesPerPoint", Whole, static o => o.YValuesPerPoint, static (o, v) => o.YValuesPerPoint = v)
    .Value("XValueType", Values, static o => o.XValueType, static (o, v) => o.XValueType = v)
    .Value("YValueType", Values, static o => o.YValueType, static (o, v) => o.YValueType = v)
    .Value("IsXValueIndexed", Flag, static o => o.IsXValueIndexed, static (o, v) => o.IsXValueIndexed = v)
    .Value("XAxisType", ChartKinds.Choice<ChartAxisType>(), static o => o.XAxisType, static (o, v) => o.XAxisType = v)
    .Value("YAxisType", ChartKinds.Choice<ChartAxisType>(), static o => o.YAxisType, static (o, v) => o.YAxisType = v)
    .Value("MarkerStyle", Marker, static o => o.MarkerStyle, static (o, v) => o.MarkerStyle = v)
    .Value("ShowMarkers", Flag, static o => o.ShowMarkers, static (o, v) => o.ShowMarkers = v)
    .Value("MarkerSize", Whole, static o => o.MarkerSize, static (o, v) => o.MarkerSize = v)
    .Value("MarkerColor", Paint, static o => o.MarkerColor, static (o, v) => o.MarkerColor = v)
    .Value("IsValueShownAsLabel", Flag, static o => o.IsValueShownAsLabel, static (o, v) => o.IsValueShownAsLabel = v)
    .Text("LabelFormat", static o => o.LabelFormat ?? string.Empty, static (o, v) => o.LabelFormat = v)
    .Value("LabelForeColor", Paint, static o => o.LabelForeColor, static (o, v) => o.LabelForeColor = v)
    .Maybe("Font", Letters, static o => o.Font, static (o, v) => o.Font = v)
    .Text("ToolTip", static o => o.ToolTip, static (o, v) => o.ToolTip = v)
    .Without("XValueMember", "YValueMembers", "XSubAxisName", "YSubAxisName", "GroupID")
    .Look(static o => o.Look is not null)
    .Value("Palette", ChartKinds.Choice([("None", ChartColorPalette.Custom)]), static o => o.Palette, static (o, v) => o.Palette = v)
    .Look(static o => o.Look, static o => o.OwnLook)
    .Text("Label", static o => o.Look?.Label, static (o, v) => o.OwnLook.Label = v)
    .Text("AxisLabel", static o => o.Look?.AxisLabel, static (o, v) => o.OwnLook.AxisLabel = v)
    .Maybe("ShadowColor", Paint, static o => o.Look?.ShadowColor, static (o, v) => o.OwnLook.ShadowColor = v)
    .Maybe("ShadowOffset", Whole, static o => o.Look?.ShadowOffset, static (o, v) => o.OwnLook.ShadowOffset = v)
    .Maybe("MarkerStep", Whole, static o => o.Look?.MarkerStep, static (o, v) => o.OwnLook.MarkerStep = v)
    .Text("CustomProperties", static o => o.CustomProperties, static (o, v) => o.CustomProperties = v ?? string.Empty)
    .Inner("SmartLabelStyle", SmartLabels, static o => o.Look?.SmartLabels, static o => o.SmartLabelStyle)
    .Inner("EmptyPointStyle", EmptyPoints, static o => o.Look?.Empty?.Style, static o => o.EmptyPointStyle)
    // CustomProperties sets options too; only what they do not say needs saying.
    .Inner("Options", Options, static o => ReferenceEquals(o.OptionsOrDefault, ChartSeriesOptions.Default) ? null : o.OptionsOrDefault, static o => o.Options, static (o, _) => new ChartSeries { CustomProperties = o.CustomProperties }.Options)
    .List("Points", static () => Points, static o => o.Points, static o => o.Points);

  #endregion

  #region Areas and axes

  private static readonly ChartSchema Grid = new ChartSchema<ChartGrid>("Grid", static () => new()).Lines();

  private static readonly ChartSchema Marks = new ChartSchema<ChartTickMark>("TickMark", static () => new()).Lines()
    .Value("TickMarkStyle", ChartKinds.Choice<ChartTickMarkStyle>(), static o => o.TickMarkStyle, static (o, v) => o.TickMarkStyle = v)
    .Value("Size", ChartKinds.Single, static o => o.Size, static (o, v) => o.Size = v);

  private static readonly ChartSchema Labels = new ChartSchema<ChartLabelStyle>("LabelStyle", static () => new())
    .Value("Enabled", Flag, static o => o.Enabled, static (o, v) => o.Enabled = v)
    .Text("Format", static o => o.Format ?? string.Empty, static (o, v) => o.Format = v)
    .Value("ForeColor", Paint, static o => o.ForeColor, static (o, v) => o.ForeColor = v)
    .Value("Angle", Whole, static o => o.Angle, static (o, v) => o.Angle = v)
    .Value("IsStaggered", Flag, static o => o.IsStaggered, static (o, v) => o.IsStaggered = v)
    .Value("IsEndLabelVisible", Flag, static o => o.IsEndLabelVisible, static (o, v) => o.IsEndLabelVisible = v)
    .Maybe("Font", Letters, static o => o.Font, static (o, v) => o.Font = v)
    .Intervals()
    .Without("TruncatedLabels");

  private static readonly ChartSchema Strip = new ChartSchema<ChartStripLine>("StripLine", static () => new())
    .Value("Interval", Number, static o => o.Interval, static (o, v) => o.Interval = v)
    .Value("IntervalOffset", Number, static o => o.IntervalOffset, static (o, v) => o.IntervalOffset = v)
    .Value("IntervalType", Unit, static o => o.IntervalType, static (o, v) => o.IntervalType = v)
    .Value("IntervalOffsetType", Unit, static o => o.IntervalOffsetType, static (o, v) => o.IntervalOffsetType = v)
    .Value("StripWidth", Number, static o => o.StripWidth, static (o, v) => o.StripWidth = v)
    .Value("StripWidthType", Unit, static o => o.StripWidthType, static (o, v) => o.StripWidthType = v)
    .Value("BackColor", Paint, static o => o.BackColor, static (o, v) => o.BackColor = v)
    .Surface(static o => o.Surface, static o => o.OwnSurface)
    .ColoredFrame(static o => o.BorderColor, static (o, v) => o.BorderColor = v, static o => o.BorderWidth, static (o, v) => o.BorderWidth = v, static o => o.BorderDashStyle, static (o, v) => o.BorderDashStyle = v)
    .Text("Text", static o => o.Text, static (o, v) => o.Text = v ?? string.Empty)
    .Value("ForeColor", Paint, static o => o.ForeColor, static (o, v) => o.ForeColor = v)
    .Maybe("Font", Letters, static o => o.Font, static (o, v) => o.Font = v)
    .Value("TextAlignment", Side, static o => o.Alignment, static (o, v) => o.Alignment = v)
    .Value("TextLineAlignment", Side, static o => o.LineAlignment, static (o, v) => o.LineAlignment = v)
    .Value("TextOrientation", Turn, static o => o.TextOrientation, static (o, v) => o.TextOrientation = v)
    .Without("ToolTip", "Name");

  private static readonly ChartSchema CustomLabel = new ChartSchema<ChartCustomLabel>("CustomLabel", static () => new())
    .Named()
    .Value("FromPosition", Number, static o => o.FromPosition, static (o, v) => o.FromPosition = v)
    .Value("ToPosition", Number, static o => o.ToPosition, static (o, v) => o.ToPosition = v)
    .Text("Text", static o => o.Text, static (o, v) => o.Text = v ?? string.Empty)
    .Value("RowIndex", Whole, static o => o.RowIndex, static (o, v) => o.RowIndex = v)
    .Value("LabelMark", ChartKinds.Choice<ChartLabelMarkStyle>(), static o => o.LabelMark, static (o, v) => o.LabelMark = v)
    .Value("GridTicks", ChartKinds.Choice<ChartGridTickTypes>(), static o => o.GridTicks, static (o, v) => o.GridTicks = v)
    .Value("ForeColor", Paint, static o => o.ForeColor, static (o, v) => o.ForeColor = v)
    .Value("MarkColor", Paint, static o => o.MarkColor, static (o, v) => o.MarkColor = v)
    .Text("ToolTip", static o => o.ToolTip, static (o, v) => o.ToolTip = v ?? string.Empty)
    .Without("Image", "ImageTransparentColor");

  private static readonly ChartSchema View = new ChartSchema<ChartScaleView>("AxisScaleView", static () => new ChartAxis(true, ChartAxisType.Primary).ScaleView)
    .Value("SizeType", Unit, static o => o.SizeType, static (o, v) => o.SizeType = v)
    .Value("Size", Number, static o => o.Size, static (o, v) => o.Size = v)
    .Value("Position", Number, static o => o.Position, static (o, v) => o.Position = v)
    .Value("MinSize", Number, static o => o.MinSize, static (o, v) => o.MinSize = v)
    .Value("MinSizeType", Unit, static o => o.MinSizeType, static (o, v) => o.MinSizeType = v)
    .Value("SmallScrollSize", Number, static o => o.SmallScrollSize, static (o, v) => o.SmallScrollSize = v)
    .Value("SmallScrollSizeType", Unit, static o => o.SmallScrollSizeType, static (o, v) => o.SmallScrollSizeType = v)
    .Value("SmallScrollMinSize", Number, static o => o.SmallScrollMinSize, static (o, v) => o.SmallScrollMinSize = v)
    .Value("SmallScrollMinSizeType", Unit, static o => o.SmallScrollMinSizeType, static (o, v) => o.SmallScrollMinSizeType = v)
    .Value("Zoomable", Flag, static o => o.Zoomable, static (o, v) => o.Zoomable = v);

  private static readonly ChartSchema Bar = new ChartSchema<ChartScrollBar>("AxisScrollBar", static () => new ChartAxis(true, ChartAxisType.Primary).ScrollBar)
    .Value("Enabled", Flag, static o => o.Enabled, static (o, v) => o.Enabled = v)
    .Value("IsPositionedInside", Flag, static o => o.IsPositionedInside, static (o, v) => o.IsPositionedInside = v)
    .Value("Size", Number, static o => o.Size, static (o, v) => o.Size = v)
    .Value("ButtonStyle", ChartKinds.Choice<ChartScrollBarButtons>(), static o => o.ButtonStyle, static (o, v) => o.ButtonStyle = v)
    .Value("BackColor", Paint, static o => o.BackColor, static (o, v) => o.BackColor = v)
    .Value("ButtonColor", Paint, static o => o.ButtonColor, static (o, v) => o.ButtonColor = v)
    .Value("LineColor", Paint, static o => o.LineColor, static (o, v) => o.LineColor = v);

  private static readonly ChartSchema Breaks = new ChartSchema<ChartScaleBreakStyle>("AxisScaleBreakStyle", static () => new())
    .Value("Enabled", Flag, static o => o.Enabled, static (o, v) => o.Enabled = v)
    .Value("BreakLineStyle", ChartKinds.Choice<ChartBreakLineStyle>(), static o => o.BreakLineStyle, static (o, v) => o.BreakLineStyle = v)
    .Value("Spacing", Number, static o => o.Spacing, static (o, v) => o.Spacing = v)
    .Value("MaxNumberOfBreaks", Whole, static o => o.MaxNumberOfBreaks, static (o, v) => o.MaxNumberOfBreaks = v)
    .Value("CollapsibleSpaceThreshold", Whole, static o => o.CollapsibleSpaceThreshold, static (o, v) => o.CollapsibleSpaceThreshold = v)
    .Value("StartFromZero", ChartKinds.Choice<ChartStartFromZero>(), static o => o.StartFromZero, static (o, v) => o.StartFromZero = v)
    .Value("LineColor", Paint, static o => o.LineColor, static (o, v) => o.LineColor = v)
    .Value("LineWidth", Whole, static o => o.LineWidth, static (o, v) => o.LineWidth = v)
    .Value("LineDashStyle", Dash, static o => o.LineDashStyle, static (o, v) => o.LineDashStyle = v);

  private static readonly ChartSchema Axis = new ChartSchema<ChartAxis>("Axis", static () => new(true, ChartAxisType.Primary))
    .Text("Name", static o => o.Name, static (o, v) => o.Name = v!)
    .Text("Title", static o => o.Title, static (o, v) => o.Title = v ?? string.Empty)
    .Maybe("TitleFont", Letters, static o => o.TitleFont, static (o, v) => o.TitleFont = v)
    .Value("TitleForeColor", Paint, static o => o.TitleColor, static (o, v) => o.TitleColor = v)
    .Value("LineColor", Paint, static o => o.LineColor, static (o, v) => o.LineColor = v)
    .Value("LineWidth", Whole, static o => o.LineWidth, static (o, v) => o.LineWidth = v)
    .Value("Enabled", ChartKinds.Choice<ChartAxisEnabled>(), static o => o.Enabled, static (o, v) => o.Enabled = v)
    .Value("ScaleType", ChartKinds.Choice<ChartScaleType>(), static o => o.ScaleType == ChartScaleType.Logarithmic ? default : o.ScaleType, static (o, v) => o.ScaleType = v)
    .Value("IsLogarithmic", Flag, static o => o.ScaleType == ChartScaleType.Logarithmic, static (o, v) => o.ScaleType = v ? ChartScaleType.Logarithmic : o.ScaleType == ChartScaleType.Logarithmic ? default : o.ScaleType)
    .Value("LogarithmBase", Number, static o => o.LogarithmBase, static (o, v) => o.LogarithmBase = v)
    .Value("Minimum", Number, static o => o.Minimum, static (o, v) => o.Minimum = v)
    .Value("Maximum", Number, static o => o.Maximum, static (o, v) => o.Maximum = v)
    .Intervals()
    .Value("IntervalAutoMode", ChartKinds.Choice<ChartIntervalAutoMode>(), static o => o.IntervalAutoMode, static (o, v) => o.IntervalAutoMode = v)
    .Value("IsReversed", Flag, static o => o.Inverted, static (o, v) => o.Inverted = v)
    .Value("IsStartedFromZero", Flag, static o => o.IsStartedFromZero, static (o, v) => o.IsStartedFromZero = v)
    .Value("IsMarginVisible", Flag, static o => o.IsMarginVisible, static (o, v) => o.IsMarginVisible = v)
    .Value("Crossing", Number, static o => o.Crossing, static (o, v) => o.Crossing = v)
    .Value("IsMarksNextToAxis", Flag, static o => o.IsMarksNextToAxis, static (o, v) => o.IsMarksNextToAxis = v)
    .Value("ArrowStyle", ChartKinds.Choice<ChartAxisArrowStyle>(), static o => o.ArrowStyle, static (o, v) => o.ArrowStyle = v)
    .Value("IsInterlaced", Flag, static o => o.IsInterlaced, static (o, v) => o.IsInterlaced = v)
    .Value("InterlacedColor", Paint, static o => o.InterlacedColor, static (o, v) => o.InterlacedColor = v)
    .Value("IsLabelAutoFit", Flag, static o => o.IsLabelAutoFit, static (o, v) => o.IsLabelAutoFit = v)
    .Value("LabelAutoFitStyle", ChartKinds.Choice<ChartLabelAutoFitStyles>(), static o => o.LabelAutoFitStyle, static (o, v) => o.LabelAutoFitStyle = v)
    .Value("LabelAutoFitMinFontSize", Whole, static o => o.LabelAutoFitMinFontSize, static (o, v) => o.LabelAutoFitMinFontSize = v)
    .Value("LabelAutoFitMaxFontSize", Whole, static o => o.LabelAutoFitMaxFontSize, static (o, v) => o.LabelAutoFitMaxFontSize = v)
    .Value("MajorTickLength", Whole, static o => o.MajorTickLength, static (o, v) => o.MajorTickLength = v)
    .Text("Categories", static o => ChartKinds.WriteTexts(o.Categories), static (o, v) => o.Categories = v is null ? null : ChartKinds.ReadTexts(v))
    .Value("LineDashStyle", Dash, static o => o.LineDashStyle, static (o, v) => o.LineDashStyle = v)
    .Value("TitleAlignment", ChartKinds.Choice<ChartAlignment>(), static o => o.TitleAlignment, static (o, v) => o.TitleAlignment = v)
    .Text("ToolTip", static o => o.ToolTip, static (o, v) => o.ToolTip = v ?? string.Empty)
    .Without("TextOrientation", "MaximumAutoSize")
    .Inner("MajorGrid", Grid, static o => o.MajorGrid, static o => o.MajorGrid)
    .Inner("MinorGrid", Grid, static o => o.MinorGrid, static o => o.MinorGrid)
    .Inner("MajorTickMark", Marks, static o => o.MajorMark, static o => o.MajorTickMark)
    .Inner("MinorTickMark", Marks, static o => o.MinorMark, static o => o.MinorTickMark)
    .Inner("LabelStyle", Labels, static o => o.LabelStyle, static o => o.LabelStyle)
    .Inner("ScaleView", View, static o => o.View, static o => o.ScaleView)
    .Inner("ScrollBar", Bar, static o => o.Bar, static o => o.ScrollBar)
    .Inner("ScaleBreakStyle", Breaks, static o => o.Breaks, static o => o.ScaleBreakStyle)
    .List("StripLines", static () => [Strip], static o => o.Strips, static o => o.StripLines)
    .List("CustomLabels", static () => [CustomLabel], static o => o.Custom, static o => o.CustomLabels);

  private static readonly ChartSchema Cursor = new ChartSchema<ChartCursor>("Cursor", static () => new ChartArea().CursorX)
    .Value("AxisType", ChartKinds.Choice<ChartAxisType>(), static o => o.AxisType, static (o, v) => o.AxisType = v)
    .Value("IsUserEnabled", Flag, static o => o.IsUserEnabled, static (o, v) => o.IsUserEnabled = v)
    .Value("IsUserSelectionEnabled", Flag, static o => o.IsUserSelectionEnabled, static (o, v) => o.IsUserSelectionEnabled = v)
    .Value("AutoScroll", Flag, static o => o.AutoScroll, static (o, v) => o.AutoScroll = v)
    .Value("Position", Number, static o => o.Position, static (o, v) => o.Position = v)
    .Value("SelectionStart", Number, static o => o.SelectionStart, static (o, v) => o.SelectionStart = v)
    .Value("SelectionEnd", Number, static o => o.SelectionEnd, static (o, v) => o.SelectionEnd = v)
    .Value("LineColor", Paint, static o => o.LineColor, static (o, v) => o.LineColor = v)
    .Value("LineWidth", Whole, static o => o.LineWidth, static (o, v) => o.LineWidth = v)
    .Value("LineDashStyle", Dash, static o => o.LineDashStyle, static (o, v) => o.LineDashStyle = v)
    .Value("SelectionColor", Paint, static o => o.SelectionColor, static (o, v) => o.SelectionColor = v)
    .Value("Interval", Number, static o => o.Interval, static (o, v) => o.Interval = v)
    .Value("IntervalType", Unit, static o => o.IntervalType, static (o, v) => o.IntervalType = v)
    .Value("IntervalOffset", Number, static o => o.IntervalOffset, static (o, v) => o.IntervalOffset = v)
    .Value("IntervalOffsetType", Unit, static o => o.IntervalOffsetType, static (o, v) => o.IntervalOffsetType = v);

  private static readonly ChartSchema Depth = new ChartSchema<ChartArea3DStyle>("ChartArea3DStyle", static () => new())
    .Value("Enable3D", Flag, static o => o.Enable3D, static (o, v) => o.Enable3D = v)
    .Value("IsRightAngleAxes", Flag, static o => o.IsRightAngleAxes, static (o, v) => o.IsRightAngleAxes = v)
    .Value("IsClustered", Flag, static o => o.IsClustered, static (o, v) => o.IsClustered = v)
    .Value("LightStyle", ChartKinds.Choice<ChartLightStyle>(), static o => o.LightStyle, static (o, v) => o.LightStyle = v)
    .Value("Perspective", Whole, static o => o.Perspective, static (o, v) => o.Perspective = v)
    .Value("Inclination", Whole, static o => o.Inclination, static (o, v) => o.Inclination = v)
    .Value("Rotation", Whole, static o => o.Rotation, static (o, v) => o.Rotation = v)
    .Value("WallWidth", Whole, static o => o.WallWidth, static (o, v) => o.WallWidth = v)
    .Value("PointDepth", Whole, static o => o.PointDepth, static (o, v) => o.PointDepth = v)
    .Value("PointGapDepth", Whole, static o => o.PointGapDepth, static (o, v) => o.PointGapDepth = v);

  private static readonly ChartSchema Area = new ChartSchema<ChartArea>("ChartArea", static () => {
      var area = new ChartArea();
      area.XAxis.MajorGrid.Enabled = true;
      return area;
    })
    .Named()
    .Value("Visible", Flag, static o => o.Visible, static (o, v) => o.Visible = v)
    .Value("BackColor", Paint, static o => o.BackColor, static (o, v) => o.BackColor = v)
    .Value("BorderColor", Paint, static o => o.BorderColor, static (o, v) => o.BorderColor = v)
    .Frame("BorderWidth", "BorderDashStyle", static o => o.BorderWidth, static (o, v) => o.BorderWidth = v, static o => o.BorderDashStyle, static (o, v) => o.BorderDashStyle = v)
    .SurfaceAndShadow()
    .Reference("AlignWithChartArea", static o => o.AlignWithChartArea, static (o, v) => o.AlignWithChartArea = v)
    .Value("AlignmentOrientation", ChartKinds.Choice<ChartAreaAlignmentOrientations>(), static o => o.AlignmentOrientation, static (o, v) => o.AlignmentOrientation = v)
    .Value("AlignmentStyle", ChartKinds.Choice<ChartAreaAlignmentStyles>(), static o => o.AlignmentStyle, static (o, v) => o.AlignmentStyle = v)
    .Value("IsSameFontSizeForAllAxes", Flag, static o => o.IsSameFontSizeForAllAxes, static (o, v) => o.IsSameFontSizeForAllAxes = v)
    .Inner("AxisY", Axis, static o => o.YAxis, static o => o.YAxis)
    .Inner("AxisX", Axis, static o => o.XAxis, static o => o.XAxis)
    .Inner("AxisX2", Axis, static o => o.SecondX, static o => o.X2Axis)
    .Inner("AxisY2", Axis, static o => o.Y2Axis, static o => o.Y2Axis)
    .Inner("CursorX", Cursor, static o => o.X, static o => o.CursorX)
    .Inner("CursorY", Cursor, static o => o.Y, static o => o.CursorY)
    .Inner("Area3DStyle", Depth, static o => o.Style3D, static o => o.Area3DStyle)
    .Inner("Position", Place, static o => o.OuterPlace, static o => o.Position)
    .Inner("InnerPlotPosition", Place, static o => o.InnerPlace, static o => o.InnerPlotPosition);

  #endregion

  #region Legends and titles

  private static ChartSchema<T> CellBasics<T>(this ChartSchema<T> schema) where T : LegendCellElement => schema
    .Named()
    .Text("Text", static o => o.Text, static (o, v) => o.Text = v ?? string.Empty)
    .Maybe("Font", Letters, static o => o.Font, static (o, v) => o.Font = v)
    .Value("ForeColor", Paint, static o => o.ForeColor, static (o, v) => o.ForeColor = v)
    .Value("BackColor", Paint, static o => o.BackColor, static (o, v) => o.BackColor = v)
    .Value("Alignment", Corner, static o => o.Alignment, static (o, v) => o.Alignment = v)
    .Value("SeriesSymbolSize", ChartKinds.Extent, static o => o.SeriesSymbolSize, static (o, v) => o.SeriesSymbolSize = v)
    .Text("Margins", static o => Culture.Format(CultureInfo.InvariantCulture, $"{o.Margins.Top}, {o.Margins.Bottom}, {o.Margins.Left}, {o.Margins.Right}"),
      static (o, v) => o.Margins = ChartKinds.WholeNumbers(v ?? "0, 0, 15, 15", 4) is var n ? new(n[0], n[1], n[2], n[3]) : new())
    .Text("ToolTip", static o => o.ToolTip, static (o, v) => o.ToolTip = v ?? string.Empty);

  private static readonly ChartSchema Cell = new ChartSchema<LegendCell>("LegendCell", static () => new()).CellBasics()
    .Value("CellType", ChartKinds.Choice<LegendCellType>(), static o => o.CellType, static (o, v) => o.CellType = v)
    .Text("Image", static o => o.Image, static (o, v) => o.Image = v ?? string.Empty)
    .Value("ImageTransparentColor", Paint, static o => o.ImageTransparentColor, static (o, v) => o.ImageTransparentColor = v)
    .Value("ImageSize", ChartKinds.Extent, static o => o.ImageSize, static (o, v) => o.ImageSize = v)
    .Value("CellSpan", Whole, static o => o.CellSpan, static (o, v) => o.CellSpan = v);

  private static readonly ChartSchema Column = new ChartSchema<LegendCellColumn>("LegendCellColumn", static () => new()).CellBasics()
    .Value("ColumnType", ChartKinds.Choice<LegendCellColumnType>(), static o => o.ColumnType, static (o, v) => o.ColumnType = v)
    .Text("HeaderText", static o => o.HeaderText, static (o, v) => o.HeaderText = v ?? string.Empty)
    .Maybe("HeaderFont", Letters, static o => o.HeaderFont, static (o, v) => o.HeaderFont = v)
    .Value("HeaderForeColor", Paint, static o => o.HeaderForeColor, static (o, v) => o.HeaderForeColor = v)
    .Value("HeaderBackColor", Paint, static o => o.HeaderBackColor, static (o, v) => o.HeaderBackColor = v)
    .Value("HeaderAlignment", Side, static o => o.HeaderAlignment, static (o, v) => o.HeaderAlignment = v)
    .Value("MinimumWidth", Whole, static o => o.MinimumWidth, static (o, v) => o.MinimumWidth = v)
    .Value("MaximumWidth", Whole, static o => o.MaximumWidth, static (o, v) => o.MaximumWidth = v);

  private static readonly ChartSchema Item = new ChartSchema<LegendItem>("LegendItem", static () => new() { BorderColor = Color.Black, BorderWidth = 1 })
    .Text("Name", static o => o.Text, static (o, v) => o.Text = v ?? string.Empty)
    .Value("Color", Paint, static o => o.Color, static (o, v) => o.Color = v)
    .Value("ImageStyle", ChartKinds.Choice<LegendSymbolType>(), static o => o.SymbolType, static (o, v) => o.SymbolType = v)
    .Value("Enabled", Flag, static o => o.Enabled, static (o, v) => o.Enabled = v)
    .Value("ShowMarker", Flag, static o => o.ShowMarker, static (o, v) => o.ShowMarker = v)
    .Value("MarkerStyle", Marker, static o => o.MarkerStyle, static (o, v) => o.MarkerStyle = v)
    .Value("MarkerSize", Whole, static o => o.MarkerSize, static (o, v) => o.MarkerSize = v)
    .Value("MarkerColor", Paint, static o => o.MarkerColor, static (o, v) => o.MarkerColor = v)
    .Value("MarkerBorderColor", Paint, static o => o.MarkerBorderColor, static (o, v) => o.MarkerBorderColor = v)
    .Text("MarkerImage", static o => o.MarkerImage, static (o, v) => o.MarkerImage = v ?? string.Empty)
    .Value("MarkerImageTransparentColor", Paint, static o => o.MarkerImageTransparentColor, static (o, v) => o.MarkerImageTransparentColor = v)
    .Text("Image", static o => o.Image, static (o, v) => o.Image = v ?? string.Empty)
    .Value("BackImageTransparentColor", Paint, static o => o.BackImageTransparentColor, static (o, v) => o.BackImageTransparentColor = v)
    .Value("BorderColor", Paint, static o => o.BorderColor, static (o, v) => o.BorderColor = v)
    .Value("BorderWidth", Whole, static o => o.BorderWidth, static (o, v) => o.BorderWidth = v)
    .Value("BorderDashStyle", Dash, static o => o.BorderDashStyle, static (o, v) => o.BorderDashStyle = v)
    .Value("ShadowOffset", Whole, static o => o.ShadowOffset, static (o, v) => o.ShadowOffset = v)
    .Value("ShadowColor", Paint, static o => o.ShadowColor, static (o, v) => o.ShadowColor = v)
    .Text("ToolTip", static o => o.ToolTip, static (o, v) => o.ToolTip = v ?? string.Empty)
    .Value("PointIndex", Whole, static o => o.PointIndex, static (o, v) => o.PointIndex = v)
    .Without("BackHatchStyle", "BackGradientStyle", "BackSecondaryColor", "MarkerBorderWidth", "SeparatorType", "SeparatorColor")
    .List("Cells", static () => [Cell], static o => o.OwnCells, static o => o.Cells);

  private static readonly ChartSchema Legend = new ChartSchema<ChartLegend>("Legend", static () => new() { Alignment = ChartAlignment.Near })
    .Named()
    .Value("Docking", Dock, static o => o.Position, static (o, v) => o.Position = v)
    .Value("Enabled", Flag, static o => o.Visible, static (o, v) => o.Visible = v)
    .Maybe("Font", Letters, static o => o.Font, static (o, v) => o.Font = v)
    .Value("ForeColor", Paint, static o => o.TextColor, static (o, v) => o.TextColor = v)
    .Value("BackColor", Paint, static o => o.BackgroundColor, static (o, v) => o.BackgroundColor = v)
    .ColoredFrame(static o => o.BorderColor, static (o, v) => o.BorderColor = v, static o => o.BorderWidth, static (o, v) => o.BorderWidth = v, static o => o.BorderDashStyle, static (o, v) => o.BorderDashStyle = v)
    .SurfaceAndShadow()
    .Value("Padding", Whole, static o => o.Padding, static (o, v) => o.Padding = v)
    .Value("ItemSpacing", Whole, static o => o.ItemSpacing, static (o, v) => o.ItemSpacing = v)
    .Value("SymbolWidth", Whole, static o => o.SymbolWidth, static (o, v) => o.SymbolWidth = v)
    .Value("SymbolHeight", Whole, static o => o.SymbolHeight, static (o, v) => o.SymbolHeight = v)
    .Maybe("Orientation", ChartKinds.Choice<ChartOrientation>(), static o => o.Orientation, static (o, v) => o.Orientation = v)
    .Value("LegendStyle", ChartKinds.Choice<LegendStyle>(), static o => o.LegendStyle, static (o, v) => o.LegendStyle = v)
    .Value("TableStyle", ChartKinds.Choice<LegendTableStyle>(), static o => o.TableStyle, static (o, v) => o.TableStyle = v)
    // DataVisualization turns the items round at SameAsSeriesOrder and leaves them alone at ReversedSeriesOrder.
    .Value("LegendItemOrder", ChartKinds.Choice([("SameAsSeriesOrder", LegendItemOrder.ReversedSeriesOrder), ("ReversedSeriesOrder", LegendItemOrder.SameAsSeriesOrder)]), static o => o.LegendItemOrder, static (o, v) => o.LegendItemOrder = v)
    .Value("Alignment", Side, static o => o.Alignment, static (o, v) => o.Alignment = v)
    .Reference("DockedToChartArea", static o => o.DockedToChartArea, static (o, v) => o.DockedToChartArea = v)
    .Value("IsDockedInsideChartArea", Flag, static o => o.IsDockedInsideChartArea, static (o, v) => o.IsDockedInsideChartArea = v)
    .Value("IsTextAutoFit", Flag, static o => o.IsTextAutoFit, static (o, v) => o.IsTextAutoFit = v)
    .Value("AutoFitMinFontSize", Whole, static o => o.AutoFitMinFontSize, static (o, v) => o.AutoFitMinFontSize = v)
    .Value("IsEquallySpacedItems", Flag, static o => o.IsEquallySpacedItems, static (o, v) => o.IsEquallySpacedItems = v)
    .Value("InterlacedRows", Flag, static o => o.InterlacedRows, static (o, v) => o.InterlacedRows = v)
    .Value("InterlacedRowsColor", Paint, static o => o.InterlacedRowsColor, static (o, v) => o.InterlacedRowsColor = v)
    .Text("Title", static o => o.Title, static (o, v) => o.Title = v ?? string.Empty)
    .Maybe("TitleFont", Letters, static o => o.TitleFont, static (o, v) => o.TitleFont = v)
    .Value("TitleForeColor", Paint, static o => o.TitleForeColor, static (o, v) => o.TitleForeColor = v)
    .Value("TitleBackColor", Paint, static o => o.TitleBackColor, static (o, v) => o.TitleBackColor = v)
    .Value("TitleAlignment", Side, static o => o.TitleAlignment, static (o, v) => o.TitleAlignment = v)
    .Value("TitleSeparator", Separator, static o => o.TitleSeparator, static (o, v) => o.TitleSeparator = v)
    .Value("TitleSeparatorColor", Paint, static o => o.TitleSeparatorColor, static (o, v) => o.TitleSeparatorColor = v)
    .Value("HeaderSeparator", Separator, static o => o.HeaderSeparator, static (o, v) => o.HeaderSeparator = v)
    .Value("HeaderSeparatorColor", Paint, static o => o.HeaderSeparatorColor, static (o, v) => o.HeaderSeparatorColor = v)
    .Value("ItemColumnSeparator", Separator, static o => o.ItemColumnSeparator, static (o, v) => o.ItemColumnSeparator = v)
    .Value("ItemColumnSeparatorColor", Paint, static o => o.ItemColumnSeparatorColor, static (o, v) => o.ItemColumnSeparatorColor = v)
    .Text("FloatingPosition", static o => Culture.Format(CultureInfo.InvariantCulture, $"{o.FloatingPosition.X}, {o.FloatingPosition.Y}"), static (o, v) => o.FloatingPosition = ChartKinds.WholeNumbers(v ?? "0, 0", 2) is var n ? new(n[0], n[1]) : default)
    .Value("InteractiveHighlight", Flag, static o => o.InteractiveHighlight, static (o, v) => o.InteractiveHighlight = v)
    .Value("AllowToggle", Flag, static o => o.AllowToggle, static (o, v) => o.AllowToggle = v)
    .Without("MaximumAutoSize", "ItemColumnSpacing", "TextWrapThreshold", "InsideChartArea")
    .Inner("Position", Place, static o => o.Place, static o => o.ElementPosition)
    .List("CustomItems", static () => [Item], static o => o.Details?.CustomItems, static o => o.CustomItems)
    .List("CellColumns", static () => [Column], static o => o.Details?.CellColumns, static o => o.CellColumns);

  private static readonly ChartSchema Title = new ChartSchema<ChartTitle>("Title", static () => new())
    .Named()
    .Text("Text", static o => o.Text, static (o, v) => o.Text = v ?? string.Empty)
    .Maybe("Font", Letters, static o => o.Font, static (o, v) => o.Font = v)
    .Value("ForeColor", Paint, static o => o.ForeColor, static (o, v) => o.ForeColor = v)
    .Value("BackColor", Paint, static o => o.BackColor, static (o, v) => o.BackColor = v)
    .ColoredFrame(static o => o.BorderColor, static (o, v) => o.BorderColor = v, static o => o.BorderWidth, static (o, v) => o.BorderWidth = v, static o => o.BorderDashStyle, static (o, v) => o.BorderDashStyle = v)
    .SurfaceAndShadow()
    .Value("Docking", Dock, static o => o.Docking, static (o, v) => o.Docking = v)
    .Value("Alignment", Corner, static o => o.Alignment, static (o, v) => o.Alignment = v)
    .Value("Visible", Flag, static o => o.Visible, static (o, v) => o.Visible = v)
    .Reference("DockedToChartArea", static o => o.DockedToChartArea, static (o, v) => o.DockedToChartArea = v)
    .Value("IsDockedInsideChartArea", Flag, static o => o.IsDockedInsideChartArea, static (o, v) => o.IsDockedInsideChartArea = v)
    .Value("DockingOffset", Whole, static o => o.DockingOffset, static (o, v) => o.DockingOffset = v)
    .Value("TextOrientation", Turn, static o => o.TextOrientation, static (o, v) => o.TextOrientation = v)
    .Text("ToolTip", static o => o.ToolTip, static (o, v) => o.ToolTip = v ?? string.Empty)
    .Without("TextStyle")
    .Inner("Position", Place, static o => o.Place, static o => o.Position);

  #endregion

  #region Annotations and images

  private static ChartSchema<T> Note<T>(this ChartSchema<T> schema) where T : ChartAnnotation => schema
    .Named()
    .Value("X", Number, static o => o.X, static (o, v) => o.X = v)
    .Value("Y", Number, static o => o.Y, static (o, v) => o.Y = v)
    .Value("Width", Number, static o => o.Width, static (o, v) => o.Width = v)
    .Value("Height", Number, static o => o.Height, static (o, v) => o.Height = v)
    .Value("IsSizeAlwaysRelative", Flag, static o => o.IsSizeAlwaysRelative, static (o, v) => o.IsSizeAlwaysRelative = v)
    .Value("AnchorX", Number, static o => o.AnchorX, static (o, v) => o.AnchorX = v)
    .Value("AnchorY", Number, static o => o.AnchorY, static (o, v) => o.AnchorY = v)
    .Value("AnchorOffsetX", Number, static o => o.AnchorOffsetX, static (o, v) => o.AnchorOffsetX = v)
    .Value("AnchorOffsetY", Number, static o => o.AnchorOffsetY, static (o, v) => o.AnchorOffsetY = v)
    .Value("AnchorAlignment", Corner, static o => o.AnchorAlignment, static (o, v) => o.AnchorAlignment = v)
    .Reference("AnchorDataPointName", static o => o.AnchorDataPointName, static (o, v) => o.AnchorDataPointName = v)
    .Reference("AxisXName", static o => o.AxisXName, static (o, v) => o.AxisXName = v)
    .Reference("YAxisName", static o => o.AxisYName, static (o, v) => o.AxisYName = v)
    .Reference("ClipToChartArea", static o => o.ClipToChartArea, static (o, v) => o.ClipToChartArea = v)
    .Value("BackColor", Paint, static o => o.BackColor, static (o, v) => o.BackColor = v)
    .SurfaceAndShadow()
    .Value("LineColor", Paint, static o => o.LineColor, static (o, v) => o.LineColor = v)
    .Value("LineWidth", Whole, static o => o.LineWidth, static (o, v) => o.LineWidth = v)
    .Value("LineDashStyle", Dash, static o => o.LineDashStyle, static (o, v) => o.LineDashStyle = v)
    .Value("ForeColor", Paint, static o => o.ForeColor, static (o, v) => o.ForeColor = v)
    .Maybe("Font", Letters, static o => o.Font, static (o, v) => o.Font = v)
    .Value("Alignment", Corner, static o => o.Alignment, static (o, v) => o.Alignment = v)
    .Value("TextStyle", ChartKinds.Choice<ChartTextStyle>(), static o => o.TextStyle, static (o, v) => o.TextStyle = v)
    .Value("Visible", Flag, static o => o.Visible, static (o, v) => o.Visible = v)
    .Text("ToolTip", static o => o.ToolTip, static (o, v) => o.ToolTip = v ?? string.Empty)
    .Value("AllowSelecting", Flag, static o => o.AllowSelecting, static (o, v) => o.AllowSelecting = v)
    .Value("AllowMoving", Flag, static o => o.AllowMoving, static (o, v) => o.AllowMoving = v)
    .Value("AllowAnchorMoving", Flag, static o => o.AllowAnchorMoving, static (o, v) => o.AllowAnchorMoving = v)
    .Value("AllowResizing", Flag, static o => o.AllowResizing, static (o, v) => o.AllowResizing = v)
    .Value("IsSelected", Flag, static o => o.IsSelected, static (o, v) => o.IsSelected = v)
    .Without("AllowTextEditing", "AllowPathEditing", "AxisYName")
    .Inner("SmartLabelStyle", SmartLabels, static o => o.OwnSmartLabels, static o => o.SmartLabelStyle);

  private static ChartSchema<T> Written<T>(this ChartSchema<T> schema) where T : TextAnnotation
    => schema.Note().Text("Text", static o => o.Text, static (o, v) => o.Text = v ?? string.Empty).Without("IsMultiline");

  private static ChartSchema<T> Line<T>(this ChartSchema<T> schema) where T : LineAnnotation => schema.Note()
    .Value("StartCap", Cap, static o => o.StartCap, static (o, v) => o.StartCap = v)
    .Value("EndCap", Cap, static o => o.EndCap, static (o, v) => o.EndCap = v)
    .Value("IsInfinitive", Flag, static o => o.IsInfinite, static (o, v) => o.IsInfinite = v);

  private static readonly ChartSchema PathPoint = new ChartSchema<AnnotationPathPoint>("AnnotationPathPoint", static () => new())
    .Value("X", ChartKinds.Single, static o => o.X, static (o, v) => o.X = v)
    .Value("Y", ChartKinds.Single, static o => o.Y, static (o, v) => o.Y = v)
    .Value("PointType", Whole, static o => o.PointType, static (o, v) => o.PointType = (byte)v)
    .Without("Name");

  private static ChartSchema<T> Path<T>(this ChartSchema<T> schema) where T : PolylineAnnotation => schema.Note()
    .Value("StartCap", Cap, static o => o.StartCap, static (o, v) => o.StartCap = v)
    .Value("EndCap", Cap, static o => o.EndCap, static (o, v) => o.EndCap = v)
    .Value("IsFreeDrawPlacement", Flag, static o => o.IsFreeDrawPlacement, static (o, v) => o.IsFreeDrawPlacement = v)
    .Value("AllowPathEditing", Flag, static o => o.AllowPathEditing, static (o, v) => o.AllowPathEditing = v)
    .List("GraphicsPathPoints", static () => [PathPoint], static o => o.PathPoints, static o => o.PathPoints);

  private static readonly ChartSchema[] Annotations = [
    new ChartSchema<TextAnnotation>("TextAnnotation", static () => new()).Written(),
    new ChartSchema<RectangleAnnotation>("RectangleAnnotation", static () => new()).Written(),
    new ChartSchema<EllipseAnnotation>("EllipseAnnotation", static () => new()).Written(),
    new ChartSchema<Border3DAnnotation>("Border3DAnnotation", static () => new()).Written()
      .Inner("BorderSkin", Skin, static o => o.BorderSkin, static o => o.BorderSkin),
    new ChartSchema<CalloutAnnotation>("CalloutAnnotation", static () => new()).Written()
      .Value("CalloutStyle", ChartKinds.Choice<ChartCalloutStyle>(), static o => o.CalloutStyle, static (o, v) => o.CalloutStyle = v)
      .Value("CalloutAnchorCap", Cap, static o => o.CalloutAnchorCap, static (o, v) => o.CalloutAnchorCap = v),
    new ChartSchema<ImageAnnotation>("ImageAnnotation", static () => new()).Note()
      .Text("Image", static o => o.Image, static (o, v) => o.Image = v ?? string.Empty)
      .Value("ImageTransparentColor", Paint, static o => o.ImageTransparentColor, static (o, v) => o.ImageTransparentColor = v)
      .Value("ImageWrapMode", Wrap, static o => o.ImageWrapMode, static (o, v) => o.ImageWrapMode = v),
    new ChartSchema<LineAnnotation>("LineAnnotation", static () => new()).Line(),
    new ChartSchema<VerticalLineAnnotation>("VerticalLineAnnotation", static () => new()).Line(),
    new ChartSchema<HorizontalLineAnnotation>("HorizontalLineAnnotation", static () => new()).Line(),
    new ChartSchema<ArrowAnnotation>("ArrowAnnotation", static () => new()).Note()
      .Value("ArrowStyle", ChartKinds.Choice<ChartArrowAnnotationStyle>(), static o => o.ArrowStyle, static (o, v) => o.ArrowStyle = v)
      .Value("ArrowSize", Whole, static o => o.ArrowSize, static (o, v) => o.ArrowSize = v),
    new ChartSchema<PolylineAnnotation>("PolylineAnnotation", static () => new()).Path(),
    new ChartSchema<PolygonAnnotation>("PolygonAnnotation", static () => new()).Path(),
    new ChartSchema<ChartAnnotationGroup>("AnnotationGroup", static () => new()).Note()
      .List("Annotations", static () => Annotations!, static o => o.Annotations, static o => o.Annotations),
  ];

  private static readonly ChartSchema Picture = new ChartSchema<NamedImage>("NamedImage", static () => new())
    .Named()
    .Text("Image", static o => WriteImage(o.Image), static (o, v) => o.Image = ReadImage(o.Chart, v));

  private static string? WriteImage(IImage? image) {
    if (image is null)
      return null;

    var pixels = new int[image.Width * image.Height];
    return image.TryCopyPixels(pixels) ? Convert.ToBase64String(ImageEncoder.EncodePng(image.Width, image.Height, pixels)) : null;
  }

  private static IImage? ReadImage(Chart? chart, string? text) {
    if (string.IsNullOrEmpty(text))
      return null;

    var frame = ImageDecoder.Decode(Convert.FromBase64String(text)).Frames[0];
    return (chart?.ImageBackend ?? BackendRegistry.TryResolve() ?? throw new InvalidOperationException("An image needs a running application."))
      .CreateImage(frame.Width, frame.Height, frame.Argb);
  }

  #endregion

  /// <summary>The whole chart.</summary>
  public static readonly ChartSchema Chart = new ChartSchema<Chart>("Chart", static () => new() { ChartType = ChartType.Column, ColorPalette = ChartColorPalette.BrightPastel, ShowLegend = false })
    .Text("BackColor", static o => o.HasOwnBackColor ? ChartKinds.WriteColor(o.BackColor) : null, static (o, v) => {
      if (string.IsNullOrEmpty(v))
        o.ResetBackColor();
      else
        o.BackColor = ChartKinds.ReadColor(v);
    })
    .Text("ForeColor", static o => o.HasOwnForeColor ? ChartKinds.WriteColor(o.ForeColor) : null, static (o, v) => {
      if (string.IsNullOrEmpty(v))
        o.ResetForeColor();
      else
        o.ForeColor = ChartKinds.ReadColor(v);
    })
    .Value("Size", ChartKinds.Extent, static o => o.Size, static (o, v) => o.Size = v)
    .Value("Palette", ChartKinds.Choice([("None", ChartColorPalette.Custom)]), static o => o.ColorPalette, static (o, v) => o.ColorPalette = v)
    .Text("PaletteCustomColors", static o => ChartKinds.WriteColors(o.CustomColors), static (o, v) => o.CustomColors = ChartKinds.ReadColors(v))
    .Value("BorderlineColor", Paint, static o => o.BorderlineColor, static (o, v) => o.BorderlineColor = v)
    .Frame("BorderlineWidth", "BorderlineDashStyle", static o => o.BorderlineWidth, static (o, v) => o.BorderlineWidth = v, static o => o.BorderlineDashStyle, static (o, v) => o.BorderlineDashStyle = v)
    .With(Aliases)
    .Surface(static o => o.Surface, static o => o.OwnSurface)
    .Value("ChartType", Types, static o => o.ChartType, static (o, v) => o.ChartType = v)
    .Text("Title", static o => o.Title, static (o, v) => o.Title = v ?? string.Empty)
    .Text("Subtitle", static o => o.Subtitle, static (o, v) => o.Subtitle = v ?? string.Empty)
    .Maybe("TitleFont", Letters, static o => o.TitleFont, static (o, v) => o.TitleFont = v)
    .Value("TitleColor", Paint, static o => o.TitleColor, static (o, v) => o.TitleColor = v)
    .Maybe("SubtitleFont", Letters, static o => o.SubtitleFont, static (o, v) => o.SubtitleFont = v)
    .Value("SubtitleColor", Paint, static o => o.SubtitleColor, static (o, v) => o.SubtitleColor = v)
    .Value("ShowLegend", Flag, static o => o.ShowLegend, static (o, v) => o.ShowLegend = v)
    .Value("ShowDataLabels", Flag, static o => o.ShowDataLabels, static (o, v) => o.ShowDataLabels = v)
    .Value("BarsAtXValues", Flag, static o => o.BarsAtXValues, static (o, v) => o.BarsAtXValues = v)
    .Value("StepsFromMinimum", Flag, static o => o.StepsFromMinimum, static (o, v) => o.StepsFromMinimum = v)
    .Value("ShowEmptyAxes", Flag, static o => o.ShowEmptyAxes, static (o, v) => o.ShowEmptyAxes = v)
    .Value("DataLabelsShowNames", Flag, static o => o.DataLabelsShowNames, static (o, v) => o.DataLabelsShowNames = v)
    .Value("DataLabelPosition", ChartKinds.Choice<ChartDataLabelPosition>(), static o => o.DataLabelPosition, static (o, v) => o.DataLabelPosition = v)
    .Value("EnableTooltips", Flag, static o => o.EnableTooltips, static (o, v) => o.EnableTooltips = v)
    .Value("SelectionMode", ChartKinds.Choice<ChartSelectionMode>(), static o => o.SelectionMode, static (o, v) => o.SelectionMode = v)
    .Value("EnableCrosshair", Flag, static o => o.EnableCrosshair, static (o, v) => o.EnableCrosshair = v)
    .Value("ChartPadding", Whole, static o => o.ChartPadding, static (o, v) => o.ChartPadding = v)
    .Value("EnableAnimation", Flag, static o => o.EnableAnimation, static (o, v) => o.EnableAnimation = v)
    .Value("AnimationStyle", ChartKinds.Choice<ChartAnimationStyle>(), static o => o.AnimationStyle, static (o, v) => o.AnimationStyle = v)
    .Value("AnimationDuration", Whole, static o => o.AnimationDuration, static (o, v) => o.AnimationDuration = v)
    .Without("SuppressExceptions", "AntiAliasing", "TextAntiAliasingQuality", "IsSoftShadows", "BuildNumber", "RenderingDpiX", "RenderingDpiY", "Font")
    .Inner("BorderSkin", Skin, static o => o.OwnSkin, static o => o.BorderSkin)
    .List("Images", static () => [Picture], static o => o.OwnImages, static o => o.Images)
    .List("ChartAreas", static () => [Area], static o => o.OwnAreas, static o => o.ChartAreas, static o => o.ImpliedArea, static o => o.ForgetImplied())
    .List("Series", static () => [Series], static o => o.OwnSeries, static o => o.Series)
    .List("Legends", static () => [Legend], static o => o.OwnLegends, static o => o.Legends, static o => o.ImpliedLegend, static o => o.ForgetImplied())
    .List("Titles", static () => [Title], static o => o.OwnTitles, static o => o.Titles)
    .List("Annotations", static () => Annotations, static o => o.OwnNotes, static o => o.Annotations);

  /// <summary>The older names of the line around a chart, which files still have (<c>BorderColor</c>, <c>BorderDashStyle</c>, <c>BorderWidth</c>); they are only read.</summary>
  private static ChartSchema<Chart> Aliases(ChartSchema<Chart> schema) => schema
    .Text("BorderColor", static _ => null, (o, v) => schema.Field("BorderlineColor")!.Set(o, v))
    .Text("BorderDashStyle", static _ => null, (o, v) => schema.Field("BorderlineDashStyle")!.Set(o, v))
    .Text("BorderWidth", static _ => null, (o, v) => schema.Field("BorderlineWidth")!.Set(o, v));
}
