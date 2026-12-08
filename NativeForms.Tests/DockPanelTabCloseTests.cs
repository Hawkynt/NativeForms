using System.Drawing;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #140: document tabs close with the mouse — a × on the active and the hovered tab, a middle click
/// anywhere on a tab — through one vetoable pipeline every close path shares, and the tab geometry is
/// public so a host never reproduces it.
/// </summary>
[TestFixture]
internal sealed class DockPanelTabCloseTests {
  private static DockContent Pane(string name) => new(name) { Name = name };

  /// <summary>A 600×400 panel holding the given documents; the last one added is active.</summary>
  private static (DockPanel Dock, HeadlessCanvasPeer Canvas) Documents(params DockContent[] documents) {
    var backend = new HeadlessBackend();
    var form = new Form { Bounds = new(0, 0, 600, 400) };
    var dock = new DockPanel { Bounds = new(0, 0, 600, 400), ShowDocumentCaption = false };
    form.Controls.Add(dock);
    Application.Run(form, backend);
    foreach (var document in documents)
      dock.AddDocument(document);
    return (dock, (HeadlessCanvasPeer)dock.Peer!);
  }

  private static Point Center(Rectangle r) => new(r.X + (r.Width / 2), r.Y + (r.Height / 2));

  /// <summary>A point on the tab's label, clear of its ×.</summary>
  private static Point Label(Rectangle tab) => new(tab.X + 4, tab.Y + (tab.Height / 2));

  private static List<string> PaintedParts(HeadlessCanvasPeer canvas) {
    var g = new RecordingGraphics { AcceptsThemeParts = true, Surface = new(0, 0, 600, 400) };
    canvas.RaisePaint(g);
    return g.Operations.Where(o => o.StartsWith("part TabCloseButton", StringComparison.Ordinal)).ToList();
  }

  private static string At(Rectangle r) => $"{r.X},{r.Y},{r.Width},{r.Height}";

  // --- 1: the glyph ----------------------------------------------------------------------------

  [Test]
  public void Given_two_closable_documents_the_active_tab_alone_shows_a_close_glyph() {
    var a = Pane("A");
    var b = Pane("B");
    var (dock, canvas) = Documents(a, b);

    var parts = PaintedParts(canvas);

    Assert.Multiple(() => {
      Assert.That(parts, Has.Count.EqualTo(1));
      Assert.That(parts[0], Does.EndWith(At(dock.TabCloseBounds(b))));
      Assert.That(dock.TabBounds(b)!.Value.Contains(dock.TabCloseBounds(b)), Is.True, "the × sits inside its tab");
    });
  }

  [Test]
  public void Hovering_an_inactive_tab_shows_its_close_glyph_too() {
    var a = Pane("A");
    var b = Pane("B");
    var (dock, canvas) = Documents(a, b);

    var label = Label(dock.TabBounds(a)!.Value);
    canvas.RaiseMouseMove(label.X, label.Y);
    var parts = PaintedParts(canvas);

    Assert.That(parts, Has.Some.EndsWith(At(dock.TabCloseBounds(a))));
  }

  [Test]
  public void Hovering_the_close_glyph_itself_paints_it_hot() {
    var a = Pane("A");
    var b = Pane("B");
    var (dock, canvas) = Documents(a, b);

    var x = Center(dock.TabCloseBounds(b));
    canvas.RaiseMouseMove(x.X, x.Y);
    var parts = PaintedParts(canvas);

    Assert.That(parts, Is.EqualTo(new[] { $"part TabCloseButton Hot {At(dock.TabCloseBounds(b))}" }));
  }

  [Test]
  public void Without_a_platform_part_the_close_glyph_is_drawn_as_a_cross_in_the_theme_text_colour() {
    var a = Pane("A");
    var b = Pane("B");
    var (dock, canvas) = Documents(a, b);

    var g = canvas.RaisePaint(); // a recorder that accepts no theme parts
    var box = dock.TabCloseBounds(b);
    var linesInBox = g.Operations.Count(o => o.StartsWith("line", StringComparison.Ordinal)
        && LineInside(o, box));

    Assert.That(linesInBox, Is.EqualTo(2), "two diagonals");
  }

  private static bool LineInside(string op, Rectangle box) {
    // "line #AARRGGBB x1,y1-x2,y2"
    var coords = op.Split(' ')[2].Split('-');
    var p1 = coords[0].Split(',').Select(int.Parse).ToArray();
    var p2 = coords[1].Split(',').Select(int.Parse).ToArray();
    return box.Contains(p1[0], p1[1]) && box.Contains(Math.Min(p2[0], box.Right - 1), Math.Min(p2[1], box.Bottom - 1))
        && p2[0] <= box.Right && p2[1] <= box.Bottom;
  }

  // --- 2: AllowClose ---------------------------------------------------------------------------

