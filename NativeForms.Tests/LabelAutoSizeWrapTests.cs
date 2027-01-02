using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #428: an auto-sized <see cref="Label"/> under a width constraint — docked Top/Bottom/Fill,
/// anchored Left+Right, or capped by <see cref="Control.MaximumSize"/> — measures its caption
/// word-wrapped, so its height holds every line it paints. The headless text engine is 7 px per
/// character and 16 px per line.
/// </summary>
[TestFixture]
internal sealed class LabelAutoSizeWrapTests {
  /// <summary>32 four-letter words: 159 characters, 1113 px on one line.</summary>
  private static readonly string _LongText = string.Join(" ", Enumerable.Repeat("abcd", 32));

  private static (Form Form, HeadlessBackend Backend) Show(int width, params Control[] children) {
    var backend = new HeadlessBackend();
    var form = new Form { Bounds = new(0, 0, width, 400) };
    foreach (var child in children)
      form.Controls.Add(child);

    Application.Run(form, backend);
    return (form, backend);
  }

  [Test]
  public void A_label_docked_top_in_a_700_px_form_is_two_lines_high() {
    var label = new Label { AutoSize = true, Dock = DockStyle.Top, Text = _LongText };
    Show(700, label);

    Assert.Multiple(() => {
      Assert.That(label.Width, Is.EqualTo(700));
      Assert.That(label.Height, Is.EqualTo(32), "100 characters fit per line, so 159 take two lines");
    });
  }

  [Test]
  public void The_next_docked_sibling_starts_below_the_wrapped_label() {
    var label = new Label { AutoSize = true, Dock = DockStyle.Top, Text = _LongText };
    var fill = new Panel { Dock = DockStyle.Fill };
    Show(700, fill, label);

    Assert.Multiple(() => {
      Assert.That(label.Bounds, Is.EqualTo(new Rectangle(0, 0, 700, 32)));
      Assert.That(fill.Bounds.Y, Is.EqualTo(32));
    });
  }

  [Test]
  public void A_docked_label_re_measures_when_the_form_narrows() {
    var label = new Label { AutoSize = true, Dock = DockStyle.Top, Text = _LongText };
    var (form, _) = Show(700, label);

    form.Width = 300; // 42 characters a line: 8 words each, 4 lines
    Assert.That(label.Bounds, Is.EqualTo(new Rectangle(0, 0, 300, 64)));
  }

  [Test]
  public void A_label_docked_bottom_wraps_at_the_docked_width() {
    var label = new Label { AutoSize = true, Dock = DockStyle.Bottom, Text = _LongText };
    Show(700, label);

    Assert.That(label.Bounds, Is.EqualTo(new Rectangle(0, 400 - 32, 700, 32)));
  }

  [Test]
  public void A_label_anchored_left_and_right_wraps_at_its_own_width_and_follows_a_resize() {
    var label = new Label { AutoSize = true, Bounds = new(0, 0, 700, 20), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right, Text = _LongText };
    var (form, _) = Show(700, label);
    Assert.That(label.Size, Is.EqualTo(new Size(700, 32)));

    form.Width = 300;
    Assert.That(label.Size, Is.EqualTo(new Size(300, 64)));
  }

  [Test]
  public void MaximumSize_width_wraps_the_text_and_the_height_fits_every_line() {
    var label = new Label { AutoSize = true, MaximumSize = new(300, 0), Text = _LongText };
    Show(700, label);

    Assert.Multiple(() => {
      Assert.That(label.Width, Is.LessThanOrEqualTo(300));
      Assert.That(label.Height, Is.EqualTo(64));
    });
  }

  [Test]
  public void MaximumSize_height_caps_the_wrapped_height() {
    var label = new Label { AutoSize = true, MaximumSize = new(300, 40), Text = _LongText };
    Show(700, label);

    Assert.That(label.Size, Is.EqualTo(new Size(300, 40)));
  }

  [Test]
  public void MaximumSize_assigned_after_realization_re_measures() {
    var label = new Label { AutoSize = true, Text = _LongText };
    Show(700, label);
    Assert.That(label.Size, Is.EqualTo(new Size(1113, 16)), "unconstrained: one line, the width grows");

    label.MaximumSize = new(300, 0);
    Assert.That(label.Size, Is.EqualTo(new Size(300, 64)));
  }

  [Test]
  public void Short_text_under_a_constraint_stays_one_line() {
    var label = new Label { AutoSize = true, Dock = DockStyle.Top, Text = "short" };
    Show(700, label);

    Assert.That(label.Height, Is.EqualTo(16));
  }

  [Test]
  public void Short_text_under_MaximumSize_keeps_its_own_width() {
    var label = new Label { AutoSize = true, MaximumSize = new(300, 0), Text = "short" };
    Show(700, label);

    Assert.That(label.Size, Is.EqualTo(new Size(35, 16)));
  }

  [Test]
  public void Empty_text_under_a_constraint_is_one_line_high() {
    var label = new Label { AutoSize = true, Dock = DockStyle.Top, Text = string.Empty };
    Show(700, label);

    Assert.That(label.Height, Is.EqualTo(16));
  }

  [Test]
  public void An_explicit_newline_breaks_the_line() {
    var label = new Label { AutoSize = true, Dock = DockStyle.Top, Text = "one\ntwo" };
    Show(700, label);

    Assert.That(label.Height, Is.EqualTo(32));
  }

  [Test]
  public void Without_a_width_constraint_the_label_stays_one_line_and_grows() {
    var label = new Label { AutoSize = true, Text = _LongText };
    Show(700, label);

    Assert.That(label.Size, Is.EqualTo(new Size(1113, 16)));
  }

  [Test]
  public void GetPreferredSize_wraps_at_the_proposed_width_when_docked() {
    var label = new Label { AutoSize = true, Dock = DockStyle.Top, Text = _LongText };
    Show(700, label);

    Assert.Multiple(() => {
      Assert.That(label.GetPreferredSize(new(300, 0)), Is.EqualTo(new Size(300, 64)));
      Assert.That(label.GetPreferredSize(Size.Empty), Is.EqualTo(new Size(1113, 16)), "no proposed width, no constraint");
    });
  }

  [Test]
  public void The_painted_wrapped_label_draws_every_line_it_measured() {
    var label = new Label { AutoSize = true, Dock = DockStyle.Top, Text = _LongText, UseNativeWidget = false };
    var (_, backend) = Show(700, label);
    var canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single(c => ReferenceEquals(c, label.Peer));

    var lines = canvas.RaisePaint().TextRects.ToList();
    Assert.Multiple(() => {
      Assert.That(lines, Has.Count.EqualTo(2));
      Assert.That(lines.Select(l => l.Bounds.Bottom), Has.All.LessThanOrEqualTo(label.Height));
    });
  }

  [Test]
  public void The_native_widget_wraps_when_the_auto_sized_label_does() {
    var label = new Label { AutoSize = true, Dock = DockStyle.Top, Text = _LongText };
    var (_, backend) = Show(700, label);

    Assert.That(backend.Created.OfType<HeadlessLabelPeer>().Single().WordWrap, Is.True);
  }
}
