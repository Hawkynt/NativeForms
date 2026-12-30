namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#770: assigning <c>Control.Parent</c> in code-behind converts unguarded.</summary>
[TestFixture]
internal sealed class WinFormsParentSetterTests {
  [Test]
  public void Assigning_Parent_converts_unguarded() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Main.cs"] = """
        using System.Windows.Forms;
        class Main : Form {
          readonly Panel host = new Panel();
          void Dock(Control tool, bool floating) {
            tool.Parent = floating ? null : host;
            var label = new Label { Parent = this, Text = "ready" };
          }
        }
        """,
    }, WinFormsReference.Instance.Folder);
    WinFormsConversionTests.Compile(result.Files);
    var code = result.Files["Main.cs"];

    Assert.Multiple(() => {
      Assert.That(code, Does.Not.Contain("#if WINFORMS_ORIGINAL"), code);
      Assert.That(code, Does.Contain("tool.Parent = floating ? null : host;"));
    });
  }
}
