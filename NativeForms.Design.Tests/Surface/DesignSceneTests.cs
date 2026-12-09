using System.Drawing;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#112: the document replayed onto real, inert NativeForms controls through the catalog.</summary>
[TestFixture]
internal sealed class DesignSceneTests {
  private static DesignScene Build(string text) => DesignScene.Build(DesignDocument.Parse(text), ToolkitCatalog.Catalog);

  [Test]
  public void Given_Document_When_Built_Then_EveryControlIsARealToolkitControlWithItsProperties() {
    var scene = Build(SurfaceSamples.Editor);
    var button = scene.Find("button1");

    Assert.Multiple(() => {
      Assert.That(button, Is.TypeOf<Button>());
      Assert.That(button!.Text, Is.EqualTo("OK"));
      Assert.That(button.Bounds, Is.EqualTo(new Rectangle(20, 20, 75, 23)));
      Assert.That(scene.Find("panel1"), Is.TypeOf<Panel>());
      Assert.That(scene.Find("label1"), Is.TypeOf<Label>());
    });
  }

  [Test]
  public void Given_Form_When_Built_Then_TheRootTakesItsClientSizeAndCaption() {
    var scene = Build(SurfaceSamples.Editor);
    Assert.Multiple(() => {
      Assert.That(scene.Root.Size, Is.EqualTo(new Size(400, 300)));
      Assert.That(scene.RootText, Is.EqualTo("Editor"));
      Assert.That(scene.Find(DesignDocument.RootName), Is.SameAs(scene.Root));
      Assert.That(scene.NameOf(scene.Root), Is.EqualTo(DesignDocument.RootName));
    });
  }

  [Test]
  public void Given_FormWithoutSize_When_Built_Then_TheDefaultSize() {
    var scene = DesignScene.Build(DesignDocument.Create("Empty"), ToolkitCatalog.Catalog);
    Assert.That(scene.Root.Size, Is.EqualTo(DesignScene.DefaultRootSize));
  }

  [Test]
  public void Given_FormSizedBySizeOnly_When_Built_Then_ThatSize() {
    var scene = Build(SurfaceSamples.Editor.Replace("this.ClientSize", "this.Size"));
    Assert.That(scene.Root.Size, Is.EqualTo(new Size(400, 300)));
  }

  [Test]
  public void Given_NonVisualComponent_When_Built_Then_ItIsInTheTrayNotOnTheForm() {
    var scene = Build(SurfaceSamples.Editor);
    Assert.Multiple(() => {
      Assert.That(scene.Tray.Select(c => c.Name), Is.EqualTo(new[] { "timer1" }));
      Assert.That(scene.Contains("timer1"), Is.False);
    });
  }

  [Test]
  public void Given_DockAndAnchor_When_Built_Then_TheToolkitLayoutAppliesThemLive() {
    var scene = Build(SurfaceSamples.Docked);
    Assert.Multiple(() => {
      Assert.That(scene.Find("top")!.Bounds, Is.EqualTo(new Rectangle(0, 0, 300, 40)));
      Assert.That(scene.Find("fill")!.Bounds, Is.EqualTo(new Rectangle(0, 40, 300, 160)));
      Assert.That(scene.Find("ok")!.Location, Is.EqualTo(new Point(200, 8)));
    });
  }

  [Test]
  public void Given_NestedControl_When_Asked_Then_BoundsAndParentAreInSurfaceCoordinates() {
    var scene = Build(SurfaceSamples.Docked);
    Assert.Multiple(() => {
      Assert.That(scene.ParentOf("ok"), Is.EqualTo("top"));
      Assert.That(scene.ParentOf("top"), Is.EqualTo(DesignDocument.RootName));
      Assert.That(scene.ParentOf(DesignDocument.RootName), Is.Null);
      Assert.That(scene.BoundsOf("fill"), Is.EqualTo(new Rectangle(0, 40, 300, 160)));
      Assert.That(scene.ChildrenOf("top"), Is.EqualTo(new[] { "ok" }));
      Assert.That(scene.ChildrenOf(DesignDocument.RootName), Is.EqualTo(new[] { "fill", "top" }));
      Assert.That(scene.BoundsOf("nosuch"), Is.EqualTo(Rectangle.Empty));
    });
  }

  [Test]
  public void Given_UnknownType_When_Built_Then_ALabelledPlaceholderAtItsBounds() {
    var scene = Build(SurfaceSamples.Editor.Replace("new Button()", "new Acme.Gauge()").Replace("private Button button1", "private Acme.Gauge button1"));
    var placeholder = scene.Find("button1");
    Assert.Multiple(() => {
      Assert.That(placeholder, Is.TypeOf<DesignPlaceholder>());
      Assert.That(((DesignPlaceholder)placeholder!).TypeName, Is.EqualTo("Acme.Gauge"));
      Assert.That(placeholder.Bounds, Is.EqualTo(new Rectangle(20, 20, 75, 23)));
    });
  }

