using Hawkynt.NativeForms.Backends;

namespace Hawkynt.NativeForms;

/// <summary>
/// A window's own handling of a message, as the backend that offers it runs it: Win32 peers supply it for the real
/// messages of a form's window procedure and a native control's subclass.
/// </summary>
internal interface IWindowMessageDefault {
  /// <summary>Runs the handling and answers the message's result.</summary>
  /// <param name="m">The message, as the override passes it on.</param>
  /// <param name="platformOnly">
  /// Only the platform's handling (<c>DefWindowProc</c>, <c>DefSubclassProc</c>), as <c>DefWndProc</c> asks; else the
  /// toolkit's as well, as <c>base.WndProc</c> asks.
  /// </param>
  nint RunDefault(in Message m, bool platformOnly);
}

// WndProc and DefWndProc on forms and native controls (#578). The message being offered sits in one static slot,
// saved and restored around a nested offer, so offering adds no field to any control. GTK and Cocoa find the
// control a synthesized message is for in one static table of realized handles, which only those backends fill.
public partial class Control {
  /// <summary>The message being offered: its control, the window's default, and whether that ran.</summary>
  private struct PendingMessage {
    public Control? Target;
    public IWindowMessageDefault? Default;
    public bool Ran;
  }

  [ThreadStatic]
  private static PendingMessage _pendingMessage;

  /// <summary>The realized controls by handle, on a backend that synthesizes their messages.</summary>
  private static readonly Dictionary<nint, Control> _messageTargets = [];

  /// <summary>Whether any control can be offered a synthesized message: backends synthesize nothing while none can.</summary>
  internal static bool HasWindowMessageTargets => _messageTargets.Count != 0;

  /// <summary>
  /// Receives the window's messages, as <c>System.Windows.Forms.Control.WndProc</c> does. On Win32 a form gets every
  /// message of its window procedure and a native control every message of its subclass; on GTK and Cocoa both get
  /// the input messages the platform's events are synthesized into (<c>docs/backends.md</c>). <c>base.WndProc(ref m)</c>
  /// runs the toolkit's and the platform's handling there and then and leaves its answer in <see cref="Message.Result"/>;
  /// an override that calls neither it nor <see cref="DefWndProc"/> swallows the message.
  /// </summary>
  protected virtual void WndProc(ref Message m) => this.RunPendingDefault(ref m, platformOnly: false);

  /// <summary>
  /// Runs only the platform's handling of the message — <c>DefWindowProc</c> or the stock control's own procedure on
  /// Win32, the widget's own handling on GTK and Cocoa — skipping the toolkit's, and leaves its answer in
  /// <see cref="Message.Result"/>. Outside an offered message it does nothing.
  /// </summary>
  protected virtual void DefWndProc(ref Message m) => this.RunPendingDefault(ref m, platformOnly: true);

  /// <summary>The window's default for the message being offered, once.</summary>
  private void RunPendingDefault(ref Message m, bool platformOnly) {
    if (!ReferenceEquals(_pendingMessage.Target, this) || _pendingMessage.Ran)
      return;

    _pendingMessage.Ran = true;
    if (_pendingMessage.Default is { } handling)
      m.Result = handling.RunDefault(in m, platformOnly);
  }

  /// <summary>
  /// Offers <paramref name="m"/> to <paramref name="target"/>'s <see cref="WndProc"/>: whether the default ran (by
  /// <c>base.WndProc</c> or <see cref="DefWndProc"/>), or false for a swallowed message. Either way the answer is
  /// <see cref="Message.Result"/>.
  /// </summary>
  internal static bool OfferWindowMessage(Control target, ref Message m, IWindowMessageDefault? defaults) {
    var saved = _pendingMessage;
    _pendingMessage = new() { Target = target, Default = defaults };
    try {
      NativeWindow.Dispatch(target, ref m);
      return _pendingMessage.Ran;
    } finally {
      _pendingMessage = saved;
    }
  }

  /// <summary>
  /// Offers <paramref name="m"/> to the realized form or native control whose handle it is for: null when there is
  /// none (an owner-drawn control routes its own input), else as
  /// <see cref="OfferWindowMessage(Control, ref Message, IWindowMessageDefault?)"/>.
  /// </summary>
  internal static bool? OfferWindowMessage(ref Message m, IWindowMessageDefault? defaults) {
    if (!_messageTargets.TryGetValue(m.HWnd, out var target) || target is OwnerDrawnControl)
      return null;

    // A handle outlived by its control (a widget the platform tore down first) is forgotten, not offered.
    if (target._peer?.NativeHandle != m.HWnd) {
      _messageTargets.Remove(m.HWnd);
      return null;
    }

    return OfferWindowMessage(target, ref m, defaults);
  }

  /// <summary>
  /// Whether <paramref name="handle"/> is a realized control's, so a backend can climb from a widget inside a control
  /// (the text view of a multiline box, the client area of a form) to the control its messages are for.
  /// </summary>
  internal static bool IsMessageTarget(nint handle) => _messageTargets.ContainsKey(handle);

  /// <summary>Records a realized control's handle when its backend synthesizes messages.</summary>
  private void RegisterMessageTarget(IPlatformBackend backend, IControlPeer peer) {
    if (!backend.SynthesizesWindowMessages)
      return;

    var handle = peer.NativeHandle;
    if (handle == 0)
      return;

    _messageTargets.TryAdd(handle, this);
  }

  /// <summary>
  /// Records the handles of a subtree its container has just placed: a GTK widget is only made when it is put into
  /// its parent, after the control's own realization.
  /// </summary>
  internal void RegisterMessageTargets(IPlatformBackend backend) {
    if (!backend.SynthesizesWindowMessages || _peer is not { } peer)
      return;

    this.RegisterMessageTarget(backend, peer);
    if (_controls is not { } children)
      return;

    for (var i = 0; i < children.Count; ++i)
      children[i].RegisterMessageTargets(backend);
  }

  /// <summary>Forgets the handle <see cref="RegisterMessageTarget"/> recorded for this control.</summary>
  private void UnregisterMessageTarget(IControlPeer peer) {
    if (_messageTargets.Count == 0)
      return;

    var handle = peer.NativeHandle;
    if (_messageTargets.TryGetValue(handle, out var control) && ReferenceEquals(control, this))
      _messageTargets.Remove(handle);
  }
}
