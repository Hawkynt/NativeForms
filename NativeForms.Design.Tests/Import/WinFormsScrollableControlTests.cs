namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>
/// #770: the <c>ScrollableControl</c> members convert unguarded on a panel, a user control and a form, and with a
/// reason on a control that does not scroll itself.
/// </summary>
[TestFixture]
internal sealed class WinFormsScrollableControlTests {
  [Test]
  public void The_scroll_members_convert_unguarded_on_scrolling_containers() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Pane.cs"] = """
        using System.Drawing;
        using System.Windows.Forms;
        class Pane : UserControl {
          readonly Panel list = new Panel();
          public Pane() {
            Controls.Add(list);
            list.AutoScroll = true;
            list.VerticalScroll.Value = 10;
            list.HorizontalScroll.Visible = false;
            list.DockPadding.All = 4;
            list.SetAutoScrollMargin(2, 2);
            list.ScrollControlIntoView(this);
            Point at = AutoScrollPosition;
            var bar = new VScrollProperties(list);
            if (!GetScrollState(ScrollStateUserHasScrolled))
              SetScrollState(ScrollStateFullDrag, true);
          }
          protected override void AdjustFormScrollbars(bool displayScrollbars) => base.AdjustFormScrollbars(displayScrollbars);
        }
        class Main : Form {
          void Reset() {
            VerticalScroll.Value = 0;
            DockPadding.Top = 3;
          }
        }
        class Lane : ScrollableControl {
          public Lane() {
            AutoScroll = true;
          }
        }
        """,
    }, WinFormsReference.Instance.Folder);
    WinFormsConversionTests.Compile(result.Files);

    var text = result.Files["Pane.cs"];
    Assert.Multiple(() => {
      Assert.That(text, Does.Not.Contain("#if WINFORMS_ORIGINAL"), text);
      Assert.That(text, Does.Contain("class Lane : Panel"), text);
    });
  }

  [Test]
  public void The_scroll_members_of_a_split_container_are_kept_as_the_original_and_reported() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Main.cs"] = """
        using System.Windows.Forms;
        class Main : Form {
          readonly SplitContainer split = new SplitContainer();
          void Fit() {
            split.AutoScrollPosition = new System.Drawing.Point(0, 0);
            split.VerticalScroll.Visible = false;
          }
        }
        """,
    }, WinFormsReference.Instance.Folder);
    WinFormsConversionTests.Compile(result.Files);

    var code = result.Files["Main.cs"];
    Assert.Multiple(() => {
      Assert.That(code.Split("#if WINFORMS_ORIGINAL").Length, Is.EqualTo(3), code);
      Assert.That(result.Report.Items.Count(i => i.Detail.Contains("WINFORMS_ORIGINAL", StringComparison.Ordinal)), Is.EqualTo(2), result.Report.ToMarkdown());
    });
  }
}
