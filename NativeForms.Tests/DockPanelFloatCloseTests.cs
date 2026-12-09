using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #60: closing a floating window hides its pane instead of moving it into the document well, and
/// <see cref="DockContent.Show"/> returns it to the place it was docked before it floated.
/// </summary>
[TestFixture]
[NonParallelizable]
internal sealed class DockPanelFloatCloseTests {
  private static DockContent Pane(string name) => new(name) { Name = name };

  /// <summary>Runs <paramref name="scenario"/> inside a running loop on a 600×400 panel, so float windows are real
  /// (headless) windows that can be shown and closed.</summary>
  private static void InLoop(DockPanel dock, Action scenario) {
    var backend = new HeadlessBackend();
    var form = new Form { Bounds = new(0, 0, 600, 400) };
    dock.Bounds = new(0, 0, 600, 400);
    form.Controls.Add(dock);
    Exception? failure = null;
    backend.RunAction = () => {
      try {
        scenario();
      } catch (Exception ex) {
        failure = ex;
      }
    };

    Application.Run(form, backend);
    if (failure is not null)
      throw new AssertionException("scenario failed: " + failure);
  }

  private static Form FloatWindowOf(DockContent pane) => (Form)pane.Parent!;

  // --- #60: closing a floating window --------------------------------------------------------------

  [Test]
  public void Given_a_floated_right_tool_when_its_window_is_closed_then_the_pane_is_hidden_not_moved_into_the_documents() {
    var dock = new DockPanel();
    var doc = Pane("doc");
    var tool = Pane("tool");
    InLoop(dock, () => {
      dock.AddDocument(doc);
      dock.Add(tool, DockState.Docked, DockEdge.Right);
      tool.Float();

      FloatWindowOf(tool).Close();

      Assert.Multiple(() => {
        Assert.That(tool.DockState, Is.EqualTo(DockState.Hidden));
        Assert.That(dock.GroupOf(tool), Is.Null, "in no tab group, the document well included");
        Assert.That(dock.FloatingWindowCount, Is.Zero);
        Assert.That(dock.Contents, Does.Contain(tool), "still owned, so it can be shown again");
        Assert.That(tool.Parent, Is.SameAs(dock));
        Assert.That(dock.IsContentShown(tool), Is.False);
        Assert.That(tool.DockEdge, Is.EqualTo(DockEdge.Right), "the edge it came from is kept");
      });
    });
  }

  [Test]
  public void Given_a_closed_float_window_when_the_pane_is_shown_again_then_it_returns_to_its_edge() {
    var dock = new DockPanel();
    var doc = Pane("doc");
    var tool = Pane("tool");
    var neighbour = Pane("neighbour");
    InLoop(dock, () => {
      dock.AddDocument(doc);
      dock.Add(tool, DockState.Docked, DockEdge.Right);
      dock.Add(neighbour, DockState.Docked, DockEdge.Right);
      tool.Float();
      FloatWindowOf(tool).Close();

      tool.Show();

      Assert.Multiple(() => {
        Assert.That(tool.DockState, Is.EqualTo(DockState.Docked));
        Assert.That(tool.DockEdge, Is.EqualTo(DockEdge.Right));
        Assert.That(dock.GroupOf(tool), Is.SameAs(dock.GroupOf(neighbour)), "back in the right-edge group");
        Assert.That(dock.ActiveContent, Is.SameAs(tool));
      });
    });
  }

  [Test]
  public void Given_a_floated_document_when_its_window_closes_and_it_is_shown_then_it_returns_to_the_document_well() {
    var dock = new DockPanel();
    var a = Pane("a");
    var b = Pane("b");
    InLoop(dock, () => {
      dock.AddDocument(a);
      dock.AddDocument(b);
      b.Float();
      FloatWindowOf(b).Close();

      b.Show();

      Assert.That(b.DockState, Is.EqualTo(DockState.Document));
      Assert.That(dock.GroupOf(b), Is.SameAs(dock.GroupOf(a)));
    });
  }