  [Test]
  public void Given_AllowClose_false_no_glyph_is_drawn_and_a_middle_click_does_nothing() {
    var a = Pane("A");
    var b = new DockContent("B") { AllowClose = false };
    var (dock, canvas) = Documents(a, b);

    var parts = PaintedParts(canvas);
    var label = Label(dock.TabBounds(b)!.Value);
    canvas.RaiseMouseDown(label.X, label.Y, MouseButtons.Middle);

    Assert.Multiple(() => {
      Assert.That(parts, Is.Empty);
      Assert.That(dock.TabCloseBounds(b), Is.EqualTo(Rectangle.Empty));
      Assert.That(dock.Contents, Does.Contain(b));
    });
  }

  [Test]
  public void Close_returns_false_and_keeps_a_pane_that_does_not_allow_closing() {
    var b = new DockContent("B") { AllowClose = false };
    var (dock, _) = Documents(Pane("A"), b);

    Assert.Multiple(() => {
      Assert.That(dock.Close(b), Is.False);
      Assert.That(dock.Contents, Does.Contain(b));
    });
  }

  // --- 3/4: clicking the × and the veto --------------------------------------------------------

  [Test]
  public void Clicking_the_close_glyph_closes_the_tab_raising_closing_and_closed_once() {
    var a = Pane("A");
    var b = Pane("B");
    var (dock, canvas) = Documents(a, b);
    var closing = new List<DockContent>();
    var closed = new List<DockContent>();
    dock.ContentClosing += (_, e) => closing.Add(e.Content);
    dock.ContentClosed += (_, e) => closed.Add(e.Content);

    var x = Center(dock.TabCloseBounds(b));
    canvas.RaiseMouseDown(x.X, x.Y);
    canvas.RaiseMouseUp(x.X, x.Y);

    Assert.Multiple(() => {
      Assert.That(dock.Contents, Is.EqualTo(new[] { a }));
      Assert.That(closing, Is.EqualTo(new[] { b }));
      Assert.That(closed, Is.EqualTo(new[] { b }));
      Assert.That(dock.ActiveContent, Is.SameAs(a));
    });
  }

  [Test]
  public void Clicking_a_tab_label_activates_it_and_does_not_close_it() {
    var a = Pane("A");
    var b = Pane("B");
    var (dock, canvas) = Documents(a, b);

    var label = Label(dock.TabBounds(a)!.Value);
    canvas.RaiseMouseDown(label.X, label.Y);
    canvas.RaiseMouseUp(label.X, label.Y);

    Assert.Multiple(() => {
      Assert.That(dock.Contents, Has.Count.EqualTo(2));
      Assert.That(dock.ActiveContent, Is.SameAs(a));
    });
  }

  [Test]
  public void A_cancelled_ContentClosing_keeps_the_tab_and_raises_no_ContentClosed() {
    var a = Pane("A");
    var b = Pane("B");
    var (dock, canvas) = Documents(a, b);
    var closed = 0;
    dock.ContentClosing += (_, e) => e.Cancel = true;
    dock.ContentClosed += (_, _) => ++closed;

    var x = Center(dock.TabCloseBounds(b));
    canvas.RaiseMouseDown(x.X, x.Y);

    Assert.Multiple(() => {
      Assert.That(dock.Contents, Has.Count.EqualTo(2));
      Assert.That(closed, Is.Zero);
      Assert.That(dock.Close(b), Is.False, "the API reports the veto");
    });
  }

  [Test]
  public void The_panes_own_CloseRequested_veto_also_stops_the_close_before_ContentClosing() {
    var b = Pane("B");
    var (dock, _) = Documents(Pane("A"), b);
    var closing = 0;
    b.CloseRequested += (_, e) => e.Cancel = true;
    dock.ContentClosing += (_, _) => ++closing;

    Assert.Multiple(() => {
      Assert.That(dock.Close(b), Is.False);
      Assert.That(closing, Is.Zero);
    });
  }

  // --- 5: middle click -------------------------------------------------------------------------

  [Test]
  public void A_middle_click_on_a_tab_label_closes_that_tab() {
    var a = Pane("A");
    var b = Pane("B");
    var (dock, canvas) = Documents(a, b);

    var label = Label(dock.TabBounds(a)!.Value);
    canvas.RaiseMouseDown(label.X, label.Y, MouseButtons.Middle);

    Assert.That(dock.Contents, Is.EqualTo(new[] { b }));
  }

  [Test]
  public void A_middle_click_off_every_tab_closes_nothing() {
    var (dock, canvas) = Documents(Pane("A"), Pane("B"));

    canvas.RaiseMouseDown(300, 100, MouseButtons.Middle); // inside the document body

    Assert.That(dock.Contents, Has.Count.EqualTo(2));
  }

  // --- every path raises the events ------------------------------------------------------------

