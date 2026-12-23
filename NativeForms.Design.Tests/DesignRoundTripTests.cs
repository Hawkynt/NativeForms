namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>
/// #110: parse → write without an edit gives back exactly the input, byte for byte, for every shape of
/// file the parser accepts — including the shapes the designer cannot model.
/// </summary>
[TestFixture]
internal sealed class DesignRoundTripTests {
  private static IEnumerable<TestCaseData> Files() {
    foreach (var (name, text) in new[] {
      ("WinForms", Samples.WinForms),
      ("HandFormatted", Samples.HandFormatted),
      ("Empty", Samples.Empty),
      ("Missing", Samples.Missing),
      ("Generic", Samples.Generic),
      ("Nested5", Samples.Nested(5)),
    }) {
      yield return new TestCaseData(Samples.ToLf(text)).SetArgDisplayNames(name + "-LF");
      yield return new TestCaseData(Samples.ToCrLf(text)).SetArgDisplayNames(name + "-CRLF");
    }
  }

  [TestCaseSource(nameof(Files))]
  public void Given_File_When_ParsedAndWrittenUnchanged_Then_OutputEqualsInput(string text)
    => Assert.That(DesignDocument.Parse(text).Write(), Is.EqualTo(text));

  [Test]
  public void Given_FiveHundredControls_When_ParsedAndWrittenUnchanged_Then_OutputEqualsInput() {
    var text = Samples.Many(500);
    var doc = DesignDocument.Parse(text);

    Assert.That(doc.Components.Count, Is.EqualTo(500));
    Assert.That(doc.RootComponent.Children.Count, Is.EqualTo(500));
    Assert.That(doc.Write(), Is.EqualTo(text));
  }

  [Test]
  public void Given_FileWithoutTrailingNewlineOrWithBom_When_WrittenUnchanged_Then_OutputEqualsInput() {
    var text = "\uFEFFpartial class F { private void InitializeComponent() { this.ok = new Button(); } private Button ok; }";

    Assert.That(DesignDocument.Parse(text).Write(), Is.EqualTo(text));
  }

  [Test]
  public void Given_UnicodeAndVerbatimNames_When_WrittenUnchanged_Then_OutputEqualsInput() {
    const string text = "partial class F {\n  private void InitializeComponent() {\n    this.@class = new Button();\n    this.knöpfchen = new Button();\n  }\n  private Button @class;\n  private Button knöpfchen;\n}\n";

    Assert.That(DesignDocument.Parse(text).Write(), Is.EqualTo(text));
  }

  [Test]
  public void Given_ParsedDocument_When_WrittenTwice_Then_BothWritesAreIdentical() {
    var doc = DesignDocument.Parse(Samples.ToLf(Samples.WinForms));
    doc.SetProperty("button1", "Text", DesignValue.String("Go"));

    Assert.That(doc.Write(), Is.EqualTo(doc.Write()));
  }

  [Test]
  public void Given_WrittenEdit_When_ReParsed_Then_TheModelAgrees() {
    var doc = DesignDocument.Parse(Samples.ToLf(Samples.WinForms));
    doc.SetProperty("button1", "Text", DesignValue.String("Go"));
    doc.AddComponent("check1", "CheckBox", "panel1");
    doc.SetProperty("check1", "Text", DesignValue.String("Remember"));

    var again = DesignDocument.Parse(doc.Write());

    Assert.That(again.Diagnostics, Is.Empty);
    Assert.That(again.FindComponent("button1")!.Properties.Single(p => p.Name == "Text").Value.Code, Is.EqualTo("\"Go\""));
    Assert.That(again.FindComponent("check1")!.Parent!.Name, Is.EqualTo("panel1"));
    Assert.That(again.FindComponent("check1")!.Properties.Single().Value.Code, Is.EqualTo("\"Remember\""));
  }

  [Test]
  public void Given_ACommonDialogInTheTray_When_ItsOptionsAreEdited_Then_TheFileKeepsThem() {
    const string text = "partial class F {\n  private void InitializeComponent() {\n    this.save = new SaveFileDialog();\n    this.save.DefaultExt = \"txt\";\n  }\n  private SaveFileDialog save;\n}\n";
    var doc = DesignDocument.Parse(text);
    Assert.That(doc.Write(), Is.EqualTo(text));

    doc.SetProperty("save", "OverwritePrompt", DesignValue.Parse("false"));
    doc.SetProperty("save", "Tag", DesignValue.String("export"));
    var again = DesignDocument.Parse(doc.Write());

    Assert.Multiple(() => {
      Assert.That(again.Diagnostics, Is.Empty);
      var properties = again.FindComponent("save")!.Properties.ToDictionary(p => p.Name, p => p.Value.Code);
      Assert.That(properties["DefaultExt"], Is.EqualTo("\"txt\""));
      Assert.That(properties["OverwritePrompt"], Is.EqualTo("false"));
      Assert.That(properties["Tag"], Is.EqualTo("\"export\""));
    });
  }
}
