using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Hawkynt.NativeForms.Design;

/// <summary>The designer commands as tools for a model: names a provider accepts, descriptions and the commands' own argument schemas.</summary>
/// <example>
/// <code>
/// var tools = new DesignerCommandTools(session.Commands);
/// tools.Definitions[0].Name;                       // component_add
/// tools.Find("property_set")?.Name;                // property.set
/// </code>
/// </example>
public sealed class DesignerCommandTools {
  /// <summary>Exposes the commands of <paramref name="commands"/>.</summary>
  public DesignerCommandTools(DesignerCommands commands) {
    ArgumentNullException.ThrowIfNull(commands);
    this.Commands = commands;
  }

  /// <summary>The command layer the tools run through.</summary>
  public DesignerCommands Commands { get; }

  /// <summary>Which commands are offered; <see langword="null"/> offers all.</summary>
  public Func<DesignerCommand, bool>? Filter { get; set; }

  /// <summary>One tool per offered command, in registration order.</summary>
  public IReadOnlyList<ChatToolDefinition> Definitions
    => [.. this.Commands.All.Where(c => this.Filter?.Invoke(c) ?? true).Select(c => new ChatToolDefinition(ToolName(c.Name), c.Title + ". " + c.Description, c.Arguments))];

  /// <summary>The tool name of a command: dots become underscores (<c>property.set</c> → <c>property_set</c>), since providers allow only letters, digits, <c>_</c> and <c>-</c>.</summary>
  public static string ToolName(string command) => command.Replace('.', '_');

  /// <summary>The offered command behind a tool name, or <see langword="null"/>.</summary>
  public DesignerCommand? Find(string toolName) {
    foreach (var command in this.Commands.All)
      if (string.Equals(ToolName(command.Name), toolName, StringComparison.Ordinal) && (this.Filter?.Invoke(command) ?? true))
        return command;

    return null;
  }
}

/// <summary>A tool call that passed parsing and schema validation and waits for the approval gate.</summary>
/// <param name="Call">The model's call.</param>
/// <param name="Command">The designer command it runs.</param>
/// <param name="Input">The parsed and validated arguments.</param>
/// <param name="TurnKey">The merge key of the assistant turn: every change of one turn is one undo step.</param>
public sealed record AssistantToolRequest(ChatToolCall Call, DesignerCommand Command, JsonObject Input, string TurnKey);

/// <summary>What the approval gate decided for a tool call.</summary>
public enum AssistantToolDecision {
  /// <summary>Run it.</summary>
  Run,

  /// <summary>Do not run it; the model is told the user declined.</summary>
  Decline,
}

/// <summary>Decides, per tool call, whether it runs: the hook of the approval gate.</summary>
public interface IAssistantApproval {
  /// <summary>Decides for one call; may wait for the user.</summary>
  ValueTask<AssistantToolDecision> ReviewAsync(AssistantToolRequest request, CancellationToken cancellationToken);
}

/// <summary>Approvals that need no user.</summary>
public static class AssistantApprovals {
  /// <summary>Runs every call (changes stay undoable).</summary>
  public static IAssistantApproval RunAll { get; } = new Fixed(AssistantToolDecision.Run);

  /// <summary>Declines every call.</summary>
  public static IAssistantApproval DeclineAll { get; } = new Fixed(AssistantToolDecision.Decline);

  private sealed class Fixed(AssistantToolDecision decision) : IAssistantApproval {
    public ValueTask<AssistantToolDecision> ReviewAsync(AssistantToolRequest request, CancellationToken cancellationToken) => ValueTask.FromResult(decision);
  }
}

/// <summary>What the tool loop reports while a turn runs.</summary>
public abstract record AssistantEvent;

/// <summary>A provider event, passed on as it streams (text, reasoning, tool-call deltas).</summary>
public sealed record AssistantStreamed(ChatStreamEvent Event) : AssistantEvent;

/// <summary>A tool call ran through the command layer.</summary>
public sealed record AssistantToolExecuted(ChatToolCall Call, DesignerCommandResult Result) : AssistantEvent;

/// <summary>A tool call did not run: invalid JSON, a schema error, an unknown tool, a refusal by the command, or the user declined.</summary>
/// <param name="Call">The call.</param>
/// <param name="Reason">Why, as the model is told.</param>
/// <param name="Declined">Whether the approval gate declined it.</param>
public sealed record AssistantToolRefused(ChatToolCall Call, string Reason, bool Declined = false) : AssistantEvent;

