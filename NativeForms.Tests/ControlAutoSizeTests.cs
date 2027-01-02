using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #438: <see cref="Control.AutoSize"/> and <see cref="AutoSizeMode"/> on the containers — the
/// Windows Forms <c>DefaultLayout</c> rules: a container prefers its children's extent plus its padding,
/// the container it sits in applies that in its layout pass, <see cref="AutoSizeMode.GrowOnly"/> never
/// shrinks and <see cref="AutoSizeMode.GrowAndShrink"/> fits exactly.
/// </summary>
[TestFixture]
internal sealed class ControlAutoSizeTests {
  private static Form Show(params Control[] children) {
    var form = new Form { Bounds = new(0, 0, 600, 400) };
    foreach (var child in children)
      form.Controls.Add(child);

    Application.Run(form, new HeadlessBackend());
    return form;
  }

  [Test]
  public void It_is_off_and_GrowOnly_by_default() {
    var panel = new Panel();

    Assert.Multiple(() => {
      Assert.That(panel.AutoSize, Is.False);
      Assert.That(panel.AutoSizeMode, Is.EqualTo(AutoSizeMode.GrowOnly));
      Assert.That(new GroupBox().AutoSizeMode, Is.EqualTo(AutoSizeMode.GrowOnly));
      Assert.That(new Form().AutoSizeMode, Is.EqualTo(AutoSizeMode.GrowOnly));
    });
  }

  [Test]
  public void An_undefined_mode_is_rejected()
      => Assert.That(() => new Panel().AutoSizeMode = (AutoSizeMode)7, Throws.InstanceOf<ArgumentOutOfRangeException>());

  [Test]
  public void AutoSizeChanged_is_raised_once_per_change() {
    var panel = new Panel();
    var raised = 0;
    panel.AutoSizeChanged += (_, _) => ++raised;

    panel.AutoSize = true;
    panel.AutoSize = true;
    panel.AutoSize = false;

    Assert.That(raised, Is.EqualTo(2));
  }

  [Test]
  public void Given_a_GrowAndShrink_panel_when_a_child_moves_right_by_50_then_the_panel_widens_by_50() {
    var child = new Button { Bounds = new(10, 10, 80, 30) };
    var panel = new Panel { Location = new(20, 20), AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
    panel.Controls.Add(child);
    Show(panel);
    var width = panel.Width;

    child.Left += 50;

    Assert.Multiple(() => {
      Assert.That(width, Is.EqualTo(90), "the child's right edge");
      Assert.That(panel.Width, Is.EqualTo(width + 50));
      Assert.That(panel.Height, Is.EqualTo(40));
    });
  }

  [Test]
  public void A_GrowAndShrink_panel_shrinks_back_when_the_child_moves_back() {
    var child = new Button { Bounds = new(60, 10, 80, 30) };
    var panel = new Panel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
    panel.Controls.Add(child);
    Show(panel);

    child.Left = 10;

    Assert.That(panel.Size, Is.EqualTo(new Size(90, 40)));
  }

  [Test]
  public void A_GrowOnly_panel_grows_but_never_shrinks_below_its_designed_size() {
    var child = new Button { Bounds = new(10, 10, 80, 30) };
    var panel = new Panel { Size = new(200, 100), AutoSize = true };
    panel.Controls.Add(child);
    Show(panel);

    Assert.That(panel.Size, Is.EqualTo(new Size(200, 100)), "the content fits, the designed size stays");

    child.Left = 300;
    Assert.That(panel.Size, Is.EqualTo(new Size(380, 100)), "it grows to fit");

    child.Left = 10;
    Assert.That(panel.Size, Is.EqualTo(new Size(380, 100)), "and never shrinks");
  }

  [Test]
  public void The_padding_and_the_child_margin_count() {
    var child = new Button { Bounds = new(10, 10, 80, 30), Margin = new(3) };
    var panel = new Panel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new(5, 6, 7, 8) };
    panel.Controls.Add(child);
    Show(panel);

    Assert.That(panel.Size, Is.EqualTo(new Size(90 + 3 + 7, 40 + 3 + 8)));
  }

  [Test]
  public void An_empty_GrowAndShrink_panel_fits_its_padding() {
    var panel = new Panel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new(4) };
    Show(panel);

