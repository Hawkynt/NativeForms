using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;
using Hawkynt.NativeForms.Backends;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #45: a form designed at one DPI (or font) scales its layout once, before it is realized, to the
/// display it opens on — Windows Forms' <c>AutoScaleMode</c>/<c>AutoScaleDimensions</c> contract.
/// </summary>
[TestFixture]
internal sealed class AutoScaleTests {
  private static Form DpiForm(Control child, AutoScaleMode mode = AutoScaleMode.Dpi) {
    var form = new Form { AutoScaleDimensions = new SizeF(96f, 96f), AutoScaleMode = mode, Size = new(400, 300) };
    form.Controls.Add(child);
    return form;
  }

  private static void Run(Form form, double scale) => Application.Run(form, new HeadlessBackend { DpiScale = scale });

  [Test]
  public void Given_150_percent_and_Dpi_mode_when_run_then_the_child_and_the_form_size_scale() {
    var child = new Panel { Bounds = new(10, 20, 100, 30) };
    var form = DpiForm(child);
    form.Location = new(50, 60);

    Run(form, 1.5);

    Assert.Multiple(() => {
      Assert.That(child.Bounds, Is.EqualTo(new Rectangle(15, 30, 150, 45)));
      Assert.That(form.Size, Is.EqualTo(new Size(600, 450)));
      Assert.That(form.Location, Is.EqualTo(new Point(50, 60)), "a form keeps its location");
    });
  }

  [Test]
  public void The_form_size_limits_scale_and_an_unset_limit_stays_unset() {
    var form = DpiForm(new Panel());
    form.MinimumSize = new(300, 200);

    Run(form, 2.0);

    Assert.Multiple(() => {
      Assert.That(form.MinimumSize, Is.EqualTo(new Size(600, 400)));
      Assert.That(form.MaximumSize, Is.EqualTo(Size.Empty));
      Assert.That(form.Size, Is.EqualTo(new Size(800, 600)));
    });
  }

  [Test]
  public void Given_100_percent_then_nothing_changes() {
    var child = new Panel { Bounds = new(10, 20, 100, 30) };

    Run(DpiForm(child), 1.0);

    Assert.That(child.Bounds, Is.EqualTo(new Rectangle(10, 20, 100, 30)));
  }

  [TestCase(AutoScaleMode.None)]
  [TestCase(AutoScaleMode.Inherit)]
  public void Given_a_mode_that_does_not_scale_then_nothing_changes(AutoScaleMode mode) {
    var child = new Panel { Bounds = new(10, 20, 100, 30) };

    Run(DpiForm(child, mode), 2.0);

    Assert.That(child.Bounds, Is.EqualTo(new Rectangle(10, 20, 100, 30)));
  }

  [Test]
  public void The_default_mode_is_None_so_existing_pixel_layouts_are_untouched() {
    var child = new Panel { Bounds = new(10, 20, 100, 30) };
    var form = new Form();
    form.Controls.Add(child);

    Run(form, 2.0);

    Assert.Multiple(() => {
      Assert.That(form.AutoScaleMode, Is.EqualTo(AutoScaleMode.None));
      Assert.That(child.Bounds, Is.EqualTo(new Rectangle(10, 20, 100, 30)));
    });
  }

  [Test]
  public void Given_no_design_dimensions_then_nothing_scales() {
    var child = new Panel { Bounds = new(10, 20, 100, 30) };
    var form = new Form { AutoScaleMode = AutoScaleMode.Dpi };
    form.Controls.Add(child);

    Run(form, 2.0);

    Assert.That(child.Bounds, Is.EqualTo(new Rectangle(10, 20, 100, 30)));
  }

  [Test]
  public void Dpi_mode_reports_96_times_the_scale_as_current_dimensions() {
    var form = DpiForm(new Panel());

    Run(form, 1.25);

    Assert.That(form.CurrentAutoScaleDimensions, Is.EqualTo(new SizeF(120f, 120f)));
  }