  [Test]
  public void Given_a_vetoing_pane_when_its_float_window_is_closed_then_the_window_stays_open() {
    var dock = new DockPanel();
    var tool = Pane("tool");
    tool.CloseRequested += (_, e) => e.Cancel = true;
    InLoop(dock, () => {
      dock.Add(tool, DockState.Docked, DockEdge.Right);
      tool.Float();
      var window = FloatWindowOf(tool);

      window.Close();

      Assert.Multiple(() => {
        Assert.That(tool.DockState, Is.EqualTo(DockState.Floating));
        Assert.That(tool.Parent, Is.SameAs(window));
        Assert.That(dock.FloatingWindowCount, Is.EqualTo(1));
      });
    });
  }

  [Test]
  public void Given_a_pane_that_disallows_closing_when_its_float_window_is_closed_then_it_keeps_floating() {
    var dock = new DockPanel();
    var tool = Pane("tool");
    tool.AllowClose = false;
    InLoop(dock, () => {
      dock.Add(tool, DockState.Docked, DockEdge.Right);
      tool.Float();

      FloatWindowOf(tool).Close();

      Assert.That(tool.DockState, Is.EqualTo(DockState.Floating));
    });
  }

  [Test]
  public void Hiding_a_float_window_is_not_a_close_so_the_pane_stays_and_ContentClosed_is_not_raised() {
    var dock = new DockPanel();
    var tool = Pane("tool");
    var closed = 0;
    dock.ContentClosed += (_, _) => ++closed;
    InLoop(dock, () => {
      dock.Add(tool, DockState.Docked, DockEdge.Left);
      tool.Float();

      FloatWindowOf(tool).Close();

      Assert.That(closed, Is.Zero);
      Assert.That(tool.DockPanel, Is.SameAs(dock));
    });
  }

  [Test]
  public void Redocking_a_floating_pane_programmatically_still_closes_its_window_without_hiding_it() {
    var dock = new DockPanel();
    var tool = Pane("tool");
    InLoop(dock, () => {
      dock.Add(tool, DockState.Docked, DockEdge.Bottom);
      tool.Float();

      tool.DockState = DockState.Docked;

      Assert.That(tool.DockState, Is.EqualTo(DockState.Docked));
      Assert.That(tool.DockEdge, Is.EqualTo(DockEdge.Bottom));
      Assert.That(dock.FloatingWindowCount, Is.Zero);
    });
  }

  // --- DockContent.Show ----------------------------------------------------------------------------

  [Test]
  public void Showing_a_pane_that_was_never_placed_puts_it_in_the_document_well() {
    var dock = new DockPanel();
    var pane = Pane("p");
    dock.Add(pane, DockState.Hidden);

    pane.Show();

    Assert.That(pane.DockState, Is.EqualTo(DockState.Document));
  }

  [Test]
  public void Showing_a_hidden_auto_hide_pane_returns_it_to_its_strip() {
    var dock = new DockPanel();
    var pane = Pane("p");
    dock.Add(pane, DockState.AutoHide, DockEdge.Bottom);
    pane.DockState = DockState.Hidden;

    pane.Show();

    Assert.That(pane.DockState, Is.EqualTo(DockState.AutoHide));
    Assert.That(pane.DockEdge, Is.EqualTo(DockEdge.Bottom));
  }

  [Test]
  public void Showing_a_visible_pane_activates_it_without_moving_it() {
    var dock = new DockPanel();
    var a = Pane("a");
    var b = Pane("b");
    dock.AddDocument(a);
    dock.AddDocument(b);

    a.Show();

    Assert.That(a.DockState, Is.EqualTo(DockState.Document));
    Assert.That(dock.ActiveContent, Is.SameAs(a));
    Assert.That(dock.GroupOf(a)!.Active, Is.SameAs(a));
  }

  [Test]
  public void Showing_an_unowned_pane_does_nothing() {
    var pane = Pane("p");

    Assert.DoesNotThrow(pane.Show);
    Assert.That(pane.DockState, Is.EqualTo(DockState.Hidden));
  }
}
