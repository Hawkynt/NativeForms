using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The drop-down item and split button members converted WinForms code calls (#761):
/// <see cref="ToolStripDropDownItem.ShowDropDown"/>, <see cref="ToolStripDropDownItem.HideDropDown"/>, the
/// show/hide hooks, <see cref="ToolStripDropDownItem.DropDownDirection"/> and
/// <see cref="ToolStripDropDownItem.DropDownLocation"/>, and the split button's zone bounds and states.
/// </summary>
[TestFixture]
internal sealed class ToolStripDropDownItemMembersTests {
  private static HeadlessBackend Realize(Control strip) {
    var backend = new HeadlessBackend();
    var form = new Form { Bounds = new(0, 0, 400, 300) };
    form.Controls.Add(strip);
    form.RealizeWindow(backend);
    return backend;
  }

  private static HeadlessPopupPeer LastPopup(HeadlessBackend backend) => backend.Created.OfType<HeadlessPopupPeer>().Last();

  private sealed class HookedButton : ToolStripDropDownButton {
    public List<string> Calls { get; } = [];
    public HookedButton() : base() {
      this.Text = "Pick";
      this.DropDownItems.Add("a");
      this.DropDownOpened += (_, _) => this.Calls.Add("opened");
      this.DropDownClosed += (_, _) => this.Calls.Add("closed");
    }

    protected override void OnDropDownShow(EventArgs e) => this.Calls.Add("show");
    protected override void OnDropDownHide(EventArgs e) => this.Calls.Add("hide");
  }

  [Test]
  public void ShowDropDown_and_HideDropDown_open_and_close_it_with_the_hooks_before_the_events() {
    var strip = new ToolStrip { Bounds = new(0, 0, 300, 25) };
    var button = new HookedButton();
    strip.Items.Add(button);
    Realize(strip);

    button.ShowDropDown();
    var open = button.DropDown.IsOpen;
    button.HideDropDown();

    Assert.Multiple(() => {
      Assert.That(open, Is.True);
      Assert.That(button.DropDown.IsOpen, Is.False);
      Assert.That(button.Calls, Is.EqualTo(new[] { "show", "opened", "hide", "closed" }));
    });
  }

  [Test]
  public void ShowDropDown_opens_a_menu_bar_item() {
    var bar = new MenuStrip { Bounds = new(0, 0, 300, 24) };
    var file = new ToolStripMenuItem("File");
    file.DropDownItems.Add("Open");
    bar.Items.Add(file);
    Realize(bar);

    file.ShowDropDown();

    Assert.That(file.DropDown.IsOpen, Is.True);
  }

  [Test]
  public void DropDownDirection_defaults_to_below_on_a_strip_and_beside_in_a_menu() {
    var strip = new ToolStrip();
    var button = new ToolStripDropDownButton("Pick");
    strip.Items.Add(button);
    var parent = new ToolStripMenuItem("Parent");
    var child = new ToolStripMenuItem("Child");
    parent.DropDownItems.Add(child);

    Assert.Multiple(() => {
      Assert.That(button.DropDownDirection, Is.EqualTo(ToolStripDropDownDirection.BelowRight));
      Assert.That(child.DropDownDirection, Is.EqualTo(ToolStripDropDownDirection.Right));
    });

    button.DropDownDirection = ToolStripDropDownDirection.AboveLeft;
    Assert.That(button.DropDownDirection, Is.EqualTo(ToolStripDropDownDirection.AboveLeft));
  }

  [Test]
  public void The_drop_down_opens_at_DropDownLocation_in_the_set_direction() {
    var strip = new ToolStrip { Bounds = new(0, 100, 300, 25) };
    var button = new ToolStripDropDownButton("Pick") { DropDownDirection = ToolStripDropDownDirection.AboveRight };
    button.DropDownItems.Add("a");
    strip.Items.Add(button);
    var backend = Realize(strip);
    var expected = button.DropDownLocation;

    button.ShowDropDown();

    var shown = LastPopup(backend).ShowCalls[^1];
    Assert.Multiple(() => {
      Assert.That(shown.Location, Is.EqualTo(expected));
      Assert.That(shown.Location.Y + shown.Size.Height, Is.EqualTo(strip.PointToScreen(new(0, button.Bounds.Y)).Y), "it ends at the item's top edge");
    });
  }

  [Test]
  public void DropDownLocation_is_empty_off_a_strip() {
    Assert.That(new ToolStripDropDownButton("x").DropDownLocation, Is.EqualTo(Point.Empty));
  }

  [Test]
  public void Split_button_zones_split_the_slot_at_the_arrow_zone() {
    var strip = new ToolStrip { Bounds = new(0, 0, 300, 25) };
    var split = new ToolStripSplitButton("Save") { DropDownButtonWidth = 14 };
    strip.Items.Add(split);
    Realize(strip);
    var size = split.Bounds.Size;

    Assert.Multiple(() => {
      Assert.That(split.DropDownButtonBounds, Is.EqualTo(new Rectangle(size.Width - 14, 0, 14, size.Height)));
      Assert.That(split.ButtonBounds, Is.EqualTo(new Rectangle(0, 0, size.Width - 15, size.Height)));
      Assert.That(split.SplitterBounds, Is.EqualTo(new Rectangle(size.Width - 15, 0, 1, size.Height)));
    });
  }

  [Test]
  public void ResetDropDownButtonWidth_goes_back_to_12() {
    var split = new ToolStripSplitButton { DropDownButtonWidth = 30 };

    split.ResetDropDownButtonWidth();

    Assert.That(split.DropDownButtonWidth, Is.EqualTo(12));
  }

  [Test]
  public void Split_button_states_follow_the_highlight_and_the_open_drop_down() {
    var strip = new ToolStrip { Bounds = new(0, 0, 300, 25) };
    var split = new ToolStripSplitButton("Save");
    split.DropDownItems.Add("As…");
    strip.Items.Add(split);
    Realize(strip);

    Assert.That((split.ButtonSelected, split.DropDownButtonPressed, split.ButtonPressed), Is.EqualTo((false, false, false)));

    split.ShowDropDown();

    Assert.Multiple(() => {
      Assert.That(split.DropDownButtonPressed, Is.True);
      Assert.That(split.ButtonSelected, Is.True, "an open drop-down keeps the main zone hot");
      Assert.That(split.DropDownButtonSelected, Is.EqualTo(split.Selected));
    });
  }
}
