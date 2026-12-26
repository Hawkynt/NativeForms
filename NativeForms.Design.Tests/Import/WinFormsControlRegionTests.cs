namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#770: <c>Control.Region</c> in code-behind converts to the compatibility package's property, unguarded.</summary>
[TestFixture]
internal sealed class WinFormsControlRegionTests {
  [Test]
  public void A_Region_set_and_read_in_code_behind_converts_unguarded_through_the_compatibility_package() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Round.cs"] = """
        using System.Drawing;
        using System.Drawing.Drawing2D;
        using System.Windows.Forms;
        class Round : Button {
          protected override void OnResize(System.EventArgs e) {
            base.OnResize(e);
            using (var path = new GraphicsPath()) {
              path.AddEllipse(0, 0, Width, Height);
              Region = new Region(path);
            }
          }
          public bool Shaped => this.Region != null;
          public void Copy(Control other) { other.Region = Region; }
        }
        """,
    }, WinFormsReference.Instance.Folder);
    WinFormsConversionTests.Compile(result.Files);
    var code = result.Files["Round.cs"];

    Assert.Multiple(() => {
      Assert.That(code, Does.Not.Contain("#if WINFORMS_ORIGINAL"), code);
      Assert.That(code, Does.Contain("using Hawkynt.NativeForms.WinForms;"), code);
      Assert.That(code, Does.Contain("this.Region = new global::Hawkynt.NativeForms.WinForms.Drawing.Region(path);").And.Contain("other.Region = this.Region;"), code);
      Assert.That(result.UsesCompat, Is.True);
    });
  }
}
