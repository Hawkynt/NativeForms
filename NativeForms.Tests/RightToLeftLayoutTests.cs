using System.Drawing;
using System.Globalization;
using System.Text.RegularExpressions;
using Hawkynt.NativeForms;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #456: <c>RightToLeftLayout</c> mirrors the coordinate system where <see cref="Control.RightToLeft"/>
/// only turns the text around — the form's client area (child placement, docking, anchoring) and the
/// surface of the tree, list, tab strip, gauges and date controls (painting, mouse input, hosted
/// children and the promoted native widget).
/// </summary>
[TestFixture]
internal sealed class RightToLeftLayoutTests {
  private static HeadlessBackend Show(Form form) {
    var backend = new HeadlessBackend();
    Application.Run(form, backend);
    return backend;
  }

  private static HeadlessCanvasPeer Realize(Control control, Form? form = null) {
    form ??= new Form { Bounds = new(0, 0, 400, 300) };
    form.Controls.Add(control);
    form.RealizeWindow(new HeadlessBackend());
    return (HeadlessCanvasPeer)control.Peer!;
  }

  // --- The form: child placement -----------------------------------------------------------------

  [Test]
  public void Given_RightToLeft_and_RightToLeftLayout_on_a_form_Then_a_child_anchored_left_sits_at_the_right_edge() {
    var form = new Form { ClientSize = new(400, 300), RightToLeft = RightToLeft.Yes, RightToLeftLayout = true };
    var button = new Button { Bounds = new(10, 20, 80, 24), Anchor = AnchorStyles.Top | AnchorStyles.Left };
    form.Controls.Add(button);
    var peer = Show(form).Created.OfType<HeadlessButtonPeer>().Single();

    Assert.Multiple(() => {
      Assert.That(button.Bounds, Is.EqualTo(new Rectangle(10, 20, 80, 24)), "the logical bounds stay as set");
      Assert.That(peer.Bounds.Right, Is.EqualTo(400 - 10), "the button keeps its 10 px margin, from the right edge");
    });
  }

  [Test]
  public void Given_only_RightToLeft_on_a_form_Then_children_stay_where_they_were_placed() {
    var form = new Form { ClientSize = new(400, 300), RightToLeft = RightToLeft.Yes };
    form.Controls.Add(new Button { Bounds = new(10, 20, 80, 24) });
    var peer = Show(form).Created.OfType<HeadlessButtonPeer>().Single();

    Assert.That(peer.Bounds, Is.EqualTo(new Rectangle(10, 20, 80, 24)), "RightToLeft alone turns the text, not the layout (Windows Forms)");
  }

  [Test]
  public void Given_RightToLeftLayout_without_RightToLeft_Then_nothing_is_mirrored() {
    var form = new Form { ClientSize = new(400, 300), RightToLeftLayout = true };
    form.Controls.Add(new Button { Bounds = new(10, 20, 80, 24) });
    var peer = Show(form).Created.OfType<HeadlessButtonPeer>().Single();

    Assert.That(peer.Bounds.X, Is.EqualTo(10));
  }

  [Test]
  public void A_child_docked_left_on_a_mirrored_form_fills_the_right_edge() {
    var form = new Form { ClientSize = new(400, 300), RightToLeft = RightToLeft.Yes, RightToLeftLayout = true };
    var panel = new Panel { Dock = DockStyle.Left, Width = 120 };
    form.Controls.Add(panel);
    var backend = Show(form);
    var peer = backend.Created.OfType<HeadlessPeer>().Single(p => ReferenceEquals(p, panel.Peer));

    Assert.Multiple(() => {
      Assert.That(panel.Bounds.X, Is.EqualTo(0));
      Assert.That(peer.Bounds, Is.EqualTo(new Rectangle(280, 0, 120, 300)));
    });
  }

  [Test]
  public void Containers_inside_a_mirrored_form_mirror_their_own_children() {
    var form = new Form { ClientSize = new(400, 300), RightToLeft = RightToLeft.Yes, RightToLeftLayout = true };
    var panel = new Panel { Bounds = new(0, 0, 200, 100) };
    var button = new Button { Bounds = new(10, 20, 30, 40) };
    panel.Controls.Add(button);
    form.Controls.Add(panel);
    var peer = Show(form).Created.OfType<HeadlessButtonPeer>().Single();

    Assert.That(peer.Bounds, Is.EqualTo(new Rectangle(160, 20, 30, 40)), "200 - 10 - 30 inside the panel");
  }

