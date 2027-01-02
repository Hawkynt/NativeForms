namespace Hawkynt.NativeForms;

// Deterministic disposal of a control, as System.Windows.Forms.Control (#578): the overridable Dispose(bool)
// custom-control libraries release their own state in. Both flags are bits of the packed state and the
// Disposed event lives in the sparse event list, so a control that is never disposed pays nothing for it.
public abstract partial class Control : IDisposable {
  private static readonly object _disposedEvent = new();

  /// <summary>Whether <see cref="Dispose()"/> has run. A disposed control has left its parent and holds no peer.</summary>
  public bool IsDisposed => (_state & State.Disposed) != 0;

  /// <summary>Whether the control is being disposed: true while <see cref="Dispose()"/> runs, overrides of
  /// <see cref="Dispose(bool)"/> included.</summary>
  public bool Disposing => (_state & State.Disposing) != 0;

  /// <summary>Raised once, after the control has been disposed.</summary>
  public event EventHandler? Disposed {
    add => this.AddHandler(_disposedEvent, value);
    remove => this.RemoveHandler(_disposedEvent, value);
  }

  /// <summary>
  /// Disposes the control and its children: runs <see cref="Dispose(bool)"/> once, then raises
  /// <see cref="Disposed"/>. Calling it again, or from inside the disposal, does nothing.
  /// </summary>
  public void Dispose() {
    if ((_state & (State.Disposing | State.Disposed)) != 0)
      return;

    _state |= State.Disposing;
    try {
      this.Dispose(true);
    } finally {
      _state &= ~State.Disposing;
    }

    GC.SuppressFinalize(this);
    if (this.IsDisposed)
      this.RaiseEvent(_disposedEvent, EventArgs.Empty);

    this.DisposeHandlerList();
  }

  /// <summary>
  /// Releases the control: leaves the parent (which releases the native peer of the whole subtree; a control
  /// without a parent releases its own), disposes the children, then marks it <see cref="IsDisposed"/>. A derived
  /// control releases its own resources and calls the base last, so the peer is still there while it does.
  /// </summary>
  /// <param name="disposing"><see langword="true"/> from <see cref="Dispose()"/>; <see langword="false"/> only
  /// from a finalizer, which the toolkit's controls do not declare.</param>
  protected virtual void Dispose(bool disposing) {
    if (!disposing || this.IsDisposed)
      return;

    this.SuspendLayout();
    try {
      // The peer goes first, the whole subtree in one pass, as WinForms destroys the handle before it
      // disposes the children; they then leave a container that no longer lays anything out.
      if (this.Parent is { } parent)
        parent.Controls.Remove(this);
      else
        this.DisposePeerTree();

      if (_controls is { } children)
        for (var i = children.Count - 1; i >= 0; --i)
          if (i < children.Count)
            children[i].Dispose();
    } finally {
      this.ResumeLayout(false);
      _state |= State.Disposed;
    }
  }
}
