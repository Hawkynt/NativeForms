using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #549: the wheel scrolls an auto-scrolling panel or form wherever the pointer is in it, as an unhandled
/// <c>WM_MOUSEWHEEL</c> climbs from the control to its containers in Windows Forms. A control that scrolls itself
/// keeps the turn, a list with nothing to scroll does not, and <see cref="HandledMouseEventArgs.Handled"/> stops it.
/// </summary>
[TestFixture]
internal sealed class WheelScrollTests {
  private static HeadlessBackend Realize(Form form) {
    var backend = new HeadlessBackend();
    Application.Run(form, backend);
    return backend;
  }

  private static HeadlessCanvasPeer Canvas(Control control) => (HeadlessCanvasPeer)control.Peer!;

  private static Panel Scrolling(params Control[] children) {
    var panel = new Panel { Bounds = new(0, 0, 200, 200), AutoScroll = true };
    panel.Controls.AddRange(children);
    panel.Controls.Add(new Label { Bounds = new(0, 900, 20, 20) });
    return panel;
  }

  private static Form Host(Control control) {
    var form = new Form { Size = new(400, 400) };
    form.Controls.Add(control);
    return form;
  }

  [Test]
  public void Given_the_pointer_over_a_child_without_a_wheel_of_its_own_then_the_panel_scrolls() {
    var label = new Label { Bounds = new(10, 10, 80, 20), UseNativeWidget = false, Text = "row" };
    var panel = Scrolling(label);
    Realize(Host(panel));

    Canvas(label).RaiseMouseWheel(-120);

    Assert.That(panel.AutoScrollPosition.Y, Is.Negative);
  }

  [Test]
  public void Given_a_child_nested_in_plain_containers_then_the_turn_climbs_to_the_one_that_scrolls() {
    var label = new Label { Bounds = new(5, 5, 40, 20), UseNativeWidget = false, Text = "deep" };
    var group = new GroupBox { Bounds = new(10, 10, 120, 80) };
    group.Controls.Add(label);
    var panel = Scrolling(group);
    Realize(Host(panel));

    Canvas(label).RaiseMouseWheel(-120);

    Assert.That(panel.AutoScrollPosition.Y, Is.Negative);
  }

  [Test]
  public void Given_a_native_child_let_the_turn_through_then_the_form_scrolls() {
    var form = new Form { Size = new(200, 200), AutoScroll = true };
    form.Controls.AddRange(new Button { Bounds = new(10, 10, 60, 30) }, new Button { Bounds = new(10, 900, 60, 30), TabStop = false });
    var window = Realize(form).Created.OfType<HeadlessWindowPeer>().Single();

    window.RaiseMouseWheel(-120, 20, 20);

    Assert.That(form.AutoScrollPosition.Y, Is.Negative);
  }

  [Test]
  public void Given_a_panel_that_does_not_scroll_then_the_form_around_it_does() {
    var plain = new Panel { Bounds = new(0, 0, 100, 100) };
    var fitting = new Panel { Bounds = new(0, 100, 100, 100), AutoScroll = true };
    var form = new Form { Size = new(200, 200), AutoScroll = true };
    form.Controls.AddRange(plain, fitting, new Label { Bounds = new(0, 900, 20, 20) });
    Realize(form);

    Canvas(plain).RaiseMouseWheel(-120);
    var once = form.AutoScrollPosition.Y;
    Canvas(fitting).RaiseMouseWheel(-120);

    Assert.Multiple(() => {
      Assert.That(once, Is.Negative);
      Assert.That(form.AutoScrollPosition.Y, Is.LessThan(once), "AutoScroll without an overflow has no use for the wheel");
    });
  }

  [Test]
  public void Given_a_scrolling_panel_at_its_end_then_the_container_stays_put() {
    var inner = Scrolling();
    var outer = new Panel { Bounds = new(0, 0, 300, 300), AutoScroll = true };
    outer.Controls.AddRange(inner, new Label { Bounds = new(0, 2000, 20, 20) });
    Realize(Host(outer));

    for (var i = 0; i < 50; ++i)
      Canvas(inner).RaiseMouseWheel(-120);

    Assert.Multiple(() => {
      Assert.That(inner.AutoScrollPosition.Y, Is.EqualTo(-(920 - 200)));
      Assert.That(outer.AutoScrollPosition, Is.EqualTo(Point.Empty));
    });
  }

