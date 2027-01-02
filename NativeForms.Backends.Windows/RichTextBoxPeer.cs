using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Text;

namespace Hawkynt.NativeForms.Backends.Windows;

/// <summary>
/// The Win32 peer for a rich text box — a native <c>RICHEDIT50W</c> child window from msftedit.dll
/// (loaded once, on first use). It rides on the plain <see cref="TextBoxPeer"/> for the text-box
/// surface and adds selection formatting via <c>EM_SETCHARFORMAT</c>/<c>EM_SETPARAFORMAT</c>, RTF
/// via the control's native <c>EM_STREAMIN</c>/<c>EM_STREAMOUT</c>, zoom via <c>EM_SETZOOM</c> and
/// auto-detected links via <c>EM_AUTOURLDETECT</c> + <c>EN_LINK</c> through the parent's
/// <c>WM_NOTIFY</c> routing — the structured sibling of the <c>WM_COMMAND</c> path.
/// </summary>
/// <remarks>
/// Rich edits stay silent unless asked: <c>EM_SETEVENTMASK</c> arms <c>EN_CHANGE</c> (which plain
/// EDITs send for free) and <c>EN_LINK</c> on every fresh HWND. The stream callbacks are
/// <see cref="UnmanagedCallersOnlyAttribute"/> statics; the managed buffer travels through the
/// <c>EDITSTREAM</c> cookie as a <see cref="GCHandle"/> — the sanctioned static-recovery pattern,
/// no marshalled delegates.
/// </remarks>
internal sealed unsafe partial class RichTextBoxPeer : TextBoxPeer, IRichTextBoxPeer {
  private static int _msfteditLoaded;

  private bool _detectUrls;
  private float _zoom = 1f;
  private string? _rtf;
  private bool _autoWordSelection;
  private bool _showSelectionMargin;
  private bool _enableAutoDragDrop = true;
  private int _bulletIndent;
  private int _rightMargin;

  /// <summary>Whether the core is writing the content, which protected text does not refuse.</summary>
  private bool _writing;

  /// <inheritdoc/>
  public event EventHandler<LinkClickedEventArgs>? LinkClicked;

  /// <inheritdoc/>
  public event EventHandler? Protected;

  /// <inheritdoc/>
  public event EventHandler? SelectionChanged;

  /// <inheritdoc/>
  public event EventHandler? HScroll;

  /// <inheritdoc/>
  public event EventHandler? VScroll;

  /// <inheritdoc/>
  public event EventHandler<Rectangle>? ContentsResized;

  /// <inheritdoc/>
  /// <remarks>Forced bars stay on screen disabled (<c>ES_DISABLENOSCROLL</c>); the selection bar and OLE drag
  /// and drop are creation styles as well.</remarks>
  private protected override uint ExtraEditStyle
      => (this.ScrollBarsForced ? NativeMethods.ES_DISABLENOSCROLL : 0)
         | (_showSelectionMargin ? NativeMethods.ES_SELECTIONBAR : 0)
         | (_enableAutoDragDrop ? 0 : NativeMethods.ES_NOOLEDRAGDROP);

  /// <inheritdoc/>
  public void SetAutoWordSelection(bool enabled) {
    _autoWordSelection = enabled;
    this.SetOption(NativeMethods.ECO_AUTOWORDSELECTION, enabled);
  }

  /// <inheritdoc/>
  public void SetShowSelectionMargin(bool show) {
    _showSelectionMargin = show;
    this.SetOption(NativeMethods.ECO_SELECTIONBAR, show);
  }

  /// <inheritdoc/>
  public void SetEnableAutoDragDrop(bool enabled) {
    if (_enableAutoDragDrop == enabled)
      return;

    _enableAutoDragDrop = enabled;
    this.Rebuild();
  }

  /// <inheritdoc/>
  public void SetBulletIndent(int pixels) => _bulletIndent = pixels;

  /// <inheritdoc/>
  public void SetLanguageOptions(int options) {
    if (Handle != 0)
      NativeMethods.SendMessageW(Handle, NativeMethods.EM_SETLANGOPTIONS, 0, options);
  }

  /// <inheritdoc/>
  public int? GetLanguageOptions() => Handle == 0 ? null : (int)NativeMethods.SendMessageW(Handle, NativeMethods.EM_GETLANGOPTIONS, 0, 0);

