namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#770: <c>GetContainerControl</c> and <c>IContainerControl</c> in code-behind import unguarded and compile.</summary>
[TestFixture]
internal sealed class WinFormsGetContainerControlTests {
  [Test]
  public void Given_CodeAskingForTheContainer_When_Imported_Then_ItKeepsGetContainerControlAndTheInterface() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Field.cs"] = """
        using System.Windows.Forms;
        class Field : UserControl {
          readonly TextBox _box = new TextBox();
          public Field() { Controls.Add(_box); }
          public bool Active => GetContainerControl()?.ActiveControl == this;
          public void Activate() {
            IContainerControl container = _box.GetContainerControl();
            container?.ActivateControl(_box);
          }
        }
        """,
    }, WinFormsReference.Instance.Folder);
    WinFormsConversionTests.Compile(result.Files);
    var code = result.Files["Field.cs"];

    Assert.Multiple(() => {
      Assert.That(code, Does.Not.Contain("#if WINFORMS_ORIGINAL"), code);
      Assert.That(code, Does.Contain("GetContainerControl()"), code);
    });
  }
}
