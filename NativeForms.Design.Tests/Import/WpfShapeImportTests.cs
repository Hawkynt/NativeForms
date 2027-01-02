using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#488: the shapes of WPF with their brushes and geometries, imported.</summary>
[TestFixture]
internal sealed class WpfShapeImportTests : ImportFixture {
  private const string Wpf = """xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" """;

  private sealed record View(string Designer, DesignDocument Document, DesignScene Scene, MigrationItem[] Items) {
    internal string[] Attention => this.Items.Where(static i => i.Outcome is MigrationOutcome.NeedsAttention or MigrationOutcome.Fallback).Select(static i => $"{i.Line} {i.Item}").ToArray();
    internal ShapeBox Shape(string name) => (ShapeBox)this.Scene.Find(name)!;
  }

  /// <summary>Imports a window with <paramref name="content"/>, whose first line is 2. The result compiles and opens in the designer.</summary>
  private async Task<View> Show(string content) {
    this.Write("Store.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><UseWPF>true</UseWPF></PropertyGroup></Project>");
    this.Write("MainWindow.xaml", $"<Window {Wpf} x:Class=\"Store.MainWindow\" Width=\"400\" Height=\"300\">\n{content}\n</Window>");
    this.Write("MainWindow.xaml.cs", "namespace Store; public partial class MainWindow { public MainWindow() { InitializeComponent(); } }");
    var result = await this.Import();
    var file = result.Forms.Single();
    var designer = File.ReadAllText(file);
    var document = DesignDocument.Parse(designer);
    var errors = WinFormsReference.Instance.Toolkit.WithOptions(new Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions(Microsoft.CodeAnalysis.OutputKind.DynamicallyLinkedLibrary)).AddSyntaxTrees(
      Directory.EnumerateFiles(Path.GetDirectoryName(file)!, "*.cs").Where(static f => Path.GetFileName(f) != "NativeFormsStartup.g.cs").Select(static f => Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree.ParseText(File.ReadAllText(f)))
        .Append(Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree.ParseText("global using System; global using System.Drawing; global using Hawkynt.NativeForms;")))
      .GetDiagnostics().Where(static d => d.Severity == Microsoft.CodeAnalysis.DiagnosticSeverity.Error);
    Assert.That(errors, Is.Empty, designer);
    Assert.That(document.HasErrors, Is.False);
    return new(designer, document, DesignScene.Build(document, ToolkitCatalog.Catalog), result.Report.Items.Where(static i => i.File.EndsWith(".xaml", StringComparison.Ordinal)).ToArray());
  }

  [Test]
  public async Task Given_AnEllipse_Then_ItIsARedOneWithABlackOutline() {
    var view = await this.Show("""<Ellipse x:Name="dot" Width="40" Height="40" Fill="Red" Stroke="Black"/>""");
    var dot = view.Shape("dot");

    using (Assert.EnterMultipleScope()) {
      Assert.That((dot.Kind, dot.Size, dot.FillColor.ToArgb(), dot.StrokeColor.ToArgb(), dot.StrokeThickness), Is.EqualTo((ShapeKind.Ellipse, new System.Drawing.Size(40, 40), Color.Red.ToArgb(), Color.Black.ToArgb(), 1f)));
      Assert.That(view.Attention, Is.Empty);
    }
  }

  [Test]
  public async Task Given_APath_Then_ItsGeometryIsTheSame() {
    var view = await this.Show("""<Canvas><Path x:Name="p" Data="M0,0 L10,10 Z" Fill="Blue" Canvas.Left="5" Canvas.Top="6"/></Canvas>""");
    var path = view.Shape("p");

    using (Assert.EnterMultipleScope()) {
      Assert.That((path.Kind, path.Data), Is.EqualTo((ShapeKind.Path, "M0,0 L10,10 Z")));
      Assert.That(path.Bounds, Is.EqualTo(new Rectangle(5, 6, 10, 10)));
      Assert.That(view.Attention, Is.Empty);
    }
  }

