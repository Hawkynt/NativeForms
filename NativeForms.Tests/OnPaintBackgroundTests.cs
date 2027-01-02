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

  /// <summary>A panel that draws first and calls the base last, or never, as self-drawn Windows Forms controls do.</summary>
  private sealed class Drawn(bool callsBase) : UserControl {
    protected override void OnPaint(PaintEventArgs e) {
      e.Graphics.FillRectangle(Color.Red, new Rectangle(1, 1, 4, 4));
      if (callsBase)
        base.OnPaint(e);
    }
  }

  [TestCase(true)]
  [TestCase(false)]
  public void Given_A_user_control_that_paints_itself_Then_background_and_border_are_under_what_OnPaint_draws(bool callsBase) {
    var control = new Drawn(callsBase) { Size = new(40, 20), BackColor = Color.Blue, BorderStyle = BorderStyle.FixedSingle };
    var g = new RecordingGraphics();

    control.DrawTo(g);

    var operations = g.Operations.ToList();
    Assert.Multiple(() => {
      Assert.That(operations.Count(o => o == "fill #FF0000FF 0,0,40,20"), Is.EqualTo(1));
      Assert.That(operations.FindIndex(o => o == "fill #FF0000FF 0,0,40,20"), Is.LessThan(operations.FindIndex(o => o == "fill #FFFF0000 1,1,4,4")));
      Assert.That(operations.Count, Is.GreaterThanOrEqualTo(3), "the border is drawn too");
    });
  }

  [TestCase(true)]
  [TestCase(false)]
  public void Given_A_scrolling_user_control_that_paints_itself_Then_its_scroll_bar_is_over_what_OnPaint_draws(bool callsBase) {
    var control = new Drawn(callsBase) { Size = new(40, 40), AutoScroll = true, AutoScrollMinSize = new(10, 400) };
    var form = new Form();
    form.Controls.Add(control);
    Application.Run(form, new HeadlessBackend());
    var g = new RecordingGraphics();

    control.DrawTo(g);

    var operations = g.Operations.ToList();
    var after = operations.Skip(operations.FindIndex(o => o == "fill #FFFF0000 1,1,4,4") + 1).ToList();
    Assert.That(after, Has.Some.StartsWith("fill "), string.Join("\n", operations));
  }
}
