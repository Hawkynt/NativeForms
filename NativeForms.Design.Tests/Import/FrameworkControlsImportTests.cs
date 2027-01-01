using System.Drawing;
using System.Reflection;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Charting;
using Hawkynt.NativeForms.Charting.WinForms;
using Hawkynt.NativeForms.Diagrams;
using Hawkynt.NativeForms.Tests.Fakes;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#557, docs/PRD.md §17: SimpleChart, AdvancedChart and DiagramControl of FrameworkExtensions become the toolkit's Chart and DiagramControl.</summary>
[TestFixture]
[NonParallelizable]
internal sealed class FrameworkControlsImportTests : ImportFixture {
  [SetUp]
  public void Register() => BackendRegistry.Register(new HeadlessBackend());

  [TearDown]
  public void Reset() {
    while (Application.OpenForms.Count > 0)
      Application.OpenForms[0]!.Close();
    BackendRegistry.Clear();
    ChartRenderers.Unregister(ChartType.Bar);
  }

  private const string Reference = """<PackageReference Include="FrameworkExtensions.System.Windows.Forms" Version="1.0.0.420" />""";

  private static string Project(string items = Reference, string output = "WinExe") => $"""
    <Project Sdk="Microsoft.NET.Sdk">
      <PropertyGroup><OutputType>{output}</OutputType><TargetFramework>net48</TargetFramework><UseWindowsForms>true</UseWindowsForms></PropertyGroup>
      <ItemGroup>{items}</ItemGroup>
    </Project>
    """;

  private static WinFormsConversionResult Convert(params (string File, string Code)[] files)
    => WinFormsConverter.Convert(files.ToDictionary(static f => f.File, static f => f.Code), referenceDirectory: WinFormsReference.Instance.Folder);

  private static IEnumerable<MigrationItem> Open(MigrationReport report) => report.Items.Where(static i => i.Outcome is MigrationOutcome.NeedsAttention or MigrationOutcome.Fallback);

  private static string All(WinFormsConversionResult result) => string.Join("\n", result.Files.Values);

  /// <summary>Loads the converted form, shows it and paints its canvases.</summary>
  private static (Form Form, string[][] Painted) Show(WinFormsConversionResult result) {
    var form = WinFormsTierTests.Run(result.Files);
    var backend = new HeadlessBackend();
    Application.Run(form, backend);
    return (form, [.. backend.Created.OfType<HeadlessCanvasPeer>().Select(static c => c.RaisePaint().Operations.ToArray())]);
  }

  /// <summary>What <c>Run()</c> of a converted type returns.</summary>
  private static object? Run(WinFormsConversionResult result, string type) {
    var tool = WinFormsTierTests.Create(result.Files, type);
    return tool.GetType().GetMethod("Run")!.Invoke(tool, null);
  }

  private static string Hex(Color color) => $"{color.R:X2}{color.G:X2}{color.B:X2}";

  private const string Designer = """
    namespace Store {
      partial class Shop {
        private System.ComponentModel.IContainer components = null;
        private void InitializeComponent() {
          this.simple = new System.Windows.Forms.SimpleChart();
          this.advanced = new System.Windows.Forms.Charting.AdvancedChart();
          this.diagram = new System.Windows.Forms.Charting.Diagrams.DiagramControl();
          this.SuspendLayout();
          //
          // simple
          //
          this.simple.ChartType = System.Windows.Forms.ChartType.Bar;
          this.simple.LegendPosition = System.Windows.Forms.LegendPosition.Bottom;
          this.simple.Location = new System.Drawing.Point(8, 8);
          this.simple.Name = "simple";
          this.simple.TabIndex = 0;
          this.simple.Title = "Revenue";
          this.simple.DataPointClicked += new System.EventHandler<System.Windows.Forms.ChartDataPointEventArgs>(this.simple_DataPointClicked);
          //
          // advanced
          //
          this.advanced.ChartType = System.Windows.Forms.Charting.AdvancedChartType.Spline;
          this.advanced.EnableZoom = true;
          this.advanced.Location = new System.Drawing.Point(8, 316);
          this.advanced.Name = "advanced";
          this.advanced.Size = new System.Drawing.Size(420, 260);
          this.advanced.Title = "Load";
          this.advanced.TitleFont = new System.Drawing.Font("Segoe UI", 14F, System.Drawing.FontStyle.Bold);
          //
          // diagram
          //
          this.diagram.DiagramType = System.Windows.Forms.Charting.Diagrams.DiagramType.Network;
          this.diagram.Dock = System.Windows.Forms.DockStyle.Right;
          this.diagram.Name = "diagram";
          this.diagram.Size = new System.Drawing.Size(300, 600);
          this.diagram.Title = "Order";
          //
          // Shop
          //
          this.ClientSize = new System.Drawing.Size(760, 600);
          this.Controls.Add(this.simple);
          this.Controls.Add(this.advanced);
          this.Controls.Add(this.diagram);
          this.Name = "Shop";
          this.ResumeLayout(false);
        }

        private System.Windows.Forms.SimpleChart simple;
        private System.Windows.Forms.Charting.AdvancedChart advanced;
        private System.Windows.Forms.Charting.Diagrams.DiagramControl diagram;
      }
    }
    """;

