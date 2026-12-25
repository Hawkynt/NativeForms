using System.Drawing;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>
/// #438: the sizing members — <c>AutoSize</c>, <c>AutoSizeMode</c>, <c>AutoSizeChanged</c>,
/// <c>MinimumSize</c>, <c>MaximumSize</c> — reach the designer: the catalog offers them where Windows
/// Forms does, takes their defaults from a fresh instance, and a <c>.Designer.cs</c> that sets them
/// round-trips.
/// </summary>
[TestFixture]
internal sealed class SizingMembersDesignTests {
  private static DesignerTypeInfo Info(string name) => ToolkitCatalog.Catalog.Find(name) ?? throw new AssertionException($"{name} is not catalogued");

  private static DesignerPropertyInfo Property(DesignerTypeInfo type, string name)
    => type.FindProperty(name) ?? throw new AssertionException($"{type.Name}.{name} is not catalogued");

  [TestCase("Button")]
  [TestCase("CheckBox")]
  [TestCase("RadioButton")]
  [TestCase("Label")]
  [TestCase("LinkLabel")]
  [TestCase("Panel")]
  [TestCase("FlowLayoutPanel")]
  [TestCase("TableLayoutPanel")]
  [TestCase("GroupBox")]
  [TestCase("Form")]
  [TestCase("TrackBar")]
  [TestCase("NumericUpDown")]
  [TestCase("DomainUpDown")]
  [TestCase("ToolStrip")]
  [TestCase("MenuStrip")]
  [TestCase("StatusStrip")]
  [TestCase("DataGridView")] // fits its columns and rows (#449)
  public void AutoSize_and_its_event_are_offered_where_Windows_Forms_offers_them(string type) {
    var info = Info(type);

    Assert.Multiple(() => {
      Assert.That(info.FindProperty("AutoSize"), Is.Not.Null);
      Assert.That(info.FindEvent("AutoSizeChanged"), Is.Not.Null);
      Assert.That(info.FindProperty("MinimumSize"), Is.Not.Null);
      Assert.That(info.FindProperty("MaximumSize"), Is.Not.Null);
    });
  }

  [TestCase("TextBox")]
  [TestCase("ListBox")]
  public void A_control_that_does_not_size_itself_keeps_AutoSize_hidden(string type) {
    var info = Info(type);

    Assert.Multiple(() => {
      Assert.That(info.FindProperty("AutoSize"), Is.Null);
      Assert.That(info.FindEvent("AutoSizeChanged"), Is.Null);
    });
  }

  [TestCase("Button")]
  [TestCase("Panel")]
  [TestCase("GroupBox")]
  [TestCase("Form")]
  public void AutoSizeMode_is_offered_on_the_containers_and_the_button(string type)
      => Assert.That(Property(Info(type), "AutoSizeMode").PropertyType, Is.EqualTo(typeof(AutoSizeMode)));

  [Test]
  public void The_defaults_come_from_a_fresh_instance() {
    Assert.Multiple(() => {
      Assert.That(Info("Panel").GetDefaultValue(Property(Info("Panel"), "AutoSize")), Is.EqualTo(false));
      Assert.That(Info("Panel").GetDefaultValue(Property(Info("Panel"), "AutoSizeMode")), Is.EqualTo(AutoSizeMode.GrowOnly));
      Assert.That(Info("ToolStrip").GetDefaultValue(Property(Info("ToolStrip"), "AutoSize")), Is.EqualTo(true), "a tool strip is auto-sized, as in Windows Forms");
      Assert.That(Info("Panel").GetDefaultValue(Property(Info("Panel"), "MinimumSize")), Is.EqualTo(Size.Empty));
    });
  }

  [Test]
  public void A_changed_sizing_member_is_serialized_and_a_default_one_is_not() {
    var info = Info("Button");
    var button = new Button { AutoSize = true, MinimumSize = new(80, 0) };
    var strip = new ToolStrip();

    Assert.Multiple(() => {
      Assert.That(info.ShouldSerialize(button, Property(info, "AutoSize")), Is.True);
      Assert.That(info.ShouldSerialize(button, Property(info, "MinimumSize")), Is.True);
      Assert.That(info.ShouldSerialize(button, Property(info, "AutoSizeMode")), Is.False);
      Assert.That(Info("ToolStrip").ShouldSerialize(strip, Property(Info("ToolStrip"), "AutoSize")), Is.False);
    });
  }

  [Test]
  public void Setting_AutoSizeMode_through_the_catalog_changes_the_control() {
    var panel = new Panel();
    Property(Info("Panel"), "AutoSizeMode").SetValue(panel, AutoSizeMode.GrowAndShrink);

    Assert.That(panel.AutoSizeMode, Is.EqualTo(AutoSizeMode.GrowAndShrink));
  }

  private const string _Designer = """
    partial class SizingForm {
      private void InitializeComponent() {
        this.panel1 = new Hawkynt.NativeForms.Panel();
        this.button1 = new Hawkynt.NativeForms.Button();
        this.panel1.SuspendLayout();
        this.SuspendLayout();
        //
        // panel1
        //
        this.panel1.AutoSize = true;
        this.panel1.AutoSizeMode = Hawkynt.NativeForms.AutoSizeMode.GrowAndShrink;
        this.panel1.Controls.Add(this.button1);
        this.panel1.Location = new System.Drawing.Point(12, 12);
        this.panel1.MinimumSize = new System.Drawing.Size(100, 30);
        this.panel1.Name = "panel1";
        //
        // button1
        //
        this.button1.AutoSize = true;
        this.button1.Location = new System.Drawing.Point(3, 3);
        this.button1.MaximumSize = new System.Drawing.Size(200, 0);
        this.button1.Name = "button1";
        this.button1.Text = "Apply";
        //
        // SizingForm
        //
        this.AutoSize = true;
        this.ClientSize = new System.Drawing.Size(300, 200);
        this.Controls.Add(this.panel1);
        this.MinimumSize = new System.Drawing.Size(200, 120);
        this.Name = "SizingForm";
        this.panel1.ResumeLayout(false);
        this.panel1.PerformLayout();
        this.ResumeLayout(false);
        this.PerformLayout();
      }

      private Hawkynt.NativeForms.Panel panel1;
      private Hawkynt.NativeForms.Button button1;
    }

    """;

  [Test]
  public void A_designer_file_that_sets_them_round_trips() {
    var text = Samples.ToLf(_Designer);

    Assert.That(DesignDocument.Parse(text).Write(), Is.EqualTo(text));
  }

  [Test]
  public void An_edited_sizing_member_is_written_back() {
    var doc = DesignDocument.Parse(Samples.ToLf(_Designer));
    doc.SetProperty("panel1", "AutoSizeMode", DesignValue.Enum("AutoSizeMode", "GrowOnly"));
    doc.SetProperty("button1", "MinimumSize", DesignValue.Size(90, 25));

    var written = doc.Write();

    Assert.Multiple(() => {
      Assert.That(written, Does.Contain("this.panel1.AutoSizeMode = AutoSizeMode.GrowOnly;"));
      Assert.That(written, Does.Contain("this.button1.MinimumSize = new Size(90, 25);"));
      Assert.That(DesignDocument.Parse(written).Write(), Is.EqualTo(written));
    });
  }
}
