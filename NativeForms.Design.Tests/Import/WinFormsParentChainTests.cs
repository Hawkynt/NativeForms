namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#770: <c>ParentForm</c>, <c>Contains</c> and <c>ContainsFocus</c> in code-behind convert unguarded.</summary>
[TestFixture]
internal sealed class WinFormsParentChainTests {
  [Test]
  public void The_parent_chain_queries_convert_unguarded() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Pane.cs"] = """
        using System.Windows.Forms;
        class Pane : UserControl {
          readonly TextBox box = new TextBox();
          public void Close() {
            if (ParentForm != null && Contains(box) && !box.ContainsFocus)
              ParentForm.Close();
          }
        }
        class Host : Form {
          readonly Panel side = new Panel();
          public bool Busy => side.ContainsFocus || this.ParentForm != null;
        }
        """,
    }, WinFormsReference.Instance.Folder);
    WinFormsConversionTests.Compile(result.Files);

    Assert.That(result.Files["Pane.cs"], Does.Not.Contain("#if WINFORMS_ORIGINAL"), result.Files["Pane.cs"]);
  }
}
