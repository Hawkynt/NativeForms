using System.Drawing;
using System.Reflection;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#1165: converted containers put their children where Windows Forms does, where the toolkit's own layout differs.</summary>
[TestFixture]
internal sealed class WinFormsLayoutLooksImportTests {
  private static WinFormsConversionResult Convert(params (string File, string Code)[] files) {
    var result = WinFormsConverter.Convert(files.ToDictionary(f => f.File, f => f.Code), WinFormsReference.Instance.Folder);
    Assert.That(result.Files.Values, Has.None.Contains("#if"), string.Join("\n", result.Files.Values));
    return result;
  }

  private static T Field<T>(object owner, string name)
      => (T)owner.GetType().GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(owner)!;

  // The places are those of tests/container-margins: "flow size=100x60 pad=11 dir=…", one button.
  [TestCase("RightToLeft", 100 - 11 - 11 - 40, 11)]
  [TestCase("BottomUp", 11, 60 - 11 - 11 - 20)]
  [TestCase("LeftToRight", 11, 11)]
  public void Given_APaddedFlow_When_ItRunsFromTheFarEdge_Then_ItsChildrenSitWhereTheyDoInWindowsForms(string direction, int x, int y) {
    var result = Convert(("Shop.Designer.cs", $$"""
      namespace Store {
        partial class Shop {
          private void InitializeComponent() {
            this.flow = new System.Windows.Forms.FlowLayoutPanel();
            this.first = new System.Windows.Forms.Button();
            this.flow.Controls.Add(this.first);
            this.flow.FlowDirection = System.Windows.Forms.FlowDirection.{{direction}};
            this.flow.Padding = new System.Windows.Forms.Padding(11);
            this.flow.Size = new System.Drawing.Size(100, 60);
            this.first.Margin = new System.Windows.Forms.Padding(0);
            this.first.Size = new System.Drawing.Size(40, 20);
            this.Controls.Add(this.flow);
          }
          private System.Windows.Forms.FlowLayoutPanel flow;
          private System.Windows.Forms.Button first;
        }
      }
      """), ("Shop.cs", $$"""
      using System.Windows.Forms;
      namespace Store {
        public partial class Shop : Form {
          public FlowLayoutPanel Coded = new FlowLayoutPanel { Padding = new Padding(11, 11, 11, 11), FlowDirection = FlowDirection.{{direction}} };
          public Shop() {
            InitializeComponent();
            Coded.Controls.Add(new Button { Margin = Padding.Empty, Width = 40, Height = 20 });
            Coded.Width = 100;
            Coded.Height = 60;
          }
        }
      }
      """));
    var shop = WinFormsLegacyTests.Run(result.Files);
    foreach (var name in new[] { "flow", "Coded" })
      Assert.That(Field<FlowLayoutPanel>(shop, name).Controls[0].Location, Is.EqualTo(new Point(x, y)), name);
  }

  [Test]
  public void Given_AFlowThatTurns_When_ItHasAPadding_Then_TheReportSaysWhatToDo() {
    var result = Convert(("Shop.cs", """
      using System.Windows.Forms;
      namespace Store {
        public class Shop : Form {
          private FlowLayoutPanel flow = new FlowLayoutPanel();
          public Shop() { flow.Padding = new Padding(5); }
          public void Turn(bool back) { flow.FlowDirection = back ? FlowDirection.RightToLeft : FlowDirection.LeftToRight; }
        }
      }
      """));
    Assert.That(result.Files["Shop.cs"], Does.Contain("Padding(5)"));
    Assert.That(result.Report.Items.Where(i => i.Item == "flow.Padding").Select(i => (i.Line, i.Outcome)), Is.EqualTo(new[] { (5, MigrationOutcome.NeedsAttention) }));
  }

  [Test]
  public void Given_AFlowThatDoesNotWrap_When_ItHasABreak_Then_TheBreakIsLeftOutAsWindowsFormsIgnoresIt() {
    var result = Convert(("Shop.cs", """
      using System.Windows.Forms;
      namespace Store {
        public class Shop : Form {
          public FlowLayoutPanel Row = new FlowLayoutPanel { WrapContents = false }, Lines = new FlowLayoutPanel(), Both = new FlowLayoutPanel();
          public Shop() {
            Fill(Row);
            var first = Row.Controls[0];
            Row.SetFlowBreak(first, true);
            Fill(Lines);
            Lines.SetFlowBreak(Lines.Controls[0], true);
            Both.WrapContents = false;
            Both.WrapContents = true;
            Both.SetFlowBreak(first, true);
          }
          private static void Fill(FlowLayoutPanel panel) {
            panel.Controls.Add(new Button { Width = 30, Height = 20 });
            panel.Controls.Add(new Button { Width = 30, Height = 20 });
          }
        }
      }
      """));
    var shop = WinFormsLegacyTests.Run(result.Files);
    Assert.That(Field<FlowLayoutPanel>(shop, "Row").Controls[1].Location, Is.EqualTo(new Point(39, 3)));
    Assert.That(Field<FlowLayoutPanel>(shop, "Lines").Controls[1].Location, Is.EqualTo(new Point(3, 29)));
    Assert.That(result.Report.Items.Where(i => i.Item == "SetFlowBreak").Select(i => (i.Line, i.Outcome)),
        Is.EqualTo(new[] { (8, MigrationOutcome.Adjusted), (13, MigrationOutcome.NeedsAttention) }));
  }
}
