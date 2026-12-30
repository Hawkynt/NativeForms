using System.Drawing;
using Hawkynt.NativeForms;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

[TestFixture]
internal sealed class LabelTests {
  private static (HeadlessBackend Backend, HeadlessLabelPeer Peer) Realize(Label label) {
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(label);
    Application.Run(form, backend);
    return (backend, backend.Created.OfType<HeadlessLabelPeer>().Single());
  }

  [Test]
  public void Fixed_width_labels_wrap_and_remeasure_when_the_width_or_mode_changes() {
    var label = new Label { Text = "&one two three", Size = new(50, 80) };
    var (_, peer) = Realize(label);
    Assert.That(peer.WordWrap, Is.True);
    Assert.That(label.PreferredHeight, Is.EqualTo(32));
    label.Width = 35;
    Assert.That(label.PreferredHeight, Is.EqualTo(48));
    label.AutoSize = true;
    Assert.That(peer.WordWrap, Is.False);
    Assert.That(label.Size, Is.EqualTo(new Size(91, 16)));
    label.UseMnemonic = false;
    Assert.That(label.Width, Is.EqualTo(98));
    label.AutoSize = false;
    label.Text = "one\r\ntwo";
    Assert.That(peer.WordWrap, Is.True);
    Assert.That(label.PreferredHeight, Is.EqualTo(32));
  }

  [Test]
  public void Interactive_labels_raise_one_click_for_a_left_press_and_release_inside() {
    var label = new Label { Size = new(60, 36) };
    Realize(label);
    var clicks = 0;
    EventHandler handler = (_, _) => ++clicks;
    Control control = label;
    control.Click += handler;
    var peer = (HeadlessCanvasPeer)label.Peer!;
    peer.RaiseMouseUp(1, 1);
    peer.RaiseMouseDown(10, 12, MouseButtons.Right);
    peer.RaiseMouseUp(10, 12, MouseButtons.Right);
    peer.RaiseMouseDown(1, 1);
    peer.RaiseMouseUp(70, 1);
    Assert.That(clicks, Is.Zero);
    peer.RaiseMouseDown(1, 1);
    peer.RaiseMouseUp(15, 20);
    Assert.That(clicks, Is.EqualTo(1));
    control.Click -= handler;
    Assert.That(label.IsNativeWidget, Is.True);
  }

  [Test]
  public void Backend_text_measurement_is_deterministic() {
    var backend = new HeadlessBackend();
    var font = backend.Theme.DefaultFont;

    Assert.Multiple(() => {
      Assert.That(backend.MeasureText("Hello", font), Is.EqualTo(new Size(35, 16)));
      Assert.That(backend.MeasureText(string.Empty, font), Is.EqualTo(new Size(0, 16)));
    });
  }

  [Test]
  public void AutoSize_resizes_on_realization() {
    var label = new Label { Text = "Hello", AutoSize = true, Bounds = new(10, 20, 1, 1) };

    Realize(label);

    Assert.That(label.Bounds, Is.EqualTo(new Rectangle(10, 20, 35, 16)));
  }

  [Test]
  public void AutoSize_takes_the_label_text_measure_the_backend_gives() {
    var label = new Label { Text = "label1", AutoSize = true };
    var backend = new HeadlessBackend { LabelTextMeasure = (text, _) => new(text.Length * 7 + 7, 16) };
    var form = new Form();
    form.Controls.Add(label);
    Application.Run(form, backend);

    Assert.Multiple(() => {
      Assert.That(label.Size, Is.EqualTo(new Size(6 * 7 + 7, 16)), "the margins Windows Forms' TextRenderer keeps (#653)");
      Assert.That(label.PreferredSize, Is.EqualTo(new Size(6 * 7 + 7, 16)));
    });
  }

  [Test]
  public void AutoSize_resizes_on_text_change_while_realized() {
    var label = new Label { Text = "Hi", AutoSize = true };
    Realize(label);

    label.Text = "A longer caption";

    Assert.That(label.Size, Is.EqualTo(new Size(16 * 7, 16)));
  }

  [Test]
  public void AutoSize_enabled_after_realization_resizes_immediately() {
    var label = new Label { Text = "Hello", Bounds = new(0, 0, 200, 50) };
    Realize(label);

    label.AutoSize = true;

    Assert.That(label.Size, Is.EqualTo(new Size(35, 16)));
  }

  [Test]
  public void AutoSize_off_leaves_bounds_alone() {
    var label = new Label { Text = "Hello", Bounds = new(0, 0, 200, 50) };
    Realize(label);

    label.Text = "Something entirely different";

    Assert.That(label.Size, Is.EqualTo(new Size(200, 50)));
  }

  [Test]
  public void TextAlign_is_forwarded_to_peer() {
    var label = new Label { Text = "x", TextAlign = ContentAlignment.MiddleCenter };

    var (_, peer) = Realize(label);
    Assert.That(peer.TextAlign, Is.EqualTo(ContentAlignment.MiddleCenter));

    label.TextAlign = ContentAlignment.TopRight;
    Assert.That(peer.TextAlign, Is.EqualTo(ContentAlignment.TopRight));
  }

  [Test]
  public void BorderStyle_is_forwarded_to_peer() {
    var label = new Label { BorderStyle = BorderStyle.FixedSingle };

    var (_, peer) = Realize(label);
    Assert.That(peer.BorderStyle, Is.EqualTo(BorderStyle.FixedSingle));

    label.BorderStyle = BorderStyle.None;
    Assert.That(peer.BorderStyle, Is.EqualTo(BorderStyle.None));
  }

  [Test]
  public void UseMnemonic_is_forwarded_to_peer() {
    var label = new Label { UseMnemonic = false };

    var (_, peer) = Realize(label);
    Assert.That(peer.UseMnemonic, Is.False);

    label.UseMnemonic = true;
    Assert.That(peer.UseMnemonic, Is.True);
  }
}
