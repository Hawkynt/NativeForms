namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>
/// #590: extender properties (<c>this.toolTip1.SetToolTip(this.button1, "…")</c>, ErrorProvider, HelpProvider) are
/// modelled, edited and written back in the extended control's block; they go with the provider and with the control.
/// </summary>
[TestFixture]
internal sealed class DesignExtenderTests {
  // A Windows checkout may give this file \r\n line ends; the edits below splice and split on \n.
  internal static readonly string Form = """
    namespace Shop;

    partial class Entry
    {
        private void InitializeComponent()
        {
            this.components = new System.ComponentModel.Container();
            this.name = new TextBox();
            this.save = new Button();
            this.tips = new ToolTip(this.components);
            this.errors = new ErrorProvider(this.components);
            this.help = new HelpProvider();
            this.SuspendLayout();
            //
            // name
            //
            this.name.Location = new Point(12, 12);
            this.name.Name = "name";
            this.errors.SetError(this.name, "Required");
            this.errors.SetIconAlignment(this.name, ErrorIconAlignment.MiddleLeft);
            this.errors.SetIconPadding(this.name, 2);
            this.help.SetHelpString(this.name, "Your full name");
            this.help.SetHelpNavigator(this.name, HelpNavigator.Topic);
            this.help.SetShowHelp(this.name, true);
            //
            // save
            //
            this.save.Location = new Point(12, 40);
            this.save.Name = "save";
            this.save.Text = "Save";
            this.tips.SetToolTip(this.save, "Saves the entry");
            //
            // tips
            //
            this.tips.IsBalloon = true;
            //
            // Entry
            //
            this.Controls.Add(this.save);
            this.Controls.Add(this.name);
            this.Name = "Entry";
            this.tips.SetToolTip(this, "The entry form");
            this.ResumeLayout(false);
        }

        private System.ComponentModel.IContainer components;
        private TextBox name;
        private Button save;
        private ToolTip tips;
        private ErrorProvider errors;
        private HelpProvider help;
    }
    """.ReplaceLineEndings("\n");

  private const string I = "        ";

  private static DesignDocument Parse() => DesignDocument.Parse(Form);

  [Test]
  public void Given_ExtenderCalls_When_Parsed_Then_TheyAreExtenderStatementsOfTheExtendedControls() {
    var doc = Parse();
    var name = doc.FindComponent("name")!.ExtenderProperties;
    Assert.Multiple(() => {
      Assert.That(doc.Statements.Where(s => s.Kind == DesignStatementKind.Opaque), Is.Empty, "nothing is read-only");
      Assert.That(name.Select(p => p.DisplayName), Is.EqualTo(new[] {
        "Error on errors", "IconAlignment on errors", "IconPadding on errors", "HelpString on help", "HelpNavigator on help", "ShowHelp on help",
      }));
      Assert.That(name[1].Value, Is.EqualTo(new DesignValue(DesignValueKind.Enum, "ErrorIconAlignment.MiddleLeft")));
      Assert.That(doc.FindComponent("save")!.ExtenderProperties.Single(), Is.EqualTo(new DesignExtenderProperty("tips", "ToolTip", "save", DesignValue.String("Saves the entry"))));
      Assert.That(doc.RootComponent.ExtenderProperties.Single().Value, Is.EqualTo(DesignValue.String("The entry form")), "the form is extended through this");
      Assert.That(doc.FindComponent("tips")!.Properties.Select(p => p.Name), Is.EqualTo(new[] { "IsBalloon" }), "the provider keeps its own properties only");
    });
  }

  [Test]
  public void Given_AnUnchangedDocument_When_Written_Then_ItIsByteForByteTheSame()
    => Assert.That(Parse().Write(), Is.EqualTo(Form));

  [Test]
  public void Given_AnExistingExtenderValue_When_Changed_Then_OnlyItsValueChanges() {
    var doc = Parse();
    doc.SetExtenderProperty("tips", "ToolTip", "save", DesignValue.String("Stores it"));
    Assert.That(doc.Write(), Is.EqualTo(Form.Replace("\"Saves the entry\"", "\"Stores it\"")));
  }

  [Test]
  public void Given_ANewExtenderValue_When_Set_Then_TheCallEndsTheControlsBlockAfterTheCreations() {
    var doc = Parse();
    doc.SetExtenderProperty("tips", "ToolTip", "name", DesignValue.String("Who you are"));
    var lines = doc.Write().Split('\n').ToList();
    var call = lines.IndexOf(I + "this.tips.SetToolTip(this.name, \"Who you are\");");
    Assert.Multiple(() => {
      Assert.That(call, Is.GreaterThan(lines.IndexOf(I + "this.help.SetShowHelp(this.name, true);")), "at the end of name's block");
      Assert.That(call, Is.LessThan(lines.IndexOf(I + "// save")));
      Assert.That(DesignDocument.Parse(doc.Write()).FindComponent("name")!.ExtenderProperties.Last().Value, Is.EqualTo(DesignValue.String("Who you are")));
    });
  }

