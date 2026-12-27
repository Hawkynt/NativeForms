using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <c>ToolStripDropDownMenu.LayoutStyle</c> and <c>StatusStrip.OnSpringTableLayoutCore</c> (#761): the drop-down keeps the
/// style converted code sets, and the status bar's spring layout runs through an overridable hook.
/// </summary>
[TestFixture]
internal sealed class StripLayoutStyleHookTests {
  private sealed class NoSpringStatusStrip : StatusStrip {
    public int Calls;
    public bool Spring = true;

    protected override void OnSpringTableLayoutCore() {
      ++this.Calls;
      if (this.Spring)
        base.OnSpringTableLayoutCore();
    }
  }

  [Test]
  public void A_drop_down_menu_keeps_its_LayoutStyle() {
    var menu = new ToolStripDropDownMenu();
    var initial = menu.LayoutStyle;
    menu.LayoutStyle = ToolStripLayoutStyle.Table;

    Assert.Multiple(() => {
      Assert.That(initial, Is.EqualTo(ToolStripLayoutStyle.Flow));
      Assert.That(menu.LayoutStyle, Is.EqualTo(ToolStripLayoutStyle.Table));
      Assert.That(() => menu.LayoutStyle = (ToolStripLayoutStyle)99, Throws.TypeOf<ArgumentOutOfRangeException>());
    });
  }

  private static (NoSpringStatusStrip Strip, ToolStripStatusLabel Spring) Bar(bool spring) {
    var strip = new NoSpringStatusStrip { Bounds = new(0, 0, 400, 22), SizingGrip = false, Spring = spring };
    var label = new ToolStripStatusLabel("Ready") { Spring = true };
    strip.Items.Add(label);
    strip.Items.Add(new ToolStripStatusLabel("Ln 1"));
    var form = new Form();
    form.Controls.Add(strip);
    Application.Run(form, new HeadlessBackend());
    return (strip, label);
  }

  [Test]
  public void The_spring_layout_runs_through_OnSpringTableLayoutCore() {
    var (springing, label) = Bar(spring: true);
    var (plain, unsprung) = Bar(spring: false);

    Assert.Multiple(() => {
      Assert.That(springing.Calls, Is.GreaterThan(0));
      Assert.That(label.Width, Is.GreaterThan(unsprung.Width), "the base hook springs the label over the leftover width");
      Assert.That(plain.Calls, Is.GreaterThan(0));
    });
  }

  [Test]
  public void Outside_the_table_layout_the_hook_is_not_called() {
    var (strip, _) = Bar(spring: true);
    strip.LayoutStyle = ToolStripLayoutStyle.HorizontalStackWithOverflow;
    strip.Calls = 0;

    _ = strip.Items[0].Width;

    Assert.That(strip.Calls, Is.Zero);
  }
}
