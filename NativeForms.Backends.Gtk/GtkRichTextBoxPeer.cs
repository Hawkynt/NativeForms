using System.Drawing;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Text;

namespace Hawkynt.NativeForms.Backends.Gtk;

/// <summary>
/// The GTK peer for a rich text box: a <c>GtkTextView</c> in a <c>GtkScrolledWindow</c> whose
/// formatting is expressed as named <c>GtkTextTag</c>s. The tag <em>names</em> encode the semantics
/// (<c>bold</c>, <c>fg:#RRGGBB</c>, <c>size:14</c>, <c>align:center</c>, …), so the RTF export can
/// walk the buffer's tag toggles and rebuild a <see cref="RichDocument"/> without reading a single
/// tag property back — GTK has no native RTF, so both directions round-trip through the core
/// <see cref="RtfSerializer"/>.
/// </summary>
/// <remarks>
/// Honest simplifications, all visible and documented: bullets are a literal <c>"• "</c> paragraph
/// prefix (GTK text views have no list model), so they are part of the reported text; paragraph
/// alignment is a text tag over the paragraph's characters (empty paragraphs cannot hold one); URL
/// detection tags <c>http(s)://…</c> and <c>www.…</c> tokens after every change and reports a
/// left-click inside such a span as <see cref="LinkClicked"/>. Tag properties are set through
/// <c>GValue</c>s (<c>g_object_set_property</c>) — never the variadic <c>g_object_set</c>, whose
/// double-typed varargs source-generated P/Invoke cannot express safely. Placeholder, password
/// masking and max length remain single-line-entry features and are no-ops here, exactly like the
/// multiline half of <see cref="GtkTextBoxPeer"/>.
/// </remarks>
internal sealed class GtkRichTextBoxPeer : GtkControlPeer, IRichTextBoxPeer, IGtkTypingPeer {
  private const string _BulletPrefix = "• ";

  private bool _readOnly;
  private int _selectionStart;
  private int _selectionLength;
  private bool _detectUrls;
  private float _zoom = 1f;
  private string? _rtf;
  private bool _wordWrap = true;
  private ScrollBars _scrollBars = ScrollBars.Both;
  private bool _scrollBarsForced;
  private bool _shortcutsEnabled = true;
  private bool _enableAutoDragDrop = true;
  private int _rightMargin;
  private bool _showSelectionMargin;

  /// <summary>The selection last reported through <see cref="SelectionChanged"/>, so the many
  /// "mark-set" emissions of one gesture surface as one event.</summary>
  private (int Start, int Length) _reportedSelection;

  /// <summary>Width of the gutter <see cref="SetShowSelectionMargin"/> opens on the left, in pixels.</summary>
  private const int _SelectionMarginWidth = 8;

  /// <summary>The <c>GtkTextView</c> inside the scrolled window.</summary>
  private nint _textView;

  /// <summary>Whether <see cref="ReplaceSelection"/> is editing, so the buffer's two "changed" emissions — the
  /// deletion and the insertion — are reported as the one edit they are.</summary>
  private bool _replacing;

  /// <inheritdoc />
  public event EventHandler? TextChangedByUser;

  /// <inheritdoc />
  public event EventHandler<KeyEventArgs>? KeyDown;

  /// <inheritdoc />
  /// <remarks>Filtered by <see cref="GtkTyping"/>, out of the buffer's "insert-text".</remarks>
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

  /// <inheritdoc />
  public event EventHandler<LinkClickedEventArgs>? LinkClicked;

  /// <inheritdoc />
  public event EventHandler? Protected;

  /// <inheritdoc />
  public event EventHandler? SelectionChanged;

  /// <inheritdoc />
  public event EventHandler? HScroll;

  /// <inheritdoc />
  public event EventHandler? VScroll;

  /// <inheritdoc />
  public event EventHandler<Rectangle>? ContentsResized;

  /// <inheritdoc />
  private protected override bool SuppressesDefaultContextMenu => !_shortcutsEnabled;

  /// <summary>The view's <c>GtkTextBuffer</c> (owned by the view).</summary>
  private nint Buffer => NativeMethods.gtk_text_view_get_buffer(_textView);

  /// <inheritdoc />
  private protected override bool OffersKeys => false;

  /// <summary>
  /// The <c>GtkTextView</c>, not the <c>GtkScrolledWindow</c> wrapped around it: the view is what
  /// actually takes the keyboard focus when the control is clicked, so the focus signals have to be
  /// connected there. Left at the default, the scrolled window never emits "focus-in-event" and the
  /// control reported <see cref="Control.Focused"/> as false while the user was typing into it.
  /// </summary>
  private protected override nint FocusWidget => _textView;

  /// <inheritdoc />
  protected override nint CreateWidget() {
    var scrolled = NativeMethods.gtk_scrolled_window_new(0, 0);
    _textView = NativeMethods.gtk_text_view_new();
    NativeMethods.gtk_container_add(scrolled, _textView);
    NativeMethods.gtk_widget_set_visible(_textView, 1);
    return scrolled;
  }

  /// <inheritdoc />
  protected override void ApplyText(string text) {
    using var write = this.Typing.BeginWrite();
    NativeMethods.gtk_text_buffer_set_text(this.Buffer, text, -1);
  }

  /// <inheritdoc />
  protected override void OnWidgetRealized() {
    this.ApplyText(_text);
    NativeMethods.gtk_text_view_set_editable(_textView, Bool(!_readOnly));
    this.SetSelection(_selectionStart, _selectionLength);
    if (_rtf is not null)
      this.ApplyRtf(_rtf);

    this.ApplyZoom();
    this.RefreshLinks();
    this.ApplyWrapAndScrollBars();
    this.ApplyMargins();
    _reportedSelection = this.GetSelection();

    if (!_selfHandle.IsAllocated)
      _selfHandle = GCHandle.Alloc(this);

    unsafe {
      var changed = (nint)(delegate* unmanaged[Cdecl]<nint, nint, void>)&OnChanged;
      NativeMethods.g_signal_connect_data(this.Buffer, "changed", changed, GCHandle.ToIntPtr(_selfHandle), 0, 0);

      var released = (nint)(delegate* unmanaged[Cdecl]<nint, nint, nint, int>)&OnButtonReleased;
      NativeMethods.g_signal_connect_data(_textView, "button-release-event", released, GCHandle.ToIntPtr(_selfHandle), 0, 0);

      var keyPressed = (nint)(delegate* unmanaged[Cdecl]<nint, nint, nint, int>)&OnKeyPress;
      NativeMethods.g_signal_connect_data(_textView, "key-press-event", keyPressed, GCHandle.ToIntPtr(_selfHandle), 0, 0);
      GtkTyping.Connect(_textView, this.Buffer, GCHandle.ToIntPtr(_selfHandle));

      var data = GCHandle.ToIntPtr(_selfHandle);
      var markSet = (nint)(delegate* unmanaged[Cdecl]<nint, nint, nint, nint, void>)&OnMarkSet;
      NativeMethods.g_signal_connect_data(this.Buffer, "mark-set", markSet, data, 0, NativeMethods.G_CONNECT_AFTER);

      var horizontal = NativeMethods.gtk_scrolled_window_get_hadjustment(_widget);
      var vertical = NativeMethods.gtk_scrolled_window_get_vadjustment(_widget);
      var hScrolled = (nint)(delegate* unmanaged[Cdecl]<nint, nint, void>)&OnHorizontalScrolled;
      var vScrolled = (nint)(delegate* unmanaged[Cdecl]<nint, nint, void>)&OnVerticalScrolled;
      var resized = (nint)(delegate* unmanaged[Cdecl]<nint, nint, void>)&OnExtentChanged;
      NativeMethods.g_signal_connect_data(horizontal, "value-changed", hScrolled, data, 0, 0);
      NativeMethods.g_signal_connect_data(vertical, "value-changed", vScrolled, data, 0, 0);
      NativeMethods.g_signal_connect_data(vertical, "changed", resized, data, 0, 0);

      // The right-click and Menu key reach the view, which answers with its own menu; the core,
      // and a box whose shortcuts are off, get first say.
      var press = (nint)(delegate* unmanaged[Cdecl]<nint, nint, nint, int>)&OnViewButtonPress;
      NativeMethods.g_signal_connect_data(_textView, "button-press-event", press, data, 0, 0);
      var menu = (nint)(delegate* unmanaged[Cdecl]<nint, nint, int>)&OnViewPopupMenu;
      NativeMethods.g_signal_connect_data(_textView, "popup-menu", menu, data, 0, 0);

      // A drop is refused from the user handlers, which run ahead of the view's own: the view keeps
      // its drag target, so switching the option back on needs nothing restored.
      var dragMotion = (nint)(delegate* unmanaged[Cdecl]<nint, nint, int, int, uint, nint, int>)&OnDragMotion;
      var dragDrop = (nint)(delegate* unmanaged[Cdecl]<nint, nint, int, int, uint, nint, int>)&OnDragDrop;
      NativeMethods.g_signal_connect_data(_textView, "drag-motion", dragMotion, data, 0, 0);
      NativeMethods.g_signal_connect_data(_textView, "drag-drop", dragDrop, data, 0, 0);
    }
  }