  private const string Code = """
    using System;
    using System.Drawing;
    using System.Drawing.Imaging;
    using System.Linq;
    using System.Windows.Forms;
    using System.Windows.Forms.Charting;
    using System.Windows.Forms.Charting.Diagrams;
    namespace Store {
      public partial class Shop : Form {
        public string Clicked;
        public Shop() {
          InitializeComponent();
          var sales = simple.AddSeries("Sales");
          sales.Color = Color.Teal;
          sales.AddPoint(1, 40, "Jan");
          sales.AddPoint(2, 55, "Feb");
          var load = advanced.AddSeries("CPU", AdvancedChartType.Area);
          load.AddPoint(0, 10);
          load.AddPoint(1, 30);
          load.Points.RemoveAll(p => p.Y > 100);
          diagram.Nodes.Add(new DiagramNode("in", "Received") { Shape = DiagramNodeShape.Ellipse });
          diagram.Nodes.Add(new DiagramNode("out", "Shipped"));
          diagram.Edges.Add(new DiagramEdge("in", "out", 1, true));
          diagram.NodeClicked += (s, e) => Clicked = e.Node.Label;
        }

        private void simple_DataPointClicked(object sender, ChartDataPointEventArgs e) {
          Clicked = e.DataPoint.Label;
        }

        public Bitmap Picture() => advanced.ToImage(300, 200);
        public void Save(string file) => diagram.SaveAsImage(file, ImageFormat.Png);
      }
    }
    """;

  [Test]
  public void Given_AFormWithAllThreeControls_When_Converted_Then_ItCompilesAndDraws() {
    var result = Convert(("Shop.Designer.cs", Designer), ("Shop.cs", Code));
    var (designer, code) = (result.Files["Shop.Designer.cs"], result.Files["Shop.cs"]);
    var document = DesignDocument.Parse(designer);
    var (form, painted) = Show(result);
    var simple = WinFormsTierTests.Field<Chart>(form, "simple");
    var advanced = WinFormsTierTests.Field<Chart>(form, "advanced");
    var diagram = WinFormsTierTests.Field<DiagramControl>(form, "diagram");
    using var picture = (IDisposable)form.GetType().GetMethod("Picture")!.Invoke(form, [])!;

    Assert.Multiple(() => {
      Assert.That(Open(result.Report), Is.Empty, string.Join("\n", Open(result.Report)));
      Assert.That(designer + code, Does.Not.Contain("WINFORMS_ORIGINAL").And.Not.Contain("System.Windows.Forms"));
      Assert.That(document.Diagnostics, Is.Empty, designer);
      Assert.That(document.Write(), Is.EqualTo(designer), "the designer reads and writes it back unchanged");
      Assert.That((simple.ChartType, simple.Title, simple.LegendPosition, simple.Size), Is.EqualTo((ChartType.Bar, "Revenue", ChartDocking.Bottom, new Size(400, 300))));
      Assert.That((advanced.ChartType, advanced.EnableZoom, advanced.TitleFont?.SizeInPoints), Is.EqualTo((ChartType.Spline, true, 14f)));
      Assert.That((diagram.DiagramType, diagram.Nodes.Count, diagram.Edges[0].Directed), Is.EqualTo((DiagramType.Network, 2, true)));
      Assert.That(painted, Has.Length.EqualTo(3));
      Assert.That(painted[0], Has.Some.Contains("\"Revenue\"").And.Some.Contains("\"Sales\"").And.Some.Contains(Hex(Color.Teal)));
      Assert.That(painted[1], Has.Some.Contains("\"Load\"").And.Some.Contains("\"CPU\""));
      Assert.That(painted[2], Has.Some.Contains("\"Order\"").And.Some.Contains("\"Received\"").And.Some.Contains("\"Shipped\""));
      Assert.That(picture.GetType().GetProperty("Width")!.GetValue(picture), Is.EqualTo(300));
    });
  }

  /// <summary>Every public name of the original, used the way an application can use it.</summary>
  [Test]
  public void Given_EveryMemberOfTheOriginal_When_Converted_Then_ItCompiles() {
    var files = FrameworkControlsUsage.Create(FrameworkControls.Api, WinFormsReference.Instance.WinForms.References);
    var result = WinFormsConverter.Convert(files, referenceDirectory: WinFormsReference.Instance.Folder);

    WinFormsConversionTests.Compile(result.Files);
    var guarded = result.Files.Where(static f => f.Value.Contains("WINFORMS_ORIGINAL", StringComparison.Ordinal)).Select(static f => f.Key);
    var open = Open(result.Report).Where(static i => !i.Detail.StartsWith("A case went", StringComparison.Ordinal));
    Assert.Multiple(() => {
      Assert.That(guarded, Is.Empty, string.Join("\n", result.Files.Where(static f => f.Value.Contains("WINFORMS_ORIGINAL", StringComparison.Ordinal)).Select(static f => f.Value)));
      Assert.That(open, Is.Empty, string.Join("\n", open));
      Assert.That(All(result), Does.Not.Contain("System.Windows.Forms.Charting"));
    });
  }

  [TestCase("var chart = new SimpleChart();", "Charting,Charting.WinForms")]
  [TestCase("var chart = new System.Windows.Forms.Charting.AdvancedChart();", "Charting,Charting.WinForms")]
  [TestCase("var diagram = new System.Windows.Forms.Charting.Diagrams.DiagramControl();", "Diagrams")]
  [TestCase("var renderer = System.Windows.Forms.Charting.Diagrams.DiagramControl.GetRenderer(System.Windows.Forms.Charting.Diagrams.DiagramType.Tree);", "Diagrams,Diagrams.WinForms")]
  [TestCase("var label = new Label();", "")]
  public async Task Given_WhatAProjectUses_When_Imported_Then_ItGetsThosePackagesOnly(string statement, string packages) {
    this.Write("Store.csproj", Project());
    this.Write("Tool.cs", $$"""
      using System.Windows.Forms;
      namespace Store { class Tool { void Make() { {{statement}} } } }
      """);

    var result = await this.Import();

    var added = this.Packages().Keys.Where(static p => p.StartsWith("Hawkynt.NativeForms.", StringComparison.Ordinal) && !p.Contains(".Backends.", StringComparison.Ordinal)).Select(static p => p["Hawkynt.NativeForms.".Length..]).Order();
    Assert.Multiple(() => {
      Assert.That(string.Join(",", added), Is.EqualTo(packages), this.Read("Tool.cs"));
      foreach (var (id, version) in this.Packages().Where(static p => p.Key.StartsWith("Hawkynt.", StringComparison.Ordinal)))
        Assert.That(version, Is.EqualTo(Released.Find(id).Version), id);
      Assert.That(this.Packages().ContainsKey("FrameworkExtensions.System.Windows.Forms"), Is.EqualTo(packages.Length == 0));
      Assert.That(this.Read("Tool.cs"), Does.Not.Contain("WINFORMS_ORIGINAL"));
    });
  }

