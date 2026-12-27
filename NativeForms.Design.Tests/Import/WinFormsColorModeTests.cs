namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>WinForms' color mode and default font (#769) convert unguarded: <c>SetColorMode</c>, <c>ColorMode</c>, <c>SystemColorMode</c>, <c>IsDarkModeEnabled</c>, <c>SetDefaultFont</c>.</summary>
[TestFixture]
internal sealed class WinFormsColorModeTests {
  [Test]
  public void Color_mode_and_default_font_convert_unguarded() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Program.cs"] = """
        using System.Drawing;
        using System.Windows.Forms;
        static class Program {
          static void Main() {
            Application.SetDefaultFont(new Font("Segoe UI", 9f));
            Application.SetColorMode(SystemColorMode.Classic);
            if (Application.ColorMode == SystemColorMode.Dark || Application.SystemColorMode == SystemColorMode.System || Application.IsDarkModeEnabled)
              Application.SetColorMode(SystemColorMode.System);
          }
        }
        """,
    }, WinFormsReference.Instance.Folder);
    WinFormsConversionTests.Compile(result.Files);

    Assert.That(result.Files["Program.cs"], Does.Not.Contain("#if WINFORMS_ORIGINAL").And.Contain("Application.SetColorMode(SystemColorMode.Classic)"), result.Files["Program.cs"]);
  }
}
