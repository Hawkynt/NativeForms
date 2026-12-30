namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#770: a Caps Lock warning written against <c>Control.IsKeyLocked</c> imports unguarded and compiles.</summary>
[TestFixture]
internal sealed class WinFormsIsKeyLockedImportTests {
  [Test]
  public void Given_ACapsLockCheck_When_Imported_Then_ItKeepsIsKeyLockedAndCompiles() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Login.cs"] = """
        using System.Windows.Forms;
        class Login : Form {
          readonly Label _warning = new Label();
          protected override void OnKeyUp(KeyEventArgs e) {
            base.OnKeyUp(e);
            _warning.Visible = Control.IsKeyLocked(Keys.CapsLock) || IsKeyLocked(Keys.NumLock);
          }
        }
        """,
    }, WinFormsReference.Instance.Folder);
    WinFormsConversionTests.Compile(result.Files);
    var code = result.Files["Login.cs"];
    Assert.Multiple(() => {
      Assert.That(code, Does.Not.Contain("#if WINFORMS_ORIGINAL"), code);
      Assert.That(code, Does.Contain("IsKeyLocked("));
    });
  }
}
