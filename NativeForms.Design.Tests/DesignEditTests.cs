namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>
/// #110: an edit to the design document reaches the file as a minimal text change — only the lines the
/// edit is about are added or removed, every other byte stays.
/// </summary>
[TestFixture]
internal sealed class DesignEditTests {
  private const string I = "            "; // statement indent of the WinForms sample

  private static DesignDocument WinForms() => DesignDocument.Parse(Samples.ToLf(Samples.WinForms));

  private static DesignDocument HandFormatted() => DesignDocument.Parse(Samples.ToLf(Samples.HandFormatted));

  private static void AssertDiff(DesignDocument doc, string before, string[] removed, string[] added) {
    var diff = LineDiff.Of(before, doc.Write());

    // As sets: a new block's "//" banner lines can align with a neighbour's in more than one way.
    Assert.That(diff.Removed, Is.EquivalentTo(removed), "removed lines");
    Assert.That(diff.Added, Is.EquivalentTo(added), "added lines");
  }

  [Test]
  public void Given_PropertyChange_When_Written_Then_OnlyThatLineDiffers() {
    var doc = WinForms();
    doc.SetProperty("button1", "Text", DesignValue.String("Go"));

    AssertDiff(doc, Samples.ToLf(Samples.WinForms), [I + "this.button1.Text = \"OK\";"], [I + "this.button1.Text = \"Go\";"]);
  }

  [Test]
  public void Given_PropertyChangeInCrLfFile_When_Written_Then_OnlyThatLineDiffersAndLineEndsStayCrLf() {
    var text = Samples.ToCrLf(Samples.WinForms);
    var doc = DesignDocument.Parse(text);
    doc.SetProperty("button1", "Text", DesignValue.String("Go"));

    var written = doc.Write();

    Assert.That(written, Is.EqualTo(text.Replace("this.button1.Text = \"OK\";", "this.button1.Text = \"Go\";")));
  }

  [Test]
  public void Given_HandFormattedFile_When_OnePropertyChanges_Then_AllOtherFormattingIsPreserved() {
    var doc = HandFormatted();
    doc.SetProperty("ok", "Text", DesignValue.String("Fine"));

    AssertDiff(
      doc,
      Samples.ToLf(Samples.HandFormatted),
      ["    ok.Text   =   \"OK\" ;   // keep this trailing comment"],
      ["    ok.Text   =   \"Fine\" ;   // keep this trailing comment"]);
  }

  [Test]
  public void Given_SameValue_When_Set_Then_TheFileIsUnchanged() {
    var doc = WinForms();
    doc.SetProperty("button1", "Text", DesignValue.String("OK"));

    Assert.That(doc.Write(), Is.EqualTo(Samples.ToLf(Samples.WinForms)));
  }

  [Test]
  public void Given_NewPropertyOnExistingComponent_When_Written_Then_ItIsInsertedAtTheEndOfThatComponentsBlock() {
    var doc = WinForms();
    doc.SetProperty("label1", "Enabled", DesignValue.Bool(false));

    var written = doc.Write();

    AssertDiff(doc, Samples.ToLf(Samples.WinForms), [], [I + "this.label1.Enabled = false;"]);
    Assert.That(written, Does.Contain(I + "this.label1.Tag = null;\n" + I + "this.label1.Enabled = false;\n"));
  }

  [Test]
  public void Given_NewRootProperty_When_Written_Then_ItIsInsertedAtTheEndOfTheRootBlock() {
    var doc = WinForms();
    doc.SetProperty(DesignDocument.RootName, "MinimumSize", DesignValue.Size(100, 80));

    var written = doc.Write();

    AssertDiff(doc, Samples.ToLf(Samples.WinForms), [], [I + "this.MinimumSize = new Size(100, 80);"]);
    Assert.That(written, Does.Contain(I + "this.Text = \"Main\";\n" + I + "this.MinimumSize = new Size(100, 80);\n"));
  }

