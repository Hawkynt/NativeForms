using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Xml;
using System.Xml.Linq;
using Hawkynt.NativeForms.Charting;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests.Charting;

/// <summary>Charts saved to and loaded from the XML of DataVisualization, whole, in part and as templates (#1098).</summary>
[TestFixture]
internal sealed class ChartSerializerTests {
  private static Chart Sample() {
    var chart = new Chart { ChartType = ChartType.Column, ColorPalette = ChartColorPalette.Fire, BackColor = Color.White, ShowLegend = true };
    chart.ChartAreas.Add("Main");
    chart.ChartAreas[0].BackColor = Color.FromArgb(64, 165, 191, 228);
    chart.ChartAreas[0].XAxis.Title = "Month";
    chart.ChartAreas[0].YAxis.MajorGrid.LineColor = Color.Red;
    var sales = chart.Series.Add("Sales");
    sales.ChartType = ChartType.Line;
    sales.Color = Color.Navy;
    sales.Font = new Font("Arial", 10.5f, FontStyle.Bold | FontStyle.Italic);
    sales.Points.AddXY(1, 2.5);
    sales.Points.Add(new ChartPoint(2, 3, 4) { AxisLabel = "Feb", BorderWidth = 3 });
    chart.Legends.Add("Key");
    chart.Titles.Add("Head").Text = "Sales & more";
    return chart;
  }

  private static string Save(Chart chart) {
    using var writer = new StringWriter();
    chart.Serializer.Save(writer);
    return writer.ToString();
  }

  private static Chart Load(string xml, Action<ChartSerializer>? setUp = null, Chart? into = null) {
    var chart = into ?? new Chart();
    setUp?.Invoke(chart.Serializer);
    chart.Serializer.Load(new StringReader(xml));
    return chart;
  }

  [Test]
  public void Given_AChart_When_SavedAndLoaded_Then_ItIsTheSame() {
    var chart = Sample();
    using var stream = new MemoryStream();

    chart.Serializer.Save(stream);
    Assert.That(stream.Position, Is.Zero, "ready to be loaded");
    var copy = new Chart();
    copy.Series.Add("Old");
    copy.Serializer.Load(stream);

    Assert.That(Save(copy), Is.EqualTo(Save(chart)));
    var sales = copy.Series.Single();
    Assert.Multiple(() => {
      Assert.That(copy.ColorPalette, Is.EqualTo(ChartColorPalette.Fire));
      Assert.That(copy.BackColor, Is.EqualTo(Color.White));
      Assert.That(copy.ChartAreas["Main"].BackColor, Is.EqualTo(Color.FromArgb(64, 165, 191, 228)));
      Assert.That(copy.ChartAreas["Main"].XAxis.Title, Is.EqualTo("Month"));
      Assert.That(copy.ChartAreas["Main"].YAxis.MajorGrid.LineColor, Is.EqualTo(Color.Red));
      Assert.That((sales.Name, sales.ChartType, sales.Color), Is.EqualTo(("Sales", ChartType.Line, Color.Navy)));
      Assert.That(sales.Font, Is.EqualTo(new Font("Arial", 10.5f, FontStyle.Bold | FontStyle.Italic)));
      Assert.That((sales.LineWidth, sales.MarkerStyle, sales.MarkerSize), Is.EqualTo((2, ChartMarkerStyle.Circle, 6)), "what differs from DataVisualization is said");
      Assert.That(sales.Points[0].YValues, Is.EqualTo(new[] { 2.5 }));
      Assert.That((sales.Points[1].XValue, sales.Points[1].AxisLabel, sales.Points[1].BorderWidth), Is.EqualTo((2d, "Feb", 3)));
      Assert.That(sales.Points[1].YValues, Is.EqualTo(new[] { 3d, 4d }));
      Assert.That(copy.Titles["Head"].Text, Is.EqualTo("Sales & more"));
    });
  }

