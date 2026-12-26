namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#770: owned forms, <c>Modal</c> and <c>ShowWithoutActivation</c> in code-behind convert unguarded.</summary>
[TestFixture]
internal sealed class WinFormsFormOwnershipTests {
  [Test]
  public void Ownership_and_activation_members_convert_unguarded() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Main.cs"] = """
        using System.Windows.Forms;
        class Main : Form {
          readonly Form tool = new Form();
          public void Float() {
            AddOwnedForm(tool);
            foreach (Form owned in this.OwnedForms)
              owned.Text = Modal ? "dialog" : "window";
            RemoveOwnedForm(tool);
          }
        }
        class Toast : Form {
          protected override bool ShowWithoutActivation => true;
        }
        """,
    }, WinFormsReference.Instance.Folder);
    WinFormsConversionTests.Compile(result.Files);

    Assert.That(result.Files["Main.cs"], Does.Not.Contain("#if WINFORMS_ORIGINAL"), result.Files["Main.cs"]);
    Assert.That(result.Files["Main.cs"], Does.Contain("protected override bool ShowWithoutActivation => true;"), result.Files["Main.cs"]);
  }
}