  /// <inheritdoc/>
  public bool CanRedo => Handle != 0 && NativeMethods.SendMessageW(Handle, NativeMethods.EM_CANREDO, 0, 0) != 0;

  /// <inheritdoc/>
  public void Redo() {
    if (Handle != 0)
      NativeMethods.SendMessageW(Handle, NativeMethods.EM_REDO, 0, 0);
  }

  /// <inheritdoc/>
  public int UndoActionId => Handle == 0 ? 0 : (int)NativeMethods.SendMessageW(Handle, NativeMethods.EM_GETUNDONAME, 0, 0);

  /// <inheritdoc/>
  public int RedoActionId => Handle == 0 ? 0 : (int)NativeMethods.SendMessageW(Handle, NativeMethods.EM_GETREDONAME, 0, 0);

  /// <inheritdoc/>
  public void SetRightMargin(int pixels) {
    _rightMargin = pixels;
    this.ApplyTargetDevice();
  }

  /// <inheritdoc/>
  public void SetSelectionProtected(bool protect) {
    if (Handle == 0)
      return;

    var format = new NativeMethods.CHARFORMAT2W {
      cbSize = (uint)sizeof(NativeMethods.CHARFORMAT2W),
      dwMask = NativeMethods.CFM_PROTECTED,
      dwEffects = protect ? NativeMethods.CFE_PROTECTED : 0,
    };
    NativeMethods.SendMessageW(Handle, NativeMethods.EM_SETCHARFORMAT, NativeMethods.SCF_SELECTION, (nint)(&format));
  }

  /// <inheritdoc/>
  public override void SetText(string text) {
    _writing = true;
    try {
      base.SetText(text);
    } finally {
      _writing = false;
    }
  }

  /// <summary>Turns one <c>ECO_*</c> option on or off on the live window.</summary>
  private void SetOption(uint option, bool on) {
    if (Handle != 0)
      NativeMethods.SendMessageW(Handle, NativeMethods.EM_SETOPTIONS, on ? NativeMethods.ECOOP_OR : NativeMethods.ECOOP_AND, on ? (nint)option : (nint)~option);
  }

  /// <summary>
  /// Where the lines wrap: nowhere without word wrap, at the right margin when one is set (in twips of the
  /// window's own resolution, as <c>EM_SETTARGETDEVICE</c> measures it), otherwise at the window's edge.
  /// </summary>
  private void ApplyTargetDevice() {
    if (Handle == 0)
      return;

    if (!this.WordWrap) {
      NativeMethods.SendMessageW(Handle, NativeMethods.EM_SETTARGETDEVICE, 0, 1);
      return;
    }

    if (_rightMargin <= 0) {
      NativeMethods.SendMessageW(Handle, NativeMethods.EM_SETTARGETDEVICE, 0, 0);
      return;
    }

    var dc = NativeMethods.GetDC(Handle);
    try {
      var dpi = dc == 0 ? 96 : Math.Max(1, NativeMethods.GetDeviceCaps(dc, NativeMethods.LOGPIXELSX));
      NativeMethods.SendMessageW(Handle, NativeMethods.EM_SETTARGETDEVICE, dc, _rightMargin * 1440 / dpi);
    } finally {
      if (dc != 0)
        NativeMethods.ReleaseDC(Handle, dc);
    }
  }

  /// <summary>Pixels as twips of the window's resolution.</summary>
  private int Twips(int pixels) => pixels * 1440 / this.Dpi();

  /// <summary>Twips as pixels of the window's resolution, rounded to the nearest.</summary>
  private int Pixels(int twips) => (int)Math.Round(twips * this.Dpi() / 1440.0, MidpointRounding.AwayFromZero);

  /// <summary>The window's horizontal resolution, in dots per inch.</summary>
  private int Dpi() {
    var dc = NativeMethods.GetDC(Handle);
    var dpi = dc == 0 ? 96 : Math.Max(1, NativeMethods.GetDeviceCaps(dc, NativeMethods.LOGPIXELSX));
    if (dc != 0)
      NativeMethods.ReleaseDC(Handle, dc);

    return dpi;
  }

  /// <inheritdoc/>
  protected override string WindowClass => "RICHEDIT50W";

