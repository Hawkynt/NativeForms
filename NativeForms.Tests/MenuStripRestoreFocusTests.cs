using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <c>ToolStrip.RestoreFocus</c> on the menu bar (#761): the bar takes the focus while a menu runs and gives it back to
/// the control that had it once the menu interaction ends, through an overridable hook.
/// </summary>
[TestFixture]
internal sealed class MenuStripRestoreFocusTests {
  private sealed class CountingMenuStrip : MenuStrip {
    public int Restores;
    public bool Keep;

    protected override void RestoreFocus() {
      ++this.Restores;
      if (!this.Keep)
        base.RestoreFocus();
    }
  }

  private static (T Strip, CheckBox Box, ToolStripMenuItem File) Build<T>(T strip) where T : MenuStrip {
    var form = new Form();
    strip.Bounds = new(0, 0, 300, 24);
    var file = new ToolStripMenuItem("&File");
    file.DropDownItems.Add(new ToolStripMenuItem("Open"));
    strip.Items.Add(file);
    strip.Items.Add(new ToolStripMenuItem("&Run"));
    var box = new CheckBox { Bounds = new(0, 30, 100, 20) };
    form.Controls.Add(strip);
    form.Controls.Add(box);
    Application.Run(form, new HeadlessBackend());
    box.Focus();
    return (strip, box, file);
  }

  private static HeadlessCanvasPeer CanvasOf(Control control) => (HeadlessCanvasPeer)control.Peer!;

  [Test]
  public void Closing_a_menu_opened_with_Alt_gives_the_focus_back() {
    var (strip, box, _) = Build(new MenuStrip());

    CanvasOf(box).RaiseKeyDown(Keys.F, KeyModifiers.Alt);
    var barHadIt = strip.Focused;
    strip.CloseDropDown();

    Assert.Multiple(() => {
      Assert.That(barHadIt, Is.True);
      Assert.That(box.Focused, Is.True);
      Assert.That(strip.Focused, Is.False);
    });
  }

  [Test]
  public void A_command_on_the_bar_gives_the_focus_back_after_it_ran() {
    var (strip, box, _) = Build(new MenuStrip());
    var ran = false;
    strip.Items[1].Click += (_, _) => ran = true;

    CanvasOf(box).RaiseKeyDown(Keys.R, KeyModifiers.Alt);

    Assert.Multiple(() => {
      Assert.That(ran, Is.True);
      Assert.That(box.Focused, Is.True);
    });
  }

  [Test]
  public void An_override_decides_where_the_focus_goes() {
    var (strip, box, _) = Build(new CountingMenuStrip { Keep = true });

    CanvasOf(box).RaiseKeyDown(Keys.F, KeyModifiers.Alt);
    strip.CloseDropDown();

    Assert.Multiple(() => {
      Assert.That(strip.Restores, Is.EqualTo(1));
      Assert.That(strip.Focused, Is.True, "the override kept it");
    });
  }

  [Test]
  public void Focus_moved_elsewhere_by_the_menu_stays_there() {
    var (strip, box, file) = Build(new CountingMenuStrip());
    var other = new CheckBox();
    box.Parent!.Controls.Add(other);

    CanvasOf(box).RaiseKeyDown(Keys.F, KeyModifiers.Alt);
    other.Focus();
    strip.CloseDropDown();

    Assert.Multiple(() => {
      Assert.That(strip.Restores, Is.Zero, "the bar no longer had the focus");
      Assert.That(other.Focused, Is.True);
      Assert.That(file.DropDown.IsOpen, Is.False);
    });
  }
}
