using System.Drawing;
using System.Linq;
using Hawkynt.NativeForms.Diagrams;
using Hawkynt.NativeForms.Diagrams.Renderers;

namespace Hawkynt.NativeForms.Tests.Diagrams;

/// <summary>What the diagrams of UML and of data put where, read from the scene their renderers describe.</summary>
[TestFixture]
internal sealed class UmlDiagramTests {
  private static DiagramScene Laid(DiagramControl diagram) {
    DiagramSamples.Realize(diagram, out _).RaisePaint();
    return diagram.Scene;
  }

  private static string[] Texts(DiagramScene scene, DiagramElement element) => [.. scene.TextsOf(element).Select(static t => t.Text)];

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

  // ---- classes and objects ----

  [Test]
  public void A_class_shows_its_members_with_their_signs() {
    var diagram = DiagramSamples.Bare(DiagramType.ClassDiagram);
    var node = new DiagramClassNode("a", "Account", "entity") {
      Fields = { new("id", "int", DiagramVisibility.Private), new("Owner", "string"), new("limit", "int", DiagramVisibility.Protected), new("tag", null, DiagramVisibility.Internal) },
      Methods = { new("Pay", "bool") { Parameters = "amount: decimal" }, new("Close") },
    };
    diagram.ClassNodes.Add(node);
    var scene = Laid(diagram);
    Assert.That(Texts(scene, node), Is.EqualTo(new[] { "«entity»", "Account", "- id: int", "+ Owner: string", "# limit: int", "~ tag", "+ Pay(amount: decimal): bool", "+ Close()" }));

    node.Fields[1].Name = "Holder";
    Assert.That(Texts(diagram.Scene, node), Does.Contain("+ Holder: string"), "a changed member shows");
    node.Methods.Clear();
    Assert.That(Texts(diagram.Scene, node), Has.Length.EqualTo(6));
  }

  [Test]
  public void A_base_and_a_whole_stand_above_and_what_is_used_below([Values] DiagramRelationType type) {
    var diagram = DiagramSamples.Bare(DiagramType.ClassDiagram);
    diagram.ClassNodes.AddRange(new DiagramClassNode("from"), new DiagramClassNode("to"));
    var relation = new DiagramClassRelation("from", "to", type) { FromMultiplicity = "0..*", ToMultiplicity = "1", Label = "knows" };
    diagram.ClassRelations.Add(relation);
    var scene = Laid(diagram);
    RectangleF from = scene.BoundsOf(diagram.ClassNodes[0]), to = scene.BoundsOf(diagram.ClassNodes[1]);
    var above = type is not (DiagramRelationType.Association or DiagramRelationType.Dependency or DiagramRelationType.Usage);
    var line = scene.BoundsOf(relation);
    var texts = scene.TextsOf(relation).ToDictionary(static t => t.Text, static t => t.Box);

    Assert.Multiple(() => {
      Assert.That(to.Bottom <= from.Top, Is.EqualTo(above));
      Assert.That((line.Top, line.Bottom), Is.EqualTo(above ? (to.Bottom, from.Top) : (from.Bottom, to.Top)).Within(1f), "the line reaches both");
      Assert.That(Math.Abs(texts["1"].Y - to.Y), Is.LessThan(Math.Abs(texts["1"].Y - from.Y)), "a multiplicity stands at its end");
      Assert.That(Math.Abs(texts["0..*"].Y - from.Y), Is.LessThan(Math.Abs(texts["0..*"].Y - to.Y)));
      foreach (var box in texts.Values)
        Assert.That(Overlap(box, from) || Overlap(box, to), Is.False);
    });
    Assert.That(diagram.HitTest(diagram.HitBounds(relation).Location + new Size(1, 1)).ElementType, Is.AnyOf(DiagramHitTestElement.Edge, DiagramHitTestElement.PlotArea));
  }

