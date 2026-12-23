namespace Hawkynt.NativeForms;

// The help, accessibility and drag-feedback events of System.Windows.Forms.Control (#441). Like the
// events of Control.Events.cs their handlers live in the sparse event list, so a control nobody
// listens to pays nothing for any of them (PRD §4).
public abstract partial class Control {
  private static readonly object _queryAccessibilityHelpEvent = new();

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
}
