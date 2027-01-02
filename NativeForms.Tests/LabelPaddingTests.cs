using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// No platform static can inset its text, so a <see cref="Label"/> with a <see cref="Control.Padding"/>
/// is painted — like one with an image — and the painter lays the caption out inside the
/// <see cref="Control.DisplayRectangle"/>. Without padding it stays the native widget.
/// </summary>
[TestFixture]
internal sealed class LabelPaddingTests {
  private static (Label Label, HeadlessBackend Backend) Shown(Label label) {
    var backend = new HeadlessBackend();
    var form = new Form { Bounds = new(0, 0, 300, 100) };
    form.Controls.Add(label);
    Application.Run(form, backend);
    return (label, backend);
  }

  [Test]
  public void A_label_without_padding_stays_native()
      => Assert.That(Shown(new Label { Text = "x" }).Label.IsNativeWidget, Is.True);

  [Test]
  public void A_padded_label_is_painted_with_its_text_inset() {
    var (label, backend) = Shown(new Label { Text = "x", Bounds = new(0, 0, 100, 23), Padding = new(8, 0, 8, 0) });
    var canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single(c => ReferenceEquals(c, label.Peer));

    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(label.IsNativeWidget, Is.False);
      Assert.That(g.TextRects.Single(t => t.Text == "x").Bounds.X, Is.EqualTo(8));
    });
  }

  [Test]
  public void Setting_padding_after_realization_moves_the_label_to_the_painter_and_clearing_it_back() {
    var (label, _) = Shown(new Label { Text = "x" });

    label.Padding = new(4);
    var paintedWhilePadded = !label.IsNativeWidget;
    label.Padding = default;

    Assert.Multiple(() => {
      Assert.That(paintedWhilePadded, Is.True);
      Assert.That(label.IsNativeWidget, Is.True);
      Assert.That(label.Text, Is.EqualTo("x"), "the swap keeps every property");
    });
  }
}
