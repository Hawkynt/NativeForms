using System.Drawing;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Backends.Gtk;

/// <summary>
/// The GTK peer for a text box: a <c>GtkEntry</c> while single-line, a <c>GtkTextView</c> inside a
/// <c>GtkScrolledWindow</c> while multiline. GTK has no single widget covering both, so
/// <see cref="SetMultiline"/> captures the live state into the buffers, destroys the old widget and
/// realizes the other kind in its place — the same buffer-and-reflush pattern realization already
/// relies on, invisible to the core.
/// </summary>
/// <remarks>
/// <c>GtkTextView</c> offers no native placeholder and no maximum length, so both settings are
/// single-line-only until an owner-drawn hint / core-side limit is added. Character casing is
/// normalized by the core.
/// </remarks>
internal sealed class GtkTextBoxPeer : GtkControlPeer, ITextBoxPeer, IGtkTypingPeer {
  private bool _multiline;
  private string _placeholder = string.Empty;
  private char _passwordChar;
  private bool _readOnly;
  private int _maxLength;
  private bool _hasFrame = true;

  /// <summary>The column of the text alignment: 0 left, 1 centre, 2 right.</summary>
  private int _alignColumn;
  private int _selectionStart;
  private int _selectionLength;
  private bool _wordWrap = true;
  private ScrollBars _scrollBars;
  private bool _scrollBarsForced;
  private bool _hideSelection = true;
  private bool _shortcutsEnabled = true;

  /// <summary>
  /// Whether the selection is parked in <see cref="_selectionStart"/>/<see cref="_selectionLength"/>
  /// while the box is unfocused: GTK keeps painting a selection after focus leaves, so hiding one
  /// means collapsing it on focus-out and putting it back on focus-in.
  /// </summary>
  private bool _selectionParked;

  /// <summary>The <c>GtkTextView</c> inside the scrolled window, or 0 while single-line.</summary>
  private nint _textView;

  /// <summary>How deep the peer currently is inside its own "changed" emissions — a corrective
  /// <c>gtk_entry_set_text</c> nests one inside another — see <see cref="_caretToRestore"/>.</summary>
  private int _changeDepth;

  /// <summary>
  /// The caret the core asked for while the widget was reporting a change, or -1. GTK finishes a
  /// keystroke with <c>gtk_editable_set_position</c> <em>after</em> the insertion — and therefore
  /// after "changed" — so a caret placed from a change handler is silently overwritten. The wish is
  /// parked here and re-applied once the event that carried the edit has been dispatched. A
  /// selection is parked the same way, with its length in <see cref="_lengthToRestore"/> — an
  /// appended completion selects the part the user did not type.
  /// </summary>
  private int _caretToRestore = -1;

  /// <summary>The length of the selection parked with <see cref="_caretToRestore"/>.</summary>
  private int _lengthToRestore;

  /// <summary>Whether a caret restoration is already queued, so one edit queues at most one.</summary>
  private bool _caretRestoreQueued;

  /// <inheritdoc />
  public event EventHandler? TextChangedByUser;

  /// <inheritdoc />
  public event EventHandler<KeyEventArgs>? KeyDown;

  /// <inheritdoc />
  /// <remarks>Filtered by <see cref="GtkTyping"/>, out of the editor's "insert-text".</remarks>
  public event EventHandler<KeyPressEventArgs>? KeyPress {
    add => this.Typing.KeyPress += value;
    remove => this.Typing.KeyPress -= value;
  }

  /// <inheritdoc />
  public event EventHandler<KeyEventArgs>? KeyUp {
    add => this.Typing.KeyUp += value;
    remove => this.Typing.KeyUp -= value;
  }

  private GtkTyping? _typing;

  /// <inheritdoc />
  public GtkTyping Typing => _typing ??= new(this);

  /// <summary>The multiline view's <c>GtkTextBuffer</c> (owned by the view).</summary>
  private nint Buffer => NativeMethods.gtk_text_view_get_buffer(_textView);