  [Test]
  public async Task Given_AnImageExport_When_Imported_Then_ItComesFromTheCompatibilityPackageWithoutTheOtherControl() {
    this.Write("Store.csproj", Project());
    this.Write("Tool.cs", """
      using System.Windows.Forms.Charting.Diagrams;
      namespace Store { class Tool { void Save(DiagramControl diagram) { diagram.SaveAsImage("a.png"); } } }
      """);

    await this.Import();

    Assert.That(this.Packages().Keys, Does.Contain(WinFormsMapping.CompatPackage).And.Contain("Hawkynt.NativeForms.Diagrams").And.None.Contains("Charting").And.None.EqualTo("Hawkynt.NativeForms.Diagrams.WinForms"));
  }

  [Test]
  public void Given_BothChartLibrariesAndTypesOfTheProject_When_Converted_Then_EachNameGoesByItsType() {
    var result = Convert(("Shop.cs", """
      using System.Drawing;
      using System.Windows.Forms;
      using System.Windows.Forms.Charting;
      namespace Store {
        public class ChartSeries { public string Own = "mine"; }
        public class Shop : Form {
          public readonly System.Windows.Forms.DataVisualization.Charting.Chart Old = new System.Windows.Forms.DataVisualization.Charting.Chart();
          public readonly AdvancedChart New = new AdvancedChart();
          public readonly SimpleChart Small = new SimpleChart();
          public readonly ChartSeries Series = new ChartSeries();
          public Shop() {
            Old.ChartAreas.Add(new System.Windows.Forms.DataVisualization.Charting.ChartArea("main"));
            var line = new System.Windows.Forms.DataVisualization.Charting.Series("old") { ChartType = System.Windows.Forms.DataVisualization.Charting.SeriesChartType.Line };
            line.Points.AddXY(1, 2);
            Old.Series.Add(line);
            var bars = New.AddSeries("new", AdvancedChartType.Column);
            bars.AddPoint(1, 2);
            var item = new LegendItem("both", Color.Red);
            Small.ChartType = System.Windows.Forms.ChartType.Pie;
            Small.AddSeries("small").DataPoints.Add(new ChartDataPoint(1, 2));
            Controls.AddRange(new Control[] { Old, New, Small });
            Text = Series.Own + item.Text;
          }
        }
      }
      """), ("Report.Designer.cs", WinFormsConversionTests.ChartDesigner), ("Report.cs", WinFormsConversionTests.ChartCode));
    var alone = Convert(("Report.Designer.cs", WinFormsConversionTests.ChartDesigner), ("Report.cs", WinFormsConversionTests.ChartCode));

    var (form, _) = Show(result);
    T Field<T>(string name) => (T)form.GetType().GetField(name)!.GetValue(form)!;
    Assert.Multiple(() => {
      Assert.That(Open(result.Report).Where(static i => i.File == "Shop.cs"), Is.Empty, All(result));
      Assert.That((result.Files["Report.cs"], result.Files["Report.Designer.cs"]), Is.EqualTo((alone.Files["Report.cs"], alone.Files["Report.Designer.cs"])), "the DataVisualization chart converts as without the others");
      Assert.That(Field<Chart>("Old").Series[0].ChartType, Is.EqualTo(ChartType.Line));
      Assert.That(Field<Chart>("New").Series[0].ChartType, Is.EqualTo(ChartType.Column));
      Assert.That(Field<Chart>("Small").ChartType, Is.EqualTo(ChartType.Pie));
      Assert.That(Field<object>("Series").GetType().FullName, Is.EqualTo("Store.ChartSeries"));
      Assert.That(form.Text, Is.EqualTo("mineboth"));
    });
  }

  [Test]
  public void Given_AControlOfTheProjectWithTheSameName_When_Converted_Then_ItStaysTheProjects() {
    var result = Convert(("Shop.cs", """
      using System.Windows.Forms;
      namespace System.Windows.Forms { public class SimpleChart : Control { public int Own; } }
      namespace Store { public class Shop : Form { public Shop() { Controls.Add(new SimpleChart { Own = 1 }); } } }
      """));
    Assert.Multiple(() => {
      Assert.That(All(result), Does.Contain("new SimpleChart { Own = 1 }"));
      Assert.That(result.FrameworkPackages, Is.Null);
    });
  }

