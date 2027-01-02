using System.Drawing;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#481: the panels of WPF, imported and laid out by the toolkit, put their children where WPF does.</summary>
[TestFixture]
internal sealed class WpfLayoutImportTests : ImportFixture {
  private const string Wpf = """xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" """;

  /// <summary>Imports a user control of 300 by 200 with <paramref name="content"/> and lays it out.</summary>
  private async Task<View> Show(string content, int width = 300, int height = 200) {
    if (Directory.Exists(this.Output))
      Directory.Delete(this.Output, true);
    this.Write("View.xaml", $"<UserControl {Wpf} Width=\"{width}\" Height=\"{height}\">{content}</UserControl>");
    var result = await this.Import("View.xaml");
    var designer = File.ReadAllText(result.Forms.Single());
    var document = DesignDocument.Parse(designer);
    Assert.That(document.HasErrors, Is.False);
    var scene = DesignScene.Build(document, ToolkitCatalog.Catalog);
    return new(designer, scene, result.Report.Items.Where(static i => i.Outcome == MigrationOutcome.NeedsAttention).Select(static i => i.Item).ToArray(), result.Report.Items.Where(static i => i.Outcome != MigrationOutcome.Mapped).Select(static i => i.Item).ToArray());
  }

  private sealed record View(string Designer, DesignScene Scene, string[] Attention, string[] Reported) {
    internal Rectangle this[string name] => this.Scene.BoundsOf(name);

    /// <summary>The control's outermost container gets another size, as when the window is resized.</summary>
    internal void Resize(int width, int height) => this.Scene.Root.Size = new(width, height);
  }

  [Test]
  public async Task Given_StarColumns_When_TheWindowIsResized_Then_TheyKeepTheirRatio() {
    var view = await this.Show("""
      <Grid><Grid.ColumnDefinitions><ColumnDefinition/><ColumnDefinition Width="2*"/></Grid.ColumnDefinitions>
        <Button x:Name="a"/><Button x:Name="b" Grid.Column="1"/></Grid>
      """);
    Assert.That((view["a"], view["b"]), Is.EqualTo((new Rectangle(0, 0, 100, 200), new Rectangle(100, 0, 200, 200))));
    view.Resize(600, 200);
    Assert.That((view["a"].Width, view["b"].Width), Is.EqualTo((200, 400)));
  }

  [TestCase("Left", "Top", 10, 10)]
  [TestCase("Center", "Center", 110, 80)]
  [TestCase("Right", "Bottom", 210, 150)]
  [TestCase("Stretch", "Stretch", 110, 80)] // a size of its own centres it
  public async Task Given_AnAlignedButton_When_TheCellGrows_Then_ItStaysAligned(string horizontal, string vertical, int x, int y) {
    var view = await this.Show($"""<Grid><Button x:Name="a" Width="80" Height="40" Margin="10" HorizontalAlignment="{horizontal}" VerticalAlignment="{vertical}"/></Grid>""");
    Assert.That(view["a"], Is.EqualTo(new Rectangle(x, y, 80, 40)));
    view.Resize(500, 400);
    var bounds = view["a"];
    Assert.That((bounds.Size, bounds.X, bounds.Y), Is.EqualTo((new Size(80, 40), x == 10 ? 10 : x == 110 ? 210 : 410, y == 10 ? 10 : y == 80 ? 180 : 350)));
  }

  [Test]
  public async Task Given_AnAlignedButtonWithoutASize_Then_ItHasTheSizeOfItsText() {
    var view = await this.Show("""<Grid><Button x:Name="a" Content="OK" HorizontalAlignment="Right" VerticalAlignment="Top"/></Grid>""");
    Assert.That((view["a"].Right, view["a"].Top), Is.EqualTo((300, 0)));
    Assert.That(view["a"].Width, Is.LessThan(150));
  }

