namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#110: a new file is written in canonical WinForms order, deterministically.</summary>
[TestFixture]
internal sealed class DesignCanonicalTests {
  private static DesignDocument Sample() {
    var doc = DesignDocument.Create("MainForm", "Form", "Sample");
    doc.AddComponent("ok", "Button", DesignDocument.RootName);
    doc.SetProperty("ok", "Text", DesignValue.String("OK"));
    doc.AddEventHandler("ok", "Click", "ok_Click");
    doc.SetProperty(DesignDocument.RootName, "Text", DesignValue.String("Main"));
    return doc;
  }

  [Test]
  public void Given_NewDocument_When_Written_Then_ItIsInCanonicalOrder()
    => Assert.That(Sample().Write(), Is.EqualTo("""
      namespace Sample;

      partial class MainForm
      {
          private void InitializeComponent()
          {
              this.ok = new Button();
              this.SuspendLayout();
              //
              // ok
              //
              this.ok.Text = "OK";
              this.ok.Click += this.ok_Click;
              //
              // MainForm
              //
              this.Controls.Add(this.ok);
              this.Text = "Main";
              this.ResumeLayout(false);
          }

          private Button ok;
      }

      """.Replace("\r\n", "\n")));

  [Test]
  public void Given_NewEmptyDocumentWithoutNamespace_When_Written_Then_OnlyTheLayoutPairIsEmitted()
    => Assert.That(DesignDocument.Create("Pane", "UserControl").Write(), Is.EqualTo("partial class Pane\n{\n    private void InitializeComponent()\n    {\n        this.SuspendLayout();\n        this.ResumeLayout(false);\n    }\n}\n"));

  [Test]
  public void Given_NewDocument_When_WrittenWithCrLf_Then_EveryLineEndIsCrLf() {
    var doc = DesignDocument.Create("MainForm", "Form", "Sample", "\r\n");
    doc.AddComponent("ok", "Button", DesignDocument.RootName);

    var written = doc.Write();

    Assert.That(written.Replace("\r\n", ""), Does.Not.Contain("\n"));
  }

  [Test]
  public void Given_NewDocument_When_WrittenAndReParsed_Then_TheModelAndTheTextRoundTrip() {
    var written = Sample().Write();
    var again = DesignDocument.Parse(written);

    Assert.That(again.Diagnostics, Is.Empty);
    Assert.That(again.RootType, Is.EqualTo("Form"));
    Assert.That(again.FindComponent("ok")!.Events.Single().Handler, Is.EqualTo("ok_Click"));
    Assert.That(again.Write(), Is.EqualTo(written));
  }

  [Test]
  public void Given_NewDocument_When_Created_Then_RootTypeAndHeaderAreSet() {
    var doc = DesignDocument.Create("Pane", "UserControl", "N");

    Assert.That((doc.RootType, doc.Header.Name, doc.Header.Namespace, doc.HasInitializeComponent), Is.EqualTo(("UserControl", "Pane", "N", true)));
  }

  [TestCase("", "Form")]
  [TestCase("1x", "Form")]
  [TestCase("F", "")]
  public void Given_InvalidNames_When_Created_Then_Throws(string name, string root)
    => Assert.That(() => DesignDocument.Create(name, root), Throws.ArgumentException);
}
