using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #770: the <c>ScrollableControl</c> members a panel and a form lacked — <c>GetScrollState</c>/<c>SetScrollState</c>
/// with the <c>ScrollState…</c> bits, the <c>AdjustFormScrollbars</c> hook each layout calls, and the public
/// <see cref="HScrollProperties"/>/<see cref="VScrollProperties"/> constructors.
/// </summary>
[TestFixture]
internal sealed class ScrollableControlMembersTests {
  private static void Host(Control control) {
    var form = new Form { Size = new(800, 600) };
    form.Controls.Add(control);
    Application.Run(form, new HeadlessBackend());
  }

  private sealed class StatePanel : Panel {
    public int Adjusted;
    public bool LastDisplay;

    public bool State(int bit) => this.GetScrollState(bit);

    public void Set(int bit, bool value) => this.SetScrollState(bit, value);

    public static int AutoScrolling => ScrollStateAutoScrolling;
    public static int HVisible => ScrollStateHScrollVisible;
    public static int VVisible => ScrollStateVScrollVisible;
    public static int UserScrolled => ScrollStateUserHasScrolled;
    public static int FullDrag => ScrollStateFullDrag;

    protected override void AdjustFormScrollbars(bool displayScrollbars) {
      ++this.Adjusted;
      this.LastDisplay = displayScrollbars;
      base.AdjustFormScrollbars(displayScrollbars);
    }
  }

  private sealed class StateForm : Form {
    public bool State(int bit) => this.GetScrollState(bit);
  }

  [Test]
  public void The_bits_have_the_WinForms_values() {
    Assert.Multiple(() => {
      Assert.That(StatePanel.AutoScrolling, Is.EqualTo(0x1));
      Assert.That(StatePanel.HVisible, Is.EqualTo(0x2));
      Assert.That(StatePanel.VVisible, Is.EqualTo(0x4));
      Assert.That(StatePanel.UserScrolled, Is.EqualTo(0x8));
      Assert.That(StatePanel.FullDrag, Is.EqualTo(0x10));
    });
  }

  [Test]
  public void GetScrollState_reads_auto_scroll_and_the_bars() {
    var panel = new StatePanel { Bounds = new(0, 0, 100, 100) };
    Assert.Multiple(() => {
      Assert.That(panel.State(StatePanel.AutoScrolling), Is.False);
      Assert.That(panel.State(StatePanel.VVisible), Is.False);
      Assert.That(panel.State(StatePanel.FullDrag), Is.True, "the content follows a dragged thumb");
    });

    panel.AutoScroll = true;
    panel.Controls.Add(new Button { Bounds = new(0, 0, 50, 300) });
    Host(panel);

    Assert.Multiple(() => {
      Assert.That(panel.State(StatePanel.AutoScrolling), Is.True);
      Assert.That(panel.State(StatePanel.VVisible), Is.True);
      Assert.That(panel.State(StatePanel.HVisible), Is.False);
      Assert.That(panel.State(StatePanel.UserScrolled), Is.False);
    });
  }

  [Test]
  public void The_wheel_marks_the_user_has_scrolled_and_SetScrollState_clears_it() {
    var panel = new StatePanel { Bounds = new(0, 0, 100, 100), AutoScroll = true };
    var tall = new Button { Bounds = new(0, 0, 50, 300) };
    panel.Controls.Add(tall);
    Host(panel);

    panel.ScrollControlIntoView(tall);
    Assert.That(panel.State(StatePanel.UserScrolled), Is.False, "scrolling a control into view is no user gesture");

    ((HeadlessCanvasPeer)panel.Peer!).RaiseMouseWheel(-120);
    Assert.That(panel.State(StatePanel.UserScrolled), Is.True);

    panel.Set(StatePanel.UserScrolled, false);
    Assert.That(panel.State(StatePanel.UserScrolled), Is.False);
  }

  [Test]
  public void SetScrollState_turns_auto_scroll_and_a_bar_on() {
    var panel = new StatePanel { Bounds = new(0, 0, 100, 100) };
    Host(panel);

    panel.Set(StatePanel.AutoScrolling, true);
    Assert.That(panel.AutoScroll, Is.True);

    panel.Set(StatePanel.AutoScrolling, false);
    panel.Set(StatePanel.HVisible, true);
    Assert.That(panel.HorizontalScroll.Visible, Is.True);
  }

  [Test]
  public void A_form_reads_its_bits_too() {
    var form = new StateForm { AutoScroll = true };
    Assert.That(form.State(StatePanel.AutoScrolling), Is.True);
  }

  [Test]
  public void Each_layout_asks_AdjustFormScrollbars_with_AutoScroll() {
    var panel = new StatePanel { Bounds = new(0, 0, 100, 100), AutoScroll = true };
    panel.Controls.Add(new Button { Bounds = new(0, 0, 50, 300) });
    Host(panel);
    var before = panel.Adjusted;

    panel.PerformLayout();
    Assert.Multiple(() => {
      Assert.That(panel.Adjusted, Is.GreaterThan(before));
      Assert.That(panel.LastDisplay, Is.True);
    });
  }

  [Test]
  public void A_constructed_HScrollProperties_reads_the_live_bar_of_its_container() {
    var panel = new Panel { Bounds = new(0, 0, 100, 100) };
    var horizontal = new HScrollProperties(panel);
    var vertical = new VScrollProperties(panel);
    panel.AutoScroll = true;
    panel.Controls.Add(new Button { Bounds = new(0, 0, 300, 300) });
    Host(panel);

    Assert.Multiple(() => {
      Assert.That(horizontal.Visible, Is.EqualTo(panel.HorizontalScroll.Visible).And.True, "made before the container scrolled, it still sees the bar");
      Assert.That(vertical.Maximum, Is.EqualTo(panel.VerticalScroll.Maximum));
    });
  }
}