  /// <inheritdoc />
  public void SetWordWrap(bool wordWrap) {
    _wordWrap = wordWrap;
    if (_widget != 0)
      this.ApplyWrapAndScrollBars();
  }

  /// <inheritdoc />
  public void SetScrollBars(ScrollBars scrollBars, bool forced) {
    _scrollBars = scrollBars;
    _scrollBarsForced = forced;
    if (_widget != 0)
      this.ApplyWrapAndScrollBars();
  }

  /// <inheritdoc />
  public void SetShortcutsEnabled(bool enabled) => _shortcutsEnabled = enabled;

  /// <inheritdoc />
  /// <remarks>GTK selects whole words on a double-click and has no option to extend a drag selection
  /// word by word, so the setting is kept but changes nothing here.</remarks>
  public void SetAutoWordSelection(bool enabled) { }

  /// <inheritdoc />
  /// <remarks>Bullets are a literal paragraph prefix here, which carries no indent of its own, so the
  /// setting is kept but changes nothing.</remarks>
  public void SetBulletIndent(int indent) { }

  /// <inheritdoc />
  public void SetEnableAutoDragDrop(bool enabled) => _enableAutoDragDrop = enabled;

  /// <inheritdoc />
  public void SetRightMargin(int margin) {
    _rightMargin = margin;
    if (_widget != 0)
      this.ApplyMargins();
  }

  /// <inheritdoc />
  public void SetShowSelectionMargin(bool show) {
    _showSelectionMargin = show;
    if (_widget != 0)
      this.ApplyMargins();
  }

  /// <inheritdoc />
  public void SetSelectionProtected(bool @protected) {
    if (_widget == 0)
      return;

    var (start, length) = this.GetSelection();
    var tag = this.EnsureTag("protected");
    var buffer = this.Buffer;
    NativeMethods.gtk_text_buffer_get_iter_at_offset(buffer, out var from, start);
    NativeMethods.gtk_text_buffer_get_iter_at_offset(buffer, out var to, start + length);
    if (@protected)
      NativeMethods.gtk_text_buffer_apply_tag(buffer, tag, in from, in to);
    else
      NativeMethods.gtk_text_buffer_remove_tag(buffer, tag, in from, in to);
  }

  /// <inheritdoc />
  public override void SetBounds(Rectangle bounds) {
    base.SetBounds(bounds);
    if (_widget != 0 && _rightMargin > 0)
      this.ApplyMargins(); // the wrap column is measured from the left edge, so it moves with the width
  }

  /// <summary>Pushes the wrap mode and the bar policy together; see the plain text peer.</summary>
  private void ApplyWrapAndScrollBars() {
    NativeMethods.gtk_text_view_set_wrap_mode(_textView, _wordWrap ? NativeMethods.GTK_WRAP_WORD_CHAR : NativeMethods.GTK_WRAP_NONE);
    var shown = _scrollBarsForced ? NativeMethods.GTK_POLICY_ALWAYS : NativeMethods.GTK_POLICY_AUTOMATIC;
    var horizontal = _wordWrap
        ? NativeMethods.GTK_POLICY_NEVER
        : (_scrollBars & ScrollBars.Horizontal) != 0 ? shown : NativeMethods.GTK_POLICY_EXTERNAL;
    var vertical = (_scrollBars & ScrollBars.Vertical) != 0 ? shown : NativeMethods.GTK_POLICY_EXTERNAL;
    NativeMethods.gtk_scrolled_window_set_policy(_widget, horizontal, vertical);
  }

  /// <summary>
  /// Applies the selection gutter as left padding and the right margin as right padding. WinForms
  /// measures <c>RightMargin</c> from the left edge — the width the lines wrap at — while GTK pads
  /// from the right, so the padding is whatever the box is wider than the margin.
  /// </summary>
  private void ApplyMargins() {
    NativeMethods.gtk_text_view_set_left_margin(_textView, _showSelectionMargin ? _SelectionMarginWidth : 0);
    NativeMethods.gtk_text_view_set_right_margin(_textView, _rightMargin > 0 ? Math.Max(0, _bounds.Width - _rightMargin) : 0);
  }

  /// <summary>
  /// Raises <see cref="Protected"/> when a key would edit protected text. The view refuses such an
  /// edit on its own (the tag is not editable); this only tells the core it happened.
  /// </summary>
  private void CheckProtectedEdit(in GdkEventKey e) {
    if (Protected is not { } handler)
      return;

    var key = GtkCanvasPeer.ToKey(in e);
    var modifiers = GtkCanvasPeer.ToModifiers(e.State);
    var edits = key is Keys.Back or Keys.Delete or Keys.Enter or Keys.Tab
        || ((modifiers & ~KeyModifiers.Shift) == 0 && NativeMethods.gdk_keyval_to_unicode(e.KeyVal) is var c && c >= 0x20 && c != 0x7F);
    if (!edits)
      return;

    var (start, length) = this.GetSelection();
    if (length == 0) {
      if (key == Keys.Back) {
        if (start == 0)
          return;

        --start;
      } else if (key == Keys.Delete && start >= NativeMethods.gtk_text_buffer_get_char_count(this.Buffer))
        return;
    }

    NativeMethods.gtk_text_buffer_get_iter_at_offset(this.Buffer, out var iter, start);
    if (NativeMethods.gtk_text_iter_editable(in iter, Bool(!_readOnly)) == 0 && !_readOnly)
      handler(this, EventArgs.Empty);
  }

  /// <summary>Raises <see cref="SelectionChanged"/> when the reported selection actually moved.</summary>
  private void HandleMarkSet(nint mark) {
    var buffer = this.Buffer;
    if (mark != NativeMethods.gtk_text_buffer_get_insert(buffer) && mark != NativeMethods.gtk_text_buffer_get_selection_bound(buffer))
      return;

    var selection = this.GetSelection();
    if (selection == _reportedSelection)
      return;

    _reportedSelection = selection;
    SelectionChanged?.Invoke(this, EventArgs.Empty);
  }

  /// <summary>Reports the content's new extent once the view re-measured it.</summary>
  private void HandleExtentChanged() {
    if (ContentsResized is not { } handler)
      return;

    var width = NativeMethods.gtk_adjustment_get_upper(NativeMethods.gtk_scrolled_window_get_hadjustment(_widget));
    var height = NativeMethods.gtk_adjustment_get_upper(NativeMethods.gtk_scrolled_window_get_vadjustment(_widget));
    handler(this, new Rectangle(0, 0, (int)width, (int)height));
  }

  // --- ITextBoxPeer ----------------------------------------------------------------------------

  /// <inheritdoc />
  public void SetMultiline(bool multiline) {
    // A rich text box is inherently multiline; the flag has nothing to switch here.
  }

  /// <inheritdoc />
  public void SetPlaceholder(string placeholder) {
    // GtkTextView has no native placeholder (single-line-entry feature) — documented no-op.
  }

