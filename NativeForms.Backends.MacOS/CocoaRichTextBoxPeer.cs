using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Text;

namespace Hawkynt.NativeForms.Backends.MacOS;

/// <summary>
/// A rich text editor: the multiline text box's <c>NSTextView</c>, with the formatting calls applied to
/// its text storage.
/// </summary>
/// <remarks>
/// <para>
/// A <c>RichTextBox</c> is multiline by construction, so the peer inherits the text view the plain box
/// already builds and has nothing of its own to create. Everything here therefore reduces to the same
/// two questions: which characters, and which attribute — an <c>NSTextStorage</c> is an
/// <c>NSMutableAttributedString</c>, and AppKit relays the whole document out when it is edited.
/// </para>
/// <para>
/// The attribute keys are <c>NSString</c> globals exported by AppKit rather than values a header could
/// inline, so they are read from the framework's symbols. Their literal contents are stable and widely
/// known, and writing them out as string literals would still be guessing at a private detail that has
/// no reason to stay put.
/// </para>
/// </remarks>
internal sealed unsafe class CocoaRichTextBoxPeer : CocoaTextBoxPeer, IRichTextBoxPeer {
  private static readonly nint _ForegroundColour = CocoaRuntime.Constant("NSForegroundColorAttributeName");
  private static readonly nint _Font = CocoaRuntime.Constant("NSFontAttributeName");
  private static readonly nint _Underline = CocoaRuntime.Constant("NSUnderlineStyleAttributeName");
  private static readonly nint _Strikethrough = CocoaRuntime.Constant("NSStrikethroughStyleAttributeName");
  private static readonly nint _Paragraph = CocoaRuntime.Constant("NSParagraphStyleAttributeName");
  private static readonly nint _Link = CocoaRuntime.Constant("NSLinkAttributeName");
  private static readonly nint _BackgroundColour = CocoaRuntime.Constant("NSBackgroundColorAttributeName");
  private static readonly nint _BaselineOffset = CocoaRuntime.Constant("NSBaselineOffsetAttributeName");

  /// <summary>NSFontTraitMask: italic is bit 0, bold bit 1.</summary>
  private const nint _Italic = 1;
  private const nint _Bold = 2;

  /// <summary>The attribute key protected text carries — a name of the toolkit's own, since AppKit
  /// has no notion of read-only runs inside an editable view.</summary>
  private static readonly nint _ProtectedKey = CocoaRuntime.NSString("NativeFormsProtected");

  private string _rtf = string.Empty;
  private int _bulletIndent;
  private bool _enableAutoDragDrop = true;
  private bool _showSelectionMargin;

  /// <summary>Width of the gutter <see cref="SetShowSelectionMargin"/> opens, in points.</summary>
  private const double _SelectionMarginWidth = 8;

  /// <inheritdoc/>
  public event EventHandler<LinkClickedEventArgs>? LinkClicked;

  /// <inheritdoc/>
  public event EventHandler? Protected;

  /// <inheritdoc/>
  public event EventHandler? SelectionChanged;

  /// <inheritdoc/>
  /// <remarks>Not raised here: the clip view reports scrolling through a bounds notification, which
  /// this backend does not observe yet.</remarks>
  public event EventHandler? HScroll { add { } remove { } }

  /// <inheritdoc/>
  /// <remarks>Not raised here; see <see cref="HScroll"/>.</remarks>
  public event EventHandler? VScroll { add { } remove { } }

  /// <inheritdoc/>
  /// <remarks>Not raised here: the layout manager reports a changed extent only to an observer this
  /// backend does not install yet.</remarks>
  public event EventHandler<Rectangle>? ContentsResized { add { } remove { } }

  /// <inheritdoc/>
  /// <remarks>
  /// The text view is not this peer's own object — the plain box builds it when it is told it is
  /// multiline, and builds another one if it is ever told again — so the link handler is pointed at
  /// the delegate here rather than in a constructor that runs before there is anything to attach it
  /// to. The delegate itself belongs to the plain box, since a maximum length arrives through the
  /// same object and a text view has only one.
  /// </remarks>
  private protected override void OnEditorChanged() {
    base.OnEditorChanged();
    if (this.EnsureEditorDelegate() is var target and not 0) {
      CocoaTextViewDelegate.Report(target, this.OnLinkClicked);
      CocoaTextViewDelegate.ReportSelection(target, this.OnSelectionChanged);
      CocoaTextViewDelegate.Guard(target, this.MayChange);
    }

    this.ApplyDragDrop();
    this.ApplySelectionMargin();
  }

  /// <summary>AppKit reporting that the selection moved.</summary>
  private void OnSelectionChanged() => SelectionChanged?.Invoke(this, EventArgs.Empty);