  [Test]
  public void Given_RemovedProperty_When_Written_Then_OnlyThatLineIsGone() {
    var doc = WinForms();

    Assert.That(doc.RemoveProperty("label1", "AutoSize"), Is.True);
    Assert.That(doc.RemoveProperty("label1", "AutoSize"), Is.False, "already gone");
    AssertDiff(doc, Samples.ToLf(Samples.WinForms), [I + "this.label1.AutoSize = true;"], []);
  }

  [Test]
  public void Given_AddedControl_When_Written_Then_OnlyItsCreationBlockAddAndFieldAreInserted() {
    var doc = WinForms();
    doc.AddComponent("check1", "System.Windows.Forms.CheckBox", "panel1");
    doc.SetProperty("check1", "Text", DesignValue.String("Remember"));

    var written = doc.Write();

    AssertDiff(doc, Samples.ToLf(Samples.WinForms), [], [
      I + "this.check1 = new System.Windows.Forms.CheckBox();",
      I + "this.panel1.Controls.Add(this.check1);",
      I + "//",
      I + "// check1",
      I + "//",
      I + "this.check1.Text = \"Remember\";",
      "        private System.Windows.Forms.CheckBox check1;",
    ]);
    Assert.That(written, Does.Contain("this.timer1 = new System.Windows.Forms.Timer(this.components);\n" + I + "this.check1 = new"));
    Assert.That(written, Does.Contain("this.panel1.TabIndex = 0;\n" + I + "this.panel1.Controls.Add(this.check1);\n"));
    Assert.That(written, Does.Contain("this.timer1.Tick += this.timer1_Tick;\n" + I + "//\n" + I + "// check1\n"));
    Assert.That(written, Does.Contain("private System.Windows.Forms.Timer timer1;\n        private System.Windows.Forms.CheckBox check1;\n"));
  }

  [Test]
  public void Given_AddedControlOnRoot_When_Written_Then_ControlsAddGoesIntoTheRootBlock() {
    var doc = WinForms();
    doc.AddComponent("status", "StatusStrip", DesignDocument.RootName);

    var written = doc.Write();

    Assert.That(written, Does.Contain(I + "this.Text = \"Main\";\n" + I + "this.Controls.Add(this.status);\n"));
    Assert.That(doc.RootComponent.Children.Select(c => c.Name), Is.EqualTo(new[] { "label1", "panel1", "status" }));
  }

  [Test]
  public void Given_AddedNonVisualComponent_When_Written_Then_ThereIsNoControlsAdd() {
    var doc = WinForms();
    doc.AddComponent("tip", "ToolTip", null);

    AssertDiff(doc, Samples.ToLf(Samples.WinForms), [], [I + "this.tip = new ToolTip();", "        private ToolTip tip;"]);
    Assert.That(doc.FindComponent("tip")!.Parent, Is.Null);
  }

  [Test]
  public void Given_RemovedComponent_When_Written_Then_ItsLinesAndBannerAreGoneAndNothingElse() {
    var doc = WinForms();

    Assert.That(doc.RemoveComponent("label1"), Is.True);
    AssertDiff(doc, Samples.ToLf(Samples.WinForms), [
      I + "this.label1 = new System.Windows.Forms.Label();",
      I + "//",
      I + "// label1",
      I + "//",
      I + "this.label1.AutoSize = true;",
      I + "this.label1.Location = new System.Drawing.Point(12, 9);",
      I + "this.label1.Name = \"label1\";",
      I + "this.label1.Size = new System.Drawing.Size(35, 13);",
      I + "this.label1.TabIndex = 1;",
      I + "this.label1.Text = \"Hello\";",
      I + "this.label1.Tag = null;",
      I + "this.Controls.Add(this.label1);",
      "        private System.Windows.Forms.Label label1;",
    ], []);
    Assert.That(doc.FindComponent("label1"), Is.Null);
  }

