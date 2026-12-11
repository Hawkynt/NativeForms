namespace Hawkynt.NativeForms.Design.Tests.Assist;

[TestFixture]
public sealed class AssistantApprovalGateTests {
  private const string SetText = """{ "component": "button1", "property": "Text", "value": "Cancel" }""";

  private static DesignSession Session() => DesignSession.Open(InspectorSamples.Editor, InspectorSamples.EditorCode, designerFileName: "Editor.Designer.cs");

  private static async Task<List<AssistantEvent>> Drain(IAsyncEnumerable<AssistantEvent> run) {
    List<AssistantEvent> events = [];
    await foreach (var e in run)
      events.Add(e);

    return events;
  }

  private static async Task WaitUntil(Func<bool> condition) {
    var deadline = DateTime.UtcNow.AddSeconds(10);
    while (!condition()) {
      if (DateTime.UtcNow > deadline)
        Assert.Fail("Timed out.");

      await Task.Delay(10);
    }
  }

  [Test]
  public async Task Given_AskEveryChangeAndAPropertySet_Then_TheDiffShowsAndNothingChangesUntilApply() {
    var session = Session();
    var before = session.History.Text;
    var gate = new AssistantApprovalGate(session.Commands);
    var view = new AssistantApprovalView(gate);
    gate.Ask = view.AskAsync;
    var fake = new FakeChatProvider().Reply(FakeChatProvider.ToolCall("c1", "property_set", SetText)).Reply(FakeChatProvider.Text("Done."));
    var loop = new AssistantToolLoop(fake, new DesignerCommandTools(session.Commands)) { Approval = gate, Origin = "Assistant pane" };

    var run = Task.Run(() => Drain(loop.RunAsync(ChatMessage.User("Say Cancel."))));
    await WaitUntil(() => view.Current is not null);
    Assert.Multiple(() => {
      Assert.That(session.History.Text, Is.EqualTo(before), "nothing changed while waiting");
      Assert.That(view.FileNames.Single(), Does.StartWith("Editor.Designer.cs (+1 −1)"));
      Assert.That(view.FileDiffs.Single(), Does.Match(@"\n-\s+this\.button1\.Text = ""OK"";").And.Match(@"\n\+\s+this\.button1\.Text = ""Cancel"";"));
      Assert.That(view.Title, Does.StartWith("Assistant pane wants to: Set property (property.set)"));
      Assert.That(run.IsCompleted, Is.False);
    });

    view.Answer(AssistantApprovalChoice.Apply);
    await run;
    Assert.Multiple(() => {
      Assert.That(session.History.Text, Does.Contain("this.button1.Text = \"Cancel\";"));
      Assert.That(view.Current, Is.Null);
      Assert.That(gate.Activity.Entries.Single().Origin, Is.EqualTo("Assistant pane"));
      Assert.That(gate.Activity.Entries.Single().Outcome, Is.EqualTo("applied"));
    });
  }

  [Test]
  public async Task Given_ATurnWithThreeAppliedChanges_Then_OneUndoRevertsAllThree() {
    var session = Session();
    var before = session.History.Text;
    var gate = new AssistantApprovalGate(session.Commands) { Ask = (_, _) => ValueTask.FromResult(AssistantApprovalChoice.Apply) };
    var asked = 0;
    gate.Pending += (_, _) => ++asked;
    var fake = new FakeChatProvider()
      .Reply([.. FakeChatProvider.ToolCall("c1", "property_set", SetText, 0),
        .. FakeChatProvider.ToolCall("c2", "property_set", """{ "component": "label1", "property": "Text", "value": "Name" }""", 1)])
      .Reply(FakeChatProvider.ToolCall("c3", "component_move", """{ "moves": [ { "component": "button1", "x": 120, "y": 20 } ] }"""))
      .Reply(FakeChatProvider.Text("All three done."));
    var loop = new AssistantToolLoop(fake, new DesignerCommandTools(session.Commands)) { Approval = gate };

    await Drain(loop.RunAsync(ChatMessage.User("Three changes.")));
    Assert.Multiple(() => {
      Assert.That(asked, Is.EqualTo(3));
      Assert.That(session.History.Text, Does.Contain("Cancel").And.Contain("\"Name\"").And.Contain("new Point(120, 20)"));
    });
    Assert.That(session.History.Undo());
    Assert.Multiple(() => {
      Assert.That(session.History.Text, Is.EqualTo(before));
      Assert.That(session.History.CanUndo, Is.False);
    });
  }

