using System.Drawing;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#267: the automatic, semi-automatic and manual tab order, and duplicate access keys.</summary>
[TestFixture]
public sealed class DesignTabOrderTests {
  /// <summary>Two rows of label and text box, declared out of order, and a group box with two check boxes below them.</summary>
  private static string Form(bool rightToLeft = false, string saveText = "Save", string searchText = "Search") => $$"""
    namespace Sample;

    partial class Sheet
    {
        private void InitializeComponent()
        {
            this.textBox2 = new TextBox();
            this.label1 = new Label();
            this.group = new GroupBox();
            this.second = new CheckBox();
            this.first = new CheckBox();
            this.textBox1 = new TextBox();
            this.label2 = new Label();
            this.picture = new PictureBox();
            this.save = new Button();
            this.search = new Button();
            this.SuspendLayout();
            this.textBox2.Location = new Point(100, 42);
            this.textBox2.Size = new Size(200, 23);
            this.label1.Location = new Point(12, 15);
            this.label1.Size = new Size(80, 15);
            this.label1.Text = "&Name";
            this.group.Location = new Point(12, 80);
            this.group.Size = new Size(288, 70);
            this.second.Location = new Point(150, 24);
            this.second.Size = new Size(100, 20);
            this.first.Location = new Point(10, 26);
            this.first.Size = new Size(100, 20);
            this.group.Controls.Add(this.second);
            this.group.Controls.Add(this.first);
            this.textBox1.Location = new Point(100, 12);
            this.textBox1.Size = new Size(200, 23);
            this.label2.Location = new Point(12, 46);
            this.label2.Size = new Size(80, 15);
            this.label2.Text = "&City";
            this.picture.Location = new Point(320, 12);
            this.picture.Size = new Size(32, 32);
            this.save.Location = new Point(12, 170);
            this.save.Size = new Size(80, 25);
            this.save.Text = "{{saveText}}";
            this.search.Location = new Point(100, 170);
            this.search.Size = new Size(80, 25);
            this.search.Text = "{{searchText}}";
            this.ClientSize = new Size(400, 220);
            {{(rightToLeft ? "this.RightToLeft = RightToLeft.Yes;" : "")}}
            this.Controls.Add(this.textBox2);
            this.Controls.Add(this.label1);
            this.Controls.Add(this.group);
            this.Controls.Add(this.textBox1);
            this.Controls.Add(this.label2);
            this.Controls.Add(this.picture);
            this.Controls.Add(this.save);
            this.Controls.Add(this.search);
            this.ResumeLayout(false);
        }

        private TextBox textBox2;
        private Label label1;
        private GroupBox group;
        private CheckBox second;
        private CheckBox first;
        private TextBox textBox1;
        private Label label2;
        private PictureBox picture;
        private Button save;
        private Button search;
    }
    """;

  private static DesignSurface Surface(string text) => new(new DesignHistory(DesignDocument.Parse(text)), ToolkitCatalog.Catalog);

  private static int TabIndexOf(DesignSurface surface, string name) => surface.Scene.Find(name)!.TabIndex;

  [Test]
  public void Automatic_order_goes_row_by_row_label_then_text_box() {
    var surface = Surface(Form());
    Assert.That(DesignTabOrder.ReadingOrder(surface.Scene, DesignDocument.RootName), Is.EqualTo(new[] { "label1", "textBox1", "label2", "textBox2", "group", "save", "search" }));

    Assert.That(surface.AutoTabOrder(), Is.True);
    Assert.Multiple(() => {
      Assert.That(new[] { "label1", "textBox1", "label2", "textBox2", "group", "save", "search" }.Select(n => TabIndexOf(surface, n)), Is.EqualTo(new[] { 0, 1, 2, 3, 4, 5, 6 }));
      Assert.That(TabIndexOf(surface, "first"), Is.EqualTo(0), "the group's own order, left to right");
      Assert.That(TabIndexOf(surface, "second"), Is.EqualTo(1));
      Assert.That(surface.History.UndoDescription, Is.EqualTo("Tab order"));
      Assert.That(surface.History.Text, Does.Contain("this.textBox2.TabIndex = 3;"));
      Assert.That(DesignTabOrder.TakesPart(surface.Scene, "picture"), Is.False, "a picture box is no tab stop");
    });

    Assert.That(surface.AutoTabOrder(), Is.False, "already in order");
    surface.Undo();
    Assert.That(surface.History.Text, Does.Not.Contain("TabIndex"), "one undo step");
  }

