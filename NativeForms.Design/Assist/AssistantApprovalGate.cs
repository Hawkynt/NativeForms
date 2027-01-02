using System.Text.Json.Nodes;

namespace Hawkynt.NativeForms.Design;

/// <summary>Who runs designer commands right now: the user, the assistant pane, an MCP client. Flows with async calls.</summary>
/// <example>
/// <code>
/// using (DesignerCommandOrigin.Use("MCP: vscode"))
///   commands.Execute("property.set", args);      // the activity log records "MCP: vscode"
/// </code>
/// </example>
public static class DesignerCommandOrigin {
  /// <summary>The origin of commands run by the user through the designer's own UI.</summary>
  public const string User = "User";

  private static readonly AsyncLocal<string?> _Current = new();

  /// <summary>The current origin; <see cref="User"/> unless a caller set another.</summary>
  public static string Current => _Current.Value ?? User;

  /// <summary>Sets the origin until the returned scope is disposed.</summary>
  public static IDisposable Use(string origin) {
    ArgumentException.ThrowIfNullOrEmpty(origin);
    var previous = _Current.Value;
    _Current.Value = origin;
    return new Scope(previous);
  }

  private sealed class Scope(string? previous) : IDisposable {
    public void Dispose() => _Current.Value = previous;
  }
}

/// <summary>How much the user trusts automated changes.</summary>
public enum AssistantApprovalMode {
  /// <summary>Every change waits for Apply (the default).</summary>
  AskEveryChange,

  /// <summary>Only changes to the code-behind wait; design changes apply at once (still undoable).</summary>
  AskCodeChanges,

  /// <summary>Changes apply at once; each turn stays one undo step.</summary>
  ApplyAutomatically,
}

/// <summary>The user's answer to a pending change.</summary>
public enum AssistantApprovalChoice {
  /// <summary>Apply this change.</summary>
  Apply,

  /// <summary>Do not apply it; the caller is told the user declined.</summary>
  Skip,

  /// <summary>Apply this change and every further one of the same turn without asking.</summary>
  ApplyAll,
}

/// <summary>A change waiting for the user: the command, its arguments, who asks, and the per-file diff of its preview.</summary>
/// <param name="Request">The validated tool call.</param>
/// <param name="Preview">What the command would change, per file.</param>
/// <param name="Origin">Who asks (<c>Assistant</c>, <c>MCP: client</c>).</param>
public sealed record AssistantPendingChange(AssistantToolRequest Request, DesignerCommandPreview Preview, string Origin) {
  /// <summary>Whether the change touches the code-behind.</summary>
  public bool TouchesCode { get; init; }
}

/// <summary>One entry of the activity log.</summary>
/// <param name="Time">When it happened (UTC).</param>
/// <param name="Origin">Who ran or asked: <see cref="DesignerCommandOrigin.User"/>, the assistant pane, an MCP client.</param>
/// <param name="Command">The command's name.</param>
/// <param name="Arguments">Its arguments.</param>
/// <param name="Outcome">What happened: <c>applied</c>, <c>unchanged</c>, <c>failed: …</c>, <c>declined</c>.</param>
public sealed record AssistantActivity(DateTimeOffset Time, string Origin, string Command, JsonObject Arguments, string Outcome);

/// <summary>
/// The executed and declined commands of a session with their origin, newest last. It follows
/// <see cref="DesignerCommands.Executed"/>, so it sees every command, whoever ran it.
/// </summary>
public sealed class AssistantActivityLog {
  private readonly List<AssistantActivity> _entries = [];

  /// <summary>Follows the commands of <paramref name="commands"/>.</summary>
  public AssistantActivityLog(DesignerCommands commands) {
    ArgumentNullException.ThrowIfNull(commands);
    commands.Executed += (_, e) => this.Add(new(DateTimeOffset.UtcNow, DesignerCommandOrigin.Current, e.Command.Name, (JsonObject)e.Arguments.DeepClone(),
      e.Result.Error is { } error ? "failed: " + error : e.Result.Changed ? "applied" : "unchanged"));
  }

  /// <summary>The entries, oldest first.</summary>
  public IReadOnlyList<AssistantActivity> Entries => _entries;