  [Test]
  public void A_left_to_right_container_inside_a_mirrored_form_is_placed_mirrored_but_keeps_its_children() {
    var form = new Form { ClientSize = new(400, 300), RightToLeft = RightToLeft.Yes, RightToLeftLayout = true };
    var panel = new Panel { Bounds = new(0, 0, 200, 100), RightToLeft = RightToLeft.No };
    var button = new Button { Bounds = new(10, 20, 30, 40) };
    panel.Controls.Add(button);
    form.Controls.Add(panel);
    var backend = Show(form);
    var panelPeer = backend.Created.OfType<HeadlessPeer>().Single(p => ReferenceEquals(p, panel.Peer));

    Assert.Multiple(() => {
      Assert.That(panelPeer.Bounds.X, Is.EqualTo(200), "the form mirrors where the panel sits");
      Assert.That(((HeadlessPeer)button.Peer!).Bounds.X, Is.EqualTo(10), "the panel reads left to right inside");
    });
  }

  [Test]
  public void Toggling_RightToLeftLayout_re_places_existing_children_and_raises_the_event_once() {
    var form = new Form { ClientSize = new(400, 300), RightToLeft = RightToLeft.Yes };
    var panel = new Panel { Bounds = new(0, 0, 200, 100) };
    var button = new Button { Bounds = new(10, 20, 30, 40) };
    panel.Controls.Add(button);
    form.Controls.Add(panel);
    Show(form);
    var raised = 0;
    form.RightToLeftLayoutChanged += (_, _) => ++raised;
    var peer = (HeadlessPeer)button.Peer!;

    form.RightToLeftLayout = true;
    var mirrored = peer.Bounds.X;
    form.RightToLeftLayout = true;
    form.RightToLeftLayout = false;

    Assert.Multiple(() => {
      Assert.That(mirrored, Is.EqualTo(160), "switching it on mirrors the grandchild");
      Assert.That(peer.Bounds.X, Is.EqualTo(10), "switching it off restores it");
      Assert.That(raised, Is.EqualTo(2), "a repeated value raises nothing");
    });
  }

  [Test]
  public void Moving_a_container_into_a_mirrored_form_mirrors_its_children() {
    var backend = new HeadlessBackend();
    var form = new Form { ClientSize = new(400, 300), RightToLeft = RightToLeft.Yes, RightToLeftLayout = true };
    var other = new Form { ClientSize = new(400, 300), RightToLeft = RightToLeft.Yes };
    var panel = new Panel { Bounds = new(0, 0, 200, 100) };
    var button = new Button { Bounds = new(10, 20, 30, 40) };
    panel.Controls.Add(button);
    other.Controls.Add(panel);
    form.RealizeWindow(backend);
    other.RealizeWindow(backend);
    Assert.That(((HeadlessPeer)button.Peer!).Bounds.X, Is.EqualTo(10));

    form.Controls.Add(panel);

    Assert.That(((HeadlessPeer)button.Peer!).Bounds.X, Is.EqualTo(160), "same direction, but now under a mirrored layout");
  }

  // --- Controls that mirror their own surface ----------------------------------------------------

  [Test]
  public void Given_a_mirrored_ProgressBar_at_30_percent_Then_the_fill_grows_from_the_right() {
    var bar = new ProgressBar { Bounds = new(0, 0, 202, 20), Value = 30, RightToLeft = RightToLeft.Yes, RightToLeftLayout = true, UseNativeWidget = false };
    var canvas = Realize(bar);

    var g = canvas.RaisePaint();

    var accent = g.Operations.Single(o => o.StartsWith("fill ") && o.EndsWith(" 141,1,60,18"));
    Assert.That(accent, Is.Not.Null, "the 60 px fill (30 % of the 200 px track) ends at the right border");
  }

  [Test]
  public void A_ProgressBar_with_only_RightToLeft_still_fills_from_the_left() {
    var bar = new ProgressBar { Bounds = new(0, 0, 202, 20), Value = 30, RightToLeft = RightToLeft.Yes, UseNativeWidget = false };
    var canvas = Realize(bar);

    Assert.That(canvas.RaisePaint().Operations.Exists(o => o.StartsWith("fill ") && o.EndsWith(" 1,1,60,18")), Is.True);
  }

