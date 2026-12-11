using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// Moving panes between the panel and floating windows with the mouse: a floating window dragged over the
/// panel raises the dock guides and docks where it is released on one (#59); a pane dragged out of the
/// panel tears off into a floating window (#58) that follows the rest of the drag, so the same drag can
/// drop it back onto the panel (#162).
/// </summary>
[TestFixture]
[NonParallelizable]
internal sealed class DockPanelFloatDragTests {
  private static DockContent Pane(string name) => new(name) { Name = name };

  private sealed record Scene(DockPanel Dock, HeadlessBackend Backend, HeadlessCanvasPeer Canvas);

  /// <summary>Runs <paramref name="scenario"/> inside a running loop: the panel fills a 600×400 form whose
  /// client origin sits at (1000, 500) on the fake screen.</summary>
  private static void InLoop(Action<Scene> scenario, params (DockContent Pane, DockState State, DockEdge Edge)[] panes) {
    var backend = new HeadlessBackend();
    var form = new Form { Bounds = new(1000, 500, 600, 400) };
    var dock = new DockPanel { Bounds = new(0, 0, 600, 400) };
    form.Controls.Add(dock);
    Exception? failure = null;
    backend.RunAction = () => {
      try {
        ((HeadlessWindowPeer)form.WindowPeer!).ScreenOrigin = new(1000, 500);
        foreach (var (pane, state, edge) in panes)
          dock.Add(pane, state, edge);
        scenario(new(dock, backend, (HeadlessCanvasPeer)dock.Peer!));
      } catch (Exception ex) {
        failure = ex;
      }
    };

    Application.Run(form, backend);
    if (failure is not null)
      throw new AssertionException("scenario failed: " + failure);
  }

  private static bool OverlayShown(DockPanel dock) => dock.Controls.OfType<DockDragOverlay>().Any();

  private static Point Center(Rectangle r) => new(r.X + (r.Width / 2), r.Y + (r.Height / 2));

  // --- #59: dock-back guides for a floating window ---------------------------------------------------

  /// <summary>The user grabs the float window's caption and drags it so the pointer ends at
  /// <paramref name="clientPoint"/> of the panel.</summary>
  private static (Form Window, HeadlessWindowPeer Peer) DragFloatWindowTo(Scene scene, DockContent floating, Point clientPoint) {
    var window = (Form)floating.Parent!;
    var peer = (HeadlessWindowPeer)window.WindowPeer!;
    peer.FireMoveSizeStarted();
    scene.Backend.CursorPosition = scene.Dock.PointToScreen(clientPoint);
    var b = window.Bounds;
    peer.FireBoundsChanged(new(scene.Backend.CursorPosition!.Value.X - 20, scene.Backend.CursorPosition.Value.Y - 10, b.Width, b.Height));
    return (window, peer);
  }

  [Test]
  public void Given_a_floating_pane_when_its_window_is_dragged_over_the_panel_then_the_guides_appear() {
    var doc = Pane("doc");
    var tool = Pane("tool");
    InLoop(scene => {
      tool.Float();

      DragFloatWindowTo(scene, tool, new(300, 200));

      Assert.That(OverlayShown(scene.Dock), Is.True);
    }, (doc, DockState.Document, DockEdge.Left), (tool, DockState.Docked, DockEdge.Right));
  }

  [Test]
  public void Given_the_guides_when_the_window_is_released_on_the_centre_guide_then_the_pane_docks_as_a_tab_there() {
    var doc = Pane("doc");
    var tool = Pane("tool");
    InLoop(scene => {
      tool.Float();
      var documents = scene.Dock.GroupOf(doc)!;

      var (_, peer) = DragFloatWindowTo(scene, tool, Center(documents.Bounds));
      peer.FireMoveSizeEnded();

      Assert.Multiple(() => {
        Assert.That(tool.DockState, Is.EqualTo(DockState.Document));
        Assert.That(scene.Dock.GroupOf(tool), Is.SameAs(scene.Dock.GroupOf(doc)));
        Assert.That(scene.Dock.FloatingWindowCount, Is.Zero);
        Assert.That(tool.Parent, Is.SameAs(scene.Dock));
        Assert.That(OverlayShown(scene.Dock), Is.False, "the overlay is torn down on the drop");
      });
    }, (doc, DockState.Document, DockEdge.Left), (tool, DockState.Docked, DockEdge.Right));
  }