  /// <inheritdoc />
  public void SetPasswordChar(char passwordChar) {
    // Password masking is a single-line-entry feature; a rich editor never masks.
  }

  /// <inheritdoc />
  public void SetReadOnly(bool readOnly) {
    _readOnly = readOnly;
    if (_widget != 0)
      NativeMethods.gtk_text_view_set_editable(_textView, Bool(!readOnly));
  }

  /// <inheritdoc />
  public void SetMaxLength(int maxLength) {
    // GtkTextView has no native length limit — documented no-op, like the multiline text box.
  }

  /// <inheritdoc />
  public void SetHasFrame(bool hasFrame) {
    // The frame around a multiline editor is the scrolled window's shadow.
    if (_widget != 0)
      NativeMethods.gtk_scrolled_window_set_shadow_type(_widget, hasFrame ? 1 : 0); // GTK_SHADOW_IN : GTK_SHADOW_NONE
  }

  /// <inheritdoc />
  public void SetSelection(int start, int length) {
    _selectionStart = start;
    _selectionLength = length;
    if (_widget == 0)
      return;

    var buffer = this.Buffer;
    NativeMethods.gtk_text_buffer_get_iter_at_offset(buffer, out var bound, start);
    NativeMethods.gtk_text_buffer_get_iter_at_offset(buffer, out var ins, start + length);
    NativeMethods.gtk_text_buffer_select_range(buffer, in ins, in bound);
  }

  /// <inheritdoc />
  /// <remarks>Deletes the selection and inserts at the cursor, interactively, so the tags around the edit stay and
  /// protected text is not touched; GTK 3 keeps no undo buffer, so the core keeps the snapshot.</remarks>
  public bool ReplaceSelection(string text) {
    if (_widget == 0)
      return false;

    var buffer = this.Buffer;
    using var write = this.Typing.BeginWrite();
    _replacing = true;
    try {
      NativeMethods.gtk_text_buffer_delete_selection(buffer, 1, 1);
      if (text.Length != 0)
        NativeMethods.gtk_text_buffer_insert_interactive_at_cursor(buffer, text, -1, 1);
    } finally {
      _replacing = false;
    }

    this.HandleChanged();
    return true;
  }

  /// <inheritdoc />
  public void ScrollToCaret() {
    if (_widget != 0)
      NativeMethods.gtk_text_view_scroll_mark_onscreen(_textView, NativeMethods.gtk_text_buffer_get_insert(this.Buffer));
  }

  /// <inheritdoc />
  /// <remarks>The view's display lines, so a wrapped line counts as the lines it is shown as.</remarks>
  public int GetLineFromCharIndex(int index)
    => _widget == 0 ? Text.TextLines.LineOf(this.GetText(), index) : GtkTextGeometry.LineOf(_textView, index);

  /// <inheritdoc />
  public int GetFirstCharIndexFromLine(int line)
    => _widget == 0 ? Text.TextLines.FirstCharOf(this.GetText(), line) : GtkTextGeometry.FirstCharOf(_textView, line);

  /// <inheritdoc />
  /// <remarks>The view's cell of the character, from the top-left of the scrolled window.</remarks>
  public Point? GetPositionFromCharIndex(int index) => _widget == 0 ? null : GtkTextGeometry.PositionInView(_textView, _widget, index);

  /// <inheritdoc />
  public int GetCharIndexFromPosition(Point point) => _widget == 0 ? -1 : GtkTextGeometry.IndexInView(_textView, _widget, point);

  /// <inheritdoc />
  public (int Start, int Length) GetSelection() {
    if (_widget == 0)
      return (_selectionStart, _selectionLength);

    NativeMethods.gtk_text_buffer_get_selection_bounds(this.Buffer, out var startIter, out var endIter);
    var start = NativeMethods.gtk_text_iter_get_offset(in startIter);
    var end = NativeMethods.gtk_text_iter_get_offset(in endIter);
    return (start, end - start);
  }

  /// <inheritdoc />
  public string GetText() {
    if (_widget == 0)
      return _text;

    var buffer = this.Buffer;
    NativeMethods.gtk_text_buffer_get_bounds(buffer, out var start, out var end);
    var ptr = NativeMethods.gtk_text_buffer_get_text(buffer, in start, in end, 0);
    var text = Marshal.PtrToStringUTF8(ptr) ?? string.Empty;
    NativeMethods.g_free(ptr);
    return text;
  }

  // --- IRichTextBoxPeer ------------------------------------------------------------------------

  /// <inheritdoc />
  public void SetSelectionStyle(FontStyle style, bool enabled) {
    if (_widget == 0)
      return;

    var (start, length) = this.GetSelection();
    if ((style & FontStyle.Bold) != 0)
      this.SetTagged("bold", start, length, enabled);
    if ((style & FontStyle.Italic) != 0)
      this.SetTagged("italic", start, length, enabled);
    if ((style & FontStyle.Underline) != 0)
      this.SetTagged("underline", start, length, enabled);
    if ((style & FontStyle.Strikeout) != 0)
      this.SetTagged("strike", start, length, enabled);
  }

  /// <inheritdoc />
  public void SetSelectionColor(Color color) {
    if (_widget == 0)
      return;

    var (start, length) = this.GetSelection();

    // Exactly one color tag may cover a character, or tag priority (creation order) would pick
    // the winner instead of the caller — strip competitors first.
    this.RemoveTagsWithPrefix("fg:", start, length);
    if (!color.IsEmpty)
      this.SetTagged(ColorTagName(color), start, length, true);
  }

  /// <inheritdoc />
  public void SetSelectionFontSize(float sizeInPoints) {
    if (_widget == 0)
      return;

    var (start, length) = this.GetSelection();
    this.RemoveTagsWithPrefix("size:", start, length);
    if (sizeInPoints > 0f)
      this.SetTagged(SizeTagName(sizeInPoints), start, length, true);
  }

  /// <inheritdoc />
  /// <remarks>The family is a <c>family:</c> tag (<c>family</c>), the size a <c>size:</c> tag and the styles their own
  /// tags; a family the system lacks renders in Pango's fallback.</remarks>
  public void SetSelectionFont(string family, float sizeInPoints, FontStyle style) {
    if (_widget == 0)
      return;

    var (start, length) = this.GetSelection();
    this.RemoveTagsWithPrefix("family:", start, length);
    this.RemoveTagsWithPrefix("size:", start, length);
    if (!string.IsNullOrEmpty(family))
      this.SetTagged(FamilyTagName(family), start, length, true);
    if (sizeInPoints > 0f)
      this.SetTagged(SizeTagName(sizeInPoints), start, length, true);

    this.SetTagged("bold", start, length, (style & FontStyle.Bold) != 0);
    this.SetTagged("italic", start, length, (style & FontStyle.Italic) != 0);
    this.SetTagged("underline", start, length, (style & FontStyle.Underline) != 0);
    this.SetTagged("strike", start, length, (style & FontStyle.Strikeout) != 0);
  }

  /// <inheritdoc />
  /// <remarks>A <c>bg:</c> tag (<c>background</c>), one per character like the text color.</remarks>
  public void SetSelectionBackColor(Color color) {
    if (_widget == 0)
      return;

    var (start, length) = this.GetSelection();
    this.RemoveTagsWithPrefix("bg:", start, length);
    if (!color.IsEmpty)
      this.SetTagged(BackColorTagName(color), start, length, true);
  }

  /// <inheritdoc />
  /// <remarks>A <c>rise:</c> tag (<c>rise</c>, in Pango units of the pixels).</remarks>
  public void SetSelectionCharOffset(int pixels) {
    if (_widget == 0)
      return;

    var (start, length) = this.GetSelection();
    this.RemoveTagsWithPrefix("rise:", start, length);
    if (pixels != 0)
      this.SetTagged(RiseTagName(pixels), start, length, true);
  }

