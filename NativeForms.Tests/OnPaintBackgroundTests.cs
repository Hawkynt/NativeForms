using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>#770: <c>OnPaintBackground</c>, the overridable background of an owner-drawn control.</summary>
[TestFixture]
internal sealed class OnPaintBackgroundTests {
  private sealed class Striped : Panel {
    protected override void OnPaintBackground(PaintEventArgs e) => e.Graphics.FillRectangle(Color.Red, new Rectangle(0, 0, 4, 4));
  }

  private sealed class Bare : Label {
    protected override void OnPaintBackground(PaintEventArgs e) { }
  }

  private sealed class Plate : OwnerDrawnControl {
    public void PaintBase(PaintEventArgs e) => this.OnPaintBackground(e);
  }

  [Test]
  public void Given_A_panel_subclass_When_it_paints_Then_its_own_background_replaces_the_BackColor_fill() {
    var panel = new Striped { Size = new(20, 10), BackColor = Color.Blue };
    var g = new RecordingGraphics();

    panel.DrawTo(g);

    Assert.Multiple(() => {
      Assert.That(g.Operations, Does.Contain("fill #FFFF0000 0,0,4,4"));
      Assert.That(g.Operations, Has.None.StartsWith("fill #FF0000FF"));
    });
  }

  [Test]
  public void Given_A_label_subclass_that_paints_no_background_When_it_paints_Then_no_BackColor_fill_is_drawn() {
    var label = new Bare { Size = new(30, 12), BackColor = Color.Blue, Text = "x" };
    var g = new RecordingGraphics();

    label.DrawTo(g);

    Assert.That(g.Operations, Has.None.StartsWith("fill #FF0000FF"));
  }

  [Test]
  public void Given_The_base_OnPaintBackground_Then_it_fills_the_client_rectangle_with_BackColor() {
    var plate = new Plate { Size = new(16, 8), BackColor = Color.Lime };
    var g = new RecordingGraphics();

    plate.PaintBase(new PaintEventArgs(g, new Rectangle(0, 0, 16, 8)));

    Assert.That(g.Operations, Is.EqualTo(new[] { "fill #FF00FF00 0,0,16,8" }));
  }

  [TestCase(typeof(Panel))]
  [TestCase(typeof(Label))]
  [TestCase(typeof(CheckBox))]
  [TestCase(typeof(RadioButton))]
  [TestCase(typeof(GroupBox))]
  [TestCase(typeof(LinkLabel))]
  public void Given_A_control_that_paints_its_background_When_it_paints_Then_it_still_fills_BackColor_first(Type type) {
    var control = type switch {
      _ when type == typeof(Panel) => (OwnerDrawnControl)new Panel(),
      _ when type == typeof(Label) => new Label { Text = "a" },
      _ when type == typeof(CheckBox) => new CheckBox { Text = "a" },
      _ when type == typeof(RadioButton) => new RadioButton { Text = "a" },
      _ when type == typeof(GroupBox) => new GroupBox { Text = "a" },
      _ => new LinkLabel { Text = "a" },
    };
    control.Size = new(40, 20);
    control.BackColor = Color.Blue;
    var g = new RecordingGraphics();

    control.DrawTo(g);

    Assert.That(g.Operations.First(o => o.StartsWith("fill ", StringComparison.Ordinal)), Is.EqualTo("fill #FF0000FF 0,0,40,20"));
  }
}
