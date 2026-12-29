using System.Collections.Concurrent;
using System.Runtime.InteropServices;

namespace Hawkynt.NativeForms.Backends.MacOS;

/// <summary>
/// The text view a box types through — its own while multiline, the field editor its window lends it while
/// single-line — built at run time as an <c>NSTextView</c> subclass whose <c>insertText:replacementRange:</c>
/// raises <see cref="ITextBoxPeer.KeyPress"/> for every character before it goes in.
/// </summary>
/// <remarks>
/// <para>
/// <c>insertText:replacementRange:</c> is where AppKit's text input system hands a text view what was typed: the
/// character of a plain keystroke and an input method's committed text alike, after the key went through
/// <c>interpretKeyEvents:</c>. A paste and a drop replace characters through the pasteboard instead, and the
/// program's writes set the string, so neither is offered — as in WinForms. What the handlers keep goes on to
/// <c>NSTextView</c>'s own implementation; a commit they kept entirely out still ends the composition, with an
/// empty string, while a keystroke they kept out leaves the selection alone.
/// </para>
/// <para>
/// A single-line field has no text view of its own: the window lends it its shared field editor. The window's
/// delegate answers <c>windowWillReturnFieldEditor:toObject:</c> with an editor of this class for a box's field, one
/// per window. A secure field keeps AppKit's own secure editor, so a password box raises no
/// <see cref="ITextBoxPeer.KeyPress"/> on this backend.
/// </para>
/// <para>
/// The control characters a Windows edit types (Enter, Backspace, the Ctrl chords) are commands here, not text, so
/// they are offered from the event loop with the key (<see cref="CocoaTextBoxPeer.InterceptKey"/>).
/// </para>
/// </remarks>
internal static unsafe class CocoaTyping {
  /// <summary>The runtime class, built on first use, or zero.</summary>
  private static nint _class;

  /// <summary><c>NSTextView</c>'s own <c>insertText:replacementRange:</c>, which the override ends in.</summary>
  private static nint _insertText;

  /// <summary>The field editor lent in each window, by the window's delegate.</summary>
  private static readonly ConcurrentDictionary<nint, nint> _fieldEditors = new();

  /// <summary>Allocates a text view of the typing class, ready for <c>initWithFrame:</c>; an <c>NSTextView</c> without it.</summary>
  internal static nint AllocateTextView() {
    EnsureClass();
    return _class == 0
        ? CocoaRuntime.Allocate("NSTextView")
        : CocoaRuntime.SendPointer(_class, CocoaRuntime.sel_registerName("alloc"));
  }

  /// <summary>
  /// The field editor for <paramref name="client"/> in the window <paramref name="windowDelegate"/> speaks for: the
  /// window's typing editor when the client is a box's non-secure field, else zero, which keeps AppKit's own.
  /// </summary>
  internal static nint FieldEditorFor(nint windowDelegate, nint client) {
    if (!CocoaTextBoxPeer.IsTypingField(client))
      return 0;

    if (_fieldEditors.TryGetValue(windowDelegate, out var existing))
      return existing;

    var allocated = AllocateTextView();
    var editor = allocated == 0
        ? 0
        : CocoaRuntime.SendRectInit(allocated, CocoaRuntime.sel_registerName("initWithFrame:"), new(0, 0, 1, 1));
    if (editor == 0)
      return 0;

    CocoaRuntime.SendVoid(editor, CocoaRuntime.sel_registerName("setFieldEditor:"), true);
    _fieldEditors[windowDelegate] = editor;
    return editor;
  }

  /// <summary>Lets go of the field editor lent in a window whose delegate is going.</summary>
  internal static void Forget(nint windowDelegate) {
    if (_fieldEditors.TryRemove(windowDelegate, out var editor))
      CocoaLifetime.Release(editor); // it may be typing the key that closed the window
  }

  private static void EnsureClass() {
    if (_class != 0 || !CocoaRuntime.Available)
      return;

    var superclass = CocoaRuntime.objc_getClass("NSTextView");
    if (superclass == 0)
      return;

    var selector = CocoaRuntime.sel_registerName("insertText:replacementRange:");
    var inherited = CocoaRuntime.class_getMethodImplementation(superclass, selector);
    if (inherited == 0)
      return;

    var created = CocoaRuntime.objc_allocateClassPair(superclass, "NativeFormsTypingTextView", 0);
    if (created == 0)
      return;

    // "v@:@{_NSRange=QQ}": returns void, takes self, _cmd, the string (an NSString or an NSAttributedString) and the
    // range to replace, two integers by value.
    CocoaRuntime.class_addMethod(
        created,
        selector,
        (nint)(delegate* unmanaged<nint, nint, nint, CocoaRuntime.NSRange, void>)&InsertText,
        "v@:@{_NSRange=QQ}");
    CocoaRuntime.objc_registerClassPair(created);
    _insertText = inherited;
    _class = created;
  }

  /// <summary>The override: offers every character to the box, then lets <c>NSTextView</c> insert what is left.</summary>
  [UnmanagedCallersOnly]
  private static void InsertText(nint self, nint selector, nint text, CocoaRuntime.NSRange range) {
    try {
      using var held = CocoaLifetime.Hold();
      var box = CocoaTextBoxPeer.EditingBox(self);
      var typed = box is null || text == 0 ? null : ReadText(text);
      var replacement = typed is null ? null : box!.FilterTyped(typed);
      if (replacement is null) {
        Inherited(self, selector, text, range);
        return;
      }

      // Nothing left of a keystroke leaves the selection as it was; nothing left of a commit still ends it.
      if (replacement.Length == 0 && !CocoaRuntime.SendBool(self, CocoaRuntime.sel_registerName("hasMarkedText")))
        return;

      var edited = CocoaRuntime.NSString(replacement);
      if (edited == 0)
        return;

      Inherited(self, selector, edited, range);
      CocoaNative.CFRelease(edited);
    } catch (Exception exception) {
      using var held = CocoaLifetime.Hold();
      Application.OnNativeCallbackException(exception);
    }
  }

  private static void Inherited(nint self, nint selector, nint text, CocoaRuntime.NSRange range)
      => ((delegate* unmanaged<nint, nint, nint, CocoaRuntime.NSRange, void>)_insertText)(self, selector, text, range);

  /// <summary>The characters of an <c>NSString</c> or an <c>NSAttributedString</c>.</summary>
  private static string ReadText(nint text) {
    var attributed = CocoaRuntime.objc_getClass("NSAttributedString");
    if (attributed != 0 && CocoaRuntime.SendBool(text, CocoaRuntime.sel_registerName("isKindOfClass:"), attributed))
      text = CocoaRuntime.SendPointer(text, CocoaRuntime.sel_registerName("string"));

    return text == 0 ? string.Empty : CocoaNative.ReadString(text);
  }
}
