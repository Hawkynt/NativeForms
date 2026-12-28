using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

namespace Hawkynt.NativeForms.Backends.Gtk;

/// <summary>A text peer whose editor's typing <see cref="GtkTyping"/> filters; found from the signal's user data.</summary>
internal interface IGtkTypingPeer {
  /// <summary>The peer's typing state.</summary>
  GtkTyping Typing { get; }
}

/// <summary>
/// Raises <see cref="ITextBoxPeer.KeyPress"/> and <see cref="ITextBoxPeer.KeyUp"/> for a <c>GtkEntry</c> or the
/// buffer of a <c>GtkTextView</c>, shared by the plain and the rich text peer.
/// </summary>
/// <remarks>
/// <para>
/// A character reaches a GTK editor through its input method's "commit", which the widget keeps to itself — and
/// with IBus the commit arrives on its own, after the key event that caused it has been dispatched. What every
/// commit does end in is the editor's "insert-text" (<c>GtkEditable</c>'s, or the buffer's), so that is where each
/// character is offered: a handler that keeps it out stops the emission, one that replaces it has the edited text
/// inserted in its place from inside the handler, the pattern GTK documents for filtering an entry. The same signal
/// carries a paste, a drop and the program's own writes, which WinForms raises nothing for: a paste and a drop
/// announce themselves first ("paste-clipboard", the middle button, "drag-data-received") and mark the next insert as
/// theirs, and the peer brackets its own writes in <see cref="BeginWrite"/>.
/// </para>
/// <para>
/// Enter, Backspace, Escape and the Ctrl chords type nothing the signal would see, so they are offered from the key
/// press instead (<see cref="OfferControlKey"/>), after <see cref="ITextBoxPeer.KeyDown"/> and while no input method
/// is composing — then Enter commits the composition, and a Windows input method types no <c>WM_CHAR</c> for it.
/// </para>
/// <para>
/// An editor deletes the selection before it inserts what was typed over it. When everything typed is kept out,
/// the selection's text goes back, so a filtered key leaves the box as it was, as on Windows.
/// </para>
/// </remarks>
internal sealed class GtkTyping(object sender) {
  private readonly object _sender = sender;

  /// <summary>How deep the peer is inside its own writes, which raise nothing.</summary>
  private int _writing;

  /// <summary>Whether the next insert is a paste or a drop; cleared by the next key press.</summary>
  private bool _pasting;

  /// <summary>Whether the filter itself is inserting, which is not offered again.</summary>
  private bool _reinserting;

  /// <summary>Whether an input method is composing (its preedit is not empty).</summary>
  private bool _composing;

  /// <summary>The selection the editor just deleted to type over it, and where it stood.</summary>
  private string? _deletedSelection;

  private int _deletedAt;

  /// <summary>Raised per typed character, before it goes in.</summary>
  internal EventHandler<KeyPressEventArgs>? KeyPress;

  /// <summary>Raised for a key released in the editor.</summary>
  internal EventHandler<KeyEventArgs>? KeyUp;

  /// <summary>Starts one of the peer's own writes; dispose the result when it is done.</summary>
  internal WriteScope BeginWrite() {
    ++_writing;
    return new(this);
  }

  /// <summary>The span of one of the peer's own writes.</summary>
  internal readonly struct WriteScope(GtkTyping typing) : IDisposable {
    public void Dispose() => --typing._writing;
  }

  /// <summary>
  /// Connects the filter to an editor: <paramref name="editor"/> is the <c>GtkEntry</c> or the <c>GtkTextView</c>,
  /// <paramref name="buffer"/> the view's buffer or zero for an entry; <paramref name="data"/> a handle to the
  /// <see cref="IGtkTypingPeer"/>.
  /// </summary>
  internal static unsafe void Connect(nint editor, nint buffer, nint data) {
    if (buffer == 0) {
      NativeMethods.g_signal_connect_data(editor, "insert-text", (nint)(delegate* unmanaged[Cdecl]<nint, nint, int, int*, nint, void>)&OnEditableInsert, data, 0, 0);
      NativeMethods.g_signal_connect_data(editor, "delete-text", (nint)(delegate* unmanaged[Cdecl]<nint, int, int, nint, void>)&OnEditableDelete, data, 0, 0);
    } else {
      NativeMethods.g_signal_connect_data(buffer, "insert-text", (nint)(delegate* unmanaged[Cdecl]<nint, NativeMethods.GtkTextIter*, nint, int, nint, void>)&OnBufferInsert, data, 0, 0);
      NativeMethods.g_signal_connect_data(buffer, "delete-range", (nint)(delegate* unmanaged[Cdecl]<nint, NativeMethods.GtkTextIter*, NativeMethods.GtkTextIter*, nint, void>)&OnBufferDelete, data, 0, 0);
    }

    NativeMethods.g_signal_connect_data(editor, "paste-clipboard", (nint)(delegate* unmanaged[Cdecl]<nint, nint, void>)&OnPaste, data, 0, 0);
    NativeMethods.g_signal_connect_data(editor, "drag-data-received", (nint)(delegate* unmanaged[Cdecl]<nint, nint, int, int, nint, uint, uint, nint, void>)&OnDrop, data, 0, 0);
    NativeMethods.g_signal_connect_data(editor, "button-press-event", (nint)(delegate* unmanaged[Cdecl]<nint, nint, nint, int>)&OnButtonPress, data, 0, 0);
    NativeMethods.g_signal_connect_data(editor, "preedit-changed", (nint)(delegate* unmanaged[Cdecl]<nint, nint, nint, void>)&OnPreeditChanged, data, 0, 0);
    NativeMethods.g_signal_connect_data(editor, "key-release-event", (nint)(delegate* unmanaged[Cdecl]<nint, nint, nint, int>)&OnKeyRelease, data, 0, 0);
  }

