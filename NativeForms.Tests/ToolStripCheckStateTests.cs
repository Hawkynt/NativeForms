using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>The three-valued check state of menu items and toolbar buttons, and the shortcut text
/// switch of menu items (#461).</summary>
[TestFixture]
internal sealed class ToolStripCheckStateTests {
  private static MenuStrip CreateMenu(out HeadlessCanvasPeer canvas, out HeadlessBackend backend, params ToolStripItem[] children) {
    var strip = new MenuStrip { Bounds = new(0, 0, 300, 24) };
    var root = new ToolStripMenuItem("Format");
    root.DropDownItems.AddRange(children);
    strip.Items.Add(root);
    backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(strip);
    Application.Run(form, backend);
    canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single();
    return strip;
  }

  [Test]
  public void An_indeterminate_menu_item_paints_the_mixed_mark() {
    var bold = new ToolStripMenuItem("Bold") { CheckState = CheckState.Indeterminate };
    CreateMenu(out var canvas, out var backend, new ToolStripMenuItem("Plain"), bold);
    canvas.RaiseMouseDown(5, 5);

    var g = backend.Created.OfType<HeadlessPopupPeer>().Single().RaisePaint();

    Assert.Multiple(() => {
      Assert.That(bold.Checked, Is.True, "mixed reads as checked, as in WinForms");
      // Row 2 spans y = 23..45; the 8x2 bar sits centered in the 24 px check column.
      Assert.That(g.Operations, Does.Contain("fill #FF1A1A1A 9,33,8,2"), "mixed bar");
      Assert.That(g.Operations, Has.None.StartsWith("line #FF1A1A1A 9,34"), "no check mark");
    });
  }

  [Test]
  public void Menu_item_CheckState_and_Checked_stay_in_step_and_raise_their_events() {
    var item = new ToolStripMenuItem("Bold");
    var checkedChanges = 0;
    var stateChanges = 0;
    item.CheckedChanged += (_, _) => ++checkedChanges;
    item.CheckStateChanged += (_, _) => ++stateChanges;

    item.CheckState = CheckState.Checked;
    item.CheckState = CheckState.Indeterminate; // still checked: only the state event
    item.Checked = false;

    Assert.Multiple(() => {
      Assert.That(item.CheckState, Is.EqualTo(CheckState.Unchecked));
      Assert.That(checkedChanges, Is.EqualTo(2));
      Assert.That(stateChanges, Is.EqualTo(3));
    });
  }

  [Test]
  public void CheckOnClick_turns_a_mixed_menu_item_off() {
    var item = new ToolStripMenuItem("Bold") { CheckOnClick = true, CheckState = CheckState.Indeterminate };

    item.PerformClick();

    Assert.That(item.CheckState, Is.EqualTo(CheckState.Unchecked));
  }

  [Test]
  public void Checking_a_group_member_through_CheckState_unchecks_its_siblings() {
    var small = new ToolStripMenuItem("Small") { CheckedGroup = "size", Checked = true };
    var large = new ToolStripMenuItem("Large") { CheckedGroup = "size" };
    var root = new ToolStripMenuItem("Size");
    root.DropDownItems.AddRange(small, large);
    var smallStates = 0;
    small.CheckStateChanged += (_, _) => ++smallStates;

    large.CheckState = CheckState.Checked;

    Assert.Multiple(() => {
      Assert.That(small.CheckState, Is.EqualTo(CheckState.Unchecked));
      Assert.That(smallStates, Is.EqualTo(1));
    });
  }

  [Test]
  public void Toolbar_button_CheckState_latches_it_and_raises_both_events() {
    var button = new ToolStripButton("Bold");
    var checkedChanges = 0;
    var stateChanges = 0;
    button.CheckedChanged += (_, _) => ++checkedChanges;
    button.CheckStateChanged += (_, _) => ++stateChanges;

    button.CheckState = CheckState.Indeterminate;
    button.CheckState = CheckState.Checked;

    Assert.Multiple(() => {
      Assert.That(button.Checked, Is.True);
      Assert.That(checkedChanges, Is.EqualTo(1));
      Assert.That(stateChanges, Is.EqualTo(2));
    });
  }

  [Test]
  public void ShowShortcutKeys_off_hides_the_text_but_the_chord_still_fires() {
    var save = new ToolStripMenuItem("Save") { ShortcutKeys = Keys.Control | Keys.S, ShowShortcutKeys = false };
    var strip = CreateMenu(out var canvas, out var backend, save);
    var clicks = 0;
    save.Click += (_, _) => ++clicks;
    canvas.RaiseMouseDown(5, 5);

    var g = backend.Created.OfType<HeadlessPopupPeer>().Single().RaisePaint();
    strip.CloseDropDown();
    var fired = strip.ProcessShortcut(Keys.Control | Keys.S);

    Assert.Multiple(() => {
      Assert.That(g.DrewText("Ctrl+S"), Is.False);
      Assert.That(fired, Is.True);
      Assert.That(clicks, Is.EqualTo(1));
    });
  }
}