  [Test]
  public void Given_AFileOfDataVisualization_When_Loaded_Then_ItsNamesValuesAndDefaultsAreUnderstood() {
    var chart = Load("""
      <Chart Palette="Pastel" BorderlineColor="Red" BorderlineDashStyle="Dash" AntiAliasing="Text" Size="412, 296">
        <Series>
          <Series Name="Default" ChartType="Point" YValuesPerPoint="4" MarkerStyle="Star6" ShadowOffset="2" BorderColor="180, 26, 59, 105" CustomProperties="PointWidth=0.5" ChartArea="Default">
            <Points><DataPoint YValues="1,2,3,4" /><DataPoint XValue="3" YValues="2.5" IsEmpty="True" /></Points>
          </Series>
        </Series>
        <Legends><Legend Name="Default" Docking="Bottom" DockedToChartArea="NotSet" LegendItemOrder="SameAsSeriesOrder" BorderColor="Red"><Position Y="85" Height="12" Width="80" X="8" Auto="False" /></Legend></Legends>
        <Titles><Title Name="T" Text="x" Font="Trebuchet MS, 14.25pt, style=Bold, Italic" /></Titles>
        <Annotations><CalloutAnnotation Name="C" Text="Here" AnchorDataPointName="Default\r0" /><LineAnnotation Name="L" IsInfinitive="True" /></Annotations>
        <ChartAreas>
          <ChartArea Name="Default" BorderDashStyle="Solid">
            <AxisY IsLogarithmic="True" Interval="Auto" Maximum="Auto"><LabelStyle Font="Verdana, 11px" Interval="NotSet" /><MajorGrid Enabled="False" /></AxisY>
            <Area3DStyle Rotation="10" Perspective="10" Inclination="15" IsRightAngleAxes="False" WallWidth="0" IsClustered="False" />
          </ChartArea>
        </ChartAreas>
        <BorderSkin SkinStyle="Emboss" />
      </Chart>
      """);

    var series = chart.Series["Default"];
    var area = chart.ChartAreas["Default"];
    var legend = chart.Legends["Default"];
    Assert.Multiple(() => {
      Assert.That((chart.ColorPalette, chart.BorderlineWidth, chart.BorderlineDashStyle), Is.EqualTo((ChartColorPalette.Pastel, 1, ChartLineStyle.Dash)), "a dashed line is one pixel wide");
      Assert.That((chart.Size, chart.ShowLegend), Is.EqualTo((new Size(412, 296), false)));
      Assert.That((series.ChartType, series.MarkerStyle, series.MarkerSize, series.LineWidth), Is.EqualTo((ChartType.Scatter, ChartMarkerStyle.Star, 5, 1)));
      Assert.That((series.ShadowOffset, series.Options.PointWidth, series.BorderColor), Is.EqualTo((2, 0.5, Color.FromArgb(180, 26, 59, 105))));
      Assert.That(series.Points[0].YValues, Is.EqualTo(new[] { 1d, 2, 3, 4 }));
      Assert.That((series.Points[1].XValue, series.Points[1].IsEmpty), Is.EqualTo((3d, true)));
      Assert.That((legend.Position, legend.DockedToChartArea, legend.Alignment, legend.BorderWidth), Is.EqualTo((ChartDocking.Bottom, "", ChartAlignment.Near, 1)));
      Assert.That(legend.LegendItemOrder, Is.EqualTo(LegendItemOrder.ReversedSeriesOrder), "DataVisualization has the two the other way round");
      Assert.That((legend.ElementPosition.Auto, legend.ElementPosition.ToRectangleF()), Is.EqualTo((false, new RectangleF(8, 85, 80, 12))));
      Assert.That(chart.Titles[0].Font, Is.EqualTo(new Font("Trebuchet MS", 14.25f, FontStyle.Bold | FontStyle.Italic)));
      Assert.That((area.BorderWidth, area.XAxis.MajorGrid.Enabled, area.YAxis.MajorGrid.Enabled), Is.EqualTo((1, true, false)));
      Assert.That((area.YAxis.ScaleType, area.YAxis.Interval, area.YAxis.Maximum), Is.EqualTo((ChartScaleType.Logarithmic, 0d, double.NaN)));
      Assert.That((area.YAxis.LabelStyle.Font, area.YAxis.LabelStyle.Interval), Is.EqualTo((new Font("Verdana", 8.25f), 0d)));
      Assert.That((area.Area3DStyle.Rotation, area.Area3DStyle.Perspective, area.Area3DStyle.WallWidth), Is.EqualTo((10, 10, 0)));
      Assert.That(chart.BorderSkin.SkinStyle, Is.EqualTo(ChartBorderSkinStyle.Emboss));
      Assert.That(chart.Annotations["C"], Is.TypeOf<CalloutAnnotation>());
      Assert.That(((LineAnnotation)chart.Annotations["L"]).IsInfinite, Is.True);
    });
  }

