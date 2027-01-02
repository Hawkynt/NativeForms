using System.Net;
using System.Text.Json.Nodes;

namespace Hawkynt.NativeForms.Design.Tests.Assist;

[TestFixture]
public sealed class AnthropicChatProviderTests {
  private const string Key = "sk-ant-api03-test-key-not-real-0000000000";

  private static ChatProviderSettings Settings(string? baseUrl = "https://gateway.example.test/anthropic", Dictionary<string, string>? options = null) => new() {
    Kind = AnthropicChatProviderFactory.KindName,
    Name = "Work",
    BaseUrl = baseUrl,
    Headers = new Dictionary<string, string> { ["X-Team"] = "forms" },
    Options = options ?? [],
  };

  private static (AnthropicChatProvider Provider, ReplayHttpHandler Http) Provider(params string[] fixtures) {
    var http = new ReplayHttpHandler();
    foreach (var fixture in fixtures)
      http.RespondWithFixture(fixture);

    return ((AnthropicChatProvider)new AnthropicChatProviderFactory().Create(Settings(), Key, http.Client()), http);
  }

  private static DesignSession Session() => DesignSession.Open(InspectorSamples.Editor, designerFileName: "Editor.Designer.cs");

  private static async Task<List<AssistantEvent>> Run(AssistantToolLoop loop, string text) {
    List<AssistantEvent> events = [];
    await foreach (var e in loop.RunAsync(ChatMessage.User(text)))
      events.Add(e);

    return events;
  }

  [Test]
  public async Task Given_AStreamedToolCall_Then_ItRunsAfterApprovalAndTheThinkingGoesBackSigned() {
    var session = Session();
    var (provider, http) = Provider("anthropic-tool-call.sse", "anthropic-end-turn.sse");
    var approval = new RecordingApproval();
    var loop = new AssistantToolLoop(provider, new DesignerCommandTools(session.Commands)) { Model = "claude-opus-5-5", Approval = approval };

    var events = await Run(loop, "Make the button say Cancel.");

    var second = JsonNode.Parse(http.Requests[1].Body)!;
    var assistant = second["messages"]![1]!["content"]!.AsArray();
    var results = second["messages"]![2]!["content"]!.AsArray();
    Assert.Multiple(() => {
      Assert.That(approval.Asked, Is.EqualTo(new[] { "property.set" }), "the gate saw the call before it ran");
      Assert.That(session.History.Text, Does.Contain("this.button1.Text = \"Cancel\";"));
      Assert.That(events.OfType<AssistantStreamed>().Select(e => e.Event).OfType<ChatToolInputDelta>().Count(), Is.EqualTo(2), "the input streamed in pieces");
      Assert.That(events.OfType<AssistantStreamed>().Select(e => e.Event).OfType<ChatReasoningDelta>().Single().Text, Does.Contain("Cancel"));
      Assert.That(assistant[0]!["type"]!.GetValue<string>(), Is.EqualTo("thinking"));
      Assert.That(assistant[0]!["signature"]!.GetValue<string>(), Is.EqualTo("EqQBCgIYAhIMsig-1"));
      Assert.That(assistant[2]!["type"]!.GetValue<string>(), Is.EqualTo("tool_use"));
      Assert.That(assistant[2]!["input"]!["value"]!.GetValue<string>(), Is.EqualTo("Cancel"));
      Assert.That(results[0]!["type"]!.GetValue<string>(), Is.EqualTo("tool_result"));
      Assert.That(results[0]!["tool_use_id"]!.GetValue<string>(), Is.EqualTo("toolu_01"));
      Assert.That(((AssistantTurnCompleted)events[^1]).Reply.Text, Is.EqualTo("Done: the button says Cancel."));
      Assert.That(((AssistantTurnCompleted)events[^1]).Usage.CacheReadTokens, Is.EqualTo(4096));
    });
  }