  [Test]
  public async Task Given_AStack_When_TheWindowIsResized_Then_ItsChildrenKeepTheirHeightAndTakeTheWidth() {
    var view = await this.Show("""
      <StackPanel><Button x:Name="a" Height="30"/><Button x:Name="b" Height="40" Margin="5"/><Button x:Name="c" Height="20" Width="60" HorizontalAlignment="Right"/></StackPanel>
      """);
    Assert.That((view["a"], view["b"], view["c"]), Is.EqualTo((new Rectangle(0, 0, 300, 30), new Rectangle(5, 35, 290, 40), new Rectangle(240, 80, 60, 20))));
    view.Resize(400, 200);
    Assert.That((view["a"].Width, view["b"].Width, view["c"].X), Is.EqualTo((400, 390, 340)));
  }

  [Test]
  public async Task Given_AHorizontalStack_Then_ItsChildrenStandSideBySideAtTheFullHeight() {
    var view = await this.Show("""
      <StackPanel Orientation="Horizontal"><Button x:Name="a" Width="50"/><Button x:Name="b" Width="70" Height="20" VerticalAlignment="Bottom"/></StackPanel>
      """);
    Assert.That((view["a"], view["b"]), Is.EqualTo((new Rectangle(0, 0, 50, 200), new Rectangle(50, 180, 70, 20))));
  }

  [Test]
  public async Task Given_AStackInAnAutoRow_Then_TheRowIsAsHighAsItsChildren() {
    var view = await this.Show("""
      <Grid><Grid.RowDefinitions><RowDefinition Height="Auto"/><RowDefinition/></Grid.RowDefinitions>
        <StackPanel><Button x:Name="a" Height="30"/><Button x:Name="b" Height="25"/></StackPanel>
        <Button x:Name="c" Grid.Row="1"/></Grid>
      """);
    Assert.That((view["b"], view["c"]), Is.EqualTo((new Rectangle(0, 30, 300, 25), new Rectangle(0, 55, 300, 145))));
  }

  [Test]
  public async Task Given_ARowOfButtonsInAnAutoRow_Then_ItIsAsHighAsAButton() {
    var view = await this.Show("""
      <Grid><Grid.RowDefinitions><RowDefinition/><RowDefinition Height="Auto"/></Grid.RowDefinitions><Button x:Name="rest"/>
        <StackPanel Grid.Row="1" Orientation="Horizontal" HorizontalAlignment="Right"><Button x:Name="ok" Content="OK" Width="80"/><Button x:Name="cancel" Content="Cancel" Width="80" Margin="8,0,0,0"/></StackPanel></Grid>
      """);
    var height = view["ok"].Height;
    Assert.That(height, Is.InRange(20, 40));
    Assert.That((view["ok"], view["cancel"], view["rest"].Height), Is.EqualTo((new Rectangle(132, 200 - height, 80, height), new Rectangle(220, 200 - height, 80, height), 200 - height)));
  }

  [Test]
  public async Task Given_ADockPanel_Then_EachChildTakesAnEdgeOfWhatIsLeftAndTheLastOneTheRest() {
    var view = await this.Show("""
      <DockPanel><Button x:Name="top" DockPanel.Dock="Top" Height="30"/><Button x:Name="left" Width="50"/>
        <Button x:Name="bottom" DockPanel.Dock="Bottom" Height="20"/><Button x:Name="right" DockPanel.Dock="Right" Width="40"/><Button x:Name="rest"/></DockPanel>
      """);
    Assert.That((view["top"], view["left"], view["bottom"], view["right"], view["rest"]), Is.EqualTo((
      new Rectangle(0, 0, 300, 30), new Rectangle(0, 30, 50, 170), new Rectangle(50, 180, 250, 20), new Rectangle(260, 30, 40, 150), new Rectangle(50, 30, 210, 150))));
    view.Resize(400, 300);
    Assert.That((view["bottom"], view["rest"]), Is.EqualTo((new Rectangle(50, 280, 350, 20), new Rectangle(50, 30, 310, 250))));
  }