  /// <summary>
  /// Whether the user may replace <paramref name="range"/>: not when it touches protected text. An
  /// insertion counts as inside protected text only with protected characters on both sides of it, so
  /// typing next to a protected run still works.
  /// </summary>
  private bool MayChange(CocoaRuntime.NSRange range) {
    var storage = this.Storage;
    if (storage == 0 || _ProtectedKey == 0)
      return true;

    var length = (long)CocoaRuntime.SendInteger(storage, CocoaRuntime.sel_registerName("length"));
    bool IsProtected(long index)
        => index >= 0 && index < length
           && CocoaRuntime.SendAttributeAt(storage, CocoaRuntime.sel_registerName("attribute:atIndex:effectiveRange:"), _ProtectedKey, (nint)index, 0) != 0;

    var location = (long)range.Location;
    var refused = range.Length > 0
        ? IsProtected(location) || IsProtected(location + (long)range.Length - 1)
        : IsProtected(location) && (location == 0 || IsProtected(location - 1));

    if (refused)
      Protected?.Invoke(this, EventArgs.Empty);

    return !refused;
  }

  /// <inheritdoc/>
  /// <remarks>AppKit extends a drag selection by words on its own terms and has no switch for it, so the
  /// setting is kept but changes nothing here.</remarks>
  public void SetAutoWordSelection(bool enabled) { }

  /// <inheritdoc/>
  public void SetBulletIndent(int indent) => _bulletIndent = Math.Max(0, indent);

  /// <inheritdoc/>
  public void SetEnableAutoDragDrop(bool enabled) {
    _enableAutoDragDrop = enabled;
    this.ApplyDragDrop();
  }

  /// <inheritdoc/>
  public void SetRightMargin(int margin) => this.SetWrapWidth(Math.Max(0, margin));

  /// <inheritdoc/>
  public void SetShowSelectionMargin(bool show) {
    _showSelectionMargin = show;
    this.ApplySelectionMargin();
  }

  /// <inheritdoc/>
  public void SetSelectionProtected(bool @protected) {
    if (_ProtectedKey == 0 || this.Target() is not var (storage, range))
      return;

    if (@protected)
      CocoaRuntime.SendAttribute(storage, CocoaRuntime.sel_registerName("addAttribute:value:range:"), _ProtectedKey, _ProtectedKey, range);
    else
      CocoaRuntime.SendVoid(storage, CocoaRuntime.sel_registerName("removeAttribute:range:"), _ProtectedKey, range);
  }

  /// <summary>
  /// Registers the view for drops, or unregisters it. A text view registers its own types when it
  /// is made and answers which ones through <c>acceptableDragTypes</c>, so turning drops back on
  /// asks it rather than guessing a list.
  /// </summary>
  private void ApplyDragDrop() {
    var view = this.TextView;
    if (view == 0)
      return;

    if (!_enableAutoDragDrop) {
      CocoaRuntime.SendVoid(view, CocoaRuntime.sel_registerName("unregisterDraggedTypes"));
      return;
    }

    var types = CocoaRuntime.SendPointer(view, CocoaRuntime.sel_registerName("acceptableDragTypes"));
    if (types != 0)
      CocoaRuntime.SendVoid(view, CocoaRuntime.sel_registerName("registerForDraggedTypes:"), types);
  }

  /// <summary>Opens the selection gutter as the text container's inset.</summary>
  private void ApplySelectionMargin() {
    var view = this.TextView;
    if (view != 0)
      CocoaRuntime.SendVoid(view, CocoaRuntime.sel_registerName("setTextContainerInset:"), new CocoaRuntime.CGSize(_showSelectionMargin ? _SelectionMarginWidth : 0, 0));
  }

  /// <summary>
  /// AppKit reporting that the user clicked a link, with the link it was and the character clicked; the link's place
  /// is the run of text carrying the same link attribute around that character.
  /// </summary>
  private void OnLinkClicked(string url, int index) {
    var (start, length) = (index, 0);
    if (this.Storage is var storage and not 0 && _Link != 0) {
      CocoaRuntime.NSRange range;
      if (CocoaRuntime.SendAttributeAt(storage, CocoaRuntime.sel_registerName("attribute:atIndex:effectiveRange:"), _Link, index, (nint)(&range)) != 0)
        (start, length) = ((int)range.Location, (int)range.Length);
    }

    LinkClicked?.Invoke(this, new(url, start, length));
  }

  /// <summary>The document being edited, or zero before the text view exists.</summary>
  private nint Storage
      => this.TextView == 0 ? 0 : CocoaRuntime.SendPointer(this.TextView, CocoaRuntime.sel_registerName("textStorage"));

  /// <inheritdoc/>
  /// <remarks>
  /// AppKit writes the RTF, so what comes back is the document as the platform's own engine
  /// understands it rather than a re-serialization of what the toolkit thought it set. The remembered
  /// string is the answer only while there is no text view to ask.
  /// </remarks>
  public string GetRtf() {
    var storage = this.Storage;
    if (storage == 0)
      return _rtf;

    var length = CocoaRuntime.SendInteger(storage, CocoaRuntime.sel_registerName("length"));
    var data = CocoaRuntime.SendRangeObject(
        storage,
        CocoaRuntime.sel_registerName("RTFFromRange:documentAttributes:"),
        new() { Location = 0, Length = length },
        EmptyDictionary());

    return Read(data) is { Length: > 0 } written ? written : _rtf;
  }