  [Test]
  public async Task Given_ShapesInACanvas_Then_EachControlIsAsLargeAsWhatItShows() {
    var view = await this.Show("""
      <Canvas><Line x:Name="line" X1="100" Y1="50" X2="200" Y2="50" Stroke="Black" StrokeThickness="4"/>
      <Polygon x:Name="star" Points="10,110 60,10 110,110" FillRule="Nonzero" Fill="Gold" Canvas.Left="20"/>
      <Polyline x:Name="left" Points="-10,-5, 20,30" Stroke="Red" StrokeThickness="2" StrokeStartLineCap="Square" StrokeEndLineCap="Square"/></Canvas>
      """);

    using (Assert.EnterMultipleScope()) {
      Assert.That((view.Shape("line").Bounds, view.Shape("line").Origin, view.Shape("line").Data), Is.EqualTo((new Rectangle(100, 48, 100, 4), new PointF(100, 48), "M 100,50 L 200,50")));
      Assert.That((view.Shape("star").Bounds, view.Shape("star").Data), Is.EqualTo((new Rectangle(30, 10, 100, 100), "F1 M 10,110 60,10 110,110 Z")));
      Assert.That((view.Shape("left").Left, view.Shape("left").StrokeCap), Is.EqualTo((-12, StrokeCap.Square)));
      Assert.That(view.Attention, Is.Empty);
    }
  }

  [Test]
  public async Task Given_AGradient_Then_ItHasTheSameStops() {
    var view = await this.Show("""
      <Rectangle x:Name="r" RadiusX="6" RadiusY="4"><Rectangle.Fill><LinearGradientBrush StartPoint="0,0.5" EndPoint="1,0.5" SpreadMethod="Reflect">
      <GradientStop Color="Yellow" Offset="0.0"/><GradientStop Color="#8000FF00" Offset="0.25"/><GradientStop Color="Blue" Offset="1"/></LinearGradientBrush></Rectangle.Fill></Rectangle>
      """);
    var shape = view.Shape("r");

    using (Assert.EnterMultipleScope()) {
      var fill = (LinearGradientFill)shape.Fill!;
      Assert.That((fill.Start, fill.End, fill.Spread), Is.EqualTo((new PointF(0, 0.5f), new PointF(1, 0.5f), GradientSpread.Reflect)));
      Assert.That(fill.Stops.Select(static s => (s.Color.ToArgb(), s.Offset)), Is.EqualTo(new[] { (unchecked((int)0xFFFFFF00), 0f), (unchecked((int)0x8000FF00), 0.25f), (unchecked((int)0xFF0000FF), 1f) }));
      Assert.That((shape.CornerRadiusX, shape.CornerRadiusY, shape.Dock), Is.EqualTo((6f, 4f, DockStyle.Fill)));
      Assert.That(view.Attention, Is.Empty);
    }
  }

  [Test]
  public async Task Given_ABrushInTheResources_Then_EveryShapeHasItAndWhatItCannotDoIsReportedOnce() {
    var view = await this.Show("""
      <Window.Resources><Color x:Key="Deep">#102030</Color><RadialGradientBrush x:Key="Glow" GradientOrigin="0.25,0.25" Opacity="0.5"><RadialGradientBrush.RelativeTransform><RotateTransform Angle="9"/></RadialGradientBrush.RelativeTransform><GradientStop Color="{StaticResource Deep}"/><GradientStop Color="White" Offset="1"/></RadialGradientBrush>
      <SolidColorBrush x:Key="Half" Color="Red" Opacity="0.5"/><SolidColorBrush x:Key="Face" Color="{StaticResource Deep}"/></Window.Resources>
      <StackPanel><Rectangle x:Name="a" Height="20" Fill="{StaticResource Glow}"/><Rectangle x:Name="b" Height="20" Fill="{StaticResource Glow}"/><Rectangle x:Name="c" Height="1" Fill="{StaticResource Half}"/>
      <Ellipse x:Name="d" Height="9" Fill="{StaticResource Face}" Stroke="{DynamicResource {x:Static SystemColors.ControlTextBrushKey}}"/></StackPanel>
      """);

    using (Assert.EnterMultipleScope()) {
      foreach (var name in (string[])["a", "b"]) {
        var fill = (RadialGradientFill)view.Shape(name).Fill!;
        Assert.That((fill.Center, fill.Origin, fill.RadiusX, fill.Stops[0].Color.ToArgb()), Is.EqualTo((new PointF(0.5f, 0.5f), new PointF(0.25f, 0.25f), 0.5f, unchecked((int)0x80102030))));
      }

      Assert.That(view.Shape("c").FillColor.ToArgb(), Is.EqualTo(unchecked((int)0x80FF0000)));
      Assert.That(view.Designer, Does.Contain("this.d.FillColor = AppResources.Face;").And.Contain("this.d.StrokeColor = theme.ControlText;"));
      Assert.That(view.Attention, Is.EqualTo(new[] { "4 Fill" }));
    }
  }