  [Test]
  public async Task Given_ADockPanelThatDoesNotFill_Then_TheLastChildKeepsItsEdge() {
    var view = await this.Show("""<DockPanel LastChildFill="False"><Button x:Name="a" DockPanel.Dock="Right" Width="40"/><Button x:Name="b" Width="50"/></DockPanel>""");
    Assert.That((view["a"], view["b"]), Is.EqualTo((new Rectangle(260, 0, 40, 200), new Rectangle(0, 0, 50, 200))));
  }

  [TestCase("StackPanel", "")]
  [TestCase("VirtualizingStackPanel", "")]
  [TestCase("DockPanel", "DockPanel.Dock=\"Top\"")]
  public async Task Given_ACollapsedChild_Then_ItTakesNoSpace_And_AHiddenOneKeepsIt(string panel, string dock) {
    var view = await this.Show($"""
      <{panel}><Button x:Name="gone" {dock} Height="30" Visibility="Collapsed"/><Button x:Name="hidden" {dock} Height="40" Visibility="Hidden"/><Button x:Name="c" {dock} Height="20"/><Button/></{panel}>
      """);
    // The designer shows hidden controls.
    foreach (var name in (string[])["gone", "hidden"])
      view.Scene.Find(name)!.Visible = false;
    Assert.That(view["c"], Is.EqualTo(new Rectangle(0, 40, 300, 20)));
    Assert.That(view.Designer.Split(".Visible = false").Length - 1, Is.EqualTo(2));
  }

  [Test]
  public async Task Given_AUniformGrid_Then_ItsCellsAreEqual() {
    var view = await this.Show("""<UniformGrid><Button x:Name="a"/><Button x:Name="b"/><Button x:Name="c"/></UniformGrid>""");
    Assert.That((view["a"], view["b"], view["c"]), Is.EqualTo((new Rectangle(0, 0, 150, 100), new Rectangle(150, 0, 150, 100), new Rectangle(0, 100, 150, 100))));
    view = await this.Show("""<UniformGrid Columns="3" FirstColumn="2"><Button x:Name="a"/><Button x:Name="b"/></UniformGrid>""");
    Assert.That((view["a"], view["b"]), Is.EqualTo((new Rectangle(200, 0, 100, 100), new Rectangle(0, 100, 100, 100))));
  }

  [Test]
  public async Task Given_AWrapPanelWithoutAnOrientation_Then_ItRunsFromTheLeft() {
    var view = await this.Show("""<WrapPanel><Button x:Name="a" Width="180" Height="30"/><Button x:Name="b" Width="100" Height="30"/><Button x:Name="c" Width="100" Height="30"/></WrapPanel>""");
    Assert.That((view["a"], view["b"], view["c"]), Is.EqualTo((new Rectangle(0, 0, 180, 30), new Rectangle(180, 0, 100, 30), new Rectangle(0, 30, 100, 30))));
  }

  [Test]
  public async Task Given_ACanvas_When_ItGrows_Then_RightAndBottomKeepTheirDistance() {
    var view = await this.Show("""<Canvas><Button x:Name="a" Width="50" Height="20" Canvas.Right="10" Canvas.Bottom="5"/><Button x:Name="b" Width="50" Height="20" Canvas.Left="7" Canvas.Right="10"/></Canvas>""");
    Assert.That((view["a"], view["b"]), Is.EqualTo((new Rectangle(240, 175, 50, 20), new Rectangle(7, 0, 50, 20))));
    view.Resize(400, 300);
    Assert.That((view["a"].Location, view["b"].Location), Is.EqualTo((new Point(340, 275), new Point(7, 0))));
  }

  [Test]
  public async Task Given_ACanvas_Then_TheHighestZIndexIsOnTop() {
    var view = await this.Show("""<Canvas x:Name="c"><Button x:Name="top" Panel.ZIndex="2"/><Button x:Name="low"/><Button x:Name="middle" Panel.ZIndex="1"/></Canvas>""");
    Assert.That(view.Scene.Find("c")!.Controls.Select(static c => c.Name), Is.EqualTo(new[] { "low", "middle", "top" }));
  }

