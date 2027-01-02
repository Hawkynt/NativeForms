using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Text;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

/// <summary>
/// A rich-text editor: a <see cref="TextBox"/> (always multiline) whose selection can carry
/// character styles, color and size, whose paragraphs can be aligned and bulleted, and whose whole
/// document round-trips as RTF. Backed by the platform's rich editor (Win32 <c>RICHEDIT50W</c>, a
/// tagged <c>GtkTextView</c>), so editing, caret and clipboard behave natively.
/// </summary>
/// <remarks>
/// The <c>Selection…</c> properties are write-through commands: setting one formats whatever is
/// selected in the widget <em>right now</em>. Their getters return the last value written (or the
/// default), not the format under the caret — reading mixed-selection state back is not part of the
/// peer contract. For the same reason they only take effect while the control is realized; unlike
/// the buffered <see cref="TextBox"/> settings there is no meaningful "selection formatting" to
/// flush into a widget that does not exist yet. <see cref="Rtf"/> <em>is</em> buffered: assigned
/// before realization it is pushed into the fresh widget (after the plain <see cref="TextBox.Text"/>,
/// so the richer of the two wins).
/// </remarks>
[DesignerCategory("Text input")]
public partial class RichTextBox : TextBox {
  /// <summary>The Windows Forms default of 100×96.</summary>
  protected override Size DefaultSize => new(100, 96);

  private IRichTextBoxPeer? _peer;

  /// <summary>The RTF buffered for realization, or <see langword="null"/> when plain <see cref="TextBox.Text"/> rules.</summary>
  private string? _rtf;

  /// <summary>Creates the editor; a rich text box is always multiline.</summary>
  public RichTextBox() => this.Multiline = true;

  /// <summary>
  /// The Rich Edit language options: how the editor switches fonts and keyboards for the script being typed. The
  /// default is <see cref="RichTextBoxLanguageOptions.AutoFont"/> | <see cref="RichTextBoxLanguageOptions.DualFont"/>,
  /// as in WinForms. Win32 hands them to the rich edit (<c>EM_SETLANGOPTIONS</c>) and reads them back from it; GTK and
  /// Cocoa keep the value, since Pango and Core Text choose fallback fonts themselves.
  /// </summary>
  public RichTextBoxLanguageOptions LanguageOption {
    get => _peer?.GetLanguageOptions() is { } native ? (RichTextBoxLanguageOptions)native : _languageOption;
    set {
      if (this.LanguageOption == value)
        return;

      _languageOption = value;
      _peer?.SetLanguageOptions((int)value);
    }
  }

  private RichTextBoxLanguageOptions _languageOption = RichTextBoxLanguageOptions.AutoFont | RichTextBoxLanguageOptions.DualFont;

  /// <summary>
  /// Whether the editor's own formatting shortcuts work: Ctrl+L, Ctrl+E, Ctrl+R and Ctrl+J align the paragraph in the
  /// Win32 rich edit. Turned off, as in WinForms, those keys are swallowed before the editor or a
  /// <see cref="Control.KeyDown"/> handler sees them. GTK and Cocoa have no such shortcuts of their own.
  /// </summary>
  public bool RichTextShortcutsEnabled { get; set; } = true;

  /// <inheritdoc />
  private protected override bool IsDisabledFormattingShortcut(Keys keyData)
      => !this.RichTextShortcutsEnabled && keyData is (Keys.Control | Keys.L) or (Keys.Control | Keys.R) or (Keys.Control | Keys.E) or (Keys.Control | Keys.J);

  /// <summary>Raised when the user clicks an auto-detected link (see <see cref="DetectUrls"/>).</summary>
  public event EventHandler<LinkClickedEventArgs>? LinkClicked;

  /// <summary>Raised when the selection or the caret moved, by the user or by the program.</summary>
  public event EventHandler? SelectionChanged;

  /// <summary>Raised when the user scrolled the view sideways.</summary>
  public event EventHandler? HScroll;

  /// <summary>Raised when the user scrolled the view up or down.</summary>
  public event EventHandler? VScroll;