  /// <inheritdoc/>
  /// <remarks>
  /// Read by AppKit's own RTF parser, which is the whole point of hosting a text view: the fonts,
  /// colours and paragraph styles in the document arrive as attributes rather than being thrown away.
  /// A document it declines falls back to showing the readable text, because a control that displays
  /// nothing is worse than one that displays it unstyled.
  /// </remarks>
  public void SetRtf(string rtf) {
    _rtf = rtf;
    var storage = this.Storage;
    if (storage != 0 && Attributed(rtf) is var attributed && attributed != 0) {
      CocoaRuntime.SendVoid(storage, CocoaRuntime.sel_registerName("setAttributedString:"), attributed);
      CocoaRuntime.SendVoid(attributed, CocoaRuntime.sel_registerName("release"));
      return;
    }

    this.SetText(PlainTextOf(rtf));
  }

  /// <inheritdoc/>
  /// <remarks>AppKit's writer over the selected range, as <see cref="GetRtf"/> is over the whole storage.</remarks>
  public string GetSelectedRtf() {
    var (start, length) = this.GetSelection();
    var storage = this.Storage;
    if (storage == 0)
      return RtfSerializer.Slice(this.GetRtf(), start, length);

    var data = CocoaRuntime.SendRangeObject(
        storage,
        CocoaRuntime.sel_registerName("RTFFromRange:documentAttributes:"),
        new() { Location = start, Length = length },
        EmptyDictionary());

    return Read(data) is { Length: > 0 } written ? written : RtfSerializer.Write(new());
  }

  /// <inheritdoc/>
  /// <remarks>
  /// AppKit's reader parses the document and <c>replaceCharactersInRange:withAttributedString:</c> puts it over the
  /// selection, fonts and paragraph styles included; plain text, and a document AppKit declines, goes in as its
  /// readable text through <c>replaceCharactersInRange:withString:</c>.
  /// </remarks>
  public void SetSelectedRtf(string rtf) {
    var (start, length) = this.GetSelection();
    var storage = this.Storage;
    if (storage == 0) {
      this.SetRtf(RtfSerializer.Splice(this.GetRtf(), start, length, rtf, out var buffered));
      this.SetSelection(start + buffered, 0);
      return;
    }

    var range = new CocoaRuntime.NSRange { Location = start, Length = length };
    nint inserted;
    if (RtfSerializer.IsRtf(rtf) && Attributed(rtf) is var attributed && attributed != 0) {
      inserted = CocoaRuntime.SendInteger(attributed, CocoaRuntime.sel_registerName("length"));
      CocoaRuntime.SendRangeObject(storage, CocoaRuntime.sel_registerName("replaceCharactersInRange:withAttributedString:"), range, attributed);
      CocoaRuntime.SendVoid(attributed, CocoaRuntime.sel_registerName("release"));
    } else {
      var plain = RtfSerializer.IsRtf(rtf) ? PlainTextOf(rtf) : rtf ?? string.Empty;
      inserted = plain.Length;
      CocoaRuntime.SendRangeObject(storage, CocoaRuntime.sel_registerName("replaceCharactersInRange:withString:"), range, CocoaRuntime.NSString(plain));
    }

    this.SetSelection(start + (int)inserted, 0);
  }

  /// <summary>An <c>NSAttributedString</c> parsed from an RTF document, or zero.</summary>
  private static nint Attributed(string rtf) {
    var bytes = System.Text.Encoding.UTF8.GetBytes(rtf);
    var data = CocoaRuntime.objc_getClass("NSData");
    if (data == 0)
      return 0;

    nint payload;
    fixed (byte* raw = bytes)
      payload = CocoaRuntime.SendPointer(data, CocoaRuntime.sel_registerName("dataWithBytes:length:"), (nint)raw, bytes.Length);

    if (payload == 0)
      return 0;

    var allocated = CocoaRuntime.Allocate("NSAttributedString");
    return allocated == 0
        ? 0
        : CocoaRuntime.SendPointer(allocated, CocoaRuntime.sel_registerName("initWithRTF:documentAttributes:"), payload, 0);
  }

  /// <summary>The bytes behind an <c>NSData</c> as text, or null.</summary>
  private static string? Read(nint data) {
    if (data == 0)
      return null;

    var bytes = CocoaRuntime.SendPointer(data, CocoaRuntime.sel_registerName("bytes"));
    var length = (int)CocoaRuntime.SendInteger(data, CocoaRuntime.sel_registerName("length"));
    return bytes == 0 || length <= 0
        ? null
        : System.Text.Encoding.UTF8.GetString(new ReadOnlySpan<byte>((void*)bytes, length));
  }

  private static nint EmptyDictionary() => CocoaRuntime.SendToClass("NSDictionary", "dictionary");

  /// <summary>The readable text inside an RTF document: control words and groups dropped.</summary>
  private static string PlainTextOf(string rtf) {
    var text = new System.Text.StringBuilder(rtf.Length);
    var depth = 0;
    for (var i = 0; i < rtf.Length; ++i) {
      var c = rtf[i];
      switch (c) {
        case '{':
          ++depth;
          continue;
        case '}':
          --depth;
          continue;
        case '\\':
          // A control word runs to the first non-letter; \par and friends become a break.
          var start = ++i;
          while (i < rtf.Length && char.IsLetter(rtf[i]))
            ++i;

          if (rtf.AsSpan(start, i - start) is "par" or "line")
            text.Append('\n');

          if (i < rtf.Length && rtf[i] != ' ')
            --i;

          continue;
        default:
          if (depth > 0 && !char.IsControl(c))
            text.Append(c);

          continue;
      }
    }

    return text.ToString().Trim();
  }