  /// <summary>Raised after an entry was added.</summary>
  public event EventHandler<AssistantActivity>? Added;

  /// <summary>Records something the command layer does not see (a declined change).</summary>
  public void Add(AssistantActivity entry) {
    ArgumentNullException.ThrowIfNull(entry);
    _entries.Add(entry);
    this.Added?.Invoke(this, entry);
  }
}

/// <summary>
/// The approval gate between automated callers (the assistant, MCP clients) and the designer: it previews each
/// change and, as <see cref="Mode"/> says, lets it through or asks the user through <see cref="Ask"/>, showing the
/// command's per-file diff with Apply, Skip and Apply all. Commands that change nothing (queries, renders) never
/// ask. Applied changes stay normal undo steps, grouped per assistant turn by the tool loop.
/// </summary>
/// <example>
/// <code>
/// var gate = new AssistantApprovalGate(session.Commands) { Ask = (change, ct) => pane.AskAsync(change, ct) };
/// var loop = new AssistantToolLoop(provider, tools) { Approval = gate };
/// </code>
/// </example>
public sealed class AssistantApprovalGate : IAssistantApproval {
  private readonly HashSet<string> _approvedTurns = new(StringComparer.Ordinal);

  /// <summary>A gate over <paramref name="commands"/>, with its own activity log.</summary>
  public AssistantApprovalGate(DesignerCommands commands) {
    ArgumentNullException.ThrowIfNull(commands);
    this.Commands = commands;
    this.Activity = new(commands);
  }

  /// <summary>The command layer the changes run on.</summary>
  public DesignerCommands Commands { get; }

  /// <summary>The executed and declined commands with their origin.</summary>
  public AssistantActivityLog Activity { get; }

  /// <summary>How much to ask; <see cref="AssistantApprovalMode.AskEveryChange"/> by default.</summary>
  public AssistantApprovalMode Mode { get; set; } = AssistantApprovalMode.AskEveryChange;

  /// <summary>
  /// Asks the user about a pending change (the approval view). Without it, a change that needs asking is
  /// declined: nothing changes behind the user's back.
  /// </summary>
  public Func<AssistantPendingChange, CancellationToken, ValueTask<AssistantApprovalChoice>>? Ask { get; set; }

  /// <summary>Raised when a change waits for the user, before <see cref="Ask"/> is called.</summary>
  public event EventHandler<AssistantPendingChange>? Pending;

  /// <inheritdoc/>
  public async ValueTask<AssistantToolDecision> ReviewAsync(AssistantToolRequest request, CancellationToken cancellationToken) {
    ArgumentNullException.ThrowIfNull(request);
    DesignerCommandPreview preview;
    try {
      preview = this.Commands.Preview(request.Command.Name, request.Input);
    } catch (DesignerCommandException) {
      return AssistantToolDecision.Run; // Execute refuses it the same way and the caller hears why; nothing changes.
    }

    if (!preview.HasChanges || this.Mode == AssistantApprovalMode.ApplyAutomatically || _approvedTurns.Contains(request.TurnKey))
      return AssistantToolDecision.Run;

    var touchesCode = preview.Files.Any(f => string.Equals(f.File, this.Commands.CodeFileName, StringComparison.Ordinal));
    if (this.Mode == AssistantApprovalMode.AskCodeChanges && !touchesCode)
      return AssistantToolDecision.Run;

    var change = new AssistantPendingChange(request, preview, DesignerCommandOrigin.Current) { TouchesCode = touchesCode };
    this.Pending?.Invoke(this, change);
    var choice = this.Ask is { } ask ? await ask(change, cancellationToken) : AssistantApprovalChoice.Skip;
    switch (choice) {
      case AssistantApprovalChoice.ApplyAll:
        _approvedTurns.Add(request.TurnKey);
        return AssistantToolDecision.Run;
      case AssistantApprovalChoice.Apply:
        return AssistantToolDecision.Run;
      default:
        this.Activity.Add(new(DateTimeOffset.UtcNow, change.Origin, request.Command.Name, (JsonObject)request.Input.DeepClone(), "declined"));
        return AssistantToolDecision.Decline;
    }
  }
}
