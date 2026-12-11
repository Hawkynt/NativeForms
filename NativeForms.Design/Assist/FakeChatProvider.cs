using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Hawkynt.NativeForms.Design;

/// <summary>
/// Assembles streamed deltas into the assistant message a <see cref="ChatCompleted"/> carries: text parts,
/// reasoning parts and tool calls in the order they started. Providers whose SDK does not assemble for them,
/// the fake provider and the transcript player use it.
/// </summary>
public sealed class ChatResponseBuilder {
  private readonly List<object> _parts = [];
  private readonly Dictionary<int, (string Id, string Name, StringBuilder Input)> _calls = [];

  /// <summary>Takes one event in; <see cref="ChatCompleted"/> is ignored.</summary>
  public void Add(ChatStreamEvent e) {
    switch (e) {
      case ChatTextDelta text:
        if (_parts.Count > 0 && _parts[^1] is StringBuilder current)
          current.Append(text.Text);
        else
          _parts.Add(new StringBuilder(text.Text));
        break;
      case ChatReasoningDelta reasoning:
        if (_parts.Count > 0 && _parts[^1] is ReasoningText thinking)
          thinking.Text.Append(reasoning.Text);
        else
          _parts.Add(new ReasoningText(new StringBuilder(reasoning.Text)));
        break;
      case ChatToolCallStarted started:
        _calls[started.Index] = (started.Id, started.Name, new StringBuilder());
        _parts.Add(started.Index);
        break;
      case ChatToolInputDelta input when _calls.TryGetValue(input.Index, out var call):
        call.Input.Append(input.Json);
        break;
    }
  }

  /// <summary>Adds a finished part directly (a reasoning block with its provider data).</summary>
  public void AddPart(ChatPart part) {
    ArgumentNullException.ThrowIfNull(part);
    _parts.Add(part);
  }

  /// <summary>The assistant message so far.</summary>
  public ChatMessage Build() {
    List<ChatPart> parts = [];
    foreach (var part in _parts)
      switch (part) {
        case StringBuilder text when text.Length > 0:
          parts.Add(new ChatText(text.ToString()));
          break;
        case ReasoningText reasoning:
          parts.Add(new ChatReasoning(reasoning.Text.ToString()));
          break;
        case int index:
          var call = _calls[index];
          parts.Add(new ChatToolCall(call.Id, call.Name, call.Input.ToString()));
          break;
        case ChatPart finished:
          parts.Add(finished);
          break;
      }

    return new(ChatRole.Assistant, parts);
  }

  private sealed record ReasoningText(StringBuilder Text);
}

/// <summary>
/// A provider that answers from a script instead of the network, for tests and demos: each call to
/// <see cref="StreamAsync"/> plays the next scripted reply. It records every request it received.
/// </summary>
/// <example>
/// <code>
/// var fake = new FakeChatProvider()
///   .Reply(FakeChatProvider.ToolCall("t1", "property_set", """{ "component": "button1", "property": "Text", "value": "OK" }"""))
///   .Reply(FakeChatProvider.Text("Done."));
/// </code>
/// </example>
public sealed class FakeChatProvider : IChatProvider {
  private readonly Queue<IReadOnlyList<ChatStreamEvent>> _replies = new();
  private readonly List<ChatRequest> _requests = [];

  /// <summary>Creates a fake with the given name.</summary>
  public FakeChatProvider(string name = "Fake") => this.Name = name;

  /// <inheritdoc/>
  public string Name { get; }

  /// <summary>The models <see cref="ListModelsAsync"/> returns.</summary>
  public List<ChatModelInfo> Models { get; } = [new("fake-model", "Fake model")];

  /// <summary>Every request received, in order.</summary>
  public IReadOnlyList<ChatRequest> Requests => _requests;

  /// <summary>How many scripted replies are left.</summary>
  public int Pending => _replies.Count;

  /// <summary>Queues a reply: its events, ending with a <see cref="ChatCompleted"/> (added when missing, with the stop reason the parts imply).</summary>
  public FakeChatProvider Reply(params IEnumerable<ChatStreamEvent> events) {
    _replies.Enqueue([.. events]);
    return this;
  }