  [Test]
  public void An_unknown_class_in_a_relation_gets_a_box_of_its_name() {
    var diagram = DiagramSamples.Bare(DiagramType.ClassDiagram);
    diagram.ClassNodes.Add(new("known"));
    diagram.ClassRelations.AddRange(new DiagramClassRelation("known", "unknown"), new DiagramClassRelation("", "known"), new DiagramClassRelation("known", "known") { Label = "parent" });
    var scene = Laid(diagram);
    Assert.That(Texts(scene, diagram.ImpliedNode("unknown")), Is.EqualTo(new[] { "unknown" }));
    Assert.That(scene.BoundsOf(diagram.ClassRelations[1]).IsEmpty, Is.True);
    var loop = scene.TextsOf(diagram.ClassRelations[2]).Single().Box;
    Assert.That(loop.X, Is.GreaterThan(scene.BoundsOf(diagram.ClassRelations[2]).Right), "a loop has its text beside it");
  }

  [Test]
  public void An_object_names_its_class_and_shows_values() {
    var diagram = DiagramSamples.Bare(DiagramType.ObjectDiagram);
    var node = new DiagramClassNode("o7", "Order") { Fields = { new("number", "4711"), new("open") } };
    diagram.ClassNodes.Add(node);
    Assert.That(Texts(Laid(diagram), node), Is.EqualTo(new[] { "o7 : Order", "number = 4711", "open" }));
  }

  // ---- sequence ----

  [Test]
  public void Messages_follow_their_numbers_downwards_between_their_lifelines() {
    var diagram = DiagramSamples.Bare(DiagramType.SequenceDiagram);
    diagram.Lifelines.AddRange(new DiagramLifeline("b", "Second") { Order = 2 }, new DiagramLifeline("a", "First", "actor") { Order = 1 });
    diagram.Messages.AddRange(
      new DiagramMessage("b", "a", "answer", DiagramMessageType.Return, 2), new DiagramMessage("a", "b", "a question with quite a few words in it", DiagramMessageType.Sync, 1),
      new DiagramMessage("b", "b", "think", DiagramMessageType.SelfCall, 3), new DiagramMessage("b", "", "lost", DiagramMessageType.Lost, 4), new DiagramMessage("", "a", "found", DiagramMessageType.Found, 5));
    var scene = Laid(diagram);
    var tops = diagram.Messages.OrderBy(static m => m.SequenceNumber).Select(m => scene.BoundsOf(m).Bottom).ToList();
    RectangleF first = scene.BoundsOf(diagram.Lifelines[1]), second = scene.BoundsOf(diagram.Lifelines[0]);

    Assert.Multiple(() => {
      Assert.That(tops, Is.Ordered.Ascending);
      Assert.That(first.X, Is.LessThan(second.X), "lifelines stand by their order");
      var question = scene.TextsOf(diagram.Messages[1]).Single().Box;
      Assert.That(question.X > first.X + first.Width / 2 && question.Right < second.X + second.Width / 2, Is.True, "the words fit between the lines");
      Assert.That(scene.BoundsOf(diagram.Messages[3]).X, Is.GreaterThanOrEqualTo(second.X + second.Width / 2 - 1));
      Assert.That(scene.BoundsOf(diagram.Messages[4]).Right, Is.LessThanOrEqualTo(first.X + first.Width / 2 + 1));
    });
    var texts = diagram.Messages.SelectMany(m => scene.TextsOf(m)).Select(static t => t.Box).ToList();
    for (var i = 0; i < texts.Count; ++i)
      for (var j = i + 1; j < texts.Count; ++j)
        Assert.That(Overlap(texts[i], texts[j]), Is.False);
  }

