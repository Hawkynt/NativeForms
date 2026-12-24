using System.Drawing;
using System.Runtime.ExceptionServices;
using Hawkynt.NativeForms.Backends;

namespace Hawkynt.NativeForms;

/// <summary>Which children <see cref="Control.GetChildAtPoint(Point, GetChildAtPointSkip)"/> passes over.</summary>
[Flags]
public enum GetChildAtPointSkip {
  /// <summary>No child is skipped.</summary>
  None = 0,

  /// <summary>Invisible children are skipped.</summary>
  Invisible = 1,

  /// <summary>Disabled children are skipped.</summary>
  Disabled = 2,

  /// <summary>Transparent children are skipped (the toolkit has none, so this skips nothing).</summary>
  Transparent = 4,
}

// The runtime members WinForms code-behind calls on every control (#471): the static input state, z-order,
// hit testing, painting now, and the IAsyncResult shape of BeginInvoke/EndInvoke.
public abstract partial class Control {
  /// <summary>The modifier keys (<see cref="Keys.Shift"/>, <see cref="Keys.Control"/>, <see cref="Keys.Alt"/>) held down right now.</summary>
  public static Keys ModifierKeys => (Application.Current ?? BackendRegistry.TryResolve())?.GetModifierKeys() ?? Keys.None;

  /// <summary>The mouse buttons held down right now.</summary>
  public static MouseButtons MouseButtons => (Application.Current ?? BackendRegistry.TryResolve())?.GetMouseButtons() ?? MouseButtons.None;

  /// <summary>The pointer's position in screen coordinates: <see cref="Cursor.Position"/>, or the origin where the platform cannot tell.</summary>
  public static Point MousePosition => (Application.Current ?? BackendRegistry.TryResolve())?.GetCursorPosition() ?? Point.Empty;

  /// <summary>The topmost child whose bounds contain <paramref name="point"/> (in this control's client coordinates), or <see langword="null"/>.</summary>
  public Control? GetChildAtPoint(Point point) => this.GetChildAtPoint(point, GetChildAtPointSkip.None);

  /// <summary>The topmost child whose bounds contain <paramref name="point"/>, passing over the children <paramref name="skip"/> names.</summary>
  public Control? GetChildAtPoint(Point point, GetChildAtPointSkip skip) {
    if (_controls is not { Count: > 0 } children)
      return null;

    // Later children paint over earlier ones.
    for (var i = children.Count - 1; i >= 0; --i) {
      var child = children[i];
      if ((skip & GetChildAtPointSkip.Invisible) != 0 && !child.Visible || (skip & GetChildAtPointSkip.Disabled) != 0 && !child.Enabled)
        continue;
      if (child.Bounds.Contains(point))
        return child;
    }

    return null;
  }

  /// <summary>Moves this control to the top of its parent's z-order, over its siblings.</summary>
  public void BringToFront() {
    if (this.Parent is not { } parent || !parent.Controls.MoveToEnd(this))
      return;

    this.RerealizePeer();
    parent.PerformLayout(this, "ChildIndex");
  }

  /// <summary>Moves this control to the bottom of its parent's z-order, under its siblings.</summary>
  public void SendToBack() {
    if (this.Parent is not { } parent || !parent.Controls.MoveToStart(this))
      return;

    // A native container stacks its children in the order they were added: put every sibling back on top.
    var siblings = parent.Controls;
    for (var i = 1; i < siblings.Count; ++i)
      siblings[i].RerealizePeer();
    parent.PerformLayout(this, "ChildIndex");
  }

  /// <summary>
  /// Paints what is invalid now, without waiting for the loop: WinForms' <c>Control.Update</c>. The toolkit paints
  /// invalid regions on the next pass of the loop, so this processes the waiting messages, paints included.
  /// </summary>
  public void Update() {
    if (_peer is not null)
      Application.DoEvents();
  }

  /// <summary>Shows the control: sets <see cref="Visible"/>.</summary>
  public void Show() => this.Visible = true;