  [Test]
  public void Released_on_the_panels_left_guide_the_pane_docks_to_the_left_edge() {
    var doc = Pane("doc");
    var tool = Pane("tool");
    InLoop(scene => {
      tool.Float();

      var (_, peer) = DragFloatWindowTo(scene, tool, new(DockPanel.PanelGuideInset + 4, 200));
      peer.FireMoveSizeEnded();

      Assert.That(tool.DockState, Is.EqualTo(DockState.Docked));
      Assert.That(tool.DockEdge, Is.EqualTo(DockEdge.Left));
    }, (doc, DockState.Document, DockEdge.Left), (tool, DockState.Docked, DockEdge.Right));
  }

  [Test]
  public void Released_over_the_panel_but_off_every_guide_the_window_just_moves() {
    var doc = Pane("doc");
    var tool = Pane("tool");
    InLoop(scene => {
      tool.Float();
      var documents = scene.Dock.GroupOf(doc)!;

      // Well inside the document area, away from the diamond in its middle and the panel-edge guides.
      var (window, peer) = DragFloatWindowTo(scene, tool, new(documents.Bounds.X + 80, documents.Bounds.Y + 60));
      peer.FireMoveSizeEnded();

      Assert.Multiple(() => {
        Assert.That(tool.DockState, Is.EqualTo(DockState.Floating));
        Assert.That(tool.Parent, Is.SameAs(window));
        Assert.That(OverlayShown(scene.Dock), Is.False);
      });
    }, (doc, DockState.Document, DockEdge.Left), (tool, DockState.Docked, DockEdge.Right));
  }

  [Test]
  public void Dragged_outside_the_panel_the_guides_go_away_and_the_release_docks_nothing() {
    var doc = Pane("doc");
    var tool = Pane("tool");
    InLoop(scene => {
      tool.Float();
      var (window, peer) = DragFloatWindowTo(scene, tool, new(300, 200));
      Assert.That(OverlayShown(scene.Dock), Is.True);

      scene.Backend.CursorPosition = scene.Dock.PointToScreen(new(-200, 200));
      peer.FireBoundsChanged(new(window.Left - 500, window.Top, window.Width, window.Height));
      Assert.That(OverlayShown(scene.Dock), Is.False);
      peer.FireMoveSizeEnded();

      Assert.That(tool.DockState, Is.EqualTo(DockState.Floating));
    }, (doc, DockState.Document, DockEdge.Left), (tool, DockState.Docked, DockEdge.Right));
  }

  [Test]
  public void Resizing_a_floating_window_over_the_panel_raises_no_guides() {
    var doc = Pane("doc");
    var tool = Pane("tool");
    InLoop(scene => {
      tool.Float();
      var window = (Form)tool.Parent!;
      var peer = (HeadlessWindowPeer)window.WindowPeer!;
      var documents = scene.Dock.GroupOf(doc)!;
      peer.FireMoveSizeStarted();
      scene.Backend.CursorPosition = scene.Dock.PointToScreen(Center(documents.Bounds));

      // Dragging the left border moves the window's left edge and changes its size.
      peer.FireBoundsChanged(new(window.Left - 30, window.Top, window.Width + 30, window.Height));
      peer.FireMoveSizeEnded();

      Assert.That(OverlayShown(scene.Dock), Is.False);
      Assert.That(tool.DockState, Is.EqualTo(DockState.Floating));
    }, (doc, DockState.Document, DockEdge.Left), (tool, DockState.Docked, DockEdge.Right));
  }

  [Test]
  public void Without_a_cursor_position_the_guides_stay_hidden() {
    var doc = Pane("doc");
    var tool = Pane("tool");
    InLoop(scene => {
      tool.Float();
      var window = (Form)tool.Parent!;
      var peer = (HeadlessWindowPeer)window.WindowPeer!;
      scene.Backend.CursorPosition = null;
      peer.FireMoveSizeStarted();
      peer.FireBoundsChanged(new(window.Left + 5, window.Top, window.Width, window.Height));
      peer.FireMoveSizeEnded();

      Assert.That(OverlayShown(scene.Dock), Is.False);
      Assert.That(tool.DockState, Is.EqualTo(DockState.Floating));
    }, (doc, DockState.Document, DockEdge.Left), (tool, DockState.Docked, DockEdge.Right));
  }

