using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Backends;

namespace Hawkynt.NativeForms.Backends.Gtk;

/// <summary>
/// The GTK peer for a promoted <see cref="RadioButton"/>, wrapping a real <c>GtkRadioButton</c> (PRD §12)
/// so the desktop draws the ring, the accent dot and the focus outline.
/// </summary>
/// <remarks>
/// GTK refuses to leave a radio group with nothing selected: deactivating the only active member snaps it
/// straight back on. The core, however, allows a <see cref="RadioButton"/> to be cleared outright, and
/// owns grouping itself (siblings sharing a parent). Both are satisfied by giving every peer a private,
/// never-parented group partner — an anchor that is activated to represent "none of them". The visible
/// widget is therefore always in a two-member group, so it can be turned off, and cross-button exclusion
/// stays where the core already implements it. The keyboard follows the grouping: GTK would move the
/// focus among a group's members and stop Tab on every one of them, so the widget's keys reach the core
/// first (<see cref="KeyDown"/>), which walks its own group with the arrows and its own order with Tab.
/// </remarks>
internal sealed class GtkRadioButtonPeer : GtkControlPeer, IRadioButtonPeer {
  private nint _anchor;
  private bool _checked;
  private bool _suppressToggle;

  /// <inheritdoc />
  public event EventHandler? CheckedChanged;

  /// <inheritdoc />
  public event EventHandler<KeyEventArgs>? KeyDown;

  /// <inheritdoc />
  protected override nint CreateWidget() {
    // Owned outright (the constructor hands back a floating reference), and never shown.
    _anchor = NativeMethods.g_object_ref_sink(NativeMethods.gtk_radio_button_new(0));
    return NativeMethods.gtk_radio_button_new_with_label_from_widget(_anchor, _text);
  }

  /// <inheritdoc />
  protected override void ApplyText(string text) => NativeMethods.gtk_button_set_label(_widget, GtkLabelPeer.TranslateMnemonics(text));

  /// <inheritdoc />
  public void SetChecked(bool value) {
    _checked = value;
    if (_widget == 0)
      return;

    _suppressToggle = true;
    try {
      // Turning the anchor on is what turns the visible button off — a group always has a member.
      NativeMethods.gtk_toggle_button_set_active(value ? _widget : _anchor, 1);
    } finally {
      _suppressToggle = false;
    }
  }

  /// <inheritdoc />
  public bool GetChecked() => _widget == 0 ? _checked : NativeMethods.gtk_toggle_button_get_active(_widget) != 0;

  /// <inheritdoc />
  protected override void OnWidgetRealized() {
    NativeMethods.gtk_button_set_use_underline(_widget, 1);
    this.ApplyText(_text);
    this.SetChecked(_checked); // flush the state buffered before the widget existed

    var data = this.PinSelf();
    unsafe {
      var callback = (nint)(delegate* unmanaged[Cdecl]<nint, nint, void>)&OnToggled;
      NativeMethods.g_signal_connect_data(_widget, "toggled", callback, data, 0, 0);

      // Connected ahead of the class handler, and the focused widget hears a key before the window's
      // own Tab and arrow bindings do, so a key the core consumes is one GTK never acts on.
      var keyPressed = (nint)(delegate* unmanaged[Cdecl]<nint, nint, nint, int>)&OnKeyPress;
      NativeMethods.g_signal_connect_data(_widget, "key-press-event", keyPressed, data, 0, 0);
    }
  }

  /// <summary>
  /// Reports a user activation. GTK has already switched the widget on by the time this runs, so the
  /// core is told about the click and decides the state — including unchecking the siblings — exactly
  /// as it does for the owner-drawn button.
  /// </summary>
  private void RaiseToggled() {
    if (_suppressToggle || !this.GetChecked())
      return;

    _checked = true;
    CheckedChanged?.Invoke(this, EventArgs.Empty);
  }

  /// <summary>Raises <see cref="KeyDown"/> and reports whether a handler consumed the key.</summary>
  private bool RaiseKeyDown(Keys key, KeyModifiers modifiers) {
    if (KeyDown is not { } handler)
      return false;

    var args = new KeyEventArgs(key, modifiers);
    handler(this, args);
    return args.Handled;
  }

  /// <summary>
  /// Native "key-press-event" handler, shaped as <c>gboolean (GtkWidget*, GdkEvent*, gpointer)</c>:
  /// <c>GDK_EVENT_STOP</c> for a key the core claimed, so neither the widget nor the window acts on it.
  /// </summary>
  [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
  private static int OnKeyPress(nint widget, nint eventPtr, nint userData) {
    try {
      if (userData == 0 || GCHandle.FromIntPtr(userData).Target is not GtkRadioButtonPeer peer)
        return 0;

      unsafe {
        ref var e = ref Unsafe.AsRef<GdkEventKey>((void*)eventPtr);
        return peer.RaiseKeyDown(GtkCanvasPeer.ToKey(in e), GtkCanvasPeer.ToModifiers(e.State)) ? 1 : 0;
      }
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }

    return 0;
  }

  /// <inheritdoc />
  public override void Dispose() {
    if (_anchor != 0) {
      NativeMethods.g_object_unref(_anchor);
      _anchor = 0;
    }

    base.Dispose();
  }

  /// <summary>
  /// Native handler for the radio button's "toggled" signal, shaped as
  /// <c>void (GtkWidget *widget, gpointer user_data)</c>; recovers the peer from
  /// <paramref name="userData"/>.
  /// </summary>
  [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
  private static void OnToggled(nint widget, nint userData) {
    try {
      if (userData != 0 && GCHandle.FromIntPtr(userData).Target is GtkRadioButtonPeer peer)
        peer.RaiseToggled();
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }
  }
}