  /// <summary>
  /// The characters the next formatting call acts on, or null when there is nothing to act on.
  /// </summary>
  /// <remarks>
  /// An empty selection is not an error and not a caret format: Windows Forms would remember the
  /// wish for the next characters typed, which here would mean writing the view's typing attributes
  /// — a separate dictionary with separate lifetime rules for a case the toolkit only reaches when a
  /// property is set with nothing selected. It does nothing instead, and says so.
  /// </remarks>
  private (nint Storage, CocoaRuntime.NSRange Range)? Target() {
    var storage = this.Storage;
    if (storage == 0)
      return null;

    var range = CocoaRuntime.SendRange(this.TextView, CocoaRuntime.sel_registerName("selectedRange"));
    return range.Length <= 0 ? null : (storage, range);
  }

  /// <inheritdoc/>
  /// <remarks>
  /// Bold and italic are font traits, so they go through <c>NSFontManager</c> — the only thing that
  /// knows which face in a family carries the trait, and the reason "bold" is not a matter of
  /// re-asking for the same font by a heavier name. Underline and strikethrough are attributes of the
  /// text rather than of its font, so they are set directly.
  /// </remarks>
  public void SetSelectionStyle(FontStyle style, bool enabled) {
    if (this.Target() is not var (storage, range))
      return;

    CocoaRuntime.SendVoid(storage, CocoaRuntime.sel_registerName("beginEditing"));

    if ((style & (FontStyle.Bold | FontStyle.Italic)) != 0 && this.FontAt(storage, range.Location) is var font && font != 0) {
      var traits = ((style & FontStyle.Bold) != 0 ? _Bold : 0) | ((style & FontStyle.Italic) != 0 ? _Italic : 0);
      var manager = CocoaRuntime.SendToClass("NSFontManager", "sharedFontManager");
      var converted = manager == 0
          ? 0
          : CocoaRuntime.SendPointer(
              manager,
              CocoaRuntime.sel_registerName(enabled ? "convertFont:toHaveTrait:" : "convertFont:toNotHaveTrait:"),
              font,
              traits);

      if (converted != 0 && _Font != 0)
        CocoaRuntime.SendAttribute(storage, CocoaRuntime.sel_registerName("addAttribute:value:range:"), _Font, converted, range);
    }

    // NSUnderlineStyle: none 0, single 1.
    if ((style & FontStyle.Underline) != 0)
      Mark(storage, _Underline, enabled, range);

    if ((style & FontStyle.Strikeout) != 0)
      Mark(storage, _Strikethrough, enabled, range);

    CocoaRuntime.SendVoid(storage, CocoaRuntime.sel_registerName("endEditing"));
  }

  /// <summary>Turns a numeric line attribute — underline, strikethrough — on or off over a range.</summary>
  private static void Mark(nint storage, nint key, bool enabled, CocoaRuntime.NSRange range) {
    if (key == 0)
      return;

    if (!enabled) {
      CocoaRuntime.SendVoid(storage, CocoaRuntime.sel_registerName("removeAttribute:range:"), key, range);
      return;
    }

    var number = CocoaRuntime.SendPointer(CocoaRuntime.objc_getClass("NSNumber"), CocoaRuntime.sel_registerName("numberWithInteger:"), 1);
    if (number != 0)
      CocoaRuntime.SendAttribute(storage, CocoaRuntime.sel_registerName("addAttribute:value:range:"), key, number, range);
  }

  /// <summary>
  /// The font in force at a character index, or the view's own when the run carries none.
  /// </summary>
  /// <remarks>
  /// One font for the whole selection, read where it starts. Walking the runs would mean
  /// <c>enumerateAttribute:…usingBlock:</c>, and a block is an Objective-C object with a calling
  /// convention — the shape these rules keep out. A selection spanning two faces therefore takes the
  /// first one's, which is a visible simplification rather than a hidden one.
  /// </remarks>
  private nint FontAt(nint storage, nint index) {
    if (_Font != 0
        && CocoaRuntime.SendAttributeAt(storage, CocoaRuntime.sel_registerName("attribute:atIndex:effectiveRange:"), _Font, index, 0) is var font
        && font != 0)
      return font;

    return CocoaRuntime.SendPointer(this.TextView, CocoaRuntime.sel_registerName("font"));
  }

  /// <inheritdoc/>
  public void SetSelectionColor(Color color) {
    if (_ForegroundColour == 0 || this.Target() is not var (storage, range))
      return;

    if (color.IsEmpty) {
      CocoaRuntime.SendVoid(storage, CocoaRuntime.sel_registerName("removeAttribute:range:"), _ForegroundColour, range);
      return;
    }

    if (Colour(color) is var value && value != 0)
      CocoaRuntime.SendAttribute(storage, CocoaRuntime.sel_registerName("addAttribute:value:range:"), _ForegroundColour, value, range);
  }