  [Test]
  public void A_created_lifeline_begins_at_its_message_and_a_destroyed_one_ends_there() {
    var diagram = DiagramSamples.Bare(DiagramType.SequenceDiagram);
    diagram.Lifelines.AddRange(new DiagramLifeline("a"), new DiagramLifeline("b"));
    diagram.Messages.AddRange(new DiagramMessage("a", "a", "wait"), new DiagramMessage("a", "b", null, DiagramMessageType.Create), new DiagramMessage("a", "b", "end", DiagramMessageType.Destroy), new DiagramMessage("a", "c", "go on"));
    var scene = Laid(diagram);
    RectangleF a = scene.BoundsOf(diagram.Lifelines[0]), b = scene.BoundsOf(diagram.Lifelines[1]);
    Assert.Multiple(() => {
      Assert.That(b.Top, Is.GreaterThan(a.Top + 20));
      Assert.That(b.Bottom, Is.LessThan(a.Bottom - 10));
      Assert.That(Texts(scene, diagram.Messages[1]), Is.EqualTo(new[] { "«create»" }));
      Assert.That(Texts(scene, diagram.ImpliedNode("c")), Is.EqualTo(new[] { "c" }), "a lifeline only a message names");
    });
  }

  [Test]
  public void An_activation_covers_the_messages_it_names([Values] bool numbered) {
    var diagram = DiagramSamples.Bare(DiagramType.SequenceDiagram);
    diagram.Lifelines.AddRange(new DiagramLifeline("a"), new DiagramLifeline("b"));
    for (var i = 1; i <= 4; ++i)
      diagram.Messages.Add(new(i % 2 == 0 ? "b" : "a", i % 2 == 0 ? "a" : "b", $"m{i}", sequenceNumber: numbered ? i * 10 : 0));
    var factor = numbered ? 10 : 1;
    diagram.Activations.AddRange(new DiagramActivation("b", 2 * factor, 3 * factor), new DiagramActivation("nobody", 1, 2));
    var scene = Laid(diagram);
    var bar = scene.BoundsOf(diagram.Activations[0]);
    float Y(int i) => scene.BoundsOf(diagram.Messages[i]).Y + scene.BoundsOf(diagram.Messages[i]).Height / 2;
    Assert.That(bar.Top < Y(1) && bar.Bottom > Y(2) && bar.Top > Y(0) && bar.Bottom < Y(3), Is.True);
    Assert.That(scene.BoundsOf(diagram.Messages[2]).Right, Is.EqualTo(bar.Left).Within(1f), "an arrow ends at the bar");
    Assert.That(scene.BoundsOf(diagram.Activations[1]).IsEmpty, Is.True);
  }

  // ---- use cases ----

  [Test]
  public void People_stand_left_of_the_system_and_other_systems_right_of_it() {
    var diagram = DiagramSamples.Bare(DiagramType.UseCaseDiagram);
    diagram.Actors.AddRange(new DiagramActor("reader"), new DiagramActor("bank", isSystem: true));
    diagram.UseCases.AddRange(new DiagramUseCase("lend", null, "Library"), new DiagramUseCase("pay", null, "Library"), new DiagramUseCase("alone", null, "Library"));
    diagram.Edges.AddRange(new DiagramEdge("lend", "reader"), new DiagramEdge("bank", "pay"), new DiagramEdge("lend", "pay") { Label = "include" });
    var scene = Laid(diagram);
    AssertApart(scene, [.. diagram.Actors, .. diagram.UseCases]);
    foreach (var useCase in diagram.UseCases) {
      Assert.That(scene.BoundsOf(useCase).Left, Is.GreaterThan(scene.BoundsOf(diagram.Actors[0]).Right));
      Assert.That(scene.BoundsOf(useCase).Right, Is.LessThan(scene.BoundsOf(diagram.Actors[1]).Left));
    }

    Assert.That(Texts(scene, diagram.Edges[2]), Is.EqualTo(new[] { "«include»" }));
    Assert.That(scene.TextsOf(null).Select(static t => t.Text), Does.Contain("Library"));
  }

  // ---- activities ----

