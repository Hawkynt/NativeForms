namespace Hawkynt.NativeForms.Backends.MacOS;

// A popup whose controls the user works in (#1037). Keys go to the key window, which a menu never is: the panel becomes
// it when a hosted control is made first responder, and the form's window gets it back when the popup hides or the user
// goes back to the form. The form counts as active meanwhile, as its drop-down belongs to it.
internal sealed partial class CocoaPopupPeer {
  /// <summary>The popups that host controls, by window.</summary>
  private static readonly Dictionary<nint, CocoaPopupPeer> _hosting = [];

  /// <summary>The popup that is the key window, or is becoming it.</summary>
  private static CocoaPopupPeer? _key;

  /// <summary>The window <see cref="_key"/> took the keyboard from, or 0.</summary>
  private static nint _keyOwner;

  /// <inheritdoc/>
  public bool HostsControls {
    get;
    set {
      field = value;
      if (_window == 0)
        return;

      if (value)
        _hosting[_window] = this;
      else
        _hosting.Remove(_window);
    }
  }

  /// <summary>Whether the panel may be the key window now.</summary>
  internal static bool MayBeKey(nint panel) => _key is { } popup && popup._window == panel;

  /// <summary>Whether the form's window <paramref name="window"/> loses the keyboard to its own drop-down.</summary>
  internal static bool IsTakingKeyFrom(nint window) => _key is not null && _keyOwner == window;

  /// <summary>
  /// The form's window <paramref name="window"/> has the keyboard. Returns whether it only got it back from its
  /// drop-down; its first responder, which never changed, is then told so.
  /// </summary>
  internal static bool KeyReturnedTo(nint window) {
    if (_key is null)
      return false;

    var own = _keyOwner == window;
    _key = null;
    _keyOwner = 0;
    CocoaFocus.Moved(CocoaRuntime.SendPointer(window, CocoaRuntime.sel_registerName("firstResponder")));
    return own;
  }

  /// <summary>
  /// The first responder of <paramref name="window"/> moved: one of its controls taking it makes a hosting panel the key
  /// window. Returns whether the keyboard is where that responder is; AppKit gives a panel a first responder of its own
  /// when it opens, and the keyboard is still in the form then.
  /// </summary>
  internal static bool ResponderMoved(nint window) {
    if (!_hosting.TryGetValue(window, out var popup) || MayBeKey(window))
      return true;
    if (!popup._shown
        || CocoaRuntime.SendPointer(window, CocoaRuntime.sel_registerName("firstResponder")) is var responder && (responder == window || responder == popup._canvas.Handle))
      return false;

    // From one drop-down to another the keyboard still belongs to the form.
    if (_key is null) {
      var app = CocoaRuntime.SendToClass("NSApplication", "sharedApplication");
      _keyOwner = app == 0 ? 0 : CocoaRuntime.SendPointer(app, CocoaRuntime.sel_registerName("keyWindow"));
    }

    _key = popup;
    CocoaRuntime.SendVoid(window, CocoaRuntime.sel_registerName("makeKeyWindow"));
    return true;
  }

  /// <summary>The window is about to be released, so nobody gives it the keyboard back.</summary>
  internal static void WindowGone(nint window) {
    if (window != 0 && _keyOwner == window)
      _keyOwner = 0;
  }

  /// <summary>Gives the keyboard back to the form's window when the popup that has it hides.</summary>
  private void ReturnKey() {
    if (!ReferenceEquals(_key, this))
      return;

    var owner = _keyOwner;
    if (owner != 0)
      CocoaRuntime.SendVoid(owner, CocoaRuntime.sel_registerName("makeKeyWindow"));

    // Ordering the panel out may have made the form's window key already, or no window can be: settle it either way.
    if (ReferenceEquals(_key, this) && owner != 0)
      KeyReturnedTo(owner);

    _key = null;
    _keyOwner = 0;
  }

  /// <summary>Whether Escape goes to the hosted control with the keyboard, whose key handling closes the drop-down unless the control wants the key.</summary>
  private bool LeavesKeyToControl(nint theEvent) {
    if (!ReferenceEquals(_key, this) || CocoaRuntime.SendPointer(theEvent, CocoaRuntime.sel_registerName("window")) != _window)
      return false;

    var responder = CocoaRuntime.SendPointer(_window, CocoaRuntime.sel_registerName("firstResponder"));
    return CocoaCanvasPeer.IsCanvas(responder) || CocoaTextBoxPeer.EditingBox(responder) is not null || CocoaControlPeer.OffersKeysOf(responder);
  }
}