  private const string TemplateFile = """
    <Chart Palette="Fire" BackColor="211, 223, 240" BackGradientStyle="TopBottom" BorderColor="26, 59, 105" BorderWidth="2" BorderDashStyle="Solid" Mystery="1">
      <series><series _Template_="All" BorderColor="180, 26, 59, 105" ChartType="Pie"></series></series>
      <chartareas><ChartArea _Template_="All" BackColor="Red"><axisy LineColor="Lime"><LabelStyle Font="Trebuchet MS, 8.25pt, style=Bold" /></axisy></ChartArea></chartareas>
      <titles><Title _Template_="0" ForeColor="Red" /><Title _Template_="1" ForeColor="Lime" /></titles>
      <borderskin SkinStyle="Emboss" PageColor="White" />
    </Chart>
    """;

  [Test]
  public void Given_ATemplate_When_Loaded_Then_EveryElementTakesItsLookAndTheDataStay() {
    var chart = Sample();
    chart.Series.Add("Costs").ChartType = ChartType.Bar;
    chart.Titles.Add("Second");
    chart.Titles.Add("Third");

    chart.Serializer.IsResetWhenLoading = false;
    chart.LoadTemplate(new MemoryStream(System.Text.Encoding.UTF8.GetBytes(TemplateFile)));

    var border = Color.FromArgb(180, 26, 59, 105);
    Assert.Multiple(() => {
      Assert.That(chart.Series.Select(static s => (s.Name, s.ChartType, s.BorderColor)), Is.EqualTo(new[] { ("Sales", (ChartType?)ChartType.Line, border), ("Costs", ChartType.Bar, border) }));
      Assert.That(chart.Series["Sales"].Points, Has.Count.EqualTo(2));
      Assert.That((chart.ChartAreas["Main"].BackColor, chart.ChartAreas["Main"].YAxis.LineColor, chart.ChartAreas["Main"].XAxis.Title), Is.EqualTo((Color.Red, Color.Lime, "Month")));
      Assert.That(chart.ChartAreas["Main"].YAxis.LabelStyle.Font, Is.EqualTo(new Font("Trebuchet MS", 8.25f, FontStyle.Bold)));
      Assert.That(chart.Titles.Select(static t => t.ForeColor), Is.EqualTo(new[] { Color.Red, Color.Lime, Color.Red }), "in turn");
      Assert.That((chart.BackColor, chart.BorderlineColor, chart.BorderlineWidth), Is.EqualTo((Color.FromArgb(211, 223, 240), Color.FromArgb(26, 59, 105), 2)));
      Assert.That((chart.BorderSkin.SkinStyle, chart.ColorPalette), Is.EqualTo((ChartBorderSkinStyle.Emboss, ChartColorPalette.Fire)));
      Assert.That((chart.Serializer.SerializableContent, chart.Serializer.IsTemplateMode, chart.Serializer.IsUnknownAttributeIgnored), Is.EqualTo(("", false, false)), "the settings are back");
    });
  }

