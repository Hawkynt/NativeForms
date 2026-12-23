namespace Hawkynt.NativeForms;

// The help, accessibility and drag-feedback events of System.Windows.Forms.Control (#441). Like the
// events of Control.Events.cs their handlers live in the sparse event list, so a control nobody
// listens to pays nothing for any of them (PRD §4).
public abstract partial class Control {
  private static readonly object _queryAccessibilityHelpEvent = new();
  private static readonly object _giveFeedbackEvent = new();
  private static readonly object _queryContinueDragEvent = new();
  private static readonly object _mouseCaptureChangedEvent = new();

  /// <summary>
  /// Raised when the control loses the mouse it captured: a press on it captures the mouse until the
  /// button is released, so this follows the release (after <see cref="MouseUp"/>), a drag handed to the
  /// operating system, and the platform taking the mouse away mid-press (another window capturing it, a
  /// broken grab) — after which the press sees no release and no <see cref="MouseClick"/>.
  /// </summary>
  public event EventHandler? MouseCaptureChanged {
    add => this.AddHandler(_mouseCaptureChangedEvent, value);
    remove => this.RemoveHandler(_mouseCaptureChangedEvent, value);
  }

  /// <summary>Raises <see cref="MouseCaptureChanged"/>.</summary>
  protected virtual void OnMouseCaptureChanged(EventArgs e) => this.RaiseEvent(_mouseCaptureChangedEvent, e);

  /// <summary>
  /// Raised when an accessibility client asks for help on the control: its
  /// <see cref="AccessibleObject.Help"/> or <see cref="AccessibleObject.GetHelpTopic"/>, which UI Automation
  /// reads as the help text and macOS as <c>accessibilityHelp</c>. The handler fills in the answer;
  /// <see cref="HelpProvider"/> subscribes it for every control it shows help for.
  /// </summary>
  public event EventHandler<QueryAccessibilityHelpEventArgs>? QueryAccessibilityHelp {
    add => this.AddHandler(_queryAccessibilityHelpEvent, value);
    remove => this.RemoveHandler(_queryAccessibilityHelpEvent, value);
  }

  /// <summary>Raises <see cref="QueryAccessibilityHelp"/>.</summary>
  protected virtual void OnQueryAccessibilityHelp(QueryAccessibilityHelpEventArgs e)
      => (this.GetHandler(_queryAccessibilityHelpEvent) as EventHandler<QueryAccessibilityHelpEventArgs>)?.Invoke(this, e);

  /// <summary>
  /// The answer of <see cref="QueryAccessibilityHelp"/>, or <see langword="null"/> when nobody handles it —
  /// the Windows Forms rule: without a handler the accessible object answers on its own.
  /// </summary>
  internal QueryAccessibilityHelpEventArgs? QueryAccessibilityHelpArgs() {
    if (this.GetHandler(_queryAccessibilityHelpEvent) is null)
      return null;

    var e = new QueryAccessibilityHelpEventArgs();
    this.OnQueryAccessibilityHelp(e);
    return e;
  }

  /// <summary>
  /// Raised on the source of a drag started with <see cref="DoDragDrop(object, DragDropEffects)"/> each
  /// time the effect under the pointer may have changed: after every enter, move over and leave of a drop
  /// target, and for a drag handed to the operating system each time the platform asks for feedback.
  /// Clearing <see cref="GiveFeedbackEventArgs.UseDefaultCursors"/> keeps the platform's drag cursors off,
  /// for a source that shows its own feedback.
  /// </summary>
  public event EventHandler<GiveFeedbackEventArgs>? GiveFeedback {
    add => this.AddHandler(_giveFeedbackEvent, value);
    remove => this.RemoveHandler(_giveFeedbackEvent, value);
  }

  /// <summary>Raises <see cref="GiveFeedback"/>.</summary>
  protected virtual void OnGiveFeedback(GiveFeedbackEventArgs e)
      => (this.GetHandler(_giveFeedbackEvent) as EventHandler<GiveFeedbackEventArgs>)?.Invoke(this, e);

  /// <summary>Routes the drag engine's feedback request into <see cref="OnGiveFeedback"/>.</summary>
  internal void RaiseGiveFeedback(GiveFeedbackEventArgs e) => this.OnGiveFeedback(e);

  /// <summary>
  /// Raised on the source of a drag whenever the keyboard or mouse state changes while it is in flight:
  /// each pointer move, each key, and the release of the button. <see cref="QueryContinueDragEventArgs.Action"/>
  /// arrives as what happens by default — <see cref="DragAction.Cancel"/> for Escape,
  /// <see cref="DragAction.Drop"/> for the release, <see cref="DragAction.Continue"/> otherwise — and a
  /// handler may change it, to cancel a drag early or to keep it going.
  /// </summary>
  public event EventHandler<QueryContinueDragEventArgs>? QueryContinueDrag {
    add => this.AddHandler(_queryContinueDragEvent, value);
    remove => this.RemoveHandler(_queryContinueDragEvent, value);
  }

  /// <summary>Raises <see cref="QueryContinueDrag"/>.</summary>
  protected virtual void OnQueryContinueDrag(QueryContinueDragEventArgs e)
      => (this.GetHandler(_queryContinueDragEvent) as EventHandler<QueryContinueDragEventArgs>)?.Invoke(this, e);

  /// <summary>Whether a handler listens to <see cref="GiveFeedback"/> or <see cref="QueryContinueDrag"/>.</summary>
  internal bool ListensToDragFeedback
      => this.GetHandler(_giveFeedbackEvent) is not null || this.GetHandler(_queryContinueDragEvent) is not null;

  /// <summary>Routes the drag engine's query into <see cref="OnQueryContinueDrag"/>.</summary>
  internal void RaiseQueryContinueDrag(QueryContinueDragEventArgs e) => this.OnQueryContinueDrag(e);
}
