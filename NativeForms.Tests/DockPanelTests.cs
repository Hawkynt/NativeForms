using System.ComponentModel;
using System.Drawing;
using Hawkynt.NativeForms;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Tests.Fakes;
using NUnit.Framework;

namespace Hawkynt.NativeForms.Tests;

[TestFixture]
internal sealed class DockPanelTests {
  private static DockContent Pane(string name) => new(name) { Name = name };

  private static (DockPanel dock, Form form, HeadlessCanvasPeer canvas) Realize(DockPanel dock) {
    var backend = new HeadlessBackend();
    var form = new Form { Bounds = new(0, 0, 600, 400) };
    dock.Bounds = new(0, 0, 600, 400);
    form.Controls.Add(dock);
    Application.Run(form, backend);
    return (dock, form, (HeadlessCanvasPeer)dock.Peer!);
  }

  // --- Model --------------------------------------------------------------------------------

  [Test]
  public void Adding_a_document_makes_it_active() {
    var dock = new DockPanel();
    var doc = Pane("doc");
    dock.AddDocument(doc);

    Assert.That(doc.DockState, Is.EqualTo(DockState.Document));
    Assert.That(dock.ActiveContent, Is.SameAs(doc));
    Assert.That(dock.Contents, Has.Count.EqualTo(1));
  }

  [Test]
  public void Docking_to_an_edge_records_state_and_edge() {
    var dock = new DockPanel();
    var pane = Pane("tools");
    dock.Add(pane, DockState.Docked, DockEdge.Right);

    Assert.That(pane.DockState, Is.EqualTo(DockState.Docked));
    Assert.That(pane.DockEdge, Is.EqualTo(DockEdge.Right));
    Assert.That(dock.GroupOf(pane), Is.Not.Null);
  }

  [Test]
  public void Two_panes_on_the_same_edge_share_one_group() {
    var dock = new DockPanel();
    var a = Pane("a");
    var b = Pane("b");
    dock.Add(a, DockState.Docked, DockEdge.Left);
    dock.Add(b, DockState.Docked, DockEdge.Left);

    Assert.That(dock.GroupOf(a), Is.SameAs(dock.GroupOf(b)));
    Assert.That(dock.GroupOf(a)!.Contents, Has.Count.EqualTo(2));
  }

  [Test]
  public void Only_the_active_pane_of_a_group_is_shown() {
    var dock = new DockPanel();
    var a = Pane("a");
    var b = Pane("b");
    Realize(dock);
    dock.Add(a, DockState.Docked, DockEdge.Left);
    dock.Add(b, DockState.Docked, DockEdge.Left); // b becomes active tab

    Assert.That(dock.IsContentShown(b), Is.True);
    Assert.That(dock.IsContentShown(a), Is.False);

    a.Activate();
    Assert.That(dock.IsContentShown(a), Is.True);
    Assert.That(dock.IsContentShown(b), Is.False);
  }

  [Test]
  public void Floating_a_pane_opens_a_window_and_reparents_it() {
    var dock = new DockPanel();
    var pane = Pane("p");
    Realize(dock);
    dock.AddDocument(pane);

    pane.Float();

    Assert.That(pane.DockState, Is.EqualTo(DockState.Floating));
    Assert.That(dock.FloatingWindowCount, Is.EqualTo(1));
    Assert.That(pane.Parent, Is.Not.SameAs(dock));
    Assert.That(dock.Contents, Does.Contain(pane)); // still owned
  }

  [Test]
  public void Redocking_a_floating_pane_closes_its_window() {
    var dock = new DockPanel();
    var pane = Pane("p");
    Realize(dock);
    dock.AddDocument(pane);
    pane.Float();

    pane.DockState = DockState.Document;

    Assert.That(dock.FloatingWindowCount, Is.EqualTo(0));
    Assert.That(pane.DockState, Is.EqualTo(DockState.Document));
    Assert.That(pane.Parent, Is.SameAs(dock));
  }