  [Test]
  public void Given_AppearanceOnly_When_Reset_Then_TheLookIsPlainAndTheDataStay() {
    var chart = Sample();

    chart.Serializer.Content = ChartSerializationContents.Appearance;
    chart.Serializer.Reset();

    Assert.Multiple(() => {
      Assert.That(chart.Series.Single().Points, Has.Count.EqualTo(2));
      Assert.That((chart.Series[0].Name, chart.Series[0].ChartType, chart.Series[0].Color, chart.Series[0].Font), Is.EqualTo(("Sales", ChartType.Line, Color.Empty, default(Font?))));
      Assert.That((chart.ChartAreas[0].BackColor, chart.ChartAreas[0].XAxis.Title, chart.ChartAreas[0].YAxis.MajorGrid.LineColor), Is.EqualTo((Color.Empty, "Month", Color.Empty)));
      Assert.That((chart.ColorPalette, chart.Titles[0].Text), Is.EqualTo((ChartColorPalette.BrightPastel, "Sales & more")));
    });
  }

  [Test]
  public void Given_DataOnly_When_Saved_Then_OnlyTheSeriesAndTheirPointsAreWritten() {
    var chart = Sample();
    chart.Serializer.Content = ChartSerializationContents.Data;

    var root = XElement.Parse(Save(chart));

    Assert.Multiple(() => {
      Assert.That(root.Attributes(), Is.Empty);
      Assert.That(root.Elements().Select(static e => e.Name.LocalName), Is.EqualTo(new[] { "Series" }));
      Assert.That(root.Descendants("DataPoint").Select(static p => string.Join(" ", p.Attributes())), Is.EqualTo(new[] { "XValue=\"1\" YValues=\"2.5\"", "XValue=\"2\" YValues=\"3,4\" AxisLabel=\"Feb\"" }));
      Assert.That(root.Descendants("Series").Last().Attributes().Select(static a => a.Name.LocalName), Is.EqualTo(new[] { "Name" }));
    });
  }

  [Test]
  public void Given_ContentLists_When_Saved_Then_TheMoreExactEntryWins() {
    var chart = Sample();
    chart.Size = new(500, 300);
    chart.Serializer.SerializableContent = "*.*";
    chart.Serializer.NonSerializableContent = "*.Size, Series.*Style, Chart.Titles";

    var root = XElement.Parse(Save(chart));

    Assert.Multiple(() => {
      Assert.That(root.Attribute("Size"), Is.Null);
      Assert.That(root.Element("Titles"), Is.Null);
      Assert.That(root.Element("Series")!.Element("Series")!.Attributes().Select(static a => a.Name.LocalName), Has.Member("Color").And.No.Member("MarkerStyle"));
      Assert.That(() => chart.Serializer.SerializableContent = "Series", Throws.ArgumentException);
      Assert.That(chart.Serializer.SerializableContent, Is.EqualTo("*.*"));
    });
  }

  [Test]
  public void Given_ElementsOfTheSameName_When_LoadedWithoutReset_Then_TheyAreKeptAndSet() {
    var chart = Sample();
    var sales = chart.Series["Sales"];

    Load("""<Chart><Series><Series Name="Costs" /><Series Name="Sales" Color="Red" /></Series></Chart>""", static s => s.IsResetWhenLoading = false, chart);

    Assert.That(chart.Series, Has.Count.EqualTo(2));
    Assert.That(chart.Series["Sales"], Is.SameAs(sales));
    Assert.That((sales.Color, sales.Points.Count, sales.ChartType), Is.EqualTo((Color.Red, 2, ChartType.Line)));
  }

