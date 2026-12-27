namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#770: a custom layout engine, the layout settings and the style collections import as they are.</summary>
[TestFixture]
internal sealed class WinFormsLayoutEngineTests {
  [Test]
  public void A_panel_with_its_own_layout_engine_compiles_unchanged() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Stack.cs"] = """
        using System.Drawing;
        using System.Windows.Forms;
        using System.Windows.Forms.Layout;
        class StackEngine : LayoutEngine {
          public override void InitLayout(object child, BoundsSpecified specified) { }
          public override bool Layout(object container, LayoutEventArgs layoutEventArgs) {
            var y = 0;
            foreach (Control child in ((Control)container).Controls) {
              child.Location = new Point(0, y);
              y += child.Height;
            }
            return false;
          }
        }
        class Stack : Panel {
          readonly StackEngine engine = new StackEngine();
          public override LayoutEngine LayoutEngine => engine;
        }
        class Main : Form {
          readonly TableLayoutPanel table = new TableLayoutPanel();
          public Main() {
            var settings = table.LayoutSettings;
            settings.ColumnCount = 2;
            table.ColumnStyles.Insert(0, new ColumnStyle(SizeType.Percent, 50));
            if (table.ColumnStyles.Contains(table.ColumnStyles[0]))
              table.ColumnStyles.Remove(table.ColumnStyles[0]);
            Controls.Add(new Stack());
          }
        }
        """,
    }, WinFormsReference.Instance.Folder);
    WinFormsConversionTests.Compile(result.Files);

    var text = result.Files["Stack.cs"];
    Assert.Multiple(() => {
      Assert.That(text, Does.Not.Contain("WINFORMS_ORIGINAL").And.Not.Contain("System.Windows.Forms"), text);
      Assert.That(text, Does.Contain("public override LayoutEngine LayoutEngine => engine;"), text);
    });
  }
}