  [TestCase("<Border Padding=\"3\">", "</Border>", 3)]
  [TestCase("<Border>", "</Border>", 0)]
  [TestCase("", "", 0)]
  public async Task Given_AContainerOfOneChild_Then_TheChildKeepsItsMarginAndItsAlignment(string open, string close, int padding) {
    var view = await this.Show($"""{open}<Button x:Name="a" Margin="10,20,30,40"/>{close}""");
    Assert.That(view["a"], Is.EqualTo(new Rectangle(10 + padding, 20 + padding, 260 - 2 * padding, 140 - 2 * padding)));
    view = await this.Show($"""{open}<Button x:Name="a" Width="80" Height="30" Margin="10" HorizontalAlignment="Right" VerticalAlignment="Bottom"/>{close}""");
    Assert.That(view["a"], Is.EqualTo(new Rectangle(210 - padding, 160 - padding, 80, 30)));
  }

  [Test]
  public async Task Given_LeastAndGreatestSizes_Then_TheControlHasThem() {
    var view = await this.Show("""<Grid><Button x:Name="a" MinWidth="50" MaxWidth="90" MinHeight="20" HorizontalAlignment="Left"/></Grid>""");
    Assert.That(view.Designer, Does.Contain("this.a.MinimumSize = new Size(50, 20)").And.Contain("this.a.MaximumSize = new Size(90, 0)"));
    Assert.That(view["a"].Width, Is.InRange(50, 90));
  }

  [Test]
  public async Task Given_AScrollViewer_Then_ItScrollsTheWaysItsBarsSay() {
    var view = await this.Show("""<ScrollViewer x:Name="s"><StackPanel><Button x:Name="a" Height="150"/><Button x:Name="b" Height="150"/></StackPanel></ScrollViewer>""");
    var scroller = (Panel)view.Scene.Find("s")!;
    Assert.That((scroller.AutoScroll, view["b"].Top, view["b"].Height), Is.EqualTo((true, 150, 150)));
    scroller.PerformLayout(); // as showing it does
    Assert.That(view["a"].Right, Is.LessThan(300), "the bar has its room");
    view = await this.Show("""<ScrollViewer x:Name="s" VerticalScrollBarVisibility="Disabled"><Button/></ScrollViewer>""");
    Assert.That(((Panel)view.Scene.Find("s")!).AutoScroll, Is.False);
  }

  [TestCase("")]
  [TestCase("VerticalAlignment=\"Center\"")]
  public async Task Given_AStackInAScrollingStack_Then_ItIsAsHighAsItsChildren(string alignment) {
    var view = await this.Show($"""
      <Grid><Grid.RowDefinitions><RowDefinition/><RowDefinition Height="Auto"/></Grid.RowDefinitions><ScrollViewer x:Name="s"><StackPanel x:Name="outer" Margin="10"><Button x:Name="a" Height="20"/>
        <StackPanel x:Name="inner" {alignment}><Button x:Name="b" Height="30"/><RadioButton x:Name="c" Content="c"/><RadioButton x:Name="d" Content="d"/></StackPanel></StackPanel></ScrollViewer></Grid>
      """);
    Assert.That((view["b"], view["c"].Top, view["d"].Top), Is.EqualTo((new Rectangle(10, 30, 280, 30), 60, view["c"].Bottom)));
    Assert.That(view["inner"].Height, Is.EqualTo(30 + 2 * view["c"].Height));
  }

  [Test]
  public async Task Given_ABorderWithALineAndAGridWithLines_Then_TheyAreDrawn() {
    var view = await this.Show("""<Border x:Name="b" BorderThickness="1" BorderBrush="Black"><Grid x:Name="g" ShowGridLines="True"/></Border>""");
    Assert.That(((Panel)view.Scene.Find("b")!).BorderStyle, Is.EqualTo(BorderStyle.FixedSingle));
    Assert.That(((TableLayoutPanel)view.Scene.Find("g")!).CellBorderStyle, Is.EqualTo(TableLayoutPanelCellBorderStyle.Single));
  }

