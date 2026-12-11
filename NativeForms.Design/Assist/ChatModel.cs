using System.Text.Json.Nodes;

namespace Hawkynt.NativeForms.Design;

/// <summary>Who wrote a message of a conversation. The system prompt is not a message; it travels in <see cref="ChatRequest.System"/>.</summary>
public enum ChatRole {
  /// <summary>The user, or tool results sent back on the user's side.</summary>
  User,

  /// <summary>The model.</summary>
  Assistant,
}

/// <summary>One part of a message: text, an image, a tool call, a tool result or the model's reasoning.</summary>
public abstract record ChatPart;

/// <summary>Text.</summary>
/// <param name="Text">The text.</param>
public sealed record ChatText(string Text) : ChatPart;

/// <summary>An image, sent as base64 data.</summary>
/// <param name="MediaType">Its MIME type: <c>image/png</c>, <c>image/jpeg</c>, <c>image/gif</c> or <c>image/webp</c>.</param>
/// <param name="Data">The encoded image.</param>
public sealed record ChatImage(string MediaType, ReadOnlyMemory<byte> Data) : ChatPart;

/// <summary>A call of a tool by the model.</summary>
/// <param name="Id">The provider's id of the call; the result refers to it.</param>
/// <param name="Name">The tool's name.</param>
/// <param name="InputJson">The arguments exactly as the model wrote them: JSON text, possibly invalid. The tool loop parses it.</param>
public sealed record ChatToolCall(string Id, string Name, string InputJson) : ChatPart;

/// <summary>The result of a tool call, sent back to the model.</summary>
/// <param name="ToolCallId">The <see cref="ChatToolCall.Id"/> it answers.</param>
/// <param name="Content">The result as text (JSON for designer commands).</param>
/// <param name="IsError">Whether the call failed or was refused; the model sees it as an error.</param>
public sealed record ChatToolResult(string ToolCallId, string Content, bool IsError = false) : ChatPart;

/// <summary>
/// The model's reasoning (Anthropic's thinking blocks). Providers must send it back unchanged with the rest of
/// the assistant message, so <see cref="ProviderData"/> keeps what they need (a signature, encrypted content).
/// </summary>
/// <param name="Text">The readable reasoning, possibly summarized or empty.</param>
/// <param name="ProviderData">The provider's own data for the block, or <see langword="null"/>.</param>
public sealed record ChatReasoning(string Text, JsonObject? ProviderData = null) : ChatPart;

/// <summary>A message of a conversation.</summary>
/// <param name="Role">Who wrote it.</param>
/// <param name="Parts">Its parts, in order.</param>
public sealed record ChatMessage(ChatRole Role, IReadOnlyList<ChatPart> Parts) {
  /// <summary>A user message with one text part.</summary>
  public static ChatMessage User(string text) => new(ChatRole.User, [new ChatText(text)]);

  /// <summary>An assistant message with one text part.</summary>
  public static ChatMessage Assistant(string text) => new(ChatRole.Assistant, [new ChatText(text)]);

  /// <summary>The text parts joined.</summary>
  public string Text => string.Concat(this.Parts.OfType<ChatText>().Select(t => t.Text));

  /// <summary>The tool calls, in order.</summary>
  public IEnumerable<ChatToolCall> ToolCalls => this.Parts.OfType<ChatToolCall>();
}

/// <summary>A tool the model may call.</summary>
/// <param name="Name">Its name: letters, digits, <c>_</c> and <c>-</c>, at most 64 characters (what every provider accepts).</param>
/// <param name="Description">What it does, for the model.</param>
/// <param name="InputSchema">The JSON schema of its input, an object schema.</param>
public sealed record ChatToolDefinition(string Name, string Description, JsonObject InputSchema);

/// <summary>A request to a provider: one model call over a conversation.</summary>
public sealed record ChatRequest {
  /// <summary>The model id (<c>claude-opus-5-5</c>, <c>gpt-…</c>).</summary>
  public required string Model { get; init; }

  /// <summary>The system prompt: stable, so providers that cache mark it as part of the cached prefix.</summary>
  public string? System { get; init; }