  [Test]
  public void Given_RenderersOfTheApplication_When_Converted_Then_TheyDraw() {
    var result = Convert(("Shop.cs", """
      using System.Collections.Generic;
      using System.Drawing;
      using System.Drawing.Drawing2D;
      using System.Windows.Forms;
      using System.Windows.Forms.Charting;
      using System.Windows.Forms.Charting.Diagrams;
      namespace Store {
        public class Dots : ChartRenderer {
          public override AdvancedChartType ChartType => AdvancedChartType.Scatter;
          public override void Render(ChartRenderContext context) {
            var g = context.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            foreach (var series in context.Chart.Series)
              foreach (var point in series.Points) {
                var x = ValueToPixelX(context, point.X);
                var y = ValueToPixelY(context, point.Y);
                using (var brush = new SolidBrush(Color.FromArgb(1, 2, 3)))
                  g.FillEllipse(brush, x - 3, y - 3, 6, 6);
                using (var font = new Font("Arial", 8f))
                  g.DrawString("p" + point.Y, font, Brushes.Black, x, y);
                context.RegisterHitTestRect(point, new RectangleF(x - 3, y - 3, 6, 6));
              }
          }
          public override IList<LegendItem> GetLegendItems(AdvancedChart chart) => new List<LegendItem> { new LegendItem("Dots", Color.Red) };
        }

        public class Boxes : DiagramRenderer {
          public override DiagramType DiagramType => DiagramType.Network;
          public override void Render(DiagramRenderContext context) {
            var at = context.PlotArea.Left;
            foreach (var node in context.Diagram.Nodes) {
              var box = new RectangleF(at, context.PlotArea.Top, 40, 20);
              using (var pen = new Pen(Color.FromArgb(4, 5, 6), 2))
                context.Graphics.DrawRectangle(pen, box.X, box.Y, box.Width, box.Height);
              context.Graphics.DrawString(node.Label, context.Diagram.Font, Brushes.Black, box.Location);
              context.RegisterHitTestRect(node, box);
              at += 50;
            }
          }
        }

        public class Shop : Form {
          public Shop() {
            var chart = new AdvancedChart { CustomRenderer = new Dots() };
            chart.AddSeries("S").AddPoint(1, 7);
            var diagram = new DiagramControl { Left = 510, CustomRenderer = new Boxes() };
            diagram.Nodes.Add(new DiagramNode("a", "Alpha"));
            Controls.Add(chart);
            Controls.Add(diagram);
            AdvancedChart.RegisterRenderer(AdvancedChartType.Bar, new Dots());
          }
        }
      }
      """));
    var (_, painted) = Show(result);
    Assert.Multiple(() => {
      Assert.That(Open(result.Report), Is.Empty, string.Join("\n", Open(result.Report)) + All(result));
      Assert.That(painted[0], Has.Some.Contains("\"p7\"").And.Some.Contains(Hex(Color.FromArgb(1, 2, 3))));
      Assert.That(painted[1], Has.Some.Contains("\"Alpha\"").And.Some.Contains(Hex(Color.FromArgb(4, 5, 6))));
      Assert.That(result.FrameworkPackages, Is.EquivalentTo(new[] { "Hawkynt.NativeForms.Charting", "Hawkynt.NativeForms.Charting.WinForms", "Hawkynt.NativeForms.Diagrams", "Hawkynt.NativeForms.Diagrams.WinForms" }));
    });
  }