  [Test]
  public void Given_a_list_that_scrolls_then_it_keeps_the_wheel_and_one_that_fits_leaves_it() {
    var list = new ListBox { Bounds = new(0, 0, 100, 60), UseNativeWidget = false };
    var panel = Scrolling(list);
    for (var i = 0; i < 40; ++i)
      list.Items.Add($"item {i}");

    Realize(Host(panel));
    Canvas(list).RaiseMouseWheel(-120);
    Assert.Multiple(() => {
      Assert.That(list.TopIndex, Is.EqualTo(3));
      Assert.That(panel.AutoScrollPosition, Is.EqualTo(Point.Empty));
    });

    list.Items.Clear();
    list.Items.Add("only one");
    Canvas(list).RaiseMouseWheel(-120);

    Assert.That(panel.AutoScrollPosition.Y, Is.Negative);
  }

  [Test]
  public void Given_a_grid_list_view_or_tree_whose_rows_all_show_then_the_panel_scrolls() {
    var controls = new Control[] {
      new DataGridView { Bounds = new(0, 0, 150, 100) },
      new ListView { Bounds = new(0, 0, 150, 100), UseNativeWidget = false },
      new TreeView { Bounds = new(0, 0, 150, 100) },
      new TreeListView { Bounds = new(0, 0, 150, 100) },
    };
    Assert.Multiple(() => {
      foreach (var control in controls) {
        var panel = Scrolling(control);
        Realize(Host(panel));
        Canvas(control).RaiseMouseWheel(-120);
        Assert.That(panel.AutoScrollPosition.Y, Is.Negative, control.GetType().Name);
      }
    });
  }

  [Test]
  public void Given_a_handler_that_takes_the_turn_then_no_container_scrolls() {
    var label = new Label { Bounds = new(10, 10, 80, 20), UseNativeWidget = false };
    label.MouseWheel += (_, e) => ((HandledMouseEventArgs)e).Handled = true;
    var panel = Scrolling(label);
    Realize(Host(panel));

    Canvas(label).RaiseMouseWheel(-120);

    Assert.That(panel.AutoScrollPosition, Is.EqualTo(Point.Empty));
  }

  [Test]
  public void Given_a_turn_nobody_takes_then_every_container_hears_it_at_the_same_point() {
    var label = new Label { Bounds = new(10, 20, 80, 20), UseNativeWidget = false };
    var panel = new Panel { Bounds = new(30, 40, 200, 200) };
    panel.Controls.Add(label);
    var form = Host(panel);
    var heard = new List<(string, Point)>();
    label.MouseWheel += (_, e) => heard.Add(("label", e.Location));
    panel.MouseWheel += (_, e) => heard.Add(("panel", e.Location));
    form.MouseWheel += (_, e) => heard.Add(("form", e.Location));
    Realize(form);

    Canvas(label).RaiseMouseWheel(-120, 3, 4);

    Assert.That(heard, Is.EqualTo(new[] { ("label", new Point(3, 4)), ("panel", new Point(13, 24)), ("form", new Point(43, 64)) }));
  }

  [Test]
  public void Given_a_disabled_child_then_the_panel_scrolls() {
    var label = new Label { Bounds = new(10, 10, 80, 20), UseNativeWidget = false, Enabled = false };
    var panel = Scrolling(label);
    Realize(Host(panel));

    Canvas(label).RaiseMouseWheel(-120);

    Assert.That(panel.AutoScrollPosition.Y, Is.Negative);
  }

  [Test]
  public void Given_the_bars_of_a_form_then_one_turn_scrolls_once_along_the_bar_under_the_pointer() {
    var form = new Form { Size = new(200, 200), AutoScrollMinSize = new(900, 900) };
    var backend = Realize(form);
    var bars = backend.Created.OfType<HeadlessWindowPeer>().Single().Children.OfType<HeadlessCanvasPeer>().ToArray();
    var vertical = bars.Single(b => b.Bounds.Height > b.Bounds.Width);
    var horizontal = bars.Single(b => b.Bounds.Width > b.Bounds.Height);
    var steps = new List<ScrollOrientation>();
    form.Scroll += (_, e) => steps.Add(e.ScrollOrientation);

    vertical.RaiseMouseWheel(-120);
    horizontal.RaiseMouseWheel(-120);

    Assert.That(steps, Is.EqualTo(new[] { ScrollOrientation.VerticalScroll, ScrollOrientation.HorizontalScroll }));
  }
}