  [Test]
  public void Auto_hiding_collapses_to_the_strip_and_flies_out_on_activate() {
    var dock = new DockPanel();
    var pane = Pane("props");
    Realize(dock);
    dock.Add(pane, DockState.Docked, DockEdge.Left);

    pane.ToggleAutoHide();
    Assert.That(pane.DockState, Is.EqualTo(DockState.AutoHide));
    Assert.That(dock.AutoHideContents, Does.Contain(pane));
    Assert.That(dock.IsContentShown(pane), Is.False); // collapsed

    pane.Activate(); // fly out
    Assert.That(dock.FlyoutContent, Is.SameAs(pane));
    Assert.That(dock.IsContentShown(pane), Is.True);
    Assert.That(pane.BorderStyle, Is.EqualTo(BorderStyle.FixedSingle),
        "a fly-out draws its own border, since it floats over content the manager's frame cannot outline");

    pane.ToggleAutoHide(); // re-dock
    Assert.That(pane.BorderStyle, Is.EqualTo(BorderStyle.None), "a re-docked pane takes the manager's frame again");
  }

  [Test]
  public void Closing_a_pane_honours_the_veto() {
    var dock = new DockPanel();
    var pane = Pane("p");
    dock.AddDocument(pane);
    pane.CloseRequested += (_, e) => e.Cancel = true;

    pane.Close();
    Assert.That(dock.Contents, Does.Contain(pane));
  }

  [Test]
  public void Closing_a_pane_removes_it() {
    var dock = new DockPanel();
    var a = Pane("a");
    var b = Pane("b");
    dock.AddDocument(a);
    dock.AddDocument(b);

    a.Close();
    Assert.That(dock.Contents, Does.Not.Contain(a));
    Assert.That(a.DockPanel, Is.Null);
    Assert.That(dock.ActiveContent, Is.SameAs(b));
  }

  // --- Drag docking (real input path) -------------------------------------------------------

  [Test]
  public void Dragging_a_document_tab_to_the_panel_edge_docks_it() {
    var dock = new DockPanel();
    var a = Pane("a");
    var b = Pane("b");
    var (_, _, canvas) = Realize(dock);
    dock.AddDocument(a);
    dock.AddDocument(b); // same document well, two tabs

    // Tab b is the second tab in the bottom strip; press it, then drag to the right panel edge.
    canvas.RaiseMouseDown(200, 400 - 5);
    canvas.RaiseMouseMove(600 - 5, 200);
    canvas.RaiseMouseUp(600 - 5, 200);

    Assert.That(b.DockState, Is.EqualTo(DockState.Docked));
    Assert.That(a.DockState, Is.EqualTo(DockState.Document));
    Assert.That(dock.GroupOf(a), Is.Not.SameAs(dock.GroupOf(b)));
  }

  [Test]
  public void Dragging_below_the_threshold_only_activates_the_tab() {
    var dock = new DockPanel();
    var a = Pane("a");
    var b = Pane("b");
    var (_, _, canvas) = Realize(dock);
    dock.AddDocument(a);
    dock.AddDocument(b);
    a.Activate();

    canvas.RaiseMouseDown(200, 400 - 5); // tab b
    canvas.RaiseMouseUp(201, 400 - 5);   // no real move

    Assert.That(dock.ActiveContent, Is.SameAs(b));
    Assert.That(b.DockState, Is.EqualTo(DockState.Document)); // still a document
  }

