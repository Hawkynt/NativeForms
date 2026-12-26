namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#770: the <c>Invalidated</c> event, its handler type and <c>OnInvalidated</c> convert unguarded.</summary>
[TestFixture]
internal sealed class WinFormsInvalidatedTests {
  [Test]
  public void Invalidated_and_OnInvalidated_convert_unguarded() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Pane.cs"] = """
        using System.Drawing;
        using System.Windows.Forms;
        class Pane : Panel {
          readonly Label status = new Label();
          Rectangle dirty;
          public Pane() {
            status.Invalidated += new InvalidateEventHandler(OnStatusInvalidated);
            this.Invalidated += (s, e) => dirty = Rectangle.Union(dirty, e.InvalidRect);
          }
          void OnStatusInvalidated(object sender, InvalidateEventArgs e) => dirty = e.InvalidRect;
          protected override void OnInvalidated(InvalidateEventArgs e) {
            base.OnInvalidated(e);
            var whole = new InvalidateEventArgs(ClientRectangle);
            dirty = Rectangle.Union(dirty, whole.InvalidRect);
          }
        }
        """,
    }, WinFormsReference.Instance.Folder);
    WinFormsConversionTests.Compile(result.Files);

    Assert.That(result.Files["Pane.cs"], Does.Not.Contain("#if WINFORMS_ORIGINAL"), result.Files["Pane.cs"]);
  }
}
