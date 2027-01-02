using System.Drawing;
using System.Linq;
using Hawkynt.NativeForms.Diagrams;
using Hawkynt.NativeForms.Diagrams.Renderers;

namespace Hawkynt.NativeForms.Tests.Diagrams;

/// <summary>What the architecture and technical diagrams put where, read from the scene their renderers describe.</summary>
[TestFixture]
internal sealed class TechnicalDiagramTests {
  private static DiagramScene Laid(DiagramControl diagram) {
    DiagramSamples.Realize(diagram, out _).RaisePaint();
    return diagram.Scene;
  }

  private static string[] Texts(DiagramScene scene, DiagramElement? element) => [.. scene.TextsOf(element).Select(static t => t.Text)];

  private static PointF Middle(RectangleF box) => new(box.X + box.Width / 2, box.Y + box.Height / 2);

  private static bool Overlap(RectangleF a, RectangleF b) {
    var common = RectangleF.Intersect(a, b);
    return common.Width > 0.5f && common.Height > 0.5f;
  }

  private static void AssertApart(DiagramScene scene, IEnumerable<DiagramElement> elements) {
    var boxes = elements.Select(e => (Element: e, Box: scene.BoundsOf(e))).ToList();
    for (var i = 0; i < boxes.Count; ++i) {
      Assert.That(boxes[i].Box.IsEmpty, Is.False, $"{boxes[i].Element} is drawn");
      for (var j = i + 1; j < boxes.Count; ++j)
        Assert.That(Overlap(boxes[i].Box, boxes[j].Box), Is.False, $"{boxes[i].Element} and {boxes[j].Element}");
    }
  }

  // ---- C4 ----

  [TestCase(DiagramType.C4Context, new[] { "Shop", "Sells things." })]
  [TestCase(DiagramType.C4Container, new[] { "Shop", "Sells things." })]
  [TestCase(DiagramType.C4Component, new[] { "Shop", "[Java]", "Sells things." })]
  [TestCase(DiagramType.C4Deployment, new[] { "Shop", "Sells things." })]
  public void A_box_of_the_C4_model_has_name_and_description(DiagramType type, string[] expected) {
    var diagram = DiagramSamples.Bare(type);
    var node = new DiagramNode("shop", "Shop") { Group = "Java", Description = "Sells things." };
    diagram.Nodes.Add(node);
    var scene = Laid(diagram);
    Assert.That(Texts(scene, node), Is.EqualTo(expected));
    var framed = type is DiagramType.C4Container or DiagramType.C4Deployment;
    Assert.That(Texts(scene, null), framed ? Does.Contain("Java") : Does.Not.Contain("Java"), "the group is a frame around its nodes, or none");

    node.Description = null;
    Assert.That(Texts(diagram.Scene, node), Has.Length.EqualTo(expected.Length - 1));
  }

  [Test]
  public void A_person_has_a_figure_above_the_name() {
    var diagram = DiagramSamples.Bare(DiagramType.C4Context);
    diagram.Nodes.AddRange(new DiagramNode("a", "Reader") { Group = "Person" }, new DiagramNode("b", "Reader") { Shape = DiagramNodeShape.Actor }, new DiagramNode("c", "Reader"));
    var scene = Laid(diagram);
    var heights = diagram.Nodes.Select(n => scene.BoundsOf(n).Height).ToArray();
    Assert.That(heights[0], Is.EqualTo(heights[1]).And.GreaterThan(heights[2] + 15));
    AssertApart(scene, diagram.Nodes);
  }