  /// <summary>Events streaming <paramref name="text"/> in two halves.</summary>
  public static IEnumerable<ChatStreamEvent> Text(string text) {
    var half = text.Length / 2;
    if (half > 0)
      yield return new ChatTextDelta(text[..half]);

    yield return new ChatTextDelta(text[half..]);
  }

  /// <summary>Events of one tool call whose input streams in two halves.</summary>
  public static IEnumerable<ChatStreamEvent> ToolCall(string id, string name, string inputJson, int index = 0) {
    yield return new ChatToolCallStarted(index, id, name);
    var half = inputJson.Length / 2;
    yield return new ChatToolInputDelta(index, inputJson[..half]);
    yield return new ChatToolInputDelta(index, inputJson[half..]);
  }

  /// <inheritdoc/>
  public Task<IReadOnlyList<ChatModelInfo>> ListModelsAsync(CancellationToken cancellationToken = default)
    => Task.FromResult<IReadOnlyList<ChatModelInfo>>([.. this.Models]);

  /// <inheritdoc/>
  public async IAsyncEnumerable<ChatStreamEvent> StreamAsync(ChatRequest request, [EnumeratorCancellation] CancellationToken cancellationToken = default) {
    ArgumentNullException.ThrowIfNull(request);
    _requests.Add(request);
    if (!_replies.TryDequeue(out var events))
      throw new InvalidOperationException("The fake provider has no scripted reply left.");

    var builder = new ChatResponseBuilder();
    foreach (var e in events) {
      cancellationToken.ThrowIfCancellationRequested();
      await Task.Yield();
      if (e is ChatCompleted completed) {
        yield return completed with { Message = completed.Message.Parts.Count > 0 ? completed.Message : builder.Build() };
        yield break;
      }

      builder.Add(e);
      yield return e;
    }

    var message = builder.Build();
    yield return new ChatCompleted(message, message.ToolCalls.Any() ? ChatStopReason.ToolUse : ChatStopReason.EndTurn, new(10, 10));
  }
}

/// <summary>
/// Replays a recorded transcript: a JSON file of replies, each a list of events, so CI runs assistant tests
/// without keys or network. Each request takes the next reply; a reply may state what the request must contain.
/// </summary>
/// <remarks>
/// The format:
/// <code>
/// { "replies": [
///   { "expect": { "lastUserText": "Rename the button", "toolResults": 0 },
///     "events": [
///       { "type": "text", "text": "Sure." },
///       { "type": "tool_call", "index": 0, "id": "t1", "name": "property_set" },
///       { "type": "tool_input", "index": 0, "json": "{ \"component\": \"button1\", " },
///       { "type": "tool_input", "index": 0, "json": "\"property\": \"Text\", \"value\": \"OK\" }" },
///       { "type": "stop", "reason": "tool_use", "usage": { "input": 120, "output": 40 } } ] } ] }
/// </code>
/// Event types: <c>text</c>, <c>reasoning</c>, <c>tool_call</c>, <c>tool_input</c>, <c>stop</c> (reason
/// <c>end_turn</c>, <c>tool_use</c>, <c>max_tokens</c>, <c>refusal</c>, <c>error</c>; optional <c>detail</c>).
/// </remarks>
public sealed class RecordedChatProvider : IChatProvider {
  private readonly List<JsonObject> _replies;
  private int _next;

  private RecordedChatProvider(string name, List<JsonObject> replies) {
    this.Name = name;
    _replies = replies;
  }

  /// <inheritdoc/>
  public string Name { get; }

  /// <summary>How many replies have been played.</summary>
  public int Played => _next;

  /// <summary>Whether every reply has been played.</summary>
  public bool IsFinished => _next == _replies.Count;

  /// <summary>Reads a transcript.</summary>
  /// <exception cref="FormatException">The text is not a transcript.</exception>
  public static RecordedChatProvider Parse(string json, string name = "Recorded") {
    ArgumentNullException.ThrowIfNull(json);
    JsonNode? root;
    try {
      root = JsonNode.Parse(json);
    } catch (JsonException e) {
      throw new FormatException("The transcript is not valid JSON: " + e.Message, e);
    }

    if (root?["replies"] is not JsonArray replies)
      throw new FormatException("The transcript has no \"replies\" array.");

    return new(name, [.. replies.Select((r, i) => r as JsonObject ?? throw new FormatException($"Reply {i} is not an object."))]);
  }