  [Test]
  public void A_right_to_left_form_orders_each_row_right_to_left() {
    var surface = Surface(Form(rightToLeft: true));
    Assert.That(DesignTabOrder.ReadingOrder(surface.Scene, DesignDocument.RootName), Is.EqualTo(new[] { "textBox1", "label1", "textBox2", "label2", "group", "search", "save" }));
    Assert.That(DesignTabOrder.ReadingOrder(surface.Scene, "group"), Is.EqualTo(new[] { "second", "first" }), "a container inherits the direction");
  }

  [Test]
  public void The_manual_overlay_numbers_three_clicks_0_1_2_in_one_undo_step_and_Escape_ends_it() {
    var surface = Surface(Form());
    surface.AutoTabOrder();
    var afterAuto = surface.History.Text;
    surface.TabOrderMode = true;

    foreach (var name in new[] { "save", "textBox2", "label1" })
      surface.MouseDown(Center(surface, name), MouseButtons.Left, KeyModifiers.None);

    Assert.Multiple(() => {
      Assert.That(new[] { "save", "textBox2", "label1" }.Select(n => TabIndexOf(surface, n)), Is.EqualTo(new[] { 0, 1, 2 }));
      Assert.That(TabIndexOf(surface, "textBox1"), Is.EqualTo(3), "the rest follow in their old order");
      Assert.That(surface.History.UndoTexts?.Text, Is.EqualTo(afterAuto), "the three clicks are one undo step");
      Assert.That(surface.TabOrderClicks, Is.EqualTo(new[] { "save", "textBox2", "label1" }));
      Assert.That(surface.Selection.Primary, Is.EqualTo(DesignDocument.RootName), "the overlay does not select");
    });

    surface.MouseDown(Center(surface, "first"), MouseButtons.Left, KeyModifiers.None);
    surface.MouseDown(Center(surface, "picture"), MouseButtons.Left, KeyModifiers.None);
    Assert.Multiple(() => {
      Assert.That(DesignTabOrder.Number(surface.Scene, "first"), Is.EqualTo("5.0"), "nested: the group is 5, after textBox1 and label2");
      Assert.That(surface.TabOrderClicks, Has.No.Member("picture"));
    });

    Assert.That(surface.KeyDown(Keys.Escape, KeyModifiers.None), Is.True);
    Assert.That(surface.TabOrderMode, Is.False);
    surface.Undo();
    Assert.That(TabIndexOf(surface, "save"), Is.EqualTo(5), "one undo takes back every click of the overlay");
  }

  [Test]
  public void Re_running_below_a_control_keeps_the_choices_up_to_it() {
    var surface = Surface(Form());
    surface.TabOrderMode = true;
    foreach (var name in new[] { "save", "label2" })
      surface.ClickTabOrder(name);
    surface.TabOrderMode = false;

    Assert.That(surface.AutoTabOrderAfter("label2"), Is.True);
    Assert.That(new[] { "save", "label2", "label1", "textBox1", "textBox2", "group", "search" }.Select(n => TabIndexOf(surface, n)), Is.EqualTo(new[] { 0, 1, 2, 3, 4, 5, 6 }));
  }