  [Test]
  public void Activities_stand_in_the_lanes_they_name() {
    var diagram = DiagramSamples.Bare(DiagramType.ActivityDiagram);
    diagram.Swimlanes.AddRange(new DiagramSwimlane("s", "Sales") { Order = 2 }, new DiagramSwimlane("c", "Customer") { Order = 1 });
    var ids = new[] { "c", "s", "Customer", "s", "Sales", "c" };
    for (var i = 0; i < ids.Length; ++i)
      diagram.Nodes.Add(new($"step{i}") { Group = ids[i] });
    for (var i = 1; i < ids.Length; ++i)
      diagram.Edges.Add(new($"step{i - 1}", $"step{i}") { Label = i == 1 ? "ready" : i == 2 ? "[sold]" : null });
    diagram.Edges.Add(new("step0", "step5"));
    var scene = Laid(diagram);
    RectangleF sales = scene.BoundsOf(diagram.Swimlanes[0]), customer = scene.BoundsOf(diagram.Swimlanes[1]);
    Assert.That(customer.Right, Is.EqualTo(sales.Left).Within(0.5f), "in their order, side by side");
    for (var i = 0; i < ids.Length; ++i)
      Assert.That((ids[i][0] is 's' or 'S' ? sales : customer).Contains(scene.BoundsOf(diagram.Nodes[i])), Is.True, $"step{i}");
    AssertApart(scene, diagram.Nodes);
    Assert.That(Texts(scene, diagram.Edges[0]).Concat(Texts(scene, diagram.Edges[1])), Is.EqualTo(new[] { "[ready]", "[sold]" }));

    var route = diagram.Edges[5];
    for (var i = 1; i < 5; ++i) {
      var box = scene.BoundsOf(diagram.Nodes[i]);
      for (var y = box.Top + 4; y < box.Bottom - 4; y += 3)
        for (var x = box.Left + 4; x < box.Right - 4; x += 3)
          Assert.That(scene.HitTest(new(x, y), 0), Is.Not.SameAs(route), "an edge passes the steps between its ends");
    }

    diagram.Nodes.Add(new("nowhere"));
    Assert.That(diagram.Scene.BoundsOf(diagram.Nodes[^1]).Right, Is.LessThan(diagram.Scene.BoundsOf(diagram.Swimlanes[1]).Left), "what names no lane stands before them");
  }

  [Test]
  public void A_symbol_shows_a_name_only_when_it_has_one() {
    var diagram = DiagramSamples.Bare(DiagramType.StateDiagram);
    diagram.Nodes.AddRange(new DiagramNode("start") { Shape = DiagramNodeShape.InitialState }, new DiagramNode("h", "resume") { Shape = DiagramNodeShape.ShallowHistory }, new DiagramNode("on"));
    diagram.Edges.AddRange(new DiagramEdge("start", "on"), new DiagramEdge("on", "h"), new DiagramEdge("on", "on") { Label = "tick" });
    var scene = Laid(diagram);
    Assert.That(diagram.Nodes.Select(n => string.Join('|', Texts(scene, n))), Is.EqualTo(new[] { "", "resume", "on" }));
  }

  // ---- components, deployment, packages ----

  [Test]
  public void Interfaces_stand_beside_their_component() {
    var diagram = DiagramSamples.Bare(DiagramType.ComponentDiagram);
    diagram.Components.AddRange(new DiagramComponent("a", "A") { ProvidedInterfaces = { "IOne", "ITwo" }, RequiredInterfaces = { "INeed" } }, new DiagramComponent("b", "B") { ProvidedInterfaces = { "IOther" } }, new DiagramComponent("c", "C"));
    diagram.Edges.AddRange(new DiagramEdge("c", "a"), new DiagramEdge("c", "b"));
    var scene = Laid(diagram);
    AssertApart(scene, diagram.Components);
    var texts = scene.TextsOf(diagram.Components[0]).ToDictionary(static t => t.Text, static t => t.Box);
    Assert.That(texts["INeed"].Right, Is.LessThan(texts["A"].Left));
    Assert.That(texts["IOne"].Left, Is.GreaterThan(texts["A"].Right));
    Assert.That(texts["ITwo"].Top, Is.GreaterThanOrEqualTo(texts["IOne"].Bottom - 0.01f));
  }

