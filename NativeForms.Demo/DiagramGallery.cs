using Hawkynt.NativeForms.Diagrams;

namespace Hawkynt.NativeForms.Demo;

/// <summary>Sample data for every type of <see cref="DiagramControl"/>.</summary>
internal static partial class DiagramGallery {
  /// <summary>Shows a type with data that suits it.</summary>
  public static void Show(DiagramControl diagram, DiagramType type) {
    diagram.Clear();
    diagram.ResetZoom();
    diagram.DiagramType = type;
    diagram.Title = type switch {
      DiagramType.Sankey => "Energy from source to use",
      DiagramType.Chord => "Trade between regions",
      DiagramType.Arc => "Who writes to whom",
      DiagramType.Network => "Services and what they call",
      DiagramType.Tree => "Species",
      DiagramType.Dendrogram => "Languages by likeness",
      DiagramType.ClassDiagram => "Shapes of a drawing program",
      DiagramType.SequenceDiagram => "Ordering in a web shop",
      DiagramType.StateDiagram => "A disc player",
      DiagramType.UseCaseDiagram => "A library",
      DiagramType.ActivityDiagram => "From order to payment",
      DiagramType.ComponentDiagram => "Parts of a web shop",
      DiagramType.DeploymentDiagram => "Where the web shop runs",
      DiagramType.ObjectDiagram => "One order",
      DiagramType.PackageDiagram => "Layers of a web shop",
      DiagramType.CommunicationDiagram => "Submitting an order",
      DiagramType.TimingDiagram => "A read cycle",
      DiagramType.InteractionOverview => "A visit to the shop",
      DiagramType.EntityRelationship => "Tables of a web shop",
      DiagramType.DataFlow => "What happens to an order",
      DiagramType.C4Context => "A web shop and its surroundings",
      DiagramType.C4Container => "What the web shop consists of",
      DiagramType.C4Component => "Inside the orders service",
      DiagramType.C4Deployment => "Where the web shop runs",
      DiagramType.Gitgraph => "Two versions of a program",
      DiagramType.Requirement => "What a search must do",
      DiagramType.BlockDiagram => "A hearing aid",
      DiagramType.RackDiagram => "The server room",
      DiagramType.NetworkTopology => "The network of an office",
      DiagramType.PacketDiagram => "A TCP segment",
      DiagramType.ByteField => "A control register",
      DiagramType.Waveform => "A transfer over SPI",
      DiagramType.CirclePacking => "What fills the disk",
      DiagramType.OrgChart => "Who leads whom",
      DiagramType.MindMap => "Thoughts about a holiday",
      DiagramType.WBS => "Building a house",
      DiagramType.VennDiagram => "Who we reach",
      DiagramType.Fishbone => "Why parcels are late",
      DiagramType.DecisionTree => "Whether to launch",
      DiagramType.Matrix => "What to build next",
      DiagramType.SWOT => "A bicycle shop",
      DiagramType.JourneyMap => "Buying a bicycle online",
      DiagramType.BPMN => "From order to parcel",
      DiagramType.Kanban => "The current sprint",
      _ => "An order",
    };
    if (ShowUml(diagram, type) || ShowTechnical(diagram, type) || ShowBusiness(diagram, type))
      return;

    switch (type) {
      case DiagramType.Sankey:
        diagram.SankeyLinks.AddRange(
          new DiagramSankeyLink("Coal", "Power plants", 48), new DiagramSankeyLink("Gas", "Power plants", 26),
          new DiagramSankeyLink("Gas", "Heating", 31), new DiagramSankeyLink("Wind", "Grid", 22),
          new DiagramSankeyLink("Solar", "Grid", 14), new DiagramSankeyLink("Power plants", "Grid", 41),
          new DiagramSankeyLink("Power plants", "Losses", 33), new DiagramSankeyLink("Grid", "Industry", 37),
          new DiagramSankeyLink("Grid", "Homes", 29), new DiagramSankeyLink("Grid", "Losses", 11),
          new DiagramSankeyLink("Heating", "Homes", 31));
        break;
      case DiagramType.Chord:
        diagram.SankeyLinks.AddRange(
          new DiagramSankeyLink("Asia", "Europe", 38), new DiagramSankeyLink("Asia", "North America", 34),
          new DiagramSankeyLink("Europe", "North America", 27), new DiagramSankeyLink("Europe", "Asia", 22),
          new DiagramSankeyLink("North America", "Asia", 17), new DiagramSankeyLink("South America", "Asia", 12),
          new DiagramSankeyLink("Africa", "Europe", 14), new DiagramSankeyLink("South America", "North America", 9),
          new DiagramSankeyLink("Africa", "Asia", 8));
        break;
      case DiagramType.Arc:
        foreach (var (name, team) in new[] { ("Ada", "Design"), ("Ben", "Design"), ("Cleo", "Build"), ("Dan", "Build"), ("Eva", "Build"), ("Finn", "Support"), ("Gina", "Support"), ("Hugo", "Sales") })
          diagram.Nodes.Add(new(name) { Group = team });
        diagram.Edges.AddRange(
          new DiagramEdge("Ada", "Ben", 6), new DiagramEdge("Ada", "Cleo", 3), new DiagramEdge("Ben", "Eva", 2), new DiagramEdge("Cleo", "Dan", 5),
          new DiagramEdge("Dan", "Eva", 4), new DiagramEdge("Eva", "Finn", 2), new DiagramEdge("Finn", "Gina", 6), new DiagramEdge("Ada", "Hugo", 1),
          new DiagramEdge("Gina", "Hugo", 3), new DiagramEdge("Cleo", "Gina", 1));
        break;
      case DiagramType.Network:
        foreach (var (id, size, group) in new[] {
                   ("Web shop", 9, "Front"), ("Mobile app", 6, "Front"), ("Gateway", 10, "Core"), ("Orders", 7, "Core"), ("Payments", 6, "Core"),
                   ("Stock", 5, "Core"), ("Search", 4, "Core"), ("Mail", 3, "Helpers"), ("Audit", 2, "Helpers"), ("Orders DB", 5, "Data"), ("Stock DB", 4, "Data"), ("Index", 3, "Data"),
                 })
          diagram.Nodes.Add(new(id, size: size) { Group = group });
        diagram.Edges.AddRange(
          new DiagramEdge("Web shop", "Gateway", 5, true), new DiagramEdge("Mobile app", "Gateway", 3, true), new DiagramEdge("Gateway", "Orders", 4, true),
          new DiagramEdge("Gateway", "Search", 3, true), new DiagramEdge("Orders", "Payments", 2, true), new DiagramEdge("Orders", "Stock", 2, true),
          new DiagramEdge("Orders", "Orders DB", 4, true), new DiagramEdge("Stock", "Stock DB", 3, true), new DiagramEdge("Search", "Index", 3, true),
          new DiagramEdge("Payments", "Audit", 1, true), new DiagramEdge("Orders", "Mail", 1, true), new DiagramEdge("Payments", "Mail", 1, true) { Label = "receipt" });
        break;
      case DiagramType.Tree:
        diagram.HierarchyNodes.AddRange(
          Item("Animals"), Item("Vertebrates", "Animals"), Item("Invertebrates", "Animals"), Item("Mammals", "Vertebrates"), Item("Birds", "Vertebrates"),
          Item("Fish", "Vertebrates"), Item("Insects", "Invertebrates"), Item("Molluscs", "Invertebrates"), Item("Whales", "Mammals"), Item("Cats", "Mammals"),
          Item("Owls", "Birds"), Item("Beetles", "Insects"), Item("Butterflies and moths", "Insects"));
        break;
      case DiagramType.Dendrogram:
        diagram.HierarchyNodes.AddRange(
          Item("Indo-European"), Item("Germanic", "Indo-European"), Item("Romance", "Indo-European"), Item("West Germanic", "Germanic"), Item("English", "West Germanic"),
          Item("German", "West Germanic"), Item("Dutch", "West Germanic"), Item("Swedish", "Germanic"), Item("Danish", "Germanic"), Item("Iberian", "Romance"),
          Item("Spanish", "Iberian"), Item("Portuguese", "Iberian"), Item("French", "Romance"), Item("Italian", "Romance"));
        break;
      default:
        diagram.Nodes.AddRange(
          new DiagramNode("start", "Order received") { Shape = DiagramNodeShape.Ellipse }, new DiagramNode("enter", "Enter the items") { Shape = DiagramNodeShape.ManualInput },
          new DiagramNode("stock", "In stock?") { Shape = DiagramNodeShape.Diamond }, new DiagramNode("buy", "Order from supplier"),
          new DiagramNode("db", "Orders") { Shape = DiagramNodeShape.Cylinder }, new DiagramNode("bill", "Invoice") { Shape = DiagramNodeShape.Document },
          new DiagramNode("ship", "Pack and ship"), new DiagramNode("end", "Done") { Shape = DiagramNodeShape.Ellipse });
        diagram.Edges.AddRange(
          new DiagramEdge("start", "enter", 1, true), new DiagramEdge("enter", "stock", 1, true), new DiagramEdge("stock", "buy", 1, true) { Label = "no" },
          new DiagramEdge("buy", "stock", 1, true) { Label = "delivered" }, new DiagramEdge("stock", "db", 1, true) { Label = "yes" }, new DiagramEdge("db", "bill", 1, true),
          new DiagramEdge("db", "ship", 1, true), new DiagramEdge("bill", "end", 1, true), new DiagramEdge("ship", "end", 1, true));
        break;
    }
  }

  private static DiagramHierarchyNode Item(string name, string? parent = null) => new(name, parentId: parent);
}