  [TestCase(7f, 16f, 1f, 1f)]
  [TestCase(3.5f, 8f, 2f, 2f)]
  [TestCase(14f, 16f, 0.5f, 1f)]
  public void Font_mode_scales_by_the_measured_font_against_the_designed_one(float designW, float designH, float fx, float fy) {
    // The headless backend measures 7 px per character and 16 px per line.
    var child = new Panel { Bounds = new(10, 10, 100, 100) };
    var form = new Form { AutoScaleDimensions = new SizeF(designW, designH), AutoScaleMode = AutoScaleMode.Font, Size = new(400, 300) };
    form.Controls.Add(child);

    Run(form, 1.0);

    Assert.Multiple(() => {
      Assert.That(form.CurrentAutoScaleDimensions, Is.EqualTo(new SizeF(7f, 16f)));
      Assert.That(child.Bounds, Is.EqualTo(new Rectangle((int)(10 * fx), (int)(10 * fy), (int)(100 * fx), (int)(100 * fy))));
    });
  }

  [Test]
  public void Given_a_right_anchored_child_when_the_form_scales_then_its_margin_scales_once() {
    var child = new Panel { Bounds = new(300, 10, 80, 20), Anchor = AnchorStyles.Top | AnchorStyles.Right };
    var form = DpiForm(child);

    Run(form, 2.0);

    Assert.Multiple(() => {
      Assert.That(child.Bounds, Is.EqualTo(new Rectangle(600, 20, 160, 40)));
      Assert.That(form.Size.Width - child.Bounds.Right, Is.EqualTo(40), "20 px designed, doubled");
    });
  }

  [Test]
  public void Given_a_stretching_child_when_the_form_scales_then_it_is_not_stretched_twice() {
    var child = new Panel { Bounds = new(10, 10, 380, 20), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right };
    var form = DpiForm(child);

    Run(form, 1.5);

    Assert.That(child.Bounds, Is.EqualTo(new Rectangle(15, 15, 570, 30)));
  }

  [Test]
  public void Docked_children_keep_their_scaled_thickness() {
    var top = new Panel { Dock = DockStyle.Top, Height = 20 };
    var form = DpiForm(top);

    Run(form, 1.5);

    Assert.That(top.Bounds, Is.EqualTo(new Rectangle(0, 0, 600, 30)));
  }

  [Test]
  public void Descendants_of_nested_containers_and_unshown_tab_pages_scale() {
    var deep = new Panel { Bounds = new(4, 4, 10, 10) };
    var inner = new Panel { Bounds = new(10, 10, 100, 100) };
    inner.Controls.Add(deep);
    var tabs = new TabControl { Bounds = new(0, 0, 300, 200) };
    var first = new TabPage { Text = "One" };
    var second = new TabPage { Text = "Two" };
    tabs.TabPages.Add(first);
    tabs.TabPages.Add(second);
    second.Controls.Add(inner);

    Run(DpiForm(tabs), 2.0);

    Assert.Multiple(() => {
      Assert.That(inner.Bounds, Is.EqualTo(new Rectangle(20, 20, 200, 200)));
      Assert.That(deep.Bounds, Is.EqualTo(new Rectangle(8, 8, 20, 20)));
    });
  }

  [Test]
  public void Margins_and_paddings_scale() {
    var child = new Panel { Bounds = new(0, 0, 10, 10), Margin = new Padding(2), Padding = new Padding(1, 2, 3, 4) };

    Run(DpiForm(child), 2.0);

    Assert.Multiple(() => {
      Assert.That(child.Margin, Is.EqualTo(new Padding(4)));
      Assert.That(child.Padding, Is.EqualTo(new Padding(2, 4, 6, 8)));
    });
  }

  [Test]
  public void An_auto_sized_label_moves_but_keeps_measuring_its_own_size() {
    var label = new Label { AutoSize = true, Text = "abc", Location = new(10, 10) };
    var form = DpiForm(label);

    Run(form, 2.0);

    Assert.Multiple(() => {
      Assert.That(label.Location, Is.EqualTo(new Point(20, 20)));
      Assert.That(label.Size, Is.EqualTo(new Size(3 * 7, 16)), "measured, not doubled");
    });
  }

  [Test]
  public void A_form_scales_only_once_and_adopts_the_current_dimensions() {
    var child = new Panel { Bounds = new(10, 10, 10, 10) };
    var form = DpiForm(child);
    Run(form, 2.0);

    form.PerformAutoScale();

    Assert.Multiple(() => {
      Assert.That(child.Bounds, Is.EqualTo(new Rectangle(20, 20, 20, 20)));
      Assert.That(form.AutoScaleDimensions, Is.EqualTo(new SizeF(192f, 192f)));
    });
  }