  /// <summary>An sRGB <c>NSColor</c> of <paramref name="color"/>, or 0 without AppKit.</summary>
  private static nint Colour(Color color) {
    var colours = CocoaRuntime.objc_getClass("NSColor");
    return colours == 0
        ? 0
        : CocoaRuntime.SendColor(
            colours,
            CocoaRuntime.sel_registerName("colorWithSRGBRed:green:blue:alpha:"),
            color.R / 255.0,
            color.G / 255.0,
            color.B / 255.0,
            color.A / 255.0);
  }

  /// <inheritdoc/>
  /// <remarks>
  /// <c>NSFontManager</c> converts the font at the selection's start to the family, the size and the bold and italic
  /// traits, and the result covers the whole selection; underline and strikethrough are set as text attributes, as in
  /// <see cref="SetSelectionStyle"/>.
  /// </remarks>
  public void SetSelectionFont(string family, float sizeInPoints, FontStyle style) {
    if (_Font == 0 || this.Target() is not var (storage, range))
      return;

    var manager = CocoaRuntime.SendToClass("NSFontManager", "sharedFontManager");
    var font = this.FontAt(storage, range.Location);
    if (manager == 0 || font == 0)
      return;

    CocoaRuntime.SendVoid(storage, CocoaRuntime.sel_registerName("beginEditing"));
    if (!string.IsNullOrEmpty(family))
      font = Converted(font, CocoaRuntime.SendPointer(manager, CocoaRuntime.sel_registerName("convertFont:toFamily:"), font, CocoaRuntime.NSString(family)));
    if (sizeInPoints > 0f)
      font = Converted(font, CocoaRuntime.SendPointer(manager, CocoaRuntime.sel_registerName("convertFont:toSize:"), font, sizeInPoints));

    var have = ((style & FontStyle.Bold) != 0 ? _Bold : 0) | ((style & FontStyle.Italic) != 0 ? _Italic : 0);
    var lack = (_Bold | _Italic) & ~have;
    if (have != 0)
      font = Converted(font, CocoaRuntime.SendPointer(manager, CocoaRuntime.sel_registerName("convertFont:toHaveTrait:"), font, have));
    if (lack != 0)
      font = Converted(font, CocoaRuntime.SendPointer(manager, CocoaRuntime.sel_registerName("convertFont:toNotHaveTrait:"), font, lack));

    CocoaRuntime.SendAttribute(storage, CocoaRuntime.sel_registerName("addAttribute:value:range:"), _Font, font, range);
    Mark(storage, _Underline, (style & FontStyle.Underline) != 0, range);
    Mark(storage, _Strikethrough, (style & FontStyle.Strikeout) != 0, range);
    CocoaRuntime.SendVoid(storage, CocoaRuntime.sel_registerName("endEditing"));

    static nint Converted(nint font, nint converted) => converted != 0 ? converted : font;
  }

  /// <inheritdoc/>
  /// <remarks><c>NSBackgroundColorAttributeName</c> over the selection.</remarks>
  public void SetSelectionBackColor(Color color) {
    if (_BackgroundColour == 0 || this.Target() is not var (storage, range))
      return;

    if (color.IsEmpty) {
      CocoaRuntime.SendVoid(storage, CocoaRuntime.sel_registerName("removeAttribute:range:"), _BackgroundColour, range);
      return;
    }

    if (Colour(color) is var value && value != 0)
      CocoaRuntime.SendAttribute(storage, CocoaRuntime.sel_registerName("addAttribute:value:range:"), _BackgroundColour, value, range);
  }

  /// <inheritdoc/>
  /// <remarks><c>NSBaselineOffsetAttributeName</c> over the selection, in points, which AppKit lays out as pixels.</remarks>
  public void SetSelectionCharOffset(int pixels) {
    if (_BaselineOffset == 0 || this.Target() is not var (storage, range))
      return;

    if (pixels == 0) {
      CocoaRuntime.SendVoid(storage, CocoaRuntime.sel_registerName("removeAttribute:range:"), _BaselineOffset, range);
      return;
    }

    var number = CocoaRuntime.SendLength(CocoaRuntime.objc_getClass("NSNumber"), CocoaRuntime.sel_registerName("numberWithDouble:"), pixels);
    if (number != 0)
      CocoaRuntime.SendAttribute(storage, CocoaRuntime.sel_registerName("addAttribute:value:range:"), _BaselineOffset, number, range);
  }

  /// <inheritdoc/>
  public void SetSelectionFontSize(float sizeInPoints) {
    if (_Font == 0 || sizeInPoints <= 0 || this.Target() is not var (storage, range))
      return;

    var manager = CocoaRuntime.SendToClass("NSFontManager", "sharedFontManager");
    var font = this.FontAt(storage, range.Location);
    var resized = manager == 0 || font == 0
        ? 0
        : CocoaRuntime.SendPointer(manager, CocoaRuntime.sel_registerName("convertFont:toSize:"), font, sizeInPoints);

    if (resized != 0)
      CocoaRuntime.SendAttribute(storage, CocoaRuntime.sel_registerName("addAttribute:value:range:"), _Font, resized, range);
  }