  /// <summary>Hides the control: clears <see cref="Visible"/>. A form's window hides with it.</summary>
  public void Hide() => this.Visible = false;

  /// <summary>Activates this control: gives it the keyboard focus, as WinForms' parameterless <c>Control.Select</c>.</summary>
  public void Select() => this.Focus();

  /// <summary>
  /// Executes <paramref name="method"/> on the UI thread, blocks until it completed and returns its result. Inline
  /// on the UI thread or without a loop; exceptions propagate to the caller either way.
  /// </summary>
  public T Invoke<T>(Func<T> method) {
    ArgumentNullException.ThrowIfNull(method);
    if (!this.InvokeRequired)
      return method();

    T result = default!;
    NativeFormsSynchronizationContext.SendBlocking(this.ResolveInvokeBackend(), () => result = method());
    return result;
  }

  /// <summary>
  /// Waits until the work <paramref name="asyncResult"/> stands for (from <see cref="BeginInvoke(Action)"/>) has
  /// run, and rethrows what it threw. Returns <see langword="null"/>: the work is an <see cref="Action"/>.
  /// </summary>
  /// <exception cref="ArgumentException"><paramref name="asyncResult"/> did not come from <see cref="BeginInvoke(Action)"/>.</exception>
  /// <exception cref="InvalidOperationException">Called on the UI thread for work that has not run yet, which would never finish.</exception>
  public object? EndInvoke(IAsyncResult asyncResult) {
    ArgumentNullException.ThrowIfNull(asyncResult);
    if (asyncResult is not InvokeResult result)
      throw new ArgumentException("The result did not come from Control.BeginInvoke.", nameof(asyncResult));
    if (!result.IsCompleted && !Application.InvokeRequired && Application.Current is not null)
      throw new InvalidOperationException("EndInvoke on the UI thread would wait for work only the UI thread can run.");

    result.AsyncWaitHandle.WaitOne();
    result.Failure?.Throw();
    return null;
  }

  /// <summary>Delivers a synthesized key press (<see cref="SendKeys"/>) to this control.</summary>
  internal void InjectKey(KeyEventArgs e) {
    this.DispatchKeyDown(e);
    if (!e.Handled)
      this.DispatchKeyUp(new KeyEventArgs(e.KeyCode, e.Modifiers));
  }

  /// <summary>Delivers a synthesized character (<see cref="SendKeys"/>): typed into a text box, else raised as <see cref="KeyPress"/>.</summary>
  internal void InjectCharacter(char character) {
    var e = new KeyPressEventArgs(character);
    this.DispatchKeyPress(e);
    if (!e.Handled && this is TextBox { ReadOnly: false } box && !char.IsControl(character))
      box.SelectedText = character.ToString();
  }

  /// <summary>The <see cref="IAsyncResult"/> of <see cref="BeginInvoke(Action)"/>: completes when the posted work ran.</summary>
  internal sealed class InvokeResult(Action action) : IAsyncResult {
    private ManualResetEvent? _done;
    private volatile bool _completed;

    public object? AsyncState => null;

    public WaitHandle AsyncWaitHandle {
      get {
        if (_done is null) {
          var created = new ManualResetEvent(_completed);
          if (Interlocked.CompareExchange(ref _done, created, null) is not null)
            created.Dispose();
          else if (_completed)
            created.Set();
        }

        return _done!;
      }
    }

    public bool CompletedSynchronously => false;

    public bool IsCompleted => _completed;

    internal ExceptionDispatchInfo? Failure { get; private set; }

    /// <summary>Runs the work on the UI thread; an exception goes to <see cref="Application.ThreadException"/> and to <see cref="EndInvoke"/>.</summary>
    internal void Run() {
      try {
        action();
      } catch (Exception exception) {
        // Kept for EndInvoke; when Application does not catch it, it ends the process, as a void BeginInvoke's would.
        this.Failure = ExceptionDispatchInfo.Capture(exception);
        if (!Application.CatchesThreadExceptions)
          throw;

        Application.OnThreadException(exception);
      } finally {
        _completed = true;
        _done?.Set();
      }
    }
  }
}
