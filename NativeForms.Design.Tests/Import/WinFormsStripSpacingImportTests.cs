using System.Drawing;
using System.Reflection;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#1165: a converted tool, menu or status strip has the paddings and item margins it has in Windows Forms.</summary>
[TestFixture]
internal sealed class WinFormsStripSpacingImportTests {
  private static WinFormsConversionResult Convert(params (string File, string Code)[] files) {
    var result = WinFormsConverter.Convert(files.ToDictionary(f => f.File, f => f.Code), WinFormsReference.Instance.Folder);
    Assert.That(result.Files.Values, Has.None.Contains("#if"), string.Join("\n", result.Files.Values));
    return result;
  }

  private static T Field<T>(object owner, string name)
      => (T)owner.GetType().GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(owner)!;

  [Test]
  public void Given_DesignedStrips_When_Converted_Then_ItemsSitWhereTheyDoInWindowsForms() {
    var result = Convert(("Shop.Designer.cs", """
      namespace Store {
        partial class Shop {
          private void InitializeComponent() {
            this.menu = new System.Windows.Forms.MenuStrip();
            this.file = new System.Windows.Forms.ToolStripMenuItem();
            this.tools = new System.Windows.Forms.ToolStrip();
            this.open = new System.Windows.Forms.ToolStripButton();
            this.status = new System.Windows.Forms.StatusStrip();
            this.ready = new System.Windows.Forms.ToolStripStatusLabel();
            this.wide = new System.Windows.Forms.StatusStrip();
            this.context = new System.Windows.Forms.ContextMenuStrip();
            this.menu.Items.AddRange(new System.Windows.Forms.ToolStripItem[] { this.file });
            this.menu.Location = new System.Drawing.Point(0, 0);
            this.menu.Size = new System.Drawing.Size(300, 24);
            this.file.Size = new System.Drawing.Size(37, 20);
            this.tools.Items.AddRange(new System.Windows.Forms.ToolStripItem[] { this.open });
            this.tools.Location = new System.Drawing.Point(0, 24);
            this.tools.Size = new System.Drawing.Size(300, 25);
            this.open.AutoSize = false;
            this.open.Size = new System.Drawing.Size(23, 22);
            this.status.Items.AddRange(new System.Windows.Forms.ToolStripItem[] { this.ready });
            this.status.Location = new System.Drawing.Point(0, 200);
            this.status.Size = new System.Drawing.Size(300, 22);
            this.ready.Spring = true;
            this.ready.Size = new System.Drawing.Size(285, 17);
            this.wide.Padding = new System.Windows.Forms.Padding(2, 0, 21, 0);
            this.wide.Size = new System.Drawing.Size(300, 22);
            this.ClientSize = new System.Drawing.Size(300, 222);
            this.Controls.Add(this.status);
            this.Controls.Add(this.tools);
            this.Controls.Add(this.menu);
          }
          private System.Windows.Forms.MenuStrip menu;
          private System.Windows.Forms.ToolStripMenuItem file;
          private System.Windows.Forms.ToolStrip tools;
          private System.Windows.Forms.ToolStripButton open;
          private System.Windows.Forms.StatusStrip status, wide;
          private System.Windows.Forms.ToolStripStatusLabel ready;
          private System.Windows.Forms.ContextMenuStrip context;
        }
      }
      """), ("Shop.cs", """
      using System.Windows.Forms;
      namespace Store {
        public partial class Shop : Form {
          public ToolStripButton Later = new ToolStripButton { AutoSize = false, Width = 30 };
          public Shop() {
            InitializeComponent();
            tools.Items.Add(Later);
          }
        }
      }
      """));
    var shop = WinFormsLegacyTests.Run(result.Files);
    Assert.That(Field<ToolStripItem>(shop, "file").Bounds.Location, Is.EqualTo(new Point(6, 2)));
    Assert.That((Field<ToolStripItem>(shop, "open").Bounds, Field<ToolStripItem>(shop, "Later").Bounds.Y), Is.EqualTo((new Rectangle(7, 1, 23, 22), 1)));
    Assert.That(Field<ToolStripItem>(shop, "ready").Bounds, Is.EqualTo(new Rectangle(1, 3, 285, 17)));
    Assert.That(Field<StatusStrip>(shop, "wide").Padding, Is.EqualTo(new Padding(2, 0, 21, 0)));
    Assert.That(result.Files["Shop.Designer.cs"], Does.Not.Contain("context.Padding").And.Not.Contain("context.ChildSpacing"));
  }

  [Test]
  public void Given_StripsCreatedInCode_When_Converted_Then_EachKeepsTheSpacingOfWindowsForms() {
    var result = Convert(("Shop.cs", """
      using System.Windows.Forms;
      namespace Store {
        public class Shop : Form {
          public ToolStrip Tools = new ToolStrip(), Padded = new() { Padding = new Padding(9) };
          public MenuStrip Menu = new MenuStrip();
          public StatusStrip Status = new StatusStrip { SizingGrip = false };
          public Bar Own = new Bar();
        }
        public class Bar : ToolStrip { }
      }
      """));
    var shop = WinFormsLegacyTests.Run(result.Files);
    var strips = new[] { "Tools", "Padded", "Menu", "Status", "Own" }.Select(n => Field<ToolStripBase>(shop, n)).ToArray();
    Assert.That(strips.Select(s => s.ChildSpacing), Is.All.EqualTo(ContainerSpacing.WindowsForms));
    Assert.That(strips.Select(s => s.Padding), Is.EqualTo(new Padding[] { new(0, 0, 1, 0), new(9), new(6, 2, 0, 2), new(1, 0, 14, 0), new(0, 0, 1, 0) }));
    Assert.That(strips.Select(s => s.GripStyle == ToolStripGripStyle.Visible), Is.EqualTo(new[] { true, true, false, false, true }), "only a tool strip has a grip");
  }

  [Test]
  public void Given_TheBarsDotNetRemoved_When_TheyBecomeStrips_Then_TheyKeepTheToolkitsSpacing() {
    var result = Convert(("Shop.cs", """
      using System.Windows.Forms;
      namespace Store {
        public class Shop : Form {
          public ToolBar Tools = new ToolBar();
          public StatusBar Status;
          public StatusStrip Strip = new StatusStrip();
          public Shop() {
            Status = new StatusBar();
            Menu = new MainMenu();
          }
        }
      }
      """));
    var shop = WinFormsLegacyTests.Run(result.Files);
    Assert.That(new[] { "Tools", "Status", "Strip" }.Select(n => Field<ToolStripBase>(shop, n)).Select(s => (s.ChildSpacing, s.Padding)),
        Is.EqualTo(new[] { (ContainerSpacing.None, Padding.Empty), (ContainerSpacing.None, Padding.Empty), (ContainerSpacing.WindowsForms, new Padding(1, 0, 14, 0)) }));
    Assert.That(Field<ToolStrip>(shop, "Tools").GripStyle, Is.EqualTo(ToolStripGripStyle.Hidden));
    Assert.That(result.Files["Shop.cs"].Split("ChildSpacing").Length - 1, Is.EqualTo(1), result.Files["Shop.cs"]);
  }
}