  /// <summary>Reads a transcript file.</summary>
  public static RecordedChatProvider Load(string path) => Parse(File.ReadAllText(path), Path.GetFileNameWithoutExtension(path));

  /// <inheritdoc/>
  public Task<IReadOnlyList<ChatModelInfo>> ListModelsAsync(CancellationToken cancellationToken = default)
    => Task.FromResult<IReadOnlyList<ChatModelInfo>>([new("recorded", "Recorded transcript")]);

  /// <inheritdoc/>
  public async IAsyncEnumerable<ChatStreamEvent> StreamAsync(ChatRequest request, [EnumeratorCancellation] CancellationToken cancellationToken = default) {
    ArgumentNullException.ThrowIfNull(request);
    if (_next >= _replies.Count)
      throw new InvalidOperationException($"The transcript '{this.Name}' has only {_replies.Count} replies.");

    var reply = _replies[_next++];
    Expect(reply["expect"] as JsonObject, request, _next - 1);
    var builder = new ChatResponseBuilder();
    foreach (var node in reply["events"] as JsonArray ?? []) {
      cancellationToken.ThrowIfCancellationRequested();
      await Task.Yield();
      var e = Read(node as JsonObject ?? throw new FormatException("An event is not an object."));
      if (e is ChatCompleted completed) {
        yield return completed with { Message = builder.Build() };
        yield break;
      }

      builder.Add(e);
      yield return e;
    }

    throw new FormatException($"Reply {_next - 1} of '{this.Name}' has no \"stop\" event.");
  }

  private static void Expect(JsonObject? expect, ChatRequest request, int reply) {
    if (expect is null)
      return;

    var lastUser = request.Messages.LastOrDefault(m => m.Role == ChatRole.User);
    if (expect["lastUserText"]?.GetValue<string>() is { } text && lastUser?.Text != text)
      throw new InvalidOperationException($"Reply {reply}: expected the last user text '{text}', got '{lastUser?.Text}'.");

    if (expect["toolResults"]?.GetValue<int>() is { } count && (lastUser?.Parts.OfType<ChatToolResult>().Count() ?? 0) != count)
      throw new InvalidOperationException($"Reply {reply}: expected {count} tool results in the last user message.");

    if (expect["toolErrors"]?.GetValue<int>() is { } errors && (lastUser?.Parts.OfType<ChatToolResult>().Count(r => r.IsError) ?? 0) != errors)
      throw new InvalidOperationException($"Reply {reply}: expected {errors} failed tool results in the last user message.");
  }

  private static ChatStreamEvent Read(JsonObject e) {
    string S(string name) => e[name]?.GetValue<string>() ?? throw new FormatException($"A '{e["type"]}' event needs \"{name}\".");
    int I(string name) => e[name]?.GetValue<int>() ?? 0;
    return S("type") switch {
      "text" => new ChatTextDelta(S("text")),
      "reasoning" => new ChatReasoningDelta(S("text")),
      "tool_call" => new ChatToolCallStarted(I("index"), S("id"), S("name")),
      "tool_input" => new ChatToolInputDelta(I("index"), S("json")),
      "stop" => new ChatCompleted(new(ChatRole.Assistant, []), Reason(S("reason")),
        new(e["usage"]?["input"]?.GetValue<long>() ?? 0, e["usage"]?["output"]?.GetValue<long>() ?? 0), e["detail"]?.GetValue<string>()),
      var other => throw new FormatException($"Unknown event type '{other}'."),
    };
  }

  private static ChatStopReason Reason(string reason) => reason switch {
    "end_turn" => ChatStopReason.EndTurn,
    "tool_use" => ChatStopReason.ToolUse,
    "max_tokens" => ChatStopReason.MaxTokens,
    "refusal" => ChatStopReason.Refusal,
    "error" => ChatStopReason.Error,
    _ => throw new FormatException($"Unknown stop reason '{reason}'."),
  };
}
