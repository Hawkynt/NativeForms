namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#770: <c>Padding</c> arithmetic in code-behind converts unguarded.</summary>
[TestFixture]
internal sealed class WinFormsPaddingTests {
  [Test]
  public void Padding_arithmetic_converts_unguarded() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Host.cs"] = """
        using System.Drawing;
        using System.Windows.Forms;
        class Host : Form {
          readonly Panel side = new Panel();
          public void Arrange() {
            var extra = side.Padding + new Padding(2) - Padding.Empty;
            side.Margin = Padding.Add(side.Margin, Padding.Subtract(extra, new Padding { All = 1 }));
            Size room = side.Padding.Size;
            side.Width += room.Width;
          }
        }
        """,
    }, WinFormsReference.Instance.Folder);
    WinFormsConversionTests.Compile(result.Files);

    Assert.That(result.Files["Host.cs"], Does.Not.Contain("#if WINFORMS_ORIGINAL"), result.Files["Host.cs"]);
  }
}
