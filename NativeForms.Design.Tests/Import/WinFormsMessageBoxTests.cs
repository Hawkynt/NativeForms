namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>The message box members of #769 convert unguarded: the alias icons, Cancel / Try Again / Continue and the Help overloads.</summary>
[TestFixture]
internal sealed class WinFormsMessageBoxTests {
  [Test]
  public void Alias_icons_CancelTryContinue_and_the_help_overloads_convert_unguarded() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Main.cs"] = """
        using System.Windows.Forms;
        class Main : Form {
          void Go() {
            MessageBox.Show("Low on disk", "App", MessageBoxButtons.OK, MessageBoxIcon.Exclamation);
            MessageBox.Show(this, "Gone", "App", MessageBoxButtons.OK, MessageBoxIcon.Hand);
            MessageBox.Show("Stop", "App", MessageBoxButtons.OK, MessageBoxIcon.Stop);
            MessageBox.Show("Note", "App", MessageBoxButtons.OK, MessageBoxIcon.Asterisk);
            if (MessageBox.Show("Disk?", "Copy", MessageBoxButtons.CancelTryContinue) == DialogResult.Continue) Text = "go";
            if (MessageBox.Show("Disk?", "Copy", MessageBoxButtons.CancelTryContinue) == DialogResult.TryAgain) Text = "again";
            MessageBox.Show("Bad", "App", MessageBoxButtons.OK, MessageBoxIcon.Error, MessageBoxDefaultButton.Button1, 0, true);
            MessageBox.Show("Bad", "App", MessageBoxButtons.OK, MessageBoxIcon.Error, MessageBoxDefaultButton.Button1, 0, "help.chm");
            MessageBox.Show("Bad", "App", MessageBoxButtons.OK, MessageBoxIcon.Error, MessageBoxDefaultButton.Button1, 0, "help.chm", "input");
            MessageBox.Show("Bad", "App", MessageBoxButtons.OK, MessageBoxIcon.Error, MessageBoxDefaultButton.Button1, 0, "help.chm", HelpNavigator.Index);
            MessageBox.Show("Bad", "App", MessageBoxButtons.OK, MessageBoxIcon.Error, MessageBoxDefaultButton.Button1, 0, "help.chm", HelpNavigator.Topic, "input.htm");
            MessageBox.Show(this, "Bad", "App", MessageBoxButtons.OK, MessageBoxIcon.Error, MessageBoxDefaultButton.Button1, 0, "help.chm");
            MessageBox.Show(this, "Bad", "App", MessageBoxButtons.OK, MessageBoxIcon.Error, MessageBoxDefaultButton.Button1, 0, "help.chm", "input");
            MessageBox.Show(this, "Bad", "App", MessageBoxButtons.OK, MessageBoxIcon.Error, MessageBoxDefaultButton.Button1, 0, "help.chm", HelpNavigator.Find);
            MessageBox.Show(this, "Bad", "App", MessageBoxButtons.OK, MessageBoxIcon.Error, MessageBoxDefaultButton.Button1, 0, "help.chm", HelpNavigator.Topic, "input.htm");
          }
        }
        """,
    }, WinFormsReference.Instance.Folder);
    WinFormsConversionTests.Compile(result.Files);

    Assert.That(result.Files["Main.cs"], Does.Not.Contain("#if WINFORMS_ORIGINAL").And.Contain("MessageBoxIcon.Exclamation").And.Contain("DialogResult.Continue"), result.Files["Main.cs"]);
  }
}
