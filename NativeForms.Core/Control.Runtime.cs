using System.Drawing;
using System.Runtime.ExceptionServices;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.ComponentModel;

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

  /// <summary>
  /// Whether Caps Lock, Num Lock, Scroll Lock or the Insert toggle is on right now, asked of the platform as
  /// <see cref="ModifierKeys"/> is. <see langword="false"/> without a backend and where the platform has no such
  /// toggle (see the backend notes in <c>docs/controls/control.md</c>).
  /// </summary>
  /// <param name="keyVal"><see cref="Keys.CapsLock"/>, <see cref="Keys.NumLock"/>, <see cref="Keys.Scroll"/> or <see cref="Keys.Insert"/>.</param>
  /// <exception cref="NotSupportedException"><paramref name="keyVal"/> is another key, as in Windows Forms.</exception>
  public static bool IsKeyLocked(Keys keyVal) {
    if (keyVal is not (Keys.CapsLock or Keys.NumLock or Keys.Scroll or Keys.Insert))
      throw new NotSupportedException("Only CapsLock, NumLock, Scroll and Insert have a locked state.");

    return (Application.Current ?? BackendRegistry.TryResolve())?.IsKeyLocked(keyVal) ?? false;
  }

  /// <summary>The mouse buttons held down right now.</summary>
  public static MouseButtons MouseButtons => (Application.Current ?? BackendRegistry.TryResolve())?.GetMouseButtons() ?? MouseButtons.None;

  /// <summary>The pointer's position in screen coordinates: <see cref="Cursor.Position"/>, or the origin where the platform cannot tell.</summary>
  public static Point MousePosition => (Application.Current ?? BackendRegistry.TryResolve())?.GetCursorPosition() ?? Point.Empty;

  /// <summary>The font controls use when nothing sets one: <see cref="Application.SetDefaultFont"/>'s, else the application's theme font, else the desktop's.</summary>
  public static Drawing.Font DefaultFont => Application.DefaultFontOverride ?? (Application.Theme ?? Application.SystemTheme).DefaultFont;

  /// <summary>The x-coordinate of the right edge: <see cref="Left"/> plus <see cref="Width"/>.</summary>
  [DesignerBrowsable(false)]
  public int Right => this.Bounds.Right;

  /// <summary>The y-coordinate of the bottom edge: <see cref="Top"/> plus <see cref="Height"/>.</summary>
  [DesignerBrowsable(false)]
  public int Bottom => this.Bounds.Bottom;

  /// <summary>The realized control of an open form whose native widget is <paramref name="handle"/>, or <see langword="null"/>.</summary>
  public static Control? FromHandle(nint handle) {
    if (handle == 0)
      return null;
    foreach (var form in Form.OpenWindows())
      if (Find(form, handle) is { } found)
        return found;
    return null;

    static Control? Find(Control control, nint handle) {
      if (control.Handle == handle)
        return control;
      if (control._controls is { } children)
        for (var i = 0; i < children.Count; ++i)
          if (Find(children[i], handle) is { } found)
            return found;
      return null;
    }
  }

  /// <summary>
  /// The control that owns the native widget <paramref name="handle"/>, or <see langword="null"/>. The toolkit
  /// creates no native widgets beneath a control's own, so this is <see cref="FromHandle"/>.
  /// </summary>
  public static Control? FromChildHandle(nint handle) => FromHandle(handle);

  /// <summary>
  /// The form the control's parent sits on, as <c>System.Windows.Forms.ContainerControl.ParentForm</c>: for a user
  /// control the form around it, for an MDI child its container form, for a top-level form or an unparented
  /// control <see langword="null"/>.
  /// </summary>
  public Form? ParentForm => this.Parent?.FindForm();

  /// <summary>
  /// Whether <paramref name="control"/> is a child of this control, directly or further down, as
  /// <c>System.Windows.Forms.Control.Contains</c>; <see langword="false"/> for the control itself and for <see langword="null"/>.
  /// </summary>
  public bool Contains(Control? control) => this.IsAncestorOf(control);

  /// <summary>
  /// Whether the control or one of its children has the keyboard focus, as <c>System.Windows.Forms.Control.ContainsFocus</c>.
  /// The form tracks the focus for its whole tree, so this reads its active control; no walk over the children.
  /// </summary>
  public bool ContainsFocus {
    get {
      if (this.Focused)
        return true;

      var active = this.FindForm() is { } form ? form.ActiveControl : DropDownSurface.Of(this)?.ActiveControl;
      return active is { Focused: true } && this.IsAncestorOf(active);
    }
  }

  /// <summary>
  /// Whether the control holds the mouse, as <c>System.Windows.Forms.Control.Capture</c>: an owner-drawn control
  /// captures it with a button press on it and lets go on the release, so this reads <see langword="true"/> in
  /// between. Setting <see langword="false"/> gives it up there and then (raising <see cref="MouseCaptureChanged"/>),
  /// and the release that follows is no click. Setting <see langword="true"/> asks for nothing more: the press
  /// already holds the mouse, and the toolkit takes no capture without one.
  /// </summary>
  /// <remarks>
  /// Win32 releases the window's capture; GTK and Cocoa keep the press's implicit grab until the button goes up, so
  /// the moves still arrive. A native widget (a native button, a text box) keeps its own capture and reads
  /// <see langword="false"/>.
  /// </remarks>
  [DesignerBrowsable(false)]
  public bool Capture {
    get => this.HasMouseCapture;
    set {
      if (!value)
        this.ReleaseMouseCapture();
    }
  }

  /// <summary>Whether the control holds the mouse; see <see cref="Capture"/>.</summary>
  private protected virtual bool HasMouseCapture => false;

  /// <summary>Gives the mouse up; see <see cref="Capture"/>.</summary>
  private protected virtual void ReleaseMouseCapture() { }

  /// <summary>The topmost child whose bounds contain <paramref name="point"/> (in this control's client coordinates), or <see langword="null"/>.</summary>
  public Control? GetChildAtPoint(Point point) => this.GetChildAtPoint(point, GetChildAtPointSkip.None);

  /// <summary>The topmost child whose bounds contain <paramref name="point"/>, passing over the children <paramref name="skip"/> names.</summary>
  public Control? GetChildAtPoint(Point point, GetChildAtPointSkip skip) {
    if (_controls is not { Count: > 0 } children)
      return null;

    // From the top of the z-order down.
    for (var i = 0; i < children.Count; ++i) {
      var child = children[this.FirstChildOnTop ? i : children.Count - 1 - i];
      if ((skip & GetChildAtPointSkip.Invisible) != 0 && !child.Visible || (skip & GetChildAtPointSkip.Disabled) != 0 && !child.Enabled)
        continue;
      if (child.Bounds.Contains(point))
        return child;
    }

    return null;
  }

  /// <summary>
  /// Moves the focus to the next or previous control inside this one in tab order, the Windows Forms way: the walk
  /// Tab uses, kept inside this control's subtree. On a <see cref="Form"/> it walks the whole form.
  /// </summary>
  /// <param name="control">Where to start, or <see langword="null"/> (or a control outside this one) to start at the beginning.</param>
  /// <param name="forward">Whether to move forward.</param>
  /// <param name="tabStopOnly">Whether to consider only controls whose <see cref="TabStop"/> is set.</param>
  /// <param name="nested">Whether to descend into child containers; <see langword="false"/> considers this control's own children only.</param>
  /// <param name="wrap">Whether to continue from the other end when the search runs off this one.</param>
  /// <returns>Whether the focus moved; <see langword="false"/> as well off a form.</returns>
  /// <remarks>Hidden, disabled and unrealized controls are skipped, as are the MDI children of an MDI container.</remarks>
  public bool SelectNextControl(Control? control, bool forward, bool tabStopOnly, bool nested, bool wrap)
    => this.FindForm() is { } form
      ? form.SelectWithin(this, control, forward, tabStopOnly, nested, wrap)
      : DropDownSurface.Of(this) is { } surface && surface.SelectWithin(this, control, forward, tabStopOnly, nested, wrap);

  /// <summary>
  /// The top-level form this control sits in — itself for one — or <see langword="null"/> while it sits in none.
  /// A form that is not <see cref="Form.TopLevel"/> is passed over for the one that hosts it.
  /// </summary>
  [DesignerBrowsable(false)]
  public Control? TopLevelControl {
    get {
      for (var control = this; control is not null; control = control.Parent)
        if (control is Form { TopLevel: true })
          return control;

      return null;
    }
  }

  /// <summary>Whether this control is a top-level window: a <see cref="Form"/> whose <see cref="Form.TopLevel"/> is on.</summary>
  protected bool GetTopLevel() => this is Form { TopLevel: true };

  /// <summary>
  /// Makes this control a top-level window or not, as <see cref="Form.TopLevel"/> does. Only a form can be one: for
  /// any other control turning it off changes nothing.
  /// </summary>
  /// <exception cref="NotSupportedException">Turned on for a control that is no <see cref="Form"/>.</exception>
  protected void SetTopLevel(bool value) {
    if (this is Form form)
      form.TopLevel = value;
    else if (value)
      throw new NotSupportedException("Only a Form can be a top-level window.");
  }

  /// <summary>
  /// The control after (or before) <paramref name="control"/> in this control's subtree, in tab order: siblings by
  /// <see cref="TabIndex"/> (ties keep the <see cref="Controls"/> order), each child followed by its own children.
  /// </summary>
  /// <param name="control">Where to start; <see langword="null"/>, or a control outside the subtree, starts at this control.</param>
  /// <param name="forward">Whether to walk forward.</param>
  /// <returns>The next control, or <see langword="null"/> past either end: the walk does not wrap.</returns>
  /// <remarks>Hidden, disabled and non-tab-stop controls are visited too, as in Windows Forms; the Tab key's
  /// own walk (<see cref="SelectNextControl"/>) skips them. A nested <see cref="UserControl"/> is walked into.</remarks>
  public Control? GetNextControl(Control? control, bool forward) {
    if (control is null || !this.IsAncestorOf(control))
      control = this;

    if (forward) {
      if (FirstInTabOrder(control, forward: true) is { } child)
        return child;

      for (; !ReferenceEquals(control, this); control = control.Parent!)
        if (SiblingInTabOrder(control, forward: true) is { } sibling)
          return sibling;

      return null;
    }

    if (!ReferenceEquals(control, this)) {
      if (SiblingInTabOrder(control, forward: false) is not { } sibling)
        return ReferenceEquals(control.Parent, this) ? null : control.Parent;

      control = sibling;
    }

    while (FirstInTabOrder(control, forward: false) is { } last)
      control = last;

    return ReferenceEquals(control, this) ? null : control;
  }

  /// <summary>The first (or last) child of <paramref name="parent"/> in tab order.</summary>
  private static Control? FirstInTabOrder(Control parent, bool forward) {
    if (parent.ChildrenOrNull is not { Count: > 0 } children)
      return null;

    var best = 0;
    for (var i = 1; i < children.Count; ++i)
      if (forward ? children[i].TabIndex < children[best].TabIndex : children[i].TabIndex >= children[best].TabIndex)
        best = i;

    return children[best];
  }

  /// <summary>The sibling after (or before) <paramref name="control"/> in its parent's tab order.</summary>
  private static Control? SiblingInTabOrder(Control control, bool forward) {
    var children = control.Parent!.ChildrenOrNull!;
    var at = 0;
    while (!ReferenceEquals(children[at], control))
      ++at;

    var tab = control.TabIndex;
    Control? best = null;
    var bestTab = 0;
    for (var i = 0; i < children.Count; ++i) {
      if (i == at)
        continue;

      // A sibling's place is (TabIndex, index); keep the nearest one on the requested side.
      var candidate = children[i].TabIndex;
      var after = candidate > tab || (candidate == tab && i > at);
      if (after != forward)
        continue;

      if (best is null || (forward ? candidate < bestTab : candidate >= bestTab)) {
        best = children[i];
        bestTab = candidate;
      }
    }

    return best;
  }

  /// <summary>Empties <see cref="Text"/>.</summary>
  public virtual void ResetText() => this.Text = string.Empty;

  /// <summary>Moves this control to the top of its parent's z-order, over its siblings.</summary>
  /// <remarks>
  /// On Windows this holds for a <see cref="Panel"/>, <see cref="GroupBox"/> or <see cref="Form"/> whose <c>ChildOrder</c> is
  /// <see cref="ContainerChildOrder.WindowsForms"/>; in any other parent the control goes under its siblings there (#1174).
  /// </remarks>
  public void BringToFront() {
    if (this.Parent is not { } parent || !(parent.FirstChildOnTop ? parent.Controls.MoveToStart(this) : parent.Controls.MoveToEnd(this)))
      return;

    this.RerealizePeer();
    parent.PerformLayout(this, "ChildIndex");
  }

  /// <summary>Moves this control to the bottom of its parent's z-order, under its siblings.</summary>
  /// <remarks>
  /// On Windows this holds for a <see cref="Panel"/>, <see cref="GroupBox"/> or <see cref="Form"/> whose <c>ChildOrder</c> is
  /// <see cref="ContainerChildOrder.WindowsForms"/>; in any other parent the control comes over its siblings there (#1174).
  /// </remarks>
  public void SendToBack() {
    if (this.Parent is not { } parent || !(parent.FirstChildOnTop ? parent.Controls.MoveToEnd(this) : parent.Controls.MoveToStart(this)))
      return;

    // A native container stacks its children in the order they were added: put every sibling back on top.
    parent.RestackChildren(1, parent.Controls.Count - 2);
    parent.PerformLayout(this, "ChildIndex");
  }

  /// <summary>Realizes the children again that lie over or at one of two positions, so the native ones stack in the collection's order.</summary>
  internal void RestackChildren(int first, int last) {
    var children = this.Controls;
    if (this.FirstChildOnTop)
      for (var i = last; i >= 0; --i)
        children[i].RealizeOnTop();
    else
      for (var i = first; i < children.Count; ++i)
        children[i].RealizeOnTop();
  }

  /// <summary>
  /// With the first child on top, puts what lies over <paramref name="child"/>, whose native widget has just come on top of
  /// its siblings, back there. Only siblings it can overlap are realized again, so a list built row by row does not rebuild itself.
  /// </summary>
  internal void RaiseSiblingsOver(Control child) {
    if (_peer is null)
      return;

    var children = this.Controls;
    var (raised, fills) = (child.Bounds, child.Dock == DockStyle.Fill);
    for (var i = children.IndexOf(child) - 1; i >= 0; --i) {
      var sibling = children[i];
      // Docked children do not overlap unless one fills; before a suspended layout ran, their bounds say nothing yet.
      if (!fills && sibling.Dock != DockStyle.Fill && !sibling.Bounds.IntersectsWith(raised)
          && (_layoutSuspend == 0 || (child.Dock == DockStyle.None) == (sibling.Dock == DockStyle.None)))
        continue;

      sibling.RealizeOnTop();
      raised = Rectangle.Union(raised, sibling.Bounds);
      fills |= sibling.Dock == DockStyle.Fill;
    }
  }

  /// <summary>
  /// Paints what is invalid now, without waiting for the loop: WinForms' <c>Control.Update</c>. The toolkit paints
  /// invalid regions on the next pass of the loop, so this processes the waiting messages, paints included.
  /// </summary>
  public void Update() {
    if (_peer is not null)
      Application.DoEvents();
  }

  /// <summary>
  /// A surface for drawing on the control and measuring text outside its paint: WinForms' <c>Control.CreateGraphics</c>.
  /// It measures on every backend, realized or not. Win32 draws at once and its next repaint erases it; GTK 3 and
  /// Cocoa replay the drawing over an owner-drawn control's painting until it is next invalidated, and drop it on a
  /// native control (see <see cref="Drawing.ControlGraphics"/>). Dispose it when done.
  /// </summary>
  public Drawing.ControlGraphics CreateGraphics() => new(this);

  /// <summary>Shows the control: sets <see cref="Visible"/>.</summary>
  public void Show() => this.Visible = true;

  /// <summary>Hides the control: clears <see cref="Visible"/>. A form's window hides with it.</summary>
  public void Hide() => this.Visible = false;

  /// <summary>
  /// The nearest container that tracks an active control — this control's parent chain up to a
  /// <see cref="Form"/>, <see cref="UserControl"/> or <see cref="SplitContainer"/> — as Windows Forms'
  /// <c>GetContainerControl</c>; a container itself answers with the one around it. <see langword="null"/> outside any.
  /// </summary>
  public IContainerControl? GetContainerControl() {
    var control = this is IContainerControl ? this.Parent : this;
    while (control is not null and not IContainerControl)
      control = control.Parent;
    return (IContainerControl?)control;
  }

  /// <summary>Activates this control: gives it the keyboard focus, as WinForms' parameterless <c>Control.Select</c>.</summary>
  public void Select() => this.Select(false, false);

  /// <summary>
  /// Activates this control. <paramref name="directed"/> is <see langword="true"/> when the Tab key
  /// or a form's focus walk moves here, then <paramref name="forward"/> tells the direction; a
  /// container overrides this to pass the focus on to its first or last child. Gives this control
  /// the keyboard focus by default.
  /// </summary>
  /// <param name="directed">Whether the focus is moving in a direction rather than set directly.</param>
  /// <param name="forward">Whether a directed move goes forward in the tab order.</param>
  protected virtual void Select(bool directed, bool forward) => this.Focus();

  /// <summary>The form's focus walk lands here: <see cref="Select(bool, bool)"/> with a direction.</summary>
  internal void SelectDirected(bool forward) => this.Select(true, forward);

  /// <summary>
  /// Handles the mnemonic <paramref name="charCode"/> (the upper-case letter or digit, pressed with
  /// Alt or alone while a control has the focus that takes no characters) and returns whether it did. The form offers it to every visible, enabled control in tab
  /// order before its own handling (a button's click, a label's next tab stop). Returns
  /// <see langword="false"/> by default.
  /// </summary>
  /// <param name="charCode">The mnemonic character.</param>
  protected internal virtual bool ProcessMnemonic(char charCode) => false;

  /// <summary>
  /// Realizes this control (and its children) now when its parent already is, as WinForms'
  /// <c>CreateControl</c> forces the handle. A no-op when it is realized already or its parent is
  /// not: it is then realized with the parent's window.
  /// </summary>
  public void CreateControl() {
    if (this.Peer is null && this.Parent is { } parent)
      parent.RealizeAddedChild(this);
  }

  /// <summary>
  /// Adopts <paramref name="x"/>, <paramref name="y"/>, <paramref name="width"/> and
  /// <paramref name="height"/> as this control's bounds without writing them to the native widget,
  /// raising the move and resize events — what WinForms does when the window reports new bounds.
  /// </summary>
  protected void UpdateBounds(int x, int y, int width, int height) => this.SetBoundsFromPeer(new(x, y, width, height));

  /// <summary>
  /// As <see cref="UpdateBounds(int, int, int, int)"/>; the client size follows from the bounds and
  /// the border, so <paramref name="clientWidth"/> and <paramref name="clientHeight"/> are not used.
  /// </summary>
  protected void UpdateBounds(int x, int y, int width, int height, int clientWidth, int clientHeight)
      => this.UpdateBounds(x, y, width, height);

  /// <summary>
  /// Re-reads the bounds from the native widget in WinForms. The bounds kept here are always the
  /// widget's (a native move or resize is adopted as it happens), so there is nothing to re-read.
  /// </summary>
  protected void UpdateBounds() { }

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

  /// <summary>Runs <paramref name="method"/> with <paramref name="arg"/>, evaluated now, on the UI thread and waits for it.</summary>
  public void Invoke<T>(Action<T> method, T arg) {
    ArgumentNullException.ThrowIfNull(method);
    this.Invoke(() => method(arg));
  }

  /// <summary>Runs <paramref name="method"/> with the arguments, evaluated now, on the UI thread and waits for it.</summary>
  public void Invoke<T1, T2>(Action<T1, T2> method, T1 arg1, T2 arg2) {
    ArgumentNullException.ThrowIfNull(method);
    this.Invoke(() => method(arg1, arg2));
  }

  /// <summary>Runs <paramref name="method"/> with the arguments, evaluated now, on the UI thread and waits for it.</summary>
  public void Invoke<T1, T2, T3>(Action<T1, T2, T3> method, T1 arg1, T2 arg2, T3 arg3) {
    ArgumentNullException.ThrowIfNull(method);
    this.Invoke(() => method(arg1, arg2, arg3));
  }

  /// <summary>Queues <paramref name="method"/> with <paramref name="arg"/>, evaluated now, for the UI thread.</summary>
  public IAsyncResult BeginInvoke<T>(Action<T> method, T arg) {
    ArgumentNullException.ThrowIfNull(method);
    return this.BeginInvoke(() => method(arg));
  }

  /// <summary>Queues <paramref name="method"/> with the arguments, evaluated now, for the UI thread.</summary>
  public IAsyncResult BeginInvoke<T1, T2>(Action<T1, T2> method, T1 arg1, T2 arg2) {
    ArgumentNullException.ThrowIfNull(method);
    return this.BeginInvoke(() => method(arg1, arg2));
  }

  /// <summary>Queues <paramref name="method"/> with the arguments, evaluated now, for the UI thread.</summary>
  public IAsyncResult BeginInvoke<T1, T2, T3>(Action<T1, T2, T3> method, T1 arg1, T2 arg2, T3 arg3) {
    ArgumentNullException.ThrowIfNull(method);
    return this.BeginInvoke(() => method(arg1, arg2, arg3));
  }

  /// <summary>
  /// Queues <paramref name="callback"/> for the UI thread and completes when it ran, as WinForms' <c>InvokeAsync</c>:
  /// a cancelled token cancels the task before the work starts, an exception faults it.
  /// </summary>
  public Task InvokeAsync(Action callback, CancellationToken cancellationToken = default) {
    ArgumentNullException.ThrowIfNull(callback);
    return this.InvokeAsync<bool>(_ => { callback(); return ValueTask.FromResult(true); }, cancellationToken);
  }

  /// <summary>Queues <paramref name="callback"/> for the UI thread; the task completes with its result.</summary>
  public Task<T> InvokeAsync<T>(Func<T> callback, CancellationToken cancellationToken = default) {
    ArgumentNullException.ThrowIfNull(callback);
    return this.InvokeAsync(_ => ValueTask.FromResult(callback()), cancellationToken);
  }

  /// <summary>Queues the asynchronous <paramref name="callback"/> for the UI thread; the task completes when the work did.</summary>
  public Task InvokeAsync(Func<CancellationToken, ValueTask> callback, CancellationToken cancellationToken = default) {
    ArgumentNullException.ThrowIfNull(callback);
    return this.InvokeAsync<bool>(async token => { await callback(token).ConfigureAwait(true); return true; }, cancellationToken);
  }

  /// <summary>Queues the asynchronous <paramref name="callback"/> for the UI thread; the task completes with its result.</summary>
  public Task<T> InvokeAsync<T>(Func<CancellationToken, ValueTask<T>> callback, CancellationToken cancellationToken = default) {
    ArgumentNullException.ThrowIfNull(callback);
    if (cancellationToken.IsCancellationRequested)
      return Task.FromCanceled<T>(cancellationToken);

    var completion = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
    this.ResolveInvokeBackend().Post(async () => {
      if (cancellationToken.IsCancellationRequested) {
        completion.TrySetCanceled(cancellationToken);
        return;
      }
      try {
        completion.TrySetResult(await callback(cancellationToken).ConfigureAwait(true));
      } catch (OperationCanceledException cancelled) {
        completion.TrySetCanceled(cancelled.CancellationToken);
      } catch (Exception failure) {
        completion.TrySetException(failure);
      }
    });
    return completion.Task;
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
    _commandKey = false;
    if (this.OfferDialogCharacter(character))
      return;

    var e = new KeyPressEventArgs(character);
    this.DispatchKeyPress(e);
    if (!e.Handled && this is TextBox { ReadOnly: false } box && !char.IsControl(character))
      box.SelectedText = character.ToString();
  }

  /// <summary>The <see cref="IAsyncResult"/> of <see cref="BeginInvoke(Action)"/>: completes when the posted work ran.</summary>
  internal sealed partial class InvokeResult(Action action) : IAsyncResult {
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