  // SeriesChartType of DataVisualization, every member; the fast ones are written as what they are drawn as.
  [TestCase("Point", ChartType.Scatter)]
  [TestCase("FastPoint", ChartType.Scatter, "Point")]
  [TestCase("Bubble", ChartType.Bubble)]
  [TestCase("Line", ChartType.Line)]
  [TestCase("Spline", ChartType.Spline)]
  [TestCase("StepLine", ChartType.Step)]
  [TestCase("FastLine", ChartType.Line, "Line")]
  [TestCase("Bar", ChartType.Bar)]
  [TestCase("StackedBar", ChartType.StackedBar)]
  [TestCase("StackedBar100", ChartType.StackedBar100)]
  [TestCase("Column", ChartType.Column)]
  [TestCase("StackedColumn", ChartType.StackedColumn)]
  [TestCase("StackedColumn100", ChartType.StackedColumn100)]
  [TestCase("Area", ChartType.Area)]
  [TestCase("SplineArea", ChartType.SplineArea)]
  [TestCase("StackedArea", ChartType.StackedArea)]
  [TestCase("StackedArea100", ChartType.StackedArea100)]
  [TestCase("Pie", ChartType.Pie)]
  [TestCase("Doughnut", ChartType.Donut)]
  [TestCase("Stock", ChartType.OHLC)]
  [TestCase("Candlestick", ChartType.Candlestick)]
  [TestCase("Range", ChartType.RangeArea)]
  [TestCase("SplineRange", ChartType.SplineRange)]
  [TestCase("RangeBar", ChartType.RangeBar)]
  [TestCase("RangeColumn", ChartType.RangeColumn)]
  [TestCase("Radar", ChartType.Radar)]
  [TestCase("Polar", ChartType.Polar)]
  [TestCase("ErrorBar", ChartType.ErrorBar)]
  [TestCase("BoxPlot", ChartType.BoxPlot)]
  [TestCase("Renko", ChartType.Renko)]
  [TestCase("ThreeLineBreak", ChartType.ThreeLineBreak)]
  [TestCase("Kagi", ChartType.Kagi)]
  [TestCase("PointAndFigure", ChartType.PointFigure)]
  [TestCase("Funnel", ChartType.Funnel)]
  [TestCase("Pyramid", ChartType.Pyramid)]
  public void Given_AnyTypeOfDataVisualization_When_LoadedAndSaved_Then_ItKeepsItsTypeAndName(string name, ChartType type, string? written = null) {
    var chart = Load($"""<Chart><Series><Series Name="S" ChartType="{name}" /></Series></Chart>""");

    Assert.That(chart.Series["S"].ChartType, Is.EqualTo(type));
    Assert.That(Save(chart), type == ChartType.Column ? Does.Not.Contain("ChartType") : Does.Contain($"ChartType=\"{written ?? name}\""), "columns are the default, which a file leaves out");
    Assert.That(Load(Save(chart)).Series["S"].ChartType, Is.EqualTo(type));
  }

  [Test]
  public void Given_AFileWithSettingsOfErrorBars_When_Loaded_Then_TheyAreTheOptionsOfTheSeries() {
    var options = Load("""
      <Chart><Series>
        <Series Name="S" ChartType="Column" />
        <Series Name="E" ChartType="ErrorBar" CustomProperties="ErrorBarSeries=S:Y1, ErrorBarType=StandardError(2), ErrorBarStyle=UpperError" />
      </Series></Chart>
      """).Series["E"].Options;

    Assert.That((options.ErrorBarSeries, options.ErrorBarType, options.ErrorBarAmount, options.ErrorBarStyle),
      Is.EqualTo(("S:Y1", (ChartErrorBarType?)ChartErrorBarType.StandardError, 2d, ChartErrorBarStyle.UpperError)));
  }