  /// <summary>
  /// Stable context after the system prompt (the designer's schema, the project): part of the cached prefix,
  /// sent before the conversation.
  /// </summary>
  public string? StableContext { get; init; }

  /// <summary>The conversation, oldest first; the last message is the user's.</summary>
  public required IReadOnlyList<ChatMessage> Messages { get; init; }

  /// <summary>
  /// Volatile context for this call only (the selection, a screenshot, the latest diff): appended to the last
  /// user message, after everything cached, and not kept in the conversation.
  /// </summary>
  public IReadOnlyList<ChatPart> VolatileContext { get; init; } = [];

  /// <summary>The tools the model may call; the model chooses (<c>auto</c>).</summary>
  public IReadOnlyList<ChatToolDefinition> Tools { get; init; } = [];

  /// <summary>The most tokens the reply may have.</summary>
  public int MaxTokens { get; init; } = 16000;
}

/// <summary>Why a reply ended.</summary>
public enum ChatStopReason {
  /// <summary>The model finished its turn (or hit a stop sequence).</summary>
  EndTurn,

  /// <summary>The model wants tool results before it goes on.</summary>
  ToolUse,

  /// <summary>The reply hit the token limit; a tool call in it may be cut off.</summary>
  MaxTokens,

  /// <summary>The model declined to answer.</summary>
  Refusal,

  /// <summary>The provider failed; <see cref="ChatCompleted.Detail"/> says why.</summary>
  Error,
}

/// <summary>Tokens a call used.</summary>
/// <param name="InputTokens">Input tokens billed at the normal rate.</param>
/// <param name="OutputTokens">Output tokens.</param>
/// <param name="CacheReadTokens">Input tokens read from the provider's prompt cache.</param>
/// <param name="CacheWriteTokens">Input tokens written to the provider's prompt cache.</param>
public readonly record struct ChatUsage(long InputTokens, long OutputTokens, long CacheReadTokens = 0, long CacheWriteTokens = 0) {
  /// <summary>The sum of two usages.</summary>
  public static ChatUsage operator +(ChatUsage a, ChatUsage b)
    => new(a.InputTokens + b.InputTokens, a.OutputTokens + b.OutputTokens, a.CacheReadTokens + b.CacheReadTokens, a.CacheWriteTokens + b.CacheWriteTokens);
}

/// <summary>A model a provider offers.</summary>
/// <param name="Id">The id requests use.</param>
/// <param name="DisplayName">A name for pickers.</param>
public sealed record ChatModelInfo(string Id, string DisplayName);

/// <summary>What a provider streams back for one request: deltas while the reply is written, then <see cref="ChatCompleted"/>.</summary>
public abstract record ChatStreamEvent;

/// <summary>More text of the reply.</summary>
public sealed record ChatTextDelta(string Text) : ChatStreamEvent;

/// <summary>More reasoning text.</summary>
public sealed record ChatReasoningDelta(string Text) : ChatStreamEvent;

/// <summary>A tool call starts; its input follows as <see cref="ChatToolInputDelta"/>s.</summary>
/// <param name="Index">The call's position among the reply's tool calls, from 0.</param>
/// <param name="Id">The provider's id of the call.</param>
/// <param name="Name">The tool's name.</param>
public sealed record ChatToolCallStarted(int Index, string Id, string Name) : ChatStreamEvent;

/// <summary>More of a tool call's input JSON, as the model writes it.</summary>
public sealed record ChatToolInputDelta(int Index, string Json) : ChatStreamEvent;

/// <summary>The reply is complete. Always the last event of a stream, also after an error.</summary>
/// <param name="Message">The whole assistant message, as the conversation keeps it.</param>
/// <param name="StopReason">Why it ended.</param>
/// <param name="Usage">Tokens used.</param>
/// <param name="Detail">The provider's words for a refusal or an error, or <see langword="null"/>.</param>
public sealed record ChatCompleted(ChatMessage Message, ChatStopReason StopReason, ChatUsage Usage, string? Detail = null) : ChatStreamEvent;