  [Test]
  public async Task Given_GeometriesAsElements_Then_TheyArePaths() {
    var view = await this.Show("""
      <Canvas><Path x:Name="a" Stroke="Black"><Path.Data><PathGeometry><PathFigure StartPoint="10,50" IsClosed="True"><LineSegment Point="20,60"/><ArcSegment Size="5,6" Point="30,50" IsLargeArc="True" SweepDirection="Clockwise"/><BezierSegment Point1="1,2" Point2="3,4" Point3="5,6"/><PolyLineSegment Points="7,8 9,10"/></PathFigure></PathGeometry></Path.Data></Path>
      <Path x:Name="b" Fill="Red"><Path.Data><GeometryGroup FillRule="Nonzero"><RectangleGeometry Rect="1,2,30,40"/><EllipseGeometry Center="50,50" RadiusX="10" RadiusY="20"/><LineGeometry StartPoint="1,1" EndPoint="2,2"/></GeometryGroup></Path.Data></Path>
      <Path x:Name="c" Fill="Red"><Path.Data><CombinedGeometry GeometryCombineMode="Xor"/></Path.Data></Path></Canvas>
      """);

    using (Assert.EnterMultipleScope()) {
      Assert.That(view.Shape("a").Data, Is.EqualTo("M 10,50 L 20,60 A 5,6 0 1 1 30,50 C 1,2 3,4 5,6 L 7,8 L 9,10 Z"));
      Assert.That(view.Shape("b").Data, Is.EqualTo("F1 M 1,2 H 31 V 42 H 1 Z M 60,50 A 10,20 0 0 1 40,50 A 10,20 0 0 1 60,50 Z M 1,1 L 2,2"));
      Assert.That(view.Attention, Is.EqualTo(new[] { "4 Path.Data" }));
    }
  }

  [Test]
  public async Task Given_APenWithDashesAndOpacity_Then_TheControlHasThemAndTheReportTheRest() {
    var view = await this.Show("""
      <StackPanel Orientation="Horizontal"><Rectangle x:Name="r" Width="30" Stroke="Black" StrokeThickness="2.5" StrokeDashArray="4 2" StrokeLineJoin="Round" Opacity="0.2"/>
      <Path x:Name="p" Data="M0,0 H30 V12 Z" Stroke="Black" Stretch="Uniform" StrokeEndLineCap="Round" StrokeDashOffset="1"/><Rectangle x:Name="i"><Rectangle.Fill><ImageBrush/></Rectangle.Fill></Rectangle></StackPanel>
      """);
    var (r, p) = (view.Shape("r"), view.Shape("p"));

    using (Assert.EnterMultipleScope()) {
      Assert.That((r.StrokeThickness, r.StrokeJoin, r.StrokeColor.A), Is.EqualTo((2.5f, StrokeJoin.Round, (byte)51)));
      Assert.That(r.DashPattern, Is.EqualTo(new[] { 4f, 2f }));
      Assert.That((p.Stretch, p.StrokeCap), Is.EqualTo((Stretch.Uniform, StrokeCap.Flat)));
      Assert.That(view.Attention, Is.EquivalentTo(new[] { "3 StrokeEndLineCap", "3 StrokeDashOffset", "3 Rectangle.Fill" }));
    }
  }
}