  [Test]
  public async Task Given_AViewboxWithStretchAndStretchDirection_Then_ItConvertsAndKeepsChildSize() {
    var view = await this.Show("""
      <Viewbox x:Name="vb" Stretch="UniformToFill" StretchDirection="DownOnly">
        <Button x:Name="go" Width="100" Height="50" Content="Go"/>
      </Viewbox>
      """, 300, 300);
    var box = (Viewbox)view.Scene.Find("vb")!;
    var button = (Button)view.Scene.Find("go")!;
    using (Assert.EnterMultipleScope()) {
      Assert.That(box.Stretch, Is.EqualTo(Stretch.UniformToFill));
      Assert.That(box.StretchDirection, Is.EqualTo(StretchDirection.DownOnly));
      Assert.That(button.Size, Is.EqualTo(new Size(100, 50)));
      Assert.That(button.Dock, Is.EqualTo(DockStyle.None));
      Assert.That(view.Designer, Does.Contain("this.vb.Stretch = Stretch.UniformToFill").And.Contain("this.vb.StretchDirection = StretchDirection.DownOnly"));
      Assert.That(view.Attention, Does.Not.Contain("Viewbox").And.Not.Contain("Stretch").And.Not.Contain("StretchDirection"));
    }

    var rendered = DesignRenderer.Render(view.Scene, 1.0, static (w, h, bg) => new SoftwareBitmapSurface(w, h, bg));
    Assert.That((rendered.Width, rendered.Height), Is.EqualTo((300, 300)));
  }

  [Test]
  public async Task Given_AViewboxInDesignRenderer_When_Rendered_Then_ChildIsScaledAndNotDoubleDrawnUnscaled() {
    var view = await this.Show("""
      <Viewbox x:Name="vb" Stretch="Uniform">
        <Border x:Name="inner" Width="100" Height="50"/>
      </Viewbox>
      """, 300, 300);
    var box = (Viewbox)view.Scene.Find("vb")!;
    var inner = (Panel)view.Scene.Find("inner")!;
    box.BackColor = Color.White;
    inner.BackColor = Color.Red;

    var rendered = DesignRenderer.Render(view.Scene, 1.0, static (w, h, bg) => new SoftwareBitmapSurface(w, h, bg));
    // Scaled 3x -> 300x150 centred at y = [75..225). Top letterbox (10, 10) must stay white (not unscaled red child at 0,0),
    // and scaled interior (150, 150) must be red.
    Assert.Multiple(() => {
      Assert.That(rendered.Argb[(10 * 300) + 10], Is.EqualTo(Color.White.ToArgb()), "top letterbox must not have unscaled child drawn over it");
      Assert.That(rendered.Argb[(150 * 300) + 150], Is.EqualTo(Color.Red.ToArgb()), "centred scaled child must fill (0, 75, 300, 150)");
    });
  }

  [Test]
  public async Task Given_ColumnAndRowMinMaxBounds_When_Imported_Then_TracksRespectBoundsAndRedistribute() {
    var view = await this.Show("""
      <Grid>
        <Grid.ColumnDefinitions>
          <ColumnDefinition Width="*" MinWidth="200" MaxWidth="Infinity"/>
          <ColumnDefinition Width="*"/>
        </Grid.ColumnDefinitions>
        <Grid.RowDefinitions>
          <RowDefinition Height="*" MaxHeight="60"/>
          <RowDefinition Height="*"/>
        </Grid.RowDefinitions>
        <Button x:Name="a" Grid.Row="0" Grid.Column="0"/>
        <Button x:Name="b" Grid.Row="0" Grid.Column="1"/>
        <Button x:Name="c" Grid.Row="1" Grid.Column="0"/>
      </Grid>
      """, 300, 200);
    using (Assert.EnterMultipleScope()) {
      Assert.That(view["a"], Is.EqualTo(new Rectangle(0, 0, 200, 60)));
      Assert.That(view["b"], Is.EqualTo(new Rectangle(200, 0, 100, 60)));
      Assert.That(view["c"], Is.EqualTo(new Rectangle(0, 60, 200, 140)));
      Assert.That(view.Designer, Does.Contain("MinimumSize = 200").And.Contain("MaximumSize = 60"));
      Assert.That(view.Attention, Does.Not.Contain("MinWidth").And.Not.Contain("MaxWidth").And.Not.Contain("MaxHeight"));
    }
  }

