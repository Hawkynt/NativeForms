namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#770: <c>Control.Capture</c> in code-behind converts unguarded.</summary>
[TestFixture]
internal sealed class WinFormsControlCaptureTests {
  [Test]
  public void Capture_read_and_written_in_code_behind_converts_unguarded() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Grip.cs"] = """
        using System.Windows.Forms;
        class Grip : Control {
          bool dragging;
          protected override void OnMouseDown(MouseEventArgs e) {
            base.OnMouseDown(e);
            Capture = true;
            dragging = Capture;
          }
          protected override void OnMouseUp(MouseEventArgs e) {
            if (Capture) Capture = false;
            dragging = false;
            base.OnMouseUp(e);
          }
        }
        """,
    }, WinFormsReference.Instance.Folder);
    WinFormsConversionTests.Compile(result.Files);

    Assert.That(result.Files["Grip.cs"], Does.Not.Contain("#if WINFORMS_ORIGINAL"), result.Files["Grip.cs"]);
  }
}
