using System.Drawing;
using System.Reflection;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#1139: a converted container spaces its children as Windows Forms does, wherever it is created and filled.</summary>
[TestFixture]
internal sealed class WinFormsContainerSpacingImportTests {
  private static WinFormsConversionResult Convert(params (string File, string Code)[] files) {
    var result = WinFormsConverter.Convert(files.ToDictionary(f => f.File, f => f.Code), WinFormsReference.Instance.Folder);
    Assert.That(result.Files.Values, Has.None.Contains("#if"), string.Join("\n", result.Files.Values));
    return result;
  }

  private static T Field<T>(object owner, string name)
      => (T)owner.GetType().GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(owner)!;

  [Test]
  public void Given_ADesignedForm_When_CodeAddsButtons_Then_TheyAreSpacedAsInWindowsForms() {
    var result = Convert(("Shop.Designer.cs", """
      namespace Store {
        partial class Shop {
          private void InitializeComponent() {
            this.flow = new System.Windows.Forms.FlowLayoutPanel();
            this.group = new System.Windows.Forms.GroupBox();
            this.tight = new System.Windows.Forms.GroupBox();
            this.panel = new System.Windows.Forms.Panel();
            this.first = new System.Windows.Forms.Button();
            this.docked = new System.Windows.Forms.Button();
            this.edge = new System.Windows.Forms.Button();
            this.inner = new System.Windows.Forms.Button();
            this.flow.SuspendLayout();
            this.group.SuspendLayout();
            this.tight.SuspendLayout();
            this.panel.SuspendLayout();
            this.SuspendLayout();
            this.flow.Controls.Add(this.first);
            this.flow.Location = new System.Drawing.Point(0, 0);
            this.flow.Size = new System.Drawing.Size(300, 60);
            this.first.Location = new System.Drawing.Point(3, 3);
            this.first.Size = new System.Drawing.Size(75, 23);
            this.group.Controls.Add(this.docked);
            this.group.Location = new System.Drawing.Point(0, 60);
            this.group.Size = new System.Drawing.Size(100, 60);
            this.docked.Dock = System.Windows.Forms.DockStyle.Fill;
            this.tight.Controls.Add(this.edge);
            this.tight.Location = new System.Drawing.Point(100, 60);
            this.tight.Padding = new System.Windows.Forms.Padding(5);
            this.tight.Size = new System.Drawing.Size(100, 60);
            this.edge.Dock = System.Windows.Forms.DockStyle.Fill;
            this.panel.AutoSize = true;
            this.panel.Controls.Add(this.inner);
            this.panel.Location = new System.Drawing.Point(0, 120);
            this.panel.Size = new System.Drawing.Size(20, 20);
            this.inner.Location = new System.Drawing.Point(10, 10);
            this.inner.Size = new System.Drawing.Size(75, 23);
            this.Controls.Add(this.flow);
            this.Controls.Add(this.group);
            this.Controls.Add(this.tight);
            this.Controls.Add(this.panel);
            this.flow.ResumeLayout(false);
            this.group.ResumeLayout(false);
            this.tight.ResumeLayout(false);
            this.panel.ResumeLayout(false);
            this.ResumeLayout(false);
          }
          private System.Windows.Forms.FlowLayoutPanel flow;
          private System.Windows.Forms.GroupBox group, tight;
          private System.Windows.Forms.Panel panel;
          private System.Windows.Forms.Button first, docked, edge, inner;
        }
      }
      """), ("Shop.cs", """
      using System.Windows.Forms;
      namespace Store {
        public partial class Shop : Form {
          public Button Second = new Button { Width = 75, Height = 23 }, Third = new Button { Width = 75, Height = 23 };
          public int Read;
          public Shop() {
            InitializeComponent();
            flow.Controls.Add(Second);
            flow.Controls.Add(Third);
            Read = Second.Margin.Left;
          }
        }
      }
      """));
    var shop = WinFormsLegacyTests.Run(result.Files);
    Assert.That(new[] { "first", "Second", "Third" }.Select(n => Field<Button>(shop, n).Location), Is.EqualTo(new Point[] { new(3, 3), new(84, 3), new(165, 3) }));
    Assert.That(Field<int>(shop, "Read"), Is.EqualTo(3));
    // Showing the form lays out what ResumeLayout(false) left.
    foreach (var container in shop.Controls)
      container.PerformLayout();
    shop.PerformLayout();
    var (docked, edge) = (Field<Button>(shop, "docked"), Field<Button>(shop, "edge"));
    Assert.That((docked.Left, docked.Width, edge.Left, edge.Width), Is.EqualTo((3, 94, 5, 90)));
    Assert.That((Field<Button>(shop, "inner").Location, Field<Panel>(shop, "panel").Size), Is.EqualTo((new Point(10, 10), new Size(88, 36))));
    Assert.That(result.Report.Items.Where(i => i.Item == "Control.Margin").Select(i => (i.File, i.Outcome)), Is.EqualTo(new[] { ("Shop.cs", MigrationOutcome.Adjusted) }));
  }

  [Test]
  public void Given_ContainersCreatedInCode_When_Converted_Then_EachKeepsTheSpacingOfWindowsForms() {
    var result = Convert(("Shop.cs", """
      using System.Windows.Forms;
      namespace Store {
        public class Shop : Form {
          public FlowLayoutPanel Flow = new FlowLayoutPanel(), Short = new() { WrapContents = false };
          public Row OwnFlow = new Row();
          public GroupBox Group = new GroupBox { Text = "a" }, Padded = new GroupBox { Padding = new Padding(9) };
          public Box OwnGroup = new Box();
          public Loose OwnPadding = new Loose();
          public Panel Fixed = new Panel(), Grown = new Panel { AutoSize = true }, Later = new Panel();
          public Shop() {
            Later.AutoSize = true;
            Fixed.AutoSize = false;
            AutoSize = true;
          }
        }
        public class Row : FlowLayoutPanel { }
        public class Box : GroupBox { }
        public class Loose : GroupBox { protected override Padding DefaultPadding { get { return new Padding(1); } } }
      }
      """));
    var shop = (Form)WinFormsLegacyTests.Run(result.Files);
    Assert.That(new[] { "Flow", "Short", "OwnFlow", "Grown", "Later" }.Select(n => Field<Panel>(shop, n).ChildSpacing), Is.All.EqualTo(ContainerSpacing.WindowsForms));
    Assert.That((shop.ChildSpacing, Field<Panel>(shop, "Fixed").ChildSpacing), Is.EqualTo((ContainerSpacing.WindowsForms, ContainerSpacing.None)));
    var groups = new[] { "Group", "Padded", "OwnGroup", "OwnPadding" }.Select(n => Field<GroupBox>(shop, n)).ToArray();
    Assert.That(groups.Select(g => g.ChildSpacing), Is.All.EqualTo(ContainerSpacing.WindowsForms));
    Assert.That(groups.Select(g => g.Padding.Left), Is.EqualTo(new[] { 3, 9, 3, 1 }));
  }
}