  /// <inheritdoc />
  /// <remarks>Read from the indent tags at the start of the paragraph the selection starts in.</remarks>
  public (int Indent, int Hanging, int Right) GetSelectionIndents() {
    if (_widget == 0)
      return RtfSerializer.IndentsAt(this.GetRtf(), this.GetSelection().Start);

    var text = this.GetText();
    var start = Math.Clamp(this.GetSelection().Start, 0, text.Length);
    while (start > 0 && text[start - 1] != '\n')
      --start;

    NativeMethods.gtk_text_buffer_get_iter_at_offset(this.Buffer, out var iter, start);
    return IndentsOf(ActiveTagNames(in iter));
  }

  /// <inheritdoc />
  /// <remarks>
  /// Each paragraph keeps its indents as three tags over its characters: <c>li:</c> the left margin of every line
  /// (<c>left-margin</c>, the indent plus the hanging indent), <c>fi:</c> the first line's offset from it
  /// (<c>indent</c>, minus the hanging indent) and <c>ri:</c> the right margin (<c>right-margin</c>). An empty
  /// paragraph has no characters to hold them, as with the alignment.
  /// </remarks>
  public void SetSelectionIndents(int? indent, int? hanging, int? right) {
    if (_widget == 0)
      return;

    var text = this.GetText();
    var (start, length) = this.ParagraphRange();
    var end = start + length;
    for (var paragraphStart = start; paragraphStart <= end;) {
      var paragraphEnd = text.IndexOf('\n', paragraphStart);
      if (paragraphEnd < 0 || paragraphEnd > end)
        paragraphEnd = end;

      if (paragraphEnd > paragraphStart) {
        NativeMethods.gtk_text_buffer_get_iter_at_offset(this.Buffer, out var iter, paragraphStart);
        var (oldIndent, oldHanging, oldRight) = IndentsOf(ActiveTagNames(in iter));
        this.RemoveTagsWithPrefix("li:", paragraphStart, paragraphEnd - paragraphStart);
        this.RemoveTagsWithPrefix("fi:", paragraphStart, paragraphEnd - paragraphStart);
        this.RemoveTagsWithPrefix("ri:", paragraphStart, paragraphEnd - paragraphStart);
        this.TagIndents(paragraphStart, paragraphEnd - paragraphStart, indent ?? oldIndent, hanging ?? oldHanging, right ?? oldRight);
      }

      paragraphStart = paragraphEnd + 1;
    }
  }

  /// <inheritdoc />
  /// <remarks>Read from the <c>tabs:</c> tag at the start of the paragraph the selection starts in.</remarks>
  public int[] GetSelectionTabs() {
    if (_widget == 0)
      return RtfSerializer.TabsAt(this.GetRtf(), this.GetSelection().Start);

    var text = this.GetText();
    var start = Math.Clamp(this.GetSelection().Start, 0, text.Length);
    while (start > 0 && text[start - 1] != '\n')
      --start;

    NativeMethods.gtk_text_buffer_get_iter_at_offset(this.Buffer, out var iter, start);
    return TabsOf(ActiveTagNames(in iter));
  }

  /// <inheritdoc />
  /// <remarks>
  /// A paragraph keeps its tab stops as one <c>tabs:</c> tag over its characters (<c>tabs</c>, a pixel
  /// <c>PangoTabArray</c> of left stops); an empty paragraph has no characters to hold it, as with the indents.
  /// </remarks>
  public void SetSelectionTabs(int[] tabs) {
    if (_widget == 0)
      return;

    var text = this.GetText();
    var (start, length) = this.ParagraphRange();
    var end = start + length;
    for (var paragraphStart = start; paragraphStart <= end;) {
      var paragraphEnd = text.IndexOf('\n', paragraphStart);
      if (paragraphEnd < 0 || paragraphEnd > end)
        paragraphEnd = end;

      if (paragraphEnd > paragraphStart) {
        this.RemoveTagsWithPrefix("tabs:", paragraphStart, paragraphEnd - paragraphStart);
        if (tabs.Length != 0)
          this.SetTagged(TabsTagName(tabs), paragraphStart, paragraphEnd - paragraphStart, true);
      }

      paragraphStart = paragraphEnd + 1;
    }
  }

  /// <summary>The tag name of a paragraph's tab stops (<c>tabs:40,100</c>, invariant pixels).</summary>
  private static string TabsTagName(int[] tabs) {
    var name = new System.Text.StringBuilder("tabs:");
    for (var t = 0; t < tabs.Length; ++t) {
      if (t != 0)
        name.Append(',');
      name.Append(tabs[t].ToString(CultureInfo.InvariantCulture));
    }

    return name.ToString();
  }

  /// <summary>The tab stops the <c>tabs:</c> tag among <paramref name="names"/> stands for; none without one.</summary>
  private static int[] TabsOf(List<string> names) {
    foreach (var name in names)
      if (name.StartsWith("tabs:", StringComparison.Ordinal))
        return ParseTabs(name);

    return [];
  }

  /// <summary>The pixel positions a <c>tabs:</c> tag name lists.</summary>
  private static int[] ParseTabs(string name) {
    var parts = name[5..].Split(',', StringSplitOptions.RemoveEmptyEntries);
    var tabs = new int[parts.Length];
    for (var t = 0; t < parts.Length; ++t)
      tabs[t] = int.Parse(parts[t], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);

    return tabs;
  }

  /// <summary>Sets a tag's <c>tabs</c> to left stops at the pixel positions of a <c>tabs:</c> tag name.</summary>
  private static void SetTabsProperty(nint tag, string name) {
    var tabs = ParseTabs(name);
    var array = NativeMethods.pango_tab_array_new(tabs.Length, 1);
    for (var t = 0; t < tabs.Length; ++t)
      NativeMethods.pango_tab_array_set_tab(array, t, NativeMethods.PANGO_TAB_LEFT, tabs[t]);

    var gValue = default(NativeMethods.GValue);
    NativeMethods.g_value_init(ref gValue, NativeMethods.pango_tab_array_get_type());
    NativeMethods.g_value_set_boxed(ref gValue, array);
    NativeMethods.g_object_set_property(tag, "tabs", in gValue);
    NativeMethods.g_value_unset(ref gValue);
    NativeMethods.pango_tab_array_free(array);
  }

  /// <summary>Tags a paragraph's characters with its indents, leaving out the ones that are zero.</summary>
  private void TagIndents(int start, int length, int indent, int hanging, int right) {
    var left = indent + hanging;
    if (left != 0)
      this.SetTagged("li:" + left.ToString(CultureInfo.InvariantCulture), start, length, true);
    if (hanging != 0)
      this.SetTagged("fi:" + (-hanging).ToString(CultureInfo.InvariantCulture), start, length, true);
    if (right != 0)
      this.SetTagged("ri:" + right.ToString(CultureInfo.InvariantCulture), start, length, true);
  }

  /// <summary>The indents the <c>li:</c>, <c>fi:</c> and <c>ri:</c> tags among <paramref name="names"/> stand for.</summary>
  private static (int Indent, int Hanging, int Right) IndentsOf(List<string> names) {
    var (left, first, right) = (0, 0, 0);
    foreach (var name in names)
      switch (IndentTag(name)) {
        case ("left-margin", var pixels): left = pixels; break;
        case ("indent", var pixels): first = pixels; break;
        case ("right-margin", var pixels): right = pixels; break;
      }

    return (left + first, -first, right);
  }

  /// <summary>The GtkTextTag property and pixels an indent tag name stands for, or <see langword="null"/> for another tag.</summary>
  private static (string Property, int Pixels)? IndentTag(string name) {
    if (name.Length < 4 || name[2] != ':' || !int.TryParse(name.AsSpan(3), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var pixels))
      return null;

    return name[..2] switch {
      "li" => ("left-margin", pixels),
      "fi" => ("indent", pixels),
      "ri" => ("right-margin", pixels),
      _ => null,
    };
  }

  /// <inheritdoc />
  public void SetSelectionAlignment(ContentAlignment alignment) {
    if (_widget == 0)
      return;

    var (start, length) = this.ParagraphRange();
    this.RemoveTagsWithPrefix("align:", start, length);
    var name = alignment switch {
      ContentAlignment.TopCenter or ContentAlignment.MiddleCenter or ContentAlignment.BottomCenter => "align:center",
      ContentAlignment.TopRight or ContentAlignment.MiddleRight or ContentAlignment.BottomRight => "align:right",
      _ => null,
    };
    if (name is not null)
      this.SetTagged(name, start, length, true);
  }