  [Test]
  public void Given_DerivedControlsThatRaiseTheEvents_When_Converted_Then_CallsAndOverridesStay() {
    var result = Convert(("Tool.cs", """
      using System.Collections.Generic;
      using System.Drawing;
      using System.Windows.Forms;
      using System.Windows.Forms.Charting;
      using System.Windows.Forms.Charting.Diagrams;
      namespace Store {
        public class Plain : DiagramControl {
          public string Seen = ""; public bool Silent;
          public Plain() { NodeClicked += (s, e) => Seen += "NodeClicked! "; EdgeClicked += (s, e) => Seen += "EdgeClicked! "; LinkClicked += (s, e) => Seen += "LinkClicked! "; ElementClicked += (s, e) => Seen += "ElementClicked! "; NodeHovered += (s, e) => Seen += "NodeHovered! "; EdgeHovered += (s, e) => Seen += "EdgeHovered! "; ElementHovered += (s, e) => Seen += "ElementHovered! "; }
          public string Raise() { var node = new DiagramNode("n"); OnNodeClicked(new DiagramNodeEventArgs(node)); this.OnEdgeClicked(new DiagramEdgeEventArgs(new DiagramEdge("a", "b"))); OnLinkClicked(new DiagramLinkEventArgs(new DiagramSankeyLink("a", "b", 1))); OnElementClicked(new DiagramElementEventArgs(node, new RectangleF())); OnNodeHovered(new DiagramNodeEventArgs(node)); this.OnEdgeHovered(new DiagramEdgeEventArgs(new DiagramEdge("a", "b"))); OnElementHovered(new DiagramElementEventArgs(node, new RectangleF())); return Seen; }
        }
        public class Own : DiagramControl {
          public string Seen = ""; public bool Silent;
          public Own() { NodeClicked += (s, e) => Seen += "NodeClicked! "; EdgeClicked += (s, e) => Seen += "EdgeClicked! "; LinkClicked += (s, e) => Seen += "LinkClicked! "; ElementClicked += (s, e) => Seen += "ElementClicked! "; NodeHovered += (s, e) => Seen += "NodeHovered! "; EdgeHovered += (s, e) => Seen += "EdgeHovered! "; ElementHovered += (s, e) => Seen += "ElementHovered! "; }
          protected override void OnNodeClicked(DiagramNodeEventArgs e) { Seen += "NodeClicked "; if (!Silent) base.OnNodeClicked(e); }
          protected override void OnEdgeClicked(DiagramEdgeEventArgs e) { Seen += "EdgeClicked "; if (!Silent) base.OnEdgeClicked(e); }
          protected override void OnLinkClicked(DiagramLinkEventArgs e) { Seen += "LinkClicked "; if (!Silent) base.OnLinkClicked(e); }
          protected override void OnElementClicked(DiagramElementEventArgs e) { Seen += "ElementClicked "; if (!Silent) base.OnElementClicked(e); }
          protected override void OnNodeHovered(DiagramNodeEventArgs e) { Seen += "NodeHovered "; if (!Silent) base.OnNodeHovered(e); }
          protected override void OnEdgeHovered(DiagramEdgeEventArgs e) { Seen += "EdgeHovered "; if (!Silent) base.OnEdgeHovered(e); }
          protected override void OnElementHovered(DiagramElementEventArgs e) { Seen += "ElementHovered "; if (!Silent) base.OnElementHovered(e); }
          public string Raise() { var node = new DiagramNode("n"); OnNodeClicked(new DiagramNodeEventArgs(node)); this.OnEdgeClicked(new DiagramEdgeEventArgs(new DiagramEdge("a", "b"))); OnLinkClicked(new DiagramLinkEventArgs(new DiagramSankeyLink("a", "b", 1))); OnElementClicked(new DiagramElementEventArgs(node, new RectangleF())); OnNodeHovered(new DiagramNodeEventArgs(node)); this.OnEdgeHovered(new DiagramEdgeEventArgs(new DiagramEdge("a", "b"))); OnElementHovered(new DiagramElementEventArgs(node, new RectangleF())); return Seen; }
        }
        public class PlainChart : AdvancedChart {
          public string Seen = ""; public bool Silent;
          public PlainChart() { DataPointClicked += (s, e) => Seen += "DataPointClicked! "; DataPointHovered += (s, e) => Seen += "DataPointHovered! "; SelectionChanged += (s, e) => Seen += "SelectionChanged! "; ZoomChanged += (s, e) => Seen += "ZoomChanged! "; }
          public string Raise() { var series = AddSeries("S"); series.AddPoint(1, 2); var point = series.Points[0]; OnDataPointClicked(new ChartClickEventArgs(point, series, MouseButtons.Left)); OnDataPointHovered(new ChartHoverEventArgs(point, series)); OnSelectionChanged(new ChartSelectionEventArgs(new List<ChartPoint> { point })); OnZoomChanged(new ChartZoomEventArgs(2, 3)); return Seen; }
        }
        public class OwnChart : AdvancedChart {
          public string Seen = ""; public bool Silent;
          public OwnChart() { DataPointClicked += (s, e) => Seen += "DataPointClicked! "; DataPointHovered += (s, e) => Seen += "DataPointHovered! "; SelectionChanged += (s, e) => Seen += "SelectionChanged! "; ZoomChanged += (s, e) => Seen += "ZoomChanged! "; }
          protected override void OnDataPointClicked(ChartClickEventArgs e) { Seen += "DataPointClicked "; if (!Silent) base.OnDataPointClicked(e); }
          protected override void OnDataPointHovered(ChartHoverEventArgs e) { Seen += "DataPointHovered "; if (!Silent) base.OnDataPointHovered(e); }
          protected override void OnSelectionChanged(ChartSelectionEventArgs e) { Seen += "SelectionChanged "; if (!Silent) base.OnSelectionChanged(e); }
          protected override void OnZoomChanged(ChartZoomEventArgs e) { Seen += "ZoomChanged "; if (!Silent) base.OnZoomChanged(e); }
          public string Raise() { var series = AddSeries("S"); series.AddPoint(1, 2); var point = series.Points[0]; OnDataPointClicked(new ChartClickEventArgs(point, series, MouseButtons.Left)); OnDataPointHovered(new ChartHoverEventArgs(point, series)); OnSelectionChanged(new ChartSelectionEventArgs(new List<ChartPoint> { point })); OnZoomChanged(new ChartZoomEventArgs(2, 3)); return Seen; }
        }
        public class Tool {
          public string Run() => new Plain().Raise() + "|" + new Own().Raise() + "|" + new Own { Silent = true }.Raise() + "|" + new PlainChart().Raise() + "|" + new OwnChart().Raise() + "|" + new OwnChart { Silent = true }.Raise();
        }
      }
      """));
    WinFormsConversionTests.Compile(result.Files);
    string[] diagram = ["NodeClicked", "EdgeClicked", "LinkClicked", "ElementClicked", "NodeHovered", "EdgeHovered", "ElementHovered"];
    string[] chart = ["DataPointClicked", "DataPointHovered", "SelectionChanged", "ZoomChanged"];
    var expected = string.Join("|", new[] { diagram, chart }.SelectMany(static names => new[] {
      string.Concat(names.Select(static n => n + "! ")), string.Concat(names.Select(static n => $"{n} {n}! ")), string.Concat(names.Select(static n => n + " ")),
    }));
    Assert.Multiple(() => {
      Assert.That(Open(result.Report), Is.Empty, string.Join("\n", Open(result.Report)));
      Assert.That(result.Files["Tool.cs"], Does.Not.Contain("WINFORMS_ORIGINAL"));
      Assert.That(Run(result, "Store.Tool"), Is.EqualTo(expected), result.Files["Tool.cs"]);
    });
  }

