using System.Linq;
using Hawkynt.NativeForms.Diagrams;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests.Diagrams;

/// <summary>Data for every <see cref="DiagramType"/>, and a diagram on a headless form.</summary>
internal static class DiagramSamples {
  public static HeadlessCanvasPeer Realize(DiagramControl diagram, out HeadlessBackend backend) {
    backend = new HeadlessBackend();
    var form = new Form { Bounds = new(0, 0, 900, 700) };
    form.Controls.Add(diagram);
    Application.Run(form, backend);
    return backend.Created.OfType<HeadlessCanvasPeer>().First();
  }

  /// <summary>A diagram with data for its type and nothing around the plot.</summary>
  public static DiagramControl Bare(DiagramType type, int width = 600, int height = 400) => new() {
    Bounds = new(0, 0, width, height),
    DiagramType = type,
    ShowLegend = false,
  };

  /// <summary>Adds data that every type finds its part in.</summary>
  public static void Fill(DiagramControl diagram) {
    diagram.Nodes.AddRange(
      new DiagramNode("start", "Start") { Shape = DiagramNodeShape.Ellipse, Group = "Control" },
      new DiagramNode("read", "Read the order", 3) { Shape = DiagramNodeShape.Parallelogram, Group = "Input" },
      new DiagramNode("ok", "Complete?", 2) { Shape = DiagramNodeShape.Diamond, Group = "Control" },
      new DiagramNode("store", "Orders") { Shape = DiagramNodeShape.Cylinder },
      new DiagramNode("end", "End") { Shape = DiagramNodeShape.Ellipse });
    diagram.Edges.AddRange(
      new DiagramEdge("start", "read", 1, directed: true),
      new DiagramEdge("read", "ok", 4, directed: true),
      new DiagramEdge("ok", "store", 2, directed: true) { Label = "yes" },
      new DiagramEdge("ok", "read", 1, directed: true) { Label = "no" },
      new DiagramEdge("store", "end", 1, directed: true));
    diagram.SankeyLinks.AddRange(
      new DiagramSankeyLink("Coal", "Power", 30),
      new DiagramSankeyLink("Gas", "Power", 20),
      new DiagramSankeyLink("Gas", "Heat", 25),
      new DiagramSankeyLink("Power", "Homes", 28),
      new DiagramSankeyLink("Power", "Industry", 22),
      new DiagramSankeyLink("Heat", "Homes", 25));
    diagram.HierarchyNodes.AddRange(
      new DiagramHierarchyNode("root", "Company"),
      new DiagramHierarchyNode("dev", "Development", "root"),
      new DiagramHierarchyNode("sales", "Sales", "root"),
      new DiagramHierarchyNode("ui", "User interface", "dev"),
      new DiagramHierarchyNode("core", "Core", "dev"),
      new DiagramHierarchyNode("eu", "Europe", "sales"));
    diagram.ClassNodes.AddRange(
      new DiagramClassNode("shape", "Shape", "abstract") { Fields = { new("id", "int", DiagramVisibility.Protected) }, Methods = { new("Area", "double") { IsAbstract = true } } },
      new DiagramClassNode("circle", "Circle") { Fields = { new("Radius", "double"), new("Count", "int") { IsStatic = true } } },
      new DiagramClassNode("canvas", "Canvas"));
    diagram.ClassRelations.AddRange(
      new DiagramClassRelation("circle", "shape", DiagramRelationType.Inheritance),
      new DiagramClassRelation("shape", "canvas", DiagramRelationType.Aggregation) { FromMultiplicity = "0..*", ToMultiplicity = "1", Label = "shows" });
    diagram.Lifelines.AddRange(new DiagramLifeline("user", "User", "actor"), new DiagramLifeline("shop", "Shop"), new DiagramLifeline("bill", "Invoice"));
    diagram.Messages.AddRange(
      new DiagramMessage("user", "shop", "order", DiagramMessageType.Sync, 1), new DiagramMessage("shop", "shop", "check", DiagramMessageType.SelfCall, 2),
      new DiagramMessage("shop", "bill", null, DiagramMessageType.Create, 3), new DiagramMessage("shop", "user", "done", DiagramMessageType.Return, 4));
    diagram.Activations.Add(new("shop", 1, 4));
    diagram.Actors.AddRange(new DiagramActor("reader", "Reader"), new DiagramActor("bank", "Bank", isSystem: true));
    diagram.UseCases.AddRange(new DiagramUseCase("lend", "Borrow a book", "Library"), new DiagramUseCase("pay", "Pay a fine", "Library") { ExtensionPoints = { "late" } });
    diagram.Swimlanes.AddRange(new DiagramSwimlane("Control"), new DiagramSwimlane("Input"));
    diagram.Components.AddRange(new DiagramComponent("web", "Web") { RequiredInterfaces = { "IOrders" } }, new DiagramComponent("api", "Orders") { ProvidedInterfaces = { "IOrders" } });
    diagram.DeploymentNodes.AddRange(new DiagramDeploymentNode("server", "Server"), new DiagramDeploymentNode("iis", "Web server") { ParentId = "server", ArtifactIds = { "web", "settings.json" } }, new DiagramDeploymentNode("phone", "Phone"));
    diagram.Packages.AddRange(new DiagramPackage("app", "App"), new DiagramPackage("ui", "UI") { ParentId = "app", ContainedElements = { "Pages" } }, new DiagramPackage("data", "Data"));
    diagram.Signals.AddRange(
      new DiagramSignal("clk", "Clock", DiagramSignalType.Clock), new DiagramSignal("req", "Request") { Transitions = { new(2, DiagramSignalLevel.High), new(5, DiagramSignalLevel.Low) } },
      new DiagramSignal("bus", "Data", DiagramSignalType.Bus) { Transitions = { new(1, DiagramSignalLevel.X), new(3, DiagramSignalLevel.Data, "0x1F") } });
    diagram.Entities.AddRange(
      new DiagramEntity("customer", "Customer") { Attributes = { new("Id", "int", true) } },
      new DiagramEntity("order", "Order") { Attributes = { new("Id", "int", true), new("CustomerId", "int") { IsForeignKey = true } } });
    diagram.Relationships.Add(new("customer", "order") { Label = "places" });
    diagram.DataFlowElements.AddRange(
      new DiagramDataFlowElement("start", "Customer", DiagramDFDType.ExternalEntity), new DiagramDataFlowElement("read", "Take the order") { ProcessNumber = 1 },
      new DiagramDataFlowElement("store", "Orders", DiagramDFDType.DataStore) { ProcessNumber = 1 });
    diagram.GitBranches.AddRange(new DiagramGitBranch("main"), new DiagramGitBranch("work", 1));
    diagram.GitCommits.AddRange(
      new DiagramGitCommit("a1", "Begin", "main"), new DiagramGitCommit("b2", "Try", "work", "a1"), new DiagramGitCommit("c3", "More", "main", "a1") { TagName = "v1.0" },
      new DiagramGitCommit("d4", "Join", "main", "c3", "b2") { Type = DiagramGitCommitType.Merge });
    diagram.Requirements.AddRange(
      new DiagramRequirement("R1", "Fast", "An answer takes no longer than a second.") { Type = DiagramRequirementType.PerformanceReq, Risk = "high", VerifyMethod = "test" }, new DiagramRequirement("R2", "Search"));
    diagram.RequirementRelations.AddRange(new DiagramRequirementRelation("R1", "R2"), new DiagramRequirementRelation("Index", "R1", DiagramRequirementRelationType.Satisfies));
    diagram.Racks.AddRange(new DiagramRack("r1", "Rack 1", 12), new DiagramRack("r2", null, 8));
    diagram.RackDevices.AddRange(new DiagramRackDevice("sw", "Switch", "r1", 12, 1, "switch"), new DiagramRackDevice("db", "Database", "r1", 1, 4, "server"), new DiagramRackDevice("web", "Web", "r2", 2, 2, "server"));
    diagram.PacketFields.AddRange(new DiagramPacketField("Source port", 16), new DiagramPacketField("Target port", 16), new DiagramPacketField("Sequence", 32, "1"), new DiagramPacketField("Data", 700));
    diagram.ByteFields.AddRange(new DiagramByteField("Mode", 0, 2, "010"), new DiagramByteField("On", 7, 7));
    diagram.Sets.AddRange(new DiagramSet("a", "Readers", 10), new DiagramSet("b", "Writers", 6), new DiagramSet("c", "Editors", 3));
    diagram.SetIntersections.Add(new(["a", "b"], 2, "Both"));
    diagram.Quadrants.Add(new() { TopLeftLabel = "Now", XAxisLabel = "Effort", YAxisLabel = "Benefit" });
    diagram.MatrixItems.AddRange(new DiagramMatrixItem("m1", "Search", 20, 80), new DiagramMatrixItem("m2", "Print", 70, 30) { Size = 2 });
    diagram.JourneyStages.AddRange(new DiagramJourneyStage("look", "Look") { Actions = { new("Customer", "searches", 1) } }, new DiagramJourneyStage("buy", "Buy") { Actions = { new("Customer", "pays", -2) } });
    diagram.BPMNElements.AddRange(
      new DiagramBPMNElement("pool", "Shop", DiagramBPMNType.Pool), new DiagramBPMNElement("lane", "Office", DiagramBPMNType.Lane, "pool"), new DiagramBPMNElement("start", "Begin", DiagramBPMNType.StartEvent, "lane"),
      new DiagramBPMNElement("read", "Read", DiagramBPMNType.Task, "lane"), new DiagramBPMNElement("ok", "Good?", DiagramBPMNType.Gateway, "lane"), new DiagramBPMNElement("store", "Store", DiagramBPMNType.SubProcess, "lane"), new DiagramBPMNElement("end", null, DiagramBPMNType.EndEvent, "lane"));
    diagram.KanbanColumns.AddRange(new DiagramKanbanColumn("todo", "To do"), new DiagramKanbanColumn("done", "Done", 1, 1));
    diagram.KanbanCards.AddRange(new DiagramKanbanCard("k1", "Search", "todo", "Eva"), new DiagramKanbanCard("k2", "Print", "done"));
  }
}