  [Test]
  public async Task Given_Skip_Then_TheToolResultTellsTheCallerTheUserDeclined() {
    var session = Session();
    var before = session.History.Text;
    var gate = new AssistantApprovalGate(session.Commands) { Ask = (_, _) => ValueTask.FromResult(AssistantApprovalChoice.Skip) };
    var fake = new FakeChatProvider().Reply(FakeChatProvider.ToolCall("c1", "property_set", SetText)).Reply(FakeChatProvider.Text("Ok."));
    var loop = new AssistantToolLoop(fake, new DesignerCommandTools(session.Commands)) { Approval = gate };

    await Drain(loop.RunAsync(ChatMessage.User("x")));
    var result = fake.Requests[1].Messages[^1].Parts.OfType<ChatToolResult>().Single();
    Assert.Multiple(() => {
      Assert.That(result.IsError);
      Assert.That(result.Content, Does.Contain("The user declined this change."));
      Assert.That(session.History.Text, Is.EqualTo(before));
      Assert.That(gate.Activity.Entries.Single().Outcome, Is.EqualTo("declined"));
    });
  }

  [Test]
  public async Task Given_ApplyAll_Then_TheRestOfTheTurnRunsWithoutAsking() {
    var session = Session();
    var asked = 0;
    var gate = new AssistantApprovalGate(session.Commands) {
      Ask = (_, _) => {
        ++asked;
        return ValueTask.FromResult(AssistantApprovalChoice.ApplyAll);
      },
    };
    var fake = new FakeChatProvider()
      .Reply(FakeChatProvider.ToolCall("c1", "property_set", SetText))
      .Reply(FakeChatProvider.ToolCall("c2", "property_set", """{ "component": "label1", "property": "Text", "value": "Name" }"""))
      .Reply(FakeChatProvider.Text("Done."))
      .Reply(FakeChatProvider.ToolCall("c3", "property_set", """{ "component": "label1", "property": "Text", "value": "Other" }"""))
      .Reply(FakeChatProvider.Text("Done again."));
    var loop = new AssistantToolLoop(fake, new DesignerCommandTools(session.Commands)) { Approval = gate };
    await Drain(loop.RunAsync(ChatMessage.User("one")));
    Assert.That(asked, Is.EqualTo(1));
    await Drain(loop.RunAsync(ChatMessage.User("two")));
    Assert.That(asked, Is.EqualTo(2), "Apply all lasts one turn");
  }

  [Test]
  public async Task Given_AReadOnlyCommand_Then_TheGateNeverAsks() {
    var session = Session();
    var gate = new AssistantApprovalGate(session.Commands) { Ask = (_, _) => throw new AssertionException("asked") };
    var fake = new FakeChatProvider().Reply(FakeChatProvider.ToolCall("c1", "form_render", """{ "scale": 1 }""")).Reply(FakeChatProvider.Text("Here."));
    var loop = new AssistantToolLoop(fake, new DesignerCommandTools(session.Commands)) { Approval = gate };
    var events = await Drain(loop.RunAsync(ChatMessage.User("Show me.")));
    Assert.That(events.OfType<AssistantToolExecuted>().Single().Call.Name, Is.EqualTo("form_render"));
  }

  [TestCase(AssistantApprovalMode.AskCodeChanges, false, true)]
  [TestCase(AssistantApprovalMode.ApplyAutomatically, false, false)]
  [TestCase(AssistantApprovalMode.AskEveryChange, true, true)]
  public async Task Given_AMode_Then_TheGateAsksOnlyForWhatItCovers(AssistantApprovalMode mode, bool asksForDesign, bool asksForCode) {
    var session = Session();
    List<string> asked = [];
    var gate = new AssistantApprovalGate(session.Commands) {
      Mode = mode,
      Ask = (change, _) => {
        asked.Add(change.Request.Command.Name + (change.TouchesCode ? ":code" : ""));
        return ValueTask.FromResult(AssistantApprovalChoice.Apply);
      },
    };
    var fake = new FakeChatProvider()
      .Reply([.. FakeChatProvider.ToolCall("c1", "property_set", SetText, 0),
        .. FakeChatProvider.ToolCall("c2", "event_wire", """{ "component": "button1", "event": "Click", "handler": "button1_Click" }""", 1)])
      .Reply(FakeChatProvider.Text("Done."));
    var loop = new AssistantToolLoop(fake, new DesignerCommandTools(session.Commands)) { Approval = gate };
    await Drain(loop.RunAsync(ChatMessage.User("x")));
    Assert.Multiple(() => {
      Assert.That(asked.Contains("property.set"), Is.EqualTo(asksForDesign));
      Assert.That(asked.Contains("event.wire:code"), Is.EqualTo(asksForCode));
      Assert.That(session.History.CodeBehind, Does.Contain("button1_Click"), "both ran");
    });
  }