  [Test]
  public void Given_ADerivedChartWithEventOverrides_When_Converted_Then_TheyStillRun() {
    var result = Convert(("Shop.cs", """
      using System.Windows.Forms;
      using System.Windows.Forms.Charting;
      namespace Store {
        public class Monitor : AdvancedChart {
          public int Zooms;
          protected override void OnZoomChanged(ChartZoomEventArgs e) { base.OnZoomChanged(e); ++Zooms; }
        }
        public class Shop : Form {
          public readonly Monitor Chart = new Monitor { EnableZoom = true };
          public int Told;
          public Shop() {
            Chart.AddSeries("S").AddPoint(1, 1);
            Chart.ZoomChanged += (s, e) => ++Told;
            Controls.Add(Chart);
          }
        }
      }
      """));
    var form = WinFormsTierTests.Run(result.Files);
    var backend = new HeadlessBackend();
    Application.Run(form, backend);
    var canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single();
    canvas.RaisePaint();
    canvas.RaiseMouseWheel(120, 250, 200);
    var chart = (Chart)form.GetType().GetField("Chart")!.GetValue(form)!;
    Assert.Multiple(() => {
      Assert.That(Open(result.Report), Is.Empty, string.Join("\n", Open(result.Report)) + All(result));
      Assert.That(chart.GetType().GetField("Zooms")!.GetValue(chart), Is.EqualTo(1));
      Assert.That(form.GetType().GetField("Told")!.GetValue(form), Is.EqualTo(1));
    });
  }

  [Test]
  public void Given_AliasesPatternsAndListMethods_When_Converted_Then_TheyCompile() {
    var result = Convert(("Tool.cs", """
      using System;
      using System.Collections.Generic;
      using System.Drawing;
      using System.Linq;
      using System.Windows.Forms;
      using System.Windows.Forms.Charting;
      using System.Windows.Forms.Charting.Diagrams;
      using Kind = System.Windows.Forms.Charting.AdvancedChartType;
      using D = System.Windows.Forms.Charting.Diagrams;
      using static System.Windows.Forms.Charting.AdvancedChartType;

      namespace Store;

      /// <summary>Uses <see cref="AdvancedChart"/> and <see cref="SimpleChart.AddSeries(string)"/>.</summary>
      public static class A {
        // a comment
        private static readonly Dictionary<Kind, string> Names = new() { [Kind.Bar] = "bars", [Kind.SemiCircleDonut] = "half" };

        public static AdvancedChart Make(this Panel panel, string title = nameof(AdvancedChart)) {
          var chart = new AdvancedChart {
            Dock = DockStyle.Fill,
            Title = title, // the title
            ChartType = Column,
            TitleFont = new Font("Arial", 12),
          };
          if (chart.TitleFont == null) chart.TitleFont = chart.Font;
          var f = chart.TitleFont ?? chart.Font;
          var size = chart.TitleFont.Size + chart.XAxis.LabelFont.Height;
          chart.XAxis.TitleFont = chart.YAxis.TitleFont;
          chart.DataPointClicked += (s, e) => { if (e.DataPoint?.Label is { Length: > 0 } l) MessageBox.Show(l + e.Series?.Name + e.Button); };
          chart.DataPointHovered += delegate(object s, ChartHoverEventArgs e) { panel.Text = $"{e.DataPoint.Y:N1} {e.Series.Name}"; };
          foreach (ChartDataSeries series in chart.Series.Where(q => q.Points.Count > 2)) {
            series.Points[0].Label = "first"; series.Points.Last().Color = Color.Red;
            foreach (ChartPoint p in series.Points) p.Tag = series;
          }
          var points = new List<ChartPoint> { new ChartPoint(1, 2), new(3, 4, "x"), new ChartPoint { X = 1, Y = 2, Label = "z" } };
          chart.Series[0].Points.AddRange(points);
          chart.Series[0].Points.Sort((a, b) => a.X.CompareTo(b.X));
          var xs = chart.Series[0].Points.ConvertAll<double>(p => p.X);
          chart.Legend.Position = ChartLegendPosition.TopRight;
          chart.OHLCData.Add(new OHLCDataPoint(DateTime.Now, 1, 2, 0, 1));
          chart.GanttTasks.Add(new GanttTask("a", "b", DateTime.Now, DateTime.Now.AddDays(1)) { Progress = 0.5 });
          chart.HeatmapData.Add(new HeatmapCell(0, 0, 3));
          chart.CustomRenderer = chart.ChartType switch { Kind.Pie or Kind.Donut => null, _ => AdvancedChart.GetRenderer(chart.ChartType) };
          panel.Controls.Add(chart);
          return chart;
        }

        public static void Tree(DiagramControl d) {
          d.DiagramType = DiagramType.OrgChart;
          var boss = new DiagramHierarchyNode { Id = "1", Label = "Boss" };
          d.HierarchyNodes.Add(boss);
          d.HierarchyNodes.AddRange(new[] { "2", "3" }.Select(i => new DiagramHierarchyNode { Id = i, ParentId = "1" }));
          d.ClassNodes.Add(new DiagramClassNode { Id = "c", ClassName = "C", Fields = { }, Methods = new List<DiagramClassMember>() });
          var tree = d.HierarchyNodes.BuildTree();
          Action<D.DiagramHierarchyNode> walk = null;
          walk = n => { foreach (var c in n.Children) walk(c); };
          walk(tree);
          d.LegendPosition = DiagramLegendPosition.None;
          d.Refresh();
          d?.Nodes?.Clear();
          using (var b = d.ToImage()) b.Save("x.png");
        }
      }
      """));
    WinFormsConversionTests.Compile(result.Files);
    var code = result.Files["Tool.cs"];
    Assert.Multiple(() => {
      Assert.That(Open(result.Report), Is.Empty, string.Join("\n", Open(result.Report)) + code);
      Assert.That(code, Does.Contain("using Kind = global::Hawkynt.NativeForms.Charting.ChartType;").And.Contain("""<see cref="Chart.AddSeries(string)"/>"""));
      Assert.That(code, Does.Contain("if (chart.TitleFont == default)").And.Contain("chart.XAxis.TitleFont = chart.YAxis.TitleFont;"));
      Assert.That(code, Does.Contain("DockStyle.Fill,\n").And.Contain("// the title").And.Contain("// a comment"));
    });
  }

