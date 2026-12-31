namespace Hawkynt.NativeForms;

/// <summary>
/// Watches the messages of a control from outside it, as <c>System.Windows.Forms.NativeWindow</c>: after
/// <see cref="AssignHandle"/> with a control's <see cref="Control.Handle"/> the messages the control would get at its
/// <see cref="Control.WndProc"/> arrive at this window's <see cref="WndProc"/> first, and
/// <c>base.WndProc(ref m)</c> passes them on to it.
/// </summary>
/// <remarks>
/// The messages are the ones <c>docs/backends.md</c> lists for <see cref="Control.WndProc"/>: every message of a form
/// or native control on Win32, the key, character, pointer and wheel messages everywhere else and for owner-drawn
/// controls. A handle that is no realized toolkit control's is kept, but no message arrives for it. Several windows can
/// watch one handle; the last one assigned is asked first. The handle is released when the control gives it up.
/// </remarks>
public partial class NativeWindow : IWin32Window {
  /// <summary>The last window assigned to each watched handle; the ones before it hang off <see cref="_previous"/>.</summary>
  private static readonly Dictionary<nint, NativeWindow> _windows = [];

  /// <summary>The control whose message is on its way through the windows, for the last of them to pass it to.</summary>
  [ThreadStatic]
  private static Control? _target;

  private NativeWindow? _previous;

  /// <summary>Creates a window that watches nothing yet.</summary>
  public NativeWindow() { }

  /// <inheritdoc/>
  public nint Handle { get; private set; }

  /// <summary>The window that was last assigned <paramref name="handle"/>, or <see langword="null"/>.</summary>
  public static NativeWindow? FromHandle(nint handle) => _windows.GetValueOrDefault(handle);

  /// <summary>Starts to watch the control with this handle.</summary>
  /// <param name="handle">A realized control's <see cref="Control.Handle"/>.</param>
  /// <exception cref="InvalidOperationException">The window already watches a handle.</exception>
  public void AssignHandle(nint handle) {
    if (this.Handle != 0)
      throw new InvalidOperationException("The window already has a handle; call ReleaseHandle first.");
    if (handle == 0)
      return;

    _previous = _windows.GetValueOrDefault(handle);
    _windows[handle] = this;
    this.Handle = handle;
    this.OnHandleChange();
  }

  /// <summary>Stops watching; without a handle it does nothing.</summary>
  public virtual void ReleaseHandle() {
    var handle = this.Handle;
    if (handle == 0)
      return;

    var top = _windows[handle];
    if (!ReferenceEquals(top, this)) {
      while (!ReferenceEquals(top._previous, this))
        top = top._previous!;
      top._previous = _previous;
    } else if (_previous is { } previous)
      _windows[handle] = previous;
    else
      _windows.Remove(handle);

    // _previous stays: a window released from inside its WndProc still passes that message on.
    this.Handle = 0;
    this.OnHandleChange();
  }

  /// <summary>Called when <see cref="Handle"/> changed.</summary>
  protected virtual void OnHandleChange() { }

  /// <summary>Receives the control's messages; the base passes them on, an override that does not call it swallows them.</summary>
  protected virtual void WndProc(ref Message m) => this.DefWndProc(ref m);

  /// <summary>Passes the message on: to the window assigned before this one, else to the control.</summary>
  public void DefWndProc(ref Message m) {
    if (_target is not { } target)
      return;

    if (_previous is { } previous)
      previous.WndProc(ref m);
    else
      target.ReceiveMessage(ref m);
  }

  /// <summary>Hands a control's message to the windows that watch it, else straight to the control.</summary>
  internal static void Dispatch(Control target, ref Message m) {
    if (_windows.Count == 0 || !_windows.TryGetValue(m.HWnd, out var window)) {
      target.ReceiveMessage(ref m);
      return;
    }

    var saved = _target;
    _target = target;
    try {
      window.WndProc(ref m);
    } finally {
      _target = saved;
    }
  }

  /// <summary>Releases every window that watches a handle its control gives up.</summary>
  internal static void Forget(nint handle) {
    if (_windows.Count == 0)
      return;

    while (_windows.TryGetValue(handle, out var window)) {
      window.ReleaseHandle();
      // An override that kept the handle must not keep it alive past its control.
      if (_windows.TryGetValue(handle, out var still) && ReferenceEquals(still, window))
        _windows.Remove(handle);
    }
  }
}
