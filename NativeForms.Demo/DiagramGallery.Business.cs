using System.Drawing;
using Hawkynt.NativeForms.Diagrams;

namespace Hawkynt.NativeForms.Demo;

/// <summary>Sample data for hierarchies, sets and the diagrams of business.</summary>
internal static partial class DiagramGallery {
  private static bool ShowBusiness(DiagramControl diagram, DiagramType type) {
    switch (type) {
      case DiagramType.CirclePacking:
        AddTree(diagram,
          ("disk", "Disk", null, 0), ("media", "Media", "disk", 0), ("work", "Work", "disk", 0), ("system", "System", "disk", 0), ("games", "Games", "disk", 96),
          ("photos", "Photos", "media", 120), ("films", "Films", "media", 210), ("music", "Music", "media", 64), ("code", "Code", "work", 38), ("letters", "Letters", "work", 6), ("machines", "Virtual machines", "work", 140), ("mail", "Mail", "work", 22),
          ("programs", "Programs", "system", 54), ("cache", "Caches", "system", 31), ("logs", "Logs", "system", 9));
        return true;
      case DiagramType.OrgChart:
        AddTree(diagram,
          ("ceo", "Helen Brandt\nManaging director", null, 0), ("dev", "Tom Keller\nDevelopment", "ceo", 0), ("sales", "Ines Vogel\nSales", "ceo", 0), ("office", "Paul Neumann\nOffice", "ceo", 0),
          ("app", "Mia Lang\nApplications", "dev", 0), ("ops", "Jan Wolf\nOperations", "dev", 0), ("home", "Eva Roth\nHome market", "sales", 0), ("abroad", "Leo Kurz\nExport", "sales", 0));
        return true;
      case DiagramType.MindMap:
        AddTree(diagram,
          ("trip", "Summer trip", null, 0), ("where", "Where", "trip", 0), ("sea", "By the sea", "where", 0), ("hills", "In the hills", "where", 0), ("lake", "at a lake", "hills", 0), ("how", "How to get there", "trip", 0), ("train", "Train", "how", 0), ("car", "Car", "how", 0),
          ("pack", "What to pack", "trip", 0), ("boots", "Boots", "pack", 0), ("tent", "Tent", "pack", 0), ("camera", "Camera", "pack", 0), ("who", "Who comes along", "trip", 0), ("kids", "Children", "who", 0), ("dog", "The dog", "who", 0), ("cost", "What it costs", "trip", 0), ("budget", "at most 1500", "cost", 0));
        return true;
      case DiagramType.WBS:
        AddTree(diagram,
          ("house", "New house", null, 0), ("plan", "Planning", "house", 0), ("shell", "Shell", "house", 0), ("inside", "Interior", "house", 0), ("draw", "Drawings", "plan", 0), ("permit", "Permit", "plan", 0), ("base", "Foundation", "shell", 0), ("walls", "Walls", "shell", 0), ("roof", "Roof", "shell", 0),
          ("beams", "Beams", "roof", 0), ("tiles", "Tiles", "roof", 0), ("power", "Electricity", "inside", 0), ("water", "Water", "inside", 0), ("floor", "Floors", "inside", 0));
        return true;
      case DiagramType.Fishbone:
        AddTree(diagram,
          ("late", "Parcels arrive late", null, 0), ("people", "People", "late", 0), ("short", "Too few packers", "people", 0), ("ill", "Many ill in winter", "short", 0), ("new", "New staff untrained", "people", 0), ("machine", "Machines", "late", 0), ("belt", "Belt stops often", "machine", 0), ("old", "Worn bearings", "belt", 0), ("scan", "Scanner misreads", "machine", 0),
          ("method", "Method", "late", 0), ("twice", "Orders picked twice", "method", 0), ("paper", "Lists on paper", "method", 0), ("material", "Material", "late", 0), ("box", "Boxes run out", "material", 0), ("around", "Surroundings", "late", 0), ("road", "Road works", "around", 0), ("snow", "Snow", "around", 0), ("measure", "Measurement", "late", 0), ("clock", "Times not recorded", "measure", 0));
        return true;
      case DiagramType.DecisionTree:
        AddTree(diagram,
          ("launch", "Launch the product?", null, 0), ("test", "Test market?", "launch", 0.6), ("wait", "Wait a year", "launch", 0.4), ("good", "Good reviews?", "test", 0.7), ("stop", "Stop", "test", 0.3), ("all", "Sell everywhere", "good", 0.8), ("improve", "Improve first", "good", 0.2));
        return true;
      case DiagramType.VennDiagram:
        diagram.Sets.AddRange(new DiagramSet("a", "Newsletter", 420), new DiagramSet("b", "Shop customers", 310), new DiagramSet("c", "App users", 180));
        diagram.SetIntersections.AddRange(new DiagramSetIntersection(["a", "b"], 130), new DiagramSetIntersection(["b", "c"], 80), new DiagramSetIntersection(["a", "c"], 70), new DiagramSetIntersection(["a", "b", "c"], 40));
        return true;
      case DiagramType.Matrix:
        diagram.Quadrants.Add(new() { TopLeftLabel = "Do first", TopRightLabel = "Plan", BottomLeftLabel = "Fill gaps with", BottomRightLabel = "Leave", XAxisLabel = "Effort", YAxisLabel = "Benefit" });
        diagram.MatrixItems.AddRange(
          new DiagramMatrixItem("a", "Search", 24, 82) { Size = 2 }, new DiagramMatrixItem("b", "Dark theme", 30, 34), new DiagramMatrixItem("c", "New printing", 78, 74) { Size = 3 }, new DiagramMatrixItem("d", "Faster start", 40, 68) { Size = 1.5 },
          new DiagramMatrixItem("e", "Fax support", 84, 14), new DiagramMatrixItem("f", "Spelling", 12, 20) { Size = 0.5 }, new DiagramMatrixItem("g", "Sync", 66, 90) { Size = 2.5 }, new DiagramMatrixItem("h", "Undo", 28, 76));
        return true;
      case DiagramType.SWOT:
        diagram.MatrixItems.AddRange(
          new DiagramMatrixItem("s1", "Well known in the region", 0, 100), new DiagramMatrixItem("s2", "Own workshop with experienced people", 0, 100), new DiagramMatrixItem("s3", "Short ways", 0, 100), new DiagramMatrixItem("w1", "Web shop is slow", 100, 100), new DiagramMatrixItem("w2", "Depends on two suppliers", 100, 100),
          new DiagramMatrixItem("o1", "Repairs are in demand again", 0, 0), new DiagramMatrixItem("o2", "Funding for solar power on the roof", 0, 0), new DiagramMatrixItem("t1", "Chains sell below cost", 100, 0), new DiagramMatrixItem("t2", "Rent rises", 100, 0), new DiagramMatrixItem("t3", "Few apprentices", 100, 0));
        return true;
      case DiagramType.JourneyMap:
        diagram.JourneyStages.AddRange(
          Stage("Look around", 1, ("Customer", "sees an advertisement", 1), ("Customer", "compares prices", 0)), Stage("Buy", 2, ("Customer", "creates an account", -2), ("Customer", "pays", -1), ("Shop", "confirms the order", 1)),
          Stage("Wait", 3, ("Carrier", "names a day", 1), ("Carrier", "comes a day late", -2)), Stage("Use", 4, ("Customer", "unpacks and starts", 2), ("Support", "answers within minutes", 2)));
        return true;
      case DiagramType.BPMN:
        diagram.BPMNElements.AddRange(
          new DiagramBPMNElement("customer", "Customer", DiagramBPMNType.Pool), new DiagramBPMNElement("shop", "Web shop", DiagramBPMNType.Pool) { Position = new(0, 50) },
          new DiagramBPMNElement("office", "Office", DiagramBPMNType.Lane, "shop"), new DiagramBPMNElement("store", "Warehouse", DiagramBPMNType.Lane, "shop") { Position = new(0, 50) },
          new DiagramBPMNElement("start", "Order arrives", DiagramBPMNType.StartEvent, "office"), new DiagramBPMNElement("check", "Check the order", DiagramBPMNType.Task, "office"), new DiagramBPMNElement("stock", "In stock?", DiagramBPMNType.Gateway, "office"),
          new DiagramBPMNElement("decline", "Decline", DiagramBPMNType.Task, "office"), new DiagramBPMNElement("declined", "Declined", DiagramBPMNType.EndEvent, "office"),
          new DiagramBPMNElement("split", null, DiagramBPMNType.Gateway, "store") { GatewayType = DiagramGatewayType.Parallel }, new DiagramBPMNElement("pick", "Pick and pack", DiagramBPMNType.SubProcess, "store"), new DiagramBPMNElement("bill", "Write the invoice", DiagramBPMNType.Task, "office"),
          new DiagramBPMNElement("join", null, DiagramBPMNType.Gateway, "store") { GatewayType = DiagramGatewayType.Parallel }, new DiagramBPMNElement("sent", "Parcel handed over", DiagramBPMNType.IntermediateEvent, "store"), new DiagramBPMNElement("done", "Done", DiagramBPMNType.EndEvent, "store"));
        diagram.Edges.AddRange(
          Arrow("customer", "start", "order"), Arrow("start", "check"), Arrow("check", "stock"), Arrow("stock", "decline", "no"), Arrow("decline", "declined"), Arrow("stock", "split", "yes"), Arrow("split", "pick"), Arrow("split", "bill"), Arrow("pick", "join"), Arrow("bill", "join"), Arrow("join", "sent"), Arrow("sent", "done"));
        return true;
      case DiagramType.Kanban:
        diagram.KanbanColumns.AddRange(new DiagramKanbanColumn("todo", "To do", 1), new DiagramKanbanColumn("doing", "In progress", 2, 2), new DiagramKanbanColumn("review", "Review", 3, 3), new DiagramKanbanColumn("done", "Done", 4));
        diagram.KanbanCards.AddRange(
          new DiagramKanbanCard("1", "Export to PDF", "todo"), new DiagramKanbanCard("2", "Translate the manual into French", "todo", "Eva"), new DiagramKanbanCard("3", "Search with spelling errors", "doing", "Tom") { Color = Color.SteelBlue }, new DiagramKanbanCard("4", "Crash when a printer is missing", "doing", "Mia") { Color = Color.Firebrick },
          new DiagramKanbanCard("5", "Faster start", "doing", "Tom") { Color = Color.SteelBlue }, new DiagramKanbanCard("6", "New icons", "review", "Eva"), new DiagramKanbanCard("7", "Dark theme", "done", "Mia"), new DiagramKanbanCard("8", "Undo in tables", "done", "Tom"));
        return true;
      default:
        return false;
    }

    static DiagramJourneyStage Stage(string name, int order, params (string Actor, string Action, int Score)[] actions) {
      var stage = new DiagramJourneyStage(name, name, order);
      foreach (var (actor, action, score) in actions)
        stage.Actions.Add(new(actor, action, score));
      return stage;
    }
  }

  private static void AddTree(DiagramControl diagram, params (string Id, string Label, string? Parent, double Value)[] nodes) {
    foreach (var (id, label, parent, value) in nodes)
      diagram.HierarchyNodes.Add(new(id, label, value, parent));
  }
}