  /// <inheritdoc />
  private protected override bool OffersKeys => false;

  /// <summary>Focus goes to the inner <c>GtkTextView</c> while multiline — the scrolled window never takes it.</summary>
  private protected override nint FocusWidget => _multiline ? _textView : _widget;

  /// <inheritdoc />
  protected override nint CreateWidget() {
    if (!_multiline)
      return NativeMethods.gtk_entry_new();

    var scrolled = NativeMethods.gtk_scrolled_window_new(0, 0);
    _textView = NativeMethods.gtk_text_view_new();
    NativeMethods.gtk_container_add(scrolled, _textView);
    NativeMethods.gtk_widget_set_visible(_textView, 1);
    return scrolled;
  }

  /// <inheritdoc />
  private protected override bool SuppressesDefaultContextMenu => !_shortcutsEnabled;

  /// <inheritdoc />
  protected override void ApplyText(string text) {
    using var write = this.Typing.BeginWrite();
    if (_multiline)
      NativeMethods.gtk_text_buffer_set_text(this.Buffer, text, -1);
    else
      NativeMethods.gtk_entry_set_text(_widget, text);
  }

  /// <inheritdoc />
  protected override void OnWidgetRealized() {
    this.ApplyText(_text);
    this.FlushEditState();

    // Connected after the initial flush so it only reports real changes; the widget is recreated
    // on a multiline flip, so the (still allocated) pinning handle is reused.
    if (!_selfHandle.IsAllocated)
      _selfHandle = GCHandle.Alloc(this);

    unsafe {
      var callback = (nint)(delegate* unmanaged[Cdecl]<nint, nint, void>)&OnChanged;
      NativeMethods.g_signal_connect_data(
          _multiline ? this.Buffer : _widget, "changed", callback, GCHandle.ToIntPtr(_selfHandle), 0, 0);

      // Connected (not "_after") on the editing widget itself, so the owning control gets first
      // refusal on every key before GtkEntry/GtkTextView runs its own binding for it. A
      // G_CONNECT_AFTER handler would be useless here: "key-press-event" accumulates on the
      // handled flag, so the widget consuming the key ends the emission before it.
      var keyPressed = (nint)(delegate* unmanaged[Cdecl]<nint, nint, nint, int>)&OnKeyPress;
      NativeMethods.g_signal_connect_data(
          _multiline ? _textView : _widget, "key-press-event", keyPressed, GCHandle.ToIntPtr(_selfHandle), 0, 0);
      GtkTyping.Connect(_multiline ? _textView : _widget, _multiline ? this.Buffer : 0, GCHandle.ToIntPtr(_selfHandle));

      // GtkTextView has no native placeholder, so paint one after its own draw when the buffer is
      // empty — the multiline counterpart of GtkEntry's gtk_entry_set_placeholder_text.
      if (_multiline) {
        var draw = (nint)(delegate* unmanaged[Cdecl]<nint, nint, nint, int>)&OnTextViewDraw;
        NativeMethods.g_signal_connect_data(
            _textView, "draw", draw, GCHandle.ToIntPtr(_selfHandle), 0, NativeMethods.G_CONNECT_AFTER);

        // The view, not the scrolled window, receives the right-click and the Menu key, and answers
        // both with its own menu; these give the core (and a disabled-shortcuts box) first say.
        var press = (nint)(delegate* unmanaged[Cdecl]<nint, nint, nint, int>)&OnViewButtonPress;
        NativeMethods.g_signal_connect_data(_textView, "button-press-event", press, GCHandle.ToIntPtr(_selfHandle), 0, 0);
        var menu = (nint)(delegate* unmanaged[Cdecl]<nint, nint, int>)&OnViewPopupMenu;
        NativeMethods.g_signal_connect_data(_textView, "popup-menu", menu, GCHandle.ToIntPtr(_selfHandle), 0, 0);
      }

      // Connected ahead of the shared focus signals, so the selection is parked before the core
      // hears the box lost focus.
      var focusIn = (nint)(delegate* unmanaged[Cdecl]<nint, nint, nint, int>)&OnEditFocusIn;
      var focusOut = (nint)(delegate* unmanaged[Cdecl]<nint, nint, nint, int>)&OnEditFocusOut;
      var editor = _multiline ? _textView : _widget;
      NativeMethods.g_signal_connect_data(editor, "focus-in-event", focusIn, GCHandle.ToIntPtr(_selfHandle), 0, 0);
      NativeMethods.g_signal_connect_data(editor, "focus-out-event", focusOut, GCHandle.ToIntPtr(_selfHandle), 0, 0);
    }
  }

