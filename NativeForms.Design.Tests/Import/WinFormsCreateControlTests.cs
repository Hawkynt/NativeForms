namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#770: an <c>OnCreateControl</c> override and <c>Created</c> convert unguarded, as the toolkit has both.</summary>
[TestFixture]
internal sealed class WinFormsCreateControlTests {
  [Test]
  public void An_OnCreateControl_override_and_Created_convert_unguarded() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Pane.cs"] = """
        using System.Windows.Forms;
        class Pane : UserControl {
          readonly Label caption = new Label();
          protected override void OnCreateControl() {
            base.OnCreateControl();
            if (Created)
              Controls.Add(caption);
          }
        }
        class Gauge : Control {
          public bool Ready => Created;
          protected override void OnCreateControl() => Invalidate();
        }
        """,
    }, WinFormsReference.Instance.Folder);
    WinFormsConversionTests.Compile(result.Files);
    var code = result.Files["Pane.cs"];

    Assert.Multiple(() => {
      Assert.That(code, Does.Not.Contain("#if WINFORMS_ORIGINAL"), code);
      Assert.That(code, Does.Contain("protected override void OnCreateControl() {").And.Contain("base.OnCreateControl();"));
      Assert.That(code, Does.Contain("protected override void OnCreateControl() => Invalidate();"));
    });
  }
}
