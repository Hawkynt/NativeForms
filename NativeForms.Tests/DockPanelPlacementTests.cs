using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #61: <see cref="DockPanel.DockToEdge"/> joins the group already on that edge, also after
/// <see cref="DockPanel.LoadLayout"/>, and panes dock beside or as a tab of another pane through public API.
/// </summary>
[TestFixture]
[NonParallelizable]
internal sealed class DockPanelPlacementTests {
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

  // --- #61: DockToEdge after LoadLayout ------------------------------------------------------------

  private static (DockPanel Dock, Dictionary<string, DockContent> Map) LoadedVsLayout() {
    // left | (documents over bottom) | right — the classic shell, saved and loaded into a fresh panel.
    var source = new DockPanel();
    source.AddDocument(Pane("doc"));
    source.Add(Pane("bottom"), DockState.Docked, DockEdge.Bottom);
    source.Add(Pane("left"), DockState.Docked, DockEdge.Left);
    source.Add(Pane("right"), DockState.Docked, DockEdge.Right);
    var layout = source.SaveLayout();

    var dock = new DockPanel();
    var map = new Dictionary<string, DockContent> {
      ["doc"] = Pane("doc"), ["bottom"] = Pane("bottom"), ["left"] = Pane("left"), ["right"] = Pane("right"),
    };
    dock.LoadLayout(layout, key => map.GetValueOrDefault(key));
    return (dock, map);
  }

  [TestCase(DockEdge.Left, "left")]
  [TestCase(DockEdge.Right, "right")]
  [TestCase(DockEdge.Bottom, "bottom")]
  public void Given_a_loaded_layout_when_docking_to_an_edge_then_the_pane_joins_that_edges_group(DockEdge edge, string existing) {
    var (dock, map) = LoadedVsLayout();
    var before = dock.SaveLayout();
    var fresh = Pane("fresh");

    dock.DockToEdge(fresh, edge);

    Assert.Multiple(() => {
      Assert.That(dock.GroupOf(fresh), Is.SameAs(dock.GroupOf(map[existing])), "a tab in the existing group");
      Assert.That(dock.GroupOf(fresh)!.Contents, Has.Count.EqualTo(2));
      Assert.That(CountSplits(dock.SaveLayout()), Is.EqualTo(CountSplits(before)), "no new split around the whole layout");
      Assert.That(fresh.DockEdge, Is.EqualTo(edge));
    });
  }

  [Test]
  public void Given_a_loaded_layout_with_no_group_on_an_edge_when_docking_there_then_a_new_edge_split_is_made() {
    var (dock, _) = LoadedVsLayout();
    var before = CountSplits(dock.SaveLayout());
    var fresh = Pane("fresh");

    dock.DockToEdge(fresh, DockEdge.Top);

    Assert.That(CountSplits(dock.SaveLayout()), Is.EqualTo(before + 1));
    Assert.That(dock.GroupOf(fresh)!.Contents, Has.Count.EqualTo(1));
  }

  [Test]
  public void Loading_a_layout_derives_each_docked_panes_edge_from_where_its_group_sits() {
    var (_, map) = LoadedVsLayout();

    Assert.Multiple(() => {
      Assert.That(map["left"].DockEdge, Is.EqualTo(DockEdge.Left));
      Assert.That(map["right"].DockEdge, Is.EqualTo(DockEdge.Right));
      Assert.That(map["bottom"].DockEdge, Is.EqualTo(DockEdge.Bottom));
    });
  }

  [Test]
  public void A_lone_tool_group_is_no_edge_group_so_docking_to_an_edge_splits_it() {
    var source = new DockPanel();
    source.Add(Pane("only"), DockState.Docked, DockEdge.Left);
    var layout = source.SaveLayout();
    var dock = new DockPanel();
    var only = Pane("only");
    dock.LoadLayout(layout, key => key == "only" ? only : null);
    var fresh = Pane("fresh");

    dock.DockToEdge(fresh, DockEdge.Right);

    Assert.That(dock.GroupOf(fresh), Is.Not.SameAs(dock.GroupOf(only)));
  }

  [Test]
  public void A_pane_dragged_beside_the_documents_is_found_as_that_edges_group() {
    var dock = new DockPanel();
    var doc = Pane("doc");
    var beside = Pane("beside");
    dock.AddDocument(doc);
    dock.DockBeside(beside, doc, DockEdge.Right);
    var fresh = Pane("fresh");

    dock.DockToEdge(fresh, DockEdge.Right);

    Assert.That(dock.GroupOf(fresh), Is.SameAs(dock.GroupOf(beside)));
  }

  private static int CountSplits(string layout) => layout.Count(c => c == 'S');

  // --- #61: relative docking ------------------------------------------------------------------------