  /// <inheritdoc/>
  internal override void CreateChildHandle(nint parent, int controlId) {
    EnsureMsfteditLoaded();
    base.CreateChildHandle(parent, controlId);
    this.FlushRichState();
  }

  /// <inheritdoc/>
  public void SetSelectionStyle(FontStyle style, bool enabled) {
    if (Handle == 0)
      return;

    var mask = 0u;
    if ((style & FontStyle.Bold) != 0)
      mask |= NativeMethods.CFM_BOLD;
    if ((style & FontStyle.Italic) != 0)
      mask |= NativeMethods.CFM_ITALIC;
    if ((style & FontStyle.Underline) != 0)
      mask |= NativeMethods.CFM_UNDERLINE;
    if ((style & FontStyle.Strikeout) != 0)
      mask |= NativeMethods.CFM_STRIKEOUT;

    // The CFE_* effect bits share the CFM_* values for these four styles.
    var format = new NativeMethods.CHARFORMAT2W {
      cbSize = (uint)sizeof(NativeMethods.CHARFORMAT2W),
      dwMask = mask,
      dwEffects = enabled ? mask : 0,
    };
    NativeMethods.SendMessageW(Handle, NativeMethods.EM_SETCHARFORMAT, NativeMethods.SCF_SELECTION, (nint)(&format));
  }

  /// <inheritdoc/>
  public void SetSelectionColor(Color color) {
    if (Handle == 0)
      return;

    var format = new NativeMethods.CHARFORMAT2W {
      cbSize = (uint)sizeof(NativeMethods.CHARFORMAT2W),
      dwMask = NativeMethods.CFM_COLOR,
      dwEffects = color.IsEmpty ? NativeMethods.CFE_AUTOCOLOR : 0,
      crTextColor = (uint)(color.R | color.G << 8 | color.B << 16),
    };
    NativeMethods.SendMessageW(Handle, NativeMethods.EM_SETCHARFORMAT, NativeMethods.SCF_SELECTION, (nint)(&format));
  }

  /// <inheritdoc/>
  public void SetSelectionFontSize(float sizeInPoints) {
    if (Handle == 0)
      return;

    var format = new NativeMethods.CHARFORMAT2W {
      cbSize = (uint)sizeof(NativeMethods.CHARFORMAT2W),
      dwMask = NativeMethods.CFM_SIZE,
      yHeight = (int)MathF.Round(sizeInPoints * 20), // twips
    };
    NativeMethods.SendMessageW(Handle, NativeMethods.EM_SETCHARFORMAT, NativeMethods.SCF_SELECTION, (nint)(&format));
  }

  /// <inheritdoc/>
  /// <remarks><c>EM_GETCHARFORMAT</c> of the selection: an attribute the selected characters do not share is missing
  /// from <c>dwMask</c>. With several sizes the size reads 0, the box's own.</remarks>
  public RichCharFormat GetSelectionCharFormat() {
    if (Handle == 0)
      return RtfSerializer.CharFormatOf(this.GetRtf(), this.GetSelection().Start, this.GetSelection().Length);

    var format = new NativeMethods.CHARFORMAT2W { cbSize = (uint)sizeof(NativeMethods.CHARFORMAT2W) };
    NativeMethods.SendMessageW(Handle, NativeMethods.EM_GETCHARFORMAT, NativeMethods.SCF_SELECTION, (nint)(&format));
    var mask = format.dwMask;
    var common = mask & format.dwEffects;
    var style = FontStyle.Regular;
    if ((common & NativeMethods.CFM_BOLD) != 0)
      style |= FontStyle.Bold;
    if ((common & NativeMethods.CFM_ITALIC) != 0)
      style |= FontStyle.Italic;
    if ((common & NativeMethods.CFM_UNDERLINE) != 0)
      style |= FontStyle.Underline;
    if ((common & NativeMethods.CFM_STRIKEOUT) != 0)
      style |= FontStyle.Strikeout;

    var hasFace = (mask & NativeMethods.CFM_FACE) != 0;
    var hasBack = (mask & NativeMethods.CFM_BACKCOLOR) != 0;
    var back = !hasBack || (format.dwEffects & NativeMethods.CFE_AUTOBACKCOLOR) != 0
        ? Color.Empty
        : Color.FromArgb((int)(format.crBackColor & 0xFF), (int)(format.crBackColor >> 8 & 0xFF), (int)(format.crBackColor >> 16 & 0xFF));
    return new(
        style,
        (mask & NativeMethods.CFM_SIZE) != 0 ? format.yHeight / 20f : 0f,
        hasFace && format.szFaceName[0] != 0 ? new string(format.szFaceName) : null,
        !hasFace,
        back,
        !hasBack,
        (mask & NativeMethods.CFM_OFFSET) != 0 ? this.Pixels(format.yOffset) : 0);
  }