  /// <inheritdoc />
  public void SetWordWrap(bool wordWrap) {
    _wordWrap = wordWrap;
    if (_widget != 0 && _multiline)
      this.ApplyWrapAndScrollBars();
  }

  /// <inheritdoc />
  public void SetScrollBars(ScrollBars scrollBars, bool forced) {
    _scrollBars = scrollBars;
    _scrollBarsForced = forced;
    if (_widget != 0 && _multiline)
      this.ApplyWrapAndScrollBars();
  }

  /// <inheritdoc />
  public void SetHideSelection(bool hideSelection) {
    _hideSelection = hideSelection;
    if (!hideSelection && _selectionParked)
      this.UnparkSelection();
  }

  /// <inheritdoc />
  public void SetShortcutsEnabled(bool enabled) => _shortcutsEnabled = enabled;

  /// <summary>
  /// Pushes the wrap mode and the bar policy together, because they decide each other: a wrapping
  /// view never scrolls sideways (WinForms ignores a horizontal bar while words wrap), and a bar that
  /// is not wanted is <c>EXTERNAL</c> rather than <c>NEVER</c> so the caret still scrolls into view.
  /// </summary>
  private void ApplyWrapAndScrollBars() {
    NativeMethods.gtk_text_view_set_wrap_mode(_textView, _wordWrap ? NativeMethods.GTK_WRAP_WORD_CHAR : NativeMethods.GTK_WRAP_NONE);
    var shown = _scrollBarsForced ? NativeMethods.GTK_POLICY_ALWAYS : NativeMethods.GTK_POLICY_AUTOMATIC;
    var horizontal = _wordWrap
        ? NativeMethods.GTK_POLICY_NEVER
        : (_scrollBars & ScrollBars.Horizontal) != 0 ? shown : NativeMethods.GTK_POLICY_EXTERNAL;
    var vertical = (_scrollBars & ScrollBars.Vertical) != 0 ? shown : NativeMethods.GTK_POLICY_EXTERNAL;
    NativeMethods.gtk_scrolled_window_set_policy(_widget, horizontal, vertical);
  }

  /// <summary>Collapses a visible selection as focus leaves, remembering it for the way back.</summary>
  private void ParkSelection() {
    if (!_hideSelection || _selectionParked || _widget == 0)
      return;

    var (start, length) = this.GetSelection();
    if (length == 0)
      return;

    _selectionStart = start;
    _selectionLength = length;
    _selectionParked = true;
    this.ApplySelection(start + length, 0);
  }

  /// <summary>Puts a parked selection back, unless the user's own focus gesture already chose one.</summary>
  private void UnparkSelection() {
    if (!_selectionParked)
      return;

    _selectionParked = false;
    if (_widget != 0 && this.GetSelection().Length == 0)
      this.ApplySelection(_selectionStart, _selectionLength);
  }

