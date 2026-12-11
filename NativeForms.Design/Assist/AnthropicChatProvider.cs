using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Anthropic;
using Anthropic.Exceptions;
using Anthropic.Models.Messages;

namespace Hawkynt.NativeForms.Design;

/// <summary>
/// Creates <see cref="AnthropicChatProvider"/>s: kind <c>anthropic</c>, the Messages API through the official
/// Anthropic C# SDK, default model <c>claude-opus-5-5</c>.
/// </summary>
public sealed class AnthropicChatProviderFactory : IChatProviderFactory {
  /// <summary>The kind settings name: <c>anthropic</c>.</summary>
  public const string KindName = "anthropic";

  /// <inheritdoc/>
  public string Kind => KindName;

  /// <inheritdoc/>
  public string DisplayName => "Anthropic Messages API";

  /// <inheritdoc/>
  public string DefaultModel => AnthropicChatProvider.DefaultModel;

  /// <inheritdoc/>
  public IChatProvider Create(ChatProviderSettings settings, string? apiKey, HttpClient? http = null) => new AnthropicChatProvider(settings, apiKey, http);
}

/// <summary>
/// The Anthropic Messages API as an <see cref="IChatProvider"/>, on the official Anthropic C# SDK: streamed
/// replies with adaptive thinking (summarized, so the pane can show it), client tools with
/// <c>eager_input_streaming</c> so tool inputs show while they are written, <c>tool_choice</c> left at
/// <c>auto</c>, and prompt caching of the stable prefix: one <c>cache_control</c> breakpoint on the last stable
/// system block, which covers the tools, the system prompt and the stable context. The conversation and the
/// volatile context come after it. Thinking blocks go back unchanged with their signatures.
/// </summary>
/// <remarks>
/// Options (<see cref="ChatProviderSettings.Options"/>): <c>thinking</c> = <c>adaptive</c> (default) or
/// <c>omit</c> (for models or gateways without adaptive thinking); <c>effort</c> = <c>low</c> … <c>max</c>.
/// </remarks>
public sealed class AnthropicChatProvider : IChatProvider {
  /// <summary>The model used when the settings name none: <c>claude-opus-5-5</c>.</summary>
  public const string DefaultModel = "claude-opus-5-5";

  private readonly AnthropicClient _client;
  private readonly ChatProviderSettings _settings;

  /// <summary>Creates a provider; nothing is sent until it is used.</summary>
  /// <param name="settings">The provider entry: base URL, headers, options.</param>
  /// <param name="apiKey">The API key, read from the OS secret store.</param>
  /// <param name="http">The HTTP client to send through (tests replay recorded responses), or <see langword="null"/>.</param>
  public AnthropicChatProvider(ChatProviderSettings settings, string? apiKey, HttpClient? http = null) {
    ArgumentNullException.ThrowIfNull(settings);
    _settings = settings;
    _client = new AnthropicClient {
      ApiKey = apiKey,
      BaseUrl = string.IsNullOrWhiteSpace(settings.BaseUrl) ? "https://api.anthropic.com" : settings.BaseUrl!,
      HttpClient = http ?? new HttpClient(),
      MaxRetries = 2,
    };
    _client = (AnthropicClient)_client.WithOptions(o => o with { ExtraHeaders = Headers(settings) });
  }

  /// <inheritdoc/>
  public string Name => _settings.Name;

  /// <inheritdoc/>
  public async Task<IReadOnlyList<ChatModelInfo>> ListModelsAsync(CancellationToken cancellationToken = default) {
    List<ChatModelInfo> models = [];
    try {
      var page = await _client.Models.List(cancellationToken: cancellationToken);
      while (true) {
        foreach (var model in page.Items)
          models.Add(new(model.ID, string.IsNullOrEmpty(model.DisplayName) ? model.ID : model.DisplayName));

        if (!page.HasNext())
          break;

        page = await page.Next(cancellationToken);
      }
    } catch (Exception e) when (Failure(e) is { } failure) {
      throw failure;
    }

    return models;
  }

