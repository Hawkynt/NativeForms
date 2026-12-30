using System.Drawing;

namespace Hawkynt.NativeForms;

// WndProc on owner-drawn controls (#578): the canvas input as the message model of the message filters, on
// every backend. The input being routed sits in one static slot (the UI thread routes one at a time and a
// nested route saves and restores it), so routing allocates nothing and adds no field to any control.
public abstract partial class OwnerDrawnControl {
  /// <summary>Which canvas input <see cref="Route"/> carries, and so which handling the base <see cref="WndProc"/> runs.</summary>
  private enum InputKind : byte { MouseDown, MouseUp, PressedMouseUp, MouseMove, MouseWheel, KeyDown, KeyUp, KeyPress }

  /// <summary>The input being routed: its control, kind, message and arguments, and whether its handling ran.</summary>
  private struct PendingInput {
    public OwnerDrawnControl? Control;
    public InputKind Kind;
    public int Msg;
    public EventArgs? Args;
    public MouseEventArgs? Physical;
    public bool Ran;
  }

  private static PendingInput _pending;

  /// <summary>
  /// Receives the control's own input as window messages, as <c>System.Windows.Forms.Control.WndProc</c> does:
  /// <c>WM_KEYDOWN</c>/<c>WM_KEYUP</c> (<c>WM_SYSKEY…</c> with Alt), <c>WM_CHAR</c>, <c>WM_MOUSEMOVE</c>, the left,
  /// right, middle and X button down/up/double-click messages and <c>WM_MOUSEWHEEL</c>, packed as the message
  /// filters see them (<c>docs/backends.md</c>). They come after the form's dialog keys and a drag in flight, and
  /// before the control's own handling, which <c>base.WndProc(ref m)</c> runs there and then: an override that
  /// does not call it swallows the input, and so does <see cref="Control.DefWndProc"/>, since a canvas has no
  /// platform handling of its own. No other message arrives here.
  /// </summary>
  protected override void WndProc(ref Message m) {
    if (ReferenceEquals(_pending.Control, this) && _pending.Msg == m.Msg)
      this.RunDefault(ref m);
    else
      base.WndProc(ref m);
  }

  /// <summary>Offers one canvas input to <see cref="WndProc"/> as its message.</summary>
  /// <param name="kind">What the input is.</param>
  /// <param name="args">The arguments the control's handling gets (mirrored for a mirrored surface).</param>
  /// <param name="physical">The arguments as the canvas reported them.</param>
  private void Route(InputKind kind, EventArgs args, EventArgs physical) {
    var saved = _pending;
    var m = this.MessageOf(kind, args);
    _pending = new() { Control = this, Kind = kind, Msg = m.Msg, Args = args, Physical = physical as MouseEventArgs };
    try {
      // An input the model has no message for (a press of no known button) is handled as before.
      if (m.Msg == 0)
        this.RunDefault(ref m);
      else
        NativeWindow.Dispatch(this, ref m);
    } finally {
      _pending = saved;
    }
  }

  /// <summary>The control's own handling of the routed input, once.</summary>
  private void RunDefault(ref Message m) {
    if (_pending.Ran)
      return;

    _pending.Ran = true;
    var args = _pending.Args!;
    var kind = _pending.Kind;
    if (kind is InputKind.KeyDown or InputKind.KeyUp or InputKind.KeyPress) {
      if (this.ProcessKeyMessage(ref m))
        SetHandled(args);

      return;
    }

    switch (kind) {
      case InputKind.MouseDown:
        this.DefaultMouseDown((MouseEventArgs)args, _pending.Physical!);
        break;
      case InputKind.MouseUp or InputKind.PressedMouseUp:
        this.DefaultMouseUp((MouseEventArgs)args, _pending.Kind == InputKind.PressedMouseUp);
        break;
      case InputKind.MouseMove:
        this.OnMouseMove((MouseEventArgs)args);
        this.CanvasMouseMove?.Invoke(this, (MouseEventArgs)args);
        break;
      case InputKind.MouseWheel:
        this.OnMouseWheel((MouseEventArgs)args);
        this.RaiseMouseWheel((MouseEventArgs)args);
        break;
    }
  }

