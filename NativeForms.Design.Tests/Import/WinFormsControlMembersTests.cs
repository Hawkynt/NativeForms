namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>
/// The Control, ScrollableControl and container members converted code used to lose (#770): each converts
/// unguarded, and the converted code compiles against the toolkit.
/// </summary>
[TestFixture]
internal sealed class WinFormsControlMembersTests {
  private static string Converts(string body, string extra = "") {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Main.cs"] = $$"""
        using System;
        using System.Drawing;
        using System.Windows.Forms;
        class Main : Form {
          Panel panel = new Panel();
          Button button = new Button();
          TextBox box = new TextBox();
          void Go(object sender, EventArgs e) {
        {{body}}
          }
        {{extra}}
        }
        """,
    }, WinFormsReference.Instance.Folder);
    WinFormsConversionTests.Compile(result.Files);
    var code = result.Files["Main.cs"];
    Assert.That(code, Does.Not.Contain("#if WINFORMS_ORIGINAL"), code);
    return code;
  }

  [Test]
  public void ClientSize_on_any_control_converts_unguarded() {
    var code = Converts("""
          panel.ClientSize = new Size(120, 80);
          var inner = box.ClientSize;
          button.Width = panel.ClientSize.Width - inner.Height;
      """, """
          class Gauge : Control {
            void Fit() { ClientSize = new Size(ClientSize.Width, 20); }
          }
      """);
    Assert.That(code, Does.Contain("panel.ClientSize = new Size(120, 80);").And.Contain("ClientSize = new Size(ClientSize.Width, 20);"));
  }
}