  [Test]
  public void Given_RemovedContainer_When_Written_Then_ChildrenAndReferencesToThemGoToo() {
    var doc = WinForms();
    doc.RemoveComponent("panel1");

    var again = DesignDocument.Parse(doc.Write());

    Assert.That(again.Diagnostics, Is.Empty);
    Assert.That(again.Components.Select(c => c.Name), Is.EqualTo(new[] { "label1", "timer1" }));
    Assert.That(again.RootComponent.Properties.Select(p => p.Name), Does.Not.Contain("AcceptButton"));
    Assert.That(again.Statements.Any(s => s.Text.Contains("panel1") || s.Text.Contains("button1")), Is.False);
    Assert.That(again.Write(), Does.Contain("this.timer1.Interval = 500;"));
  }

  [Test]
  public void Given_ComponentInAddRange_When_Removed_Then_OnlyItsElementIsCut() {
    var doc = HandFormatted();
    doc.RemoveComponent("ok");

    AssertDiff(doc, Samples.ToLf(Samples.HandFormatted), [
      "    ok = new Button( );",
      "    ok.Text   =   \"OK\" ;   // keep this trailing comment",
      "    ok.Width = 80;",
      "    ok.Click += OnOk;",
      "    /* a block comment */ ok.Tag = Strings.Ok;",
      "      ok,",
      "  private Button ok;",
    ], []);
  }

  [Test]
  public void Given_LastComponentInAddRange_When_Removed_Then_ThePrecedingSeparatorGoesWithIt() {
    var doc = DesignDocument.Parse("partial class F {\n  private void InitializeComponent() {\n    this.a = new Button();\n    this.b = new Button();\n    this.Controls.AddRange(new Control[] { this.a, this.b });\n  }\n  private Button a;\n  private Button b;\n}\n");
    doc.RemoveComponent("b");

    Assert.That(doc.Write(), Is.EqualTo("partial class F {\n  private void InitializeComponent() {\n    this.a = new Button();\n    this.Controls.AddRange(new Control[] { this.a });\n  }\n  private Button a;\n}\n"));
  }

  [Test]
  public void Given_AddedEventHandler_When_Written_Then_OnlyTheWiringLineIsInserted() {
    var doc = WinForms();
    doc.AddEventHandler("label1", "Click", "label1_Click");
    doc.AddEventHandler("label1", "Click", "label1_Click"); // idempotent

    AssertDiff(doc, Samples.ToLf(Samples.WinForms), [], [I + "this.label1.Click += this.label1_Click;"]);
    Assert.That(doc.FindComponent("label1")!.Events.Single(), Is.EqualTo(new DesignEvent("Click", "label1_Click")));
  }

  [Test]
  public void Given_AChangedEventHandler_When_Written_Then_ItRoundTrips() {
    var doc = WinForms();
    doc.AddEventHandler("label1", "VisibleChanged", "label1_VisibleChanged");

    var reread = DesignDocument.Parse(doc.Write());

    Assert.That(reread.FindComponent("label1")!.Events, Does.Contain(new DesignEvent("VisibleChanged", "label1_VisibleChanged")));
  }

  [Test]
  public void Given_ValidationMembers_When_Written_Then_TheyRoundTrip() {
    var doc = WinForms();
    doc.SetProperty("button1", "CausesValidation", DesignValue.Bool(false));
    doc.SetProperty(DesignDocument.RootName, "AutoValidate", DesignValue.Enum("AutoValidate", "EnableAllowFocusChange"));
    doc.AddEventHandler("label1", "Validating", "label1_Validating");
    doc.AddEventHandler("label1", "Validated", "label1_Validated");

    var reread = DesignDocument.Parse(doc.Write());

    Assert.Multiple(() => {
      Assert.That(reread.Diagnostics, Is.Empty);
      Assert.That(reread.FindComponent("button1")!.Properties.Single(p => p.Name == "CausesValidation").Value.Code, Is.EqualTo("false"));
      Assert.That(reread.RootComponent.Properties.Single(p => p.Name == "AutoValidate").Value.Code, Does.EndWith("AutoValidate.EnableAllowFocusChange"));
      Assert.That(reread.FindComponent("label1")!.Events, Does.Contain(new DesignEvent("Validating", "label1_Validating")));
      Assert.That(reread.FindComponent("label1")!.Events, Does.Contain(new DesignEvent("Validated", "label1_Validated")));
    });
  }