  [Test]
  public void Containers_stand_inside_the_frame_of_their_system_and_others_outside() {
    var diagram = DiagramSamples.Bare(DiagramType.C4Container);
    diagram.Nodes.AddRange(new DiagramNode("user") { Shape = DiagramNodeShape.Actor }, new DiagramNode("web") { Group = "Shop" }, new DiagramNode("db") { Group = "Shop", Shape = DiagramNodeShape.Cylinder }, new DiagramNode("mail"));
    diagram.Edges.AddRange(new DiagramEdge("user", "web") { Label = "orders" }, new DiagramEdge("web", "db"), new DiagramEdge("web", "mail"));
    var scene = Laid(diagram);
    AssertApart(scene, diagram.Nodes);
    var name = scene.TextsOf(null).Single(static t => t.Text == "Shop").Box;
    RectangleF web = scene.BoundsOf(diagram.Nodes[1]), user = scene.BoundsOf(diagram.Nodes[0]);
    Assert.That(name.Bottom <= web.Top && name.Top >= user.Bottom, Is.True, "the frame begins between the person and the first container");
    Assert.That(scene.BoundsOf(diagram.Nodes[2]).Top - web.Bottom, Is.InRange(20, 75), "a frame does not push its own boxes apart");
  }

  // ---- Git ----

  private static DiagramControl History() {
    var diagram = DiagramSamples.Bare(DiagramType.Gitgraph);
    diagram.GitBranches.AddRange(new DiagramGitBranch("work", 2), new DiagramGitBranch("main", 1));
    diagram.GitCommits.AddRange(
      new DiagramGitCommit("a", "Begin", "main"), new DiagramGitCommit("b", "Try", "work", "a"), new DiagramGitCommit("c", null, "main", "a") { TagName = "v1.0" },
      new DiagramGitCommit("d", "Join", "main", "c", "b") { Type = DiagramGitCommitType.Merge }, new DiagramGitCommit("e", null, "spare", "d", "gone"), new DiagramGitCommit("f") { Type = DiagramGitCommitType.Tag });
    return diagram;
  }

  [Test]
  public void Commits_stand_in_their_order_in_the_row_of_their_branch() {
    var diagram = History();
    var scene = Laid(diagram);
    var names = diagram.GitCommits.ToDictionary(static c => c.Id, c => scene.TextsOf(c).First(t => t.Text == c.Id).Box);
    float main = scene.BoundsOf(diagram.GitBranches[1]).Y, work = scene.BoundsOf(diagram.GitBranches[0]).Y;

    Assert.Multiple(() => {
      Assert.That(diagram.GitCommits.Select(c => scene.BoundsOf(c).X), Is.Ordered.Ascending);
      Assert.That(main, Is.LessThan(work), "branches stand by their order");
      Assert.That(names["a"].Y, Is.EqualTo(names["c"].Y).And.EqualTo(names["d"].Y).And.EqualTo(names["f"].Y), "a commit without a branch is on the first");
      Assert.That(names["b"].Y - names["a"].Y, Is.EqualTo(work - main).Within(0.1f));
      Assert.That(names["e"].Y, Is.GreaterThan(names["b"].Y), "a branch only commits name comes last");
      Assert.That(Texts(scene, null), Does.Contain("spare"));
      Assert.That(Texts(scene, diagram.GitCommits[2]), Is.EquivalentTo(new[] { "c", "v1.0" }));
      Assert.That(Texts(scene, diagram.GitCommits[5]), Is.EqualTo(new[] { "f", "f" }), "a tag without a name shows the id");
    });
    AssertApart(scene, diagram.GitCommits);
    Assert.That(diagram.GitCommits[1].Describe(), Is.EqualTo("b\nTry"));
  }

  [Test]
  public void A_changed_parent_lays_out_again() {
    var diagram = History();
    var before = Laid(diagram).Count;
    diagram.GitCommits[5].ParentIds.Add("e");
    Assert.That(diagram.Scene.Count, Is.EqualTo(before + 1));
  }

  // ---- requirements ----

  [Test]
  public void A_requirement_shows_what_it_has() {
    var diagram = DiagramSamples.Bare(DiagramType.Requirement);
    var requirement = new DiagramRequirement("R1", "Fast", "At once.") { Type = DiagramRequirementType.PerformanceReq, Risk = "high", VerifyMethod = "test" };
    diagram.Requirements.AddRange(requirement, new DiagramRequirement("R2"));
    var scene = Laid(diagram);
    Assert.That(Texts(scene, requirement), Is.EqualTo(new[] { "«performance requirement»", "Fast", "Id", "R1", "Text", "At once.", "Risk", "high", "Verified by", "test" }));
    Assert.That(Texts(scene, diagram.Requirements[1]), Is.EqualTo(new[] { "«requirement»", "R2", "Id", "R2" }));
  }

