namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#113: <see cref="DesignDocument.SetParent"/> moves only the <c>Controls.Add</c> of a control.</summary>
[TestFixture]
internal sealed class DesignSetParentTests {
  [Test]
  public void Given_AControlOnTheForm_When_MovedIntoAPanel_Then_OnlyItsControlsAddMoves() {
    var doc = DesignDocument.Parse(InspectorSamples.Editor);
    Assert.That(doc.SetParent("label1", "panel1"), Is.True);

    var expected = InspectorSamples.Editor
      .Replace("        this.Controls.Add(this.label1);\n", "")
      .Replace("        this.panel1.Size = new Size(150, 120);\n", "        this.panel1.Size = new Size(150, 120);\n        this.panel1.Controls.Add(this.label1);\n");
    Assert.Multiple(() => {
      Assert.That(doc.Write(), Is.EqualTo(expected));
      Assert.That(doc.FindComponent("label1")!.Parent!.Name, Is.EqualTo("panel1"));
    });
  }

  [Test]
  public void Given_AnAddRange_When_OneElementMovesOut_Then_OnlyThatElementIsCut() {
    const string text = """
      partial class F
      {
          private void InitializeComponent()
          {
              this.a = new Button();
              this.b = new Button();
              this.p = new Panel();
              this.Controls.AddRange(new Control[] { this.a, this.b, this.p });
          }

          private Button a;
          private Button b;
          private Panel p;
      }
      """;
    var doc = DesignDocument.Parse(text);
    doc.SetParent("b", "p");
    var written = doc.Write();
    Assert.Multiple(() => {
      Assert.That(written, Does.Contain("this.Controls.AddRange(new Control[] { this.a, this.p });"));
      Assert.That(written, Does.Contain("this.p.Controls.Add(this.b);"));
    });
  }

  [Test]
  public void Given_ThePresentParent_When_Set_Then_False()
    => Assert.That(DesignDocument.Parse(InspectorSamples.Editor).SetParent("button1", DesignDocument.RootName), Is.False);

  [TestCase("this", "panel1")]
  [TestCase("nosuch", "panel1")]
  [TestCase("button1", "nosuch")]
  [TestCase("panel1", "panel1")]
  public void Given_AnInvalidMove_When_Set_Then_ArgumentException(string name, string parent)
    => Assert.Throws<ArgumentException>(() => DesignDocument.Parse(InspectorSamples.Editor).SetParent(name, parent));

  [Test]
  public void Given_AnUnparentedComponent_When_GivenAParent_Then_ItGetsAControlsAdd() {
    var doc = DesignDocument.Parse(InspectorSamples.Editor);
    Assert.That(doc.SetParent("timer1", "panel1"), Is.True);
    Assert.That(doc.Write(), Does.Contain("this.panel1.Controls.Add(this.timer1);"));
  }
}