  [Test]
  public void Deployment_nodes_stand_inside_their_parents_with_their_artifacts() {
    var diagram = DiagramSamples.Bare(DiagramType.DeploymentDiagram);
    diagram.Components.Add(new("app", "shop.dll"));
    diagram.DeploymentNodes.AddRange(
      new DiagramDeploymentNode("inner", "Web server") { ParentId = "outer", ArtifactIds = { "app", "settings.json" } }, new DiagramDeploymentNode("outer", "A server with a name wider than what is in it, by far"),
      new DiagramDeploymentNode("phone", "Phone"), new DiagramDeploymentNode("x") { ParentId = "y" }, new DiagramDeploymentNode("y") { ParentId = "x" }, new DiagramDeploymentNode("lost") { ParentId = "gone" });
    diagram.Edges.AddRange(new DiagramEdge("phone", "inner"), new DiagramEdge("app", "lost"), new DiagramEdge("outer", "phone"));
    var scene = Laid(diagram);
    RectangleF Box(int i) => scene.BoundsOf(diagram.DeploymentNodes[i]);
    Assert.Multiple(() => {
      Assert.That(Box(1).Contains(Box(0)), Is.True);
      Assert.That(Box(0).Contains(scene.BoundsOf(diagram.Components[0])), Is.True);
      Assert.That(Texts(scene, diagram.Components[0]), Does.Contain("shop.dll"));
      Assert.That(Texts(scene, diagram.DeploymentNodes[0]), Does.Contain("settings.json"));
      Assert.That(Overlap(Box(1), Box(2)), Is.False);
      Assert.That(diagram.DeploymentNodes.All(n => !scene.BoundsOf(n).IsEmpty), Is.True, "a circle and a missing parent lose nothing");
      Assert.That(scene.BoundsOf(diagram.Edges[0]).IntersectsWith(RectangleF.Inflate(Box(0), 1, 1)), Is.True);
      Assert.That(Box(0).Contains(scene.BoundsOf(diagram.Edges[0])), Is.False);
      var name = scene.TextsOf(diagram.DeploymentNodes[1]).Single(static t => t.Text.StartsWith("A server", StringComparison.Ordinal)).Box;
      Assert.That(name.Width, Is.GreaterThanOrEqualTo(new DiagramLayoutContext(diagram, new(), new(1, 1), 1).Measure(diagram.DeploymentNodes[1].Name, diagram.Font).Width), "a frame has room for its name");
    });
  }

  [Test]
  public void Packages_nest_by_parent_and_by_what_they_contain() {
    var diagram = DiagramSamples.Bare(DiagramType.PackageDiagram);
    diagram.Packages.AddRange(
      new DiagramPackage("app", "App") { ContainedElements = { "Startup", "data" } }, new DiagramPackage("ui", "UI") { ParentId = "app", ContainedElements = { "Pages" } }, new DiagramPackage("data", "Data"), new DiagramPackage("tests", "Tests"));
    diagram.Edges.AddRange(new DiagramEdge("tests", "app") { Label = "«use»" }, new DiagramEdge("ui", "data"));
    var scene = Laid(diagram);
    RectangleF Box(int i) => scene.BoundsOf(diagram.Packages[i]);
    Assert.Multiple(() => {
      Assert.That(Box(0).Contains(Box(1)) && Box(0).Contains(Box(2)), Is.True);
      Assert.That(Overlap(Box(0), Box(3)), Is.False);
      Assert.That(Texts(scene, diagram.Packages[0]), Is.EquivalentTo(new[] { "App", "Startup" }));
      Assert.That(Texts(scene, diagram.Packages[1]), Is.EqualTo(new[] { "UI", "Pages" }));
      Assert.That(scene.BoundsOf(diagram.Edges[0]).Bottom, Is.LessThan(Box(1).Top), "the arrow ends at the frame");
    });
  }