  [Test]
  public void Given_ANewDocument_When_AnExtenderIsSet_Then_ItIsWrittenAfterTheCreationsAndReadsBack() {
    var doc = DesignDocument.Create("Entry", namespaceName: "Shop");
    doc.AddComponent("tips", "ToolTip", null);
    doc.AddComponent("ok", "Button", DesignDocument.RootName);
    doc.SetExtenderProperty("tips", "ToolTip", "ok", DesignValue.String("Confirm"));
    var text = doc.Write();
    var again = DesignDocument.Parse(text);
    Assert.Multiple(() => {
      Assert.That(text.IndexOf("this.tips.SetToolTip(this.ok, \"Confirm\");", StringComparison.Ordinal),
        Is.GreaterThan(text.IndexOf("this.ok = new Button();", StringComparison.Ordinal)));
      Assert.That(again.FindComponent("ok")!.ExtenderProperties.Single().DisplayName, Is.EqualTo("ToolTip on tips"));
      Assert.That(again.Write(), Is.EqualTo(text), "parse and write round-trips");
    });
  }

  [Test]
  public void Given_AnExtenderValue_When_Removed_Then_ItsCallGoes() {
    var doc = Parse();
    Assert.That(doc.RemoveExtenderProperty("errors", "IconPadding", "name"), Is.True);
    Assert.Multiple(() => {
      Assert.That(doc.Write(), Is.EqualTo(Form.Replace(I + "this.errors.SetIconPadding(this.name, 2);\n", "")));
      Assert.That(doc.RemoveExtenderProperty("errors", "IconPadding", "name"), Is.False);
    });
  }

  [Test]
  public void Given_TheProvider_When_Removed_Then_ItsCallsGoAndTheControlsBlocksStay() {
    var doc = Parse();
    doc.RemoveComponent("errors");
    var text = doc.Write();
    Assert.Multiple(() => {
      Assert.That(text, Does.Not.Contain("errors"));
      Assert.That(text, Does.Contain("// name").And.Contain("this.help.SetHelpString(this.name, \"Your full name\");"));
      Assert.That(DesignDocument.Parse(text).HasErrors, Is.False);
    });
  }

  [Test]
  public void Given_AnExtendedControl_When_Removed_Then_ItsExtenderCallsGoWithIt() {
    var doc = Parse();
    doc.RemoveComponent("name");
    var text = doc.Write();
    Assert.Multiple(() => {
      Assert.That(text, Does.Not.Contain("this.name"));
      Assert.That(text, Does.Contain("this.tips.SetToolTip(this.save, \"Saves the entry\");"));
      Assert.That(text, Does.Contain("private ErrorProvider errors;"), "the providers stay");
    });
  }

  [Test]
  public void Given_ACallTheModelCannotRead_When_Parsed_Then_ItStaysOpaque() {
    var doc = DesignDocument.Parse(Form
      .Replace("this.tips.SetToolTip(this.save, \"Saves the entry\");", "this.tips.SetToolTip(this.save, Strings.Save);")
      .Replace("this.save.Text = \"Save\";", "this.save.Text = \"Save\";\n        this.tips.SetDelay(this.save, 3);"));
    Assert.That(doc.Statements.Where(s => s.Kind == DesignStatementKind.Opaque).Select(s => s.Text), Is.EqualTo(new[] {
      "this.tips.SetDelay(this.save, 3);", "this.tips.SetToolTip(this.save, Strings.Save);",
    }), "a method the type does not declare, and a value outside the subset");
  }

  [Test]
  public void Given_AnUnknownProviderOrControl_When_Set_Then_ItIsRefused() {
    var doc = Parse();
    Assert.Multiple(() => {
      Assert.That(() => doc.SetExtenderProperty("nope", "ToolTip", "save", DesignValue.String("x")), Throws.ArgumentException);
      Assert.That(() => doc.SetExtenderProperty("tips", "ToolTip", "nope", DesignValue.String("x")), Throws.ArgumentException);
      Assert.That(() => doc.SetExtenderProperty(DesignDocument.RootName, "ToolTip", "save", DesignValue.String("x")), Throws.ArgumentException);
    });
  }
}
