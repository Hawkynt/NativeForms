using System.Drawing;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>#1208: the face the toolkit paints on a platform widget that cannot take the application's theme.</summary>
[TestFixture]
[NonParallelizable]
internal sealed class WidgetFaceTests {
  [TearDown]
  public void Restore() => Application.Theme = null;

  private static T Realize<T>(T control) where T : Control {
    var form = new Form();
    form.Controls.Add(control);
    Application.Run(form, new HeadlessBackend { OfferNativeCheckBox = true, OfferNativeRadioButton = true, OfferNativeGroupBox = true });
    Assume.That(control.IsNativeWidget, Is.True);
    return control;
  }

  private static List<string> Face(ButtonBase control, bool hovered = false, bool pressed = false, bool focused = false) {
    var g = new RecordingGraphics();
    control.PaintWidgetFace(new(g, control.ClientRectangle), hovered, pressed, focused);
    return g.Operations;
  }

  private static string Hex(Color color) => $"#{color.ToArgb():X8}";

  [Test]
  public void Given_a_dark_theme_Then_the_caption_of_a_check_box_has_its_text_colour_and_the_background_is_left_alone() {
    Application.Theme = DarkTheme.Instance;
    var box = Realize(new CheckBox { Text = "Wrap", Bounds = new(0, 0, 120, 24) });

    var ops = Face(box);

    Assert.Multiple(() => {
      Assert.That(ops, Has.Some.StartsWith("text \"Wrap\"").And.Contains(Hex(DarkTheme.Instance.ControlText)));
      Assert.That(ops, Has.None.EndsWith(" 0,0,120,24"), "the widget has erased it");
      Assert.That(ops, Has.Some.Contains(Hex(DarkTheme.Instance.FieldBackground)), "the glyph's field");
      Assert.That(box.Theme, Is.Not.SameAs(DarkTheme.Instance), "what the widget measures with stays");
    });
  }

  [Test]
  public void Given_a_widget_that_toggled_itself_Then_the_glyph_shows_its_state_before_the_control_knows_it() {
    Application.Theme = DarkTheme.Instance;
    var box = Realize(new CheckBox { Text = "Wrap" });
    var off = Face(box);

    ((HeadlessCheckBoxPeer)box.Peer!).SetCheckState(CheckState.Checked);

    Assert.Multiple(() => {
      Assert.That(box.Checked, Is.False);
      Assert.That(Face(box), Is.Not.EqualTo(off));
    });
  }

  [Test]
  public void Given_the_focus_Then_a_radio_button_shows_it_only_when_the_widget_does() {
    Application.Theme = DarkTheme.Instance;
    var radio = Realize(new RadioButton { Text = "Left", Bounds = new(0, 0, 120, 24) });

    Assert.That(Face(radio, focused: true), Has.Count.EqualTo(Face(radio).Count + 1));
  }

  [Test]
  public void Given_a_held_button_Then_its_face_is_the_pressed_one_and_the_control_keeps_no_state_of_it() {
    Application.Theme = DarkTheme.Instance;
    var button = Realize(new Button { Text = "Go" });
    var rest = Face(button);
    Assert.That(rest, Has.Some.Contains(Hex(DarkTheme.Instance.Border)));

    Assert.Multiple(() => {
      Assert.That(Face(button, pressed: true), Is.Not.EqualTo(rest));
      Assert.That(Face(button), Is.EqualTo(rest));
    });
  }

  private sealed class PaintProbe : GroupBox {
    public List<string> PaintOnto() {
      var g = new RecordingGraphics();
      this.OnPaint(new(g, this.ClientRectangle));
      return g.Operations;
    }
  }

  [Test]
  public void Given_a_frame_that_cannot_wear_the_theme_Then_the_group_box_paints_it_until_it_can() {
    var group = Realize(new PaintProbe { Text = "Size" });
    var peer = (HeadlessGroupBoxPeer)group.Peer!;

    peer.DrawsFrame = false;
    Application.Theme = DarkTheme.Instance;
    var ops = group.PaintOnto();
    Assert.Multiple(() => {
      Assert.That(ops, Has.Some.StartsWith("text \"Size\"").And.Contains(Hex(DarkTheme.Instance.ControlText)));
      Assert.That(ops, Has.Some.StartsWith("rect ").And.Contains(Hex(DarkTheme.Instance.Border)));
    });

    peer.DrawsFrame = true;
    Assert.That(group.PaintOnto(), Has.None.StartsWith("text "));
  }
}