  /// <summary>
  /// Native "draw" handler (after the view's own) that paints the grey placeholder while the
  /// multiline buffer is empty. Nothing is drawn once a character is typed; GTK repaints the view on
  /// every buffer change, so the hint appears and disappears on its own.
  /// </summary>
  [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
  private static int OnTextViewDraw(nint widget, nint cr, nint userData) {
    try {
      if (GCHandle.FromIntPtr(userData).Target is not GtkTextBoxPeer peer)
        return 0;

      var placeholder = peer._placeholder;
      if (placeholder.Length == 0)
        return 0;

      var buffer = NativeMethods.gtk_text_view_get_buffer(widget);
      if (buffer == 0 || NativeMethods.gtk_text_buffer_get_char_count(buffer) > 0)
        return 0;

      var layout = NativeMethods.pango_cairo_create_layout(cr);
      NativeMethods.pango_layout_set_text(layout, placeholder, -1);
      if (peer.BufferedFont is { } font) {
        var description = GtkGraphics.CreateFontDescription(font);
        NativeMethods.pango_layout_set_font_description(layout, description);
        NativeMethods.pango_font_description_free(description);
      }

      NativeMethods.cairo_save(cr);
      NativeMethods.cairo_set_source_rgba(cr, 0.5, 0.5, 0.5, 1.0); // themed text dimmed to a hint
      var left = NativeMethods.gtk_text_view_get_left_margin(widget) + 2;
      NativeMethods.cairo_move_to(cr, left, 1);
      NativeMethods.pango_cairo_show_layout(cr, layout);
      NativeMethods.cairo_restore(cr);
      NativeMethods.g_object_unref(layout);
      return 0; // propagate; the placeholder is an overlay, not a replacement
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }

    return default;
  }

  /// <summary>Ahead of event dispatch, so a corrected caret is in place before the next keystroke.</summary>
  private const int _GPriorityHigh = -100;

  /// <inheritdoc />
  public void SetMultiline(bool multiline) {
    if (_multiline == multiline)
      return;

    if (_widget == 0) {
      _multiline = multiline;
      return;
    }

    // Capture the live state into the buffers, then swap the widget kind and re-flush.
    _text = this.GetText();
    (_selectionStart, _selectionLength) = this.GetSelection();
    _multiline = multiline;

    var parent = _parentFixed;
    NativeMethods.gtk_widget_destroy(_widget);
    _widget = 0;
    _textView = 0;
    if (parent != 0)
      this.Realize(parent);
  }

  /// <inheritdoc />
  public void SetPlaceholder(string placeholder) {
    _placeholder = placeholder ?? string.Empty;
    if (_widget == 0)
      return;

    if (_multiline)
      NativeMethods.gtk_widget_queue_draw(_textView); // repaint the owner-drawn hint
    else
      NativeMethods.gtk_entry_set_placeholder_text(_widget, _placeholder);
  }

  /// <inheritdoc />
  public void SetPasswordChar(char passwordChar) {
    _passwordChar = passwordChar;
    if (_widget == 0 || _multiline)
      return;

    NativeMethods.gtk_entry_set_visibility(_widget, Bool(passwordChar == '\0'));
    if (passwordChar != '\0')
      NativeMethods.gtk_entry_set_invisible_char(_widget, passwordChar);
  }

  /// <inheritdoc />
  public void SetReadOnly(bool readOnly) {
    _readOnly = readOnly;
    if (_widget == 0)
      return;

    if (_multiline)
      NativeMethods.gtk_text_view_set_editable(_textView, Bool(!readOnly));
    else
      NativeMethods.gtk_editable_set_editable(_widget, Bool(!readOnly));
  }

  /// <inheritdoc />
  public void SetMaxLength(int maxLength) {
    _maxLength = maxLength;
    if (_widget != 0 && !_multiline)
      NativeMethods.gtk_entry_set_max_length(_widget, maxLength);
  }

  /// <inheritdoc />
  public void SetHasFrame(bool hasFrame) {
    _hasFrame = hasFrame;
    if (_widget == 0)
      return;

    if (_multiline)
      NativeMethods.gtk_scrolled_window_set_shadow_type(_widget, hasFrame ? 1 : 0); // GTK_SHADOW_IN : GTK_SHADOW_NONE
    else
      NativeMethods.gtk_entry_set_has_frame(_widget, Bool(hasFrame));
  }

  /// <inheritdoc />
  public void SetTextAlign(ContentAlignment alignment) {
    _alignColumn = (int)alignment % 3;
    if (_widget != 0)
      this.ApplyTextAlign();
  }

  /// <summary>Pushes <see cref="_alignColumn"/> to whichever widget kind the box currently is.</summary>
  private void ApplyTextAlign() {
    if (_multiline)
      NativeMethods.gtk_text_view_set_justification(_textView, _alignColumn switch { 1 => 2, 2 => 1, _ => 0 });
    else
      NativeMethods.gtk_entry_set_alignment(_widget, _alignColumn * 0.5f);
  }

  /// <inheritdoc />
  public void SetSelection(int start, int length) {
    _selectionStart = start;
    _selectionLength = length;
    if (_changeDepth > 0)
      this.QueueCaretRestore(start, length);

    // A selection set while the box is unfocused and hiding its selection stays parked: it shows
    // when focus comes back, exactly like a selection the user made before leaving.
    if (_widget == 0 || _selectionParked)
      return;

    this.ApplySelection(start, length);
  }

  /// <summary>Selects a range in whichever widget kind the box currently is.</summary>
  private void ApplySelection(int start, int length) {
    if (_multiline) {
      var buffer = this.Buffer;
      NativeMethods.gtk_text_buffer_get_iter_at_offset(buffer, out var bound, start);
      NativeMethods.gtk_text_buffer_get_iter_at_offset(buffer, out var ins, start + length);
      NativeMethods.gtk_text_buffer_select_range(buffer, in ins, in bound);
    } else
      NativeMethods.gtk_editable_select_region(_widget, start, start + length);
  }

  /// <inheritdoc />
  /// <remarks>A <c>GtkEntry</c> keeps its caret in view by itself; the multiline text view scrolls to its insertion mark.</remarks>
  public void ScrollToCaret() {
    if (_widget != 0 && _multiline)
      NativeMethods.gtk_text_view_scroll_mark_onscreen(_textView, NativeMethods.gtk_text_buffer_get_insert(this.Buffer));
  }

  /// <inheritdoc />
  /// <remarks>The multiline view's display lines, so a wrapped line counts as the lines it is shown as; an entry has one.</remarks>
  public int GetLineFromCharIndex(int index)
    => _widget == 0 ? Text.TextLines.LineOf(this.GetText(), index) : _multiline ? GtkTextGeometry.LineOf(_textView, index) : 0;

  /// <inheritdoc />
  public int GetFirstCharIndexFromLine(int line)
    => _widget == 0 ? Text.TextLines.FirstCharOf(this.GetText(), line) : _multiline ? GtkTextGeometry.FirstCharOf(_textView, line) : line == 0 ? 0 : -1;

  /// <inheritdoc />
  /// <remarks>The text view's cell of the character, or the entry's Pango layout, from the top-left of the widget.</remarks>
  public Point? GetPositionFromCharIndex(int index)
    => _widget == 0 ? null : _multiline ? GtkTextGeometry.PositionInView(_textView, _widget, index) : GtkTextGeometry.PositionInEntry(_widget, this.GetText(), index);

  /// <inheritdoc />
  public int GetCharIndexFromPosition(Point point)
    => _widget == 0 ? -1 : _multiline ? GtkTextGeometry.IndexInView(_textView, _widget, point) : GtkTextGeometry.IndexInEntry(_widget, this.GetText(), point);

  /// <inheritdoc />
  public (int Start, int Length) GetSelection() {
    if (_widget == 0 || _selectionParked)
      return (_selectionStart, _selectionLength);

    if (_multiline) {
      NativeMethods.gtk_text_buffer_get_selection_bounds(this.Buffer, out var startIter, out var endIter);
      var start = NativeMethods.gtk_text_iter_get_offset(in startIter);
      var end = NativeMethods.gtk_text_iter_get_offset(in endIter);
      return (start, end - start);
    }

    NativeMethods.gtk_editable_get_selection_bounds(_widget, out var startPos, out var endPos);
    return (startPos, endPos - startPos);
  }

  /// <inheritdoc />
  public string GetText() {
    if (_widget == 0)
      return _text;

    if (!_multiline)
      return Marshal.PtrToStringUTF8(NativeMethods.gtk_entry_get_text(_widget)) ?? string.Empty;

    var buffer = this.Buffer;
    NativeMethods.gtk_text_buffer_get_bounds(buffer, out var start, out var end);
    var ptr = NativeMethods.gtk_text_buffer_get_text(buffer, in start, in end, 0);
    var text = Marshal.PtrToStringUTF8(ptr) ?? string.Empty;
    NativeMethods.g_free(ptr);
    return text;
  }

  /// <summary>Pushes the edit-specific buffered state onto a freshly created widget.</summary>
  private void FlushEditState() {
    if (!_hasFrame)
      this.SetHasFrame(false);

    if (_alignColumn != 0)
      this.ApplyTextAlign();

    if (_multiline) {
      NativeMethods.gtk_text_view_set_editable(_textView, Bool(!_readOnly));
      this.ApplyWrapAndScrollBars();
    } else {
      if (_placeholder.Length != 0)
        NativeMethods.gtk_entry_set_placeholder_text(_widget, _placeholder);

      if (_passwordChar != '\0') {
        NativeMethods.gtk_entry_set_visibility(_widget, 0);
        NativeMethods.gtk_entry_set_invisible_char(_widget, _passwordChar);
      }

      if (_maxLength != 0)
        NativeMethods.gtk_entry_set_max_length(_widget, _maxLength);

      NativeMethods.gtk_editable_set_editable(_widget, Bool(!_readOnly));
    }

    _selectionParked = false; // a fresh widget has not lost focus yet
    this.SetSelection(_selectionStart, _selectionLength);
  }

  /// <summary>Raises <see cref="TextChangedByUser"/>; invoked from the native "changed" callback.</summary>
  private void RaiseTextChanged() {
    if (_changeDepth == 0)
      _caretToRestore = -1;

    ++_changeDepth;
    try {
      TextChangedByUser?.Invoke(this, EventArgs.Empty);
    } finally {
      --_changeDepth;
    }
  }

  /// <summary>
  /// Parks a caret the widget is about to overwrite and queues its restoration as a high-priority
  /// idle — the first moment after the current event has been dispatched, and still ahead of the
  /// next queued event. The peer is kept alive by a handle of its own for the hop, the same
  /// pattern <c>Post</c> uses, so a peer disposed in between cannot be resurrected through a
  /// dangling pin.
  /// </summary>
  private void QueueCaretRestore(int caret, int length) {
    _caretToRestore = caret;
    _lengthToRestore = length;
    if (_caretRestoreQueued)
      return;

    _caretRestoreQueued = true;
    var handle = GCHandle.Alloc(this);
    unsafe {
      var callback = (nint)(delegate* unmanaged[Cdecl]<nint, int>)&OnCaretIdle;
      NativeMethods.g_idle_add_full(_GPriorityHigh, callback, GCHandle.ToIntPtr(handle), 0);
    }
  }

  /// <summary>Re-applies the parked caret; see <see cref="QueueCaretRestore"/>.</summary>
  private void RestoreCaret() {
    _caretRestoreQueued = false;
    var caret = _caretToRestore;
    _caretToRestore = -1;
    if (caret >= 0 && _widget != 0)
      this.SetSelection(caret, _lengthToRestore);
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
  /// Native handler for the entry's (or the multiline buffer's) "changed" signal, shaped as
  /// <c>void (GObject *emitter, gpointer user_data)</c>; recovers the peer from
  /// <paramref name="userData"/>.
  /// </summary>
  [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
  private static void OnChanged(nint emitter, nint userData) {
    try {
      if (userData != 0 && GCHandle.FromIntPtr(userData).Target is GtkTextBoxPeer peer)
        peer.RaiseTextChanged();
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }
  }

  /// <summary>
  /// Native "key-press-event" handler, shaped as <c>gboolean (GtkWidget*, GdkEvent*, gpointer)</c>.
  /// Returning <c>GDK_EVENT_STOP</c> for a key a managed handler claimed keeps it out of the
  /// editor; everything else propagates and the widget edits as usual.
  /// </summary>
  [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
  private static int OnKeyPress(nint widget, nint eventPtr, nint userData) {
    try {
      if (userData == 0 || GCHandle.FromIntPtr(userData).Target is not GtkTextBoxPeer peer)
        return 0;

      unsafe {
        ref var e = ref Unsafe.AsRef<GdkEventKey>((void*)eventPtr);
        MarkOffered(eventPtr);
        var key = GtkCanvasPeer.ToKey(in e);
        var modifiers = GtkCanvasPeer.ToModifiers(e.State);
        return peer.RaiseKeyDown(key, modifiers) || peer.Typing.OfferControlKey(key, modifiers) ? 1 : 0;
      }
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }

    return default;
  }

  /// <summary>Native "focus-in-event" handler on the editing widget: shows a parked selection again.</summary>
  [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
  private static int OnEditFocusIn(nint widget, nint eventPtr, nint userData) {
    try {
      if (userData != 0 && GCHandle.FromIntPtr(userData).Target is GtkTextBoxPeer peer)
        peer.UnparkSelection();

      return 0;
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }

    return default;
  }

  /// <summary>Native "focus-out-event" handler on the editing widget: hides the selection when asked to.</summary>
  [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
  private static int OnEditFocusOut(nint widget, nint eventPtr, nint userData) {
    try {
      if (userData != 0 && GCHandle.FromIntPtr(userData).Target is GtkTextBoxPeer peer)
        peer.ParkSelection();

      return 0;
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }

    return default;
  }

  /// <summary>Native "button-press-event" handler on the multiline view: a right-click is offered to
  /// the core first, and the view's own menu stays shut when it took it or shortcuts are off.</summary>
  [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
  private static int OnViewButtonPress(nint widget, nint eventPtr, nint userData) {
    try {
      if (userData == 0 || GCHandle.FromIntPtr(userData).Target is not GtkTextBoxPeer peer)
        return 0;

      unsafe {
        ref var e = ref Unsafe.AsRef<GdkEventButton>((void*)eventPtr);
        if (e.Type != NativeMethods.GDK_BUTTON_PRESS || e.Button != 3)
          return 0;

        return peer.RaiseContextMenu((int)e.X, (int)e.Y) ? 1 : 0;
      }
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }

    return default;
  }

  /// <summary>Native "popup-menu" handler on the multiline view (Shift+F10 / Menu key).</summary>
  [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
  private static int OnViewPopupMenu(nint widget, nint userData) {
    try {
      if (userData == 0 || GCHandle.FromIntPtr(userData).Target is not GtkTextBoxPeer peer)
        return 0;

      NativeMethods.gtk_widget_get_allocation(widget, out var allocation);
      return peer.RaiseContextMenu(allocation.Width / 2, allocation.Height / 2) ? 1 : 0;
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }

    return default;
  }

  /// <summary>
  /// Native <c>GSourceFunc</c> shaped as <c>gboolean (gpointer user_data)</c>: applies the parked
  /// caret once, frees the handle that carried the peer across the hop and retires the source.
  /// </summary>
  [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
  private static int OnCaretIdle(nint userData) {
    try {
      if (userData == 0)
        return 0;

      var handle = GCHandle.FromIntPtr(userData);
      if (handle.Target is GtkTextBoxPeer peer)
        peer.RestoreCaret();

      handle.Free();
      return 0;
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }

    return default;
  }
}