  [TestCase(DockEdge.Left, Orientation.Vertical, true)]
  [TestCase(DockEdge.Right, Orientation.Vertical, false)]
  [TestCase(DockEdge.Top, Orientation.Horizontal, true)]
  [TestCase(DockEdge.Bottom, Orientation.Horizontal, false)]
  public void DockBeside_splits_the_targets_group_on_that_side(DockEdge side, Orientation orientation, bool first) {
    var dock = new DockPanel();
    var target = Pane("target");
    var pane = Pane("pane");
    dock.Add(target, DockState.Docked, DockEdge.Right);
    dock.AddDocument(Pane("doc"));

    dock.DockBeside(pane, target, side);

    var targetGroup = dock.GroupOf(target)!;
    var paneGroup = dock.GroupOf(pane)!;
    Assert.That(paneGroup, Is.Not.SameAs(targetGroup));
    dock.Bounds = new(0, 0, 600, 400);
    Realize(dock);
    Assert.Multiple(() => {
      Assert.That(pane.DockState, Is.EqualTo(DockState.Docked));
      Assert.That(dock.ActiveContent, Is.SameAs(pane));
      var p = paneGroup.Bounds;
      var t = targetGroup.Bounds;
      if (orientation == Orientation.Vertical)
        Assert.That(first ? p.Right <= t.Left : p.Left >= t.Right, Is.True, $"pane {p} vs target {t}");
      else
        Assert.That(first ? p.Bottom <= t.Top : p.Top >= t.Bottom, Is.True, $"pane {p} vs target {t}");
    });
  }

  private static void Realize(DockPanel dock) {
    var form = new Form { Bounds = new(0, 0, 600, 400) };
    form.Controls.Add(dock);
    Application.Run(form, new HeadlessBackend());
  }

  [Test]
  public void DockAsTab_joins_the_targets_group_and_takes_its_state() {
    var dock = new DockPanel();
    var target = Pane("target");
    var pane = Pane("pane");
    dock.Add(target, DockState.Docked, DockEdge.Bottom);

    dock.DockAsTab(pane, target);

    Assert.Multiple(() => {
      Assert.That(dock.GroupOf(pane), Is.SameAs(dock.GroupOf(target)));
      Assert.That(pane.DockState, Is.EqualTo(DockState.Docked));
      Assert.That(pane.DockEdge, Is.EqualTo(DockEdge.Bottom));
      Assert.That(dock.ActiveContent, Is.SameAs(pane));
    });
  }

  [Test]
  public void DockAsTab_of_a_document_makes_a_document() {
    var dock = new DockPanel();
    var doc = Pane("doc");
    var tool = Pane("tool");
    dock.AddDocument(doc);
    dock.Add(tool, DockState.Docked, DockEdge.Left);

    dock.DockAsTab(tool, doc);

    Assert.That(tool.DockState, Is.EqualTo(DockState.Document));
    Assert.That(dock.GroupOf(tool), Is.SameAs(dock.GroupOf(doc)));
  }

  [Test]
  public void Relative_docking_moves_a_pane_out_of_its_old_place_floating_included() {
    var dock = new DockPanel();
    var target = Pane("target");
    var pane = Pane("pane");
    InLoop(dock, () => {
      dock.Add(target, DockState.Docked, DockEdge.Left);
      dock.Add(pane, DockState.Docked, DockEdge.Right);
      pane.Float();

      dock.DockBeside(pane, target, DockEdge.Bottom);

      Assert.That(dock.FloatingWindowCount, Is.Zero);
      Assert.That(pane.Parent, Is.SameAs(dock));
      Assert.That(pane.DockState, Is.EqualTo(DockState.Docked));
    });
  }

  [Test]
  public void A_pane_tabbed_with_its_target_can_be_split_beside_it() {
    var dock = new DockPanel();
    var target = Pane("target");
    var pane = Pane("pane");
    dock.Add(target, DockState.Docked, DockEdge.Left);
    dock.Add(pane, DockState.Docked, DockEdge.Left);
    Assert.That(dock.GroupOf(pane), Is.SameAs(dock.GroupOf(target)));

    dock.DockBeside(pane, target, DockEdge.Bottom);

    Assert.That(dock.GroupOf(pane), Is.Not.SameAs(dock.GroupOf(target)));
    Assert.That(dock.GroupOf(target)!.Contents, Has.Count.EqualTo(1));
  }

  [Test]
  public void Relative_docking_adopts_an_unowned_pane() {
    var dock = new DockPanel();
    var target = Pane("target");
    var pane = Pane("pane");
    dock.AddDocument(target);

    dock.DockAsTab(pane, target);

    Assert.That(pane.DockPanel, Is.SameAs(dock));
    Assert.That(dock.Contents, Does.Contain(pane));
  }

  [Test]
  public void Relative_docking_rejects_bad_arguments() {
    var dock = new DockPanel();
    var other = new DockPanel();
    var target = Pane("target");
    var hidden = Pane("hidden");
    var foreign = Pane("foreign");
    var pane = Pane("pane");
    dock.AddDocument(target);
    dock.Add(hidden, DockState.Hidden);
    other.AddDocument(foreign);

    Assert.Multiple(() => {
      Assert.Throws<ArgumentNullException>(() => dock.DockAsTab(null!, target));
      Assert.Throws<ArgumentNullException>(() => dock.DockAsTab(pane, null!));
      Assert.Throws<ArgumentNullException>(() => dock.DockBeside(pane, null!, DockEdge.Left));
      Assert.Throws<ArgumentException>(() => dock.DockAsTab(target, target), "a pane cannot dock relative to itself");
      Assert.Throws<ArgumentException>(() => dock.DockBeside(pane, foreign, DockEdge.Left), "the target belongs to another panel");
      Assert.Throws<InvalidOperationException>(() => dock.DockBeside(pane, hidden, DockEdge.Left), "the target is not on screen");
      Assert.Throws<ArgumentOutOfRangeException>(() => dock.DockBeside(pane, target, (DockEdge)42));
    });
    Assert.That(pane.DockPanel, Is.Null, "a rejected call adopts nothing");
  }
}