    Assert.That(panel.Size, Is.EqualTo(new Size(8, 8)));
  }

  [Test]
  public void A_panel_anchored_right_grows_leftwards() {
    var child = new Button { Bounds = new(0, 0, 80, 30) };
    var panel = new Panel { Bounds = new(400, 10, 80, 30), Anchor = AnchorStyles.Top | AnchorStyles.Right, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
    panel.Controls.Add(child);
    Show(panel);

    child.Width = 130;

    Assert.That(panel.Bounds, Is.EqualTo(new Rectangle(350, 10, 130, 30)), "the right edge stays where it is anchored");
  }

  [Test]
  public void A_panel_docked_top_takes_its_preferred_height() {
    var child = new Button { Bounds = new(0, 0, 80, 30) };
    var panel = new Panel { Dock = DockStyle.Top, Height = 200, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
    panel.Controls.Add(child);
    var fill = new Panel { Dock = DockStyle.Fill };
    var form = Show(fill, panel);

    Assert.Multiple(() => {
      Assert.That(panel.Bounds, Is.EqualTo(new Rectangle(0, 0, form.Width, 30)));
      Assert.That(fill.Top, Is.EqualTo(30));
    });
  }

  [Test]
  public void MaximumSize_caps_and_MinimumSize_floors_the_fitted_size() {
    var child = new Button { Bounds = new(10, 10, 300, 300) };
    var capped = new Panel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, MaximumSize = new(100, 0) };
    capped.Controls.Add(child);
    var floored = new Panel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, MinimumSize = new(50, 50), Top = 320 };
    Show(capped, floored);

    Assert.Multiple(() => {
      Assert.That(capped.Size, Is.EqualTo(new Size(100, 310)));
      Assert.That(floored.Size, Is.EqualTo(new Size(50, 50)));
    });
  }

  [Test]
  public void A_nested_auto_sized_panel_grows_its_auto_sized_parent() {
    var child = new Button { Bounds = new(0, 0, 80, 30) };
    var inner = new Panel { Location = new(10, 10), AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
    inner.Controls.Add(child);
    var outer = new Panel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
    outer.Controls.Add(inner);
    Show(outer);

    child.Width = 200;

    Assert.Multiple(() => {
      Assert.That(inner.Size, Is.EqualTo(new Size(200, 30)));
      Assert.That(outer.Size, Is.EqualTo(new Size(210, 40)));
    });
  }

  [Test]
  public void An_unparented_panel_waits_for_its_container() {
    var panel = new Panel { Size = new(10, 10), AutoSizeMode = AutoSizeMode.GrowAndShrink };
    panel.Controls.Add(new Button { Bounds = new(5, 5, 50, 20) });

    panel.AutoSize = true;
    Assert.That(panel.Size, Is.EqualTo(new Size(10, 10)), "as in Windows Forms, the container applies AutoSize");

    Show(panel);
    Assert.That(panel.Size, Is.EqualTo(new Size(55, 25)));
  }

  [Test]
  public void PreferredSize_is_the_unconstrained_preferred_size() {
    var panel = new Panel { Padding = new(2) };
    panel.Controls.Add(new Button { Bounds = new(0, 0, 50, 20) });

    Assert.That(panel.PreferredSize, Is.EqualTo(panel.GetPreferredSize(Size.Empty)).And.EqualTo(new Size(52, 22)));
  }

  [Test]
  public void The_preferred_size_respects_the_limits() {
    var panel = new Panel { MinimumSize = new(120, 40) };

    Assert.That(panel.GetPreferredSize(Size.Empty), Is.EqualTo(new Size(120, 40)), "an empty panel prefers nothing, the floor lifts it");
  }

  [Test]
  public void A_group_box_fits_its_children_plus_its_frame_and_caption() {
    var child = new Button { Bounds = new(10, 30, 80, 30) };
    var box = new GroupBox { Text = "Group", AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
    box.Controls.Add(child);
    Show(box);
    var display = box.DisplayRectangle;

    Assert.That(box.Size, Is.EqualTo(new Size(90 + (box.Width - display.Right), 60 + (box.Height - display.Bottom))));
  }

  [Test]
  public void An_auto_sized_form_grows_to_its_children() {
    var child = new Button { Bounds = new(10, 10, 80, 30) };
    var form = new Form { Size = new(50, 50), AutoSize = true };
    form.Controls.Add(child);
    Application.Run(form, new HeadlessBackend());

    child.Left = 700;

    Assert.That(form.Size, Is.EqualTo(new Size(780, 50)));
  }

  [Test]
  public void A_GrowAndShrink_form_fits_its_children() {
    var form = new Form { Size = new(500, 500), AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
    form.Controls.Add(new Button { Bounds = new(10, 10, 80, 30) });
    Application.Run(form, new HeadlessBackend());

    Assert.That(form.Size, Is.EqualTo(new Size(90, 40)));
  }

  [Test]
  public void A_child_move_settles_in_a_bounded_number_of_passes() {
    var child = new Button { Bounds = new(10, 10, 80, 30) };
    var panel = new Panel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
    panel.Controls.Add(child);
    var form = Show(panel);
    var passes = 0;
    form.Layout += (_, _) => ++passes;

    child.Left += 50;

    Assert.That(passes, Is.InRange(1, 4));
  }

  [Test]
  public void An_auto_sized_flow_panel_keeps_its_children_on_one_line_when_given_no_width() {
    var flow = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Width = 50 };
    for (var i = 0; i < 4; ++i)
      flow.Controls.Add(new Button { Size = new(40, 20), Margin = new(2) });
    Show(flow);

    Assert.That(flow.Size, Is.EqualTo(new Size(4 * 44, 24)));
  }

  [Test]
  public void An_auto_sized_flow_panel_docked_top_wraps_at_its_width() {
    var flow = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Top };
    for (var i = 0; i < 4; ++i)
      flow.Controls.Add(new Button { Size = new(250, 20), Margin = new(0) });
    Show(flow);

    Assert.Multiple(() => {
      Assert.That(flow.Width, Is.EqualTo(600));
      Assert.That(flow.Height, Is.EqualTo(40), "two buttons a line, two lines");
    });
  }

  [Test]
  public void A_table_prefers_its_absolute_tracks_and_its_auto_sized_content() {
    var table = new TableLayoutPanel { ColumnCount = 2, RowCount = 1 };
    table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 100));
    table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
    table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
    table.Controls.Add(new Button { Size = new(70, 25), Margin = new(1) }, 1, 0);

    Assert.That(table.PreferredSize, Is.EqualTo(new Size(100 + 72, 27)));
  }

  [Test]
  public void An_auto_sized_user_control_fits_its_children() {
    var user = new UserControl { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
    user.Controls.Add(new Button { Bounds = new(0, 0, 64, 24) });
    Show(user);

    Assert.That(user.Size, Is.EqualTo(new Size(64, 24)));
  }
}