  [Test]
  public void What_is_asked_for_stands_above_what_meets_it([Values] DiagramRequirementRelationType type) {
    var diagram = DiagramSamples.Bare(DiagramType.Requirement);
    diagram.Requirements.Add(new("R1"));
    var relation = new DiagramRequirementRelation("Test case", "R1", type);
    diagram.RequirementRelations.Add(relation);
    var scene = Laid(diagram);
    RectangleF from = scene.BoundsOf(diagram.ImpliedNode("Test case")), to = scene.BoundsOf(diagram.Requirements[0]);
    Assert.That(type == DiagramRequirementRelationType.Contains ? from.Bottom < to.Top : to.Bottom < from.Top, Is.True);
    Assert.That(Texts(scene, relation), type == DiagramRequirementRelationType.Contains ? Is.Empty : Is.EqualTo(new[] { $"«{type.ToString().ToLowerInvariant()}»" }));
  }

  // ---- blocks ----

  [Test]
  public void Blocks_follow_their_edges_and_stand_in_a_grid_without() {
    var diagram = DiagramSamples.Bare(DiagramType.BlockDiagram);
    for (var i = 0; i < 6; ++i)
      diagram.Nodes.Add(new($"{i}"));
    var scene = Laid(diagram);
    AssertApart(scene, diagram.Nodes);
    var rows = diagram.Nodes.GroupBy(n => MathF.Round(Middle(scene.BoundsOf(n)).Y)).Select(static g => g.Count()).ToArray();
    Assert.That(rows, Is.EqualTo(new[] { 3, 3 }));

    for (var i = 1; i < 6; ++i)
      diagram.Edges.Add(new($"{i - 1}", $"{i}"));
    scene = diagram.Scene;
    Assert.That(diagram.Nodes.Select(n => scene.BoundsOf(n).X), Is.Ordered.Ascending);
  }

  // ---- racks ----

  [Test]
  public void Devices_stand_in_their_units_from_the_floor() {
    var diagram = DiagramSamples.Bare(DiagramType.RackDiagram);
    diagram.Racks.AddRange(new DiagramRack("r1", "One", 10), new DiagramRack("r2", "Two", 4));
    diagram.RackDevices.AddRange(
      new DiagramRackDevice("a", "A", "r1", 1, 2, "server"), new DiagramRackDevice("b", "B", "r1", 10, 5, "switch"), new DiagramRackDevice("c", "C", "r2", 3), new DiagramRackDevice("left", "L", "r2", 1),
      new DiagramRackDevice("right", "R", "r2", 1), new DiagramRackDevice("gone", "G", "r2", 5), new DiagramRackDevice("lost", "X", "r9", 1));
    var scene = Laid(diagram);
    RectangleF Box(int i) => scene.BoundsOf(diagram.RackDevices[i]);
    RectangleF one = scene.BoundsOf(diagram.Racks[0]), two = scene.BoundsOf(diagram.Racks[1]);

    Assert.Multiple(() => {
      Assert.That(one.Bottom, Is.EqualTo(two.Bottom), "racks stand on one floor");
      Assert.That(one.Height, Is.GreaterThan(two.Height));
      Assert.That(Box(0).Height, Is.EqualTo(2 * 20 - 3).Within(0.1f));
      Assert.That(Box(0).Bottom, Is.EqualTo(-1.5f).Within(0.1f));
      Assert.That(Box(1).Height, Is.EqualTo(20 - 3).Within(0.1f), "what sticks out of the rack is cut");
      Assert.That(Box(2).Bottom, Is.EqualTo(-2 * 20 - 1.5f).Within(0.1f));
      Assert.That(Box(3).Y == Box(4).Y && Box(3).Right < Box(4).X, Is.True, "two devices in one unit share it");
      Assert.That(Box(5).IsEmpty && Box(6).IsEmpty, Is.True);
      Assert.That(diagram.RackDevices[0].Describe(), Is.EqualTo("A\nserver, U1–U2"));
    });
    AssertApart(scene, diagram.RackDevices.Take(5));
  }