  [Test]
  public async Task Given_NoWayToAsk_Then_AChangeIsDeclined() {
    var session = Session();
    var before = session.History.Text;
    var gate = new AssistantApprovalGate(session.Commands);
    var fake = new FakeChatProvider().Reply(FakeChatProvider.ToolCall("c1", "property_set", SetText)).Reply(FakeChatProvider.Text("Ok."));
    await Drain(new AssistantToolLoop(fake, new DesignerCommandTools(session.Commands)) { Approval = gate }.RunAsync(ChatMessage.User("x")));
    Assert.That(session.History.Text, Is.EqualTo(before));
  }

  [Test]
  public void Given_CommandsFromTheUserAndAnMcpClient_Then_TheLogNamesTheirOrigins() {
    var session = Session();
    var gate = new AssistantApprovalGate(session.Commands);
    session.Commands.Execute("property.set", SetText);
    using (DesignerCommandOrigin.Use("MCP: test-client"))
      session.Commands.Execute("property.set", """{ "component": "label1", "property": "Text", "value": "Name" }""");

    Assert.Multiple(() => {
      Assert.That(gate.Activity.Entries.Select(e => e.Origin), Is.EqualTo(new[] { DesignerCommandOrigin.User, "MCP: test-client" }));
      Assert.That(gate.Activity.Entries[1].Arguments["component"]!.GetValue<string>(), Is.EqualTo("label1"));
      Assert.That(DesignerCommandOrigin.Current, Is.EqualTo(DesignerCommandOrigin.User), "the scope ended");
    });
  }

  [Test]
  public async Task Given_TwoChangesAtOnce_Then_TheSecondWaitsItsTurnInTheView() {
    var session = Session();
    var gate = new AssistantApprovalGate(session.Commands);
    var view = new AssistantApprovalView(gate);
    var preview = session.Commands.Preview("property.set", SetText);
    var command = session.Commands.Find("property.set")!;
    AssistantPendingChange Change(string id) => new(new(new ChatToolCall(id, "property_set", SetText), command, [], "turn"), preview, "x");

    var first = view.AskAsync(Change("a"), CancellationToken.None);
    var second = view.AskAsync(Change("b"), CancellationToken.None);
    Assert.Multiple(() => {
      Assert.That(view.Current!.Request.Call.Id, Is.EqualTo("a"));
      Assert.That(view.Queued, Is.EqualTo(1));
    });
    view.Answer(AssistantApprovalChoice.Skip);
    Assert.That(await first, Is.EqualTo(AssistantApprovalChoice.Skip));
    Assert.That(view.Current!.Request.Call.Id, Is.EqualTo("b"));
    view.Answer(AssistantApprovalChoice.Apply);
    Assert.Multiple(async () => {
      Assert.That(await second, Is.EqualTo(AssistantApprovalChoice.Apply));
      Assert.That(view.Current, Is.Null);
      Assert.That(view.Title, Is.EqualTo("No change is waiting."));
    });
  }

  [Test]
  public void Given_TheModePicker_Then_ItSetsTheGateMode() {
    var gate = new AssistantApprovalGate(Session().Commands);
    var view = new AssistantApprovalView(gate);
    var picker = view.Controls.OfType<FlowLayoutPanel>().Single().Controls.OfType<ComboBox>().Single();
    picker.SelectedIndex = 2;
    Assert.That(gate.Mode, Is.EqualTo(AssistantApprovalMode.ApplyAutomatically));
  }

  [Test]
  public void Given_TheView_Then_TheButtonsAndPickerHaveARealSize() {
    var view = new AssistantApprovalView(new AssistantApprovalGate(Session().Commands));
    var bar = view.Controls.OfType<FlowLayoutPanel>().Single();
    Assert.Multiple(() => {
      Assert.That(bar.Controls.OfType<Button>().Select(b => b.Text), Is.EqualTo(new[] { "Apply", "Skip", "Apply all" }));
      foreach (Control c in bar.Controls)
        Assert.That(c.Height, Is.GreaterThan(0).And.LessThanOrEqualTo(bar.Height), c.Text);
    });
  }
}