  /// <summary>
  /// Handles a key message the control received (<c>WM_KEYDOWN</c>, <c>WM_KEYUP</c>, their <c>WM_SYSKEY…</c> forms,
  /// <c>WM_CHAR</c>), as <c>System.Windows.Forms.Control.ProcessKeyMessage</c> does: <see cref="WndProc"/>'s base calls
  /// it, and the base raises <see cref="Control.KeyDown"/>, <see cref="Control.KeyUp"/> or <see cref="Control.KeyPress"/>.
  /// </summary>
  /// <returns>Whether the key was handled. An override that returns without its base raises no event.</returns>
  protected virtual bool ProcessKeyMessage(ref Message m) {
    if (!ReferenceEquals(_pending.Control, this) || _pending.Msg != m.Msg)
      return false;

    switch (_pending.Args) {
      case KeyPressEventArgs press:
        this.DispatchKeyPress(press);
        return press.Handled;
      case KeyEventArgs key when _pending.Kind == InputKind.KeyUp:
        this.DispatchKeyUp(key);
        return key.Handled;
      case KeyEventArgs key:
        this.DispatchKeyDown(key);
        return key.Handled;
      default:
        return false;
    }
  }

  private static void SetHandled(EventArgs args) {
    if (args is KeyPressEventArgs press)
      press.Handled = true;
    else
      ((KeyEventArgs)args).Handled = true;
  }

  /// <summary>The press: click-to-focus, then the control's handling, the observers, the events and the context menu.</summary>
  private void DefaultMouseDown(MouseEventArgs e, MouseEventArgs physical) {
    // The press is recorded before click-to-focus transfers focus, so focus-arrival logic
    // (the radio auto-check) can tell a click apart from keyboard arrival — the same signal
    // Windows Forms reads from the static MouseButtons state during WM_SETFOCUS.
    this.IsMousePressInFlight = true;

    // Clicking a focusable control focuses it before the handler runs, like WM_MOUSEACTIVATE.
    if (this.Focusable)
      this.Focus();

    this.OnMouseDown(e);
    this.CanvasMouseDown?.Invoke(this, e);
    this.RaiseMouseDown(e); // also detects and raises DoubleClick/MouseDoubleClick
    if (e.Button == MouseButtons.Right && this.ContextMenuAt(e.Location) is { } menu)
      menu.Show(this, physical.Location);
  }

  /// <summary>The menu a right-click at a point opens: the control's <see cref="Control.ContextMenuStrip"/>, unless the
  /// control has one per part of it.</summary>
  private protected virtual ContextMenuStrip? ContextMenuAt(System.Drawing.Point location) => this.ContextMenuStrip;

  /// <summary>The release, in the Windows Forms order: the control's own handling (which raises Click), then
  /// MouseClick for a press that began here, then MouseUp. A press validation refused the focus is no click.</summary>
  private void DefaultMouseUp(MouseEventArgs e, bool pressed) {
    var form = pressed ? this.FindForm() : null;
    var refused = form?.RefusedPressOn(this) ?? false;
    this.OnMouseUp(e);
    if (refused)
      form!.ConsumeCancelledClick(this);

    if (pressed)
      this.RaiseMouseClick(e, refused);

    this.RaiseMouseUp(e);
  }

  /// <summary>The window message an input is, or one with <see cref="Message.Msg"/> 0 when the model has none.</summary>
  private Message MessageOf(InputKind kind, EventArgs args) {
    var handle = this.Handle;
    switch (kind) {
      case InputKind.KeyDown or InputKind.KeyUp: {
        var key = (KeyEventArgs)args;
        return InputMessages.KeyMessage(handle, key.KeyCode, key.Modifiers, up: kind == InputKind.KeyUp, repeat: false);
      }

      case InputKind.KeyPress:
        return InputMessages.CharMessage(handle, ((KeyPressEventArgs)args).KeyChar, KeyModifiers.None, repeat: false);

      case InputKind.MouseWheel: {
        var wheel = (MouseEventArgs)args;
        var screen = this.IsRealized ? this.PointToScreen(wheel.Location) : wheel.Location;
        return InputMessages.WheelMessage(handle, wheel.Delta, horizontal: false, MouseButtons.None, wheel.Modifiers, screen);
      }

      case InputKind.MouseMove: {
        var move = (MouseEventArgs)args;
        return InputMessages.MouseMessage(handle, InputMessages.WM_MOUSEMOVE, move.Button, move.Modifiers, move.Location);
      }

      default: {
        // A press reports the button it pressed, which is held after it; a release the one it let go.
        var press = (MouseEventArgs)args;
        var release = kind != InputKind.MouseDown;
        var msg = InputMessages.ButtonMessage(press.Button, press.Clicks >= 2 ? 2 : 1, release);
        return InputMessages.MouseMessage(handle, msg, release ? MouseButtons.None : press.Button, press.Modifiers, press.Location, press.Button);
      }
    }
  }
}