  /// <inheritdoc/>
  public void SetSelectionFont(string family, float sizeInPoints, FontStyle style) {
    if (Handle == 0)
      return;

    const uint styles = NativeMethods.CFM_BOLD | NativeMethods.CFM_ITALIC | NativeMethods.CFM_UNDERLINE | NativeMethods.CFM_STRIKEOUT;
    var format = new NativeMethods.CHARFORMAT2W {
      cbSize = (uint)sizeof(NativeMethods.CHARFORMAT2W),
      dwMask = (string.IsNullOrEmpty(family) ? 0 : NativeMethods.CFM_FACE) | (sizeInPoints > 0f ? NativeMethods.CFM_SIZE : 0) | styles,
      dwEffects = (uint)style & styles, // FontStyle's four flags are the CFE_* bits
      yHeight = (int)MathF.Round(sizeInPoints * 20),
    };
    var name = (family ?? string.Empty).AsSpan(0, Math.Min(family?.Length ?? 0, 31)); // LF_FACESIZE, terminator included
    for (var c = 0; c < name.Length; ++c)
      format.szFaceName[c] = name[c];

    NativeMethods.SendMessageW(Handle, NativeMethods.EM_SETCHARFORMAT, NativeMethods.SCF_SELECTION, (nint)(&format));
  }

  /// <inheritdoc/>
  public void SetSelectionBackColor(Color color) {
    if (Handle == 0)
      return;

    var format = new NativeMethods.CHARFORMAT2W {
      cbSize = (uint)sizeof(NativeMethods.CHARFORMAT2W),
      dwMask = NativeMethods.CFM_BACKCOLOR,
      dwEffects = color.IsEmpty ? NativeMethods.CFE_AUTOBACKCOLOR : 0,
      crBackColor = (uint)(color.R | color.G << 8 | color.B << 16),
    };
    NativeMethods.SendMessageW(Handle, NativeMethods.EM_SETCHARFORMAT, NativeMethods.SCF_SELECTION, (nint)(&format));
  }

  /// <inheritdoc/>
  public void SetSelectionCharOffset(int pixels) {
    if (Handle == 0)
      return;

    var format = new NativeMethods.CHARFORMAT2W {
      cbSize = (uint)sizeof(NativeMethods.CHARFORMAT2W),
      dwMask = NativeMethods.CFM_OFFSET,
      yOffset = this.Twips(pixels),
    };
    NativeMethods.SendMessageW(Handle, NativeMethods.EM_SETCHARFORMAT, NativeMethods.SCF_SELECTION, (nint)(&format));
  }

  /// <inheritdoc/>
  public void SetSelectionAlignment(ContentAlignment alignment) {
    if (Handle == 0)
      return;

    var format = new NativeMethods.PARAFORMAT2 {
      cbSize = (uint)sizeof(NativeMethods.PARAFORMAT2),
      dwMask = NativeMethods.PFM_ALIGNMENT,
      wAlignment = alignment switch {
        ContentAlignment.TopCenter or ContentAlignment.MiddleCenter or ContentAlignment.BottomCenter => NativeMethods.PFA_CENTER,
        ContentAlignment.TopRight or ContentAlignment.MiddleRight or ContentAlignment.BottomRight => NativeMethods.PFA_RIGHT,
        _ => NativeMethods.PFA_LEFT,
      },
    };
    NativeMethods.SendMessageW(Handle, NativeMethods.EM_SETPARAFORMAT, 0, (nint)(&format));
  }