  [TestCase("""<Chart Mystery="1" />""", "Chart.Mystery")]
  [TestCase("""<Chart><Mystery /></Chart>""", "Chart.Mystery")]
  [TestCase("""<Chart Palette="Mystery" />""", "Chart.Palette")]
  [TestCase("""<Chart><Series><Series ChartType="Line" BorderWidth="wide" /></Series></Chart>""", "Series.BorderWidth")]
  public void Given_SomethingUnknown_When_Loaded_Then_ItFailsUnlessThatIsIgnored(string xml, string what) {
    Assert.That(() => Load(xml), Throws.InvalidOperationException.With.Message.Contains(what));
    Assert.That(() => Load(xml, static s => s.IsUnknownAttributeIgnored = true), Throws.Nothing);
    Assert.That(() => new Chart().LoadTemplate(new MemoryStream("no xml"u8.ToArray())), Throws.InvalidOperationException);
  }

  [Test]
  public void Given_AChartSetUpWithoutAreas_When_SavedAndLoaded_Then_ItsAxesAreThere() {
    var chart = new Chart();
    chart.YAxis.Title = "Euro";
    chart.AddSeries("Sales", (0, 1));

    var copy = Load(Save(chart));

    Assert.That((copy.YAxis.Title, copy.ShowLegend, copy.Series[0].ChartType), Is.EqualTo(("Euro", true, ChartType.Line)));
  }

  [Test]
  public void Given_PointsOfTheirOwnKind_When_SavedAndLoaded_Then_TheyKeepWhatTheyAre() {
    var chart = new Chart();
    var points = chart.Series.Add("S").Points;
    points.AddRange([
      new ChartNode("a", "Root", 3, "p"), new ChartCell(2, 3, 4) { RowLabel = "r" }, new MapRegion("m", 1, new(1, 2), new(3.5f, 4), new(5, 6)),
      new GanttTask("t", "Task", new(2024, 1, 2), new(2024, 1, 5), "a,b", "c") { Progress = 0.5 }, new TimelineEvent(new(2024, 3, 4), "e", "why"),
      new ChartLink("x", "y", 2), new SetOverlap(5, "A", "B"), new SampledPoint("s", [3, 1, 2]), new ChartTotal("sum"),
    ]);

    var copy = Load(Save(chart)).Series[0].Points;

    Assert.That(copy.Select(static p => p.GetType()), Is.EqualTo(points.Select(static p => p.GetType())));
    Assert.Multiple(() => {
      Assert.That((((ChartNode)copy[0]).Id, ((ChartNode)copy[0]).ParentId), Is.EqualTo(("a", "p")));
      Assert.That((((ChartCell)copy[1]).Row, ((ChartCell)copy[1]).Column, ((ChartCell)copy[1]).RowLabel), Is.EqualTo((2, 3, "r")));
      Assert.That(((MapRegion)copy[2]).Outline, Is.EqualTo(((MapRegion)points[2]).Outline));
      Assert.That((((GanttTask)copy[3]).Start, ((GanttTask)copy[3]).End, ((GanttTask)copy[3]).Progress), Is.EqualTo((new DateTime(2024, 1, 2), new DateTime(2024, 1, 5), 0.5)));
      Assert.That(((GanttTask)copy[3]).Dependencies, Is.EqualTo(new[] { "a,b", "c" }));
      Assert.That((((TimelineEvent)copy[4]).Date, ((TimelineEvent)copy[4]).Description), Is.EqualTo((new DateTime(2024, 3, 4), "why")));
      Assert.That((((ChartLink)copy[5]).Source, ((ChartLink)copy[5]).Target), Is.EqualTo(("x", "y")));
      Assert.That(((SetOverlap)copy[6]).Sets, Is.EqualTo(new[] { "A", "B" }));
      Assert.That(((SampledPoint)copy[7]).Samples, Is.EqualTo(new[] { 1d, 2, 3 }));
    });
  }

  [Test]
  public void Given_AnImageByName_When_SavedAndLoaded_Then_ItsPixelsAreThere() {
    var chart = new Chart();
    var form = new Form();
    form.Controls.Add(chart);
    Application.Run(form, new HeadlessBackend());
    int[] pixels = [unchecked((int)0xFFFF0000), 0x40000000 | 0x0000FF, 0, -1];
    chart.Images.Add(new NamedImage("Logo", new HeadlessImage(2, 2, pixels)));
    var xml = Save(chart);

    Load(xml, null, chart);

    var copy = new int[4];
    Assert.That(chart.Images["Logo"].Image!.TryCopyPixels(copy), Is.True);
    Assert.That(copy, Is.EqualTo(pixels));
  }

