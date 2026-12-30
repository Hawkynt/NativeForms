namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#770: <c>ProcessCmdKey</c> and <c>ProcessDialogKey</c> overrides convert unguarded, as the toolkit has both.</summary>
[TestFixture]
internal sealed class WinFormsKeyPreprocessingTests {
  [Test]
  public void ProcessCmdKey_and_ProcessDialogKey_overrides_convert_unguarded() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Main.cs"] = """
        using System.Windows.Forms;
        class Main : Form {
          protected override bool ProcessCmdKey(ref Message msg, Keys keyData) {
            if (keyData == (Keys.Control | Keys.S)) { Text = "saved"; return true; }
            return base.ProcessCmdKey(ref msg, keyData);
          }
        }
        class Grid : UserControl {
          protected override bool ProcessDialogKey(Keys keyData) => keyData == Keys.Enter || base.ProcessDialogKey(keyData);
          protected override bool ProcessKeyMessage(ref Message m) => m.Msg == 0x102 || base.ProcessKeyMessage(ref m);
        }
        """,
    }, WinFormsReference.Instance.Folder);
    WinFormsConversionTests.Compile(result.Files);
    var code = result.Files["Main.cs"];

    Assert.Multiple(() => {
      Assert.That(code, Does.Not.Contain("#if WINFORMS_ORIGINAL"), code);
      Assert.That(code, Does.Contain("protected override bool ProcessCmdKey(ref Message msg, Keys keyData) {").And.Contain("return base.ProcessCmdKey(ref msg, keyData);"));
      Assert.That(code, Does.Contain("protected override bool ProcessDialogKey(Keys keyData) =>"));
      Assert.That(code, Does.Contain("protected override bool ProcessKeyMessage(ref Message m) =>"));
    });
  }
}
