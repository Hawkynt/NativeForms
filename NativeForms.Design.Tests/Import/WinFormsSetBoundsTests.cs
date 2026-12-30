namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#770: <c>SetBounds</c>, a <c>SetBoundsCore</c> override and <c>BoundsSpecified</c> convert unguarded.</summary>
[TestFixture]
internal sealed class WinFormsSetBoundsTests {
  [Test]
  public void SetBounds_and_SetBoundsCore_convert_unguarded() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Square.cs"] = """
        using System.Windows.Forms;
        class Square : UserControl {
          readonly Button button = new Button();
          public Square() {
            button.SetBounds(4, 4, 80, 24);
            button.SetBounds(0, 0, 100, 0, BoundsSpecified.Width);
            Controls.Add(button);
          }
          protected override void SetBoundsCore(int x, int y, int width, int height, BoundsSpecified specified) {
            if ((specified & BoundsSpecified.Size) != BoundsSpecified.None)
              height = width;
            base.SetBoundsCore(x, y, width, height, specified);
          }
        }
        """,
    }, WinFormsReference.Instance.Folder);
    WinFormsConversionTests.Compile(result.Files);

    Assert.That(result.Files["Square.cs"], Does.Not.Contain("#if WINFORMS_ORIGINAL"), result.Files["Square.cs"]);
  }
}
