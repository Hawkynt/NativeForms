using System.Drawing;
using Hawkynt.NativeForms;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The ScrollableControl members of Windows Forms on the toolkit's scrolling containers (#439):
/// <c>AutoScroll</c>, <c>AutoScrollMargin</c>, <c>AutoScrollMinSize</c>, <c>AutoScrollPosition</c>,
/// <c>HorizontalScroll</c>/<c>VerticalScroll</c>, <c>Scroll</c>, <c>ScrollControlIntoView</c> and
/// <c>DockPadding</c>, on panels and on forms.
/// </summary>
[TestFixture]
internal sealed class AutoScrollTests {
  // DefaultTheme metrics.
  private const int _Bar = 16;

  private static HeadlessBackend Realize(Form form) {
    var backend = new HeadlessBackend();
    Application.Run(form, backend);
    return backend;
  }

  private static HeadlessBackend Host(Control control) {
    var form = new Form { Size = new(800, 600) };
    form.Controls.Add(control);
    return Realize(form);
  }

  private static Rectangle PeerOf(Control control) => ((HeadlessPeer)control.Peer!).Bounds;

  // --- Acceptance -------------------------------------------------------------------------------

  /// <summary>Given a child 200px past the bottom, a vertical bar appears and scrolling by 200 brings its bottom edge into view.</summary>
  [Test]
  public void A_child_200px_past_the_bottom_shows_a_vertical_bar_and_scrolling_200_brings_its_bottom_into_view() {
    var panel = new Panel { Bounds = new(0, 0, 100, 100), AutoScroll = true };
    var tall = new Button { Bounds = new(10, 0, 50, 300) };
    panel.Controls.Add(tall);
    Host(panel);

    Assert.Multiple(() => {
      Assert.That(panel.VerticalScroll.Visible, Is.True);
      Assert.That(panel.HorizontalScroll.Visible, Is.False);
      Assert.That(panel.VerticalScroll.Maximum, Is.EqualTo(299));
      Assert.That(panel.VerticalScroll.LargeChange, Is.EqualTo(100));
      Assert.That(panel.VerticalScroll.SmallChange, Is.EqualTo(5));
    });

    panel.AutoScrollPosition = new(0, 200);

    Assert.Multiple(() => {
      Assert.That(panel.AutoScrollPosition, Is.EqualTo(new Point(0, -200)));
      Assert.That(panel.VerticalScroll.Value, Is.EqualTo(200));
      Assert.That(PeerOf(tall).Bottom, Is.EqualTo(100), "the bottom edge reaches the viewport's");
      Assert.That(tall.Bounds, Is.EqualTo(new Rectangle(10, -200, 50, 300)), "the child has moved, untrimmed");
    });
  }

  /// <summary>Given an auto-sized child docked to the top, a bar that its content brings or takes away changes its width in the same pass.</summary>
  [TestCase(false)]
  [TestCase(true)]
  public void A_bar_that_comes_or_goes_with_the_content_changes_the_width_of_a_docked_child(bool onForm) {
    var form = new Form { ClientSize = new(300, 200) };
    Control host = form;
    if (onForm)
      form.AutoScroll = true;
    else
      form.Controls.Add(host = new Panel { Dock = DockStyle.Fill, AutoScroll = true });
    var stack = new Panel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Top };
    var content = new Button { Bounds = new(0, 0, 50, 100) };
    stack.Controls.Add(content);
    host.Controls.Add(stack);
    Realize(form);
    Assert.That((stack.Width, stack.Height), Is.EqualTo((300, 100)));

    content.Height = 400;
    Assert.That((stack.Width, stack.Height), Is.EqualTo((300 - _Bar, 400)));

