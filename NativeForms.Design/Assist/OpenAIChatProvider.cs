using System.ClientModel;
using System.ClientModel.Primitives;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json.Nodes;
using OpenAI;
using OpenAI.Chat;
using OpenAI.Responses;
using SdkChatMessage = OpenAI.Chat.ChatMessage;
using SdkChatToolCall = OpenAI.Chat.ChatToolCall;

// The SDK marks the Responses API and reasoning effort as evaluation-only (OPENAI001): their shapes may change in
// a minor release. The package version is pinned and the request-shape tests catch such a change.
#pragma warning disable OPENAI001

namespace Hawkynt.NativeForms.Design;

/// <summary>
/// Creates <see cref="OpenAIChatProvider"/>s: kind <c>openai</c>, OpenAI and OpenAI-compatible endpoints (local
/// servers, gateways) through the official OpenAI .NET SDK.
/// </summary>
public sealed class OpenAIChatProviderFactory : IChatProviderFactory {
  /// <summary>The kind settings name: <c>openai</c>.</summary>
  public const string KindName = "openai";

  /// <inheritdoc/>
  public string Kind => KindName;

  /// <inheritdoc/>
  public string DisplayName => "OpenAI-compatible API";

  /// <inheritdoc/>
  public string DefaultModel => OpenAIChatProvider.DefaultModel;

  /// <inheritdoc/>
  public IChatProvider Create(ChatProviderSettings settings, string? apiKey, HttpClient? http = null) => new OpenAIChatProvider(settings, apiKey, http);
}

/// <summary>
/// An OpenAI or OpenAI-compatible endpoint as an <see cref="IChatProvider"/>, on the official OpenAI .NET SDK:
/// the Chat Completions API or the Responses API, streamed, with function tools described by the commands' JSON
/// schemas and image inputs. The models come from <c>GET /models</c>.
/// </summary>
/// <remarks>
/// Options (<see cref="ChatProviderSettings.Options"/>): <c>api</c> = <c>chat</c> (Chat Completions, what
/// compatible servers implement) or <c>responses</c>; without it, the Responses API is used for OpenAI itself
/// (no base URL) and Chat Completions for any other endpoint. <c>effort</c> = <c>none</c>, <c>minimal</c>,
/// <c>low</c>, <c>medium</c>, <c>high</c>, <c>xhigh</c> or <c>max</c> sets the reasoning effort; with the
/// Responses API it also asks for reasoning summaries. The Responses API runs stateless (<c>store</c> off): the
/// whole conversation is sent each time, and reasoning goes back as its encrypted content.
/// </remarks>
public sealed class OpenAIChatProvider : IChatProvider {
  /// <summary>The model used when the settings name none: <c>gpt-5</c>.</summary>
  public const string DefaultModel = "gpt-5";

  /// <summary>OpenAI's endpoint, used when the settings name no base URL.</summary>
  public const string DefaultBaseUrl = "https://api.openai.com/v1";

  private readonly ChatProviderSettings _settings;
  private readonly OpenAIClient _client;

  /// <summary>Creates a provider; nothing is sent until it is used.</summary>
  /// <param name="settings">The provider entry: base URL, organization, headers, options.</param>
  /// <param name="apiKey">The API key, read from the OS secret store, or <see langword="null"/> for endpoints without one.</param>
  /// <param name="http">The HTTP client to send through (tests replay recorded responses), or <see langword="null"/>.</param>
  public OpenAIChatProvider(ChatProviderSettings settings, string? apiKey, HttpClient? http = null) {
    ArgumentNullException.ThrowIfNull(settings);
    _settings = settings;
    var options = new OpenAIClientOptions {
      Endpoint = new(string.IsNullOrWhiteSpace(settings.BaseUrl) ? DefaultBaseUrl : settings.BaseUrl!),
      OrganizationId = settings.Organization,
      RetryPolicy = new ClientRetryPolicy(2),
    };
    if (http is not null)
      options.Transport = new HttpClientPipelineTransport(http);

    if (settings.Headers.Count > 0)
      options.AddPolicy(new HeaderPolicy(settings.Headers), PipelinePosition.PerCall);

    // The key, when there is one, only from the caller: the SDK's settings constructors would read OPENAI_API_KEY.
    AuthenticationPolicy authentication = string.IsNullOrEmpty(apiKey)
      ? new NoAuthentication()
      : ApiKeyAuthenticationPolicy.CreateBearerAuthorizationPolicy(new ApiKeyCredential(apiKey));
    _client = new OpenAIClient(authentication, options);
  }