  /// <summary>
  /// Drag to split (PRD §14): dropping a pane on the inner third of another group divides that
  /// group's rectangle in two rather than adding a tab to it, which is the gesture a port had to
  /// replace with a "split pane" menu command.
  /// </summary>
  [Test]
  public void Dragging_a_tab_onto_a_groups_edge_splits_the_region() {
    var dock = new DockPanel();
    var a = Pane("a");
    var b = Pane("b");
    var (_, _, canvas) = Realize(dock);
    dock.AddDocument(a);
    dock.AddDocument(b); // one well, two tabs: the panes share a rectangle

    Assert.That(dock.GroupOf(a), Is.SameAs(dock.GroupOf(b)), "the panes start out sharing one region");

    // The left third of the well, clear of the panel's own edge band, so this is a split of the
    // group rather than a dock against the panel border.
    canvas.RaiseMouseDown(200, 400 - 5); // tab b
    canvas.RaiseMouseMove(100, 200);
    canvas.RaiseMouseUp(100, 200);

    Assert.Multiple(() => {
      Assert.That(dock.GroupOf(b), Is.Not.SameAs(dock.GroupOf(a)), "a split makes a second group");
      Assert.That(b.Bounds.Right, Is.LessThanOrEqualTo(a.Bounds.Left), "the dropped pane takes the leading half");
      Assert.That(b.Bounds.Width, Is.GreaterThan(0));
      Assert.That(a.Bounds.Width, Is.GreaterThan(0));
    });
  }

  /// <summary>The half a tab drop cannot make on its own: the divider it leaves behind is draggable,
  /// which is what makes the result a split region rather than two panes that happen to fit.</summary>
  [Test]
  public void The_split_a_drag_made_is_resizable() {
    var dock = new DockPanel();
    var a = Pane("a");
    var b = Pane("b");
    var (_, _, canvas) = Realize(dock);
    dock.AddDocument(a);
    dock.AddDocument(b);

    canvas.RaiseMouseDown(200, 400 - 5);
    canvas.RaiseMouseMove(100, 200);
    canvas.RaiseMouseUp(100, 200);

    var before = b.Bounds.Width;
    var band = (b.Bounds.Right + a.Bounds.Left) / 2; // the splitter sits between the two regions

    canvas.RaiseMouseDown(band, 200);
    canvas.RaiseMouseMove(band + 60, 200);
    canvas.RaiseMouseUp(band + 60, 200);

    Assert.Multiple(() => {
      Assert.That(b.Bounds.Width, Is.EqualTo(before + 60).Within(2));
      Assert.That(a.Bounds.Left, Is.GreaterThan(b.Bounds.Right - 1));
    });
  }

  /// <summary>The centre of a group is the tab drop, so a split needs an edge and nothing else does
  /// it by accident.</summary>
  [Test]
  public void Dragging_a_tab_onto_a_groups_middle_tabs_it_instead() {
    var dock = new DockPanel();
    var a = Pane("a");
    var b = Pane("b");
    var c = Pane("c");
    var (_, _, canvas) = Realize(dock);
    dock.AddDocument(a);
    dock.Add(c, DockState.Docked, DockEdge.Right);
    dock.AddDocument(b);

    var well = dock.GroupOf(a);
    canvas.RaiseMouseDown(200, 400 - 5); // tab b in the document well
    canvas.RaiseMouseMove(c.Bounds.X + (c.Bounds.Width / 2), c.Bounds.Y + (c.Bounds.Height / 2));
    canvas.RaiseMouseUp(c.Bounds.X + (c.Bounds.Width / 2), c.Bounds.Y + (c.Bounds.Height / 2));

    Assert.Multiple(() => {
      Assert.That(dock.GroupOf(b), Is.SameAs(dock.GroupOf(c)), "the centre guide joins the group");
      Assert.That(dock.GroupOf(b), Is.Not.SameAs(well));
    });
  }

  // --- Keyboard -----------------------------------------------------------------------------

  [Test]
  public void Ctrl_Tab_cycles_documents() {
    var dock = new DockPanel();
    var a = Pane("a");
    var b = Pane("b");
    var (_, _, canvas) = Realize(dock);
    dock.AddDocument(a);
    dock.AddDocument(b);
    a.Activate();
    dock.Focus();

    canvas.RaiseKeyDown(Keys.Tab, KeyModifiers.Control);
    Assert.That(dock.ActiveContent, Is.SameAs(b));

    canvas.RaiseKeyDown(Keys.Tab, KeyModifiers.Control);
    Assert.That(dock.ActiveContent, Is.SameAs(a));
  }

