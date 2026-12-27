namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#770: a <c>SetVisibleCore</c> override and <c>AccessibleDefaultActionDescription</c> import unguarded and compile.</summary>
[TestFixture]
internal sealed class WinFormsSetVisibleCoreImportTests {
  [Test]
  public void Given_AControlAndAFormOverridingSetVisibleCore_When_Imported_Then_BothAreKeptAndOnlyTheFormsIsNoted() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Tray.cs"] = """
        using System.Windows.Forms;
        class Lamp : Control {
          public Lamp() { AccessibleDefaultActionDescription = "Toggle"; }
          protected override void SetVisibleCore(bool value) => base.SetVisibleCore(value);
        }
        class Tray : Form {
          bool _shown;
          protected override void SetVisibleCore(bool value) => base.SetVisibleCore(_shown ? value : false);
        }
        """,
    }, WinFormsReference.Instance.Folder);
    WinFormsConversionTests.Compile(result.Files);
    var code = result.Files["Tray.cs"];
    var notes = result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention && i.Item == "SetVisibleCore").ToList();
    Assert.Multiple(() => {
      Assert.That(code, Does.Not.Contain("#if WINFORMS_ORIGINAL"), code);
      Assert.That(code, Does.Contain("AccessibleDefaultActionDescription = \"Toggle\""));
      Assert.That(notes, Has.Count.EqualTo(1));
      Assert.That(notes[0].Detail, Does.Contain("Application.Run"));
    });
  }
}