  /// <inheritdoc/>
  public async IAsyncEnumerable<ChatStreamEvent> StreamAsync(ChatRequest request, [EnumeratorCancellation] CancellationToken cancellationToken = default) {
    ArgumentNullException.ThrowIfNull(request);
    var parameters = this.BuildParameters(request);
    var blocks = new SortedDictionary<long, Block>();
    var toolCalls = 0;
    var stop = ChatStopReason.EndTurn;
    string? detail = null;
    long input = 0, output = 0, cacheRead = 0, cacheWrite = 0;
    var started = false;
    string? failure = null;

    var stream = _client.Messages.CreateStreaming(parameters, cancellationToken).GetAsyncEnumerator(cancellationToken);
    try {
      while (true) {
        RawMessageStreamEvent e;
        try {
          if (!await stream.MoveNextAsync())
            break;

          e = stream.Current;
        } catch (Exception ex) when (Failure(ex) is { } error) {
          if (!started)
            throw error;

          failure = error.Message;
          break;
        }

        started = true;
        if (e.TryPickStart(out var start)) {
          input = start.Message.Usage.InputTokens;
          cacheRead = start.Message.Usage.CacheReadInputTokens ?? 0;
          cacheWrite = start.Message.Usage.CacheCreationInputTokens ?? 0;
        } else if (e.TryPickContentBlockStart(out var blockStart)) {
          var block = blockStart.ContentBlock;
          if (block.TryPickText(out var text)) {
            blocks[blockStart.Index] = new(BlockKind.Text);
            if (text.Text.Length > 0) {
              blocks[blockStart.Index].Text.Append(text.Text);
              yield return new ChatTextDelta(text.Text);
            }
          } else if (block.TryPickThinking(out var thinking)) {
            blocks[blockStart.Index] = new(BlockKind.Thinking);
            blocks[blockStart.Index].Text.Append(thinking.Thinking);
            blocks[blockStart.Index].Signature = thinking.Signature;
          } else if (block.TryPickRedactedThinking(out var redacted)) {
            blocks[blockStart.Index] = new(BlockKind.RedactedThinking) { Data = redacted.Data };
          } else if (block.TryPickToolUse(out var toolUse)) {
            var call = new Block(BlockKind.ToolUse) { Id = toolUse.ID, Name = toolUse.Name, ToolIndex = toolCalls++ };
            blocks[blockStart.Index] = call;
            yield return new ChatToolCallStarted(call.ToolIndex, call.Id, call.Name);
          }
        } else if (e.TryPickContentBlockDelta(out var blockDelta) && blocks.TryGetValue(blockDelta.Index, out var current)) {
          var delta = blockDelta.Delta;
          if (delta.TryPickText(out var text)) {
            current.Text.Append(text.Text);
            yield return new ChatTextDelta(text.Text);
          } else if (delta.TryPickThinking(out var thinking)) {
            current.Text.Append(thinking.Thinking);
            yield return new ChatReasoningDelta(thinking.Thinking);
          } else if (delta.TryPickSignature(out var signature)) {
            current.Signature = signature.Signature;
          } else if (delta.TryPickInputJson(out var json)) {
            current.Text.Append(json.PartialJson);
            yield return new ChatToolInputDelta(current.ToolIndex, json.PartialJson);
          }
        } else if (e.TryPickDelta(out var messageDelta)) {
          stop = Reason(messageDelta.Delta.StopReason?.Raw());
          if (messageDelta.Delta.StopDetails is { } details)
            detail = details.Explanation ?? details.Category?.ToString();

          output = messageDelta.Usage.OutputTokens;
          if (messageDelta.Usage.InputTokens is { } total)
            input = total;
        }
      }
    } finally {
      await stream.DisposeAsync();
    }

    var message = new ChatMessage(ChatRole.Assistant, [.. blocks.Values.Select(b => b.ToPart())]);
    var usage = new ChatUsage(input, output, cacheRead, cacheWrite);
    yield return failure is null
      ? new ChatCompleted(message, stop, usage, stop == ChatStopReason.Refusal ? detail : null)
      : new ChatCompleted(message, ChatStopReason.Error, usage, failure);
  }

  /// <summary>The SDK request for a <see cref="ChatRequest"/>; internal for the request-shape tests.</summary>
  internal MessageCreateParams BuildParameters(ChatRequest request) {
    List<TextBlockParam> system = [];
    if (!string.IsNullOrEmpty(request.System))
      system.Add(new() { Text = request.System });

    if (!string.IsNullOrEmpty(request.StableContext))
      system.Add(new() { Text = request.StableContext });

    // One breakpoint at the end of the stable prefix (tools, then system, render first), nothing after it.
    if (system.Count > 0)
      system[^1] = system[^1] with { CacheControl = new CacheControlEphemeral() };

    List<MessageParam> messages = [];
    for (var i = 0; i < request.Messages.Count; ++i) {
      var message = request.Messages[i];
      List<ContentBlockParam> content = [.. message.Parts.Select(Part).OfType<ContentBlockParam>()];
      if (i == request.Messages.Count - 1 && message.Role == ChatRole.User)
        content.AddRange(request.VolatileContext.Select(Part).OfType<ContentBlockParam>());

      if (content.Count == 0)
        continue;

      messages.Add(message.Role == ChatRole.User
        ? new UserMessageParam { Content = content }
        : new AssistantMessageParam { Content = content });
    }

    var parameters = new MessageCreateParams {
      Model = string.IsNullOrWhiteSpace(request.Model) || request.Model == "default" ? _settings.DefaultModel ?? DefaultModel : request.Model,
      MaxTokens = request.MaxTokens,
      Messages = messages,
      Tools = [.. request.Tools.Select(t => (ToolUnion)new Tool {
        Name = t.Name,
        Description = t.Description,
        InputSchema = Schema(t.InputSchema),
        EagerInputStreaming = true,
      })],
    };

    if (system.Count > 0)
      parameters = parameters with { System = system };

    if (!_settings.Options.TryGetValue("thinking", out var thinking) || !string.Equals(thinking, "omit", StringComparison.OrdinalIgnoreCase))
      parameters = parameters with { Thinking = new ThinkingConfigAdaptive { Display = Display.Summarized } };

    if (_settings.Options.TryGetValue("effort", out var effort) && Effort(effort) is { } level)
      parameters = parameters with { OutputConfig = new OutputConfig { Effort = level } };

    return parameters;
  }