/// <summary>The turn ended early: the reply hit the token limit, the model refused, the provider failed, or the round limit was reached.</summary>
/// <param name="Reason">The stop reason.</param>
/// <param name="Explanation">What to show the user.</param>
/// <param name="NotRun">Tool calls of the last reply that were not run.</param>
public sealed record AssistantTurnStopped(ChatStopReason Reason, string Explanation, IReadOnlyList<ChatToolCall> NotRun) : AssistantEvent;

/// <summary>The turn ended normally.</summary>
/// <param name="Reply">The model's last message.</param>
/// <param name="Usage">Tokens used over the whole turn.</param>
public sealed record AssistantTurnCompleted(ChatMessage Reply, ChatUsage Usage) : AssistantEvent;

/// <summary>
/// Runs one assistant turn: sends the conversation, streams the reply, and executes the tool calls it asks for,
/// round after round, until the model ends its turn. Every tool call goes through the designer command layer:
/// its input is parsed as JSON and checked against the command's schema first (a failure goes back to the model
/// as an error result, and nothing runs), then the approval gate decides, then the command runs as an undoable
/// step. All steps of one turn share a merge key, so one undo reverts the turn. When a reply stops for
/// <c>max_tokens</c>, a refusal or an error, none of its tool calls run and the user is told why.
/// </summary>
/// <example>
/// <code>
/// var loop = new AssistantToolLoop(provider, new DesignerCommandTools(session.Commands)) { Model = "claude-opus-5-5" };
/// await foreach (var e in loop.RunAsync(ChatMessage.User("Make the OK button the default.")))
///   if (e is AssistantStreamed { Event: ChatTextDelta d }) Console.Write(d.Text);
/// </code>
/// </example>
public sealed class AssistantToolLoop {
  private readonly List<ChatMessage> _conversation = [];

  /// <summary>Creates a loop; nothing is sent until <see cref="RunAsync"/>.</summary>
  public AssistantToolLoop(IChatProvider provider, DesignerCommandTools tools) {
    ArgumentNullException.ThrowIfNull(provider);
    ArgumentNullException.ThrowIfNull(tools);
    this.Provider = provider;
    this.Tools = tools;
  }

  /// <summary>The provider the requests go to.</summary>
  public IChatProvider Provider { get; set; }

  /// <summary>The tools offered.</summary>
  public DesignerCommandTools Tools { get; }

  /// <summary>The model id.</summary>
  public string Model { get; set; } = "default";

  /// <summary>The system prompt.</summary>
  public string? System { get; set; }

  /// <summary>Stable context sent after the system prompt (cached by providers that cache).</summary>
  public string? StableContext { get; set; }

  /// <summary>The most tokens one reply may have.</summary>
  public int MaxTokens { get; set; } = 16000;

  /// <summary>The most model calls of one turn; a turn still asking for tools after that stops.</summary>
  public int MaxRounds { get; set; } = 16;

  /// <summary>Who the changes come from, for the activity log (<see cref="DesignerCommandOrigin"/>).</summary>
  public string Origin { get; set; } = "Assistant";

  /// <summary>The approval gate; by default every call runs (and stays undoable).</summary>
  public IAssistantApproval Approval { get; set; } = AssistantApprovals.RunAll;

  /// <summary>The conversation so far: user messages, replies and tool results.</summary>
  public IReadOnlyList<ChatMessage> Conversation => _conversation;

  /// <summary>Forgets the conversation.</summary>
  public void Clear() => _conversation.Clear();

