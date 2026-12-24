namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>
/// #441: the help, accessibility and drag-feedback events and the live-region setting reach the designer —
/// listed by the catalog, edited in the property grid, written into <c>InitializeComponent</c> and read back
/// into the live preview.
/// </summary>
[TestFixture]
internal sealed class DesignAssistanceMembersTests {
  private const string Designer = """
    partial class Status {
      private void InitializeComponent() {
        this.state = new Label();
        this.SuspendLayout();
        this.state.Name = "state";
        this.Controls.Add(this.state);
        this.ResumeLayout(false);
      }
      private Label state;
    }

    """;

  [TestCase("ChangeUICues")]
  [TestCase("GiveFeedback")]
  [TestCase("MouseCaptureChanged")]
  [TestCase("QueryAccessibilityHelp")]
  [TestCase("QueryContinueDrag")]
  public void The_catalog_offers_the_event_on_every_control(string @event) {
    Assert.Multiple(() => {
      Assert.That(ToolkitCatalog.Catalog.Find("Label")!.FindEvent(@event), Is.Not.Null);
      Assert.That(ToolkitCatalog.Catalog.Find("Panel")!.FindEvent(@event), Is.Not.Null);
    });
  }

  [TestCase("Label")]
  [TestCase("LinkLabel")]
  public void The_catalog_offers_LiveSetting(string type) => Assert.That(ToolkitCatalog.Catalog.Find(type)!.FindProperty("LiveSetting"), Is.Not.Null);

  [Test]
  public void LiveSetting_is_a_choice_that_is_written_and_read_back_into_the_preview() {
    var inspector = InspectorSamples.Inspector(Designer, null, "state");
    Assert.Multiple(() => {
      Assert.That(inspector.PropertyRows.Row("LiveSetting").Editor, Is.EqualTo(PropertyGridEditor.Choice));
      Assert.That(inspector.PropertyRows.Row("LiveSetting").Choices, Is.EqualTo(new[] { "Off", "Polite", "Assertive" }));
      Assert.That(inspector.PropertyRows.Row("LiveSetting").Get(), Is.EqualTo("Off"));
      Assert.That(inspector.EventRows.Select(r => r.Name), Does.Contain("QueryAccessibilityHelp"));
    });

    Assert.That(inspector.SetValue("LiveSetting", "Polite"), Is.True);

    var written = inspector.Surface.History.Text;
    var reparsed = DesignDocument.Parse(written);
    var state = (Label)DesignScene.Build(reparsed, ToolkitCatalog.Catalog).Find("state")!;
    Assert.Multiple(() => {
      Assert.That(written, Does.Contain("AutomationLiveSetting.Polite"));
      Assert.That(reparsed.Write(), Is.EqualTo(written));
      Assert.That(state.LiveSetting, Is.EqualTo(AutomationLiveSetting.Polite));
    });
  }
}
