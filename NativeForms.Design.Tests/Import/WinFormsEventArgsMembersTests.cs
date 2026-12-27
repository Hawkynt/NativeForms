namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#770: <c>LayoutEventArgs.AffectedComponent</c> and a disposed <c>PaintEventArgs</c> convert unguarded (building one
/// from a GDI+ <c>Graphics</c> is #768's).</summary>
[TestFixture]
internal sealed class WinFormsEventArgsMembersTests {
  [Test]
  public void AffectedComponent_and_a_disposed_PaintEventArgs_convert_unguarded() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Pane.cs"] = """
        using System.Windows.Forms;
        class Pane : Panel {
          readonly Button button = new Button();
          protected override void OnLayout(LayoutEventArgs e) {
            if (e.AffectedComponent == button)
              button.Width = Width / 2;
            base.OnLayout(e);
          }
          static void Done(PaintEventArgs e) => e.Dispose();
        }
        """,
    }, WinFormsReference.Instance.Folder);
    WinFormsConversionTests.Compile(result.Files);

    Assert.That(result.Files["Pane.cs"], Does.Not.Contain("#if WINFORMS_ORIGINAL"), result.Files["Pane.cs"]);
  }
}