  /// <inheritdoc/>
  public string Name => _settings.Name;

  /// <summary>Whether requests use the Responses API (else Chat Completions).</summary>
  public bool UsesResponsesApi => _settings.Options.TryGetValue("api", out var api)
    ? string.Equals(api, "responses", StringComparison.OrdinalIgnoreCase)
    : string.IsNullOrWhiteSpace(_settings.BaseUrl);

  /// <inheritdoc/>
  public async Task<IReadOnlyList<ChatModelInfo>> ListModelsAsync(CancellationToken cancellationToken = default) {
    try {
      var models = await _client.GetOpenAIModelClient().GetModelsAsync(cancellationToken);
      return [.. models.Value.Select(m => new ChatModelInfo(m.Id, m.Id))];
    } catch (Exception e) when (Failure(e) is { } failure) {
      throw failure;
    }
  }

  /// <inheritdoc/>
  public IAsyncEnumerable<ChatStreamEvent> StreamAsync(ChatRequest request, CancellationToken cancellationToken = default) {
    ArgumentNullException.ThrowIfNull(request);
    return this.UsesResponsesApi ? this.StreamResponsesAsync(request, cancellationToken) : this.StreamChatAsync(request, cancellationToken);
  }

  private string Model(ChatRequest request)
    => string.IsNullOrWhiteSpace(request.Model) || request.Model == "default" ? _settings.DefaultModel ?? DefaultModel : request.Model;

  #region Chat Completions

  private async IAsyncEnumerable<ChatStreamEvent> StreamChatAsync(ChatRequest request, [EnumeratorCancellation] CancellationToken cancellationToken) {
    var (messages, options) = this.BuildChat(request);
    var blocks = new List<Block>();
    var calls = new Dictionary<int, Block>();
    var refusal = new StringBuilder();
    ChatFinishReason? finish = null;
    ChatTokenUsage? usage = null;
    string? failure = null;
    var started = false;

    var stream = _client.GetChatClient(this.Model(request)).CompleteChatStreamingAsync(messages, options, cancellationToken).GetAsyncEnumerator(cancellationToken);
    try {
      while (true) {
        StreamingChatCompletionUpdate update;
        try {
          if (!await stream.MoveNextAsync())
            break;

          update = stream.Current;
        } catch (Exception e) when (Failure(e) is { } error) {
          if (!started)
            throw error;

          failure = error.Message;
          break;
        }

        started = true;
        foreach (var part in update.ContentUpdate)
          if (!string.IsNullOrEmpty(part.Text)) {
            if (blocks.Count == 0 || blocks[^1].Kind != BlockKind.Text)
              blocks.Add(new(BlockKind.Text));

            blocks[^1].Text.Append(part.Text);
            yield return new ChatTextDelta(part.Text);
          }

        if (!string.IsNullOrEmpty(update.RefusalUpdate))
          refusal.Append(update.RefusalUpdate);

        foreach (var call in update.ToolCallUpdates) {
          if (!calls.TryGetValue(call.Index, out var block)) {
            block = new(BlockKind.ToolCall) { Id = call.ToolCallId ?? string.Empty, Name = call.FunctionName ?? string.Empty, ToolIndex = calls.Count };
            calls[call.Index] = block;
            blocks.Add(block);
            yield return new ChatToolCallStarted(block.ToolIndex, block.Id, block.Name);
          }

          var arguments = call.FunctionArgumentsUpdate?.ToString();
          if (!string.IsNullOrEmpty(arguments)) {
            block.Text.Append(arguments);
            yield return new ChatToolInputDelta(block.ToolIndex, arguments);
          }
        }

        finish = update.FinishReason ?? finish;
        usage = update.Usage ?? usage;
      }
    } finally {
      await stream.DisposeAsync();
    }

    var message = new ChatMessage(ChatRole.Assistant, [.. blocks.Select(b => b.ToPart())]);
    var cached = usage?.InputTokenDetails?.CachedTokenCount ?? 0;
    var tokens = new ChatUsage((usage?.InputTokenCount ?? 0) - cached, usage?.OutputTokenCount ?? 0, cached);
    if (failure is not null) {
      yield return new ChatCompleted(message, ChatStopReason.Error, tokens, failure);
      yield break;
    }

    if (refusal.Length > 0) {
      yield return new ChatCompleted(message, ChatStopReason.Refusal, tokens, refusal.ToString());
      yield break;
    }

    var stop = finish switch {
      ChatFinishReason.ToolCalls or ChatFinishReason.FunctionCall => ChatStopReason.ToolUse,
      ChatFinishReason.Length => ChatStopReason.MaxTokens,
      ChatFinishReason.ContentFilter => ChatStopReason.Refusal,
      _ => calls.Count > 0 ? ChatStopReason.ToolUse : ChatStopReason.EndTurn,
    };
    yield return new ChatCompleted(message, stop, tokens, stop == ChatStopReason.Refusal ? "The provider's content filter stopped the reply." : null);
  }