  /// <summary>Raised when the user tried to change text marked with <see cref="SelectionProtected"/>; the edit did not happen.</summary>
  public event EventHandler? Protected;

  /// <summary>Raised when the size the document needs changed: the text grew or shrank a line, or it re-wrapped.</summary>
  public event EventHandler<ContentsResizedEventArgs>? ContentsResized;

  /// <summary>Which scroll bars the editor shows; <see cref="RichTextBoxScrollBars.Both"/> (the default) shows each
  /// one while the document overflows that way, the <c>Forced</c> values keep it on screen.</summary>
  /// <exception cref="ArgumentOutOfRangeException">The value is not a defined <see cref="RichTextBoxScrollBars"/>.</exception>
  public new RichTextBoxScrollBars ScrollBars {
    get => _scrollBars;
    set {
      if (value is not (RichTextBoxScrollBars.None or RichTextBoxScrollBars.Horizontal or RichTextBoxScrollBars.Vertical or RichTextBoxScrollBars.Both
          or RichTextBoxScrollBars.ForcedHorizontal or RichTextBoxScrollBars.ForcedVertical or RichTextBoxScrollBars.ForcedBoth))
        throw new ArgumentOutOfRangeException(nameof(value), value, null);

      if (_scrollBars == value)
        return;

      _scrollBars = value;
      if (_peer is { } peer)
        this.PushScrollBars(peer);
    }
  }

  private RichTextBoxScrollBars _scrollBars = RichTextBoxScrollBars.Both;

  /// <inheritdoc/>
  private protected override void PushScrollBars(ITextBoxPeer peer)
      => peer.SetScrollBars((ScrollBars)((int)_scrollBars & 3), forced: ((int)_scrollBars & 16) != 0);