  [Test]
  public void Two_controls_with_one_access_key_are_reported_with_a_free_letter() {
    var session = DesignSession.Open(Form(saveText: "&Save", searchText: "&Search"), null, designerFileName: "Sheet.Designer.cs");
    var finding = session.Rules.Findings.Single(f => f.RuleId == "NFD1002");
    Assert.Multiple(() => {
      Assert.That(finding.Component, Is.EqualTo("search"));
      Assert.That(finding.Message, Does.Contain("Alt+S").And.Contain("save"));
      Assert.That(finding.Fixes.Single().Title, Is.EqualTo("Set Text to \"S&earch\" (Alt+E)"));
    });

    session.Rules.ApplyFix(finding.Fixes[0]);
    Assert.Multiple(() => {
      Assert.That(session.History.Text, Does.Contain("this.search.Text = \"S&earch\";"));
      Assert.That(session.Rules.Findings.Where(f => f.RuleId == "NFD1002"), Is.Empty);
    });
  }

  [Test]
  public void A_labels_access_key_counts_and_a_change_elsewhere_re_checks_the_form() {
    var session = DesignSession.Open(Form(saveText: "&Save", searchText: "Search"), null, designerFileName: "Sheet.Designer.cs");
    Assert.That(session.Rules.Findings.Where(f => f.RuleId == "NFD1002"), Is.Empty);

    var result = session.Commands.Execute("property.set", System.Text.Json.Nodes.JsonNode.Parse("""{ "component": "save", "property": "Text", "value": "&City" }""")!.AsObject());
    Assert.That(result.Error, Is.Null);
    var finding = session.Rules.Findings.Single(f => f.RuleId == "NFD1002");
    Assert.Multiple(() => {
      Assert.That(finding.Component, Is.EqualTo("save"), "label2 declares &City first");
      Assert.That(finding.Fixes.Single().Title, Is.EqualTo("Set Text to \"C&ity\" (Alt+I)"));
    });
  }

  [TestCase("&Save", 'S')]
  [TestCase("Save &As", 'A')]
  [TestCase("Fish && &Chips", 'C')]
  [TestCase("Fish && Chips", null)]
  [TestCase("Plain", null)]
  [TestCase("Trailing &", null)]
  public void The_access_key_is_the_character_after_a_single_ampersand(string text, char? key)
    => Assert.That(BuiltinRules.AccessKey(text), Is.EqualTo(key));

  [Test]
  public void A_free_access_key_skips_taken_letters_and_keeps_literal_ampersands() {
    Assert.Multiple(() => {
      Assert.That(BuiltinRules.WithFreeAccessKey("&Search", new HashSet<char> { 'S' }), Is.EqualTo("S&earch"));
      Assert.That(BuiltinRules.WithFreeAccessKey("A && &B", new HashSet<char> { 'A', 'B' }), Is.Null);
      Assert.That(BuiltinRules.WithFreeAccessKey("Ab && Cd", new HashSet<char> { 'A', 'B' }), Is.EqualTo("Ab && &Cd"));
    });
  }

  [Test]
  public void Radio_buttons_take_part_although_they_are_no_tab_stop_until_checked() {
    var surface = Surface("""
      namespace Sample;

      partial class Sheet
      {
          private void InitializeComponent()
          {
              this.small = new RadioButton();
              this.large = new RadioButton();
              this.SuspendLayout();
              this.small.Location = new Point(12, 12);
              this.large.Location = new Point(12, 40);
              this.Controls.Add(this.small);
              this.Controls.Add(this.large);
              this.ResumeLayout(false);
          }

          private RadioButton small;
          private RadioButton large;
      }
      """);

    Assume.That(surface.Scene.Find("small")!.TabStop, Is.False);
    Assert.That(DesignTabOrder.ReadingOrder(surface.Scene, DesignDocument.RootName), Is.EqualTo(new[] { "small", "large" }),
        "Tab reaches a radio group through its checked button, or its first, so the order still numbers every button");
  }

  private static Point Center(DesignSurface surface, string name) {
    var bounds = surface.Scene.BoundsOf(name);
    return new(bounds.X + (bounds.Width / 2), bounds.Y + (bounds.Height / 2));
  }
}