  [Test]
  public void Given_CollectionsOfTheApplication_When_Converted_Then_TheyAreListsOfTheirOwn() {
    var result = Convert(("Tool.cs", """
      using System;
      using System.Collections.Generic;
      using System.Windows.Forms.Charting;
      using System.Windows.Forms.Charting.Diagrams;
      namespace Store {
        public class Tool {
          private readonly DiagramNodeCollection _spare = new DiagramNodeCollection(null);
          private ChartPointCollection _points;
          public string Run() {
            var diagram = new DiagramControl();
            var chart = new AdvancedChart();
            DiagramEdgeCollection edges = new(owner: diagram) { new DiagramEdge("a", "b") };
            _points = new(chart);
            _points.Add(new ChartPoint(1, 2));
            new ChartSeriesCollection(chart);
            var node = new DiagramNode("n");
            diagram.Nodes.Add(node);
            _spare.Add(node);
            _spare.RemoveAll(n => n.Id == "x");
            var own = new Recent(diagram, 2) { new DiagramNode("1"), new DiagramNode("2") };
            own.Add(new DiagramNode("3"));
            DiagramNodeCollection shown = own.Count > 5 ? own : diagram.Nodes;
            var bars = new Bars(chart);
            bars.Add(new OHLCDataPoint(new DateTime(2025, 1, 1), 1, 2, 0, 1));
            var all = new AllSeries(chart);
            all.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.Ordinal));
            return $"{edges.Count} {_points.Count} {_spare.Count} {own.Joined()} {diagram.Nodes.Count} {shown.Count} {bars.Count} {chart.OHLCData.Count} {all.Count}";
          }
        }
        /// <summary>The nodes used last.</summary>
        public class Recent : DiagramNodeCollection {
          private readonly int _most;
          public Recent(DiagramControl diagram, int most) : base(diagram) { _most = most; }
          public new void Add(DiagramNode node) {
            base.Add(node);
            Sort((a, b) => string.CompareOrdinal(b.Id, a.Id));
            if (Count > _most) RemoveRange(_most, Count - _most);
          }
          public void Sort(Comparison<DiagramNode> by) { base.Sort(by); }
          public string Joined() => string.Join("+", ConvertAll<string>(n => n.Id)) + (Exists(n => n.Id == "3") ? "!" : "");
        }
        public class Bars(AdvancedChart chart) : OHLCDataCollection(chart);
        public class AllSeries(AdvancedChart chart) : ChartSeriesCollection(chart);
      }
      """));
    WinFormsConversionTests.Compile(result.Files);
    var code = result.Files["Tool.cs"];
    Assert.Multiple(() => {
      Assert.That(Open(result.Report), Is.Empty, string.Join("\n", Open(result.Report)));
      Assert.That(code, Does.Contain("DiagramCollection<DiagramNode> _spare = new DiagramList<DiagramNode>(null);").And.Contain("class Recent : DiagramList<DiagramNode>")
        .And.Contain("DiagramCollection<DiagramEdge> edges = new DiagramList<DiagramEdge>(owner: diagram)").And.Contain("_points = new ChartPointList(chart);").And.Contain(": ChartSeriesList(chart)"), code);
      Assert.That(Run(result, "Store.Tool"), Is.EqualTo("1 1 1 3+2! 1 1 1 0 0"), code);
    });
  }

  [Test]
  public void Given_ObjectsOfTheApplicationInADiagram_When_Converted_Then_ClicksCarryThem() {
    var result = Convert(("Tool.cs", """
      using System.Drawing;
      using System.Windows.Forms.Charting.Diagrams;
      namespace Store {
        public class Spot { public string Name = "spot"; }
        public class Tool {
          private object _last;
          public string Run() {
            var node = new DiagramNode("n");
            return Told(new DiagramElementEventArgs(new Spot(), new RectangleF(1, 2, 3, 4))) + "|" + Told(new(node, default)) + "|" + Told(new DiagramElementEventArgs(null, default));
          }
          string Told(DiagramElementEventArgs e) {
            _last = e.Element;
            var kind = e.Element switch { DiagramNode n => "node " + n.Id, DiagramEdge _ => "edge", _ => "other" };
            if (e.Element is Spot spot) kind += " " + spot.Name;
            if (e is { Element: Spot { Name: "spot" } }) kind += " again";
            if (e is { Element: DiagramNode }) kind += " again";
            if ((e?.Element as DiagramNode)?.Id == "n") kind += " n";
            return kind + " " + e.ElementTypeName + " " + e.Bounds.Width + (_last == e.Element);
          }
        }
      }
      """));
    WinFormsConversionTests.Compile(result.Files);
    var code = result.Files["Tool.cs"];
    Assert.Multiple(() => {
      Assert.That(Open(result.Report), Is.Empty, string.Join("\n", Open(result.Report)));
      Assert.That(code, Does.Contain("e.Element switch { DiagramNode n").And.Contain("e.Subject is Spot spot").And.Contain("_last = e.Subject;").And.Contain("e?.Element as DiagramNode"), code);
      Assert.That(Run(result, "Store.Tool"), Is.EqualTo("other spot again Spot 3True|node n again n DiagramNode 0True|other Unknown 0True"), code);
    });
  }