  [Test]
  public void Given_RemovedEventHandler_When_Written_Then_OnlyTheWiringLineIsGone() {
    var doc = WinForms();

    Assert.That(doc.RemoveEventHandler("button1", "Click", "button1_Click"), Is.True);
    Assert.That(doc.RemoveEventHandler("button1", "Click", "button1_Click"), Is.False);
    AssertDiff(doc, Samples.ToLf(Samples.WinForms), [I + "this.button1.Click += new System.EventHandler(this.button1_Click);"], []);
  }

  [Test]
  public void Given_OpaqueAssignment_When_ThatPropertyIsSet_Then_ItIsReadOnly() {
    var doc = DesignDocument.Parse("partial class F {\n  private void InitializeComponent() {\n    this.ok = new Button();\n    this.ok.Text = Strings.Ok;\n  }\n  private Button ok;\n}\n");

    Assert.That(() => doc.SetProperty("ok", "Text", DesignValue.String("x")), Throws.InvalidOperationException);
    Assert.That(() => doc.RemoveProperty("ok", "Text"), Throws.InvalidOperationException);
  }

  [Test]
  public void Given_OpaqueAndForeignStatements_When_AnEditIsWritten_Then_TheyStayInPlace() {
    var doc = HandFormatted();
    doc.SetProperty("list", "Width", DesignValue.Int(120));

    var written = doc.Write();

    Assert.That(written, Does.Contain("    for (var i = 0; i < 3; ++i) list.Items.Add(i);\n    LoadSettings();\n    list.SelectedIndexChanged += (s, e) => { };\n"));
    Assert.That(LineDiff.Of(Samples.ToLf(Samples.HandFormatted), written).Added, Is.EqualTo(new[] { "    list.Width = 120;" }));
  }

  [Test]
  public void Given_EmptyInitializeComponent_When_ARootPropertyIsSet_Then_ARootBlockIsCreatedInside() {
    var doc = DesignDocument.Parse(Samples.ToLf(Samples.Empty));
    doc.SetProperty(DesignDocument.RootName, "Text", DesignValue.String("Hi"));

    Assert.That(doc.Write(), Is.EqualTo("namespace Sample;\n\npartial class Blank {\n  private void InitializeComponent() {\n    //\n    // Blank\n    //\n    this.Text = \"Hi\";\n  }\n}"));
  }

  [Test]
  public void Given_MissingInitializeComponent_When_AControlIsAdded_Then_TheWriterCreatesTheMethodAndTheField() {
    var doc = DesignDocument.Parse(Samples.ToLf(Samples.Missing));
    doc.AddComponent("ok", "Button", DesignDocument.RootName);

    Assert.That(doc.Write(), Is.EqualTo("""
      namespace Sample;

      partial class Blank {
        private int _count;

        private void InitializeComponent() {
          this.ok = new Button();
          this.SuspendLayout();
          //
          // Blank
          //
          this.Controls.Add(this.ok);
          this.ResumeLayout(false);
        }

        private Button ok;
      }
      """.Replace("\r\n", "\n")));
  }

