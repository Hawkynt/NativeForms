using System.Net;
using System.Runtime.CompilerServices;
using Hawkynt.NativeForms.Design;

namespace Hawkynt.NativeForms.Designer;

/// <summary>
/// The in-app MCP server behind Tools &gt; Serve over MCP: it serves the form open in the window over loopback
/// HTTP, runs every change on the UI thread, and sends it through the approval gate of the open form. Changes
/// that need asking wait in an approval window (<see cref="AssistantApprovalView"/>). Changes are not saved:
/// they are undo steps in the open document, as the user's own are.
/// </summary>
internal sealed class DesignerMcpService : IAssistantApproval, IAsyncDisposable {
  /// <summary>The port used unless another is set.</summary>
  public const int DefaultPort = 8765;

  private readonly DesignerWindow _window;
  private readonly ConditionalWeakTable<DesignerCommands, AssistantApprovalGate> _gates = [];
  private DesignerMcpHttpServer? _http;
  private Form? _approvalWindow;
  private AssistantApprovalView? _view;
  private AssistantApprovalGate? _viewGate;

  /// <summary>Creates the service of a window; it serves nothing until <see cref="Start"/>.</summary>
  public DesignerMcpService(DesignerWindow window) {
    ArgumentNullException.ThrowIfNull(window);
    _window = window;
  }

  /// <summary>The loopback port.</summary>
  public int Port { get; set; } = DefaultPort;

  /// <summary>The HTTP host while serving, else <see langword="null"/>.</summary>
  public DesignerMcpHttpServer? Http => _http;

  /// <summary>Whether it serves.</summary>
  public bool IsServing => _http is not null;

  /// <summary>The approval gate of the open form, or <see langword="null"/> without one.</summary>
  public AssistantApprovalGate? Gate => _window.Session is { } session ? this.GateFor(session.Commands) : null;

  /// <summary>Shows the approval window; tests without a message loop replace it.</summary>
  internal Action<Form> ShowWindow { get; set; } = static window => window.Show();

  /// <summary>The approval view while its window exists (tests answer through it).</summary>
  public AssistantApprovalView? ApprovalView => _view;

  /// <summary>Starts serving on the UI thread's context.</summary>
  /// <returns><see langword="null"/>, or why it could not start (the port is taken).</returns>
  public string? Start() {
    if (_http is not null)
      return null;

    var server = new DesignerMcpServer(() => _window.Session is { } session ? DesignerMcpHost.Source(session, _window.Rules) : null) {
      Approval = this,
      Context = SynchronizationContext.Current,
    };
    var http = new DesignerMcpHttpServer(server, this.Port);
    try {
      http.Start();
    } catch (HttpListenerException e) {
      _ = http.DisposeAsync();
      return $"Port {this.Port} cannot be used: {e.Message}";
    }

    _http = http;
    return null;
  }

  /// <summary>Stops serving; waiting changes are skipped.</summary>
  public async Task StopAsync() {
    if (_http is not { } http)
      return;

    _http = null;
    await http.DisposeAsync();
    _approvalWindow?.Close();
    _approvalWindow = null;
    _view = null;
    _viewGate = null;
  }

  /// <inheritdoc/>
  public ValueTask DisposeAsync() => new(this.StopAsync());

  /// <inheritdoc/>
  public ValueTask<AssistantToolDecision> ReviewAsync(AssistantToolRequest request, CancellationToken cancellationToken) {
    ArgumentNullException.ThrowIfNull(request);
    return this.Gate is { } gate ? gate.ReviewAsync(request, cancellationToken) : ValueTask.FromResult(AssistantToolDecision.Decline);
  }

  private AssistantApprovalGate GateFor(DesignerCommands commands) => _gates.GetValue(commands, c => {
    var gate = new AssistantApprovalGate(c);
    gate.Ask = (change, cancellationToken) => this.AskAsync(gate, change, cancellationToken);
    return gate;
  });

  // Shows the change in the approval window (one per gate) and waits for the answer.
  private ValueTask<AssistantApprovalChoice> AskAsync(AssistantApprovalGate gate, AssistantPendingChange change, CancellationToken cancellationToken) {
    if (_view is not { } view || _approvalWindow is not { } window || _viewGate != gate) {
      _approvalWindow?.Close();
      view = new AssistantApprovalView(gate) { Dock = DockStyle.Fill };
      window = new Form { Text = "Approve changes - NativeForms Designer", ClientSize = new(760, 480), StartPosition = FormStartPosition.CenterParent };
      window.Controls.Add(view);
      window.FormClosed += (_, _) => {
        while (view.Current is not null)
          view.Answer(AssistantApprovalChoice.Skip);

        if (_approvalWindow == window) {
          _approvalWindow = null;
          _view = null;
          _viewGate = null;
        }
      };
      _view = view;
      _approvalWindow = window;
      _viewGate = gate;
    }

    this.ShowWindow(window);
    return view.AskAsync(change, cancellationToken);
  }
}
