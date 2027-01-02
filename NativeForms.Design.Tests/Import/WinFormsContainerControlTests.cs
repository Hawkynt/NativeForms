namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>
/// #770: the <c>ContainerControl</c> members on a user control, a split container and a form convert unguarded, and a
/// class deriving from <c>ContainerControl</c> derives from <c>UserControl</c>.
/// </summary>
[TestFixture]
internal sealed class WinFormsContainerControlTests {
  [Test]
  public void The_container_members_convert_unguarded() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Editor.cs"] = """
        using System.Drawing;
        using System.Windows.Forms;
        class Editor : UserControl {
          readonly TextBox hint = new TextBox();
          readonly SplitContainer split = new SplitContainer();
          public Editor() {
            Controls.Add(hint);
            Controls.Add(split);
          }
          public void CloseHint() {
            ActiveControl = null;
            if (split.ActiveControl == null)
              split.ActiveControl = split.Panel1;
            SizeF factor = AutoScaleFactor;
            SizeF current = CurrentAutoScaleDimensions;
            this.SelectNextControl(hint, true, true, true, false);
          }
          protected override bool ProcessTabKey(bool forward) => base.ProcessTabKey(forward);
          protected override void UpdateDefaultButton() => base.UpdateDefaultButton();
        }
        class Main : Form {
          protected override bool ProcessTabKey(bool forward) => base.ProcessTabKey(forward);
          protected override void UpdateDefaultButton() => base.UpdateDefaultButton();
          void Fit() {
            PerformAutoScale();
            Control active = ActiveControl;
          }
        }
        class Strip : ContainerControl {
          public Strip() {
            ActiveControl = null;
          }
        }
        """,
    }, WinFormsReference.Instance.Folder);
    WinFormsConversionTests.Compile(result.Files);

    var text = result.Files["Editor.cs"];
    Assert.Multiple(() => {
      Assert.That(text, Does.Not.Contain("#if WINFORMS_ORIGINAL"), text);
      Assert.That(text, Does.Contain("class Strip : UserControl"), text);
      Assert.That(text, Does.Contain("PerformAutoScale();"), "a form scales itself");
    });
  }

  [Test]
  public void A_user_controls_PerformAutoScale_is_dropped_with_its_reason() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Pane.cs"] = """
        using System.Windows.Forms;
        class Pane : UserControl {
          public Pane() {
            PerformAutoScale();
          }
        }
        """,
    }, WinFormsReference.Instance.Folder);
    WinFormsConversionTests.Compile(result.Files);

    Assert.Multiple(() => {
      Assert.That(result.Files["Pane.cs"], Does.Not.Contain("PerformAutoScale"), result.Files["Pane.cs"]);
      Assert.That(result.Report.Items.Where(i => i.Item.EndsWith("PerformAutoScale", StringComparison.Ordinal)).Select(i => i.Detail),
        Has.Some.Contains("scales a whole form at once"), result.Report.ToMarkdown());
    });
  }
}