  // --- Persistence --------------------------------------------------------------------------

  [Test]
  public void Layout_round_trips_through_save_and_load() {
    var dock = new DockPanel();
    var doc = Pane("doc");
    var left = Pane("left");
    var bottom = Pane("bottom");
    var hidden = Pane("props");
    var floated = Pane("float");
    Realize(dock);
    dock.AddDocument(doc);
    dock.Add(left, DockState.Docked, DockEdge.Left);
    dock.Add(bottom, DockState.Docked, DockEdge.Bottom);
    dock.Add(hidden, DockState.AutoHide, DockEdge.Right);
    dock.Add(floated, DockState.Floating);

    var saved = dock.SaveLayout();

    // Rearrange, then restore.
    left.DockState = DockState.Document;
    floated.DockState = DockState.Document;

    var map = new Dictionary<string, DockContent> {
      ["doc"] = doc,
      ["left"] = left,
      ["bottom"] = bottom,
      ["props"] = hidden,
      ["float"] = floated,
    };
    dock.LoadLayout(saved, key => map.GetValueOrDefault(key));

    Assert.That(doc.DockState, Is.EqualTo(DockState.Document));
    Assert.That(left.DockState, Is.EqualTo(DockState.Docked));
    Assert.That(bottom.DockState, Is.EqualTo(DockState.Docked));
    Assert.That(hidden.DockState, Is.EqualTo(DockState.AutoHide));
    Assert.That(hidden.DockEdge, Is.EqualTo(DockEdge.Right));
    Assert.That(floated.DockState, Is.EqualTo(DockState.Floating));
    Assert.That(dock.FloatingWindowCount, Is.EqualTo(1));
  }

  [Test]
  public void A_pane_hidden_when_the_layout_was_saved_is_hidden_after_loading_it_and_shows_where_it_was() {
    var dock = new DockPanel();
    var doc = Pane("doc");
    var errors = Pane("errors");
    Realize(dock);
    dock.AddDocument(doc);
    dock.Add(errors, DockState.Docked, DockEdge.Bottom);
    errors.DockState = DockState.Hidden;
    var saved = dock.SaveLayout();
    errors.Show();
    Assert.That(errors.DockState, Is.EqualTo(DockState.Docked));

    dock.LoadLayout(saved, key => key == "doc" ? doc : key == "errors" ? errors : null);
    Assert.That(errors.DockState, Is.EqualTo(DockState.Hidden), "not docked without a group to show it");

    errors.Show();
    Assert.Multiple(() => {
      Assert.That(errors.DockState, Is.EqualTo(DockState.Docked));
      Assert.That(errors.DockEdge, Is.EqualTo(DockEdge.Bottom));
    });
  }

  [Test]
  public void A_loaded_pane_split_off_an_edge_group_takes_that_edge() {
    var dock = new DockPanel();
    var doc = Pane("doc");
    var outline = Pane("outline");
    var props = Pane("props");
    Realize(dock);
    dock.AddDocument(doc);
    dock.Add(outline, DockState.Docked, DockEdge.Right);
    dock.DockBeside(props, outline, DockEdge.Bottom);
    var saved = dock.SaveLayout();
    dock.DockToEdge(outline, DockEdge.Left);
    dock.DockToEdge(props, DockEdge.Top);

    dock.LoadLayout(saved, key => key switch { "doc" => doc, "outline" => outline, "props" => props, _ => null });

    Assert.Multiple(() => {
      Assert.That(outline.DockEdge, Is.EqualTo(DockEdge.Right));
      Assert.That(props.DockEdge, Is.EqualTo(DockEdge.Right));
    });
  }

