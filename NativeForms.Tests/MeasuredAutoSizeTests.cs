using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #438: the controls that measure their content for <see cref="Control.AutoSize"/> — Button,
/// CheckBox, RadioButton and LinkLabel. The headless text engine is 7 px per character and 16 px per
/// line; a button face adds 14 × 9 logical pixels around its content.
/// </summary>
[TestFixture]
internal sealed class MeasuredAutoSizeTests {
  private static HeadlessBackend Show(Control child, HeadlessBackend? backend = null) {
    backend ??= new HeadlessBackend();
    var form = new Form { Bounds = new(0, 0, 800, 400) };
    form.Controls.Add(child);
    Application.Run(form, backend);
    return backend;
  }

  [Test]
  public void Given_an_auto_sized_button_with_longer_text_then_it_grows_to_fit_the_text_plus_its_padding() {
    var button = new Button { Bounds = new(10, 10, 75, 23), Text = "OK", AutoSize = true, Padding = new(2) };
    Show(button);
    Assert.That(button.Size, Is.EqualTo(new Size(75, 29)), "GrowOnly keeps the designed width, the height grows to 16 + 9 + 4");

    button.Text = "A much longer caption"; // 21 characters, 147 px

    Assert.That(button.Size, Is.EqualTo(new Size(147 + 14 + 4, 16 + 9 + 4)));
  }

  [Test]
  public void The_face_margins_scale_with_the_dpi() {
    var backend = new HeadlessBackend { DpiScale = 2, ScalesText = true };
    var button = new Button { Bounds = new(10, 10, 10, 10), Text = "Save", AutoSize = true };
    Show(button, backend);

    Assert.That(button.Size, Is.EqualTo(new Size((28 * 2) + 28, (16 * 2) + 18)));
  }

  [Test]
  public void A_GrowAndShrink_button_shrinks_to_a_shorter_caption() {
    var button = new Button { Bounds = new(10, 10, 300, 60), Text = "Go", AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
    Show(button);

    Assert.That(button.Size, Is.EqualTo(new Size(14 + 14, 16 + 9)));
  }

  [Test]
  public void A_button_without_AutoSize_keeps_its_size() {
    var button = new Button { Bounds = new(10, 10, 40, 20), Text = "A much longer caption" };
    Show(button);

    Assert.That(button.Size, Is.EqualTo(new Size(40, 20)));
  }

  [Test]
  public void A_button_image_beside_the_caption_counts() {
    var backend = new HeadlessBackend();
    var button = new Button {
      Bounds = new(10, 10, 1, 1), Text = "Open", AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
      Image = backend.CreateImage(20, 24, new int[20 * 24]),
    };
    Show(button, backend);

    Assert.That(button.Size, Is.EqualTo(new Size(20 + 4 + 28 + 14, 24 + 9)));
  }

  [Test]
  public void An_auto_sized_button_anchored_right_grows_leftwards() {
    var button = new Button { Bounds = new(700, 10, 50, 25), Anchor = AnchorStyles.Top | AnchorStyles.Right, Text = "Go", AutoSize = true };
    Show(button);

    button.Text = "Go a long way"; // 13 characters

    Assert.That(button.Bounds, Is.EqualTo(new Rectangle(750 - (91 + 14), 10, 91 + 14, 25)));
  }

  [Test]
  public void A_button_reports_its_preferred_size_also_without_AutoSize() {
    var button = new Button { Bounds = new(0, 0, 10, 10), Text = "Apply" };
    Show(button);

    Assert.That(button.PreferredSize, Is.EqualTo(new Size(35 + 14, 16 + 9)));
  }

  [Test]
  public void An_auto_sized_check_box_fits_its_glyph_and_caption_and_shrinks_with_it() {
    var box = new CheckBox { Bounds = new(10, 10, 200, 40), Text = "Remember me", AutoSize = true };
    Show(box);
    var glyph = box.Theme.CheckBoxSize;

    Assert.That(box.Size, Is.EqualTo(new Size(glyph + 6 + 77, Math.Max(glyph, 16))), "GrowAndShrink is the check box default");

    box.Text = "Ok";
    Assert.That(box.Width, Is.EqualTo(glyph + 6 + 14));
  }

  [Test]
  public void An_auto_sized_radio_button_fits_its_glyph_and_caption() {
    var radio = new RadioButton { Bounds = new(10, 10, 5, 5), Text = "Left", AutoSize = true, Padding = new(1) };
    Show(radio);
    var glyph = radio.Theme.CheckBoxSize;

    Assert.That(radio.Size, Is.EqualTo(new Size(glyph + 6 + 28 + 2, Math.Max(glyph, 16) + 2)));
  }

  [Test]
  public void An_auto_sized_link_label_fits_its_text() {
    var link = new LinkLabel { Bounds = new(10, 10, 200, 40), Text = "Visit us", AutoSize = true };
    Show(link);

    Assert.That(link.Size, Is.EqualTo(new Size(56, 16)));

    link.Text = "Visit our website";
    Assert.That(link.Size, Is.EqualTo(new Size(119, 16)));
  }

  [Test]
  public void AutoSizeChanged_is_offered_on_the_measured_controls() {
    var raised = 0;
    var button = new Button();
    var box = new CheckBox();
    var radio = new RadioButton();
    var link = new LinkLabel();
    button.AutoSizeChanged += (_, _) => ++raised;
    box.AutoSizeChanged += (_, _) => ++raised;
    radio.AutoSizeChanged += (_, _) => ++raised;
    link.AutoSizeChanged += (_, _) => ++raised;

    button.AutoSize = box.AutoSize = radio.AutoSize = link.AutoSize = true;

    Assert.That(raised, Is.EqualTo(4));
  }

  [Test]
  public void An_auto_sized_button_in_a_flow_panel_flows_at_its_fitted_size() {
    var flow = new FlowLayoutPanel { Dock = DockStyle.Fill };
    var button = new Button { Size = new(10, 10), Margin = new(0), Text = "Flowing", AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
    var next = new Button { Size = new(30, 30), Margin = new(0) };
    flow.Controls.Add(button);
    flow.Controls.Add(next);
    Show(flow);

    Assert.Multiple(() => {
      Assert.That(button.Size, Is.EqualTo(new Size(49 + 14, 25)));
      Assert.That(next.Left, Is.EqualTo(63));
    });
  }
}
