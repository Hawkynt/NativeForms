namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#112: a dropped component gets the first free name of the form <c>button1</c>, <c>button2</c>, ….</summary>
[TestFixture]
internal sealed class DesignNamesTests {
  private static DesignDocument Editor() => DesignDocument.Parse(SurfaceSamples.Editor);

  [Test]
  public void Given_NoneOfTheType_When_Named_Then_One()
    => Assert.That(DesignNames.Unique(Editor(), "CheckBox"), Is.EqualTo("checkBox1"));

  [Test]
  public void Given_OneTaken_When_Named_Then_TheNextNumber()
    => Assert.That(DesignNames.Unique(Editor(), "Button"), Is.EqualTo("button2"));

  [Test]
  public void Given_AGap_When_Named_Then_TheGapIsFilled() {
    var doc = Editor();
    doc.AddComponent("button3", "Button", DesignDocument.RootName);
    Assert.That(DesignNames.Unique(doc, "Button"), Is.EqualTo("button2"));
  }

  [Test]
  public void Given_FullAndGenericNames_When_Named_Then_TheSimpleNameCounts() {
    Assert.Multiple(() => {
      Assert.That(DesignNames.Unique(Editor(), "Hawkynt.NativeForms.Button"), Is.EqualTo("button2"));
      Assert.That(DesignNames.Unique(Editor(), "Sample.Gauge<int>"), Is.EqualTo("gauge1"));
    });
  }

  [Test]
  public void Given_ANameTakenByAPlainField_When_Named_Then_Skipped() {
    var doc = DesignDocument.Parse("""
      partial class F
      {
          private void InitializeComponent() { }
          private int label1;
      }
      """);
    Assert.That(DesignNames.Unique(doc, "Label"), Is.EqualTo("label2"));
  }

  [TestCase("")]
  [TestCase(" ")]
  [TestCase("Sample.")]
  public void Given_NoTypeName_When_Named_Then_Refused(string typeName)
    => Assert.Throws<ArgumentException>(() => DesignNames.Unique(Editor(), typeName));

  [Test]
  public void Given_NameInUse_When_Asked_Then_TheDocumentKnows() {
    var doc = Editor();
    Assert.Multiple(() => {
      Assert.That(doc.IsNameInUse("button1"), Is.True);
      Assert.That(doc.IsNameInUse(DesignDocument.RootName), Is.True);
      Assert.That(doc.IsNameInUse("components"), Is.True);
      Assert.That(doc.IsNameInUse("button9"), Is.False);
    });
  }
}