  [Test]
  public void Given_AHandlerThatAsksForTheDiagramsOwnElements_When_Converted_Then_ItNeedsNoFurtherPackage() {
    var result = Convert(("Tool.cs", """
      using System.Windows.Forms.Charting.Diagrams;
      namespace Store {
        class Tool {
          void Listen(DiagramControl diagram) { diagram.ElementClicked += (s, e) => { if (e.Element is DiagramNode node && node.Id != "") diagram.Title = node.Label; }; }
        }
      }
      """));
    WinFormsConversionTests.Compile(result.Files);
    Assert.That(result.Files["Tool.cs"], Does.Contain("e.Element is DiagramNode node").And.Not.Contain("Diagrams.WinForms"));
  }

  [Test]
  public void Given_SettingsOfTheOriginalsRenderers_When_Converted_Then_TheyStayAndNothingIsReported() {
    var result = Convert(("Tool.cs", """
      using System.Drawing;
      using System.Windows.Forms.Charting;
      using System.Windows.Forms.Charting.Renderers;
      using System.Windows.Forms.Charting.Diagrams;
      using System.Windows.Forms.Charting.Diagrams.Renderers;
      namespace Store {
        class Tool {
          float Set(AdvancedChart chart, DiagramControl diagram) {
            var funnel = new FunnelChartRenderer { NeckWidth = 0.2f };
            funnel.NeckHeight = 0.5f;
            chart.CustomRenderer = funnel;
            chart.CustomRenderer = new CandlestickRenderer { BullishColor = Color.Teal };
            var map = new MindMapDiagramRenderer { MinRadius = 60 };
            map.RadiusIncrement = 90;
            var tree = new OrgChartDiagramRenderer { NodeWidth = 160, LevelSpacing = 30 };
            tree.NodeHeight += 10;
            diagram.CustomRenderer = tree;
            return funnel.NeckWidth + tree.NodeHeight + map.MinRadius;
          }
        }
      }
      """));
    var code = result.Files["Tool.cs"];
    WinFormsConversionTests.Compile(result.Files);
    Assert.Multiple(() => {
      Assert.That(code, Does.Contain("NeckWidth = 0.2f").And.Contain("funnel.NeckHeight = 0.5f;").And.Contain("BullishColor = Color.Teal").And.Contain("LevelSpacing = 30").And.Contain("tree.NodeHeight += 10;").And.Contain("MinRadius = 60").And.Contain("map.RadiusIncrement = 90;"), code);
      Assert.That(Open(result.Report), Is.Empty, string.Join("\n", Open(result.Report)));
    });
  }

  [Test]
  public async Task Given_AVisualBasicProject_When_Imported_Then_ItsChartsConvertToo() {
    this.Write("Store.vbproj", """
      <Project Sdk="Microsoft.NET.Sdk">
        <PropertyGroup><OutputType>WinExe</OutputType><TargetFramework>net48</TargetFramework><UseWindowsForms>true</UseWindowsForms>
          <RootNamespace>Store</RootNamespace><StartupObject>Store.Shop</StartupObject></PropertyGroup>
        <ItemGroup><PackageReference Include="FrameworkExtensions.System.Windows.Forms" Version="1.0.0.420" /></ItemGroup>
        <ItemGroup><Import Include="System.Drawing" /><Import Include="System.Windows.Forms" /><Import Include="System.Windows.Forms.Charting" /></ItemGroup>
      </Project>
      """);
    this.Write("Shop.vb", """
      Public Class Shop
          Inherits Form
          Private WithEvents load As New AdvancedChart()

          Public Sub New()
              load.ChartType = AdvancedChartType.Area
              load.AddSeries("CPU").AddPoint(1, 2)
              Controls.Add(load)
          End Sub

          Private Sub load_DataPointClicked(sender As Object, e As ChartClickEventArgs) Handles load.DataPointClicked
              Text = e.DataPoint.Label
          End Sub
      End Class
      """);

    var result = await this.Import("Store.vbproj");

    var code = this.Read("Shop.cs");
    Assert.Multiple(() => {
      Assert.That(Open(result.Report), Is.Empty, string.Join("\n", Open(result.Report)) + code);
      Assert.That(code, Does.Contain("ChartType.Area").And.Not.Contain("AdvancedChart"));
      Assert.That(this.Packages(), Does.ContainKey("Hawkynt.NativeForms.Charting").And.Not.ContainKey("Hawkynt.NativeForms.Diagrams"));
    });
  }

  [Test]
  public async Task Given_ALibraryWithADerivedChart_When_ItsUserIsImported_Then_BothConvert() {
    this.Write("Suite.slnx", """<Solution><Project Path="Lib/Lib.csproj" /><Project Path="App/App.csproj" /></Solution>""");
    this.Write("Lib/Lib.csproj", Project(output: "Library"));
    this.Write("Lib/LoadChart.cs", """
      using System.Windows.Forms.Charting;
      namespace Lib { public class LoadChart : AdvancedChart { public LoadChart() { ChartType = AdvancedChartType.Area; } } }
      """);
    this.Write("App/App.csproj", Project("""<ProjectReference Include="../Lib/Lib.csproj" />"""));
    this.Write("App/Tool.cs", """
      using Lib;
      namespace App { class Tool { void Fill(LoadChart chart) { chart.AddSeries("CPU").AddPoint(1, 2); chart.Series[0].Points[0].Label = "x"; } } }
      """);

    var result = await this.Import("Suite.slnx");

    Assert.Multiple(() => {
      Assert.That(Open(result.Report), Is.Empty, string.Join("\n", Open(result.Report)));
      Assert.That(this.Read("App/Tool.cs"), Does.Contain("""Points[0].AxisLabel = "x";""").And.Contain("AddTypedSeries(\"CPU\")"));
      Assert.That(this.Read("Lib/LoadChart.cs"), Does.Contain(": Chart").And.Contain("ChartType = ChartType.Area;"));
    });
  }
}
