using System.Net;
using System.Text.Json.Nodes;

#pragma warning disable OPENAI001 // BuildResponses returns the SDK's evaluation-only Responses options.

namespace Hawkynt.NativeForms.Design.Tests.Assist;

[TestFixture]
public sealed class OpenAIChatProviderTests {
  private const string Key = "sk-proj-test-key-not-real-000000000000";
  private const string BaseUrl = "https://llm.example.test/v1";

  private static ChatProviderSettings Settings(string api, string? baseUrl = BaseUrl, Dictionary<string, string>? options = null) => new() {
    Kind = OpenAIChatProviderFactory.KindName,
    Name = "Gateway",
    BaseUrl = baseUrl,
    Headers = new Dictionary<string, string> { ["X-Team"] = "forms" },
    Options = new Dictionary<string, string>(options ?? []) { ["api"] = api },
  };

  private static (OpenAIChatProvider Provider, ReplayHttpHandler Http) Provider(string api, params string[] fixtures) {
    var http = new ReplayHttpHandler();
    foreach (var fixture in fixtures)
      http.RespondWithFixture(fixture);

    return ((OpenAIChatProvider)new OpenAIChatProviderFactory().Create(Settings(api), Key, http.Client()), http);
  }

  private static DesignSession Session() => DesignSession.Open(InspectorSamples.Editor, designerFileName: "Editor.Designer.cs");

  private static async Task<List<AssistantEvent>> Run(AssistantToolLoop loop, string text) {
    List<AssistantEvent> events = [];
    await foreach (var e in loop.RunAsync(ChatMessage.User(text)))
      events.Add(e);

    return events;
  }

  private static IEnumerable<ChatStreamEvent> Streamed(List<AssistantEvent> events) => events.OfType<AssistantStreamed>().Select(e => e.Event);

  [Test]
  public async Task Given_ChatCompletions_When_AToolCallStreams_Then_ItRunsAndItsResultGoesBackAsAToolMessage() {
    var session = Session();
    var (provider, http) = Provider("chat", "openai-chat-tool-call.sse", "openai-chat-text.sse");
    var approval = new RecordingApproval();
    var loop = new AssistantToolLoop(provider, new DesignerCommandTools(session.Commands)) { Model = "gpt-5", System = "You design forms.", Approval = approval };

    var events = await Run(loop, "Make the button say Cancel.");

    var second = JsonNode.Parse(http.Requests[1].Body)!["messages"]!.AsArray();
    var done = (AssistantTurnCompleted)events[^1];
    Assert.Multiple(() => {
      Assert.That(approval.Asked, Is.EqualTo(new[] { "property.set" }));
      Assert.That(session.History.Text, Does.Contain("this.button1.Text = \"Cancel\";"));
      Assert.That(Streamed(events).OfType<ChatToolInputDelta>().Count(), Is.EqualTo(2), "the arguments streamed in pieces");
      Assert.That(string.Concat(Streamed(events).OfType<ChatTextDelta>().Select(d => d.Text)), Is.EqualTo("Setting the text.Done: the button says Cancel."));
      Assert.That(second.Select(m => m!["role"]!.GetValue<string>()), Is.EqualTo(new[] { "system", "user", "assistant", "tool" }));
      Assert.That(second[2]!["tool_calls"]![0]!["id"]!.GetValue<string>(), Is.EqualTo("call_01"));
      Assert.That(second[2]!["tool_calls"]![0]!["function"]!["name"]!.GetValue<string>(), Is.EqualTo("property_set"));
      Assert.That(second[3]!["tool_call_id"]!.GetValue<string>(), Is.EqualTo("call_01"));
      Assert.That(done.Reply.Text, Is.EqualTo("Done: the button says Cancel."));
      Assert.That(done.Usage.CacheReadTokens, Is.EqualTo(2048));
      Assert.That(done.Usage.InputTokens, Is.EqualTo(1200 - 1024 + 1300 - 1024), "cached tokens are not counted twice");
    });
  }

