using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The editing members of <see cref="ToolStripTextBox"/> and the commit event of <see cref="ToolStripComboBox"/>
/// converted WinForms code calls (#761); each forwards to the hosted control.
/// </summary>
[TestFixture]
internal sealed class ToolStripTextBoxComboBoxMembersTests {
  [Test]
  public void Undo_and_ClearUndo_work_through_the_host() {
    var item = new ToolStripTextBox();
    item.Text = "one";
    item.TextBox.SelectAll();
    item.TextBox.Paste("two");

    var could = item.CanUndo;
    item.Undo();
    var undone = item.Text;
    item.TextBox.SelectAll();
    item.TextBox.Paste("three");
    item.ClearUndo();

    Assert.Multiple(() => {
      Assert.That(could, Is.True);
      Assert.That(undone, Is.EqualTo("one"));
      Assert.That(item.CanUndo, Is.False);
    });
  }

  [Test]
  public void DeselectAll_collapses_the_selection() {
    var item = new ToolStripTextBox { Text = "hello" };
    item.SelectAll();

    item.DeselectAll();

    Assert.That(item.SelectionLength, Is.Zero);
  }

  [Test]
  public void Cut_takes_the_selection_out_of_the_box() {
    var strip = new ToolStrip { Bounds = new(0, 0, 300, 25) };
    var item = new ToolStripTextBox { Text = "hello world" };
    strip.Items.Add(item);
    var form = new Form { Bounds = new(0, 0, 400, 300) };
    form.Controls.Add(strip);
    form.RealizeWindow(new HeadlessBackend());

    item.Select(0, 6);
    item.Cut();

    Assert.That(item.Text, Is.EqualTo("world"));
  }

  [Test]
  public void Copy_Paste_and_ScrollToCaret_do_not_throw_on_a_detached_box() {
    var item = new ToolStripTextBox { Text = "x" };

    Assert.DoesNotThrow(() => {
      item.Copy();
      item.Paste();
      item.ScrollToCaret();
    });
  }

  [Test]
  public void SelectionChangeCommitted_reaches_the_hosted_combo_box() {
    var item = new ToolStripComboBox();
    var commits = 0;
    EventHandler handler = (_, _) => ++commits;
    item.SelectionChangeCommitted += handler;
    item.Items.Add("a");
    item.Items.Add("b");
    var strip = new ToolStrip { Bounds = new(0, 0, 300, 25) };
    strip.Items.Add(item);
    var form = new Form { Bounds = new(0, 0, 400, 300) };
    form.Controls.Add(strip);
    form.RealizeWindow(new HeadlessBackend());
    var canvas = (HeadlessCanvasPeer)item.ComboBox.Peer!;

    canvas.RaiseKeyDown(Keys.Down);
    item.SelectedIndex = 0; // set in code: no commit
    item.SelectionChangeCommitted -= handler;
    canvas.RaiseKeyDown(Keys.Down);

    Assert.That(commits, Is.EqualTo(1));
  }
}
