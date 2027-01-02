using Hawkynt.NativeForms.Diagrams;

namespace Hawkynt.NativeForms.Demo;

/// <summary>Sample data for the diagrams of UML and of data.</summary>
internal static partial class DiagramGallery {
  private static bool ShowUml(DiagramControl diagram, DiagramType type) {
    switch (type) {
      case DiagramType.ClassDiagram:
        diagram.ClassNodes.AddRange(
          new DiagramClassNode("shape", "Shape", "abstract") {
            Fields = { new("id", "int", DiagramVisibility.Protected), new("Count", "int", DiagramVisibility.Private) { IsStatic = true } },
            Methods = { new("Area", "double") { IsAbstract = true }, new("MoveBy", "void") { Parameters = "dx, dy: int" } },
          },
          new DiagramClassNode("circle", "Circle") { Fields = { new("Radius", "double") }, Methods = { new("Area", "double") } },
          new DiagramClassNode("polygon", "Polygon") { Methods = { new("Area", "double"), new("Close", "void", DiagramVisibility.Internal) } },
          new DiagramClassNode("point", "Point") { Fields = { new("X", "double"), new("Y", "double") } },
          new DiagramClassNode("print", "IPrintable", "interface") { Methods = { new("Print", "void") { Parameters = "page: Page" } } },
          new DiagramClassNode("canvas", "Canvas") { Fields = { new("Shapes", "List<Shape>") } },
          new DiagramClassNode("printer", "Printer") { Methods = { new("Queue", "int") { Parameters = "job: IPrintable" } } });
        diagram.ClassRelations.AddRange(
          new DiagramClassRelation("circle", "shape", DiagramRelationType.Inheritance), new DiagramClassRelation("polygon", "shape", DiagramRelationType.Inheritance),
          new DiagramClassRelation("shape", "print", DiagramRelationType.Implementation), new DiagramClassRelation("point", "polygon", DiagramRelationType.Composition) { FromMultiplicity = "3..*", ToMultiplicity = "1" },
          new DiagramClassRelation("shape", "canvas", DiagramRelationType.Aggregation) { FromMultiplicity = "0..*", ToMultiplicity = "1", Label = "shows" },
          new DiagramClassRelation("printer", "print", DiagramRelationType.Usage));
        return true;
      case DiagramType.ObjectDiagram:
        diagram.ClassNodes.AddRange(
          new DiagramClassNode("order7", "Order") { Fields = { new("number", "4711"), new("date", "2026-12-01") } },
          new DiagramClassNode("ann", "Customer") { Fields = { new("name", "\"Ann Smith\"") } },
          new DiagramClassNode("line1", "OrderLine") { Fields = { new("amount", "2") } },
          new DiagramClassNode("line2", "OrderLine") { Fields = { new("amount", "1") } },
          new DiagramClassNode("lamp", "Product") { Fields = { new("name", "\"Lamp\""), new("price", "39.90") } },
          new DiagramClassNode("bulb", "Product") { Fields = { new("name", "\"Bulb\""), new("price", "4.50") } });
        diagram.ClassRelations.AddRange(
          new DiagramClassRelation("ann", "order7", DiagramRelationType.Association) { Label = "placed" }, new DiagramClassRelation("line1", "order7", DiagramRelationType.Composition),
          new DiagramClassRelation("line2", "order7", DiagramRelationType.Composition), new DiagramClassRelation("line1", "lamp", DiagramRelationType.Association), new DiagramClassRelation("line2", "bulb", DiagramRelationType.Association));
        return true;
      case DiagramType.SequenceDiagram:
        diagram.Lifelines.AddRange(new DiagramLifeline("user", "Customer", "actor"), new DiagramLifeline("shop", "Web shop"), new DiagramLifeline("stock", "Stock", "service"), new DiagramLifeline("bill", "Invoice"), new DiagramLifeline("mail", "Mail", "service"));
        diagram.Messages.AddRange(
          new DiagramMessage("user", "shop", "order(items)", DiagramMessageType.Sync, 1), new DiagramMessage("shop", "shop", "check the items", DiagramMessageType.SelfCall, 2),
          new DiagramMessage("shop", "stock", "reserve(items)", DiagramMessageType.Sync, 3), new DiagramMessage("stock", "shop", "reserved", DiagramMessageType.Return, 4),
          new DiagramMessage("shop", "bill", "items", DiagramMessageType.Create, 5), new DiagramMessage("shop", "mail", "confirm", DiagramMessageType.Async, 6),
          new DiagramMessage("shop", "bill", "archive", DiagramMessageType.Destroy, 7), new DiagramMessage("shop", "user", "order number", DiagramMessageType.Return, 8),
          new DiagramMessage("", "stock", "delivery", DiagramMessageType.Found, 9), new DiagramMessage("mail", "", "newsletter", DiagramMessageType.Lost, 10));
        diagram.Activations.AddRange(new DiagramActivation("shop", 1, 8), new DiagramActivation("shop", 2, 2), new DiagramActivation("stock", 3, 4), new DiagramActivation("bill", 5, 7));
        return true;
      case DiagramType.StateDiagram:
        diagram.Nodes.AddRange(
          new DiagramNode("start") { Shape = DiagramNodeShape.InitialState }, new DiagramNode("idle", "Idle"), new DiagramNode("play", "Playing"), new DiagramNode("pause", "Paused"),
          new DiagramNode("choice") { Shape = DiagramNodeShape.Choice }, new DiagramNode("fault", "Fault"), new DiagramNode("back", "last state") { Shape = DiagramNodeShape.DeepHistory }, new DiagramNode("off") { Shape = DiagramNodeShape.FinalState });
        diagram.Edges.AddRange(
          Arrow("start", "idle"), Arrow("idle", "play", "play"), Arrow("play", "pause", "pause"), Arrow("pause", "play", "play"), Arrow("play", "play", "next"),
          Arrow("play", "choice", "end of list"), Arrow("choice", "idle", "[repeat off]"), Arrow("choice", "fault", "[no disc]"), Arrow("fault", "back", "repaired"), Arrow("fault", "off", "power off"));
        return true;
      case DiagramType.UseCaseDiagram:
        diagram.Actors.AddRange(new DiagramActor("reader", "Reader"), new DiagramActor("staff", "Librarian"), new DiagramActor("pay", "Payment provider", isSystem: true));
        diagram.UseCases.AddRange(
          new DiagramUseCase("find", "Find a book", "Library"), new DiagramUseCase("lend", "Borrow a book", "Library") { ExtensionPoints = { "book is reserved" } },
          new DiagramUseCase("return", "Return a book", "Library"), new DiagramUseCase("login", "Sign in", "Library"), new DiagramUseCase("wait", "Join the waiting list", "Library"),
          new DiagramUseCase("fine", "Pay a fine", "Library"), new DiagramUseCase("stock", "Manage the stock", "Library"));
        diagram.Edges.AddRange(
          new DiagramEdge("reader", "find"), new DiagramEdge("reader", "lend"), new DiagramEdge("reader", "return"), new DiagramEdge("staff", "return"), new DiagramEdge("staff", "stock"),
          Arrow("lend", "login", "include"), Arrow("wait", "lend", "extend"), Arrow("fine", "return", "extend"), new DiagramEdge("fine", "pay"));
        return true;
      case DiagramType.ActivityDiagram:
        diagram.Swimlanes.AddRange(new DiagramSwimlane("customer", "Customer"), new DiagramSwimlane("sales", "Sales"), new DiagramSwimlane("store", "Warehouse"));
        diagram.Nodes.AddRange(
          Step("begin", null, "customer", DiagramNodeShape.InitialState), Step("order", "Place an order", "customer", DiagramNodeShape.Action), Step("check", "Complete?", "sales", DiagramNodeShape.Decision),
          Step("ask", "Answer questions", "customer", DiagramNodeShape.Action), Step("fork", null, "sales", DiagramNodeShape.Fork), Step("bill", "Write the invoice", "sales", DiagramNodeShape.Action),
          Step("pack", "Pack the parcel", "store", DiagramNodeShape.Action), Step("carrier", "Call the carrier", "store", DiagramNodeShape.SendSignal), Step("join", null, "sales", DiagramNodeShape.Join),
          Step("paid", "Payment received", "sales", DiagramNodeShape.AcceptEvent), Step("done", null, "customer", DiagramNodeShape.FinalState));
        diagram.Edges.AddRange(
          Arrow("begin", "order"), Arrow("order", "check"), Arrow("check", "ask", "no"), Arrow("ask", "check"), Arrow("check", "fork", "yes"), Arrow("fork", "bill"), Arrow("fork", "pack"),
          Arrow("pack", "carrier"), Arrow("bill", "join"), Arrow("carrier", "join"), Arrow("join", "paid"), Arrow("paid", "done"));
        return true;
      case DiagramType.ComponentDiagram:
        diagram.Components.AddRange(
          new DiagramComponent("web", "Web shop") { Stereotype = "application", RequiredInterfaces = { "IOrders", "ISearch" } }, new DiagramComponent("orders", "Orders") { Stereotype = "service", ProvidedInterfaces = { "IOrders" }, RequiredInterfaces = { "IPayment" } },
          new DiagramComponent("search", "Search") { Stereotype = "service", ProvidedInterfaces = { "ISearch", "ISuggest" } }, new DiagramComponent("pay", "Payment") { ProvidedInterfaces = { "IPayment" } }, new DiagramComponent("db", "Database") { Stereotype = "storage" });
        diagram.Edges.AddRange(Arrow("web", "orders"), Arrow("web", "search"), Arrow("orders", "pay", "«use»"), Arrow("orders", "db"), Arrow("search", "db", "reads"));
        return true;
      case DiagramType.DeploymentDiagram:
        diagram.Components.Add(new("app", "shop.dll"));
        diagram.DeploymentNodes.AddRange(
          new DiagramDeploymentNode("client", "Customer's phone"), new DiagramDeploymentNode("server", "Server 1"), new DiagramDeploymentNode("iis", "Web server", "execution environment") { ParentId = "server", ArtifactIds = { "app", "settings.json" } },
          new DiagramDeploymentNode("cache", "Cache", "execution environment") { ParentId = "server" }, new DiagramDeploymentNode("data", "Database server") { ArtifactIds = { "orders.mdf" } }, new DiagramDeploymentNode("printer", "Label printer"));
        diagram.Edges.AddRange(new DiagramEdge("client", "iis") { Label = "«HTTPS»" }, new DiagramEdge("iis", "data") { Label = "«TCP/IP»" }, new DiagramEdge("app", "cache"), new DiagramEdge("server", "printer") { Label = "«USB»" });
        return true;
      case DiagramType.PackageDiagram:
        diagram.Packages.AddRange(
          new DiagramPackage("shop", "Shop"), new DiagramPackage("ui", "UI") { ParentId = "shop", ContainedElements = { "Pages", "Controls" } }, new DiagramPackage("domain", "Domain") { ParentId = "shop", ContainedElements = { "Order", "Customer" } },
          new DiagramPackage("data", "Data") { ParentId = "shop" }, new DiagramPackage("tools", "Tools") { Stereotype = "library", ContainedElements = { "Logging", "Json" } }, new DiagramPackage("tests", "Tests"));
        diagram.Edges.AddRange(Arrow("ui", "domain", "«import»"), Arrow("domain", "data", "«access»"), Arrow("data", "tools"), Arrow("tests", "shop", "«use»"));
        return true;
      case DiagramType.CommunicationDiagram:
        diagram.Nodes.AddRange(new DiagramNode("user", "Customer") { Shape = DiagramNodeShape.Actor }, new DiagramNode("form", ":OrderForm"), new DiagramNode("order", "o7 :Order"), new DiagramNode("stock", ":Stock"), new DiagramNode("item", ":OrderLine"));
        diagram.Edges.AddRange(Arrow("user", "form", "submit()"), Arrow("form", "order", "create(items)"), Arrow("order", "item", "add(product)"), Arrow("item", "stock", "reserve()"), Arrow("order", "form", "total"));
        return true;
      case DiagramType.TimingDiagram:
        diagram.Signals.AddRange(
          new DiagramSignal("clk", "Clock", DiagramSignalType.Clock), new DiagramSignal("req", "Request") { Transitions = { new(4, DiagramSignalLevel.High), new(22, DiagramSignalLevel.Low), new(40, DiagramSignalLevel.High), new(52, DiagramSignalLevel.Low) } },
          new DiagramSignal("adr", "Address", DiagramSignalType.Bus) { Transitions = { new(0, DiagramSignalLevel.X), new(8, DiagramSignalLevel.Data, "0x1F00"), new(26, DiagramSignalLevel.HighZ), new(42, DiagramSignalLevel.Data, "0x1F04") } },
          new DiagramSignal("volt", "Supply", DiagramSignalType.Analog) { Transitions = { new(0, DiagramSignalLevel.Low), new(12, DiagramSignalLevel.High), new(44, DiagramSignalLevel.High), new(56, DiagramSignalLevel.HighZ) } });
        diagram.Lifelines.Add(new("cpu", "Processor"));
        diagram.Activations.AddRange(new DiagramActivation("cpu", 6, 24), new DiagramActivation("cpu", 41, 55));
        return true;
      case DiagramType.InteractionOverview:
        diagram.Nodes.AddRange(
          new DiagramNode("start") { Shape = DiagramNodeShape.InitialState }, new DiagramNode("login", "Sign in"), new DiagramNode("known", "Known?") { Shape = DiagramNodeShape.Decision },
          new DiagramNode("register", "Register"), new DiagramNode("order", "Place an order"), new DiagramNode("end") { Shape = DiagramNodeShape.FinalState });
        diagram.Edges.AddRange(Arrow("start", "login"), Arrow("login", "known"), Arrow("known", "register", "no"), Arrow("known", "order", "yes"), Arrow("register", "order"), Arrow("order", "end"));
        return true;
      case DiagramType.EntityRelationship:
        diagram.Entities.AddRange(
          new DiagramEntity("customer", "Customer") { Attributes = { new("Id", "int", true), new("Name", "nvarchar(80)") { IsNullable = false }, new("Mail", "nvarchar(120)") { IsUnique = true } } },
          new DiagramEntity("order", "Order") { Attributes = { new("Id", "int", true), new("CustomerId", "int") { IsForeignKey = true, IsNullable = false }, new("Placed", "datetime") } },
          new DiagramEntity("line", "OrderLine") { Attributes = { new("OrderId", "int", true) { IsForeignKey = true }, new("ProductId", "int", true) { IsForeignKey = true }, new("Amount", "int") { IsNullable = false } } },
          new DiagramEntity("product", "Product") { Attributes = { new("Id", "int", true), new("Title", "nvarchar(80)") { IsNullable = false }, new("Price", "money") } },
          new DiagramEntity("bill", "Invoice") { Attributes = { new("OrderId", "int", true) { IsForeignKey = true }, new("Total", "money") } });
        diagram.Relationships.AddRange(
          new DiagramRelationship("customer", "order", DiagramCardinality.One, DiagramCardinality.ZeroOrMore) { Label = "places" }, new DiagramRelationship("order", "line", DiagramCardinality.One, DiagramCardinality.OneOrMore) { Label = "contains" },
          new DiagramRelationship("product", "line", DiagramCardinality.One, DiagramCardinality.Many), new DiagramRelationship("order", "bill", DiagramCardinality.One, DiagramCardinality.ZeroOrOne));
        return true;
      case DiagramType.DataFlow:
        diagram.DataFlowElements.AddRange(
          new DiagramDataFlowElement("customer", "Customer", DiagramDFDType.ExternalEntity), new DiagramDataFlowElement("take", "Take the order") { ProcessNumber = 1 }, new DiagramDataFlowElement("ship", "Ship the goods") { ProcessNumber = 2 },
          new DiagramDataFlowElement("bill", "Write the invoice") { ProcessNumber = 3 }, new DiagramDataFlowElement("orders", "Orders", DiagramDFDType.DataStore) { ProcessNumber = 1 }, new DiagramDataFlowElement("stock", "Stock", DiagramDFDType.DataStore) { ProcessNumber = 2 },
          new DiagramDataFlowElement("bank", "Bank", DiagramDFDType.ExternalEntity));
        diagram.Edges.AddRange(
          Arrow("customer", "take", "order"), Arrow("take", "orders", "items"), Arrow("orders", "ship", "address"), Arrow("orders", "bill", "prices"), Arrow("ship", "stock", "withdrawal"), Arrow("bill", "bank", "direct debit"));
        return true;
      default:
        return false;
    }
  }

  private static DiagramEdge Arrow(string from, string to, string? label = null) => new(from, to, 1, true) { Label = label };

  private static DiagramNode Step(string id, string? label, string lane, DiagramNodeShape shape) => new(id, label) { Shape = shape, Group = lane };
}
