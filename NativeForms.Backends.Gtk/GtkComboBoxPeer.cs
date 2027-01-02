using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Backends.Gtk;

/// <summary>
/// The GTK peer for a promoted <see cref="ComboBox"/>, wrapping a real <c>GtkComboBoxText</c> (PRD §12)
/// so the desktop supplies the field, the arrow, the list and its placement, scrolling and key search.
/// </summary>
/// <remarks>
/// GTK reports the list opening and closing through the <c>popup-shown</c> property rather than a pair of
/// signals, so both edges arrive on one <c>notify</c> callback and are told apart by reading the property
/// back.
/// </remarks>
internal sealed partial class GtkComboBoxPeer : GtkControlPeer, IComboBoxPeer {
  private string[] _items = [];
  private int _selectedIndex = -1;
  private bool _suppress;
  private bool _shown;

  /// <inheritdoc />
  public event EventHandler? SelectionChanged;

  /// <inheritdoc />
  public event EventHandler? DropDownOpened;

  /// <inheritdoc />
  public event EventHandler? DropDownClosed;

  /// <summary>The toggle button inside the combo box, which is what takes the focus.</summary>
  private nint _button;

  /// <inheritdoc />
  private protected override nint FocusWidget => _widget != 0 && _button != 0 ? _button : _widget;

  /// <inheritdoc />
  private protected override bool HasListOpen => _shown;

  /// <inheritdoc />
  private protected override bool ActsOnCharacters => true;

  /// <inheritdoc />
  private protected override bool Type(char character) {
    var index = TypeAhead.Next(_items, this.GetSelectedIndex(), character);
    if (index >= 0)
      NativeMethods.gtk_combo_box_set_active(_widget, index); // the user's doing: "changed" reports it
    return true;
  }

  /// <inheritdoc />
  protected override unsafe nint CreateWidget() {
    var combo = NativeMethods.gtk_combo_box_text_new();
    nint button = 0;
    FindFocusable(combo, (nint)(&button));
    _button = button;
    return combo;
  }

  /// <summary>Descends into the internal children of the combo box and notes the first one that takes the focus.</summary>
  [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
  private static unsafe void OnChild(nint widget, nint found) {
    try {
      if (*(nint*)found != 0)
        return;

      if (NativeMethods.gtk_widget_get_can_focus(widget) != 0)
        *(nint*)found = widget;
      else if (NativeMethods.IsContainer(widget))
        FindFocusable(widget, found);
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }
  }

  private static unsafe void FindFocusable(nint container, nint found)
    => NativeMethods.gtk_container_forall(container, OnChildPointer, found);

  /// <inheritdoc />
  /// <remarks>The list is a window of its own, which only the accessible object of the combo box leads to.</remarks>
  private protected override void ApplyThemeClass(string? old, string? name) {
    base.ApplyThemeClass(old, name);
    if (NativeMethods.gtk_combo_box_get_popup_accessible(_widget) is var popup and not 0)
      GtkWidgetTheme.Apply(NativeMethods.gtk_accessible_get_widget(popup), old, name);
  }

  /// <inheritdoc />
  private protected override void ApplyFontLines(FontStyle style) => GtkFontLines.ApplyToCells(_widget, style);

  /// <inheritdoc />
  protected override void ApplyText(string text) { }

  /// <inheritdoc />
  public void SetItems(ReadOnlySpan<string> items, int selectedIndex) {
    _items = items.ToArray();
    _selectedIndex = selectedIndex;
    if (_widget == 0)
      return;

    _suppress = true;
    try {
      NativeMethods.gtk_combo_box_text_remove_all(_widget);
      foreach (var item in _items)
        NativeMethods.gtk_combo_box_text_append_text(_widget, item);

      NativeMethods.gtk_combo_box_set_active(_widget, selectedIndex);
    } finally {
      _suppress = false;
    }
  }

  /// <inheritdoc />
  public void SetSelectedIndex(int index) {
    _selectedIndex = index;
    if (_widget == 0)
      return;

    _suppress = true;
    try {
      NativeMethods.gtk_combo_box_set_active(_widget, index);
    } finally {
      _suppress = false;
    }
  }

  /// <inheritdoc />
  public int GetSelectedIndex() => _widget == 0 ? _selectedIndex : NativeMethods.gtk_combo_box_get_active(_widget);

  /// <inheritdoc />
  public void SetDroppedDown(bool droppedDown) {
    if (_widget == 0)
      return;

    if (droppedDown)
      NativeMethods.gtk_combo_box_popup(_widget);
    else
      NativeMethods.gtk_combo_box_popdown(_widget);
  }

  /// <inheritdoc />
  protected override void OnWidgetRealized() {
    this.SetItems(_items, _selectedIndex); // flush the list buffered before the widget existed

    var data = this.PinSelf();
    unsafe {
      var changed = OnChangedPointer;
      NativeMethods.g_signal_connect_data(_widget, "changed", changed, data, 0, 0);

      var popup = OnPopupShownPointer;
      NativeMethods.g_signal_connect_data(_widget, "notify::popup-shown", popup, data, 0, 0);
    }
  }

  /// <summary>Reports a user selection.</summary>
  private void RaiseChanged() {
    if (_suppress)
      return;

    var index = this.GetSelectedIndex();
    if (index == _selectedIndex)
      return;

    _selectedIndex = index;
    SelectionChanged?.Invoke(this, EventArgs.Empty);
  }

  /// <summary>Turns the property notification into the edge it represents.</summary>
  private void RaisePopupShown() {
    var shown = NativeMethods.g_object_get_bool(_widget, "popup-shown");
    if (shown == _shown)
      return;

    _shown = shown;
    if (shown)
      DropDownOpened?.Invoke(this, EventArgs.Empty);
    else {
      DropDownClosed?.Invoke(this, EventArgs.Empty);
      this.SettleLentFocus();
    }
  }

  /// <summary>Native handler for "changed", shaped as <c>void (GtkComboBox *, gpointer)</c>.</summary>
  [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
  private static void OnChanged(nint widget, nint userData) {
    try {
      if (userData != 0 && GCHandle.FromIntPtr(userData).Target is GtkComboBoxPeer peer)
        peer.RaiseChanged();
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }
  }

  /// <summary>
  /// Native handler for "notify::popup-shown", shaped as
  /// <c>void (GObject *, GParamSpec *, gpointer)</c>.
  /// </summary>
  [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
  private static void OnPopupShown(nint widget, nint pspec, nint userData) {
    try {
      if (userData != 0 && GCHandle.FromIntPtr(userData).Target is GtkComboBoxPeer peer)
        peer.RaisePopupShown();
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }
  }
}