  [Test]
  public async Task Given_SharedSizeGroupAcrossTwoGridsInSharedSizeScope_When_Imported_Then_BothColumnsMatchLargestWidth() {
    var view = await this.Show("""
      <StackPanel x:Name="scope" Grid.IsSharedSizeScope="True">
        <Grid>
          <Grid.ColumnDefinitions>
            <ColumnDefinition SharedSizeGroup="labels"/>
            <ColumnDefinition Width="*"/>
          </Grid.ColumnDefinitions>
          <Button x:Name="a" Width="60" Height="25"/>
          <Button x:Name="b" Grid.Column="1" Height="25"/>
        </Grid>
        <Grid>
          <Grid.ColumnDefinitions>
            <ColumnDefinition Width="Auto" SharedSizeGroup="labels"/>
            <ColumnDefinition Width="*"/>
          </Grid.ColumnDefinitions>
          <Button x:Name="c" Width="140" Height="25"/>
          <Button x:Name="d" Grid.Column="1" Height="25"/>
        </Grid>
      </StackPanel>
      """, 300, 200);
    using (Assert.EnterMultipleScope()) {
      Assert.That(view.Scene.Find("scope")!.IsSharedSizeScope, Is.True);
      Assert.That((view["b"].Left, view["b"].Width), Is.EqualTo((140, 160)));
      Assert.That((view["d"].Left, view["d"].Width), Is.EqualTo((140, 160)));
      Assert.That(view.Designer, Does.Contain("this.scope.IsSharedSizeScope = true;").And.Contain("SharedSizeGroup = \"labels\""));
      Assert.That(view.Attention, Does.Not.Contain("Grid.IsSharedSizeScope").And.Not.Contain("SharedSizeGroup"));
    }
  }

  private const string ThreeColumns = """<Grid.ColumnDefinitions><ColumnDefinition/><ColumnDefinition Width="{0}"/><ColumnDefinition/></Grid.ColumnDefinitions>""";

  private static void Move(View view, string name, int by) => Assert.That(((TableLayoutSplitter)view.Scene.Find(name)!).MoveBy(by), Is.True);

  [TestCase("5", "HorizontalAlignment=\"Stretch\"")]
  [TestCase("Auto", "Width=\"5\" HorizontalAlignment=\"Stretch\"")]
  [TestCase("Auto", "Width=\"5\" HorizontalAlignment=\"Center\" VerticalAlignment=\"Stretch\"")]
  [TestCase("Auto", "Width=\"5\" ResizeBehavior=\"PreviousAndNext\"")]
  public async Task Given_AGridSplitterInItsOwnColumn_When_Moved_Then_TheColumnsBesideItChange(string width, string attributes) {
    var view = await this.Show($"<Grid>{string.Format(ThreeColumns, width)}<Button x:Name=\"a\"/><GridSplitter x:Name=\"bar\" Grid.Column=\"1\" {attributes}/><Button x:Name=\"b\" Grid.Column=\"2\"/></Grid>", 305);
    Assert.That((view["a"], view["bar"], view["b"]), Is.EqualTo((new Rectangle(0, 0, 150, 200), new Rectangle(150, 0, 5, 200), new Rectangle(155, 0, 150, 200))));
    Move(view, "bar", 30);
    Assert.That((view["a"].Width, view["bar"].Left, view["b"].Width), Is.EqualTo((180, 180, 120)));
    view.Resize(605, 200);
    Assert.That((view["a"].Width, view["b"].Width), Is.EqualTo((360, 240)));
    Assert.That(view.Attention, Is.EqualTo(new[] { "Project" }));
  }