  // --- #58: tear-off -----------------------------------------------------------------------------

  /// <summary>Presses the caption of <paramref name="pane"/>'s group and drags to <paramref name="to"/>.</summary>
  private static void DragCaption(Scene scene, DockContent pane, Point to, bool release = true) {
    var caption = scene.Dock.GroupOf(pane)!.CaptionBounds;
    var from = new Point(caption.X + 10, caption.Y + (caption.Height / 2));
    scene.Canvas.RaiseMouseDown(from.X, from.Y);
    scene.Canvas.RaiseMouseMove(to.X, to.Y);
    if (release)
      scene.Canvas.RaiseMouseUp(to.X, to.Y);
  }

  [TestCase(-40, 200)]
  [TestCase(700, 200)]
  [TestCase(300, -1)]
  [TestCase(300, 400)]
  public void Given_a_docked_pane_when_its_caption_is_dropped_outside_the_panel_then_it_floats_at_the_drop_point(int x, int y) {
    var doc = Pane("doc");
    var tool = Pane("tool");
    InLoop(scene => {
      DragCaption(scene, tool, new(x, y));

      Assert.Multiple(() => {
        Assert.That(tool.DockState, Is.EqualTo(DockState.Floating));
        Assert.That(scene.Dock.FloatingWindowCount, Is.EqualTo(1));
        var window = (Form)tool.Parent!;
        var drop = scene.Dock.PointToScreen(new(x, y));
        Assert.That(window.Location, Is.EqualTo(new Point(drop.X - DockPanel.TearOffGrab.Width, drop.Y - DockPanel.TearOffGrab.Height)),
            "the window opens with its caption under the pointer");
        Assert.That(OverlayShown(scene.Dock), Is.False);
      });
    }, (doc, DockState.Document, DockEdge.Left), (tool, DockState.Docked, DockEdge.Right));
  }

  [Test]
  public void A_document_tab_dragged_out_tears_off_too() {
    var a = Pane("a");
    var b = Pane("b");
    InLoop(scene => {
      var tab = scene.Dock.TabBounds(a)!.Value;
      scene.Canvas.RaiseMouseDown(tab.X + 4, tab.Y + (tab.Height / 2));
      scene.Canvas.RaiseMouseMove(-50, -50);
      scene.Canvas.RaiseMouseUp(-50, -50);

      Assert.That(a.DockState, Is.EqualTo(DockState.Floating));
      Assert.That(b.DockState, Is.EqualTo(DockState.Document));
    }, (a, DockState.Document, DockEdge.Left), (b, DockState.Document, DockEdge.Left));
  }

  [Test]
  public void A_pane_that_may_not_float_is_not_torn_off() {
    var doc = Pane("doc");
    var tool = Pane("tool");
    tool.AllowFloat = false;
    InLoop(scene => {
      DragCaption(scene, tool, new(-40, 200));

      Assert.That(tool.DockState, Is.EqualTo(DockState.Docked));
      Assert.That(tool.DockEdge, Is.EqualTo(DockEdge.Right));
      Assert.That(scene.Dock.FloatingWindowCount, Is.Zero);
    }, (doc, DockState.Document, DockEdge.Left), (tool, DockState.Docked, DockEdge.Right));
  }

  [Test]
  public void Escape_while_outside_the_panel_cancels_the_tear_off() {
    var doc = Pane("doc");
    var tool = Pane("tool");
    InLoop(scene => {
      DragCaption(scene, tool, new(-40, 200), release: false);
      scene.Canvas.RaiseKeyDown(Keys.Escape);
      scene.Canvas.RaiseMouseUp(-40, 200);

      Assert.That(tool.DockState, Is.EqualTo(DockState.Docked));
      Assert.That(scene.Dock.FloatingWindowCount, Is.Zero);
    }, (doc, DockState.Document, DockEdge.Left), (tool, DockState.Docked, DockEdge.Right));
  }

