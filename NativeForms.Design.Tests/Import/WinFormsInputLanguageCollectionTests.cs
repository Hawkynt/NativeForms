namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>The installed input languages as WinForms' <c>InputLanguageCollection</c> (#769) convert unguarded.</summary>
[TestFixture]
internal sealed class WinFormsInputLanguageCollectionTests {
  [Test]
  public void The_input_language_collection_converts_unguarded() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Main.cs"] = """
        using System.Windows.Forms;
        class Main : Form {
          void Go() {
            InputLanguageCollection installed = InputLanguage.InstalledInputLanguages;
            var copy = new InputLanguage[installed.Count];
            installed.CopyTo(copy, 0);
            if (installed.Contains(InputLanguage.DefaultInputLanguage) && installed.IndexOf(installed[0]) == 0)
              Text = installed[0].LayoutName;
          }
        }
        """,
    }, WinFormsReference.Instance.Folder);
    WinFormsConversionTests.Compile(result.Files);

    Assert.That(result.Files["Main.cs"], Does.Not.Contain("#if WINFORMS_ORIGINAL").And.Contain("installed.CopyTo(copy, 0)"), result.Files["Main.cs"]);
  }
}
