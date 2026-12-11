using System.Text.Json.Nodes;
using Hawkynt.NativeForms.Design.Tests;

namespace Hawkynt.NativeForms.Design.Tests.Assist;

[TestFixture]
public sealed class AssistantToolLoopTests {
  private static string Transcript(string name) => Path.Combine(TestContext.CurrentContext.TestDirectory, "Assist", "Transcripts", name + ".json");

  private static DesignSession Session() => DesignSession.Open(InspectorSamples.Editor, designerFileName: "Editor.Designer.cs");

  private static async Task<List<AssistantEvent>> Run(AssistantToolLoop loop, string text) {
    List<AssistantEvent> events = [];
    await foreach (var e in loop.RunAsync(ChatMessage.User(text)))
      events.Add(e);

    return events;
  }

  [Test]
  public async Task Given_ATranscriptWithTwoToolCalls_Then_BothRunThroughTheCommandLayerInOrderAndTheTextStreams() {
    var session = Session();
    List<string> executed = [];
    session.Commands.Executed += (_, e) => executed.Add(e.Command.Name);
    var provider = RecordedChatProvider.Load(Transcript("two-tool-calls"));
    var loop = new AssistantToolLoop(provider, new DesignerCommandTools(session.Commands));

    var events = await Run(loop, "Make the button say Cancel and move it to the right.");

    var deltas = events.OfType<AssistantStreamed>().Select(e => e.Event).OfType<ChatTextDelta>().Select(d => d.Text).ToList();
    Assert.Multiple(() => {
      Assert.That(executed, Is.EqualTo(new[] { "property.set", "component.move" }));
      Assert.That(events.OfType<AssistantToolExecuted>().Select(e => e.Call.Id), Is.EqualTo(new[] { "toolu_01", "toolu_02" }));
      Assert.That(session.History.Text, Does.Contain("this.button1.Text = \"Cancel\";"));
      Assert.That(session.History.Text, Does.Contain("this.button1.Location = new Point(120, 20);"));
      Assert.That(deltas, Has.Count.GreaterThan(2), "the final text arrives in pieces");
      Assert.That(string.Concat(deltas), Does.EndWith("Done: the button now says Cancel and sits at 120, 20."));
      Assert.That(events[^1], Is.TypeOf<AssistantTurnCompleted>());
      Assert.That(((AssistantTurnCompleted)events[^1]).Reply.Text, Is.EqualTo("Done: the button now says Cancel and sits at 120, 20."));
      Assert.That(((AssistantTurnCompleted)events[^1]).Usage, Is.EqualTo(new ChatUsage(1900, 100)));
      Assert.That(provider.IsFinished);
      Assert.That(loop.Conversation.Select(m => m.Role), Is.EqualTo(new[] { ChatRole.User, ChatRole.Assistant, ChatRole.User, ChatRole.Assistant }));
    });
  }

  [Test]
  public async Task Given_ATurnWithTwoChanges_Then_OneUndoRevertsTheTurn() {
    var session = Session();
    var before = session.History.Text;
    session.Commands.Execute("property.set", """{ "component": "label1", "property": "Text", "value": "Name" }""");
    var afterUserEdit = session.History.Text;
    var loop = new AssistantToolLoop(RecordedChatProvider.Load(Transcript("two-tool-calls")), new DesignerCommandTools(session.Commands));
    await Run(loop, "Make the button say Cancel and move it to the right.");

    Assert.That(session.History.Undo());
    Assert.Multiple(() => {
      Assert.That(session.History.Text, Is.EqualTo(afterUserEdit), "the turn's two steps are one undo step");
      Assert.That(session.History.Undo());
      Assert.That(session.History.Text, Is.EqualTo(before));
    });
  }

  [Test]
  public async Task Given_AToolInputThatFailsTheSchema_Then_TheToolDoesNotRunAndTheErrorGoesBackToTheModel() {
    var session = Session();
    var before = session.History.Text;
    var executed = 0;
    session.Commands.Executed += (_, _) => ++executed;
    var provider = RecordedChatProvider.Load(Transcript("schema-error"));
    var loop = new AssistantToolLoop(provider, new DesignerCommandTools(session.Commands));

    var events = await Run(loop, "Move the button far right.");

    var refused = events.OfType<AssistantToolRefused>().Single();
    var result = loop.Conversation[2].Parts.OfType<ChatToolResult>().Single();
    Assert.Multiple(() => {
      Assert.That(executed, Is.Zero);
      Assert.That(session.History.Text, Is.EqualTo(before));
      Assert.That(refused.Reason, Does.Contain("moves[0].x: must be an integer, not a string"));
      Assert.That(result.IsError);
      Assert.That(result.ToolCallId, Is.EqualTo("toolu_01"));
      Assert.That(JsonNode.Parse(result.Content)!["error"]!.GetValue<string>(), Does.Contain("moves[0].x"));
      Assert.That(provider.IsFinished, "the model got the error and answered");
    });
  }