  [Test]
  public void Scale_scales_a_control_and_its_children_by_a_factor() {
    var child = new Panel { Bounds = new(2, 2, 4, 4) };
    var parent = new Panel { Bounds = new(10, 10, 20, 20) };
    parent.Controls.Add(child);

    parent.Scale(new SizeF(2f, 3f));

    Assert.Multiple(() => {
      Assert.That(parent.Bounds, Is.EqualTo(new Rectangle(20, 30, 40, 60)));
      Assert.That(child.Bounds, Is.EqualTo(new Rectangle(4, 6, 8, 12)));
    });
  }

  [Test]
  public void Scale_rejects_non_positive_or_non_finite_factors() {
    var panel = new Panel();

    Assert.Multiple(() => {
      Assert.Throws<ArgumentOutOfRangeException>(() => panel.Scale(new SizeF(0f, 1f)));
      Assert.Throws<ArgumentOutOfRangeException>(() => panel.Scale(new SizeF(1f, -1f)));
      Assert.Throws<ArgumentOutOfRangeException>(() => panel.Scale(new SizeF(float.NaN, 1f)));
      Assert.Throws<ArgumentOutOfRangeException>(() => panel.Scale(new SizeF(float.PositiveInfinity, 1f)));
    });
  }
  [Test]
  public void Given_a_captioned_group_box_when_scaled_then_its_children_land_on_the_scaled_spots_and_no_further() {
    // A group box's insets (the border, the measured caption) do not scale with the factor, so the
    // anchor engine must not read the scaling as the insets moving and shift the children again.
    var group = new GroupBox { Bounds = new(10, 10, 300, 108), Text = "Size", Image = new HeadlessImage(16, 16) };
    var radio = new RadioButton { Bounds = new(16, 78, 260, 20), Text = "Large", Image = new HeadlessImage(16, 16) };
    group.Controls.Add(radio);
    var form = new Form { AutoScaleDimensions = new SizeF(96f, 96f), AutoScaleMode = AutoScaleMode.Dpi, Size = new(400, 300) };
    form.Controls.Add(group);

    Run(form, 1.5);

    Assert.Multiple(() => {
      Assert.That(group.Bounds, Is.EqualTo(new Rectangle(15, 15, 450, 162)));
      Assert.That(radio.Bounds, Is.EqualTo(new Rectangle(24, 117, 390, 30)));
    });
  }

  [TestCase(1.0, 16, 78)]
  [TestCase(1.5, 24, 117)]
  public void Given_a_realized_group_box_when_it_is_resized_later_then_top_left_children_stay_put(double scale, int x, int y) {
    var group = new GroupBox { Bounds = new(10, 10, 300, 108), Text = "Size" };
    var radio = new RadioButton { Bounds = new(16, 78, 260, 20), Text = "Large" };
    group.Controls.Add(radio);
    var form = new Form { AutoScaleDimensions = new SizeF(96f, 96f), AutoScaleMode = AutoScaleMode.Dpi, Size = new(400, 300) };
    form.Controls.Add(group);
    Run(form, scale);

    group.Size = new Size(500, 200);

    Assert.That(radio.Location, Is.EqualTo(new Point(x, y)), "the caption measured at realization is not an edge moving");
  }

  /// <summary>Segoe UI 9 pt at 96 dpi as GDI measures it: the 52-letter alphabet 347 px wide, a 15 px line.</summary>
  private static HeadlessBackend SegoeUi9() => new() { TextMeasure = (text, _) => text.Length == 52 ? new Size(347, 15) : new Size(7 * text.Length, 15) };

  [TestCase(347, 7f)]
  [TestCase(338, 6f)]
  [TestCase(390, 8f)]
  [TestCase(364, 7f)]
  public void Font_mode_rounds_the_average_character_width_to_a_whole_pixel_as_Windows_Forms_does(int alphabetWidth, float expected) {
    // #604: ContainerControl.GetFontAutoScaleDimensions rounds alphabet / 52 with Math.Round (to even):
    // 347 / 52 = 6.67 -> 7, 338 / 52 = 6.5 -> 6, 390 / 52 = 7.5 -> 8.
    var form = new Form { AutoScaleMode = AutoScaleMode.Font };
    Application.Run(form, new HeadlessBackend { TextMeasure = (text, _) => new Size(text.Length == 52 ? alphabetWidth : 7, 15) });

    Assert.That(form.CurrentAutoScaleDimensions, Is.EqualTo(new SizeF(expected, 15f)));
  }

