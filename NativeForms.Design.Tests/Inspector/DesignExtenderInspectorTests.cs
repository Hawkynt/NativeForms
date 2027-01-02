namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#590: the property grid shows a provider's extender properties on the controls it extends, as "ToolTip on tips".</summary>
[TestFixture]
internal sealed class DesignExtenderInspectorTests {
  private static DesignInspector Inspect(params string[] selection) => InspectorSamples.Inspector(DesignExtenderTests.Form, null, selection);

  [Test]
  public void Given_AnExtendedControl_When_Inspected_Then_EveryProvidersPropertiesShowWithTheirValues() {
    var rows = Inspect("name").PropertyRows;
    Assert.Multiple(() => {
      Assert.That(rows.Row("ToolTip on tips").Get(), Is.Empty, "no tip set: the provider's default");
      Assert.That(rows.Row("Error on errors").Get(), Is.EqualTo("Required"));
      Assert.That(rows.Row("IconAlignment on errors").Get(), Is.EqualTo("MiddleLeft"));
      Assert.That(rows.Row("IconAlignment on errors").Editor, Is.EqualTo(PropertyGridEditor.Choice));
      Assert.That(rows.Row("IconPadding on errors").Get(), Is.EqualTo("2"));
      Assert.That(rows.Row("HelpNavigator on help").Get(), Is.EqualTo("Topic"));
      Assert.That(rows.Row("ShowHelp on help").Editor, Is.EqualTo(PropertyGridEditor.Boolean));
      Assert.That(rows.Row("HelpKeyword on help").Get(), Is.Empty);
      var names = rows.Select(r => r.Name).ToList();
      Assert.That(names.IndexOf("ToolTip on tips"), Is.GreaterThan(names.IndexOf("TabStop")).And.LessThan(names.IndexOf("Visible")), "in name order");
    });
  }

  [Test]
  public void Given_TheProviderItselfOrANonControl_When_Inspected_Then_ItHasNoExtenderRows() {
    Assert.Multiple(() => {
      Assert.That(Inspect("tips").PropertyRows.Select(r => r.Name), Has.None.Contains(" on "));
      Assert.That(Inspect("errors").PropertyRows.Select(r => r.Name), Has.None.Contains(" on "));
    });
  }

  [Test]
  public void Given_AnExtenderRow_When_Edited_Then_TheCallIsWrittenAndUndoable() {
    var inspector = Inspect("name");
    var before = inspector.Surface.History.Text;
    inspector.PropertyRows.Row("ToolTip on tips").Set!("Who you are");
    var after = inspector.Surface.History.Text;
    Assert.Multiple(() => {
      Assert.That(after, Does.Contain("this.tips.SetToolTip(this.name, \"Who you are\");"));
      Assert.That(inspector.PropertyRows.Row("ToolTip on tips").Get(), Is.EqualTo("Who you are"));
    });

    inspector.Surface.Undo();
    Assert.That(inspector.Surface.History.Text, Is.EqualTo(before));
  }

  [Test]
  public void Given_AnExtenderRow_When_SetToTheDefaultOrReset_Then_TheCallGoes() {
    var inspector = Inspect("name");
    inspector.PropertyRows.Row("IconAlignment on errors").Set!("MiddleRight");
    Assert.That(inspector.Surface.History.Text, Does.Not.Contain("SetIconAlignment"), "MiddleRight is the provider's default");

    Assert.That(inspector.CanReset("Error on errors"), Is.True);
    Assert.That(inspector.Reset("Error on errors"), Is.True);
    Assert.Multiple(() => {
      Assert.That(inspector.Surface.History.Text, Does.Not.Contain("SetError"));
      Assert.That(inspector.CanReset("Error on errors"), Is.False);
      Assert.That(inspector.PropertyRows.Row("Error on errors").Get(), Is.Empty);
    });
  }