  /// <summary>The SDK messages and options of a <see cref="ChatRequest"/>; internal for the request-shape tests.</summary>
  internal (List<SdkChatMessage> Messages, ChatCompletionOptions Options) BuildChat(ChatRequest request) {
    List<SdkChatMessage> messages = [];

    // The stable prefix first: OpenAI caches the longest repeated prefix on its own.
    if (!string.IsNullOrEmpty(request.System))
      messages.Add(new SystemChatMessage(request.System));

    if (!string.IsNullOrEmpty(request.StableContext))
      messages.Add(new SystemChatMessage(request.StableContext));

    for (var i = 0; i < request.Messages.Count; ++i) {
      var message = request.Messages[i];
      IEnumerable<ChatPart> parts = message.Parts;
      if (i == request.Messages.Count - 1 && message.Role == ChatRole.User)
        parts = parts.Concat(request.VolatileContext);

      if (message.Role == ChatRole.Assistant) {
        var text = string.Concat(message.Parts.OfType<ChatText>().Select(t => t.Text));
        var toolCalls = message.ToolCalls.Select(c => SdkChatToolCall.CreateFunctionToolCall(c.Id, c.Name, BinaryData.FromString(Arguments(c.InputJson)))).ToList();
        if (text.Length == 0 && toolCalls.Count == 0)
          continue;

        var assistant = text.Length > 0 ? new AssistantChatMessage(text) : new AssistantChatMessage(toolCalls);
        if (text.Length > 0)
          foreach (var call in toolCalls)
            assistant.ToolCalls.Add(call);

        messages.Add(assistant);
        continue;
      }

      // Tool results answer the previous assistant message, so they go first, one tool message each.
      var list = parts.ToList();
      foreach (var result in list.OfType<ChatToolResult>())
        messages.Add(new ToolChatMessage(result.ToolCallId, result.Content));

      List<ChatMessageContentPart> content = [];
      foreach (var part in list)
        switch (part) {
          case ChatText text when text.Text.Length > 0:
            content.Add(ChatMessageContentPart.CreateTextPart(text.Text));
            break;
          case ChatImage image:
            content.Add(ChatMessageContentPart.CreateImagePart(new BinaryData(image.Data), image.MediaType));
            break;
        }

      if (content.Count > 0)
        messages.Add(new UserChatMessage(content));
    }

    var options = new ChatCompletionOptions { MaxOutputTokenCount = request.MaxTokens };
    foreach (var tool in request.Tools)
      options.Tools.Add(ChatTool.CreateFunctionTool(tool.Name, tool.Description, BinaryData.FromString(tool.InputSchema.ToJsonString())));

    if (_settings.Options.TryGetValue("effort", out var effort) && !string.IsNullOrWhiteSpace(effort))
      options.ReasoningEffortLevel = new ChatReasoningEffortLevel(Effort(effort));

    return (messages, options);
  }

  #endregion

  #region Responses