  [Test]
  public void Dragging_out_and_back_in_docks_by_the_guides_as_before() {
    var doc = Pane("doc");
    var tool = Pane("tool");
    InLoop(scene => {
      DragCaption(scene, tool, new(-40, 200), release: false);
      scene.Canvas.RaiseMouseMove(600 - 5, 200); // back in, on the right panel-edge band
      scene.Canvas.RaiseMouseUp(600 - 5, 200);

      Assert.That(tool.DockState, Is.EqualTo(DockState.Docked));
      Assert.That(scene.Dock.FloatingWindowCount, Is.Zero);
    }, (doc, DockState.Document, DockEdge.Left), (tool, DockState.Docked, DockEdge.Right));
  }

  // --- #162: the torn-off window follows the drag ------------------------------------------------

  private static Point FloatLocationAt(Scene scene, Point clientPoint) {
    var screen = scene.Dock.PointToScreen(clientPoint);
    return new(screen.X - DockPanel.TearOffGrab.Width, screen.Y - DockPanel.TearOffGrab.Height);
  }

  [Test]
  public void Given_a_caption_drag_when_it_leaves_the_panel_then_the_pane_floats_at_once_under_the_pointer_and_the_drag_goes_on() {
    var doc = Pane("doc");
    var tool = Pane("tool");
    InLoop(scene => {
      DragCaption(scene, tool, new(-40, 200), release: false);

      Assert.Multiple(() => {
        Assert.That(tool.DockState, Is.EqualTo(DockState.Floating));
        Assert.That(scene.Dock.FloatingWindowCount, Is.EqualTo(1));
        Assert.That(((Form)tool.Parent!).Location, Is.EqualTo(FloatLocationAt(scene, new(-40, 200))));
        Assert.That(OverlayShown(scene.Dock), Is.True, "the button is still held");
      });
    }, (doc, DockState.Document, DockEdge.Left), (tool, DockState.Docked, DockEdge.Right));
  }

  [Test]
  public void Given_a_torn_off_pane_when_the_drag_moves_on_then_its_window_follows_the_pointer() {
    var doc = Pane("doc");
    var tool = Pane("tool");
    InLoop(scene => {
      DragCaption(scene, tool, new(-40, 200), release: false);
      var window = (Form)tool.Parent!;

      scene.Canvas.RaiseMouseMove(-120, 260);
      var first = window.Location;
      scene.Canvas.RaiseMouseMove(300, 450);

      Assert.Multiple(() => {
        Assert.That(first, Is.EqualTo(FloatLocationAt(scene, new(-120, 260))));
        Assert.That(window.Location, Is.EqualTo(FloatLocationAt(scene, new(300, 450))));
        Assert.That(scene.Dock.FloatingWindowCount, Is.EqualTo(1), "one window, carried, not one per move");
      });
    }, (doc, DockState.Document, DockEdge.Left), (tool, DockState.Docked, DockEdge.Right));
  }

  [Test]
  public void Given_a_torn_off_pane_when_the_same_drag_ends_over_the_document_well_centre_then_it_docks_there() {
    var doc = Pane("doc");
    var tool = Pane("tool");
    InLoop(scene => {
      DragCaption(scene, tool, new(-40, 200), release: false);
      var window = (Form)tool.Parent!;
      var centre = Center(scene.Dock.GroupOf(doc)!.Bounds);

      scene.Canvas.RaiseMouseMove(centre.X, centre.Y);
      Assert.That(window.Location, Is.EqualTo(FloatLocationAt(scene, centre)), "it follows over the panel too");
      scene.Canvas.RaiseMouseUp(centre.X, centre.Y);

      Assert.Multiple(() => {
        Assert.That(tool.DockState, Is.EqualTo(DockState.Document));
        Assert.That(scene.Dock.GroupOf(tool), Is.SameAs(scene.Dock.GroupOf(doc)));
        Assert.That(scene.Dock.FloatingWindowCount, Is.Zero);
        Assert.That(OverlayShown(scene.Dock), Is.False);
      });
    }, (doc, DockState.Document, DockEdge.Left), (tool, DockState.Docked, DockEdge.Right));
  }