  [Test]
  public async Task Given_ARefusal_Then_NoToolRunsAndTheUserSeesTheExplanation() {
    var session = Session();
    var before = session.History.Text;
    var (provider, _) = Provider("anthropic-refusal.sse");
    var approval = new RecordingApproval();
    var loop = new AssistantToolLoop(provider, new DesignerCommandTools(session.Commands)) { Approval = approval };

    var stopped = (AssistantTurnStopped)(await Run(loop, "Delete the button."))[^1];
    Assert.Multiple(() => {
      Assert.That(stopped.Reason, Is.EqualTo(ChatStopReason.Refusal));
      Assert.That(stopped.Explanation, Does.Contain("This request was declined."));
      Assert.That(approval.Asked, Is.Empty);
      Assert.That(session.History.Text, Is.EqualTo(before));
    });
  }

  [Test]
  public async Task Given_MaxTokensMidToolInput_Then_NoToolRuns() {
    var session = Session();
    var before = session.History.Text;
    var (provider, _) = Provider("anthropic-max-tokens.sse");
    var approval = new RecordingApproval();
    var loop = new AssistantToolLoop(provider, new DesignerCommandTools(session.Commands)) { Approval = approval };

    var stopped = (AssistantTurnStopped)(await Run(loop, "Set the text."))[^1];
    Assert.Multiple(() => {
      Assert.That(stopped.Reason, Is.EqualTo(ChatStopReason.MaxTokens));
      Assert.That(stopped.NotRun.Single().InputJson, Is.EqualTo("{\"component\": \"button1\", \"property\": \"Te"));
      Assert.That(approval.Asked, Is.Empty);
      Assert.That(session.History.Text, Is.EqualTo(before));
    });
  }

  [Test]
  public async Task Given_AnInvalidToolInput_Then_ItIsRejectedBeforeExecution() {
    var session = Session();
    var before = session.History.Text;
    var (provider, http) = Provider("anthropic-invalid-input.sse", "anthropic-end-turn.sse");
    var approval = new RecordingApproval();
    var loop = new AssistantToolLoop(provider, new DesignerCommandTools(session.Commands)) { Approval = approval };

    var events = await Run(loop, "Move it.");
    var result = JsonNode.Parse(http.Requests[1].Body)!["messages"]![2]!["content"]![0]!;
    Assert.Multiple(() => {
      Assert.That(events.OfType<AssistantToolRefused>().Single().Reason, Does.Contain("moves[0].x"));
      Assert.That(approval.Asked, Is.Empty);
      Assert.That(session.History.Text, Is.EqualTo(before));
      Assert.That(result["is_error"]!.GetValue<bool>());
    });
  }

  [Test]
  public async Task Given_ARequest_Then_CacheControlMarksOnlyTheStablePrefix() {
    var (provider, http) = Provider("anthropic-end-turn.sse");
    var request = new ChatRequest {
      Model = "claude-opus-5-5",
      System = "You design forms.",
      StableContext = "Designer schema and project context.",
      Messages = [ChatMessage.User("First"), ChatMessage.Assistant("Ok"), ChatMessage.User("Second")],
      VolatileContext = [new ChatText("Selection: button1"), new ChatImage("image/png", new byte[] { 1, 2, 3 })],
      Tools = [new("property_set", "Set property.", DesignerSchema.Object("Args.", DesignerSchema.Required("value", DesignerSchema.String("V."))))],
    };
    await foreach (var _ in provider.StreamAsync(request)) { }

    var body = JsonNode.Parse(http.Requests[0].Body)!.AsObject();
    var system = body["system"]!.AsArray();
    var last = body["messages"]![2]!["content"]!.AsArray();
    Assert.Multiple(() => {
      Assert.That(system.Count, Is.EqualTo(2));
      Assert.That(system[0]!["cache_control"], Is.Null);
      Assert.That(system[1]!["cache_control"]!["type"]!.GetValue<string>(), Is.EqualTo("ephemeral"));
      Assert.That(body["messages"]!.ToJsonString(), Does.Not.Contain("cache_control"), "nothing volatile is cached");
      Assert.That(body["tools"]!.ToJsonString(), Does.Not.Contain("cache_control"), "the system breakpoint already covers the tools");
      Assert.That(last.Select(p => p!["type"]!.GetValue<string>()), Is.EqualTo(new[] { "text", "text", "image" }), "volatile context comes last");
      Assert.That(body["tools"]![0]!["eager_input_streaming"]!.GetValue<bool>());
      Assert.That(body["tools"]![0]!["input_schema"]!["required"]![0]!.GetValue<string>(), Is.EqualTo("value"));
      Assert.That(body["tool_choice"], Is.Null, "auto, the default");
      Assert.That(body["thinking"]!["type"]!.GetValue<string>(), Is.EqualTo("adaptive"));
      Assert.That(body["stream"]!.GetValue<bool>());
      Assert.That(body["model"]!.GetValue<string>(), Is.EqualTo("claude-opus-5-5"));
    });
  }