  /// <inheritdoc />
  public void SetSelectionBullet(bool bullet) {
    if (_widget == 0)
      return;

    var text = this.GetText();
    var (start, length) = this.ParagraphRange();
    var buffer = this.Buffer;
    using var write = this.Typing.BeginWrite();

    // Walk the paragraphs back to front so earlier offsets stay valid across edits.
    var lineStarts = new List<int>();
    var lineStart = start;
    lineStarts.Add(lineStart);
    for (var i = start; i < start + length && i < text.Length; ++i)
      if (text[i] == '\n')
        lineStarts.Add(i + 1);

    for (var i = lineStarts.Count - 1; i >= 0; --i) {
      var offset = lineStarts[i];
      var hasPrefix = string.CompareOrdinal(text, offset, _BulletPrefix, 0, _BulletPrefix.Length) == 0;
      if (bullet && !hasPrefix) {
        NativeMethods.gtk_text_buffer_get_iter_at_offset(buffer, out var iter, offset);
        NativeMethods.gtk_text_buffer_insert(buffer, ref iter, _BulletPrefix, -1);
      } else if (!bullet && hasPrefix) {
        NativeMethods.gtk_text_buffer_get_iter_at_offset(buffer, out var from, offset);
        NativeMethods.gtk_text_buffer_get_iter_at_offset(buffer, out var to, offset + _BulletPrefix.Length);
        NativeMethods.gtk_text_buffer_delete(buffer, ref from, ref to);
      }
    }
  }

  /// <inheritdoc />
  public void SetDetectUrls(bool detectUrls) {
    _detectUrls = detectUrls;
    if (_widget != 0)
      this.RefreshLinks();
  }

  /// <inheritdoc />
  public void SetZoom(float factor) {
    _zoom = factor;
    if (_widget != 0)
      this.ApplyZoom();
  }

  /// <inheritdoc />
  public string GetRtf() {
    if (_widget == 0)
      return _rtf ?? RtfSerializer.Write(RichDocument.FromPlainText(_text));

    return RtfSerializer.Write(this.ExportDocument());
  }

  /// <inheritdoc />
  public void SetRtf(string rtf) {
    _rtf = rtf;
    if (_widget != 0)
      this.ApplyRtf(rtf);
  }

  /// <inheritdoc />
  /// <remarks>The selected stretch of the buffer, read back through its tags like <see cref="GetRtf"/>.</remarks>
  public string GetSelectedRtf() {
    var (start, length) = this.GetSelection();
    return _widget == 0
        ? RtfSerializer.Slice(this.GetRtf(), start, length)
        : RtfSerializer.Write(this.ExportDocument(start, start + length));
  }

  /// <inheritdoc />
  /// <remarks>
  /// Deletes the selection and inserts the document's text at its place with its tags, so the rest of the buffer and
  /// its formatting stay as they are. A bulleted paragraph gets its literal bullet where it starts a line.
  /// </remarks>
  public void SetSelectedRtf(string rtf) {
    var (start, length) = this.GetSelection();
    if (_widget == 0) {
      this.SetRtf(RtfSerializer.Splice(this.GetRtf(), start, length, rtf, out var buffered));
      this.SetSelection(start + buffered, 0);
      return;
    }

    var buffer = this.Buffer;
    int inserted;
    _replacing = true;
    try {
      NativeMethods.gtk_text_buffer_get_iter_at_offset(buffer, out var from, start);
      NativeMethods.gtk_text_buffer_get_iter_at_offset(buffer, out var to, start + length);
      NativeMethods.gtk_text_buffer_delete(buffer, ref from, ref to);
      var text = this.GetText();
      inserted = this.InsertDocument(start, RtfSerializer.ParseFragment(rtf), atLineStart: start == 0 || start <= text.Length && text[start - 1] == '\n');
    } finally {
      _replacing = false;
    }

    // Not reported as a change: the core reads the text back itself, knowing where the edit began.
    this.SetSelection(start + inserted, 0);
  }

  // --- Formatting helpers ----------------------------------------------------------------------

  /// <summary>Applies or removes the named tag over a character range, creating the tag on first use.</summary>
  private void SetTagged(string name, int start, int length, bool apply) {
    var buffer = this.Buffer;
    var tag = this.EnsureTag(name);
    NativeMethods.gtk_text_buffer_get_iter_at_offset(buffer, out var from, start);
    NativeMethods.gtk_text_buffer_get_iter_at_offset(buffer, out var to, start + length);
    if (apply)
      NativeMethods.gtk_text_buffer_apply_tag(buffer, tag, in from, in to);
    else
      NativeMethods.gtk_text_buffer_remove_tag(buffer, tag, in from, in to);
  }

  /// <summary>
  /// Removes every tag of a family (<c>fg:</c>, <c>size:</c>, <c>align:</c>) from a range by
  /// walking the range's tag toggles — the buffer knows which tags exist, we only match names.
  /// </summary>
  private void RemoveTagsWithPrefix(string prefix, int start, int length) {
    var buffer = this.Buffer;
    var names = new HashSet<string>();
    NativeMethods.gtk_text_buffer_get_iter_at_offset(buffer, out var iter, start);
    NativeMethods.gtk_text_buffer_get_iter_at_offset(buffer, out var end, start + length);
    while (true) {
      foreach (var name in ActiveTagNames(in iter))
        if (name.StartsWith(prefix, StringComparison.Ordinal))
          names.Add(name);

      if (NativeMethods.gtk_text_iter_forward_to_tag_toggle(ref iter, 0) == 0)
        break;

      if (NativeMethods.gtk_text_iter_get_offset(in iter) >= NativeMethods.gtk_text_iter_get_offset(in end))
        break;
    }

    foreach (var name in names)
      this.SetTagged(name, start, length, false);
  }

  /// <summary>Looks the named tag up, creating and configuring it on first use.</summary>
  private nint EnsureTag(string name) {
    var buffer = this.Buffer;
    var table = NativeMethods.gtk_text_buffer_get_tag_table(buffer);
    var tag = NativeMethods.gtk_text_tag_table_lookup(table, name);
    if (tag != 0)
      return tag;

    tag = NativeMethods.gtk_text_buffer_create_tag(buffer, name, 0);
    switch (name) {
      case "bold":
        SetIntProperty(tag, "weight", NativeMethods.PANGO_WEIGHT_BOLD);
        break;

      case "italic":
        SetIntProperty(tag, "style", NativeMethods.PANGO_STYLE_ITALIC);
        break;

      case "underline":
        SetIntProperty(tag, "underline", NativeMethods.PANGO_UNDERLINE_SINGLE);
        break;

      case "strike":
        SetBoolProperty(tag, "strikethrough", true);
        break;

      case "align:center":
        SetIntProperty(tag, "justification", NativeMethods.GTK_JUSTIFY_CENTER);
        break;

      case "align:right":
        SetIntProperty(tag, "justification", NativeMethods.GTK_JUSTIFY_RIGHT);
        break;

      case "link":
        SetStringProperty(tag, "foreground", "#0066CC");
        SetIntProperty(tag, "underline", NativeMethods.PANGO_UNDERLINE_SINGLE);
        break;

      case "zoom":
        SetDoubleProperty(tag, "scale", _zoom);
        break;

      case "protected":
        SetBoolProperty(tag, "editable", false);
        break;

      default:
        if (name.StartsWith("fg:", StringComparison.Ordinal))
          SetStringProperty(tag, "foreground", name[3..]);
        else if (name.StartsWith("size:", StringComparison.Ordinal))
          SetIntProperty(tag, "size", (int)(float.Parse(name[5..], CultureInfo.InvariantCulture) * NativeMethods.PANGO_SCALE));
        else if (name.StartsWith("family:", StringComparison.Ordinal))
          SetStringProperty(tag, "family", name[7..]);
        else if (name.StartsWith("bg:", StringComparison.Ordinal))
          SetStringProperty(tag, "background", name[3..]);
        else if (name.StartsWith("tabs:", StringComparison.Ordinal))
          SetTabsProperty(tag, name);
        else if (name.StartsWith("rise:", StringComparison.Ordinal))
          SetIntProperty(tag, "rise", int.Parse(name.AsSpan(5), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture) * NativeMethods.PANGO_SCALE);
        else if (IndentTag(name) is var (property, pixels))
          SetIntProperty(tag, property, property == "indent" ? pixels : Math.Max(0, pixels)); // GTK refuses negative margins
        break;
    }

    return tag;
  }

