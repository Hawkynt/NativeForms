namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#770: the split container, scroll bar and splitter members left over — kept where NativeForms has them, dropped where it has nothing to apply.</summary>
[TestFixture]
internal sealed class WinFormsSplitScrollBarLeftoversTests {
  [Test]
  public void The_split_container_members_are_kept() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Main.cs"] = """
        using System.Drawing;
        using System.Windows.Forms;
        class Main : Form {
          readonly SplitContainer split = new SplitContainer();
          public Rectangle Bar() {
            split.OnSplitterMoved(new SplitterEventArgs(1, 2, 3, 4));
            split.OnSplitterMoving(new SplitterCancelEventArgs(1, 2, 3, 4));
            return split.SplitterRectangle;
          }
        }
        """,
    }, WinFormsReference.Instance.Folder);
    WinFormsConversionTests.Compile(result.Files);

    var text = result.Files["Main.cs"];
    Assert.Multiple(() => {
      Assert.That(text, Does.Not.Contain("WINFORMS_ORIGINAL"), text);
      Assert.That(text, Does.Contain("split.SplitterRectangle").And.Contain("split.OnSplitterMoved("), text);
    });
  }

  [Test]
  public void The_IME_mode_event_and_the_scroll_bar_scaling_switch_are_dropped() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Main.cs"] = """
        using System;
        using System.Windows.Forms;
        class Main : Form {
          readonly TextBox text = new TextBox();
          readonly VScrollBar bar = new VScrollBar();
          readonly Splitter splitter = new Splitter();
          public Main() {
            text.ImeModeChanged += OnIme;
            splitter.ImeModeChanged += OnIme;
            bar.ScaleScrollBarForDpiChange = false;
            bar.Value = 3;
          }
          void OnIme(object sender, EventArgs e) { }
        }
        """,
    }, WinFormsReference.Instance.Folder);
    WinFormsConversionTests.Compile(result.Files);

    var text = result.Files["Main.cs"];
    Assert.Multiple(() => {
      Assert.That(text, Does.Not.Contain("ImeModeChanged").And.Not.Contain("ScaleScrollBarForDpiChange").And.Not.Contain("WINFORMS_ORIGINAL"), text);
      Assert.That(text, Does.Contain("bar.Value = 3;"), text);
    });
  }
}