  /// <inheritdoc/>
  /// <remarks>The paragraph style at the selection's start: <c>firstLineHeadIndent</c> is the indent,
  /// <c>headIndent</c> minus it the hanging indent, and a negative <c>tailIndent</c> the right indent.</remarks>
  public (int Indent, int Hanging, int Right) GetSelectionIndents() {
    var storage = this.Storage;
    if (storage == 0 || _Paragraph == 0)
      return RtfSerializer.IndentsAt(this.GetRtf(), this.GetSelection().Start);

    var length = CocoaRuntime.SendInteger(storage, CocoaRuntime.sel_registerName("length"));
    if (length <= 0)
      return default;

    var selected = CocoaRuntime.SendRange(this.TextView, CocoaRuntime.sel_registerName("selectedRange"));
    var at = Math.Clamp(selected.Location, 0, length - 1);
    var style = CocoaRuntime.SendAttributeAt(storage, CocoaRuntime.sel_registerName("attribute:atIndex:effectiveRange:"), _Paragraph, at, 0);
    if (style == 0)
      return default;

    var first = CocoaRuntime.SendDouble(style, CocoaRuntime.sel_registerName("firstLineHeadIndent"));
    var head = CocoaRuntime.SendDouble(style, CocoaRuntime.sel_registerName("headIndent"));
    var tail = CocoaRuntime.SendDouble(style, CocoaRuntime.sel_registerName("tailIndent"));
    return ((int)Math.Round(first), (int)Math.Round(head - first), tail < 0 ? (int)Math.Round(-tail) : 0);
  }

  /// <inheritdoc/>
  /// <remarks>
  /// Paragraph by paragraph, a mutable copy of the paragraph's own style with the new indents, so its alignment and
  /// list survive: <c>firstLineHeadIndent</c> = indent, <c>headIndent</c> = indent + hanging, <c>tailIndent</c> = −right.
  /// </remarks>
  public void SetSelectionIndents(int? indent, int? hanging, int? right) {
    var storage = this.Storage;
    if (storage == 0 || _Paragraph == 0)
      return;

    var text = CocoaRuntime.SendPointer(storage, CocoaRuntime.sel_registerName("string"));
    if (text == 0)
      return;

    var paragraphRange = CocoaRuntime.sel_registerName("paragraphRangeForRange:");
    var selected = CocoaRuntime.SendRange(this.TextView, CocoaRuntime.sel_registerName("selectedRange"));
    var range = CocoaRuntime.SendRange(text, paragraphRange, selected);
    var end = range.Location + range.Length;
    for (var location = range.Location; location < end;) {
      var paragraph = CocoaRuntime.SendRange(text, paragraphRange, new CocoaRuntime.NSRange { Location = location, Length = 0 });
      if (paragraph.Length <= 0)
        break;

      var existing = CocoaRuntime.SendAttributeAt(storage, CocoaRuntime.sel_registerName("attribute:atIndex:effectiveRange:"), _Paragraph, paragraph.Location, 0);
      var style = existing != 0 ? CocoaRuntime.SendPointer(existing, CocoaRuntime.sel_registerName("mutableCopy")) : NewParagraphStyle();
      if (style == 0)
        break;

      var oldFirst = CocoaRuntime.SendDouble(style, CocoaRuntime.sel_registerName("firstLineHeadIndent"));
      var oldHanging = CocoaRuntime.SendDouble(style, CocoaRuntime.sel_registerName("headIndent")) - oldFirst;
      var first = indent is { } i ? i : oldFirst;
      var hang = hanging is { } h ? h : oldHanging;
      CocoaRuntime.SendVoid(style, CocoaRuntime.sel_registerName("setFirstLineHeadIndent:"), first);
      CocoaRuntime.SendVoid(style, CocoaRuntime.sel_registerName("setHeadIndent:"), Math.Max(0, first + hang));
      if (right is { } r)
        CocoaRuntime.SendVoid(style, CocoaRuntime.sel_registerName("setTailIndent:"), (double)-r);

      CocoaRuntime.SendAttribute(storage, CocoaRuntime.sel_registerName("addAttribute:value:range:"), _Paragraph, style, paragraph);
      CocoaRuntime.SendVoid(style, CocoaRuntime.sel_registerName("release"));
      location = paragraph.Location + paragraph.Length;
    }
  }

  /// <summary>A fresh <c>NSMutableParagraphStyle</c> the caller owns, or 0 without AppKit.</summary>
  private static nint NewParagraphStyle() {
    var allocated = CocoaRuntime.Allocate("NSMutableParagraphStyle");
    return allocated == 0 ? 0 : CocoaRuntime.SendPointer(allocated, CocoaRuntime.sel_registerName("init"));
  }