  private async IAsyncEnumerable<ChatStreamEvent> StreamResponsesAsync(ChatRequest request, [EnumeratorCancellation] CancellationToken cancellationToken) {
    var options = this.BuildResponses(request);
    var blocks = new SortedDictionary<int, Block>();
    var byItem = new Dictionary<string, Block>(StringComparer.Ordinal);
    var toolCalls = 0;
    var refusal = new StringBuilder();
    ResponseResult? result = null;
    string? failure = null;
    var started = false;

    AsyncStreamingResult<StreamingResponseUpdate> response;
    try {
      response = await _client.GetResponsesClient().CreateResponseStreamingAsync(options, cancellationToken);
    } catch (Exception e) when (Failure(e) is { } error) {
      throw error;
    }

    await using var disposeResponse = response;
    var stream = ((IAsyncEnumerable<StreamingResponseUpdate>)response).GetAsyncEnumerator(cancellationToken);

    try {
      while (true) {
        StreamingResponseUpdate update;
        try {
          if (!await stream.MoveNextAsync())
            break;

          update = stream.Current;
        } catch (Exception e) when (Failure(e) is { } error) {
          if (!started)
            throw error;

          failure = error.Message;
          break;
        }

        started = true;
        switch (update) {
          case StreamingResponseOutputItemAddedUpdate { Item: FunctionCallResponseItem call } added: {
            var block = new Block(BlockKind.ToolCall) { Id = call.CallId, Name = call.FunctionName, ToolIndex = toolCalls++ };
            blocks[added.OutputIndex] = block;
            if (call.Id is { } id)
              byItem[id] = block;

            yield return new ChatToolCallStarted(block.ToolIndex, block.Id, block.Name);
            break;
          }
          case StreamingResponseOutputItemAddedUpdate { Item: MessageResponseItem } added:
            blocks[added.OutputIndex] = new(BlockKind.Text);
            break;
          case StreamingResponseOutputItemAddedUpdate { Item: ReasoningResponseItem } added:
            blocks[added.OutputIndex] = new(BlockKind.Reasoning);
            break;
          case StreamingResponseOutputTextDeltaUpdate text when !string.IsNullOrEmpty(text.Delta):
            Get(blocks, text.OutputIndex, BlockKind.Text).Text.Append(text.Delta);
            yield return new ChatTextDelta(text.Delta);
            break;
          case StreamingResponseRefusalDeltaUpdate refused:
            refusal.Append(refused.Delta);
            break;
          case StreamingResponseReasoningSummaryTextDeltaUpdate reasoning when !string.IsNullOrEmpty(reasoning.Delta):
            Get(blocks, reasoning.OutputIndex, BlockKind.Reasoning).Text.Append(reasoning.Delta);
            yield return new ChatReasoningDelta(reasoning.Delta);
            break;
          case StreamingResponseFunctionCallArgumentsDeltaUpdate arguments when blocks.TryGetValue(arguments.OutputIndex, out var block) && block.Kind == BlockKind.ToolCall: {
            var delta = arguments.Delta?.ToString();
            if (!string.IsNullOrEmpty(delta)) {
              block.Text.Append(delta);
              yield return new ChatToolInputDelta(block.ToolIndex, delta);
            }

            break;
          }
          case StreamingResponseOutputItemDoneUpdate done:
            // Servers that send no deltas still send the finished item: stream what the deltas did not.
            if (done.Item is FunctionCallResponseItem finishedCall && blocks.TryGetValue(done.OutputIndex, out var callBlock) && callBlock.Text.Length == 0) {
              var all = finishedCall.FunctionArguments?.ToString();
              if (!string.IsNullOrEmpty(all)) {
                callBlock.Text.Append(all);
                yield return new ChatToolInputDelta(callBlock.ToolIndex, all);
              }
            } else if (done.Item is MessageResponseItem finishedMessage) {
              var block = Get(blocks, done.OutputIndex, BlockKind.Text);
              var text = string.Concat(finishedMessage.Content.Where(c => c.Text is not null).Select(c => c.Text));
              if (block.Text.Length == 0 && text.Length > 0) {
                block.Text.Append(text);
                yield return new ChatTextDelta(text);
              }

              foreach (var part in finishedMessage.Content)
                if (!string.IsNullOrEmpty(part.Refusal) && refusal.Length == 0)
                  refusal.Append(part.Refusal);
            } else if (done.Item is ReasoningResponseItem finishedReasoning) {
              var block = Get(blocks, done.OutputIndex, BlockKind.Reasoning);
              block.Id = finishedReasoning.Id ?? string.Empty;
              block.Data = finishedReasoning.EncryptedContent;
              if (block.Text.Length == 0)
                block.Text.Append(finishedReasoning.GetSummaryText());
            }

            break;
          case StreamingResponseCompletedUpdate completed:
            result = completed.Response;
            break;
          case StreamingResponseIncompleteUpdate incomplete:
            result = incomplete.Response;
            break;
          case StreamingResponseFailedUpdate failed:
            result = failed.Response;
            failure = failed.Response?.Error?.Message ?? "The provider failed to answer.";
            break;
          case StreamingResponseErrorUpdate error:
            failure = string.IsNullOrEmpty(error.Code) ? error.Message : $"{error.Message} ({error.Code})";
            break;
        }
      }
    } finally {
      await stream.DisposeAsync();
    }

    var message = new ChatMessage(ChatRole.Assistant, [.. blocks.Values.Where(b => b.Kind != BlockKind.Text || b.Text.Length > 0).Select(b => b.ToPart())]);
    var usage = result?.Usage;
    var cached = usage?.InputTokenDetails?.CachedTokenCount ?? 0;
    var tokens = new ChatUsage((usage?.InputTokenCount ?? 0) - cached, usage?.OutputTokenCount ?? 0, cached, usage?.InputTokenDetails?.CacheWriteTokenCount ?? 0);
    if (failure is not null) {
      yield return new ChatCompleted(message, ChatStopReason.Error, tokens, failure);
      yield break;
    }

    if (refusal.Length > 0) {
      yield return new ChatCompleted(message, ChatStopReason.Refusal, tokens, refusal.ToString());
      yield break;
    }

    var reason = result?.IncompleteStatusDetails?.Reason;
    if (reason == ResponseIncompleteStatusReason.MaxOutputTokens)
      yield return new ChatCompleted(message, ChatStopReason.MaxTokens, tokens);
    else if (reason == ResponseIncompleteStatusReason.ContentFilter)
      yield return new ChatCompleted(message, ChatStopReason.Refusal, tokens, "The provider's content filter stopped the reply.");
    else if (result?.Status == ResponseStatus.Incomplete)
      yield return new ChatCompleted(message, ChatStopReason.MaxTokens, tokens);
    else
      yield return new ChatCompleted(message, toolCalls > 0 ? ChatStopReason.ToolUse : ChatStopReason.EndTurn, tokens);
  }