  /// <summary>Scales the whole buffer by the current zoom factor via the shared <c>zoom</c> tag.</summary>
  private void ApplyZoom() {
    var tag = this.EnsureTag("zoom");
    SetDoubleProperty(tag, "scale", _zoom);
    var buffer = this.Buffer;
    NativeMethods.gtk_text_buffer_get_bounds(buffer, out var start, out var end);
    NativeMethods.gtk_text_buffer_apply_tag(buffer, tag, in start, in end);
  }

  /// <summary>Re-tags every URL-shaped token (<c>http://…</c>, <c>https://…</c>, <c>www.…</c>) as a link.</summary>
  private void RefreshLinks() {
    var buffer = this.Buffer;
    var tag = this.EnsureTag("link");
    NativeMethods.gtk_text_buffer_get_bounds(buffer, out var start, out var end);
    NativeMethods.gtk_text_buffer_remove_tag(buffer, tag, in start, in end);
    if (!_detectUrls)
      return;

    var text = this.GetText();
    var i = 0;
    while (i < text.Length) {
      var length = UrlLengthAt(text, i);
      if (length == 0) {
        ++i;
        continue;
      }

      NativeMethods.gtk_text_buffer_get_iter_at_offset(buffer, out var from, i);
      NativeMethods.gtk_text_buffer_get_iter_at_offset(buffer, out var to, i + length);
      NativeMethods.gtk_text_buffer_apply_tag(buffer, tag, in from, in to);
      i += length;
    }
  }

  /// <summary>The length of the URL token starting at <paramref name="i"/>, or 0 when none starts there.</summary>
  private static int UrlLengthAt(string text, int i) {
    if (i != 0 && !char.IsWhiteSpace(text[i - 1]))
      return 0;

    var isUrl = string.CompareOrdinal(text, i, "http://", 0, 7) == 0
                || string.CompareOrdinal(text, i, "https://", 0, 8) == 0
                || string.CompareOrdinal(text, i, "www.", 0, 4) == 0;
    if (!isUrl)
      return 0;

    var end = i;
    while (end < text.Length && !char.IsWhiteSpace(text[end]))
      ++end;

    return end - i;
  }

  /// <summary>Expands the current selection to whole paragraphs (line starts to line ends).</summary>
  private (int Start, int Length) ParagraphRange() {
    var text = this.GetText();
    var (start, length) = this.GetSelection();
    start = Math.Clamp(start, 0, text.Length);
    var end = Math.Clamp(start + length, start, text.Length);
    while (start > 0 && text[start - 1] != '\n')
      --start;

    while (end < text.Length && text[end] != '\n')
      ++end;

    return (start, end - start);
  }

  // --- RTF bridge ------------------------------------------------------------------------------

  /// <summary>Replaces the buffer from RTF, rebuilding the tag soup run by run.</summary>
  private void ApplyRtf(string rtf) {
    var document = RtfSerializer.Parse(rtf);
    using var write = this.Typing.BeginWrite();
    NativeMethods.gtk_text_buffer_set_text(this.Buffer, PlainOf(document, atLineStart: true), -1);
    this.TagDocument(0, document, atLineStart: true);
    this.ApplyZoom();
    this.RefreshLinks();
  }

  /// <summary>
  /// Inserts <paramref name="document"/> at <paramref name="offset"/>: its text, without the tags of the text around
  /// it, then its own tags. Returns the number of characters inserted.
  /// </summary>
  private int InsertDocument(int offset, RichDocument document, bool atLineStart) {
    var buffer = this.Buffer;
    var plain = PlainOf(document, atLineStart);
    using var write = this.Typing.BeginWrite();
    NativeMethods.gtk_text_buffer_get_iter_at_offset(buffer, out var iter, offset);
    NativeMethods.gtk_text_buffer_insert(buffer, ref iter, plain, -1);
    NativeMethods.gtk_text_buffer_get_iter_at_offset(buffer, out var from, offset);
    NativeMethods.gtk_text_buffer_get_iter_at_offset(buffer, out var to, offset + plain.Length);
    NativeMethods.gtk_text_buffer_remove_all_tags(buffer, in from, in to);
    this.TagDocument(offset, document, atLineStart);
    this.ApplyZoom();
    this.RefreshLinks();
    return plain.Length;
  }

  /// <summary>The buffer text of <paramref name="document"/>: its paragraphs on lines of their own, a bulleted one
  /// behind its literal bullet wherever it starts a line.</summary>
  private static string PlainOf(RichDocument document, bool atLineStart) {
    var plain = new System.Text.StringBuilder();
    for (var p = 0; p < document.Paragraphs.Count; ++p) {
      if (p != 0)
        plain.Append('\n');

      var paragraph = document.Paragraphs[p];
      if (paragraph.Bullet && (p != 0 || atLineStart))
        plain.Append(_BulletPrefix);

      plain.Append(paragraph.ToPlainText());
    }

    return plain.ToString();
  }

  /// <summary>Tags the text of <paramref name="document"/>, as <see cref="PlainOf"/> laid it out from <paramref name="offset"/>.</summary>
  private void TagDocument(int offset, RichDocument document, bool atLineStart) {
    for (var p = 0; p < document.Paragraphs.Count; ++p) {
      var paragraph = document.Paragraphs[p];
      var paragraphStart = offset;
      if (paragraph.Bullet && (p != 0 || atLineStart))
        offset += _BulletPrefix.Length;

      foreach (var run in paragraph.Runs) {
        var length = run.Text.Length;
        if ((run.Style & FontStyle.Bold) != 0)
          this.SetTagged("bold", offset, length, true);
        if ((run.Style & FontStyle.Italic) != 0)
          this.SetTagged("italic", offset, length, true);
        if ((run.Style & FontStyle.Underline) != 0)
          this.SetTagged("underline", offset, length, true);
        if ((run.Style & FontStyle.Strikeout) != 0)
          this.SetTagged("strike", offset, length, true);
        if (!run.Color.IsEmpty)
          this.SetTagged(ColorTagName(run.Color), offset, length, true);
        if (run.FontSize > 0f)
          this.SetTagged(SizeTagName(run.FontSize), offset, length, true);
        if (run.FontFamily is { } family)
          this.SetTagged(FamilyTagName(family), offset, length, true);
        if (!run.BackColor.IsEmpty)
          this.SetTagged(BackColorTagName(run.BackColor), offset, length, true);
        if (run.Offset != 0)
          this.SetTagged(RiseTagName(run.Offset), offset, length, true);

        offset += length;
      }

      var alignTag = RtfSerializer.HorizontalComponent(paragraph.Alignment) switch {
        ContentAlignment.TopCenter => "align:center",
        ContentAlignment.TopRight => "align:right",
        _ => null,
      };
      if (alignTag is not null && offset > paragraphStart)
        this.SetTagged(alignTag, paragraphStart, offset - paragraphStart, true);
      if (offset > paragraphStart)
        this.TagIndents(paragraphStart, offset - paragraphStart, paragraph.Indent, paragraph.HangingIndent, paragraph.RightIndent);
      if (offset > paragraphStart && paragraph.Tabs.Length != 0)
        this.SetTagged(TabsTagName(paragraph.Tabs), paragraphStart, offset - paragraphStart, true);

      ++offset; // the '\n'
    }
  }