  [Test]
  public void The_legend_names_the_types_of_devices() {
    var diagram = DiagramSamples.Bare(DiagramType.RackDiagram);
    diagram.ShowLegend = true;
    diagram.Racks.Add(new("r", null, 6));
    diagram.RackDevices.AddRange(new DiagramRackDevice("a", null, "r", 1, 1, "Server"), new DiagramRackDevice("b", null, "r", 2, 1, "server"), new DiagramRackDevice("c", null, "r", 3, 1, "Storage"));
    var g = DiagramSamples.Realize(diagram, out _).RaisePaint();
    Assert.That((g.DrewText("Server"), g.DrewText("server"), g.DrewText("Storage")), Is.EqualTo((true, false, true)));
  }

  [Test]
  public void A_rack_of_any_size_is_drawn([Values(int.MinValue, 0, int.MaxValue)] int units) {
    var diagram = DiagramSamples.Bare(DiagramType.RackDiagram);
    diagram.Racks.Add(new("r", null, units));
    diagram.RackDevices.Add(new("a", null, "r", 1, int.MaxValue));
    Assert.That(Laid(diagram).BoundsOf(diagram.RackDevices[0]).Height, Is.GreaterThan(10));
  }

  // ---- networks ----

  private static DiagramControl Net(NetworkLayout arrangement) {
    var diagram = DiagramSamples.Bare(DiagramType.NetworkTopology);
    diagram.CustomRenderer = new NetworkTopologyRenderer { Arrangement = arrangement };
    diagram.Nodes.AddRange(
      new DiagramNode("net", "Internet"), new DiagramNode("wall", "Firewall"), new DiagramNode("core", "Core switch"), new DiagramNode("web", "Web server"), new DiagramNode("db", "Orders") { Shape = DiagramNodeShape.Database },
      new DiagramNode("pc1", "PC 1"), new DiagramNode("pc2", "PC 2"), new DiagramNode("spare", "Spare"));
    diagram.Edges.AddRange(
      new DiagramEdge("net", "wall"), new DiagramEdge("wall", "core"), new DiagramEdge("core", "web"), new DiagramEdge("web", "db") { Label = "sql" }, new DiagramEdge("core", "pc1"), new DiagramEdge("core", "pc2"), new DiagramEdge("core", "core"));
    return diagram;
  }

  [Test]
  public void Devices_and_their_names_stand_apart([Values] NetworkLayout arrangement) {
    var diagram = Net(arrangement);
    var scene = Laid(diagram);
    AssertApart(scene, diagram.Nodes);
    foreach (var node in diagram.Nodes)
      Assert.That(Texts(scene, node), Is.EqualTo(new[] { node.Label }));
    foreach (var edge in diagram.Edges)
      Assert.That(scene.BoundsOf(edge) is { Width: > 0 } or { Height: > 0 }, Is.True, $"{edge}");
  }

  [Test]
  public void A_star_has_the_most_linked_device_in_the_middle_and_the_rest_in_rings() {
    var diagram = Net(NetworkLayout.Star);
    var scene = Laid(diagram);
    // A symbol and the name below it; the symbol is what the rings run through.
    float Away(int node) => DiagramScene.Distance(new(Middle(scene.BoundsOf(diagram.Nodes[node])).X, scene.BoundsOf(diagram.Nodes[node]).Y), new(0, 0));
    Assert.Multiple(() => {
      Assert.That(Middle(scene.BoundsOf(diagram.Nodes[2])).X, Is.EqualTo(0).Within(30), "the switch, though its loop hangs at its side");
      Assert.That(Away(0), Is.GreaterThan(Away(1) + 50), "what is behind the firewall is further out");
      Assert.That(Away(4), Is.GreaterThan(Away(3) + 50));
    });
  }

