namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#770: <c>Control.DrawToBitmap</c> in code-behind converts to the compatibility package's member, unguarded.</summary>
[TestFixture]
internal sealed class WinFormsDrawToBitmapTests {
  [Test]
  public void Given_ASnapshotOfAControl_When_Imported_Then_DrawToBitmapGoesThroughTheCompatibilityPackage() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Snap.cs"] = """
        using System.Drawing;
        using System.Windows.Forms;
        class Snap : UserControl {
          public Bitmap Take(Control source, Bitmap bitmap) {
            source.DrawToBitmap(bitmap, new Rectangle(0, 0, source.Width, source.Height));
            DrawToBitmap(bitmap, ClientRectangle);
            return bitmap;
          }
        }
        """,
    }, WinFormsReference.Instance.Folder);
    WinFormsConversionTests.Compile(result.Files);
    var code = result.Files["Snap.cs"];

    Assert.Multiple(() => {
      Assert.That(code, Does.Not.Contain("#if WINFORMS_ORIGINAL"), code);
      Assert.That(code, Does.Contain("source.DrawToBitmap(bitmap,"), code);
      Assert.That(result.UsesCompat, Is.True);
    });
  }
}