  [Test]
  public void A_promoted_ProgressBar_and_TrackBar_ask_the_native_widget_to_mirror_itself() {
    var bar = new ProgressBar { Bounds = new(0, 0, 200, 20), RightToLeft = RightToLeft.Yes, RightToLeftLayout = true, UseNativeWidget = true };
    var slider = new TrackBar { Bounds = new(0, 30, 200, 40), TickStyle = TickStyle.None, RightToLeft = RightToLeft.Yes, UseNativeWidget = true };
    var form = new Form { Bounds = new(0, 0, 400, 300) };
    form.Controls.Add(bar);
    form.Controls.Add(slider);
    form.RealizeWindow(new HeadlessBackend { OfferNativeProgressBar = true, OfferNativeTrackBar = true });
    var barPeer = (HeadlessProgressBarPeer)bar.Peer!;
    var sliderPeer = (HeadlessTrackBarPeer)slider.Peer!;
    var initial = (barPeer.RightToLeftLayout, sliderPeer.RightToLeftLayout);

    slider.RightToLeftLayout = true;
    form.RightToLeft = RightToLeft.No;   // the slider inherits nothing: it says Yes itself
    bar.RightToLeft = RightToLeft.No;

    Assert.Multiple(() => {
      Assert.That(initial, Is.EqualTo((true, false)), "mirrored at creation only where the control asks for it");
      Assert.That(sliderPeer.RightToLeftLayout, Is.True, "switched on later");
      Assert.That(barPeer.RightToLeftLayout, Is.False, "a left-to-right direction un-mirrors it");
    });
  }

  [Test]
  public void Given_a_mirrored_TreeView_Then_its_drawing_is_the_horizontal_mirror_of_the_left_to_right_one() {
    static TreeView Tree(bool mirrored) {
      var tree = new TreeView { Bounds = new(0, 0, 220, 120), CheckBoxes = true, RightToLeft = RightToLeft.Yes, RightToLeftLayout = mirrored };
      var root = tree.Nodes.Add("Root");
      root.Nodes.Add("Child");
      root.Nodes.Add("Other");
      tree.Nodes.Add("Collapsed").Nodes.Add("Hidden");
      root.Expand();
      tree.SelectedNode = root.Nodes[0];
      return tree;
    }

    AssertMirrored(Tree(false), Tree(true));
  }

  [Test]
  public void Given_a_mirrored_ListView_Then_its_drawing_is_the_horizontal_mirror_of_the_left_to_right_one() {
    static ListView List(bool mirrored) {
      var list = new ListView { Bounds = new(0, 0, 260, 120), View = ListViewView.Details, RightToLeft = RightToLeft.Yes, RightToLeftLayout = mirrored };
      list.Columns.Add(new ColumnHeader("Name", 120));
      list.Columns.Add(new ColumnHeader("Size", 80));
      list.Items.Add(new ListViewItem("alpha", "1 KB"));
      list.Items.Add(new ListViewItem("beta", "2 KB"));
      return list;
    }

    AssertMirrored(List(false), List(true));
  }

  [Test]
  public void Given_a_mirrored_TabControl_Then_its_drawing_is_the_horizontal_mirror_of_the_left_to_right_one() {
    static TabControl Tabs(bool mirrored) {
      var tabs = new TabControl { Bounds = new(0, 0, 300, 160), RightToLeft = RightToLeft.Yes, RightToLeftLayout = mirrored };
      tabs.TabPages.Add(new TabPage("General"));
      tabs.TabPages.Add(new TabPage("Advanced"));
      return tabs;
    }

    AssertMirrored(Tabs(false), Tabs(true));
  }

  [TestCase(typeof(TrackBar))]
  [TestCase(typeof(MonthCalendar))]
  [TestCase(typeof(DateTimePicker))]
  [TestCase(typeof(ProgressBar))]
  public void Given_a_mirrored_gauge_or_date_control_Then_its_drawing_is_the_horizontal_mirror(Type type) {
    Control Make(bool mirrored) {
      Control control = type == typeof(TrackBar) ? new TrackBar { Value = 3, UseNativeWidget = false }
          : type == typeof(MonthCalendar) ? new MonthCalendar { TodayDate = new(2026, 12, 23), SelectionStart = new(2026, 12, 23) }
          : type == typeof(DateTimePicker) ? new DateTimePicker { Value = new(2026, 12, 23) }
          : new ProgressBar { Value = 40, UseNativeWidget = false };
      control.Bounds = new(0, 0, type == typeof(MonthCalendar) ? 230 : 200, type == typeof(MonthCalendar) ? 190 : 32);
      control.RightToLeft = RightToLeft.Yes;
      switch (control) {
        case TrackBar t: t.RightToLeftLayout = mirrored; break;
        case MonthCalendar m: m.RightToLeftLayout = mirrored; break;
        case DateTimePicker d: d.RightToLeftLayout = mirrored; break;
        case ProgressBar p: p.RightToLeftLayout = mirrored; break;
      }

      return control;
    }

    AssertMirrored(Make(false), Make(true));
  }