    content.Height = 100;
    Assert.That((stack.Width, stack.Height), Is.EqualTo((300, 100)));
  }

  /// <summary>Given AutoScrollMinSize = (800, 0) on a 400px wide panel, a horizontal bar appears even when empty.</summary>
  [TestCaseSource(nameof(ScrollingContainers))]
  public void A_minimum_size_wider_than_the_client_shows_a_horizontal_bar_on_an_empty_container(Func<Panel> create) {
    var panel = create();
    panel.Bounds = new(0, 0, 400, 300);
    panel.AutoScrollMinSize = new(800, 0);
    Host(panel);

    Assert.Multiple(() => {
      Assert.That(panel.AutoScroll, Is.True, "a minimum size turns auto-scroll on");
      Assert.That(panel.HorizontalScroll.Visible, Is.True);
      Assert.That(panel.VerticalScroll.Visible, Is.False);
      Assert.That(panel.HorizontalScroll.Maximum, Is.EqualTo(799));
      Assert.That(panel.HorizontalScroll.LargeChange, Is.EqualTo(400));
      Assert.That(panel.DisplayRectangle.Height, Is.EqualTo(300 - _Bar), "the bar takes its band");
    });

    panel.AutoScrollPosition = new(1000, 0);

    Assert.That(panel.AutoScrollPosition, Is.EqualTo(new Point(-400, 0)));
  }

  private static IEnumerable<TestCaseData> ScrollingContainers() {
    yield return new TestCaseData((Func<Panel>)(static () => new Panel())).SetArgDisplayNames("Panel");
    yield return new TestCaseData((Func<Panel>)(static () => new UserControl())).SetArgDisplayNames("UserControl");
    yield return new TestCaseData((Func<Panel>)(static () => new FlowLayoutPanel())).SetArgDisplayNames("FlowLayoutPanel");
    yield return new TestCaseData((Func<Panel>)(static () => new TableLayoutPanel())).SetArgDisplayNames("TableLayoutPanel");
    yield return new TestCaseData((Func<Panel>)(static () => new TabPage())).SetArgDisplayNames("TabPage");
  }

  /// <summary>Given Tab moves focus to a hidden child, it scrolls into view and Scroll is raised.</summary>
  [Test]
  public void Tabbing_onto_a_child_out_of_view_scrolls_it_in_and_raises_Scroll() {
    var form = new Form { Size = new(400, 400) };
    var panel = new Panel { Bounds = new(0, 0, 100, 100), AutoScroll = true };
    var first = new Button { Bounds = new(0, 0, 60, 30), TabIndex = 0 };
    var hidden = new Button { Bounds = new(0, 250, 60, 30), TabIndex = 1 };
    panel.Controls.AddRange(first, hidden);
    form.Controls.Add(panel);
    var events = new List<ScrollEventArgs>();
    panel.Scroll += (_, e) => events.Add(e);
    Realize(form);
    first.Focus();

    form.SelectNextControl(first, forward: true, tabStopOnly: true, nested: true, wrap: true);

    Assert.Multiple(() => {
      Assert.That(hidden.Focused, Is.True);
      Assert.That(panel.AutoScrollPosition, Is.EqualTo(new Point(0, -180)), "its bottom edge sits on the viewport's");
      Assert.That(PeerOf(hidden).Y, Is.EqualTo(70));
      Assert.That(events, Has.Count.EqualTo(1));
      Assert.That(events[0].Type, Is.EqualTo(ScrollEventType.ThumbPosition));
      Assert.That(events[0].ScrollOrientation, Is.EqualTo(ScrollOrientation.VerticalScroll));
      Assert.That(events[0].OldValue, Is.Zero);
      Assert.That(events[0].NewValue, Is.EqualTo(180));
    });

    // And back up: the first child sits above the viewport now.
    form.SelectNextControl(hidden, forward: false, tabStopOnly: true, nested: true, wrap: true);

    Assert.That(panel.AutoScrollPosition, Is.EqualTo(Point.Empty));
  }

  // --- Extent -----------------------------------------------------------------------------------

  [Test]
  public void The_margin_extends_the_scrolled_content() {
    var panel = new Panel { Bounds = new(0, 0, 100, 100), AutoScroll = true, AutoScrollMargin = new(0, 20) };
    panel.Controls.Add(new Button { Bounds = new(0, 0, 50, 300) });

    panel.AutoScrollPosition = new(0, 1000);

    Assert.That(panel.AutoScrollPosition, Is.EqualTo(new Point(0, -220)));
  }

  [Test]
  public void A_negative_margin_is_rejected_and_SetAutoScrollMargin_counts_it_as_zero() {
    var panel = new Panel();

    Assert.Throws<ArgumentOutOfRangeException>(() => panel.AutoScrollMargin = new(-1, 0));
    panel.SetAutoScrollMargin(-5, 7);

    Assert.That(panel.AutoScrollMargin, Is.EqualTo(new Size(0, 7)));
  }

  [Test]
  public void Children_that_stretch_or_follow_an_edge_do_not_drive_the_bars() {
    var panel = new Panel { Bounds = new(0, 0, 100, 100), AutoScroll = true };
    panel.Controls.Add(new Button { Dock = DockStyle.Fill });
    panel.Controls.Add(new Button { Bounds = new(0, 0, 300, 20), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right });
    panel.Controls.Add(new Button { Bounds = new(0, 50, 20, 300), Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left });

    Assert.Multiple(() => {
      Assert.That(panel.HorizontalScroll.Visible, Is.False);
      Assert.That(panel.VerticalScroll.Visible, Is.False);
    });
  }

  [Test]
  public void A_child_docked_to_the_bottom_adds_its_height_to_the_margin() {
    var panel = new Panel { Bounds = new(0, 0, 100, 100), AutoScroll = true };
    panel.Controls.Add(new Button { Bounds = new(0, 0, 20, 150) });
    panel.Controls.Add(new Button { Dock = DockStyle.Bottom, Height = 30 });

    panel.AutoScrollPosition = new(0, 1000);

    Assert.That(panel.AutoScrollPosition.Y, Is.EqualTo(-(150 + 30 - 100)));
  }

  [Test]
  public void A_bar_appearing_trims_the_children_realized_before_it() {
    var panel = new Panel { Bounds = new(0, 0, 100, 100), AutoScroll = true };
    var wide = new Button { Bounds = new(0, 0, 98, 20) };
    panel.Controls.Add(wide);
    Host(panel);
    Assert.That(PeerOf(wide).Width, Is.EqualTo(98));

    panel.Controls.Add(new Button { Bounds = new(0, 0, 10, 400) });

    Assert.That(PeerOf(wide).Right, Is.EqualTo(100 - _Bar), "the earlier child is pulled off the new bar");
  }

  // --- Scroll event and gestures ----------------------------------------------------------------

  [Test]
  public void The_wheel_raises_Scroll_with_the_old_and_new_values() {
    var panel = new Panel { Bounds = new(0, 0, 100, 100), AutoScroll = true };
    panel.Controls.Add(new Button { Bounds = new(0, 0, 20, 400) });
    var backend = Host(panel);
    var events = new List<ScrollEventArgs>();
    panel.Scroll += (_, e) => events.Add(e);

    backend.Created.OfType<HeadlessCanvasPeer>().First(p => ReferenceEquals(p, panel.Peer)).RaiseMouseWheel(-120);

    Assert.That(events, Has.Count.EqualTo(1));
    Assert.Multiple(() => {
      Assert.That(events[0].Type, Is.EqualTo(ScrollEventType.SmallIncrement));
      Assert.That(events[0].OldValue, Is.Zero);
      Assert.That(events[0].NewValue, Is.EqualTo(-panel.AutoScrollPosition.Y));
    });
  }

  [Test]
  public void Assigning_the_position_does_not_raise_Scroll() {
    var panel = new Panel { Bounds = new(0, 0, 100, 100), AutoScroll = true };
    panel.Controls.Add(new Button { Bounds = new(0, 0, 20, 400) });
    var raised = 0;
    panel.Scroll += (_, _) => ++raised;

    panel.AutoScrollPosition = new(0, 50);
    panel.VerticalScroll.Value = 70;

    Assert.Multiple(() => {
      Assert.That(raised, Is.Zero);
      Assert.That(panel.AutoScrollPosition, Is.EqualTo(new Point(0, -70)));
    });
  }

  [Test]
  public void A_value_outside_the_range_is_rejected() {
    var panel = new Panel { Bounds = new(0, 0, 100, 100), AutoScroll = true };
    panel.Controls.Add(new Button { Bounds = new(0, 0, 20, 400) });

    Assert.Throws<ArgumentOutOfRangeException>(() => panel.VerticalScroll.Value = 400);
  }

  [Test]
  public void The_range_of_an_auto_scrolling_bar_ignores_assignments() {
    var panel = new Panel { Bounds = new(0, 0, 100, 100), AutoScroll = true };
    panel.Controls.Add(new Button { Bounds = new(0, 0, 20, 400) });

    panel.VerticalScroll.Maximum = 5;
    panel.VerticalScroll.Visible = false;

    Assert.Multiple(() => {
      Assert.That(panel.VerticalScroll.Maximum, Is.EqualTo(399));
      Assert.That(panel.VerticalScroll.Visible, Is.True);
    });
  }

  // --- ScrollControlIntoView --------------------------------------------------------------------

  [Test]
  public void ScrollControlIntoView_brings_a_control_left_of_the_viewport_back() {
    var panel = new Panel { Bounds = new(0, 0, 100, 100), AutoScroll = true };
    var left = new Button { Bounds = new(10, 10, 30, 20) };
    panel.Controls.AddRange(left, new Button { Bounds = new(0, 0, 400, 20) });
    panel.AutoScrollPosition = new(200, 0);

    panel.ScrollControlIntoView(left);

    Assert.That(panel.AutoScrollPosition, Is.EqualTo(new Point(-10, 0)), "its left edge sits on the viewport's");
  }

  [Test]
  public void ScrollControlIntoView_does_nothing_without_auto_scroll_or_for_a_stranger() {
    var panel = new Panel { Bounds = new(0, 0, 100, 100) };
    var low = new Button { Bounds = new(0, 250, 30, 20) };
    panel.Controls.Add(low);

    panel.ScrollControlIntoView(low);
    panel.AutoScroll = true;
    panel.ScrollControlIntoView(new Button());
    panel.ScrollControlIntoView(null);

    Assert.That(panel.AutoScrollPosition, Is.EqualTo(Point.Empty));
  }

  [Test]
  public void The_control_auto_scroll_offset_is_added_to_the_position_scrolled_to() {
    var panel = new Panel { Bounds = new(0, 0, 100, 100), AutoScroll = true };
    var low = new Button { Bounds = new(0, 250, 30, 20), AutoScrollOffset = new(0, 10) };
    panel.Controls.Add(low);

    panel.ScrollControlIntoView(low);

    Assert.That(panel.AutoScrollPosition, Is.EqualTo(new Point(0, -(270 - 100) + 10)));
  }

  private sealed class StayingPanel : Panel {
    protected override Point ScrollToControl(Control activeControl) => this.AutoScrollPosition;
  }

  [Test]
  public void Overriding_ScrollToControl_to_return_the_position_keeps_the_panel_still() {
    var panel = new StayingPanel { Bounds = new(0, 0, 100, 100), AutoScroll = true };
    var low = new Button { Bounds = new(0, 250, 30, 20) };
    panel.Controls.Add(low);
    panel.AutoScrollPosition = new(0, 20);

    panel.ScrollControlIntoView(low);

    Assert.That(panel.AutoScrollPosition, Is.EqualTo(new Point(0, -20)));
  }

  [Test]
  public void Focus_scrolls_every_scrolling_container_around_the_control() {
    var form = new Form { Size = new(400, 400) };
    var outer = new Panel { Bounds = new(0, 0, 200, 200), AutoScroll = true };
    var inner = new Panel { Bounds = new(0, 300, 150, 150), AutoScroll = true };
    var deep = new Button { Bounds = new(0, 400, 60, 30) };
    inner.Controls.Add(deep);
    outer.Controls.Add(inner);
    form.Controls.Add(outer);
    Realize(form);

    deep.Focus();

    Assert.Multiple(() => {
      Assert.That(inner.AutoScrollPosition.Y, Is.EqualTo(-(430 - 150)), "the inner panel brings the button in");
      Assert.That(outer.AutoScrollPosition.Y, Is.EqualTo(-(450 - 200)), "the outer one brings the inner panel's visible button in");
    });
  }

  // --- Manual bars ------------------------------------------------------------------------------

  [Test]
  public void Without_auto_scroll_a_bar_the_application_shows_scrolls_by_its_value() {
    var panel = new Panel { Bounds = new(0, 0, 100, 100) };
    var child = new Button { Bounds = new(0, 150, 60, 20) };
    panel.Controls.Add(child);
    Host(panel);

    panel.VerticalScroll.Maximum = 500;
    panel.VerticalScroll.Visible = true;
    panel.VerticalScroll.Value = 100;

    Assert.Multiple(() => {
      Assert.That(panel.DisplayRectangle.Width, Is.EqualTo(100 - _Bar));
      Assert.That(panel.AutoScrollPosition, Is.EqualTo(new Point(0, -100)));
      Assert.That(PeerOf(child).Y, Is.EqualTo(50));
    });

    panel.AutoScrollPosition = new(0, 120);
    panel.VerticalScroll.Maximum = 600;

    Assert.That(panel.VerticalScroll.Value, Is.EqualTo(120), "a new range keeps the position scrolled to");

    panel.VerticalScroll.Visible = false;

    Assert.That(PeerOf(child).Y, Is.EqualTo(150));
  }

  // --- DockPadding, event args ------------------------------------------------------------------

  [Test]
  public void DockPadding_reads_and_writes_the_padding() {
    var panel = new Panel();

    panel.DockPadding.All = 4;
    panel.DockPadding.Left = 9;

    Assert.Multiple(() => {
      Assert.That(panel.Padding, Is.EqualTo(new Padding(9, 4, 4, 4)));
      Assert.That(panel.DockPadding.All, Is.Zero, "edges that differ read as 0");
      Assert.That(new Form { DockPadding = { Top = 3 } }.Padding.Top, Is.EqualTo(3));
    });
  }

  [Test]
  public void Scroll_event_args_carry_the_Windows_Forms_shape() {
    var plain = new ScrollEventArgs(ScrollEventType.First, 4);
    var full = new ScrollEventArgs(ScrollEventType.Last, 1, 9, ScrollOrientation.VerticalScroll);

    Assert.Multiple(() => {
      Assert.That(plain.OldValue, Is.EqualTo(-1));
      Assert.That(plain.ScrollOrientation, Is.EqualTo(ScrollOrientation.HorizontalScroll));
      Assert.That((full.Type, full.OldValue, full.NewValue, full.ScrollOrientation), Is.EqualTo((ScrollEventType.Last, 1, 9, ScrollOrientation.VerticalScroll)));
    });
  }

  [Test]
  public void A_scroll_bar_reports_its_old_value_and_axis() {
    var bar = new VScrollBar { Bounds = new(0, 0, 17, 200), Maximum = 100, LargeChange = 10 };
    ScrollEventArgs? seen = null;
    bar.Scroll += (_, e) => seen ??= e;
    var backend = Host(bar);

    backend.Created.OfType<HeadlessCanvasPeer>().First(p => ReferenceEquals(p, bar.Peer)).RaiseMouseDown(8, 150);

    Assert.That(seen, Is.Not.Null);
    Assert.Multiple(() => {
      Assert.That(seen!.OldValue, Is.Zero);
      Assert.That(seen.NewValue, Is.EqualTo(10));
      Assert.That(seen.ScrollOrientation, Is.EqualTo(ScrollOrientation.VerticalScroll));
    });
  }

  // --- Form ---------------------------------------------------------------------------------------

  [Test]
  public void An_auto_scrolling_form_shows_its_own_bar_outside_its_controls() {
    var form = new Form { Size = new(200, 200), AutoScroll = true };
    var low = new Button { Bounds = new(10, 300, 60, 30) };
    form.Controls.AddRange(new Button { Bounds = new(10, 10, 60, 30) }, low);
    var backend = Realize(form);
    var window = backend.Created.OfType<HeadlessWindowPeer>().Single();

    Assert.Multiple(() => {
      Assert.That(form.VerticalScroll.Visible, Is.True);
      Assert.That(form.HorizontalScroll.Visible, Is.False);
      Assert.That(form.DisplayRectangle, Is.EqualTo(new Rectangle(0, 0, 200 - _Bar, 200)));
      Assert.That(form.Controls, Has.Count.EqualTo(2), "the bar is the form's own, not a child");
      Assert.That(window.Children.OfType<HeadlessCanvasPeer>().Count(p => p.Bounds == new Rectangle(200 - _Bar, 0, _Bar, 200)), Is.EqualTo(1));
    });

    form.AutoScrollPosition = new(0, 130);

    Assert.Multiple(() => {
      Assert.That(form.AutoScrollPosition, Is.EqualTo(new Point(0, -130)));
      Assert.That(PeerOf(low).Bottom, Is.EqualTo(200));
    });
  }

  [Test]
  public void Moving_a_native_form_bar_scrolls_the_form_and_raises_Scroll() {
    var form = new Form { Size = new(200, 200), AutoScroll = true };
    var low = new Button { Bounds = new(10, 300, 60, 30) };
    form.Controls.AddRange(new Button { Bounds = new(10, 10, 60, 30) }, low); // the first takes the initial focus
    var events = new List<ScrollEventArgs>();
    form.Scroll += (_, e) => events.Add(e);
    var backend = new HeadlessBackend { OfferNativeScrollBar = true };
    Application.Run(form, backend);
    var bar = backend.Created.OfType<HeadlessScrollBarPeer>().Single();

    Assert.That((bar.Vertical, bar.Maximum, bar.LargeChange), Is.EqualTo((true, 329, 200)));
    bar.RaiseUserScroll(40, ScrollEventType.ThumbTrack);

    Assert.Multiple(() => {
      Assert.That(form.AutoScrollPosition, Is.EqualTo(new Point(0, -40)));
      Assert.That(PeerOf(low).Y, Is.EqualTo(260));
      Assert.That(events.Select(e => (e.Type, e.NewValue, e.ScrollOrientation)), Is.EqualTo(new[] { (ScrollEventType.ThumbTrack, 40, ScrollOrientation.VerticalScroll) }));
    });
  }

  [Test]
  public void Focus_scrolls_an_auto_scrolling_form() {
    var form = new Form { Size = new(200, 200), AutoScroll = true };
    var first = new Button { Bounds = new(10, 10, 60, 30) };
    var low = new Button { Bounds = new(10, 300, 60, 30) };
    form.Controls.AddRange(first, low);
    Realize(form);

    low.Focus();

    Assert.That(form.AutoScrollPosition, Is.EqualTo(new Point(0, -130)));
  }

  [Test]
  public void A_form_minimum_size_shows_both_bars_and_the_bars_go_with_the_window() {
    var form = new Form { Size = new(200, 200), AutoScrollMinSize = new(500, 500) };
    var backend = new HeadlessBackend { OfferNativeScrollBar = true };
    Application.Run(form, backend);

    Assert.Multiple(() => {
      Assert.That(form.AutoScroll, Is.True);
      Assert.That(form.HorizontalScroll.Visible && form.VerticalScroll.Visible, Is.True);
      Assert.That(backend.Created.OfType<HeadlessScrollBarPeer>().Count(), Is.EqualTo(2));
    });

    form.DisposePeerTree();

    Assert.That(backend.Created.OfType<HeadlessScrollBarPeer>().Select(p => p.DisposeCount), Is.EqualTo(new[] { 1, 1 }));
  }
}