  [Test]
  public async Task Given_ACustomBaseUrlAndHeaders_Then_EveryRequestUsesThem() {
    var (provider, http) = Provider("anthropic-models.json", "anthropic-end-turn.sse");
    var models = await provider.ListModelsAsync();
    await foreach (var _ in provider.StreamAsync(new() { Model = "default", Messages = [ChatMessage.User("Hi")] })) { }

    Assert.Multiple(() => {
      Assert.That(models.Select(m => m.Id), Is.EqualTo(new[] { "claude-opus-5-5", "claude-sonnet-5-5" }));
      Assert.That(models[0].DisplayName, Is.EqualTo("Claude Opus 5.5"));
      Assert.That(http.Requests.Select(r => r.Uri.GetLeftPart(UriPartial.Path)), Is.EqualTo(new[] {
        "https://gateway.example.test/anthropic/v1/models", "https://gateway.example.test/anthropic/v1/messages" }));
      Assert.That(http.Requests.Select(r => r.Headers["Authorization"]), Has.All.EqualTo("Bearer " + Key), "the SDK sends the key as a bearer token");
      Assert.That(http.Requests.Select(r => r.Headers["X-Team"]), Has.All.EqualTo("forms"));
      Assert.That(JsonNode.Parse(http.Requests[1].Body)!["model"]!.GetValue<string>(), Is.EqualTo(AnthropicChatProvider.DefaultModel));
    });
  }

  [Test]
  public void Given_ABadKey_Then_A401IsReportedInPlainWords() {
    var http = new ReplayHttpHandler().Respond("""{"type":"error","error":{"type":"authentication_error","message":"invalid x-api-key"}}""", "application/json", HttpStatusCode.Unauthorized);
    var provider = new AnthropicChatProviderFactory().Create(Settings(), "bad", http.Client());
    var error = Assert.ThrowsAsync<ChatProviderException>(() => provider.ListModelsAsync())!;
    Assert.Multiple(() => {
      Assert.That(error.StatusCode, Is.EqualTo(401));
      Assert.That(error.Message, Does.StartWith("The API key was rejected (401)"));
      Assert.That(error.Message, Does.Not.Contain("bad\""));
    });
  }

  [Test]
  public void Given_NoKey_Then_NoAmbientCredentialIsPickedUp() {
    var http = new ReplayHttpHandler().RespondWithFixture("anthropic-models.json");
    Environment.SetEnvironmentVariable("ANTHROPIC_API_KEY", "sk-ant-ambient-key-should-not-be-used");
    try {
      new AnthropicChatProviderFactory().Create(Settings(), null, http.Client()).ListModelsAsync().GetAwaiter().GetResult();
    } finally {
      Environment.SetEnvironmentVariable("ANTHROPIC_API_KEY", null);
    }

    Assert.That(http.Requests[0].Headers.Values, Has.None.Contains("ambient"));
  }

  [Test]
  public void Given_OptionsToOmitThinkingAndSetEffort_Then_TheRequestFollowsThem() {
    var provider = new AnthropicChatProvider(Settings(options: new() { ["thinking"] = "omit", ["effort"] = "high" }), Key, new ReplayHttpHandler().Client());
    var parameters = provider.BuildParameters(new() { Model = "m", Messages = [ChatMessage.User("x")] });
    Assert.Multiple(() => {
      Assert.That(parameters.Thinking, Is.Null);
      Assert.That(parameters.OutputConfig?.Effort?.Raw(), Is.EqualTo("high"));
    });
  }

  private sealed class RecordingApproval : IAssistantApproval {
    public List<string> Asked { get; } = [];

    public ValueTask<AssistantToolDecision> ReviewAsync(AssistantToolRequest request, CancellationToken cancellationToken) {
      this.Asked.Add(request.Command.Name);
      return ValueTask.FromResult(AssistantToolDecision.Run);
    }
  }
}
