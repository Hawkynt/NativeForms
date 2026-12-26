namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#770: a <c>Scroll</c> handler that sets <c>ScrollEventArgs.NewValue</c> converts unguarded.</summary>
[TestFixture]
internal sealed class WinFormsScrollNewValueTests {
  [Test]
  public void Setting_NewValue_in_a_Scroll_handler_converts_unguarded() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Snap.cs"] = """
        using System.Windows.Forms;
        class Snap : Form {
          readonly HScrollBar bar = new HScrollBar();
          public Snap() => bar.Scroll += OnBarScroll;
          void OnBarScroll(object sender, ScrollEventArgs e) => e.NewValue = e.NewValue / 10 * 10;
        }
        """,
    }, WinFormsReference.Instance.Folder);
    WinFormsConversionTests.Compile(result.Files);

    Assert.That(result.Files["Snap.cs"], Does.Not.Contain("#if WINFORMS_ORIGINAL"), result.Files["Snap.cs"]);
  }
}