  /// <summary>The SDK options of a <see cref="ChatRequest"/> for the Responses API; internal for the request-shape tests.</summary>
  internal CreateResponseOptions BuildResponses(ChatRequest request) {
    var options = new CreateResponseOptions {
      Model = this.Model(request),
      MaxOutputTokenCount = request.MaxTokens,
      StoredOutputEnabled = false,
      StreamingEnabled = true,
      Instructions = string.Join("\n\n", new[] { request.System, request.StableContext }.Where(s => !string.IsNullOrEmpty(s))) is { Length: > 0 } instructions ? instructions : null,
    };
    options.IncludedProperties.Add(IncludedResponseProperty.ReasoningEncryptedContent);

    for (var i = 0; i < request.Messages.Count; ++i) {
      var message = request.Messages[i];
      IEnumerable<ChatPart> parts = message.Parts;
      if (i == request.Messages.Count - 1 && message.Role == ChatRole.User)
        parts = parts.Concat(request.VolatileContext);

      if (message.Role == ChatRole.Assistant) {
        foreach (var part in parts)
          switch (part) {
            case ChatText text when text.Text.Length > 0:
              options.InputItems.Add(ResponseItem.CreateAssistantMessageItem(text.Text, []));
              break;
            case ChatToolCall call:
              options.InputItems.Add(ResponseItem.CreateFunctionCallItem(call.Id, call.Name, BinaryData.FromString(Arguments(call.InputJson))));
              break;
            case ChatReasoning { ProviderData: { } data } reasoning when data["encrypted"]?.GetValue<string>() is { } encrypted: {
              var item = string.IsNullOrEmpty(reasoning.Text) ? new ReasoningResponseItem([]) : new ReasoningResponseItem(reasoning.Text);
              item.EncryptedContent = encrypted;
              if (data["id"]?.GetValue<string>() is { Length: > 0 } id)
                item.Id = id;

              options.InputItems.Add(item);
              break;
            }
          }

        continue;
      }

      List<ResponseContentPart> content = [];
      foreach (var part in parts)
        switch (part) {
          case ChatToolResult result:
            options.InputItems.Add(ResponseItem.CreateFunctionCallOutputItem(result.ToolCallId, result.Content));
            break;
          case ChatText text when text.Text.Length > 0:
            content.Add(ResponseContentPart.CreateInputTextPart(text.Text));
            break;
          case ChatImage image:
            content.Add(ResponseContentPart.CreateInputImagePart(new BinaryData(image.Data, image.MediaType), null));
            break;
        }

      if (content.Count > 0)
        options.InputItems.Add(ResponseItem.CreateUserMessageItem(content));
    }

    foreach (var tool in request.Tools)
      options.Tools.Add(ResponseTool.CreateFunctionTool(tool.Name, BinaryData.FromString(tool.InputSchema.ToJsonString()), false, tool.Description));

    if (_settings.Options.TryGetValue("effort", out var effort) && !string.IsNullOrWhiteSpace(effort))
      options.ReasoningOptions = new() {
        ReasoningEffortLevel = new ResponseReasoningEffortLevel(Effort(effort)),
        ReasoningSummaryVerbosity = ResponseReasoningSummaryVerbosity.Auto,
      };

    return options;
  }

