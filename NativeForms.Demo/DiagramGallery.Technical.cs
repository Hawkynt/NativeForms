using Hawkynt.NativeForms.Diagrams;

namespace Hawkynt.NativeForms.Demo;

/// <summary>Sample data for the diagrams of architecture and technology.</summary>
internal static partial class DiagramGallery {
  private static bool ShowTechnical(DiagramControl diagram, DiagramType type) {
    switch (type) {
      case DiagramType.C4Context:
        diagram.Nodes.AddRange(
          new DiagramNode("customer", "Customer") { Group = "Person", Description = "Looks for things and buys them." }, new DiagramNode("clerk", "Clerk") { Group = "Person", Description = "Packs and answers questions." },
          new DiagramNode("shop", "Web shop") { Description = "Shows the goods, takes orders and tells how far they are." },
          new DiagramNode("bank", "Bank") { Description = "Collects payments." }, new DiagramNode("mail", "Mail service") { Description = "Sends mails to customers." }, new DiagramNode("stock", "Warehouse system") { Description = "Knows what is where." });
        diagram.Edges.AddRange(Arrow("customer", "shop", "orders from"), Arrow("clerk", "shop", "looks up orders in"), Arrow("clerk", "stock", "books goods in"), Arrow("shop", "bank", "is paid through"), Arrow("shop", "mail", "sends mail with"), Arrow("shop", "stock", "reserves in"));
        return true;
      case DiagramType.C4Container:
        diagram.Nodes.AddRange(
          new DiagramNode("customer", "Customer") { Shape = DiagramNodeShape.Actor, Description = "Buys things." }, new DiagramNode("web", "Web pages") { Group = "Web shop", Description = "What the customer sees." }, new DiagramNode("app", "Mobile app") { Group = "Web shop", Description = "The same on the phone." },
          new DiagramNode("api", "Orders service") { Group = "Web shop", Description = "Checks and keeps orders." }, new DiagramNode("db", "Orders database") { Group = "Web shop", Shape = DiagramNodeShape.Cylinder, Description = "Orders and customers." },
          new DiagramNode("bank", "Bank") { Description = "Collects payments." });
        diagram.Edges.AddRange(Arrow("customer", "web", "uses"), Arrow("customer", "app", "uses"), Arrow("web", "api", "calls, JSON"), Arrow("app", "api", "calls, JSON"), Arrow("api", "db", "reads and writes"), Arrow("api", "bank", "is paid through"));
        return true;
      case DiagramType.C4Component:
        diagram.Nodes.AddRange(
          new DiagramNode("entry", "Order endpoint") { Group = "Minimal API", Description = "Takes orders over HTTP." }, new DiagramNode("check", "Order rules") { Group = "C#", Description = "Decides whether an order can be met." },
          new DiagramNode("pay", "Payment client") { Group = "HttpClient", Description = "Talks to the bank." }, new DiagramNode("repo", "Order store") { Group = "Entity Framework", Description = "Loads and saves orders." },
          new DiagramNode("db", "Orders database") { Group = "PostgreSQL", Shape = DiagramNodeShape.Cylinder }, new DiagramNode("events", "Event publisher") { Group = "RabbitMQ", Description = "Tells others what happened." });
        diagram.Edges.AddRange(Arrow("entry", "check", "asks"), Arrow("check", "pay", "charges by"), Arrow("check", "repo", "saves with"), Arrow("check", "events", "reports to"), Arrow("repo", "db", "SQL"));
        return true;
      case DiagramType.C4Deployment:
        diagram.Nodes.AddRange(
          new DiagramNode("browser", "Web pages") { Group = "The customer's computer", Description = "Runs in the browser." }, new DiagramNode("proxy", "Reverse proxy") { Group = "Web server", Description = "Ends TLS." }, new DiagramNode("api1", "Orders service 1") { Group = "Application server" },
          new DiagramNode("api2", "Orders service 2") { Group = "Application server" }, new DiagramNode("db", "Orders database") { Group = "Database server", Shape = DiagramNodeShape.Cylinder }, new DiagramNode("copy", "Copy of the database") { Group = "Standby server", Shape = DiagramNodeShape.Cylinder });
        diagram.Edges.AddRange(Arrow("browser", "proxy", "HTTPS"), Arrow("proxy", "api1", "HTTP"), Arrow("proxy", "api2", "HTTP"), Arrow("api1", "db", "SQL"), Arrow("api2", "db", "SQL"), Arrow("db", "copy", "copies to"));
        return true;
      case DiagramType.Gitgraph:
        diagram.GitBranches.AddRange(new DiagramGitBranch("main"), new DiagramGitBranch("develop", 1), new DiagramGitBranch("feature/search", 2));
        diagram.GitCommits.AddRange(
          new DiagramGitCommit("8f3a1c", "First version", "main") { TagName = "v1.0" }, new DiagramGitCommit("2b7e90", "Begin the next version", "develop", "8f3a1c"), new DiagramGitCommit("c41d55", "Index the goods", "feature/search", "2b7e90"),
          new DiagramGitCommit("5e02ab", "Correct a price", "main", "8f3a1c"), new DiagramGitCommit("9d6f13", "Take the correction over", "develop", "2b7e90") { Type = DiagramGitCommitType.CherryPick }, new DiagramGitCommit("71ac0e", "Search box", "feature/search", "c41d55"),
          new DiagramGitCommit("b8840d", "Merge the search", "develop", "9d6f13", "71ac0e") { Type = DiagramGitCommitType.Merge }, new DiagramGitCommit("e17c62", "Take the banner back", "develop", "b8840d") { Type = DiagramGitCommitType.Revert },
          new DiagramGitCommit("f0953b", "Second version", "main", "5e02ab", "e17c62") { Type = DiagramGitCommitType.Merge, TagName = "v2.0" });
        return true;
      case DiagramType.Requirement:
        diagram.Requirements.AddRange(
          new DiagramRequirement("R-1", "Search") { Text = "A customer finds goods by words in their name or description.", Type = DiagramRequirementType.FunctionalReq, Risk = "low", VerifyMethod = "demonstration" },
          new DiagramRequirement("R-1.1", "Search speed") { Text = "The first page of results shows within 300 ms.", Type = DiagramRequirementType.PerformanceReq, Risk = "medium", VerifyMethod = "measurement" },
          new DiagramRequirement("R-1.2", "Spelling") { Text = "One wrong letter still finds the word.", Type = DiagramRequirementType.FunctionalReq, Risk = "medium", VerifyMethod = "test" },
          new DiagramRequirement("R-2", "Own servers") { Text = "Customer data stays on machines of the company.", Type = DiagramRequirementType.DesignConstraint, Risk = "high", VerifyMethod = "inspection" });
        diagram.RequirementRelations.AddRange(
          new DiagramRequirementRelation("R-1", "R-1.1"), new DiagramRequirementRelation("R-1", "R-1.2"), new DiagramRequirementRelation("Search index", "R-1.1", DiagramRequirementRelationType.Satisfies),
          new DiagramRequirementRelation("Search index", "R-2", DiagramRequirementRelationType.Satisfies), new DiagramRequirementRelation("Load test", "R-1.1", DiagramRequirementRelationType.Verifies));
        return true;
      case DiagramType.BlockDiagram:
        diagram.Nodes.AddRange(
          new DiagramNode("mic", "Microphone") { Group = "Analog" }, new DiagramNode("amp", "Amplifier") { Group = "Analog" }, new DiagramNode("adc", "A/D converter") { Group = "Digital" }, new DiagramNode("dsp", "Signal processor") { Group = "Digital" },
          new DiagramNode("mem", "Memory") { Group = "Digital" }, new DiagramNode("dac", "D/A converter") { Group = "Digital" }, new DiagramNode("out", "Loudspeaker") { Group = "Analog" });
        diagram.Edges.AddRange(Arrow("mic", "amp"), Arrow("amp", "adc", "0–3 V"), Arrow("adc", "dsp", "24 bit"), Arrow("dsp", "mem"), Arrow("mem", "dsp"), Arrow("dsp", "dac"), Arrow("dac", "out"));
        return true;
      case DiagramType.RackDiagram:
        diagram.Racks.AddRange(new DiagramRack("a", "Rack A", 18), new DiagramRack("b", "Rack B", 18));
        diagram.RackDevices.AddRange(
          new DiagramRackDevice("panel", "Patch panel", "a", 18, 1, "Network"), new DiagramRackDevice("switch", "Switch 48 ports", "a", 17, 1, "Network"), new DiagramRackDevice("wall", "Firewall", "a", 16, 1, "Network"),
          new DiagramRackDevice("web1", "Web 1", "a", 13, 1, "Server"), new DiagramRackDevice("web2", "Web 2", "a", 12, 1, "Server"), new DiagramRackDevice("db", "Database", "a", 8, 4, "Server"),
          new DiagramRackDevice("ups", "UPS", "a", 1, 3, "Power"), new DiagramRackDevice("nas", "Disk shelf 1", "b", 12, 4, "Storage"), new DiagramRackDevice("nas2", "Disk shelf 2", "b", 8, 4, "Storage"),
          new DiagramRackDevice("tape", "Tape library", "b", 4, 2, "Storage"), new DiagramRackDevice("n1", "Node 1", "b", 17, 1, "Server"), new DiagramRackDevice("n2", "Node 2", "b", 17, 1, "Server"), new DiagramRackDevice("ups2", "UPS", "b", 1, 3, "Power"));
        return true;
      case DiagramType.NetworkTopology:
        foreach (var (id, name, area) in new[] {
                   ("switch", "Core switch", "Office"), ("wall", "Firewall", "Edge"), ("pc1", "PC 1", "Office"), ("pc2", "PC 2", "Office"), ("pc3", "PC 3", "Office"), ("balance", "Load balancer", "Data centre"),
                   ("router", "Router", "Edge"), ("net", "Internet", "Edge"), ("web1", "Web server 1", "Data centre"), ("web2", "Web server 2", "Data centre"), ("db", "Database", "Data centre"), ("hub", "Hub", "Office"), ("print", "Printer", "Office"),
                 })
          diagram.Nodes.Add(new(id, name) { Group = area });
        foreach (var (from, to, label) in new[] {
                   ("switch", "wall", "10 GB"), ("wall", "router", null), ("router", "net", "1 GB"), ("switch", "pc1", null), ("switch", "pc2", null), ("switch", "pc3", null), ("switch", "balance", "10 GB"),
                   ("balance", "web1", null), ("balance", "web2", null), ("web1", "db", null), ("web2", "db", null), ("switch", "hub", null), ("hub", "print", null),
                 })
          diagram.Edges.Add(new(from, to) { Label = label });
        return true;
      case DiagramType.PacketDiagram:
        diagram.PacketFields.AddRange(
          new DiagramPacketField("Source port", 16), new DiagramPacketField("Destination port", 16), new DiagramPacketField("Sequence number", 32), new DiagramPacketField("Acknowledgment number", 32),
          new DiagramPacketField("Offset", 4, "5"), new DiagramPacketField("Reserved", 4, "0"), new DiagramPacketField("Flags", 8, "SYN"), new DiagramPacketField("Window", 16), new DiagramPacketField("Checksum", 16), new DiagramPacketField("Urgent pointer", 16), new DiagramPacketField("Data", 1200));
        return true;
      case DiagramType.ByteField:
        diagram.ByteFields.AddRange(
          new DiagramByteField("EN", 0, 0, "1"), new DiagramByteField("Mode", 1, 3, "010"), new DiagramByteField("IRQ", 4, 4, "0"), new DiagramByteField("Clock divider", 8, 15, "0x0F"), new DiagramByteField("Address", 16, 27, "0x3C0"), new DiagramByteField("RDY", 31, 31));
        return true;
      case DiagramType.Waveform:
        diagram.Signals.AddRange(
          new DiagramSignal("sclk", "SCLK", DiagramSignalType.Clock) { Order = 1 }, new DiagramSignal("cs", "CS") { Order = 2, Transitions = { new(0, DiagramSignalLevel.High), new(2, DiagramSignalLevel.Low), new(18, DiagramSignalLevel.High) } },
          new DiagramSignal("mosi", "MOSI", DiagramSignalType.Bus) { Order = 3, Transitions = { new(0, DiagramSignalLevel.X), new(2, DiagramSignalLevel.Data, "command"), new(10, DiagramSignalLevel.Data, "address"), new(18, DiagramSignalLevel.X) } },
          new DiagramSignal("miso", "MISO", DiagramSignalType.Bus) { Order = 4, Transitions = { new(0, DiagramSignalLevel.HighZ), new(10, DiagramSignalLevel.Data, "status"), new(18, DiagramSignalLevel.HighZ) } });
        return true;
      default:
        return false;
    }
  }
}
