using System.Drawing;
using System.Reflection;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#1165: converted containers stack and dock their children as Windows Forms does, where it shows.</summary>
[TestFixture]
internal sealed class WinFormsChildOrderImportTests {
  private static readonly string _order = "ChildOrder = global::Hawkynt.NativeForms.ContainerChildOrder.WindowsForms;";

  private static WinFormsConversionResult Convert(string designer, string code = "") {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Shop.Designer.cs"] = $$"""
        namespace Store {
          partial class Shop {
            private void InitializeComponent() {
              this.host = new System.Windows.Forms.Panel();
              this.top = new System.Windows.Forms.Panel();
              this.rest = new System.Windows.Forms.Panel();
              this.mark = new System.Windows.Forms.Panel();
              this.host.Size = new System.Drawing.Size(200, 100);
              this.top.Size = new System.Drawing.Size(200, 20);
              this.mark.Size = new System.Drawing.Size(30, 20);
              {{designer}}
              this.Controls.Add(this.host);
            }
            public System.Windows.Forms.Panel host, top, rest, mark;
          }
        }
        """,
      ["Shop.cs"] = $$"""
        using System.Windows.Forms;
        namespace Store {
          public partial class Shop : Form {
            public Shop() {
              InitializeComponent();
              {{code}}
            }
          }
        }
        """,
    }, WinFormsReference.Instance.Folder);
    Assert.That(result.Files.Values, Has.None.Contains("#if"), string.Join("\n", result.Files.Values));
    return result;
  }

  private static (Rectangle Top, Rectangle Fill) Places(WinFormsConversionResult result) {
    var shop = WinFormsLegacyTests.Run(result.Files);
    Rectangle Of(string name) => ((Panel)shop.GetType().GetField(name, BindingFlags.Public | BindingFlags.Instance)!.GetValue(shop)!).Bounds;
    return (Of("top"), Of("rest"));
  }

  private const string Docks = "this.top.Dock = System.Windows.Forms.DockStyle.Top; this.rest.Dock = System.Windows.Forms.DockStyle.Fill; ";

  // The places are those of tests/container-margins: "panel size=200x100 | … dock=Top | … dock=Fill" and the other way round.
  [TestCase("this.host.Controls.Add(this.top); this.host.Controls.Add(this.rest);", "", 0, true)]
  [TestCase("this.host.Controls.AddRange(new System.Windows.Forms.Control[] { this.top, this.rest });", "", 0, true)]
  [TestCase("this.host.Controls.Add(this.rest); this.host.Controls.Add(this.top);", "", 20, false)]
  [TestCase("this.host.Controls.Add(this.top); this.host.Controls.Add(this.rest);", "rest.BringToFront();", 20, true)]
  [TestCase("", "host.Controls.Add(top); host.Controls.Add(rest);", 0, true)]
  [TestCase("", "top.Parent = host; rest.Parent = host;", 0, true)]
  [TestCase("this.host.Controls.Add(this.top);", "host.Controls.Add(rest);", 0, true)]
  public void Given_AFillAndADockedChild_When_Converted_Then_TheySitWhereWindowsFormsPutsThem(string designer, string code, int top, bool opts) {
    var result = Convert(Docks + designer, code);

    Assert.Multiple(() => {
      Assert.That(string.Concat(result.Files.Values).Contains(_order, StringComparison.Ordinal), Is.EqualTo(opts));
      Assert.That(Places(result), Is.EqualTo((new Rectangle(0, 0, 200, 20), new Rectangle(0, top, 200, 100 - top))));
      Assert.That(result.Report.Items.Count(static i => i.Detail.Contains("the first child is on top", StringComparison.Ordinal)), Is.EqualTo(opts ? 1 : 0));
    });
  }

  [TestCase("this.mark.Location = new System.Drawing.Point(5, 5); this.host.Controls.Add(this.mark); this.host.Controls.Add(this.top);", true, TestName = "overlapping")]
  [TestCase("this.mark.Location = new System.Drawing.Point(5, 20); this.host.Controls.Add(this.mark); this.host.Controls.Add(this.top);", false, TestName = "side by side")]
  [TestCase("this.rest.Dock = System.Windows.Forms.DockStyle.Fill; this.host.Controls.Add(this.mark); this.host.Controls.Add(this.rest);", true, TestName = "over a filling one")]
  public void Given_PlacedChildren_When_TheyOverlap_Then_TheFirstIsOnTop(string designer, bool opts) {
    var result = Convert(designer);

    Assert.That(result.Files["Shop.Designer.cs"].Contains(_order, StringComparison.Ordinal), Is.EqualTo(opts));
  }

  [Test]
  public void Given_ContainersOfAMethodAndOfTheClass_When_Converted_Then_EachSaysItOnce() {
    var result = Convert("", """
      Controls.Add(new Button { Dock = DockStyle.Bottom });
      Controls.Add(new Panel { Dock = DockStyle.Fill });
      var box = new GroupBox();
      box.Controls.Add(new Label { Dock = DockStyle.Left });
      box.Controls.Add(new Label { Dock = DockStyle.Fill });
      """);

    var code = result.Files["Shop.cs"];
    Assert.Multiple(() => {
      Assert.That(code, Does.Contain("box." + _order));
      Assert.That(result.Files["Shop.Designer.cs"], Does.Contain(" " + _order));
      Assert.That(string.Concat(result.Files.Values).Split(_order), Has.Length.EqualTo(3));
      WinFormsLegacyTests.Run(result.Files);
    });
  }

  [Test]
  public void Given_AContainerFilledInALambda_When_Converted_Then_TheStatementOutsideSaysIt() {
    var result = Convert("", "Load += (s, e) => host.Controls.Add(new Label { Dock = DockStyle.Fill }); host.Controls.Add(new Label { Dock = DockStyle.Top });");

    Assert.That(string.Concat(result.Files.Values), Does.Contain("host." + _order));
  }

  [Test]
  public void Given_AContainerFilledOnlyInALambda_When_Converted_Then_TheReportNamesTheLine() {
    var result = Convert("", "Load += (s, e) => host.Controls.AddRange(new Control[] { new Label { Dock = DockStyle.Top }, new Label { Dock = DockStyle.Fill } });");

    var item = result.Report.Items.Single(static i => i.Detail.Contains("ChildOrder", StringComparison.Ordinal));
    Assert.That((item.Item, item.Outcome, item.File, item.Line), Is.EqualTo(("host", MigrationOutcome.NeedsAttention, "Shop.cs", 6)));
  }
}