  [Test]
  public void Given_PortedWinFormsTypeNames_When_Built_Then_TheyResolveToToolkitControls() {
    var scene = Build(Samples.ToLf(Samples.WinForms));
    Assert.Multiple(() => {
      Assert.That(scene.Find("button1"), Is.TypeOf<Button>());
      Assert.That(scene.Find("button1")!.Anchor, Is.EqualTo(AnchorStyles.Bottom | AnchorStyles.Right));
      Assert.That(scene.Find("button1")!.BackColor.ToArgb(), Is.EqualTo(Color.FromArgb(255, 128, 0).ToArgb()));
      Assert.That(scene.ParentOf("button1"), Is.EqualTo("panel1"));
    });
  }

  [Test]
  public void Given_HiddenControl_When_Built_Then_TheDesignerStillShowsIt() {
    var scene = Build(SurfaceSamples.Editor.Replace("this.button1.Text = \"OK\";", "this.button1.Text = \"OK\";\n        this.button1.Visible = false;"));
    Assert.That(scene.Find("button1")!.Visible, Is.True);
  }

  [Test]
  public void Given_ValueTheControlCannotTake_When_Built_Then_TheDefaultStays() {
    var scene = Build(SurfaceSamples.Editor.Replace("this.button1.Text = \"OK\";", "this.button1.Text = DockStyle.Fill;"));
    Assert.That(scene.Find("button1")!.Text, Is.Not.EqualTo("OK"));
  }

  [TestCase(30, 30, "button1")]
  [TestCase(5, 5, DesignDocument.RootName)]
  [TestCase(210, 30, "panel1")]
  [TestCase(399, 299, DesignDocument.RootName)]
  public void Given_Point_When_HitTested_Then_TheDeepestComponentThere(int x, int y, string expected)
    => Assert.That(Build(SurfaceSamples.Editor).HitTest(new(x, y)), Is.EqualTo(expected));

  [TestCase(-1, 5)]
  [TestCase(400, 5)]
  [TestCase(5, 300)]
  public void Given_PointOffTheForm_When_HitTested_Then_Nothing(int x, int y)
    => Assert.That(Build(SurfaceSamples.Editor).HitTest(new(x, y)), Is.Null);

  [Test]
  public void Given_NestedControl_When_HitTested_Then_TheChildNotItsContainer() {
    var scene = Build(SurfaceSamples.Docked);
    Assert.Multiple(() => {
      Assert.That(scene.HitTest(new(210, 10)), Is.EqualTo("ok"));
      Assert.That(scene.HitTest(new(10, 10)), Is.EqualTo("top"));
      Assert.That(scene.HitTest(new(10, 100)), Is.EqualTo("fill"));
    });
  }

  [Test]
  public void Given_Point_When_AContainerIsWanted_Then_TheDeepestContainerNotAButton() {
    var scene = Build(SurfaceSamples.Docked);
    Assert.Multiple(() => {
      Assert.That(scene.ContainerAt(new(210, 10)), Is.EqualTo("top"));
      Assert.That(scene.ContainerAt(new(10, 100)), Is.EqualTo("fill"));
      Assert.That(scene.ContainerAt(new(10, 100), ["fill"]), Is.EqualTo(DesignDocument.RootName));
      Assert.That(scene.ContainerAt(new(-5, 0)), Is.Null);
      Assert.That(scene.IsContainer("ok"), Is.False);
      Assert.That(scene.IsContainer(DesignDocument.RootName), Is.True);
    });
  }

  [Test]
  public void Given_Rebuild_When_TheDocumentChanged_Then_TheSceneFollowsIt() {
    var doc = DesignDocument.Parse(SurfaceSamples.Editor);
    doc.SetProperty("button1", "Text", DesignValue.String("Go"));
    Assert.That(DesignScene.Build(doc, ToolkitCatalog.Catalog).Find("button1")!.Text, Is.EqualTo("Go"));
  }

  [Test]
  public void Given_Null_When_Built_Then_Refused() {
    Assert.Multiple(() => {
      Assert.Throws<ArgumentNullException>(() => DesignScene.Build(null!, ToolkitCatalog.Catalog));
      Assert.Throws<ArgumentNullException>(() => DesignScene.Build(DesignDocument.Create("X"), null!));
    });
  }
}