  [Test]
  public void Given_AnOwnDocument_When_SavedInto_Then_TheChartIsAnElementOfIt() {
    var text = new StringWriter();
    using (var writer = XmlWriter.Create(text)) {
      writer.WriteStartElement("Report");
      Sample().Serializer.Save(writer);
      writer.WriteEndElement();
    }

    using var reader = XmlReader.Create(new StringReader(text.ToString()));
    reader.ReadToFollowing("Chart");
    var copy = new Chart();
    copy.Serializer.Load(reader);
    Assert.That(copy.Series["Sales"].Points, Has.Count.EqualTo(2));
  }

  [Test]
  public void Given_AChartNeverSaved_When_Saved_Then_NothingIsCreatedInIt() {
    var chart = Sample();

    Save(chart);

    var area = chart.ChartAreas[0];
    Assert.That((area.SecondX, area.X, area.Style3D, area.OuterPlace, area.XAxis.View, area.XAxis.Bar, area.XAxis.MajorMark, area.XAxis.Breaks, area.XAxis.Strips), Is.EqualTo(
      (default(ChartAxis), default(ChartCursor), default(ChartArea3DStyle), default(ChartElementPosition), default(ChartScaleView), default(ChartScrollBar), default(ChartTickMark), default(ChartScaleBreakStyle), default(ChartStripLineCollection))));
    Assert.That((chart.OwnSkin, chart.OwnImages, chart.OwnNotes, chart.Series[0].Points[0].Look), Is.EqualTo((default(ChartBorderSkin), default(NamedImageCollection), default(ChartNamedElementCollection<ChartAnnotation>), default(ChartLook))));
  }

  /// <summary>What a type has but its file does not: shorthands, names for something else in the file, and what only holds while the application runs.</summary>
  private static readonly Dictionary<Type, string[]> _notInFile = new() {
    [typeof(Chart)] = ["ColorPalette=Palette", "CustomColors=PaletteCustomColors", "SelectedPoints", "XAxis", "YAxis", "X2Axis", "Y2Axis", "DefaultArea", "DefaultLegend"],
    [typeof(ChartArea)] = ["XAxis=AxisX", "YAxis=AxisY", "X2Axis=AxisX2", "Y2Axis=AxisY2"],
    [typeof(ChartAxis)] = ["TitleColor=TitleForeColor", "Inverted=IsReversed", "Visible"],
    [typeof(ChartStripLine)] = ["Alignment=TextAlignment", "LineAlignment=TextLineAlignment"],
    [typeof(ChartSeries)] = ["Visible=Enabled", "LineWidth=BorderWidth", "LineStyle=BorderDashStyle"],
    [typeof(ChartPoint)] = ["X=XValue", "Y=YValues"],
    [typeof(ChartCell)] = ["Column=XValue"],
    [typeof(GanttTask)] = ["Start=XValue", "End=YValues"],
    [typeof(TimelineEvent)] = ["Date=XValue"],
    [typeof(ChartLegend)] = ["Position=Docking", "ElementPosition=Position", "TextColor=ForeColor", "BackgroundColor=BackColor", "Visible=Enabled", "AutoFitMaxFontSize"],
    [typeof(LegendItem)] = ["Text=Name", "SymbolType=ImageStyle", "Visible=Enabled", "Series"],
    [typeof(ChartSurfaceElement)] = ["BorderDashStyle=LineDashStyle"],
    [typeof(ChartAnnotation)] = ["AnchorDataPoint=AnchorDataPointName", "AxisX=AxisXName", "AxisY=YAxisName", "AxisYName=YAxisName", "AnnotationGroup"],
    [typeof(ChartScrollBar)] = ["Axis", "ChartArea"],
    [typeof(LineAnnotation)] = ["IsInfinite=IsInfinitive"],
    [typeof(PolylineAnnotation)] = ["PathPoints=GraphicsPathPoints"],
  };