  [Test]
  public void The_API_and_the_panes_own_Close_raise_the_same_events() {
    var a = Pane("A");
    var b = Pane("B");
    var (dock, _) = Documents(a, b, Pane("C"));
    var closed = new List<DockContent>();
    dock.ContentClosed += (_, e) => closed.Add(e.Content);

    var byPanel = dock.Close(a);
    b.Close();

    Assert.Multiple(() => {
      Assert.That(byPanel, Is.True);
      Assert.That(closed, Is.EqualTo(new[] { a, b }));
    });
  }

  [Test]
  public void The_caption_close_button_raises_the_events() {
    var backend = new HeadlessBackend();
    var form = new Form { Bounds = new(0, 0, 600, 400) };
    var dock = new DockPanel { Bounds = new(0, 0, 600, 400) };
    form.Controls.Add(dock);
    Application.Run(form, backend);
    var tool = Pane("tool");
    dock.Add(tool, DockState.Docked, DockEdge.Left);
    var canvas = (HeadlessCanvasPeer)dock.Peer!;
    var closed = 0;
    dock.ContentClosed += (_, _) => ++closed;

    var caption = tool.Bounds; // the caption bar sits directly above the pane body
    var rowHeight = dock.Theme.RowHeight;
    canvas.RaiseMouseDown(caption.Right - (rowHeight / 2), caption.Y - (rowHeight / 2));

    Assert.Multiple(() => {
      Assert.That(closed, Is.EqualTo(1));
      Assert.That(dock.Contents, Does.Not.Contain(tool));
    });
  }

  [Test]
  public void Ctrl_F4_closes_the_active_document() {
    var a = Pane("A");
    var b = Pane("B");
    var (dock, canvas) = Documents(a, b);

    canvas.RaiseKeyDown(Keys.F4, KeyModifiers.Control);

    Assert.That(dock.Contents, Is.EqualTo(new[] { a }));
  }

  // --- 6: geometry -----------------------------------------------------------------------------

  [Test]
  public void TabAt_finds_each_tab_and_nothing_off_the_strip() {
    var a = Pane("A");
    var b = Pane("B");
    var (dock, _) = Documents(a, b);

    Assert.Multiple(() => {
      Assert.That(dock.TabAt(Center(dock.TabBounds(a)!.Value)), Is.SameAs(a));
      Assert.That(dock.TabAt(Center(dock.TabBounds(b)!.Value)), Is.SameAs(b));
      Assert.That(dock.TabAt(new Point(300, 100)), Is.Null, "the document body");
      Assert.That(dock.TabAt(new Point(599, 399)), Is.Null, "the strip past the last tab");
      Assert.That(dock.TabAt(new Point(-1, -1)), Is.Null, "outside the panel");
    });
  }

  [Test]
  public void TabBounds_is_null_for_a_pane_that_has_no_tab() {
    var a = Pane("A");
    var (dock, _) = Documents(a); // a lone document shows no strip
    var stranger = Pane("elsewhere");

    Assert.Multiple(() => {
      Assert.That(dock.TabBounds(a), Is.Null);
      Assert.That(dock.TabBounds(stranger), Is.Null);
      Assert.That(dock.TabCloseBounds(stranger), Is.EqualTo(Rectangle.Empty));
    });
  }

  [Test]
  public void Tab_bounds_are_adjacent_cells_along_the_strip() {
    var a = Pane("A");
    var b = Pane("B");
    var (dock, _) = Documents(a, b);

    var first = dock.TabBounds(a)!.Value;
    var second = dock.TabBounds(b)!.Value;

    Assert.Multiple(() => {
      Assert.That(second.X, Is.EqualTo(first.Right));
      Assert.That(second.Y, Is.EqualTo(first.Y));
      Assert.That(first.Bottom, Is.EqualTo(400), "the strip sits on the bottom edge by default");
    });
  }

  // --- 7: closing the last ---------------------------------------------------------------------

  [Test]
  public void Closing_every_document_leaves_an_empty_well_and_nothing_throws() {
    var a = Pane("A");
    var b = Pane("B");
    var (dock, canvas) = Documents(a, b);

    var x = Center(dock.TabCloseBounds(b));
    canvas.RaiseMouseDown(x.X, x.Y);
    var closedLast = dock.Close(a);

    Assert.Multiple(() => {
      Assert.That(closedLast, Is.True);
      Assert.That(dock.Contents, Is.Empty);
      Assert.That(dock.ActiveContent, Is.Null);
      Assert.DoesNotThrow(() => canvas.RaisePaint());
      Assert.DoesNotThrow(() => canvas.RaiseMouseDown(300, 395, MouseButtons.Middle));
      Assert.That(dock.Close(a), Is.False, "a closed pane is no longer the panel's to close");
    });
  }
}