  /// <inheritdoc/>
  /// <remarks>The <c>tabStops</c> of the paragraph style at the selection's start, their <c>location</c> in points,
  /// which AppKit lays out as pixels.</remarks>
  public int[] GetSelectionTabs() {
    var storage = this.Storage;
    if (storage == 0 || _Paragraph == 0)
      return RtfSerializer.TabsAt(this.GetRtf(), this.GetSelection().Start);

    var length = CocoaRuntime.SendInteger(storage, CocoaRuntime.sel_registerName("length"));
    if (length <= 0)
      return [];

    var selected = CocoaRuntime.SendRange(this.TextView, CocoaRuntime.sel_registerName("selectedRange"));
    var style = CocoaRuntime.SendAttributeAt(storage, CocoaRuntime.sel_registerName("attribute:atIndex:effectiveRange:"), _Paragraph, Math.Clamp(selected.Location, 0, length - 1), 0);
    var stops = style == 0 ? 0 : CocoaRuntime.SendPointer(style, CocoaRuntime.sel_registerName("tabStops"));
    var count = stops == 0 ? 0 : (int)CocoaRuntime.SendInteger(stops, CocoaRuntime.sel_registerName("count"));
    var tabs = new int[count];
    for (var t = 0; t < count; ++t) {
      var stop = CocoaRuntime.SendIndex(stops, CocoaRuntime.sel_registerName("objectAtIndex:"), t);
      tabs[t] = (int)Math.Round(CocoaRuntime.SendDouble(stop, CocoaRuntime.sel_registerName("location")));
    }

    return tabs;
  }

  /// <inheritdoc/>
  /// <remarks>
  /// Paragraph by paragraph, a mutable copy of the paragraph's own style whose <c>tabStops</c> become left
  /// <c>NSTextTab</c>s at the positions, as with the indents.
  /// </remarks>
  public unsafe void SetSelectionTabs(int[] tabs) {
    var storage = this.Storage;
    var text = storage == 0 ? 0 : CocoaRuntime.SendPointer(storage, CocoaRuntime.sel_registerName("string"));
    if (text == 0 || _Paragraph == 0)
      return;

    var stops = stackalloc nint[Math.Max(1, tabs.Length)];
    var made = 0;
    foreach (var position in tabs) {
      var allocated = CocoaRuntime.Allocate("NSTextTab");
      var stop = allocated == 0 ? 0 : CocoaRuntime.SendPointer(allocated, CocoaRuntime.sel_registerName("initWithType:location:"), 0, (double)position); // NSLeftTabStopType
      if (stop != 0)
        stops[made++] = stop;
    }

    var array = CocoaRuntime.SendPointer(CocoaRuntime.objc_getClass("NSArray"), CocoaRuntime.sel_registerName("arrayWithObjects:count:"), (nint)stops, made);
    for (var t = 0; t < made; ++t)
      CocoaRuntime.SendVoid(stops[t], CocoaRuntime.sel_registerName("release"));
    if (array == 0)
      return;

    var paragraphRange = CocoaRuntime.sel_registerName("paragraphRangeForRange:");
    var selected = CocoaRuntime.SendRange(this.TextView, CocoaRuntime.sel_registerName("selectedRange"));
    var range = CocoaRuntime.SendRange(text, paragraphRange, selected);
    var end = range.Location + range.Length;
    for (var location = range.Location; location < end;) {
      var paragraph = CocoaRuntime.SendRange(text, paragraphRange, new CocoaRuntime.NSRange { Location = location, Length = 0 });
      if (paragraph.Length <= 0)
        break;

      var existing = CocoaRuntime.SendAttributeAt(storage, CocoaRuntime.sel_registerName("attribute:atIndex:effectiveRange:"), _Paragraph, paragraph.Location, 0);
      var style = existing != 0 ? CocoaRuntime.SendPointer(existing, CocoaRuntime.sel_registerName("mutableCopy")) : NewParagraphStyle();
      if (style == 0)
        break;

      CocoaRuntime.SendVoid(style, CocoaRuntime.sel_registerName("setTabStops:"), array);
      CocoaRuntime.SendAttribute(storage, CocoaRuntime.sel_registerName("addAttribute:value:range:"), _Paragraph, style, paragraph);
      CocoaRuntime.SendVoid(style, CocoaRuntime.sel_registerName("release"));
      location = paragraph.Location + paragraph.Length;
    }
  }

  /// <inheritdoc/>
  /// <remarks>
  /// Widened to whole paragraphs first, because a paragraph style is one per paragraph however few of
  /// its characters are selected — applying it to the selection alone would leave AppKit deciding
  /// which of two conflicting styles the paragraph has.
  /// </remarks>
  public void SetSelectionAlignment(ContentAlignment alignment) {
    if (this.Paragraph() is not var (storage, range, style))
      return;

    CocoaRuntime.SendVoid(style, CocoaRuntime.sel_registerName("setAlignment:"), CocoaRuntime.TextAlignment(alignment));
    CocoaRuntime.SendAttribute(storage, CocoaRuntime.sel_registerName("addAttribute:value:range:"), _Paragraph, style, range);
    CocoaRuntime.SendVoid(style, CocoaRuntime.sel_registerName("release"));
  }