  /// <summary>A setting added to a chart element without its line in the tables would silently be lost with every saved chart.</summary>
  [Test]
  public void Given_EverySettingOfEveryElement_When_LookedUp_Then_TheFileHasIt() {
    var seen = new HashSet<ChartSchema>();
    var missing = new List<string>();
    Check(ChartSchemas.Chart);
    Assert.That(seen, Has.Count.GreaterThan(40));
    Assert.That(missing, Is.Empty);

    void Check(ChartSchema schema) {
      if (!seen.Add(schema))
        return;

      for (var type = schema.Type; type is not null && type != typeof(ChartElement) && type != typeof(OwnerDrawnControl); type = type.BaseType)
        foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)) {
          var isList = property.PropertyType != typeof(string) && !property.PropertyType.IsArray && typeof(IEnumerable).IsAssignableFrom(property.PropertyType);
          if (property.GetIndexParameters().Length > 0 || property.GetSetMethod() is null && !isList && !typeof(ChartElement).IsAssignableFrom(property.PropertyType))
            continue;

          var other = _notInFile.GetValueOrDefault(type)?.FirstOrDefault(n => n.Split('=')[0] == property.Name);
          if (!Knows(schema, property.Name) && (other is null || other.Split('=') is [_, var name] && !Knows(schema, name)))
            missing.Add($"{type.Name}.{property.Name}");
        }

      foreach (var part in schema.Parts)
        foreach (var inner in part is ChartListPart list ? list.Kinds : [((ChartInnerPart)part).Schema])
          Check(inner);
    }

    static bool Knows(ChartSchema schema, string name) => schema.Field(name) is not null || schema.Part(name) is not null;
  }

  /// <summary>Every setting survives on its own: a value other than the default is written, read back and written the same.</summary>
  [Test]
  public void Given_EveryFieldOfEveryElement_When_ChangedAndRead_Then_ItIsWhatWasWritten() {
    var seen = new HashSet<ChartSchema>();
    var wrong = new List<string>();
    var checkedFields = 0;
    Check(ChartSchemas.Chart);
    Assert.That(checkedFields, Is.GreaterThan(500));
    Assert.That(wrong, Is.Empty);

    void Check(ChartSchema schema) {
      if (!seen.Add(schema))
        return;

      foreach (var field in schema.Fields) {
        var standard = field.Get(schema.Create());
        string? changed = null;
        foreach (var text in (string[])["7", "False", "True", "Red", "Arial, 9pt, style=Bold", "21, 43", "1, 2, 3, 4", "3,4", "1,2;3,4", "Days", "Dash", "TopLeft", "Left", "Star5", "Column", "Table", "Top", "Far", "Vertical", "Wave"]) {
          var one = schema.Create();
          try {
            field.Set(one, text);
          } catch (Exception e) when (e is FormatException or ArgumentException) {
            continue;
          }

          var now = field.Get(one);
          if (now is null || now == standard)
            continue;

          changed = now;
          var copy = schema.Create();
          field.Set(copy, now);
          if (field.Get(copy) != now)
            wrong.Add($"{schema.Name}.{field.Name}: {now} became {field.Get(copy)}");
          field.Set(copy, standard);
          if (field.Get(copy) != standard)
            wrong.Add($"{schema.Name}.{field.Name}: {standard} is not restored but {field.Get(copy)}");
          break;
        }

        if (changed is not null)
          ++checkedFields;
      }

      foreach (var part in schema.Parts)
        foreach (var inner in part is ChartListPart list ? list.Kinds : [((ChartInnerPart)part).Schema])
          Check(inner);
    }
  }
}