  [Test]
  public void Given_a_form_designed_at_6x13_under_Segoe_UI_9_then_it_scales_by_7_6_and_15_13_like_Windows_Forms() {
    // #604, the corpus' EditingControlHosting form: a 628 x 441 client is 733 x 509 in Windows Forms.
    var form = new Form { AutoScaleDimensions = new SizeF(6f, 13f), AutoScaleMode = AutoScaleMode.Font, ClientSize = new(628, 441) };

    Application.Run(form, SegoeUi9());

    Assert.Multiple(() => {
      Assert.That(form.CurrentAutoScaleDimensions, Is.EqualTo(new SizeF(7f, 15f)));
      Assert.That(form.ClientSize, Is.EqualTo(new Size(733, 509)));
    });
  }

  [Test]
  public void Given_a_form_designed_at_7x15_under_Segoe_UI_9_then_nothing_scales() {
    var child = new Button { Bounds = new(12, 12, 75, 23) };
    var form = new Form { AutoScaleDimensions = new SizeF(7f, 15f), AutoScaleMode = AutoScaleMode.Font, ClientSize = new(800, 450) };
    form.Controls.Add(child);

    Application.Run(form, SegoeUi9());

    Assert.Multiple(() => {
      Assert.That(form.ClientSize, Is.EqualTo(new Size(800, 450)));
      Assert.That(child.Bounds, Is.EqualTo(new Rectangle(12, 12, 75, 23)));
    });
  }

  [Test]
  public void A_child_scales_its_location_and_size_each_rounded_on_its_own_like_Windows_Forms() {
    // Control.GetScaledBounds: X, Y, width and height each (int)Math.Round(value * factor) in float.
    // 10 * 7 / 6 = 11.67 -> 12 and 10 * 15 / 13 = 11.54 -> 12 for both the location and the size, where
    // scaling the far edges instead (20 * 7 / 6 = 23.33 -> 23) would have left the child 11 x 11.
    var child = new Panel { Bounds = new(10, 10, 10, 10) };
    var form = new Form { AutoScaleDimensions = new SizeF(6f, 13f), AutoScaleMode = AutoScaleMode.Font, ClientSize = new(300, 200) };
    form.Controls.Add(child);

    Application.Run(form, SegoeUi9());

    Assert.That(child.Bounds, Is.EqualTo(new Rectangle(12, 12, 12, 12)));
  }

  [Test]
  public void Margins_and_paddings_round_half_to_even_like_Windows_Forms() {
    // 3 * 1.5 = 4.5 -> 4 and 5 * 1.5 = 7.5 -> 8 (Math.Round's default), as Control.ScaleControl does.
    var child = new Panel { Bounds = new(10, 20, 100, 30), Margin = new Padding(3), Padding = new Padding(5) };
    Run(DpiForm(child), 1.5);

    Assert.Multiple(() => {
      Assert.That(child.Margin, Is.EqualTo(new Padding(4)));
      Assert.That(child.Padding, Is.EqualTo(new Padding(8)));
    });
  }
  [Test]
  public void Given_a_form_scaled_before_its_size_and_controls_are_set_then_they_keep_their_designed_pixels() {
    // #650: a Windows Forms designer file without SuspendLayout() scales the form at AutoScaleMode = Font,
    // before ClientSize and Controls.Add, which the import mirrors with PerformAutoScale() there. The
    // corpus' binding form (designed at 10x25, run under 7x15) keeps its 800 x 450 client and its controls.
    var backend = SegoeUi9();
    BackendRegistry.Clear();
    BackendRegistry.Register(backend);
    try {
      var form = new Form { AutoScaleDimensions = new SizeF(10f, 25f) };
      form.PerformAutoScale();
      form.AutoScaleMode = AutoScaleMode.Font;
      form.PerformAutoScale();
      var child = new Panel { Bounds = new(490, 246, 216, 31) };
      form.ClientSize = new(800, 450);
      form.Controls.Add(child);

      Application.Run(form, backend);

      Assert.Multiple(() => {
        Assert.That(form.AutoScaleDimensions, Is.EqualTo(new SizeF(7f, 15f)), "scaled once, at the scaling point");
        Assert.That(form.ClientSize, Is.EqualTo(new Size(800, 450)));
        Assert.That(child.Bounds, Is.EqualTo(new Rectangle(490, 246, 216, 31)));
      });
    } finally {
      BackendRegistry.Clear();
    }
  }
}