  /// <summary>
  /// Offers the control character a key types on Windows, from the editor's key press after an unhandled
  /// <see cref="ITextBoxPeer.KeyDown"/>; answers whether a handler kept it, so the key goes no further.
  /// </summary>
  internal bool OfferControlKey(Keys key, KeyModifiers modifiers) {
    _pasting = false;
    _deletedSelection = null;
    if (_composing || this.KeyPress is not { } handler)
      return false;

    var typed = ControlCharacters.Of(key, modifiers);
    if (typed == '\0')
      return false;

    var args = new KeyPressEventArgs(typed);
    handler(_sender, args);
    return args.Handled;
  }

  /// <summary>
  /// Offers each character of an insert: <see langword="null"/> when it goes in as it is, else the text to insert in
  /// its place, empty when every character was kept out. Control characters (a text view's own newline and tab)
  /// were offered from the key and pass.
  /// </summary>
  private unsafe string? Filter(byte* text, int length) {
    if (this.KeyPress is not { } handler || _writing > 0 || _pasting || _reinserting || text is null)
      return null;

    var bytes = length < 0 ? MemoryMarshal.CreateReadOnlySpanFromNullTerminated(text) : new ReadOnlySpan<byte>(text, length);
    var count = Encoding.UTF8.GetCharCount(bytes);
    Span<char> chars = count <= 64 ? stackalloc char[64] : new char[count];
    chars = chars[..Encoding.UTF8.GetChars(bytes, chars)];

    var kept = 0;
    var changed = false;
    foreach (var offered in chars) {
      if (char.IsControl(offered)) {
        chars[kept++] = offered;
        continue;
      }

      var args = new KeyPressEventArgs(offered);
      handler(_sender, args);
      if (args.Handled) {
        changed = true;
        continue;
      }

      changed |= args.KeyChar != offered;
      chars[kept++] = args.KeyChar;
    }

    return changed ? new string(chars[..kept]) : null;
  }

  private static GtkTyping? From(nint data)
      => data != 0 && GCHandle.FromIntPtr(data).Target is IGtkTypingPeer peer ? peer.Typing : null;

