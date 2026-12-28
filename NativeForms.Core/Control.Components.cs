using System.ComponentModel;

namespace Hawkynt.NativeForms;

// What a control inherits from System.ComponentModel.Component in Windows Forms and custom controls are written
// against (#1030). The handler list is an attached entry made on first use, so a control without one pays nothing.
public abstract partial class Control {
  private static readonly object _handlerListKey = new();

  /// <summary>
  /// The handlers of the events a derived control declares itself, as <c>System.ComponentModel.Component.Events</c>:
  /// <c>add { Events.AddHandler(_key, value); }</c> and <c>((EventHandler?)Events[_key])?.Invoke(this, e)</c>. The
  /// control's own events are not in it. Disposing the control empties it, after <see cref="Disposed"/> was raised.
  /// </summary>
  protected EventHandlerList Events {
    get {
      if (this.TryGetAttached(_handlerListKey, out var list))
        return (EventHandlerList)list!;

      var made = new EventHandlerList();
      this.SetAttached(_handlerListKey, made);
      return made;
    }
  }

  /// <summary>
  /// Whether the control runs inside a designer: never. The NativeForms designer reads a project's controls from its
  /// sources and does not run them, so code that asks for it takes its run-time path.
  /// </summary>
  [Browsable(false)]
  protected bool DesignMode => false;

  /// <summary>
  /// Asks for a repaint of the control and, when <paramref name="invalidateChildren"/> says so, of everything inside
  /// it. A child paints a surface of its own here, so without it only the control itself repaints.
  /// </summary>
  // Below Invalidate(Rectangle), which Invalidate(new(…)) means.
  [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
  public void Invalidate(bool invalidateChildren) {
    this.Invalidate();
    if (!invalidateChildren || _controls is not { } children)
      return;

    for (var i = 0; i < children.Count; ++i)
      children[i].Invalidate(true);
  }

  /// <summary>Empties <see cref="Events"/>, when there is one.</summary>
  private void DisposeHandlerList() {
    if (this.TryGetAttached(_handlerListKey, out var list))
      ((EventHandlerList)list!).Dispose();
  }

  /// <summary>Runs <see cref="WndProc"/> for a message no <see cref="NativeWindow"/> kept.</summary>
  internal void ReceiveMessage(ref Message m) => this.WndProc(ref m);
}