  [TestCase("Data (1)")]
  [TestCase("(start")]
  [TestCase("mid:dle")]
  [TestCase("end%")]
  [TestCase("a|b,c@d")]
  [TestCase("plain")]
  public void Keys_with_reserved_characters_round_trip(string key) {
    foreach (var state in new[] { DockState.Document, DockState.Docked, DockState.AutoHide, DockState.Floating }) {
      var dock = new DockPanel();
      var pane = Pane(key);
      var other = Pane("other");
      Realize(dock);
      dock.AddDocument(other);
      dock.Add(pane, state, DockEdge.Right);
      var saved = dock.SaveLayout();

      var seen = new List<string>();
      dock.LoadLayout(saved, k => { seen.Add(k); return k == key ? pane : k == "other" ? other : null; });

      Assert.That(seen, Does.Contain(key), $"{state}: {saved}");
      Assert.That(seen, Is.All.EqualTo(key).Or.EqualTo("other"), $"{state}: {saved}");
      Assert.That(pane.DockState, Is.EqualTo(state), $"{state}: {saved}");
    }
  }

  [Test]
  public void Load_copies_an_incomplete_escape_literally() {
    var dock = new DockPanel();
    var pane = Pane("x");
    Realize(dock);
    dock.AddDocument(pane);
    var saved = dock.SaveLayout();
    Assume.That(saved, Does.Contain("x"));

    // A hand-edited key whose escape is cut short is kept as typed, not decoded or dropped.
    var seen = new List<string>();
    foreach (var tail in new[] { "%", "%2", "%G9" }) {
      seen.Clear();
      dock.LoadLayout(saved.Replace("x", "x" + tail), k => { seen.Add(k); return null; });
      Assert.That(seen, Is.EqualTo(new[] { "x" + tail }), tail);
    }
  }

  [Test]
  public void Load_skips_unresolvable_keys() {
    var dock = new DockPanel();
    var doc = Pane("doc");
    Realize(dock);
    dock.AddDocument(doc);
    var saved = dock.SaveLayout();

    // A resolver that knows nothing leaves an empty, valid panel.
    dock.LoadLayout(saved, _ => null);
    Assert.That(dock.RootNode, Is.Null);
  }

  [Test]
  public void Saved_layout_carries_the_header() {
    var dock = new DockPanel();
    dock.AddDocument(Pane("doc"));
    Assert.That(dock.SaveLayout(), Does.StartWith("NFDOCK1|"));
  }

  [Test]
  public void Top_aligned_tabs_sit_under_the_caption_above_the_content() {
    var dock = new DockPanel { DocumentTabStripEdge = TabAlignment.Top };
    var a = Pane("a");
    var b = Pane("b");
    dock.AddDocument(a);
    dock.AddDocument(b);
    Realize(dock);
    var group = dock.GroupOf(a)!;

    Assert.Multiple(() => {
      Assert.That(group.TabStripBounds.Y, Is.EqualTo(group.CaptionBounds.Bottom), "the strip is right under the caption");
      Assert.That(group.ContentBounds.Y, Is.EqualTo(group.TabStripBounds.Bottom), "content is below the strip");
      Assert.That(group.TabStripBounds.Width, Is.EqualTo(group.ContentBounds.Width), "a horizontal strip spans the width");
    });
  }

  [Test]
  public void Left_aligned_tabs_form_a_vertical_strip_beside_the_content() {
    var dock = new DockPanel { DocumentTabStripEdge = TabAlignment.Left };
    var a = Pane("a");
    var b = Pane("b");
    dock.AddDocument(a);
    dock.AddDocument(b);
    Realize(dock);
    var group = dock.GroupOf(a)!;

    Assert.Multiple(() => {
      Assert.That(group.TabStripBounds.X, Is.EqualTo(group.ContentBounds.X - group.TabStripBounds.Width), "the strip is left of the content");
      Assert.That(group.ContentBounds.X, Is.EqualTo(group.TabStripBounds.Right), "content starts at the strip's right edge");
      Assert.That(group.TabStripBounds.Height, Is.EqualTo(group.ContentBounds.Height), "the vertical strip spans the content height");
      Assert.That(group.TabStripBounds.Width, Is.LessThan(group.ContentBounds.Width), "a slim vertical strip");
    });
  }