  [Test]
  public void Nesting_puts_parents_first_and_opens_circles() {
    int[] parents = [1, 2, -1, 3, 5, 4];
    var order = Nesting.Order(parents);
    Assert.That(order, Is.EquivalentTo(new[] { 0, 1, 2, 3, 4, 5 }));
    for (var i = 0; i < parents.Length; ++i)
      if (parents[i] >= 0)
        Assert.That(order.IndexOf(parents[i]), Is.LessThan(order.IndexOf(i)));
    Assert.That(parents[3], Is.EqualTo(-1));
  }

  // ---- communication, overview, timing ----

  [Test]
  public void Communication_numbers_its_messages_and_overview_marks_its_frames() {
    var diagram = DiagramSamples.Bare(DiagramType.CommunicationDiagram);
    diagram.Nodes.Add(new("a"));
    diagram.Edges.AddRange(new DiagramEdge("a", "b") { Label = "open()" }, new DiagramEdge("b", "a"));
    var scene = Laid(diagram);
    Assert.That(diagram.Edges.SelectMany(e => Texts(scene, e)), Is.EqualTo(new[] { "1: open()", "2" }));

    diagram.DiagramType = DiagramType.InteractionOverview;
    Assert.That(Texts(diagram.Scene, diagram.Nodes[0]), Is.EquivalentTo(new[] { "ref", "a" }));
  }

  [Test]
  public void Signals_stand_in_rows_over_one_axis() {
    var diagram = DiagramSamples.Bare(DiagramType.TimingDiagram);
    diagram.Signals.AddRange(
      new DiagramSignal("b", "Second") { Order = 2, Transitions = { new(40, DiagramSignalLevel.Low), new(10, DiagramSignalLevel.High), new(double.NaN, DiagramSignalLevel.High) } },
      new DiagramSignal("a", "First", DiagramSignalType.Bus) { Order = 1, Transitions = { new(0, DiagramSignalLevel.Data, "0x1F"), new(20, DiagramSignalLevel.HighZ), new(30, DiagramSignalLevel.Unknown) } },
      new DiagramSignal("v", "Third", DiagramSignalType.Analog) { Order = 3, Transitions = { new(0, DiagramSignalLevel.Low), new(20, DiagramSignalLevel.Rising), new(40, DiagramSignalLevel.X) } });
    diagram.Lifelines.Add(new("cpu", "Processor"));
    diagram.Activations.Add(new("cpu", 5, 15));
    var scene = Laid(diagram);
    DiagramElement[] rows = [diagram.Signals[1], diagram.Signals[0], diagram.Signals[2], diagram.Lifelines[0]];
    AssertApart(scene, rows);
    Assert.That(rows.Select(r => scene.BoundsOf(r).Top), Is.Ordered.Ascending);
    Assert.That(Texts(scene, rows[0]), Is.EqualTo(new[] { "First", "0x1F" }));
    Assert.That(scene.TextsOf(null).Select(static t => t.Text), Does.Contain("0").And.Contain("40"));
    Assert.That(scene.Bounds.Right, Is.LessThanOrEqualTo(584));
  }

  // ---- entities and data flow ----

  [Test]
  public void An_entity_lists_keys_and_marks_what_must_be_filled_in([Values] DiagramCardinality from, [Values] DiagramCardinality to) {
    var diagram = DiagramSamples.Bare(DiagramType.EntityRelationship);
    diagram.Entities.AddRange(
      new DiagramEntity("c", "Customer") { Attributes = { new("Id", "int", true), new("Mail", "text") { IsUnique = true } } },
      new DiagramEntity("o", "Order") { Attributes = { new("Customer", "int") { IsForeignKey = true, IsNullable = false } } });
    diagram.Relationships.Add(new("c", "o", from, to) { Label = "places" });
    var scene = Laid(diagram);
    Assert.That(Texts(scene, diagram.Entities[0]), Is.EqualTo(new[] { "Customer", "PK", "int", "Id *", "U", "text", "Mail" }));
    Assert.That(Texts(scene, diagram.Entities[1]), Is.EqualTo(new[] { "Order", "FK", "int", "Customer *" }));
    RectangleF customer = scene.BoundsOf(diagram.Entities[0]), order = scene.BoundsOf(diagram.Entities[1]), line = scene.BoundsOf(diagram.Relationships[0]);
    Assert.That((line.Left, line.Right), Is.EqualTo((customer.Right, order.Left)).Within(1f));
    Assert.That(line.Height, Is.GreaterThan(8), "its ends say how many");
  }