  /// <summary><c>GtkEditable::insert-text</c>: <c>void (GtkEditable*, gchar *text, gint length, gint *position, gpointer)</c>.</summary>
  [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
  private static unsafe void OnEditableInsert(nint editable, nint text, int length, int* position, nint data) {
    try {
      if (From(data) is not { } typing)
        return;

      var replacement = typing.Filter((byte*)text, length);
      var deleted = typing._deletedSelection;
      typing._deletedSelection = null;
      if (replacement is null)
        return;

      typing._reinserting = true;
      try {
        if (replacement.Length != 0)
          NativeMethods.gtk_editable_insert_text(editable, replacement, -1, ref *position);
        else if (deleted is not null && typing._deletedAt == *position) {
          var at = *position;
          NativeMethods.gtk_editable_insert_text(editable, deleted, -1, ref at);
        }
      } finally {
        typing._reinserting = false;
      }

      NativeMethods.g_signal_stop_emission_by_name(editable, "insert-text");
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }
  }

  /// <summary><c>GtkEditable::delete-text</c>: remembers a deleted selection, which typing over it deletes first.</summary>
  [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
  private static void OnEditableDelete(nint editable, int start, int end, nint data) {
    try {
      if (From(data) is not { } typing || typing._writing > 0 || typing._reinserting || typing.KeyPress is null)
        return;

      typing._deletedSelection = null;
      if (NativeMethods.gtk_editable_get_selection_bounds(editable, out var from, out var to) == 0
          || from != Math.Min(start, end) || to != Math.Max(start, end))
        return;

      typing._deletedSelection = TakeString(NativeMethods.gtk_editable_get_chars(editable, from, to));
      typing._deletedAt = from;
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }
  }

  /// <summary><c>GtkTextBuffer::insert-text</c>: <c>void (GtkTextBuffer*, GtkTextIter *location, gchar *text, gint length, gpointer)</c>.</summary>
  [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
  private static unsafe void OnBufferInsert(nint buffer, NativeMethods.GtkTextIter* location, nint text, int length, nint data) {
    try {
      if (From(data) is not { } typing)
        return;

      var replacement = typing.Filter((byte*)text, length);
      var deleted = typing._deletedSelection;
      typing._deletedSelection = null;
      if (replacement is null)
        return;

      typing._reinserting = true;
      try {
        // The nested insert revalidates the location, which is the iterator the caller goes on with.
        if (replacement.Length != 0)
          NativeMethods.gtk_text_buffer_insert(buffer, ref *location, replacement, -1);
        else if (deleted is not null && NativeMethods.gtk_text_iter_get_offset(in *location) == typing._deletedAt) {
          NativeMethods.gtk_text_buffer_insert(buffer, ref *location, deleted, -1);
          NativeMethods.gtk_text_buffer_get_iter_at_offset(buffer, out var start, typing._deletedAt);
          NativeMethods.gtk_text_buffer_select_range(buffer, in start, in *location);
        }
      } finally {
        typing._reinserting = false;
      }

      NativeMethods.g_signal_stop_emission_by_name(buffer, "insert-text");
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }
  }

  /// <summary><c>GtkTextBuffer::delete-range</c>: remembers a deleted selection, which typing over it deletes first.</summary>
  [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
  private static unsafe void OnBufferDelete(nint buffer, NativeMethods.GtkTextIter* start, NativeMethods.GtkTextIter* end, nint data) {
    try {
      if (From(data) is not { } typing || typing._writing > 0 || typing._reinserting || typing.KeyPress is null)
        return;

      typing._deletedSelection = null;
      if (NativeMethods.gtk_text_buffer_get_selection_bounds(buffer, out var from, out var to) == 0)
        return;

      var first = NativeMethods.gtk_text_iter_get_offset(in from);
      var last = NativeMethods.gtk_text_iter_get_offset(in to);
      var a = NativeMethods.gtk_text_iter_get_offset(in *start);
      var b = NativeMethods.gtk_text_iter_get_offset(in *end);
      if (first != Math.Min(a, b) || last != Math.Max(a, b))
        return;

      typing._deletedSelection = TakeString(NativeMethods.gtk_text_buffer_get_text(buffer, in from, in to, 1));
      typing._deletedAt = first;
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }
  }

  /// <summary>"paste-clipboard": the next insert is the clipboard's text.</summary>
  [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
  private static void OnPaste(nint widget, nint data) {
    try {
      if (From(data) is { } typing)
        typing._pasting = true;
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }
  }

  /// <summary>"drag-data-received": the next insert is the dropped text.</summary>
  [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
  private static void OnDrop(nint widget, nint context, int x, int y, nint selection, uint info, uint time, nint data) {
    try {
      if (From(data) is { } typing)
        typing._pasting = true;
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }
  }

  /// <summary>"button-press-event": the middle button pastes the primary selection.</summary>
  [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
  private static int OnButtonPress(nint widget, nint eventPtr, nint data) {
    try {
      if (From(data) is { } typing) {
        unsafe {
          ref var e = ref Unsafe.AsRef<GdkEventButton>((void*)eventPtr);
          if (e.Button == 2)
            typing._pasting = true;
        }
      }
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }

    return 0;
  }

  /// <summary>"preedit-changed": <c>void (GtkWidget*, gchar *preedit, gpointer)</c>; an empty preedit ends a composition.</summary>
  [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
  private static unsafe void OnPreeditChanged(nint widget, nint preedit, nint data) {
    try {
      if (From(data) is { } typing)
        typing._composing = preedit != 0 && *(byte*)preedit != 0;
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }
  }

  /// <summary>"key-release-event": raises <see cref="KeyUp"/>; a handled release goes no further.</summary>
  [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
  private static int OnKeyRelease(nint widget, nint eventPtr, nint data) {
    try {
      if (From(data) is not { KeyUp: { } handler } typing)
        return 0;

      unsafe {
        ref var e = ref Unsafe.AsRef<GdkEventKey>((void*)eventPtr);
        GtkControlPeer.MarkOffered(eventPtr);
        var args = new KeyEventArgs(GtkCanvasPeer.ToKey(in e), GtkCanvasPeer.ToModifiers(e.State));
        handler(typing._sender, args);
        return args.Handled ? 1 : 0;
      }
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }

    return 0;
  }

  /// <summary>Reads and frees a GLib-allocated UTF-8 string.</summary>
  private static string? TakeString(nint text) {
    if (text == 0)
      return null;

    try {
      return Marshal.PtrToStringUTF8(text);
    } finally {
      NativeMethods.g_free(text);
    }
  }
}