  /// <inheritdoc/>
  /// <remarks><c>EM_GETPARAFORMAT</c> of the selection: <c>dxStartIndent</c>, <c>dxOffset</c> and <c>dxRightIndent</c>
  /// are exactly WinForms' three indents, in twips.</remarks>
  public (int Indent, int Hanging, int Right) GetSelectionIndents() {
    if (Handle == 0)
      return RtfSerializer.IndentsAt(this.GetRtf(), this.GetSelection().Start);

    var format = new NativeMethods.PARAFORMAT2 { cbSize = (uint)sizeof(NativeMethods.PARAFORMAT2) };
    NativeMethods.SendMessageW(Handle, NativeMethods.EM_GETPARAFORMAT, 0, (nint)(&format));
    return (this.Pixels(format.dxStartIndent), this.Pixels(format.dxOffset), this.Pixels(format.dxRightIndent));
  }

  /// <inheritdoc/>
  public void SetSelectionIndents(int? indent, int? hanging, int? right) {
    if (Handle == 0)
      return;

    var format = new NativeMethods.PARAFORMAT2 {
      cbSize = (uint)sizeof(NativeMethods.PARAFORMAT2),
      dwMask = (indent is null ? 0 : NativeMethods.PFM_STARTINDENT) | (hanging is null ? 0 : NativeMethods.PFM_OFFSET) | (right is null ? 0 : NativeMethods.PFM_RIGHTINDENT),
      dxStartIndent = indent is { } i ? this.Twips(i) : 0,
      dxOffset = hanging is { } h ? this.Twips(h) : 0,
      dxRightIndent = right is { } r ? this.Twips(r) : 0,
    };
    NativeMethods.SendMessageW(Handle, NativeMethods.EM_SETPARAFORMAT, 0, (nint)(&format));
  }

  /// <inheritdoc/>
  /// <remarks><c>EM_GETPARAFORMAT</c> of the selection: <c>rgxTabs</c> in twips, the kind and leader bits above the
  /// position masked off.</remarks>
  public int[] GetSelectionTabs() {
    if (Handle == 0)
      return RtfSerializer.TabsAt(this.GetRtf(), this.GetSelection().Start);

    var format = new NativeMethods.PARAFORMAT2 { cbSize = (uint)sizeof(NativeMethods.PARAFORMAT2) };
    NativeMethods.SendMessageW(Handle, NativeMethods.EM_GETPARAFORMAT, 0, (nint)(&format));
    if ((format.dwMask & NativeMethods.PFM_TABSTOPS) == 0 || format.cTabCount <= 0)
      return [];

    var tabs = new int[Math.Min((int)format.cTabCount, 32)];
    for (var t = 0; t < tabs.Length; ++t)
      tabs[t] = this.Pixels(format.rgxTabs[t] & 0x00FFFFFF);

    return tabs;
  }

  /// <inheritdoc/>
  public void SetSelectionTabs(int[] tabs) {
    if (Handle == 0)
      return;

    var format = new NativeMethods.PARAFORMAT2 {
      cbSize = (uint)sizeof(NativeMethods.PARAFORMAT2),
      dwMask = NativeMethods.PFM_TABSTOPS,
      cTabCount = (short)Math.Min(tabs.Length, 32),
    };
    for (var t = 0; t < format.cTabCount; ++t)
      format.rgxTabs[t] = this.Twips(tabs[t]);

    NativeMethods.SendMessageW(Handle, NativeMethods.EM_SETPARAFORMAT, 0, (nint)(&format));
  }

  /// <inheritdoc/>
  public void SetSelectionBullet(bool bullet) {
    if (Handle == 0)
      return;

    // The bullet indent is the gap from the bullet to the paragraph's text, which a rich edit keeps as the
    // indent of the lines after the first — the same field WinForms writes it into.
    var indent = bullet && _bulletIndent > 0;
    var format = new NativeMethods.PARAFORMAT2 {
      cbSize = (uint)sizeof(NativeMethods.PARAFORMAT2),
      dwMask = NativeMethods.PFM_NUMBERING | (indent ? NativeMethods.PFM_OFFSET : 0),
      wNumbering = bullet ? NativeMethods.PFN_BULLET : (ushort)0,
      dxOffset = indent ? this.Twips(_bulletIndent) : 0,
    };
    NativeMethods.SendMessageW(Handle, NativeMethods.EM_SETPARAFORMAT, 0, (nint)(&format));
  }

  /// <inheritdoc/>
  public void SetDetectUrls(bool detectUrls) {
    _detectUrls = detectUrls;
    if (Handle != 0)
      NativeMethods.SendMessageW(Handle, NativeMethods.EM_AUTOURLDETECT, detectUrls ? 1 : 0, 0);
  }