  [TestCase("max-tokens", ChatStopReason.MaxTokens, "token limit")]
  [TestCase("refusal", ChatStopReason.Refusal, "declined to continue: The request was declined by the safety system.")]
  public async Task Given_AReplyThatStopsForMaxTokensOrRefusal_Then_PendingToolCallsDoNotRunAndTheUserSeesWhy(string transcript, ChatStopReason reason, string explanation) {
    var session = Session();
    var before = session.History.Text;
    var executed = 0;
    session.Commands.Executed += (_, _) => ++executed;
    var loop = new AssistantToolLoop(RecordedChatProvider.Load(Transcript(transcript)), new DesignerCommandTools(session.Commands));

    var events = await Run(loop, "Change the button.");

    var stopped = (AssistantTurnStopped)events[^1];
    Assert.Multiple(() => {
      Assert.That(executed, Is.Zero);
      Assert.That(session.History.Text, Is.EqualTo(before));
      Assert.That(stopped.Reason, Is.EqualTo(reason));
      Assert.That(stopped.Explanation, Does.Contain(explanation));
      Assert.That(stopped.Explanation, Does.Contain("The tool call in it was not run."));
      Assert.That(stopped.NotRun.Select(c => c.Id), Is.EqualTo(new[] { "toolu_01" }));
      Assert.That(loop.Conversation.SelectMany(m => m.Parts).OfType<ChatToolCall>(), Is.Empty, "no call stays without a result");
    });
  }

  [TestCase("{ \"component\": ", "not valid JSON")]
  [TestCase("[1, 2]", "must be a JSON object")]
  public async Task Given_AnInputThatIsNotAJsonObject_Then_ItIsRefusedBeforeValidation(string input, string reason) {
    var session = Session();
    var fake = new FakeChatProvider()
      .Reply(FakeChatProvider.ToolCall("c1", "property_set", input))
      .Reply(FakeChatProvider.Text("Sorry."));
    var loop = new AssistantToolLoop(fake, new DesignerCommandTools(session.Commands));
    var events = await Run(loop, "x");
    Assert.Multiple(() => {
      Assert.That(events.OfType<AssistantToolRefused>().Single().Reason, Does.Contain(reason));
      Assert.That(session.History.CanUndo, Is.False);
    });
  }

  [Test]
  public async Task Given_AnUnknownTool_Then_TheModelIsToldAndNothingRuns() {
    var fake = new FakeChatProvider()
      .Reply(FakeChatProvider.ToolCall("c1", "format_disk", "{}"))
      .Reply(FakeChatProvider.Text("Ok."));
    var loop = new AssistantToolLoop(fake, new DesignerCommandTools(Session().Commands));
    var events = await Run(loop, "x");
    Assert.Multiple(() => {
      Assert.That(events.OfType<AssistantToolRefused>().Single().Reason, Is.EqualTo("There is no tool 'format_disk'."));
      Assert.That(fake.Requests[1].Messages[^1].Parts.OfType<ChatToolResult>().Single().IsError);
    });
  }

  [Test]
  public async Task Given_TheApprovalDeclines_Then_NothingChangesAndTheModelIsToldTheUserDeclined() {
    var session = Session();
    var before = session.History.Text;
    var fake = new FakeChatProvider()
      .Reply(FakeChatProvider.ToolCall("c1", "property_set", """{ "component": "button1", "property": "Text", "value": "No" }"""))
      .Reply(FakeChatProvider.Text("Understood."));
    var loop = new AssistantToolLoop(fake, new DesignerCommandTools(session.Commands)) { Approval = AssistantApprovals.DeclineAll };
    var events = await Run(loop, "x");
    var result = fake.Requests[1].Messages[^1].Parts.OfType<ChatToolResult>().Single();
    Assert.Multiple(() => {
      Assert.That(session.History.Text, Is.EqualTo(before));
      Assert.That(events.OfType<AssistantToolRefused>().Single().Declined);
      Assert.That(result.Content, Does.Contain("The user declined this change."));
    });
  }