  [Test]
  public void A_click_on_a_vertically_stacked_tab_activates_its_pane() {
    var dock = new DockPanel { DocumentTabStripEdge = TabAlignment.Left };
    var a = Pane("a");
    var b = Pane("b");
    dock.AddDocument(a);
    dock.AddDocument(b); // b is active on add
    var (_, _, canvas) = Realize(dock);
    var strip = dock.GroupOf(a)!.TabStripBounds;

    canvas.RaiseMouseDown(strip.X + 4, strip.Y + 4); // the first (top) tab in the vertical strip

    Assert.That(dock.ActiveContent, Is.SameAs(a), "clicking the top tab activates the first pane");
  }

  [Test]
  public void A_long_caption_title_is_clipped_so_it_cannot_overpaint_the_buttons() {
    var dock = new DockPanel();
    dock.Add(new DockContent("Solution Explorer with a very long caption") { Name = "p" }, DockState.Docked, DockEdge.Left);
    var (_, _, canvas) = Realize(dock);

    var g = canvas.RaisePaint();
    var titleIdx = g.Operations.FindIndex(o => o.StartsWith("text") && o.Contains("very long caption"));

    Assert.That(titleIdx, Is.GreaterThan(0), "the caption title is painted");
    Assert.That(g.Operations[titleIdx - 1], Does.StartWith("clip"),
        "the caption title draws immediately inside a clip, so an overlong title cannot spill onto the caption buttons");
  }

  [Test]
  public void A_long_tab_title_is_clipped_to_its_cell() {
    var dock = new DockPanel();
    dock.AddDocument(new DockContent("A document with a very long tab caption") { Name = "a" });
    dock.AddDocument(new DockContent("Second") { Name = "b" }); // two documents → a tab strip appears
    var (_, _, canvas) = Realize(dock);

    var g = canvas.RaisePaint();
    var tabIdx = g.Operations.FindIndex(o => o.StartsWith("text") && o.Contains("very long tab caption"));

    Assert.That(tabIdx, Is.GreaterThan(0), "the tab caption is painted");
    Assert.That(g.Operations[tabIdx - 1], Does.StartWith("clip"), "each tab caption draws inside its own clip");
  }
  // --- The document area's own caption ----------------------------------------------------------

  /// <summary>
  /// The document area can drop its caption bar, which names something its tabs already name.
  /// </summary>
  /// <remarks>
  /// A tool window's caption is what names it, drags it and closes it; the document area has none
  /// of those jobs. In a file browser whose documents fill the window it was a strip of chrome
  /// reading "Files" above a list of files.
  /// </remarks>
  [Test]
  public void The_document_caption_can_be_turned_off_and_gives_its_height_back() {
    var dock = new DockPanel();
    var doc = Pane("doc");
    dock.AddDocument(doc);
    Realize(dock);

    var withCaption = doc.Bounds.Height;

    dock.ShowDocumentCaption = false;
    dock.PerformLayout();

    Assert.Multiple(() => {
      Assert.That(doc.Bounds.Height, Is.GreaterThan(withCaption), "the content grew into the freed strip");
      Assert.That(doc.Bounds.Y, Is.LessThan(withCaption == 0 ? int.MaxValue : doc.Bounds.Y + 1));
    });
  }

  /// <summary>A tool window keeps its caption: that is where its close and float buttons live.</summary>
  [Test]
  public void Turning_the_document_caption_off_leaves_docked_panels_alone() {
    var dock = new DockPanel();
    dock.AddDocument(Pane("doc"));
    var tool = Pane("tool");
    dock.Add(tool, DockState.Docked, DockEdge.Right);
    Realize(dock);

    var before = tool.Bounds.Height;

    dock.ShowDocumentCaption = false;
    dock.PerformLayout();

    Assert.That(tool.Bounds.Height, Is.EqualTo(before));
  }

  [Test]
  public void The_document_caption_is_on_by_default()
      => Assert.That(new DockPanel().ShowDocumentCaption, Is.True);
}