  /// <summary>Runs one turn for a user message.</summary>
  /// <param name="message">The user's message.</param>
  /// <param name="volatileContext">Context for this turn only (selection, screenshot), sent last and not kept.</param>
  /// <param name="cancellationToken">Stops the turn; changes already made stay (and are undoable).</param>
  public async IAsyncEnumerable<AssistantEvent> RunAsync(ChatMessage message, IReadOnlyList<ChatPart>? volatileContext = null, [EnumeratorCancellation] CancellationToken cancellationToken = default) {
    ArgumentNullException.ThrowIfNull(message);
    if (message.Role != ChatRole.User)
      throw new ArgumentException("A turn starts with a user message.", nameof(message));

    _conversation.Add(message);
    var turnKey = "assistant-turn:" + Guid.NewGuid().ToString("N");
    this.Tools.Commands.History.EndMerge();
    var usage = default(ChatUsage);
    for (var round = 0; ; ++round) {
      if (round >= this.MaxRounds) {
        yield return new AssistantTurnStopped(ChatStopReason.ToolUse, $"The assistant stopped after {this.MaxRounds} rounds of tool calls.", []);
        yield break;
      }

      var request = new ChatRequest {
        Model = this.Model,
        System = this.System,
        StableContext = this.StableContext,
        Messages = [.. _conversation],
        VolatileContext = volatileContext ?? [],
        Tools = this.Tools.Definitions,
        MaxTokens = this.MaxTokens,
      };

      ChatCompleted? completed = null;
      string? failure = null;
      var stream = this.Provider.StreamAsync(request, cancellationToken).GetAsyncEnumerator(cancellationToken);
      try {
        while (true) {
          ChatStreamEvent current;
          try {
            if (!await stream.MoveNextAsync())
              break;

            current = stream.Current;
          } catch (ChatProviderException e) {
            failure = e.Message;
            break;
          }

          if (current is ChatCompleted done) {
            completed = done;
            break;
          }

          yield return new AssistantStreamed(current);
        }
      } finally {
        await stream.DisposeAsync();
      }

      if (completed is null) {
        yield return new AssistantTurnStopped(ChatStopReason.Error, failure ?? "The provider ended the reply without completing it.", []);
        yield break;
      }

      usage += completed.Usage;
      var reply = completed.Message;
      var calls = reply.ToolCalls.ToList();
      if (completed.StopReason is ChatStopReason.MaxTokens or ChatStopReason.Refusal or ChatStopReason.Error) {
        // A tool call of a cut-off or refused reply never runs, and the conversation keeps no call without a result.
        var kept = reply.Parts.Where(p => p is not ChatToolCall).ToList();
        if (kept.Count > 0)
          _conversation.Add(reply with { Parts = kept });

        yield return new AssistantTurnStopped(completed.StopReason, Explain(completed, calls.Count), calls);
        yield break;
      }

      _conversation.Add(reply);
      if (calls.Count == 0) {
        yield return new AssistantTurnCompleted(reply, usage);
        yield break;
      }

      List<ChatPart> results = [];
      foreach (var call in calls) {
        cancellationToken.ThrowIfCancellationRequested();
        var (result, report) = await this.RunToolAsync(call, turnKey, cancellationToken);
        results.Add(result);
        yield return report;
      }

      _conversation.Add(new(ChatRole.User, results));
    }
  }

  private async Task<(ChatToolResult Result, AssistantEvent Report)> RunToolAsync(ChatToolCall call, string turnKey, CancellationToken cancellationToken) {
    (ChatToolResult, AssistantEvent) Refuse(string reason, bool declined = false)
      => (new(call.Id, new JsonObject { ["error"] = reason }.ToJsonString(), true), new AssistantToolRefused(call, reason, declined));

    var command = this.Tools.Find(call.Name);
    if (command is null)
      return Refuse($"There is no tool '{call.Name}'.");

    JsonObject input;
    try {
      var node = string.IsNullOrWhiteSpace(call.InputJson) ? new JsonObject() : JsonNode.Parse(call.InputJson);
      if (node is not JsonObject obj)
        return Refuse("The input must be a JSON object.");

      input = obj;
    } catch (JsonException e) {
      return Refuse("The input is not valid JSON: " + e.Message);
    }

    var errors = DesignerSchema.Validate(command.Arguments, input);
    if (errors.Count > 0)
      return Refuse("The input does not match the tool's schema: " + string.Join("; ", errors.Select(e => e.ToString())));

    using var origin = DesignerCommandOrigin.Use(this.Origin);
    var decision = await this.Approval.ReviewAsync(new(call, command, input, turnKey), cancellationToken);
    if (decision == AssistantToolDecision.Decline)
      return Refuse("The user declined this change.", declined: true);

    DesignerCommandResult result;
    try {
      result = this.Tools.Commands.Execute(command.Name, input, turnKey);
    } catch (DesignerCommandException e) {
      return Refuse(e.Message);
    }

    if (result.Error is { } error)
      return Refuse(error);

    var content = new JsonObject { ["changed"] = result.Changed, ["result"] = result.Result.DeepClone() };
    return (new(call.Id, content.ToJsonString()), new AssistantToolExecuted(call, result));
  }

  private static string Explain(ChatCompleted completed, int calls) {
    var notRun = calls == 0 ? string.Empty : calls == 1 ? " The tool call in it was not run." : $" The {calls} tool calls in it were not run.";
    return completed.StopReason switch {
      ChatStopReason.MaxTokens => "The reply reached the token limit and was cut off." + notRun,
      ChatStopReason.Refusal => "The model declined to continue" + (completed.Detail is { Length: > 0 } d ? ": " + d : ".") + notRun,
      _ => "The provider failed" + (completed.Detail is { Length: > 0 } e ? ": " + e : ".") + notRun,
    };
  }
}