  [Test]
  public void Data_flows_between_numbered_processes_stores_and_outsiders() {
    var diagram = DiagramSamples.Bare(DiagramType.DataFlow);
    diagram.DataFlowElements.AddRange(
      new DiagramDataFlowElement("c", "Customer", DiagramDFDType.ExternalEntity) { ProcessNumber = 9 }, new DiagramDataFlowElement("p", "Take") { ProcessNumber = 1 },
      new DiagramDataFlowElement("s", "Orders", DiagramDFDType.DataStore) { ProcessNumber = 2 }, new DiagramDataFlowElement("d", "Slip", DiagramDFDType.DataFlow));
    diagram.Edges.AddRange(new DiagramEdge("c", "p") { Label = "order" }, new DiagramEdge("p", "s"), new DiagramEdge("p", "d"));
    var scene = Laid(diagram);
    AssertApart(scene, diagram.DataFlowElements);
    Assert.That(diagram.DataFlowElements.Select(e => string.Join('|', Texts(scene, e))), Is.EqualTo(new[] { "Customer", "1|Take", "D2|Orders", "Slip" }));
  }

  // ---- what they share ----

  [Test]
  public void Relations_and_messages_are_hit_as_edges_and_the_rest_as_nodes([Values] DiagramType type) {
    var diagram = DiagramSamples.Bare(type);
    DiagramSamples.Fill(diagram);
    Laid(diagram);
    var plot = diagram.PlotArea;
    for (var y = plot.Top; y < plot.Bottom; y += 7)
      for (var x = plot.Left; x < plot.Right; x += 7)
        if (diagram.HitTest(x, y) is { Element: { } element } hit)
          Assert.That(hit.ElementType, Is.EqualTo(element switch {
            DiagramEdge or DiagramClassRelation or DiagramMessage or DiagramRelationship or DiagramRequirementRelation => DiagramHitTestElement.Edge,
            DiagramSankeyLink => DiagramHitTestElement.Link,
            _ => DiagramHitTestElement.Node,
          }), element.ToString());
  }

  [Test]
  public void Boxes_of_one_kind_stand_where_they_say() {
    var diagram = DiagramSamples.Bare(DiagramType.EntityRelationship);
    diagram.Entities.AddRange(new DiagramEntity("a") { Position = new(0.001f, 0.001f) }, new DiagramEntity("b") { Position = new(100, 100) });
    diagram.Relationships.Add(new("a", "b"));
    var scene = Laid(diagram);
    Assert.That(scene.BoundsOf(diagram.Entities[0]).Location, Is.EqualTo(PointF.Empty).Using<PointF>(static (a, b) => Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y) < 0.2f));
    Assert.That(scene.BoundsOf(diagram.Entities[1]).Right, Is.EqualTo(600 - 20 - 16).Within(0.2f));
  }

  [Test]
  public void Many_connected_boxes_are_laid_out_in_reasonable_time([Values(DiagramType.ClassDiagram, DiagramType.StateDiagram, DiagramType.EntityRelationship)] DiagramType type) {
    var diagram = DiagramSamples.Bare(type);
    for (var i = 1; i < 250; ++i) {
      diagram.Edges.Add(new($"n{i / 3}", $"n{i}"));
      diagram.ClassRelations.Add(new($"n{i / 3}", $"n{i}"));
      diagram.Relationships.Add(new($"n{i / 3}", $"n{i}"));
    }

    var watch = System.Diagnostics.Stopwatch.StartNew();
    Laid(diagram);
    Assert.That(watch.Elapsed.TotalSeconds, Is.LessThan(30), "a cap on the steps, not on a quiet machine's speed");
  }
}