  [Test]
  public async Task Given_AGridSplitterInARow_When_Moved_Then_TheRowsBesideItChange() {
    var view = await this.Show("""
      <Grid><Grid.RowDefinitions><RowDefinition/><RowDefinition Height="Auto"/><RowDefinition/></Grid.RowDefinitions>
        <Button x:Name="a"/><GridSplitter x:Name="bar" Grid.Row="1" Height="6" HorizontalAlignment="Stretch"/><Button x:Name="b" Grid.Row="2"/></Grid>
      """, 300, 206);
    Assert.That((view["a"].Height, view["bar"], view["b"].Height), Is.EqualTo((100, new Rectangle(0, 100, 300, 6), 100)));
    Move(view, "bar", -20);
    Assert.That((view["a"].Height, view["b"].Height), Is.EqualTo((80, 120)));
  }

  [Test]
  public async Task Given_AGridSplitterAtTheEdgeOfAColumnWithContent_Then_BothStayInTheColumnAndItResizesItAndTheNext() {
    // The splitter of WPF is at the right unless something else is said.
    var view = await this.Show("""
      <Grid><Grid.ColumnDefinitions><ColumnDefinition Width="100"/><ColumnDefinition/></Grid.ColumnDefinitions>
        <Button x:Name="a" Margin="0,0,5,0"/><GridSplitter x:Name="bar" Width="5"/><Button x:Name="b" Grid.Column="1"/></Grid>
      """);
    Assert.That((view["a"], view["bar"], view["b"]), Is.EqualTo((new Rectangle(0, 0, 95, 200), new Rectangle(95, 0, 5, 200), new Rectangle(100, 0, 200, 200))));
    Move(view, "bar", 40);
    Assert.That((view["a"].Width, view["bar"].Left, view["b"].Width), Is.EqualTo((135, 135, 160)));
    Assert.That(view.Attention, Is.EqualTo(new[] { "Project" }));
  }

  [Test]
  public async Task Given_WhatAGridSplitterSets_Then_ItIsConverted_And_ItsPreviewIsReported() {
    var view = await this.Show("""
      <Grid><GridSplitter x:Name="a" ResizeDirection="Rows" ResizeBehavior="CurrentAndNext" DragIncrement="4" KeyboardIncrement="20" ShowsPreview="True"/>
        <GridSplitter x:Name="b" Grid.Row="1" Width="200" Height="5" HorizontalAlignment="Stretch"/></Grid>
      """);
    var (a, b) = ((TableLayoutSplitter)view.Scene.Find("a")!, (TableLayoutSplitter)view.Scene.Find("b")!);
    using (Assert.EnterMultipleScope()) {
      Assert.That((a.ResizeDirection, a.ResizeBehavior, a.DragIncrement, a.KeyboardIncrement), Is.EqualTo((TableResizeDirection.Rows, TableResizeBehavior.CurrentAndNext, 4, 20)));
      Assert.That(b.ResizeDirection, Is.EqualTo(TableResizeDirection.Rows), "wider than high");
      Assert.That(view.Reported, Does.Contain("ShowsPreview"));
    }
  }

  [Test]
  public async Task Given_TracksWithLimits_Then_NothingOfThemIsReported() {
    var view = await this.Show("""
      <Grid><Grid.ColumnDefinitions><ColumnDefinition MinWidth="40" SharedSizeGroup="a"/><ColumnDefinition/></Grid.ColumnDefinitions>
        <GridSplitter x:Name="split"/></Grid>
      """);
    using (Assert.EnterMultipleScope()) {
      Assert.That(view.Attention, Is.EqualTo(new[] { "Project" }));
      Assert.That(view.Scene.Find("split"), Is.TypeOf<TableLayoutSplitter>());
    }
  }
}