  /// <inheritdoc/>
  public void SetZoom(float factor) {
    _zoom = factor;
    if (Handle != 0)
      NativeMethods.SendMessageW(Handle, NativeMethods.EM_SETZOOM, (int)MathF.Round(factor * 1000), 1000);
  }

  /// <inheritdoc/>
  public string GetRtf() {
    if (Handle == 0)
      return _rtf ?? RtfSerializer.Write(RichDocument.FromPlainText(this.GetText()));

    return this.StreamOut(NativeMethods.SF_RTF);
  }

  /// <inheritdoc/>
  /// <remarks><c>EM_STREAMOUT</c> with <c>SFF_SELECTION</c>: the rich edit's own writer, fonts and all.</remarks>
  public string GetSelectedRtf() {
    if (Handle != 0)
      return this.StreamOut(NativeMethods.SF_RTF | NativeMethods.SFF_SELECTION);

    var (start, length) = this.GetSelection();
    return RtfSerializer.Slice(this.GetRtf(), start, length);
  }

  /// <inheritdoc/>
  /// <remarks>
  /// <c>EM_SETTEXTEX</c> with <c>ST_SELECTION</c>, for the reason <see cref="WriteRtf"/> gives: the rich edit's own
  /// reader pastes the document over the selection, undoably, and leaves the caret after it. Plain text goes in
  /// through <see cref="TextBoxPeer.ReplaceSelection"/>, so it is not read in the ANSI code page.
  /// </remarks>
  public void SetSelectedRtf(string rtf) {
    if (Handle == 0) {
      var (start, length) = this.GetSelection();
      this.SetRtf(RtfSerializer.Splice(this.GetRtf(), start, length, rtf, out var inserted));
      this.SetSelection(start + inserted, 0);
      return;
    }

    if (!RtfSerializer.IsRtf(rtf)) {
      this.ReplaceSelection(rtf);
      return;
    }

    var options = new NativeMethods.SETTEXTEX {
      flags = NativeMethods.ST_SELECTION | NativeMethods.ST_KEEPUNDO,
      codepage = NativeMethods.CP_ACP,
    };
    var payload = this.Payload(rtf);
    _writing = true;
    try {
      fixed (byte* text = payload)
        NativeMethods.SendMessageW(Handle, NativeMethods.EM_SETTEXTEX, (nint)(&options), (nint)text);
    } finally {
      _writing = false;
    }
  }

  /// <summary>Streams the document, or with <c>SFF_SELECTION</c> the selection, out of the live window in <paramref name="format"/>.</summary>
  private string StreamOut(nint format) {
    var buffer = new MemoryStream();
    var cookie = GCHandle.Alloc(buffer);
    try {
      var stream = new NativeMethods.EDITSTREAM {
        dwCookie = GCHandle.ToIntPtr(cookie),
        pfnCallback = StreamOutCallbackPointer,
      };
      NativeMethods.SendMessageW(Handle, NativeMethods.EM_STREAMOUT, format, (nint)(&stream));
    } finally {
      cookie.Free();
    }

    // Rich edit RTF is 7-bit ASCII with escapes; Latin-1 maps any stray high byte 1:1.
    return Encoding.Latin1.GetString(buffer.GetBuffer(), 0, (int)buffer.Length);
  }

  /// <inheritdoc/>
  public void SetRtf(string rtf) {
    _rtf = rtf;
    if (Handle == 0)
      return;

    _writing = true;
    try {
      this.WriteRtf(rtf);
    } finally {
      _writing = false;
    }
  }

  /// <inheritdoc/>
  /// <remarks><c>EM_EXLINEFROMCHAR</c>: the rich edit's 32-bit line lookup, lines as displayed.</remarks>
  public override int GetLineFromCharIndex(int index)
    => Handle == 0 ? base.GetLineFromCharIndex(index) : (int)NativeMethods.SendMessageW(Handle, NativeMethods.EM_EXLINEFROMCHAR, 0, this.ToNativeIndex(index));

