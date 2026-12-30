namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#770: <c>GetNextControl</c> and <c>ResetText</c> in code-behind convert unguarded.</summary>
[TestFixture]
internal sealed class WinFormsGetNextControlTests {
  [Test]
  public void GetNextControl_and_ResetText_convert_unguarded() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Pane.cs"] = """
        using System.Windows.Forms;
        class Pane : UserControl {
          readonly TextBox box = new TextBox();
          public void Clear() {
            for (var control = GetNextControl(null, true); control != null; control = this.GetNextControl(control, true))
              control.ResetText();
            ResetText();
            box.ResetText();
          }
        }
        """,
    }, WinFormsReference.Instance.Folder);
    WinFormsConversionTests.Compile(result.Files);

    Assert.That(result.Files["Pane.cs"], Does.Not.Contain("#if WINFORMS_ORIGINAL"), result.Files["Pane.cs"]);
  }
}