  [Test]
  public void A_tree_goes_down_from_the_first_device() {
    var diagram = Net(NetworkLayout.Tree);
    var scene = Laid(diagram);
    var tops = diagram.Nodes.Select(n => Middle(scene.BoundsOf(n)).Y).ToArray();
    Assert.That(tops[0] < tops[1] && tops[1] < tops[2] - 20 && tops[2] < tops[3] && tops[3] < tops[4], Is.True);
    Assert.That(tops[5], Is.EqualTo(tops[6]).Within(1f));
  }

  [Test]
  public void All_links_of_a_bus_run_over_its_cable() {
    var diagram = Net(NetworkLayout.Bus);
    var scene = Laid(diagram);
    foreach (var edge in diagram.Edges.Take(6)) {
      var box = scene.BoundsOf(edge);
      Assert.That(box.Top <= 0 && box.Bottom >= 0, Is.True, $"{edge}");
    }
  }

  [Test]
  public void A_full_mesh_hints_at_the_links_that_are_missing() {
    var counts = new[] { NetworkLayout.Mesh, NetworkLayout.FullMesh }.Select(static a => Laid(Net(a)).Count).ToArray();
    Assert.That(counts[1] - counts[0], Is.EqualTo(8 * 7 / 2 - 6));
  }

  [TestCase("Edge router", DiagramNodeShape.Router)]
  [TestCase("PCs", DiagramNodeShape.Workstation)]
  [TestCase("UPC scanner", DiagramNodeShape.Circle)]
  [TestCase("Epcot", DiagramNodeShape.Circle)]
  [TestCase("Load Balancer 2", DiagramNodeShape.LoadBalancer)]
  [TestCase("GitHub", DiagramNodeShape.Circle)]
  public void A_name_decides_on_the_symbol_where_the_shape_does_not(string name, DiagramNodeShape shape) {
    static (int, SizeF) Look(string name, DiagramNodeShape shape) {
      var diagram = DiagramSamples.Bare(DiagramType.NetworkTopology);
      diagram.Nodes.Add(new("a", name) { Shape = shape });
      var scene = Laid(diagram);
      return (scene.Count, scene.BoundsOf(diagram.Nodes[0]).Size);
    }

    Assert.That(Look(name, DiagramNodeShape.RoundedRectangle), Is.EqualTo(Look(name, shape)));
  }

  [Test]
  public void Every_shape_has_a_box_and_a_border([Values] DiagramNodeShape shape) {
    var size = DiagramShapes.Around(shape, new(40, 16));
    var box = new RectangleF(new(100, 100), size);
    var middle = Middle(box);
    foreach (var outside in (PointF[])[new(0, middle.Y), new(400, middle.Y), new(middle.X, 0), new(middle.X, 400), new(0, 0)]) {
      var at = DiagramShapes.Border(shape, box, middle, outside);
      Assert.That(RectangleF.Inflate(box, 1, 1).Contains(at), Is.True, $"{outside}");
    }
  }

  // ---- bits ----