  /// <summary>Whether dragging a selection extends it by whole words, as WordPad does. Off by default. A Win32
  /// rich edit setting: the other platforms select by character while dragging and by word on a double-click.</summary>
  public bool AutoWordSelection {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      _peer?.SetAutoWordSelection(value);
    }
  }

  /// <summary>The gap, in pixels, between a bullet (see <see cref="SelectionBullet"/>) and the text of its
  /// paragraph; 0 (the default) is the platform's own.</summary>
  public int BulletIndent {
    get => field;
    set {
      value = Math.Max(0, value);
      if (field == value)
        return;

      field = value;
      _peer?.SetBulletIndent(value);
    }
  }

  /// <summary>Whether the selected text can be dragged to another place in the editor, or out of it, and text
  /// dropped into it. Off by default, as in WinForms; <see cref="Control.AllowDrop"/> still raises the drag events.</summary>
  public bool EnableAutoDragDrop {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      _peer?.SetEnableAutoDragDrop(value);
    }
  }

  /// <summary>Where lines wrap, in pixels from the left edge; 0 (the default) wraps at the right edge of the box.</summary>
  public int RightMargin {
    get => field;
    set {
      value = Math.Max(0, value);
      if (field == value)
        return;

      field = value;
      _peer?.SetRightMargin(value);
    }
  }

  /// <summary>Whether a strip along the left edge selects a whole line when clicked. Off by default.</summary>
  public bool ShowSelectionMargin {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      _peer?.SetShowSelectionMargin(value);
    }
  }

  /// <summary>Whether the current selection is protected: the user cannot change it, and trying to raises
  /// <see cref="Protected"/>. Writing marks the selection; programmatic changes to <see cref="TextBox.Text"/> are not refused.</summary>
  public bool SelectionProtected {
    get => field;
    set {
      field = value;
      _peer?.SetSelectionProtected(value);
    }
  }

  /// <summary>
  /// The content of the box. Assigning plain text discards any RTF buffered for realization —
  /// last writer wins.
  /// </summary>
  public override string Text {
    get => base.Text;
    set {
      _rtf = null;
      base.Text = value;
    }
  }

  /// <summary>Whether the current selection is bold. Writing formats the selection.</summary>
  public bool SelectionBold {
    get => field;
    set {
      field = value;
      _peer?.SetSelectionStyle(FontStyle.Bold, value);
    }
  }

  /// <summary>Whether the current selection is italic. Writing formats the selection.</summary>
  public bool SelectionItalic {
    get => field;
    set {
      field = value;
      _peer?.SetSelectionStyle(FontStyle.Italic, value);
    }
  }

  /// <summary>Whether the current selection is underlined. Writing formats the selection.</summary>
  public bool SelectionUnderline {
    get => field;
    set {
      field = value;
      _peer?.SetSelectionStyle(FontStyle.Underline, value);
    }
  }

  /// <summary>Whether the current selection is struck through. Writing formats the selection.</summary>
  public bool SelectionStrikeout {
    get => field;
    set {
      field = value;
      _peer?.SetSelectionStyle(FontStyle.Strikeout, value);
    }
  }

  /// <summary>The text color of the current selection; <see cref="Color.Empty"/> means the default.</summary>
  public Color SelectionColor {
    get => field;
    set {
      field = value;
      _peer?.SetSelectionColor(value);
    }
  }

  /// <summary>The font size, in points, of the current selection; 0 means the default.</summary>
  public float SelectionFontSize {
    get => field;
    set {
      field = value;
      _peer?.SetSelectionFontSize(value);
    }
  }

  /// <summary>
  /// The alignment of the paragraphs the current selection touches. Only the horizontal component
  /// (left/center/right) is meaningful.
  /// </summary>
  public ContentAlignment SelectionAlignment {
    get => field;
    set {
      field = value;
      _peer?.SetSelectionAlignment(value);
    }
  }

  /// <summary>Whether the paragraphs the current selection touches are bulleted list items.</summary>
  public bool SelectionBullet {
    get => field;
    set {
      field = value;
      _peer?.SetSelectionBullet(value);
    }
  }

  /// <summary>Whether URLs in the text are detected, rendered as links and raise <see cref="LinkClicked"/>.</summary>
  public bool DetectUrls {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      _peer?.SetDetectUrls(value);
    }
  } = true;

  /// <summary>The display scale of the text (1.0 = normal size); a pure view setting, not part of the document.</summary>
  public float ZoomFactor {
    get => field;
    set {
      if (field.Equals(value))
        return;

      field = value;
      _peer?.SetZoom(value);
    }
  } = 1f;

  /// <summary>
  /// The whole document as RTF (the NativeForms subset — see <see cref="RtfSerializer"/>).
  /// Before realization the getter serializes the buffered state; afterwards both directions go
  /// straight through the native widget.
  /// </summary>
  public string Rtf {
    get => _peer?.GetRtf() ?? _rtf ?? RtfSerializer.Write(RichDocument.FromPlainText(this.Text));
    set {
      value ??= string.Empty;
      if (_peer is not null) {
        // The widget parses it and reports the resulting plain text back like a user edit; a new document is
        // nothing to undo, as an assigned Text is not.
        _peer.SetRtf(value);
        this.TakePeerText(0); // a peer whose widget does not report a programmatic document (Cocoa) is read back
        this.ForgetUndo();
        return;
      }

      _rtf = value;
      base.Text = RtfSerializer.Parse(value).ToPlainText();
    }
  }

  /// <summary>
  /// The selection as RTF (the NativeForms subset, or the platform's own writer where it has one); an empty document
  /// when nothing is selected. Assigning replaces the selection with the document — or, where the value does not open
  /// like RTF (<c>{\rtf</c>), with the value as plain text — and leaves the caret after it; <see langword="null"/> or
  /// empty deletes the selection. Before realization both directions work on the buffered <see cref="Rtf"/>.
  /// </summary>
  /// <example>
  /// <code>
  /// log.Select(log.Text.Length, 0);
  /// log.SelectedRtf = @"{\rtf1\ansi{\colortbl ;\red200\green0\blue0;}\par{\b\cf1 error:} disk full}";
  /// </code>
  /// </example>
  public string SelectedRtf {
    get {
      if (_peer is { } peer)
        return peer.GetSelectedRtf();

      var (start, length) = this.BufferedSelection();
      return RtfSerializer.Slice(this.Rtf, start, length);
    }
    set {
      if (_peer is { } peer) {
        var editStart = this.SelectionStart;
        peer.SetSelectedRtf(value ?? string.Empty);
        this.TakePeerText(editStart);
        return;
      }

      var (start, length) = this.BufferedSelection();
      this.Rtf = RtfSerializer.Splice(this.Rtf, start, length, value, out var inserted);
      this.Select(start + inserted, 0);
    }
  }

  /// <summary>
  /// How far, in pixels, the first line of the paragraphs the selection touches starts from the left edge. Reading
  /// answers for the paragraph the selection starts in; the other lines follow at <see cref="SelectionHangingIndent"/>
  /// from it.
  /// </summary>
  /// <example>
  /// <code>
  /// editor.SelectionIndent += 20;   // the "increase indent" button
  /// </code>
  /// </example>
  public int SelectionIndent {
    get => this.SelectionIndents().Indent;
    set => this.SetSelectionIndents(value, null, null);
  }

  /// <summary>
  /// How much further to the right, in pixels, the lines after the first start in the paragraphs the selection
  /// touches; negative values start them to the left of the first line. Reading answers for the paragraph the
  /// selection starts in.
  /// </summary>
  public int SelectionHangingIndent {
    get => this.SelectionIndents().Hanging;
    set => this.SetSelectionIndents(null, value, null);
  }

  /// <summary>How far, in pixels, the lines of the paragraphs the selection touches end from the right edge.</summary>
  /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
  public int SelectionRightIndent {
    get => this.SelectionIndents().Right;
    set {
      ArgumentOutOfRangeException.ThrowIfNegative(value);
      this.SetSelectionIndents(null, null, value);
    }
  }

  /// <summary>The indents of the paragraph the selection starts in, from the widget or from the buffered document.</summary>
  private (int Indent, int Hanging, int Right) SelectionIndents()
      => _peer?.GetSelectionIndents() ?? RtfSerializer.IndentsAt(this.Rtf, this.BufferedSelection().Start);

  /// <summary>Sets indents on the paragraphs the selection touches, in the widget or in the buffered document.</summary>
  private void SetSelectionIndents(int? indent, int? hanging, int? right) {
    if (_peer is { } peer) {
      peer.SetSelectionIndents(indent, hanging, right);
      return;
    }

    var (start, length) = this.BufferedSelection();
    this.Rtf = RtfSerializer.WithIndents(this.Rtf, start, length, indent, hanging, right);
    this.Select(start, length);
  }

  /// <summary>
  /// The tab stops, in pixels from the left edge, of the paragraphs the selection touches. Reading answers for the
  /// paragraph the selection starts in, an empty array where it has none; writing <see langword="null"/> or an empty
  /// array clears them. The stops are kept in ascending order.
  /// </summary>
  /// <exception cref="ArgumentOutOfRangeException">The value has more than 32 stops.</exception>
  public int[] SelectionTabs {
    get => _peer?.GetSelectionTabs() ?? RtfSerializer.TabsAt(this.Rtf, this.BufferedSelection().Start);
    set {
      if (value is { Length: > MaxTabStops })
        throw new ArgumentOutOfRangeException(nameof(value), value.Length, "A paragraph holds at most 32 tab stops.");

      int[] tabs = value is null or [] ? [] : [.. value];
      Array.Sort(tabs);
      if (_peer is { } peer) {
        peer.SetSelectionTabs(tabs);
        return;
      }

      var (start, length) = this.BufferedSelection();
      this.Rtf = RtfSerializer.WithTabs(this.Rtf, start, length, tabs);
      this.Select(start, length);
    }
  }

  /// <summary>The most tab stops a paragraph holds, as the Win32 rich edit's <c>MAX_TAB_STOPS</c>.</summary>
  private const int MaxTabStops = 32;

  /// <summary>
  /// The font of the selection: its family and size, and the styles every selected character has. When the selection
  /// is set in several families or sizes it reports the first character's. An empty selection reads the character
  /// before the caret. Writing sets family, size and styles of the selection; an empty selection formats nothing.
  /// </summary>
  /// <example>
  /// <code>
  /// editor.SelectionFont = editor.SelectionFont.WithStyle(FontStyle.Bold);   // the "bold" button
  /// </code>
  /// </example>
  public Font SelectionFont {
    get {
      var format = this.SelectionCharFormat();
      var font = this.Font;
      return new Font(format.FontFamily ?? font.Family, format.FontSize > 0f ? format.FontSize : font.SizeInPoints, format.Style);
    }
    set => this.FormatSelection(
        peer => peer.SetSelectionFont(value.Family, value.SizeInPoints, value.Style),
        run => new(run.Text, value.Style, run.Color, value.SizeInPoints, value.Family, run.BackColor, run.Offset));
  }

  /// <summary>
  /// The highlight behind the selection: the box's <see cref="Control.BackColor"/> where it has none, and
  /// <see cref="Color.Empty"/> when the selection has more than one. Writing highlights the selection;
  /// <see cref="Color.Empty"/> removes the highlight.
  /// </summary>
  public Color SelectionBackColor {
    get {
      var format = this.SelectionCharFormat();
      return format.MixedBackColor ? Color.Empty : format.BackColor.IsEmpty ? this.BackColor : format.BackColor;
    }
    set => this.FormatSelection(
        peer => peer.SetSelectionBackColor(value),
        run => new(run.Text, run.Style, run.Color, run.FontSize, run.FontFamily, value, run.Offset));
  }

  /// <summary>
  /// How far, in pixels, the selection sits above the baseline; negative values lower it (superscript and subscript
  /// without shrinking the text). Reads 0 when the selection has more than one offset.
  /// </summary>
  /// <exception cref="ArgumentOutOfRangeException">The value is above 2000 or below -2000.</exception>
  public int SelectionCharOffset {
    get => this.SelectionCharFormat().Offset;
    set {
      ArgumentOutOfRangeException.ThrowIfGreaterThan(value, 2000);
      ArgumentOutOfRangeException.ThrowIfLessThan(value, -2000);
      this.FormatSelection(
          peer => peer.SetSelectionCharOffset(value),
          run => new(run.Text, run.Style, run.Color, run.FontSize, run.FontFamily, run.BackColor, value));
    }
  }

  /// <summary>The character format the selection shares, from the widget or from the buffered document.</summary>
  private RichCharFormat SelectionCharFormat() {
    if (_peer is { } peer)
      return peer.GetSelectionCharFormat();

    var (start, length) = this.BufferedSelection();
    return RtfSerializer.CharFormatOf(this.Rtf, start, length);
  }

  /// <summary>Formats the selection: through the widget once realized, otherwise in the buffered document.</summary>
  private void FormatSelection(Action<IRichTextBoxPeer> native, Func<RichTextRun, RichTextRun> buffered) {
    if (_peer is { } peer) {
      native(peer);
      return;
    }

    var (start, length) = this.BufferedSelection();
    if (length == 0)
      return;

    this.Rtf = RtfSerializer.WithCharFormat(this.Rtf, start, length, buffered);
    this.Select(start, length);
  }

  /// <summary>The buffered selection, clamped to the buffered text.</summary>
  private (int Start, int Length) BufferedSelection() {
    var text = this.Text.Length;
    var start = Math.Clamp(this.SelectionStart, 0, text);
    return (start, Math.Clamp(this.SelectionLength, 0, text - start));
  }

  /// <inheritdoc/>
  /// <remarks>A rich editor's caret can sit after the last character, so the end of the text has a position.</remarks>
  private protected override bool PlacesTextEnd => true;

  /// <summary>
  /// Whether <see cref="TextBox.Paste()"/> would put something in from the clipboard in <paramref name="format"/>: a text
  /// format (<see cref="DataFormats.Text"/>, <see cref="DataFormats.UnicodeText"/>, <see cref="DataFormats.Rtf"/>) while
  /// the clipboard holds text, and never while the box is <see cref="TextBox.ReadOnly"/>. The box pastes no pictures,
  /// files or objects, so their formats answer <see langword="false"/>.
  /// </summary>
  /// <example>
  /// <code>
  /// pasteButton.Enabled = editor.CanPaste(DataFormats.Text);
  /// </code>
  /// </example>
  public bool CanPaste(string format)
      => !this.ReadOnly
         && format is DataFormats.Text or DataFormats.UnicodeText or DataFormats.Rtf
         && this.ClipboardBackend?.GetClipboardText() is { Length: > 0 };

  private protected override IControlPeer CreatePeer(IPlatformBackend backend) => backend.CreateRichTextBox();

  private protected override void OnRealized(IControlPeer peer) {
    base.OnRealized(peer);
    if (peer is not IRichTextBoxPeer rich)
      return;

    _peer = rich;
    rich.LinkClicked += this.OnPeerLinkClicked;
    rich.SelectionChanged += this.OnPeerSelectionChanged;
    rich.HScroll += this.OnPeerHScroll;
    rich.VScroll += this.OnPeerVScroll;
    rich.Protected += this.OnPeerProtected;
    rich.ContentsResized += this.OnPeerContentsResized;
    rich.SetDetectUrls(this.DetectUrls);
    rich.SetEnableAutoDragDrop(this.EnableAutoDragDrop);
    if (this.AutoWordSelection)
      rich.SetAutoWordSelection(true);
    if (this.BulletIndent != 0)
      rich.SetBulletIndent(this.BulletIndent);
    if (this.RightMargin != 0)
      rich.SetRightMargin(this.RightMargin);
    if (this.ShowSelectionMargin)
      rich.SetShowSelectionMargin(true);
    if (this.ZoomFactor != 1f)
      rich.SetZoom(this.ZoomFactor);
    rich.SetLanguageOptions((int)_languageOption);

    if (_rtf is not null)
      rich.SetRtf(_rtf);
  }

  private protected override void OnUnrealized() {
    if (_peer is not null) {
      // The native widget is already gone here, so the peer answers from its buffers — the
      // last RTF pushed into it, or its buffered plain text. Keeping that beats flattening a
      // re-realized box to whatever plain text the core last saw.
      _rtf = _peer.GetRtf();
      _peer.LinkClicked -= this.OnPeerLinkClicked;
      _peer.SelectionChanged -= this.OnPeerSelectionChanged;
      _peer.HScroll -= this.OnPeerHScroll;
      _peer.VScroll -= this.OnPeerVScroll;
      _peer.Protected -= this.OnPeerProtected;
      _peer.ContentsResized -= this.OnPeerContentsResized;
      _peer = null;
    }

    base.OnUnrealized();
  }

  /// <summary>Raises <see cref="LinkClicked"/>.</summary>
  protected virtual void OnLinkClicked(LinkClickedEventArgs e) => LinkClicked?.Invoke(this, e);

  /// <summary>Raises <see cref="SelectionChanged"/>.</summary>
  protected virtual void OnSelectionChanged(EventArgs e) => SelectionChanged?.Invoke(this, e);

  /// <summary>Raises <see cref="HScroll"/>.</summary>
  protected virtual void OnHScroll(EventArgs e) => HScroll?.Invoke(this, e);

  /// <summary>Raises <see cref="VScroll"/>.</summary>
  protected virtual void OnVScroll(EventArgs e) => VScroll?.Invoke(this, e);

  /// <summary>Raises <see cref="Protected"/>.</summary>
  protected virtual void OnProtected(EventArgs e) => Protected?.Invoke(this, e);

  /// <summary>Raises <see cref="ContentsResized"/>.</summary>
  protected virtual void OnContentsResized(ContentsResizedEventArgs e) => ContentsResized?.Invoke(this, e);

  private void OnPeerSelectionChanged(object? sender, EventArgs e) => this.OnSelectionChanged(e);

  private void OnPeerHScroll(object? sender, EventArgs e) => this.OnHScroll(e);

  private void OnPeerVScroll(object? sender, EventArgs e) => this.OnVScroll(e);

  private void OnPeerProtected(object? sender, EventArgs e) => this.OnProtected(e);

  private void OnPeerContentsResized(object? sender, Rectangle bounds) => this.OnContentsResized(new(bounds));

  /// <summary>Translates the peer's link notification into the WinForms-shaped event.</summary>
  private void OnPeerLinkClicked(object? sender, LinkClickedEventArgs e) => this.OnLinkClicked(e);
}
