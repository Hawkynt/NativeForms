namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#770: centering and the desktop coordinates of a form in code-behind convert unguarded.</summary>
[TestFixture]
internal sealed class WinFormsFormPlacementTests {
  [Test]
  public void Centering_and_desktop_coordinates_convert_unguarded() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Main.cs"] = """
        using System.Drawing;
        using System.Windows.Forms;
        class Main : Form {
          public void Place(bool owned) {
            if (owned)
              CenterToParent();
            else
              this.CenterToScreen();
            Point corner = DesktopLocation;
            Rectangle area = this.DesktopBounds;
            SetDesktopLocation(corner.X + 10, corner.Y);
            SetDesktopBounds(area.X, area.Y, area.Width, area.Height + 20);
            DesktopLocation = new Point(0, 0);
          }
        }
        """,
    }, WinFormsReference.Instance.Folder);
    WinFormsConversionTests.Compile(result.Files);

    Assert.That(result.Files["Main.cs"], Does.Not.Contain("#if WINFORMS_ORIGINAL"), result.Files["Main.cs"]);
  }
}