  [Test]
  public void Given_VerbatimAndUnicodeNames_When_Added_Then_KeywordsAreEscaped() {
    var doc = DesignDocument.Parse(Samples.ToLf(Samples.Empty));
    doc.AddComponent("class", "Button", DesignDocument.RootName);
    doc.AddComponent("knöpfchen", "Button", "class");

    var written = doc.Write();
    var again = DesignDocument.Parse(written);

    Assert.That(written, Does.Contain("this.@class = new Button();"));
    Assert.That(written, Does.Contain("private Button @class;"));
    Assert.That(written, Does.Contain("this.@class.Controls.Add(this.knöpfchen);"));
    Assert.That(again.Diagnostics, Is.Empty);
    Assert.That(again.FindComponent("knöpfchen")!.Parent!.Name, Is.EqualTo("class"));
  }

  [Test]
  public void Given_NestedContainersFiveDeep_When_AControlIsAddedToTheInnermost_Then_OnlyItsLinesAreInserted() {
    var text = Samples.Nested(5);
    var doc = DesignDocument.Parse(text);
    doc.AddComponent("deepest", "Label", "panel5");

    AssertDiff(doc, text, [], ["    this.deepest = new Label();", "    this.panel5.Controls.Add(this.deepest);", "  private Label deepest;"]);
  }

  [Test]
  public void Given_FiveHundredControls_When_OneChanges_Then_OnlyThatLineDiffers() {
    var text = Samples.Many(500);
    var doc = DesignDocument.Parse(text);
    doc.SetProperty("label250", "Text", DesignValue.String("x"));

    var written = doc.Write();

    Assert.That(written, Is.EqualTo(text.Replace("this.label250.Text = \"250\";", "this.label250.Text = \"x\";")));
  }

  [TestCase("")]
  [TestCase("1abc")]
  [TestCase("a b")]
  [TestCase("button1")]     // duplicate
  [TestCase("components")]  // a field that already exists
  [TestCase("this")]
  public void Given_InvalidOrTakenName_When_AComponentIsAdded_Then_Throws(string name)
    => Assert.That(() => WinForms().AddComponent(name, "Button", DesignDocument.RootName), Throws.ArgumentException);

  [Test]
  public void Given_InvalidArguments_When_Editing_Then_ArgumentExceptionsAreThrown() {
    var doc = WinForms();

    Assert.That(() => doc.AddComponent("x", "Button", "nope"), Throws.ArgumentException, "unknown parent");
    Assert.That(() => doc.AddComponent("x", "", null), Throws.ArgumentException, "empty type");
    Assert.That(() => doc.SetProperty("nope", "Text", DesignValue.Null), Throws.ArgumentException, "unknown component");
    Assert.That(() => doc.SetProperty("button1", "a b", DesignValue.Null), Throws.ArgumentException, "invalid member");
    Assert.That(() => doc.SetProperty("button1", "Text", null!), Throws.ArgumentNullException);
    Assert.That(() => doc.AddEventHandler("button1", "Click", "not valid"), Throws.ArgumentException, "invalid handler");
    Assert.That(() => doc.RemoveComponent(DesignDocument.RootName), Throws.ArgumentException, "the root cannot be removed");
    Assert.That(doc.RemoveComponent("nope"), Is.False);
    Assert.That(doc.Write(), Is.EqualTo(Samples.ToLf(Samples.WinForms)), "a failed edit changes nothing");
  }

  [Test]
  public void Given_DottedPropertyPath_When_Set_Then_EachSegmentIsWritten() {
    var doc = WinForms();
    doc.SetProperty("button1", "FlatAppearance.BorderSize", DesignValue.Int(0));

    AssertDiff(doc, Samples.ToLf(Samples.WinForms), [], [I + "this.button1.FlatAppearance.BorderSize = 0;"]);
  }

  [Test]
  public void Given_MalformedDocument_When_Edited_Then_WritingIsStillBlocked() {
    var doc = DesignDocument.Parse(Samples.ToLf(Samples.Malformed));

    Assert.That(() => doc.Write(), Throws.InvalidOperationException.With.Message.Contains("5,"));
  }
}