  /// <summary>Rebuilds a <see cref="RichDocument"/> from the buffer by walking its tag toggles.</summary>
  private RichDocument ExportDocument(int from = 0, int to = int.MaxValue) {
    var buffer = this.Buffer;
    var document = new RichDocument();
    var paragraph = new RichParagraph();

    NativeMethods.gtk_text_buffer_get_bounds(buffer, out var iter, out var end);
    var total = NativeMethods.gtk_text_iter_get_offset(in end);
    var endOffset = Math.Clamp(to, 0, total);
    if (endOffset < total)
      NativeMethods.gtk_text_buffer_get_iter_at_offset(buffer, out end, endOffset);
    if (from > 0)
      NativeMethods.gtk_text_buffer_get_iter_at_offset(buffer, out iter, Math.Min(from, endOffset));
    while (NativeMethods.gtk_text_iter_get_offset(in iter) < endOffset) {
      var segmentEnd = iter;
      NativeMethods.gtk_text_iter_forward_to_tag_toggle(ref segmentEnd, 0);
      if (NativeMethods.gtk_text_iter_get_offset(in segmentEnd) > endOffset)
        segmentEnd = end;

      var ptr = NativeMethods.gtk_text_buffer_get_text(buffer, in iter, in segmentEnd, 0);
      var segment = Marshal.PtrToStringUTF8(ptr) ?? string.Empty;
      NativeMethods.g_free(ptr);

      var style = FontStyle.Regular;
      var color = Color.Empty;
      var size = 0f;
      string? family = null;
      var back = Color.Empty;
      var rise = 0;
      ContentAlignment? alignment = null;
      var indents = IndentsOf(ActiveTagNames(in iter));
      var tabs = TabsOf(ActiveTagNames(in iter));
      foreach (var name in ActiveTagNames(in iter))
        switch (name) {
          case "bold": style |= FontStyle.Bold; break;
          case "italic": style |= FontStyle.Italic; break;
          case "underline": style |= FontStyle.Underline; break;
          case "strike": style |= FontStyle.Strikeout; break;
          case "align:center": alignment = ContentAlignment.TopCenter; break;
          case "align:right": alignment = ContentAlignment.TopRight; break;
          default:
            if (name.StartsWith("fg:", StringComparison.Ordinal))
              color = ParseColorTag(name);
            else if (name.StartsWith("size:", StringComparison.Ordinal))
              size = float.Parse(name[5..], CultureInfo.InvariantCulture);
            else if (name.StartsWith("family:", StringComparison.Ordinal))
              family = name[7..];
            else if (name.StartsWith("bg:", StringComparison.Ordinal))
              back = ParseColorTag(name);
            else if (name.StartsWith("rise:", StringComparison.Ordinal))
              rise = int.Parse(name.AsSpan(5), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
            break;
        }

      var pieceStart = 0;
      while (true) {
        var newline = segment.IndexOf('\n', pieceStart);
        var piece = newline < 0 ? segment[pieceStart..] : segment[pieceStart..newline];
        if (piece.Length != 0) {
          paragraph.Runs.Add(new(piece, style, color, size, family, back, rise));
          if (alignment is not null)
            paragraph.Alignment = alignment.Value;
          (paragraph.Indent, paragraph.HangingIndent, paragraph.RightIndent) = indents;
          paragraph.Tabs = tabs;
        }

        if (newline < 0)
          break;

        document.Paragraphs.Add(paragraph);
        paragraph = new();
        pieceStart = newline + 1;
      }

      iter = segmentEnd;
    }

    document.Paragraphs.Add(paragraph);

    // The literal bullet prefixes are formatting, not content — translate them back.
    foreach (var candidate in document.Paragraphs) {
      if (candidate.Runs.Count == 0)
        continue;

      var first = candidate.Runs[0];
      if (!first.Text.StartsWith(_BulletPrefix, StringComparison.Ordinal))
        continue;

      candidate.Bullet = true;
      if (first.Text.Length == _BulletPrefix.Length)
        candidate.Runs.RemoveAt(0);
      else
        candidate.Runs[0] = first.WithText(first.Text[_BulletPrefix.Length..]);
    }

    return document;
  }

  // --- Tag plumbing ----------------------------------------------------------------------------

  /// <summary>The names of the semantic tags active at an iterator (the <c>zoom</c> view tag excluded).</summary>
  private static List<string> ActiveTagNames(in NativeMethods.GtkTextIter iter) {
    var names = new List<string>();
    var list = NativeMethods.gtk_text_iter_get_tags(in iter);
    var cell = list;
    unsafe {
      while (cell != 0) {
        var entry = *(NativeMethods.GSList*)cell;
        NativeMethods.g_object_get(entry.Data, "name", out var namePtr, 0);
        var name = Marshal.PtrToStringUTF8(namePtr);
        if (namePtr != 0)
          NativeMethods.g_free(namePtr);

        if (name is not null && name is not "zoom" and not "link")
          names.Add(name);

        cell = entry.Next;
      }
    }

    if (list != 0)
      NativeMethods.g_slist_free(list);

    return names;
  }

  /// <summary>The canonical tag name of a color (<c>fg:#RRGGBB</c>).</summary>
  private static string ColorTagName(Color color) => $"fg:#{color.R:X2}{color.G:X2}{color.B:X2}";

  /// <summary>The tag name of a font family.</summary>
  private static string FamilyTagName(string family) => "family:" + family;

  /// <summary>The tag name of a highlight color.</summary>
  private static string BackColorTagName(Color color) => $"bg:#{color.R:X2}{color.G:X2}{color.B:X2}";

  /// <summary>The tag name of a baseline offset in pixels.</summary>
  private static string RiseTagName(int pixels) => "rise:" + pixels.ToString(CultureInfo.InvariantCulture);

  /// <summary>The canonical tag name of a font size (<c>size:14</c>, invariant).</summary>
  private static string SizeTagName(float sizeInPoints) => $"size:{sizeInPoints.ToString("0.##", CultureInfo.InvariantCulture)}";

  /// <summary>Parses a <c>fg:#RRGGBB</c> tag name back into its color.</summary>
  private static Color ParseColorTag(string name)
      => name.Length == 10 && int.TryParse(name.AsSpan(4), NumberStyles.HexNumber, null, out var rgb)
          ? Color.FromArgb(rgb >> 16 & 0xFF, rgb >> 8 & 0xFF, rgb & 0xFF)
          : Color.Empty;

  /// <summary>Sets an <c>int</c>-typed object property through a <c>GValue</c>.</summary>
  private static void SetIntProperty(nint @object, string name, int value) {
    var gValue = default(NativeMethods.GValue);
    NativeMethods.g_value_init(ref gValue, NativeMethods.G_TYPE_INT);
    NativeMethods.g_value_set_int(ref gValue, value);
    NativeMethods.g_object_set_property(@object, name, in gValue);
    NativeMethods.g_value_unset(ref gValue);
  }

  /// <summary>Sets a <c>gboolean</c>-typed object property through a <c>GValue</c>.</summary>
  private static void SetBoolProperty(nint @object, string name, bool value) {
    var gValue = default(NativeMethods.GValue);
    NativeMethods.g_value_init(ref gValue, NativeMethods.G_TYPE_BOOLEAN);
    NativeMethods.g_value_set_boolean(ref gValue, Bool(value));
    NativeMethods.g_object_set_property(@object, name, in gValue);
    NativeMethods.g_value_unset(ref gValue);
  }

  /// <summary>Sets a <c>double</c>-typed object property through a <c>GValue</c>.</summary>
  private static void SetDoubleProperty(nint @object, string name, double value) {
    var gValue = default(NativeMethods.GValue);
    NativeMethods.g_value_init(ref gValue, NativeMethods.G_TYPE_DOUBLE);
    NativeMethods.g_value_set_double(ref gValue, value);
    NativeMethods.g_object_set_property(@object, name, in gValue);
    NativeMethods.g_value_unset(ref gValue);
  }

  /// <summary>Sets a string-typed object property through a <c>GValue</c>.</summary>
  private static void SetStringProperty(nint @object, string name, string value) {
    var gValue = default(NativeMethods.GValue);
    NativeMethods.g_value_init(ref gValue, NativeMethods.G_TYPE_STRING);
    NativeMethods.g_value_set_string(ref gValue, value);
    NativeMethods.g_object_set_property(@object, name, in gValue);
    NativeMethods.g_value_unset(ref gValue);
  }

  // --- Signal handlers -------------------------------------------------------------------------

  /// <summary>Reports the change and re-derives the derived tagging (links, zoom coverage).</summary>
  private void HandleChanged() {
    if (_replacing)
      return;

    TextChangedByUser?.Invoke(this, EventArgs.Empty);

    // Fresh characters carry neither the zoom scale nor link detection yet; re-derive both.
    // Tag application does not re-emit "changed", so this cannot recurse.
    this.ApplyZoom();
    this.RefreshLinks();
  }

  /// <summary>Raises <see cref="LinkClicked"/> when a left-click release lands inside a link span.</summary>
  private void HandleButtonReleased(nint eventPtr) {
    if (!_detectUrls)
      return;

    double x, y;
    uint button;
    unsafe {
      // GdkEventButton, x64 layout: type(0) window(8) send_event(16) time(20) x(24) y(32)
      // axes(40) state(48) button(52) — read the three fields we need by offset.
      var p = (byte*)eventPtr;
      x = *(double*)(p + 24);
      y = *(double*)(p + 32);
      button = *(uint*)(p + 52);
    }

    if (button != 1)
      return;

    NativeMethods.gtk_text_view_window_to_buffer_coords(_textView, NativeMethods.GTK_TEXT_WINDOW_WIDGET, (int)x, (int)y, out var bufferX, out var bufferY);
    NativeMethods.gtk_text_view_get_iter_at_location(_textView, out var iter, bufferX, bufferY);

    var tag = this.EnsureTag("link");
    if (NativeMethods.gtk_text_iter_has_tag(in iter, tag) == 0)
      return;

    // Expand to the tagged span: URLs are whitespace-delimited, so the managed scan suffices.
    var text = this.GetText();
    var offset = Math.Clamp(NativeMethods.gtk_text_iter_get_offset(in iter), 0, text.Length);
    var start = offset;
    while (start > 0 && !char.IsWhiteSpace(text[start - 1]))
      --start;

    var length = UrlLengthAt(text, start);
    if (length != 0)
      LinkClicked?.Invoke(this, new(text.Substring(start, length), start, length));
  }

  /// <summary>
  /// Native handler for the buffer's "changed" signal, shaped as
  /// <c>void (GObject *emitter, gpointer user_data)</c>; recovers the peer from
  /// <paramref name="userData"/>.
  /// </summary>
  [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
  private static void OnChanged(nint emitter, nint userData) {
    try {
      if (userData != 0 && GCHandle.FromIntPtr(userData).Target is GtkRichTextBoxPeer peer)
        peer.HandleChanged();
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }
  }

  /// <summary>
  /// Native handler for the view's "button-release-event" signal, shaped as
  /// <c>gboolean (GtkWidget *widget, GdkEvent *event, gpointer user_data)</c>. Always returns 0
  /// so GTK's own selection handling still runs.
  /// </summary>
  [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
  private static int OnButtonReleased(nint widget, nint eventPtr, nint userData) {
    try {
      if (userData != 0 && GCHandle.FromIntPtr(userData).Target is GtkRichTextBoxPeer peer)
        peer.HandleButtonReleased(eventPtr);

      return 0;
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }

    return default;
  }

  /// <summary>
  /// Native "key-press-event" handler: gives the owning control first refusal on the key and stops
  /// the event when a handler claimed it, exactly like the plain text peer's seam.
  /// </summary>
  [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
  private static int OnKeyPress(nint widget, nint eventPtr, nint userData) {
    try {
      if (userData == 0 || GCHandle.FromIntPtr(userData).Target is not GtkRichTextBoxPeer peer)
        return 0;

      unsafe {
        ref var e = ref Unsafe.AsRef<GdkEventKey>((void*)eventPtr);
        MarkOffered(eventPtr);
        var key = GtkCanvasPeer.ToKey(in e);
        var modifiers = GtkCanvasPeer.ToModifiers(e.State);
        if (peer.KeyDown is { } handler) {
          var args = new KeyEventArgs(key, modifiers);
          handler(peer, args);
          if (args.Handled)
            return 1;
        }

        if (peer.Typing.OfferControlKey(key, modifiers))
          return 1;

        peer.CheckProtectedEdit(in e);
        return 0;
      }
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }

    return default;
  }

  /// <summary>Native "mark-set" handler: <c>void (GtkTextBuffer*, GtkTextIter*, GtkTextMark*, gpointer)</c>.</summary>
  [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
  private static void OnMarkSet(nint buffer, nint iter, nint mark, nint userData) {
    try {
      if (userData != 0 && GCHandle.FromIntPtr(userData).Target is GtkRichTextBoxPeer peer && peer._widget != 0)
        peer.HandleMarkSet(mark);
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }
  }

  /// <summary>Native "value-changed" handler of the horizontal adjustment.</summary>
  [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
  private static void OnHorizontalScrolled(nint adjustment, nint userData) {
    try {
      if (userData != 0 && GCHandle.FromIntPtr(userData).Target is GtkRichTextBoxPeer peer)
        peer.HScroll?.Invoke(peer, EventArgs.Empty);
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }
  }

  /// <summary>Native "value-changed" handler of the vertical adjustment.</summary>
  [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
  private static void OnVerticalScrolled(nint adjustment, nint userData) {
    try {
      if (userData != 0 && GCHandle.FromIntPtr(userData).Target is GtkRichTextBoxPeer peer)
        peer.VScroll?.Invoke(peer, EventArgs.Empty);
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }
  }

  /// <summary>Native "changed" handler of the vertical adjustment: its bounds follow the content's height.</summary>
  [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
  private static void OnExtentChanged(nint adjustment, nint userData) {
    try {
      if (userData != 0 && GCHandle.FromIntPtr(userData).Target is GtkRichTextBoxPeer peer && peer._widget != 0)
        peer.HandleExtentChanged();
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }
  }

  /// <summary>Native "button-press-event" handler on the view; see <see cref="GtkTextBoxPeer"/>.</summary>
  [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
  private static int OnViewButtonPress(nint widget, nint eventPtr, nint userData) {
    try {
      if (userData == 0 || GCHandle.FromIntPtr(userData).Target is not GtkRichTextBoxPeer peer)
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

  /// <summary>Native "popup-menu" handler on the view (Shift+F10 / Menu key).</summary>
  [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
  private static int OnViewPopupMenu(nint widget, nint userData) {
    try {
      if (userData == 0 || GCHandle.FromIntPtr(userData).Target is not GtkRichTextBoxPeer peer)
        return 0;

      NativeMethods.gtk_widget_get_allocation(widget, out var allocation);
      return peer.RaiseContextMenu(allocation.Width / 2, allocation.Height / 2) ? 1 : 0;
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }

    return default;
  }

  /// <summary>Native "drag-motion" handler: refuses every drop while auto drag-and-drop is off.</summary>
  [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
  private static int OnDragMotion(nint widget, nint context, int x, int y, uint time, nint userData) {
    try {
      if (userData == 0 || GCHandle.FromIntPtr(userData).Target is not GtkRichTextBoxPeer { _enableAutoDragDrop: false })
        return 0;

      NativeMethods.gdk_drag_status(context, 0, time);
      return 1;
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }

    return default;
  }

  /// <summary>Native "drag-drop" handler: ends a refused drop as failed while auto drag-and-drop is off.</summary>
  [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
  private static int OnDragDrop(nint widget, nint context, int x, int y, uint time, nint userData) {
    try {
      if (userData == 0 || GCHandle.FromIntPtr(userData).Target is not GtkRichTextBoxPeer { _enableAutoDragDrop: false })
        return 0;

      NativeMethods.gtk_drag_finish(context, 0, 0, time);
      return 1;
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }

    return default;
  }
}
