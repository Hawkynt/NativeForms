namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#770: the index and key members of <c>Controls</c> in code-behind convert unguarded.</summary>
[TestFixture]
internal sealed class WinFormsControlCollectionMembersTests {
  [Test]
  public void The_index_and_key_members_of_Controls_convert_unguarded() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Host.cs"] = """
        using System.Windows.Forms;
        class Host : Form {
          readonly Panel side = new Panel();
          readonly ToolStrip bar = new ToolStrip();
          public void Arrange() {
            Controls.SetChildIndex(side, 0);
            this.Controls.SetChildIndex(bar, Controls.GetChildIndex(side) + 1);
            if (Controls.IndexOf(bar) >= 0 && Controls.GetChildIndex(bar, false) >= 0 && Controls.Owner == this)
              Controls.RemoveAt(0);
            if (Controls.ContainsKey("side") || Controls.IndexOfKey("bar") > 0)
              Controls.RemoveByKey("side");
            Controls["bar"]?.Hide();
          }
        }
        """,
    }, WinFormsReference.Instance.Folder);
    WinFormsConversionTests.Compile(result.Files);

    Assert.That(result.Files["Host.cs"], Does.Not.Contain("#if WINFORMS_ORIGINAL"), result.Files["Host.cs"]);
  }
}