  [Test]
  public void Fields_of_a_packet_follow_each_other_over_the_rows() {
    var diagram = DiagramSamples.Bare(DiagramType.PacketDiagram);
    diagram.PacketFields.AddRange(
      new DiagramPacketField("A", 16), new DiagramPacketField("B", 16, "7"), new DiagramPacketField("C", 24), new DiagramPacketField("D", 16), new DiagramPacketField("none", 0), new DiagramPacketField("Data", int.MaxValue));
    var scene = Laid(diagram);
    var boxes = diagram.PacketFields.Select(f => scene.BoundsOf(f)).ToArray();

    Assert.Multiple(() => {
      Assert.That(boxes[0].X, Is.Zero);
      Assert.That((boxes[1].X, boxes[1].Y), Is.EqualTo((boxes[0].Right, boxes[0].Y)));
      Assert.That((boxes[2].X, boxes[2].Y), Is.EqualTo((0f, boxes[0].Bottom)));
      Assert.That(boxes[3].Height, Is.EqualTo(2 * boxes[0].Height).Within(0.1f), "it goes over into the next row");
      Assert.That(Texts(scene, diagram.PacketFields[3]), Is.EqualTo(new[] { "D", "D" }));
      Assert.That(Texts(scene, diagram.PacketFields[1]), Is.EqualTo(new[] { "B", "7" }));
      Assert.That(boxes[4].IsEmpty, Is.True);
      Assert.That(boxes[5].Height, Is.LessThan(8 * boxes[0].Height), "many rows are cut short");
      Assert.That(Texts(scene, null), Does.Contain("31").And.Contain("⋮").And.Contain("4"));
      Assert.That(diagram.PacketFields[1].Describe(), Is.EqualTo("B\n16 bit\n7"));
    });
  }

  [Test]
  public void Fields_of_a_register_stand_over_their_bits([Values] bool highestFirst) {
    var diagram = DiagramSamples.Bare(DiagramType.ByteField);
    diagram.CustomRenderer = new ByteFieldRenderer { HighestBitFirst = highestFirst };
    diagram.ByteFields.AddRange(new DiagramByteField("Mode", 0, 2, "010"), new DiagramByteField("Rate", 7, 4), new DiagramByteField("On", 8, 8));
    var scene = Laid(diagram);
    var boxes = diagram.ByteFields.Select(f => scene.BoundsOf(f)).ToArray();
    var bit = boxes[2].Width;
    float X(int first, int last) => (highestFirst ? 8 - last : first) * bit;

    Assert.Multiple(() => {
      Assert.That(boxes.Select(static b => b.X), Is.EqualTo(new[] { X(0, 2), X(4, 7), X(8, 8) }).Within(0.1f));
      Assert.That(boxes.Select(static b => b.Width), Is.EqualTo(new[] { 3 * bit, 4 * bit, bit }).Within(0.1f));
      Assert.That(Texts(scene, diagram.ByteFields[0]), Is.EqualTo(new[] { "Mode", "010", "[0:2]" }));
      Assert.That(Texts(scene, diagram.ByteFields[2]), Is.EqualTo(new[] { "On", "[8]" }));
      Assert.That(Texts(scene, null), Is.EqualTo(highestFirst ? new[] { "8", "7", "6", "5", "4", "3", "2", "1", "0" } : ["0", "1", "2", "3", "4", "5", "6", "7", "8"]));
    });
  }

  [Test]
  public void A_register_with_far_fields_leaves_out_the_rows_between() {
    var diagram = DiagramSamples.Bare(DiagramType.ByteField);
    diagram.ByteFields.AddRange(new DiagramByteField("First", 0, 7), new DiagramByteField("Far", int.MaxValue - 7, int.MaxValue), new DiagramByteField("Below", -8, -1));
    var scene = Laid(diagram);
    Assert.That(scene.BoundsOf(diagram.ByteFields[1]).Y, Is.InRange(1, 100));
    Assert.That(scene.BoundsOf(diagram.ByteFields[2]).IsEmpty, Is.True);
  }

  [Test]
  public void A_waveform_draws_signals_alone() {
    var diagram = DiagramSamples.Bare(DiagramType.Waveform);
    diagram.Lifelines.Add(new("cpu"));
    diagram.Signals.AddRange(new DiagramSignal("b", "Late") { Order = 2, Transitions = { new(3, DiagramSignalLevel.High) } }, new DiagramSignal("a", "Early") { Order = 1 });
    var scene = Laid(diagram);
    Assert.That(scene.BoundsOf(diagram.Lifelines[0]).IsEmpty, Is.True);
    Assert.That(scene.BoundsOf(diagram.Signals[1]).Bottom, Is.LessThanOrEqualTo(scene.BoundsOf(diagram.Signals[0]).Top + 0.1f));
  }
}