  [Test]
  public void Given_TwoControls_When_Inspected_Then_TheExtenderRowIsCommonAndEditsBoth() {
    var inspector = Inspect("name", "save");
    Assert.That(inspector.PropertyRows.Row("ToolTip on tips").Get(), Is.Empty, "the values differ");
    inspector.PropertyRows.Row("ToolTip on tips").Set!("Same");
    var doc = DesignDocument.Parse(inspector.Surface.History.Text);
    Assert.Multiple(() => {
      Assert.That(doc.FindComponent("name")!.ExtenderProperties.Single(p => p.Provider == "tips").Value, Is.EqualTo(DesignValue.String("Same")));
      Assert.That(doc.FindComponent("save")!.ExtenderProperties.Single().Value, Is.EqualTo(DesignValue.String("Same")));
      Assert.That(inspector.PropertyRows.Row("ToolTip on tips").Get(), Is.EqualTo("Same"));
    });
  }

  [Test]
  public void Given_TheForm_When_Inspected_Then_ItsToolTipShows()
    => Assert.That(Inspect(DesignDocument.RootName).PropertyRows.Row("ToolTip on tips").Get(), Is.EqualTo("The entry form"));

  private const string Code = """
    namespace Shop;

    public partial class Entry : Form
    {
        public Entry() => this.InitializeComponent();
    }
    """;

  [Test]
  public void Given_ASession_When_Saved_Then_TheExtenderCallsStayAsTheyAre() {
    var session = DesignSession.Open(DesignExtenderTests.Form, Code, designerFileName: "Entry.Designer.cs");
    var result = session.Commands.Execute("code.relocate");
    Assert.Multiple(() => {
      Assert.That(result.Changed, Is.False, "nothing to move: the calls are UI initialization");
      Assert.That(session.History.Text, Is.EqualTo(DesignExtenderTests.Form));
    });
  }

  [Test]
  public void Given_ASession_When_TheProviderOrAControlIsDeleted_Then_TheirCallsGo() {
    var session = DesignSession.Open(DesignExtenderTests.Form, Code, designerFileName: "Entry.Designer.cs");
    session.Commands.Execute("component.remove", """{ "components": [ "help" ] }""");
    Assert.That(session.History.Text, Does.Not.Contain("help"));
    session.Commands.Execute("component.remove", """{ "components": [ "save" ] }""");
    Assert.Multiple(() => {
      Assert.That(session.History.Text, Does.Not.Contain("this.save"));
      Assert.That(session.History.Text, Does.Contain("this.tips.SetToolTip(this, \"The entry form\");"));
      Assert.That(DesignDocument.Parse(session.History.Text).Statements.Where(s => s.Kind == DesignStatementKind.Opaque), Is.Empty);
    });
  }

  [Test]
  public void Given_ASession_When_TheProviderIsRenamed_Then_ItsCallsFollow() {
    var session = DesignSession.Open(DesignExtenderTests.Form, Code, designerFileName: "Entry.Designer.cs");
    session.Commands.Execute("component.rename", """{ "component": "tips", "name": "hints" }""");
    var doc = DesignDocument.Parse(session.History.Text);
    Assert.That(doc.FindComponent("save")!.ExtenderProperties.Single().DisplayName, Is.EqualTo("ToolTip on hints"));
  }

  [Test]
  public void Given_TheExtenderCommand_When_TheProviderDoesNotExtendTheTarget_Then_ItIsRefused() {
    var inspector = Inspect("name");
    Assert.Multiple(() => {
      Assert.That(() => inspector.Surface.Commands.Execute("extender.set", """{ "component": "tips", "provider": "tips", "property": "ToolTip", "value": "x" }"""),
        Throws.InstanceOf<DesignerCommandException>());
      Assert.That(() => inspector.Surface.Commands.Execute("extender.set", """{ "component": "name", "provider": "tips", "property": "Nope", "value": "x" }"""),
        Throws.InstanceOf<DesignerCommandException>());
    });
  }
}
