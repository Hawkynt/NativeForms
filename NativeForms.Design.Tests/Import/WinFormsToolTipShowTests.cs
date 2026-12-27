namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>The tip shown from code (#769) converts unguarded: every <c>Show</c> overload, <c>Hide(window)</c>, <c>RemoveAll</c>, <c>StopTimer</c>, <c>CanExtend</c>.</summary>
[TestFixture]
internal sealed class WinFormsToolTipShowTests {
  [Test]
  public void ToolTip_show_hide_and_remove_convert_unguarded() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Main.cs"] = """
        using System.Drawing;
        using System.Windows.Forms;
        class Main : Form {
          readonly ToolTip tip = new ToolTip();
          readonly Button button = new Button();
          void Go() {
            tip.Show("a", this);
            tip.Show("b", button, 2000);
            tip.Show("c", this, new Point(3, 4));
            tip.Show("d", this, new Point(3, 4), 1000);
            tip.Show("e", button, 3, 4);
            tip.Show("f", button, 3, 4, 1000);
            tip.Hide(this);
            tip.Hide(button);
            tip.RemoveAll();
            if (tip.CanExtend(button)) Text = "yes";
          }
        }
        """,
    }, WinFormsReference.Instance.Folder);
    WinFormsConversionTests.Compile(result.Files);

    Assert.That(result.Files["Main.cs"], Does.Not.Contain("#if WINFORMS_ORIGINAL").And.Contain("tip.Show(\"f\", button, 3, 4, 1000)"), result.Files["Main.cs"]);
  }
}