  [Test]
  public async Task Given_ChatCompletions_When_TheReplyHitsTheLengthLimit_Then_NoToolRuns() {
    var session = Session();
    var before = session.History.Text;
    var (provider, _) = Provider("chat", "openai-chat-length.sse");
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
  public async Task Given_ChatCompletions_Then_TheRequestCarriesToolsImagesAndTheStablePrefixFirst() {
    var (provider, http) = Provider("chat", "openai-chat-text.sse");
    await foreach (var _ in provider.StreamAsync(Request())) { }

    var body = JsonNode.Parse(http.Requests[0].Body)!.AsObject();
    var messages = body["messages"]!.AsArray();
    var last = messages[^1]!["content"]!.AsArray();
    Assert.Multiple(() => {
      Assert.That(messages.Select(m => m!["role"]!.GetValue<string>()), Is.EqualTo(new[] { "system", "system", "user", "assistant", "user" }));
      Assert.That(messages[0]!["content"]!.ToJsonString(), Does.Contain("You design forms."));
      Assert.That(last.Select(p => p!["type"]!.GetValue<string>()), Is.EqualTo(new[] { "text", "text", "image_url" }), "volatile context comes last");
      Assert.That(last[2]!["image_url"]!["url"]!.GetValue<string>(), Does.StartWith("data:image/png;base64,AQID"));
      Assert.That(body["tools"]![0]!["type"]!.GetValue<string>(), Is.EqualTo("function"));
      Assert.That(body["tools"]![0]!["function"]!["name"]!.GetValue<string>(), Is.EqualTo("property_set"));
      Assert.That(body["tools"]![0]!["function"]!["parameters"]!["required"]![0]!.GetValue<string>(), Is.EqualTo("value"));
      Assert.That(body["stream"]!.GetValue<bool>());
      Assert.That(body["model"]!.GetValue<string>(), Is.EqualTo("gpt-5"));
      Assert.That(body["max_completion_tokens"]!.GetValue<int>(), Is.EqualTo(16000));
    });
  }

  [Test]
  public async Task Given_TheResponsesApi_When_AToolCallStreams_Then_ItRunsAndTheReasoningGoesBackEncrypted() {
    var session = Session();
    var (provider, http) = Provider("responses", "openai-responses-tool-call.sse", "openai-responses-text.sse");
    var approval = new RecordingApproval();
    var loop = new AssistantToolLoop(provider, new DesignerCommandTools(session.Commands)) { Model = "gpt-5", System = "You design forms.", Approval = approval };

    var events = await Run(loop, "Make the button say Cancel.");

    var second = JsonNode.Parse(http.Requests[1].Body)!.AsObject();
    var input = second["input"]!.AsArray();
    var done = (AssistantTurnCompleted)events[^1];
    Assert.Multiple(() => {
      Assert.That(http.Requests.Select(r => r.Uri.AbsolutePath), Has.All.EqualTo("/v1/responses"));
      Assert.That(approval.Asked, Is.EqualTo(new[] { "property.set" }));
      Assert.That(session.History.Text, Does.Contain("this.button1.Text = \"Cancel\";"));
      Assert.That(Streamed(events).OfType<ChatToolInputDelta>().Count(), Is.EqualTo(2));
      Assert.That(Streamed(events).OfType<ChatReasoningDelta>().Single().Text, Does.Contain("Cancel"));
      Assert.That(second["store"]!.GetValue<bool>(), Is.False, "stateless: the whole conversation is sent");
      Assert.That(second["instructions"]!.GetValue<string>(), Is.EqualTo("You design forms."));
      Assert.That(second["include"]![0]!.GetValue<string>(), Is.EqualTo("reasoning.encrypted_content"));
      Assert.That(input.Select(i => i!["type"]?.GetValue<string>()), Is.EqualTo(new[] { "message", "reasoning", "function_call", "function_call_output" }));
      Assert.That(input[1]!["encrypted_content"]!.GetValue<string>(), Is.EqualTo("gAAAAB-encrypted-reasoning-01"));
      Assert.That(input[2]!["call_id"]!.GetValue<string>(), Is.EqualTo("call_01"));
      Assert.That(input[3]!["call_id"]!.GetValue<string>(), Is.EqualTo("call_01"));
      Assert.That(done.Reply.Text, Is.EqualTo("Done: the button says Cancel."));
      Assert.That(done.Usage.CacheReadTokens, Is.EqualTo(2560));
    });
  }

  [Test]
  public async Task Given_TheResponsesApi_When_TheReplyIsIncomplete_Then_NoToolRuns() {
    var session = Session();
    var before = session.History.Text;
    var (provider, _) = Provider("responses", "openai-responses-length.sse");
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
  public async Task Given_TheResponsesApi_Then_TheRequestCarriesToolsAndImagesWithTheVolatileContextLast() {
    var (provider, http) = Provider("responses", "openai-responses-text.sse");
    await foreach (var _ in provider.StreamAsync(Request())) { }

    var body = JsonNode.Parse(http.Requests[0].Body)!.AsObject();
    var input = body["input"]!.AsArray();
    var last = input[^1]!["content"]!.AsArray();
    Assert.Multiple(() => {
      Assert.That(body["instructions"]!.GetValue<string>(), Is.EqualTo("You design forms.\n\nDesigner schema and project context."));
      Assert.That(input.Select(i => i!["role"]?.GetValue<string>()), Is.EqualTo(new[] { "user", "assistant", "user" }));
      Assert.That(last.Select(p => p!["type"]!.GetValue<string>()), Is.EqualTo(new[] { "input_text", "input_text", "input_image" }));
      Assert.That(last[2]!["image_url"]!.GetValue<string>(), Does.StartWith("data:image/png;base64,AQID"));
      Assert.That(body["tools"]![0]!["type"]!.GetValue<string>(), Is.EqualTo("function"));
      Assert.That(body["tools"]![0]!["name"]!.GetValue<string>(), Is.EqualTo("property_set"));
      Assert.That(body["tools"]![0]!["parameters"]!["required"]![0]!.GetValue<string>(), Is.EqualTo("value"));
      Assert.That(body["stream"]!.GetValue<bool>());
      Assert.That(body["max_output_tokens"]!.GetValue<int>(), Is.EqualTo(16000));
    });
  }

  [TestCase("chat", "openai-chat-text.sse", "/v1/chat/completions")]
  [TestCase("responses", "openai-responses-text.sse", "/v1/responses")]
  public async Task Given_ACustomBaseUrlAndHeaders_Then_EveryRequestUsesThem(string api, string fixture, string path) {
    var (provider, http) = Provider(api, "openai-models.json", fixture);
    var models = await provider.ListModelsAsync();
    await foreach (var _ in provider.StreamAsync(new() { Model = "default", Messages = [ChatMessage.User("Hi")] })) { }

    Assert.Multiple(() => {
      Assert.That(models.Select(m => m.Id), Is.EqualTo(new[] { "gpt-5", "local-coder" }));
      Assert.That(http.Requests.Select(r => r.Uri.GetLeftPart(UriPartial.Path)), Is.EqualTo(new[] { BaseUrl + "/models", "https://llm.example.test" + path }));
      Assert.That(http.Requests.Select(r => r.Headers["Authorization"]), Has.All.EqualTo("Bearer " + Key));
      Assert.That(http.Requests.Select(r => r.Headers["X-Team"]), Has.All.EqualTo("forms"));
      Assert.That(JsonNode.Parse(http.Requests[1].Body)!["model"]!.GetValue<string>(), Is.EqualTo(OpenAIChatProvider.DefaultModel));
    });
  }

  [Test]
  public void Given_NoApiOption_Then_OpenAIUsesResponsesAndOtherEndpointsChatCompletions() {
    var factory = new OpenAIChatProviderFactory();
    var openAI = (OpenAIChatProvider)factory.Create(new() { Kind = "openai", Name = "OpenAI" }, Key);
    var local = (OpenAIChatProvider)factory.Create(new() { Kind = "openai", Name = "Local", BaseUrl = "http://localhost:11434/v1" }, null);
    Assert.Multiple(() => {
      Assert.That(openAI.UsesResponsesApi, Is.True);
      Assert.That(local.UsesResponsesApi, Is.False);
    });
  }

  [Test]
  public void Given_ABadKey_Then_A401IsReportedInPlainWords() {
    var http = new ReplayHttpHandler().Respond("""{"error":{"message":"Incorrect API key provided.","type":"invalid_request_error","code":"invalid_api_key"}}""", "application/json", HttpStatusCode.Unauthorized);
    var provider = new OpenAIChatProviderFactory().Create(Settings("chat"), "bad", http.Client());
    var error = Assert.ThrowsAsync<ChatProviderException>(() => provider.ListModelsAsync())!;
    Assert.Multiple(() => {
      Assert.That(error.StatusCode, Is.EqualTo(401));
      Assert.That(error.Message, Is.EqualTo("The API key was rejected (401): check the key in the provider settings: Incorrect API key provided."));
    });
  }

  [Test]
  public async Task Given_NoKey_Then_NoAuthorizationHeaderAndNoAmbientCredential() {
    var http = new ReplayHttpHandler().RespondWithFixture("openai-models.json");
    Environment.SetEnvironmentVariable("OPENAI_API_KEY", "sk-ambient-key-should-not-be-used");
    try {
      await new OpenAIChatProviderFactory().Create(Settings("chat", "http://localhost:11434/v1"), null, http.Client()).ListModelsAsync();
    } finally {
      Environment.SetEnvironmentVariable("OPENAI_API_KEY", null);
    }

    Assert.Multiple(() => {
      Assert.That(http.Requests[0].Headers.ContainsKey("Authorization"), Is.False);
      Assert.That(http.Requests[0].Headers.Values, Has.None.Contains("ambient"));
    });
  }

  [Test]
  public void Given_AnEffortOption_Then_BothApisAskForIt() {
    var options = new Dictionary<string, string> { ["effort"] = "high" };
    var chat = new OpenAIChatProvider(Settings("chat", options: options), Key, new ReplayHttpHandler().Client());
    var responses = new OpenAIChatProvider(Settings("responses", options: options), Key, new ReplayHttpHandler().Client());
    var request = new ChatRequest { Model = "m", Messages = [ChatMessage.User("x")] };
    Assert.Multiple(() => {
      Assert.That(chat.BuildChat(request).Options.ReasoningEffortLevel?.ToString(), Is.EqualTo("high"));
      Assert.That(responses.BuildResponses(request).ReasoningOptions?.ReasoningEffortLevel?.ToString(), Is.EqualTo("high"));
    });
  }

  private static ChatRequest Request() => new() {
    Model = "gpt-5",
    System = "You design forms.",
    StableContext = "Designer schema and project context.",
    Messages = [ChatMessage.User("First"), ChatMessage.Assistant("Ok"), ChatMessage.User("Second")],
    VolatileContext = [new ChatText("Selection: button1"), new ChatImage("image/png", new byte[] { 1, 2, 3 })],
    Tools = [new("property_set", "Set property.", DesignerSchema.Object("Args.", DesignerSchema.Required("value", DesignerSchema.String("V."))))],
  };

  private sealed class RecordingApproval : IAssistantApproval {
    public List<string> Asked { get; } = [];

    public ValueTask<AssistantToolDecision> ReviewAsync(AssistantToolRequest request, CancellationToken cancellationToken) {
      this.Asked.Add(request.Command.Name);
      return ValueTask.FromResult(AssistantToolDecision.Run);
    }
  }
}
