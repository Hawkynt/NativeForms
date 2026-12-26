namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#770: overrides of <c>OnClosing</c> and <c>OnClosed</c> are kept, and the menu-loop and transparency members dropped.</summary>
[TestFixture]
internal sealed class WinFormsFormClosingOverridesTests {
  [Test]
  public void The_closing_overrides_stay_overrides() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Main.cs"] = """
        using System;
        using System.ComponentModel;
        using System.Windows.Forms;
        class Main : Form {
          bool dirty;
          protected override void OnClosing(CancelEventArgs e) {
            e.Cancel = dirty;
            base.OnClosing(e);
          }
          protected override void OnClosed(EventArgs e) {
            base.OnClosed(e);
            dirty = false;
          }
          public bool Ask() {
            var args = new FormClosingEventArgs(CloseReason.UserClosing, dirty);
            OnFormClosing(args);
            return !args.Cancel;
          }
        }
        """,
    }, WinFormsReference.Instance.Folder);
    WinFormsConversionTests.Compile(result.Files);

    Assert.Multiple(() => {
      Assert.That(result.Files["Main.cs"], Does.Not.Contain("#if WINFORMS_ORIGINAL"), result.Files["Main.cs"]);
      Assert.That(result.Files["Main.cs"], Does.Contain("protected override void OnClosing(CancelEventArgs e)"), result.Files["Main.cs"]);
      Assert.That(result.Files["Main.cs"], Does.Contain("protected override void OnClosed(EventArgs e)"), result.Files["Main.cs"]);
    });
  }

  [Test]
  public void AllowTransparency_and_the_menu_loop_events_are_dropped() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Main.cs"] = """
        using System;
        using System.Windows.Forms;
        class Main : Form {
          public Main() {
            AllowTransparency = true;
            Opacity = 0.9;
            this.MenuStart += OnMenu;
            this.MenuComplete += OnMenu;
          }
          void OnMenu(object sender, EventArgs e) { }
        }
        """,
    }, WinFormsReference.Instance.Folder);
    WinFormsConversionTests.Compile(result.Files);

    Assert.Multiple(() => {
      Assert.That(result.Files["Main.cs"], Does.Not.Contain("AllowTransparency ="), result.Files["Main.cs"]);
      Assert.That(result.Files["Main.cs"].ReplaceLineEndings("\n"), Does.Contain("#if WINFORMS_ORIGINAL\nthis.MenuStart += OnMenu;\n#endif"), result.Files["Main.cs"]);
      Assert.That(result.Files["Main.cs"], Does.Contain("Opacity = 0.9"), result.Files["Main.cs"]);
    });
  }
}