  private static ContentBlockParam? Part(ChatPart part) => part switch {
    ChatText text when text.Text.Length > 0 => new TextBlockParam { Text = text.Text },
    ChatImage image => new ImageBlockParam { Source = new Base64ImageSource { Data = Convert.ToBase64String(image.Data.Span), MediaType = image.MediaType } },
    ChatToolCall call => new ToolUseBlockParam { ID = call.Id, Name = call.Name, Input = Input(call.InputJson) },
    ChatToolResult result => new ToolResultBlockParam { ToolUseID = result.ToolCallId, Content = result.Content, IsError = result.IsError },
    ChatReasoning { ProviderData: { } data } when data["redacted"]?.GetValue<string>() is { } redacted => new RedactedThinkingBlockParam { Data = redacted },
    ChatReasoning { ProviderData: { } data } reasoning when data["signature"]?.GetValue<string>() is { } signature => new ThinkingBlockParam { Thinking = reasoning.Text, Signature = signature },
    _ => null,
  };

  // A call's input as the API wants it: an object. Input that is not one (it never ran) goes back as {}.
  private static IReadOnlyDictionary<string, JsonElement> Input(string json) {
    try {
      if (JsonDocument.Parse(string.IsNullOrWhiteSpace(json) ? "{}" : json).RootElement is { ValueKind: JsonValueKind.Object } root)
        return root.EnumerateObject().ToDictionary(p => p.Name, p => p.Value.Clone());
    } catch (JsonException) {
      // Falls through to the empty object.
    }

    return new Dictionary<string, JsonElement>();
  }

  private static InputSchema Schema(JsonObject schema) {
    var properties = new Dictionary<string, JsonElement>();
    if (schema["properties"] is JsonObject props)
      foreach (var (name, value) in props)
        properties[name] = JsonDocument.Parse(value?.ToJsonString() ?? "{}").RootElement.Clone();

    List<string> required = [];
    if (schema["required"] is JsonArray names)
      required.AddRange(names.Select(n => n!.GetValue<string>()));

    return new InputSchema { Properties = properties, Required = required };
  }

  private static Dictionary<string, string> Headers(ChatProviderSettings settings) => new(settings.Headers, StringComparer.OrdinalIgnoreCase);

  private static Effort? Effort(string text) => text.ToLowerInvariant() switch {
    "low" => Anthropic.Models.Messages.Effort.Low,
    "medium" => Anthropic.Models.Messages.Effort.Medium,
    "high" => Anthropic.Models.Messages.Effort.High,
    "xhigh" => Anthropic.Models.Messages.Effort.Xhigh,
    "max" => Anthropic.Models.Messages.Effort.Max,
    _ => null,
  };

  private static ChatStopReason Reason(string? reason) => reason switch {
    "tool_use" => ChatStopReason.ToolUse,
    "max_tokens" or "model_context_window_exceeded" => ChatStopReason.MaxTokens,
    "refusal" => ChatStopReason.Refusal,
    _ => ChatStopReason.EndTurn,
  };

  // The SDK's typed errors as a message for the user; anything else is not ours to translate.
  private static ChatProviderException? Failure(Exception e) => e switch {
    ChatProviderException own => own,
    AnthropicApiException api => new(ChatProviderException.Explain((int)api.StatusCode) + Suffix(api.Message), api) { StatusCode = (int)api.StatusCode },
    AnthropicIOException io => new("The provider could not be reached: " + io.Message, io),
    HttpRequestException http => new("The provider could not be reached: " + http.Message, http),
    _ => null,
  };

  private static string Suffix(string? message) => string.IsNullOrWhiteSpace(message) ? "." : ": " + message;

  private enum BlockKind { Text, Thinking, RedactedThinking, ToolUse }

  private sealed class Block(BlockKind kind) {
    public BlockKind Kind { get; } = kind;
    public StringBuilder Text { get; } = new();
    public string? Signature { get; set; }
    public string? Data { get; set; }
    public string Id { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public int ToolIndex { get; init; }

    public ChatPart ToPart() => this.Kind switch {
      BlockKind.Text => new ChatText(this.Text.ToString()),
      BlockKind.Thinking => new ChatReasoning(this.Text.ToString(), new JsonObject { ["signature"] = this.Signature ?? string.Empty }),
      BlockKind.RedactedThinking => new ChatReasoning(string.Empty, new JsonObject { ["redacted"] = this.Data }),
      _ => new ChatToolCall(this.Id, this.Name, this.Text.ToString()),
    };
  }
}