  [Test]
  public void A_click_on_a_mirrored_TreeView_hits_the_node_painted_under_it() {
    var tree = new TreeView { Bounds = new(0, 0, 220, 120), RightToLeft = RightToLeft.Yes, RightToLeftLayout = true };
    tree.Nodes.Add("First");
    var second = tree.Nodes.Add("Second");
    var canvas = Realize(tree);
    var row = canvas.RaisePaint().TextRects.Single(t => t.Text == "Second").Bounds;

    canvas.RaiseMouseDown(row.Left + 2, row.Top + 2);
    canvas.RaiseMouseUp(row.Left + 2, row.Top + 2);

    Assert.That(tree.SelectedNode, Is.SameAs(second), "the pointer is mirrored into the tree's coordinates");
  }

  [Test]
  public void A_mirrored_control_reports_the_pointer_in_its_own_coordinates() {
    var tree = new TreeView { Bounds = new(0, 0, 220, 120), RightToLeft = RightToLeft.Yes, RightToLeftLayout = true };
    var canvas = Realize(tree);
    Point? seen = null;
    tree.MouseDown += (_, e) => seen = e.Location;

    canvas.RaiseMouseDown(200, 30);

    Assert.That(seen, Is.EqualTo(new Point(19, 30)), "220 - 1 - 200: the coordinates run from the right");
  }

  [Test]
  public void A_region_invalidated_in_mirrored_coordinates_reaches_the_canvas_mirrored() {
    var tree = new TreeView { Bounds = new(0, 0, 220, 120), RightToLeft = RightToLeft.Yes, RightToLeftLayout = true };
    var canvas = Realize(tree);
    canvas.InvalidatedRegions.Clear();

    tree.Invalidate(new Rectangle(0, 10, 50, 20));

    Assert.That(canvas.InvalidatedRegions, Does.Contain(new Rectangle(170, 10, 50, 20)));
  }

  [Test]
  public void A_tab_page_sits_beside_a_mirrored_side_strip() {
    var tabs = new TabControl { Bounds = new(0, 0, 300, 160), Alignment = TabAlignment.Left, RightToLeft = RightToLeft.Yes, RightToLeftLayout = true };
    var page = new TabPage("General");
    tabs.TabPages.Add(page);
    var form = new Form { ClientSize = new(400, 300) };
    form.Controls.Add(tabs);
    Show(form);
    var strip = page.Bounds.Left;   // the logical page starts right of the strip

    Assert.That(((HeadlessPeer)page.Peer!).Bounds.Right, Is.EqualTo(300 - strip), "mirrored across the full width the strip is painted in");
  }

  [Test]
  public void Changing_the_direction_or_the_layout_repaints_a_supporting_control() {
    var tree = new TreeView { Bounds = new(0, 0, 220, 120), RightToLeft = RightToLeft.Yes };
    var canvas = Realize(tree);
    var before = canvas.InvalidateCount;

    tree.RightToLeftLayout = true;

    Assert.That(canvas.InvalidateCount, Is.GreaterThan(before));
  }

  [Test]
  public void A_mirrored_paint_allocates_nothing_in_the_steady_state() {
    var tree = new TreeView { Bounds = new(0, 0, 220, 120), RightToLeft = RightToLeft.Yes, RightToLeftLayout = true };
    tree.Nodes.Add("Root").Nodes.Add("Child");
    var canvas = Realize(tree);
    var surface = new NullGraphics();
    canvas.RaisePaint(surface);
    canvas.RaisePaint(surface);

    var before = GC.GetAllocatedBytesForCurrentThread();
    for (var i = 0; i < 10; ++i)
      canvas.RaisePaint(surface);

    Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
  }

  [Test]
  public void RightToLeftLayout_adds_nothing_to_a_control_that_never_sets_it() {
    var before = GC.GetAllocatedBytesForCurrentThread();
    var tree = new TreeView { RightToLeftLayout = false };
    var cost = GC.GetAllocatedBytesForCurrentThread() - before;
    var baseline = GC.GetAllocatedBytesForCurrentThread();
    _ = new TreeView();
    var plain = GC.GetAllocatedBytesForCurrentThread() - baseline;

    Assert.Multiple(() => {
      Assert.That(tree.RightToLeftLayout, Is.False);
      Assert.That(cost, Is.EqualTo(plain), "the default is no stored value at all");
    });
  }

