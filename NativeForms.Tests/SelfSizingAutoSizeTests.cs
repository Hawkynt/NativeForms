using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #438: <see cref="Control.AutoSize"/> on the controls that fix part of their own size — TrackBar's
/// thickness, the up-down field's height, the strips' row height — and on tool strip items.
/// </summary>
[TestFixture]
internal sealed class SelfSizingAutoSizeTests {
  private static Form Show(params Control[] children) {
    var form = new Form { Bounds = new(0, 0, 600, 400) };
    foreach (var child in children)
      form.Controls.Add(child);

    Application.Run(form, new HeadlessBackend());
    return form;
  }

  [Test]
  public void An_auto_sized_track_bar_fixes_its_thickness_whatever_size_is_assigned() {
    var bar = new TrackBar { Bounds = new(0, 0, 200, 30) };
    var thickness = bar.Theme.ScrollBarSize * 8 / 3;

    bar.AutoSize = true;
    Assert.That(bar.Size, Is.EqualTo(new Size(200, thickness)), "on: the height snaps to the thickness");

    bar.Size = new(300, 80);
    Assert.That(bar.Size, Is.EqualTo(new Size(300, thickness)), "the length stays free");
  }

  [Test]
  public void A_track_bar_keeps_its_size_by_default() {
    var bar = new TrackBar { Bounds = new(0, 0, 200, 30) };

    Assert.Multiple(() => {
      Assert.That(bar.AutoSize, Is.False);
      Assert.That(bar.Size, Is.EqualTo(new Size(200, 30)));
    });
  }

  [Test]
  public void An_auto_sized_track_bar_turns_on_the_spot() {
    var bar = new TrackBar { Bounds = new(0, 0, 200, 30), AutoSize = true };
    var thickness = bar.Theme.ScrollBarSize * 8 / 3;

    bar.Orientation = Orientation.Vertical;

    Assert.That(bar.Size, Is.EqualTo(new Size(thickness, 200)));
  }

  [Test]
  public void An_auto_sized_up_down_is_one_text_line_plus_its_frame_and_padding_high() {
    var spin = new NumericUpDown { Bounds = new(0, 0, 120, 60), AutoSize = true, Padding = new(0, 2, 0, 3) };
    Show(spin);

    Assert.Multiple(() => {
      Assert.That(spin.PreferredHeight, Is.EqualTo(16 + 8));
      Assert.That(spin.Size, Is.EqualTo(new Size(120, 16 + 8 + 5)));
    });
  }

  [Test]
  public void An_up_down_without_AutoSize_keeps_its_height() {
    var spin = new DomainUpDown { Bounds = new(0, 0, 120, 60) };
    Show(spin);

    Assert.That(spin.Size, Is.EqualTo(new Size(120, 60)));
  }

  [Test]
  public void A_tool_strip_is_auto_sized_by_default_and_grows_to_its_row() {
    var strip = new ToolStrip { Dock = DockStyle.Top, Height = 3 };
    Show(strip);

    Assert.Multiple(() => {
      Assert.That(strip.AutoSize, Is.True);
      Assert.That(strip.Height, Is.GreaterThan(3));
    });
  }

  [Test]
  public void A_strip_without_AutoSize_keeps_the_height_it_is_given() {
    var tools = new ToolStrip { Dock = DockStyle.Top, Height = 3, AutoSize = false };
    var menu = new MenuStrip { Dock = DockStyle.Top, Height = 4, AutoSize = false };
    var status = new StatusStrip { Dock = DockStyle.Bottom, Height = 5, AutoSize = false };
    Show(tools, menu, status);

    Assert.Multiple(() => {
      Assert.That(tools.Height, Is.EqualTo(3));
      Assert.That(menu.Height, Is.EqualTo(4));
      Assert.That(status.Height, Is.EqualTo(5));
    });
  }

  [Test]
  public void Switching_AutoSize_back_on_grows_the_strip_again() {
    var menu = new MenuStrip { Dock = DockStyle.Top, Height = 4, AutoSize = false };
    Show(menu);

    menu.AutoSize = true;

    Assert.That(menu.Height, Is.EqualTo(16 + 8));
  }

  [Test]
  public void A_tool_strip_item_is_measured_unless_AutoSize_is_off() {
    var strip = new ToolStrip { Dock = DockStyle.Top };
    var measured = new ToolStripButton { Text = "Open", Size = new(90, 22) };
    var fixedWidth = new ToolStripButton { Text = "Open", Size = new(90, 22), AutoSize = false };
    strip.Items.Add(measured);
    strip.Items.Add(fixedWidth);
    Show(strip);

    Assert.Multiple(() => {
      Assert.That(measured.AutoSize, Is.True, "the Windows Forms default");
      Assert.That(strip.MeasureItemWidth(0), Is.Not.EqualTo(90));
      Assert.That(strip.MeasureItemWidth(1), Is.EqualTo(90));
    });
  }

  [Test]
  public void Turning_an_item_s_AutoSize_off_re_measures_the_strip() {
    var strip = new ToolStrip { Dock = DockStyle.Top };
    var item = new ToolStripButton { Text = "Open", Size = new(90, 22) };
    strip.Items.Add(item);
    Show(strip);
    _ = strip.MeasureItemWidth(0);

    item.AutoSize = false;

    Assert.That(strip.MeasureItemWidth(0), Is.EqualTo(90));
  }

  [Test]
  public void The_strips_and_self_sizing_controls_raise_AutoSizeChanged() {
    var raised = 0;
    Control[] controls = [new ToolStrip(), new MenuStrip(), new StatusStrip(), new TrackBar(), new NumericUpDown()];
    foreach (var control in controls)
      control.AutoSizeChanged += (_, _) => ++raised;

    foreach (var control in controls)
      control.AutoSize = !control.AutoSize;

    Assert.That(raised, Is.EqualTo(controls.Length));
  }
}