  private static Block Get(SortedDictionary<int, Block> blocks, int index, BlockKind kind) {
    if (!blocks.TryGetValue(index, out var block))
      blocks[index] = block = new(kind);

    return block;
  }

  #endregion

  // A call's arguments as the API wants them: a JSON object. Arguments that are not one (the call never ran) go back as {}.
  private static string Arguments(string json) {
    try {
      if (JsonNode.Parse(string.IsNullOrWhiteSpace(json) ? "{}" : json) is JsonObject)
        return json;
    } catch (System.Text.Json.JsonException) {
      // Falls through to the empty object.
    }

    return "{}";
  }

  // The settings' effort word as the API spells it (xhigh is the wire name of ExtraHigh).
  private static string Effort(string text) => text.Trim().ToLowerInvariant();

  // The SDK's errors as a message for the user; anything else is not ours to translate.
  private static ChatProviderException? Failure(Exception e) => e switch {
    ChatProviderException own => own,
    ClientResultException { Status: > 0 } api => new(ChatProviderException.Explain(api.Status) + Suffix(Detail(api)), api) { StatusCode = api.Status },
    ClientResultException io => new("The provider could not be reached: " + (io.InnerException?.Message ?? io.Message), io),
    HttpRequestException http => new("The provider could not be reached: " + http.Message, http),
    _ => null,
  };

  // The error message of an OpenAI error body ({"error": {"message": …}}), or null.
  private static string? Detail(ClientResultException e) {
    try {
      var body = e.GetRawResponse()?.Content?.ToString();
      return string.IsNullOrWhiteSpace(body) ? null : JsonNode.Parse(body)?["error"]?["message"]?.GetValue<string>();
    } catch (Exception ex) when (ex is System.Text.Json.JsonException or InvalidOperationException) {
      return null;
    }
  }

  private static string Suffix(string? message) => string.IsNullOrWhiteSpace(message) ? "." : ": " + message;

  private enum BlockKind { Text, Reasoning, ToolCall }

  private sealed class Block(BlockKind kind) {
    public BlockKind Kind { get; } = kind;
    public StringBuilder Text { get; } = new();
    public string Id { get; set; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string? Data { get; set; }
    public int ToolIndex { get; init; }

    public ChatPart ToPart() => this.Kind switch {
      BlockKind.Text => new ChatText(this.Text.ToString()),
      BlockKind.Reasoning => new ChatReasoning(this.Text.ToString(), this.Data is null ? null : new JsonObject { ["encrypted"] = this.Data, ["id"] = this.Id }),
      _ => new ChatToolCall(this.Id, this.Name, this.Text.ToString()),
    };
  }

  // Extra headers from the settings, on every request.
  private sealed class HeaderPolicy(IReadOnlyDictionary<string, string> headers) : PipelinePolicy {
    public override void Process(PipelineMessage message, IReadOnlyList<PipelinePolicy> pipeline, int currentIndex) {
      this.Apply(message);
      ProcessNext(message, pipeline, currentIndex);
    }

    public override ValueTask ProcessAsync(PipelineMessage message, IReadOnlyList<PipelinePolicy> pipeline, int currentIndex) {
      this.Apply(message);
      return ProcessNextAsync(message, pipeline, currentIndex);
    }

    private void Apply(PipelineMessage message) {
      foreach (var (name, value) in headers)
        message.Request.Headers.Set(name, value);
    }
  }

  // Endpoints without a key (local servers): no Authorization header at all.
  private sealed class NoAuthentication : AuthenticationPolicy {
    public override void Process(PipelineMessage message, IReadOnlyList<PipelinePolicy> pipeline, int currentIndex) => ProcessNext(message, pipeline, currentIndex);

    public override ValueTask ProcessAsync(PipelineMessage message, IReadOnlyList<PipelinePolicy> pipeline, int currentIndex) => ProcessNextAsync(message, pipeline, currentIndex);
  }
}