  // --- The mirror check ------------------------------------------------------------------------

  private static readonly Regex _box = new(@"(?<x>-?\d+),(?<y>-?\d+),(?<w>-?\d+),(?<h>-?\d+)", RegexOptions.CultureInvariant);
  private static readonly Regex _point = new(@"(?<x>-?\d+),(?<y>-?\d+)", RegexOptions.CultureInvariant);

  /// <summary>
  /// Paints both controls and asserts that every recorded operation of the mirrored one is the
  /// left-to-right operation reflected across the width: boxes as <c>width - right</c>, strokes through
  /// pixel columns as <c>width - 1 - x</c>, filled polygon corners as <c>width - x</c>, text in the
  /// reflected box with its alignment swapped.
  /// </summary>
  private static void AssertMirrored(Control leftToRight, Control mirrored) {
    var ltr = Realize(leftToRight).RaisePaint();
    var rtl = Realize(mirrored).RaisePaint();
    var width = leftToRight.Width;

    var expected = ltr.Operations.Select(o => Mirror(o, width)).ToList();
    var actual = rtl.Operations.Select(WithoutTextPosition).ToList();
    var expectedText = ltr.TextRects.Select(t => (t.Text, RtlLayout.Mirror(t.Bounds, width))).ToList();
    Assert.Multiple(() => {
      Assert.That(ltr.Operations, Is.Not.Empty);
      Assert.That(actual, Is.EqualTo(expected));
      Assert.That(rtl.TextRects, Is.EqualTo(expectedText), "text boxes are reflected");
    });
  }

  /// <summary>A text operation without its position, which <see cref="RecordingGraphics.TextRects"/> checks as a whole box.</summary>
  private static string WithoutTextPosition(string op)
      => op.StartsWith("text ", StringComparison.Ordinal) ? op[..op.LastIndexOf(" @", StringComparison.Ordinal)] : op;

  private static readonly Regex _line = new(@"^(?<x1>-?\d+),(?<y1>-?\d+)-(?<x2>-?\d+),(?<y2>-?\d+)", RegexOptions.CultureInvariant);

  private static string Mirror(string op, int width) {
    var space = op.IndexOf(' ');
    var kind = space < 0 ? op : op[..space];
    switch (kind) {
      case "fill" or "rect" or "fillellipse" or "ellipse" or "fillround" or "round" or "clip" or "part" or "image":
        return _box.Replace(op, m => Box(m, width), 1);
      case "line" when _line.IsMatch(op[(op.IndexOf(' ', space + 1) + 1)..]): {
        var colour = op.IndexOf(' ', space + 1);
        var m = _line.Match(op[(colour + 1)..]);
        int X(string g) => width - 1 - int.Parse(m.Groups[g].Value, CultureInfo.InvariantCulture);
        return $"{op[..(colour + 1)]}{X("x1")},{m.Groups["y1"].Value}-{X("x2")},{m.Groups["y2"].Value}{op[(colour + 1 + m.Length)..]}";
      }
      case "line" or "polyline" or "polygon" or "bezier":
        return MirrorPoints(op, space, width - 1);
      case "fillpolygon":
        return MirrorPoints(op, space, width);
      case "text": {
        var head = WithoutTextPosition(op);
        var alignmentStart = head.LastIndexOf(' ');
        var alignment = Enum.Parse<ContentAlignment>(head[(alignmentStart + 1)..]);
        return $"{head[..alignmentStart]} {RtlLayout.Mirror(alignment)}";
      }
      default:
        return op;
    }
  }

  private static string Box(Match m, int width) {
    var x = int.Parse(m.Groups["x"].Value, CultureInfo.InvariantCulture);
    var w = int.Parse(m.Groups["w"].Value, CultureInfo.InvariantCulture);
    return $"{width - x - w},{m.Groups["y"].Value},{w},{m.Groups["h"].Value}";
  }

  /// <summary>Reflects every <c>x,y</c> after the colour of a path or line operation as <paramref name="axis"/> - x.</summary>
  private static string MirrorPoints(string op, int space, int axis) {
    var colour = op.IndexOf(' ', space + 1);
    var tail = op[(colour + 1)..];
    var mirrored = _point.Replace(tail, m => $"{axis - int.Parse(m.Groups["x"].Value, CultureInfo.InvariantCulture)},{m.Groups["y"].Value}");
    return $"{op[..(colour + 1)]}{mirrored}";
  }
}