  [Test]
  public async Task Given_ACommandThatRefusesItsArguments_Then_ItsMessageGoesBackAsAnError() {
    var fake = new FakeChatProvider()
      .Reply(FakeChatProvider.ToolCall("c1", "property_set", """{ "component": "nosuch", "property": "Text", "value": "x" }"""))
      .Reply(FakeChatProvider.Text("Ok."));
    var loop = new AssistantToolLoop(fake, new DesignerCommandTools(Session().Commands));
    var events = await Run(loop, "x");
    Assert.That(events.OfType<AssistantToolRefused>().Single().Reason, Does.Contain("nosuch"));
  }

  [Test]
  public async Task Given_AModelThatNeverStopsCallingTools_Then_TheTurnStopsAtTheRoundLimit() {
    var fake = new FakeChatProvider();
    for (var i = 0; i < 3; ++i)
      fake.Reply(FakeChatProvider.ToolCall("c" + i, "history_undo", "{}"));

    var loop = new AssistantToolLoop(fake, new DesignerCommandTools(Session().Commands)) { MaxRounds = 3 };
    var events = await Run(loop, "x");
    Assert.Multiple(() => {
      Assert.That(events[^1], Is.TypeOf<AssistantTurnStopped>());
      Assert.That(((AssistantTurnStopped)events[^1]).Explanation, Does.Contain("3 rounds"));
      Assert.That(fake.Requests, Has.Count.EqualTo(3));
    });
  }

  [Test]
  public async Task Given_AProviderThatFailsBeforeStreaming_Then_TheTurnStopsWithItsMessage() {
    var loop = new AssistantToolLoop(new FailingProvider(), new DesignerCommandTools(Session().Commands));
    var events = await Run(loop, "x");
    var stopped = (AssistantTurnStopped)events.Single();
    Assert.Multiple(() => {
      Assert.That(stopped.Reason, Is.EqualTo(ChatStopReason.Error));
      Assert.That(stopped.Explanation, Does.StartWith("The API key was rejected (401)"));
    });
  }

  [Test]
  public async Task Given_ARequest_Then_ItCarriesTheToolsTheContextAndTheConversation() {
    var fake = new FakeChatProvider().Reply(FakeChatProvider.Text("Hi."));
    var loop = new AssistantToolLoop(fake, new DesignerCommandTools(Session().Commands)) {
      Model = "m1",
      System = "You design forms.",
      StableContext = "schema",
      MaxTokens = 500,
    };
    Assert.That(fake.Requests, Is.Empty, "nothing is sent before a turn starts");
    List<ChatPart> context = [new ChatText("selection: button1")];
    await foreach (var _ in loop.RunAsync(ChatMessage.User("Hello"), context)) { }

    var request = fake.Requests.Single();
    Assert.Multiple(() => {
      Assert.That(request.Model, Is.EqualTo("m1"));
      Assert.That(request.System, Is.EqualTo("You design forms."));
      Assert.That(request.StableContext, Is.EqualTo("schema"));
      Assert.That(request.MaxTokens, Is.EqualTo(500));
      Assert.That(request.VolatileContext, Is.EqualTo(context));
      Assert.That(request.Messages.Single().Text, Is.EqualTo("Hello"));
      Assert.That(request.Tools.Select(t => t.Name), Does.Contain("property_set").And.Contain("form_render"));
      Assert.That(loop.Conversation.SelectMany(m => m.Parts), Has.None.EqualTo(context[0]), "volatile context is not kept");
    });
  }

  private sealed class FailingProvider : IChatProvider {
    public string Name => "failing";
    public Task<IReadOnlyList<ChatModelInfo>> ListModelsAsync(CancellationToken cancellationToken = default) => throw new ChatProviderException(ChatProviderException.Explain(401));
#pragma warning disable CS1998
    public async IAsyncEnumerable<ChatStreamEvent> StreamAsync(ChatRequest request, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default) {
      throw new ChatProviderException(ChatProviderException.Explain(401), null) { StatusCode = 401 };
#pragma warning disable CS0162
      yield break;
    }
  }
}

