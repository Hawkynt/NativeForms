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
      Assert.That(result.Files["Main.cs"], Does.Not.Contain("MenuStart"), result.Files["Main.cs"]);
      Assert.That(result.Report.Items.Where(i => i.Outcome == MigrationOutcome.Adjusted && i.Item == "Form.MenuStart").Select(i => i.Detail),
        Has.One.StartsWith("Dropped: "), result.Report.ToMarkdown());
      Assert.That(result.Files["Main.cs"], Does.Contain("Opacity = 0.9"), result.Files["Main.cs"]);
    });
  }
  [Test]
  public void A_dropped_event_subscribed_without_a_receiver_is_dropped_too() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Main.cs"] = """
        using System;
        using System.Windows.Forms;
        class Main : Form {
          public Main() {
            MenuStart += OnMenu;
            MenuComplete -= OnMenu;
            MenuStart += (s, e) => Text = "menu";
            base.MenuComplete += new EventHandler(OnMenu);
          }
          void OnMenu(object sender, EventArgs e) { }
        }
        """,
    }, WinFormsReference.Instance.Folder);
    WinFormsConversionTests.Compile(result.Files);

    var text = result.Files["Main.cs"];
    Assert.Multiple(() => {
      Assert.That(text, Does.Not.Contain("MenuStart").And.Not.Contain("MenuComplete").And.Not.Contain("WINFORMS_ORIGINAL"), text);
      Assert.That(result.Report.Items.Count(i => i.Outcome == MigrationOutcome.Adjusted && i.Item is "Form.MenuStart" or "Form.MenuComplete" && i.Detail.StartsWith("Dropped: ")),
        Is.EqualTo(4), result.Report.ToMarkdown());
    });
  }

  [Test]
  public void A_missing_inherited_member_used_without_a_receiver_is_kept_as_the_original() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Main.cs"] = """
        using System;
        using System.Windows.Forms;
        class Main : Form {
          public Main() {
            RecreateHandle();
            Text = "kept";
          }
        }
        """,
    }, WinFormsReference.Instance.Folder);
    WinFormsConversionTests.Compile(result.Files);

    var text = result.Files["Main.cs"].ReplaceLineEndings("\n");
    Assert.Multiple(() => {
      Assert.That(text, Does.Contain("#if WINFORMS_ORIGINAL\nRecreateHandle();\n#endif"), text);
      Assert.That(text, Does.Contain("Text = \"kept\";"), text);
    });
  }
}