  /// <inheritdoc/>
  /// <remarks>
  /// A disc list on the paragraph plus the indent it hangs from. AppKit draws the marker from the
  /// text list; the indents are what guarantee the wrapped lines line up under the first one rather
  /// than under the bullet.
  /// </remarks>
  public void SetSelectionBullet(bool bullet) {
    if (this.Paragraph() is not var (storage, range, style))
      return;

    var indent = 18.0 + _bulletIndent;
    CocoaRuntime.SendVoid(style, CocoaRuntime.sel_registerName("setHeadIndent:"), bullet ? indent : 0.0);
    CocoaRuntime.SendVoid(style, CocoaRuntime.sel_registerName("setFirstLineHeadIndent:"), bullet ? indent : 0.0);

    var lists = bullet ? DiscList() : CocoaRuntime.SendToClass("NSArray", "array");
    if (lists != 0)
      CocoaRuntime.SendVoid(style, CocoaRuntime.sel_registerName("setTextLists:"), lists);

    CocoaRuntime.SendAttribute(storage, CocoaRuntime.sel_registerName("addAttribute:value:range:"), _Paragraph, style, range);
    CocoaRuntime.SendVoid(style, CocoaRuntime.sel_registerName("release"));
  }

  /// <summary>A one-element array holding a disc-marker <c>NSTextList</c>, or zero.</summary>
  private static nint DiscList() {
    var allocated = CocoaRuntime.Allocate("NSTextList");
    if (allocated == 0)
      return 0;

    var format = CocoaRuntime.NSString("{disc}");
    var list = format == 0
        ? 0
        : CocoaRuntime.SendPointer(allocated, CocoaRuntime.sel_registerName("initWithMarkerFormat:options:"), format, 0);

    if (format != 0)
      CocoaNative.CFRelease(format);

    var arrays = CocoaRuntime.objc_getClass("NSArray");
    return list == 0 || arrays == 0
        ? 0
        : CocoaRuntime.SendPointer(arrays, CocoaRuntime.sel_registerName("arrayWithObject:"), list);
  }

  /// <summary>
  /// The paragraphs the selection touches, with a fresh mutable style for the caller to fill in. The
  /// style is owned by the caller and released once applied.
  /// </summary>
  private (nint Storage, CocoaRuntime.NSRange Range, nint Style)? Paragraph() {
    var storage = this.Storage;
    if (storage == 0 || _Paragraph == 0)
      return null;

    var selected = CocoaRuntime.SendRange(this.TextView, CocoaRuntime.sel_registerName("selectedRange"));
    var text = CocoaRuntime.SendPointer(storage, CocoaRuntime.sel_registerName("string"));
    if (text == 0)
      return null;

    var range = CocoaRuntime.SendRange(text, CocoaRuntime.sel_registerName("paragraphRangeForRange:"), selected);
    if (range.Length <= 0)
      return null;

    var allocated = CocoaRuntime.Allocate("NSMutableParagraphStyle");
    var style = allocated == 0 ? 0 : CocoaRuntime.SendPointer(allocated, CocoaRuntime.sel_registerName("init"));
    return style == 0 ? null : (storage, range, style);
  }

  /// <inheritdoc/>
  /// <remarks>
  /// Two calls, because the switch alone would only half serve the property. AppKit's automatic
  /// detection runs as text is typed, so a document that was set rather than typed — which is every
  /// document a program builds — would carry no links at all and the click would have nothing to
  /// report. <c>checkTextInDocument:</c> is the same checker run over what is already there, which is
  /// what Windows Forms means by <c>DetectUrls</c>.
  /// </remarks>
  public void SetDetectUrls(bool detectUrls) {
    if (this.TextView == 0)
      return;

    CocoaRuntime.SendVoid(this.TextView, CocoaRuntime.sel_registerName("setAutomaticLinkDetectionEnabled:"), detectUrls);

    var check = CocoaRuntime.sel_registerName("checkTextInDocument:");
    if (detectUrls && CocoaRuntime.SendBool(this.TextView, CocoaRuntime.sel_registerName("respondsToSelector:"), check))
      CocoaRuntime.SendVoid(this.TextView, check, 0);
  }

  /// <inheritdoc/>
  /// <remarks>
  /// <para>
  /// Through the scroll view rather than the text view. <c>scaleUnitSquareToSize:</c> is the obvious
  /// call and the wrong one: it multiplies whatever scale the view already carries, so an absolute
  /// factor would have to be divided by an accumulated one that nothing can read back reliably, and
  /// the error compounds with every call. A scroll view's magnification is absolute — it is what the
  /// pinch gesture sets — so setting it twice to the same number is setting it once.
  /// </para>
  /// <para>
  /// The limits are widened because AppKit's defaults stop at a quarter and four times, and a
  /// caller asking for more would silently get less. This is the same thing <c>EM_SETZOOM</c> does
  /// on Windows: the rendering scales, the document does not change.
  /// </para>
  /// </remarks>
  public void SetZoom(float factor) {
    // The scroll view is the peer's own handle; a box that is not multiline has none, and a rich
    // text box always is.
    if (!this.IsMultiline || this.Handle == 0 || factor <= 0)
      return;

    CocoaRuntime.SendVoid(this.Handle, CocoaRuntime.sel_registerName("setAllowsMagnification:"), true);
    CocoaRuntime.SendVoid(this.Handle, CocoaRuntime.sel_registerName("setMinMagnification:"), 0.05);
    CocoaRuntime.SendVoid(this.Handle, CocoaRuntime.sel_registerName("setMaxMagnification:"), 20.0);
    CocoaRuntime.SendVoid(this.Handle, CocoaRuntime.sel_registerName("setMagnification:"), (double)factor);
  }
}