  [Test]
  public void Given_a_torn_off_pane_when_the_drag_ends_outside_then_it_stays_floating_where_it_was_released() {
    var doc = Pane("doc");
    var tool = Pane("tool");
    InLoop(scene => {
      DragCaption(scene, tool, new(-40, 200), release: false);
      var window = (Form)tool.Parent!;
      scene.Canvas.RaiseMouseMove(-200, -60);
      scene.Canvas.RaiseMouseUp(-200, -60);

      Assert.Multiple(() => {
        Assert.That(tool.DockState, Is.EqualTo(DockState.Floating));
        Assert.That(tool.Parent, Is.SameAs(window), "the window that was carried is the one left floating");
        Assert.That(window.Location, Is.EqualTo(FloatLocationAt(scene, new(-200, -60))));
        Assert.That(OverlayShown(scene.Dock), Is.False);
      });

      // The drag is over: a later move of the panel's pointer no longer moves the window.
      scene.Canvas.RaiseMouseMove(-10, -10);
      Assert.That(window.Location, Is.EqualTo(FloatLocationAt(scene, new(-200, -60))));
    }, (doc, DockState.Document, DockEdge.Left), (tool, DockState.Docked, DockEdge.Right));
  }

  [Test]
  public void Given_a_torn_off_document_when_escape_is_pressed_then_it_returns_to_the_document_well() {
    var a = Pane("a");
    var b = Pane("b");
    InLoop(scene => {
      var tab = scene.Dock.TabBounds(a)!.Value;
      scene.Canvas.RaiseMouseDown(tab.X + 4, tab.Y + (tab.Height / 2));
      scene.Canvas.RaiseMouseMove(-50, -50);
      Assert.That(a.DockState, Is.EqualTo(DockState.Floating));

      scene.Canvas.RaiseKeyDown(Keys.Escape);
      scene.Canvas.RaiseMouseUp(-50, -50);

      Assert.Multiple(() => {
        Assert.That(a.DockState, Is.EqualTo(DockState.Document));
        Assert.That(scene.Dock.GroupOf(a), Is.SameAs(scene.Dock.GroupOf(b)));
        Assert.That(scene.Dock.FloatingWindowCount, Is.Zero);
        Assert.That(OverlayShown(scene.Dock), Is.False);
      });
    }, (a, DockState.Document, DockEdge.Left), (b, DockState.Document, DockEdge.Left));
  }

  [Test]
  public void Given_a_torn_off_pane_when_its_own_window_reports_a_move_size_gesture_then_the_panel_drag_is_not_disturbed() {
    var doc = Pane("doc");
    var tool = Pane("tool");
    InLoop(scene => {
      DragCaption(scene, tool, new(-40, 200), release: false);
      var window = (Form)tool.Parent!;
      var peer = (HeadlessWindowPeer)window.WindowPeer!;
      var centre = Center(scene.Dock.GroupOf(doc)!.Bounds);

      // A backend that mistakes the carry's programmatic moves for the user's (the GTK heuristic's grace
      // can run out) must not let the float-window path finish the panel's drag.
      peer.FireMoveSizeStarted();
      scene.Backend.CursorPosition = scene.Dock.PointToScreen(centre);
      peer.FireBoundsChanged(window.Bounds with { X = window.Left + 5 });
      peer.FireMoveSizeEnded();

      Assert.Multiple(() => {
        Assert.That(tool.DockState, Is.EqualTo(DockState.Floating));
        Assert.That(OverlayShown(scene.Dock), Is.True);
      });

      scene.Canvas.RaiseMouseMove(centre.X, centre.Y);
      scene.Canvas.RaiseMouseUp(centre.X, centre.Y);
      Assert.That(tool.DockState, Is.EqualTo(DockState.Document));
    }, (doc, DockState.Document, DockEdge.Left), (tool, DockState.Docked, DockEdge.Right));
  }

  [Test]
  public void Just_inside_the_panel_edge_is_still_a_dock_not_a_tear_off() {
    var doc = Pane("doc");
    var tool = Pane("tool");
    InLoop(scene => {
      DragCaption(scene, tool, new(0, 200));

      Assert.That(tool.DockState, Is.EqualTo(DockState.Docked));
      Assert.That(tool.DockEdge, Is.EqualTo(DockEdge.Left));
    }, (doc, DockState.Document, DockEdge.Left), (tool, DockState.Docked, DockEdge.Right));
  }
}