  /// <inheritdoc/>
  /// <remarks>The rich edit's <c>EM_POSFROMCHAR</c>, which writes the position of any index up to the end of the text.</remarks>
  public override System.Drawing.Point? GetPositionFromCharIndex(int index) {
    if (Handle == 0)
      return null;

    var point = default(NativeMethods.POINT);
    NativeMethods.SendMessageW(Handle, NativeMethods.EM_POSFROMCHAR, (nint)(&point), this.ToNativeIndex(index));
    return new System.Drawing.Point(point.x, point.y);
  }

  /// <inheritdoc/>
  /// <remarks>The rich edit's <c>EM_CHARFROMPOS</c>, which reads a whole <see cref="NativeMethods.POINT"/> and answers in 32 bits.</remarks>
  public override int GetCharIndexFromPosition(System.Drawing.Point point) {
    if (Handle == 0)
      return -1;

    var native = new NativeMethods.POINT { x = point.X, y = point.Y };
    return this.ToCoreIndex((int)NativeMethods.SendMessageW(Handle, NativeMethods.EM_CHARFROMPOS, 0, (nint)(&native)));
  }

  /// <summary>The bytes the control reads: <paramref name="rtf"/> with the box's font as the default one, terminated.</summary>
  private byte[] Payload(string rtf) {
    var font = this.EffectiveFont;
    return Encoding.Latin1.GetBytes(RtfSerializer.WithDefaultFont(rtf, font.Family, font.SizeInPoints) + '\0');
  }

  /// <summary>Hands an RTF document to the live window.</summary>
  private void WriteRtf(string rtf) {
    // EM_SETTEXTEX rather than EM_STREAMIN. The stream faults on both wine and real Windows while
    // RichEdit invokes the callback — established by elimination: it faults with every subclass of
    // ours removed, and with a callback whose whole body is "return 1", so nothing of ours is on the
    // stack when it goes. EM_SETTEXTEX reaches the same parser by handing the payload over directly:
    // the control recognizes an RTF document by its opening and parses it, with no function pointer
    // for it to call.
    var options = new NativeMethods.SETTEXTEX {
      flags = NativeMethods.ST_DEFAULT,
      codepage = NativeMethods.CP_ACP,
    };

    // RTF is ASCII by construction — anything outside it is already escaped in the document — so the
    // ANSI code page round-trips it exactly, and the buffer needs the terminator the control reads to.
    var payload = this.Payload(rtf);
    fixed (byte* text = payload)
      NativeMethods.SendMessageW(Handle, NativeMethods.EM_SETTEXTEX, (nint)(&options), (nint)text);
  }

  /// <inheritdoc/>
  /// <remarks>
  /// <c>EN_PROTECTED</c> is answered: a nonzero result refuses the edit the user tried on protected text, and
  /// the core hears about it. The core's own writes go through, as WinForms lets the program change protected
  /// text.
  /// </remarks>
  internal override nint OnNotifyWithResult(int code, nint lParam) {
    switch (code) {
      case NativeMethods.EN_PROTECTED:
        // Formatting is the program's, and so is a protection being lifted: only an edit is refused.
        var attempt = ((NativeMethods.ENPROTECTED*)lParam)->msg;
        if (_writing || attempt is NativeMethods.EM_SETCHARFORMAT or NativeMethods.EM_SETPARAFORMAT)
          return 0;

        Protected?.Invoke(this, EventArgs.Empty);
        return 1;

      case NativeMethods.EN_SELCHANGE:
        SelectionChanged?.Invoke(this, EventArgs.Empty);
        return 0;

      case NativeMethods.EN_REQUESTRESIZE:
        var request = (NativeMethods.REQRESIZE*)lParam;
        ContentsResized?.Invoke(this, Rectangle.FromLTRB(request->rc.left, request->rc.top, request->rc.right, request->rc.bottom));
        return 0;
    }

    return base.OnNotifyWithResult(code, lParam);
  }

  /// <inheritdoc/>
  internal override void OnCommand(int notifyCode) {
    switch (notifyCode) {
      case NativeMethods.EN_HSCROLL:
        HScroll?.Invoke(this, EventArgs.Empty);
        return;

      case NativeMethods.EN_VSCROLL:
        VScroll?.Invoke(this, EventArgs.Empty);
        return;
    }

    base.OnCommand(notifyCode);
  }