[TestFixture]
public sealed class ChatProviderTests {
  [Test]
  public void Given_Commands_Then_ToolNamesAreWhatProvidersAccept() {
    var tools = new DesignerCommandTools(DesignSession.Open(InspectorSamples.Editor).Commands);
    Assert.Multiple(() => {
      Assert.That(tools.Definitions.Select(t => t.Name), Has.All.Matches(@"^[a-zA-Z0-9_-]{1,64}$"));
      Assert.That(tools.Find("property_set")?.Name, Is.EqualTo("property.set"));
      Assert.That(tools.Definitions.First(t => t.Name == "property_set").InputSchema, Is.SameAs(tools.Find("property_set")!.Arguments));
    });
    tools.Filter = c => c.Name.StartsWith("form.", StringComparison.Ordinal);
    Assert.Multiple(() => {
      Assert.That(tools.Definitions.Select(t => t.Name), Is.EqualTo(new[] { "form_render" }));
      Assert.That(tools.Find("property_set"), Is.Null);
    });
  }

  [Test]
  public async Task Given_TheFakeProvider_Then_ItAssemblesTheReplyFromItsDeltas() {
    var fake = new FakeChatProvider().Reply([.. FakeChatProvider.Text("Hello there"), .. FakeChatProvider.ToolCall("t", "x", """{"a":1}""")]);
    List<ChatStreamEvent> events = [];
    await foreach (var e in fake.StreamAsync(new() { Model = "m", Messages = [ChatMessage.User("hi")] }))
      events.Add(e);

    var completed = (ChatCompleted)events[^1];
    Assert.Multiple(() => {
      Assert.That(completed.StopReason, Is.EqualTo(ChatStopReason.ToolUse));
      Assert.That(completed.Message.Text, Is.EqualTo("Hello there"));
      Assert.That(completed.Message.ToolCalls.Single(), Is.EqualTo(new ChatToolCall("t", "x", """{"a":1}""")));
      Assert.That(fake.Pending, Is.Zero);
    });
  }

  [TestCase("""{ }""", "no \"replies\"")]
  [TestCase("""{ "replies": [ { "events": [ { "type": "sing" } ] } ] }""", "Unknown event type 'sing'")]
  [TestCase("""{ "replies": [ { "events": [ { "type": "stop", "reason": "bored" } ] } ] }""", "Unknown stop reason 'bored'")]
  [TestCase("""{ "replies": [ { "events": [ { "type": "text", "text": "a" } ] } ] }""", "no \"stop\" event")]
  public void Given_AMalformedTranscript_Then_ReadingOrPlayingItSaysWhy(string json, string message) {
    var error = Assert.CatchAsync(async () => {
      var provider = RecordedChatProvider.Parse(json);
      await foreach (var _ in provider.StreamAsync(new() { Model = "m", Messages = [ChatMessage.User("x")] })) { }
    })!;
    Assert.That(error.Message, Does.Contain(message));
  }

  [Test]
  public void Given_ATranscriptExpectation_Then_ADifferentRequestFails() {
    var provider = RecordedChatProvider.Parse("""{ "replies": [ { "expect": { "lastUserText": "a" }, "events": [ { "type": "stop", "reason": "end_turn" } ] } ] }""");
    Assert.ThrowsAsync<InvalidOperationException>(async () => {
      await foreach (var _ in provider.StreamAsync(new() { Model = "m", Messages = [ChatMessage.User("b")] })) { }
    });
  }

  [Test]
  public void Given_ACatalog_Then_ItCreatesProvidersByKindFromAnExplicitList() {
    var catalog = new ChatProviderCatalog().Add(new FakeFactory("fake")).Add(new FakeFactory("other"));
    string? readId = null;
    var provider = catalog.Create(new() { Kind = "FAKE", Name = "Mine", ApiKeyId = "nf-key-1" }, id => { readId = id; return "key"; });
    Assert.Multiple(() => {
      Assert.That(catalog.Factories.Select(f => f.Kind), Is.EqualTo(new[] { "fake", "other" }));
      Assert.That(provider.Name, Is.EqualTo("Mine:key"));
      Assert.That(readId, Is.EqualTo("nf-key-1"));
      Assert.Throws<InvalidOperationException>(() => catalog.Create(new() { Kind = "none", Name = "x" }, null));
    });
  }

  [TestCase(401, "The API key was rejected (401)")]
  [TestCase(429, "(429)")]
  [TestCase(503, "internal error (503)")]
  public void Given_AnHttpStatus_Then_ItIsExplainedInPlainWords(int status, string text)
    => Assert.That(ChatProviderException.Explain(status), Does.Contain(text));

  private sealed class FakeFactory(string kind) : IChatProviderFactory {
    public string Kind => kind;
    public string DisplayName => kind;
    public string DefaultModel => "fake-model";
    public IChatProvider Create(ChatProviderSettings settings, string? apiKey, HttpClient? http = null) => new FakeChatProvider(settings.Name + ":" + apiKey);
  }
}