  /// <inheritdoc/>
  internal override void OnNotify(int code, nint lParam) {
    if (code != NativeMethods.EN_LINK)
      return;

    var link = (NativeMethods.ENLINK*)lParam;
    if (link->msg != NativeMethods.WM_LBUTTONUP)
      return;

    var length = link->chrg.cpMax - link->chrg.cpMin;
    if (length <= 0)
      return;

    var buffer = new char[length + 1];
    fixed (char* text = buffer) {
      var range = new NativeMethods.TEXTRANGE { chrg = link->chrg, lpstrText = (nint)text };
      var copied = (int)NativeMethods.SendMessageW(Handle, NativeMethods.EM_GETTEXTRANGE, 0, (nint)(&range));
      // The range is the rich edit's, one character a paragraph mark; the core counts the same (see GetSelection).
      var start = CoreIndexOf(this.GetText(), link->chrg.cpMin);
      var end = CoreIndexOf(this.GetText(), link->chrg.cpMax);
      LinkClicked?.Invoke(this, new(new string(buffer, 0, Math.Clamp(copied, 0, length)), start, end - start));
    }
  }

  /// <summary>Pushes the rich-specific buffered state onto a freshly created HWND.</summary>
  private void FlushRichState() {
    if (Handle == 0)
      return;

    // Arm the notifications first: EN_CHANGE (rich edits are silent by default) and EN_LINK,
    // so the RTF streamed in below already reports its text change to the core.
    NativeMethods.SendMessageW(
        Handle,
        NativeMethods.EM_SETEVENTMASK,
        0,
        (nint)(NativeMethods.ENM_CHANGE | NativeMethods.ENM_LINK | NativeMethods.ENM_SCROLL | NativeMethods.ENM_SELCHANGE
               | NativeMethods.ENM_PROTECTED | NativeMethods.ENM_REQUESTRESIZE));
    NativeMethods.SendMessageW(Handle, NativeMethods.EM_AUTOURLDETECT, _detectUrls ? 1 : 0, 0);
    if (_autoWordSelection)
      this.SetOption(NativeMethods.ECO_AUTOWORDSELECTION, true);
    this.ApplyTargetDevice();
    if (_zoom != 1f)
      NativeMethods.SendMessageW(Handle, NativeMethods.EM_SETZOOM, (int)MathF.Round(_zoom * 1000), 1000);

    if (_rtf is not null)
      this.SetRtf(_rtf);
  }

  /// <summary>Loads msftedit.dll (which registers the <c>RICHEDIT50W</c> class) exactly once per process.</summary>
  private static void EnsureMsfteditLoaded() {
    if (Interlocked.CompareExchange(ref _msfteditLoaded, 1, 0) != 0)
      return;

    NativeMethods.LoadLibraryW("msftedit.dll");
  }

  /// <summary>The read cursor for <see cref="StreamInCallback"/>.</summary>
  private sealed partial class StreamInState(byte[] data) {
    /// <summary>The RTF bytes being fed to the control.</summary>
    public byte[] Data { get; } = data;

    /// <summary>How many bytes the control has consumed so far.</summary>
    public int Position;
  }

  /// <summary>
  /// The <c>EDITSTREAMCALLBACK</c> for <c>EM_STREAMOUT</c>: appends each chunk the control hands
  /// out to the <see cref="MemoryStream"/> recovered from the cookie.
  /// </summary>
  [UnmanagedCallersOnly]
  private static uint StreamOutCallback(nint cookie, nint buffer, int count, int* written) {
    if (GCHandle.FromIntPtr(cookie).Target is not MemoryStream output)
      return 1;

    output.Write(new ReadOnlySpan<byte>((void*)buffer, count));
    *written = count;
    return 0;
  }

  /// <summary>
  /// The <c>EDITSTREAMCALLBACK</c> for <c>EM_STREAMIN</c>: copies the next chunk of the buffered
  /// RTF (recovered from the cookie) into the control's buffer until the data runs out.
  /// </summary>
  [UnmanagedCallersOnly]
  private static uint StreamInCallback(nint cookie, nint buffer, int count, int* read) {
    if (GCHandle.FromIntPtr(cookie).Target is not StreamInState state)
      return 1;

    var remaining = state.Data.Length - state.Position;
    var chunk = Math.Min(count, remaining);
    state.Data.AsSpan(state.Position, chunk).CopyTo(new Span<byte>((void*)buffer, count));
    state.Position += chunk;
    *read = chunk;
    return 0;
  }
}
