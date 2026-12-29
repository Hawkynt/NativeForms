using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>
/// A wrapped text of the composed task dialog, in one font, whose <c>&lt;a href="…"&gt;…&lt;/a&gt;</c> runs are
/// links when the page enables them. The words are placed once per layout, so painting allocates nothing.
/// </summary>
internal sealed class TaskDialogTextBlock : OwnerDrawnControl {
  /// <summary>A word, the link it belongs to, and whether it follows the previous word without a space.</summary>
  internal readonly record struct Word(string Text, string? Href, bool Glued);

  private readonly Font _font;
  private readonly List<Word> _words = [];
  private readonly List<Rectangle> _placed = [];
  private int _hotWord = -1;

  internal TaskDialogTextBlock(string source, Font font, bool enableLinks) {
    this.Source = source;
    _font = font;
    Parse(source, enableLinks, _words);
  }

  /// <summary>The text as the page gave it, anchors included.</summary>
  internal string Source { get; }

  /// <summary>The text as it shows, without the anchors.</summary>
  internal string DisplayText {
    get {
      var builder = new System.Text.StringBuilder();
      foreach (var (text, _, glued) in _words)
        if (text == "\n")
          builder.Append('\n');
        else {
          if (builder.Length > 0 && builder[^1] != '\n' && !glued)
            builder.Append(' ');
          builder.Append(text);
        }

      return builder.ToString();
    }
  }

  /// <summary>The hrefs of the links, in order.</summary>
  internal IEnumerable<string> Links {
    get {
      string? last = null;
      foreach (var (_, href, _) in _words)
        if (href is not null && !ReferenceEquals(href, last)) {
          last = href;
          yield return href;
        }
    }
  }

  /// <summary>Raised when a link is clicked.</summary>
  internal event EventHandler<TaskDialogLinkClickedEventArgs>? LinkClicked;

  /// <summary>Clicks the link with <paramref name="href"/>, as the mouse would. Intended for tests.</summary>
  internal void ClickLink(string href) => this.LinkClicked?.Invoke(this, new(href));

  /// <summary>The width of the widest explicit line, unwrapped.</summary>
  internal int NaturalWidth(IPlatformBackend backend) {
    var space = SpaceWidth(backend, _font);
    int widest = 0, line = 0;
    var first = true;
    foreach (var (text, _, glued) in _words) {
      if (text == "\n") {
        widest = Math.Max(widest, line);
        line = 0;
        first = true;
        continue;
      }

      line += (first || glued ? 0 : space) + backend.MeasureText(text, _font).Width;
      first = false;
    }

    return Math.Max(widest, line);
  }

  /// <summary>Places the words within <paramref name="width"/> and returns the height they take.</summary>
  internal int Arrange(IPlatformBackend backend, int width) {
    _placed.Clear();
    var space = SpaceWidth(backend, _font);
    var lineHeight = backend.MeasureText("Ag", _font).Height;
    int x = 0, y = 0;
    foreach (var (text, _, glued) in _words) {
      if (text == "\n") {
        _placed.Add(Rectangle.Empty);
        x = 0;
        y += lineHeight;
        continue;
      }

      var size = backend.MeasureText(text, _font);
      var start = x == 0 ? 0 : x + (glued ? 0 : space);
      if (x > 0 && start + size.Width > width) {
        y += lineHeight;
        start = 0;
      }

      _placed.Add(new(start, y, size.Width, lineHeight));
      x = start + size.Width;
    }

    return _words.Count == 0 ? 0 : y + lineHeight;
  }

  protected override void OnPaint(PaintEventArgs e) {
    var g = e.Graphics;
    var theme = this.Theme;
    g.FillRectangle(this.BackColor, new(0, 0, this.Width, this.Height));
    var rtl = this.IsRightToLeft;
    for (var i = 0; i < _words.Count && i < _placed.Count; ++i) {
      var (text, href, _) = _words[i];
      if (text == "\n")
        continue;

      var rect = _placed[i];
      if (rtl)
        rect = RtlLayout.Mirror(rect, this.Width);

      var color = href is null ? this.ForeColor : theme.Accent;
      g.DrawText(text, _font, color, rect, ContentAlignment.TopLeft);
      if (href is not null && (i == _hotWord || theme.IsHighContrast))
        g.DrawLine(color, rect.Left, rect.Bottom - 2, rect.Right, rect.Bottom - 2);
    }
  }

  protected override void OnMouseMove(MouseEventArgs e) {
    var hot = this.WordAt(e.Location);
    if (hot >= 0 && _words[hot].Href is null)
      hot = -1;

    if (hot == _hotWord)
      return;

    _hotWord = hot;
    this.Cursor = hot >= 0 ? Cursors.Hand : Cursors.Arrow;
    this.Invalidate();
  }

  protected override void OnMouseLeave(EventArgs e) {
    if (_hotWord < 0)
      return;

    _hotWord = -1;
    this.Cursor = Cursors.Arrow;
    this.Invalidate();
  }

  protected override void OnMouseUp(MouseEventArgs e) {
    if (e.Button != MouseButtons.Left || this.WordAt(e.Location) is not (>= 0 and var index) || _words[index].Href is not { } href)
      return;

    this.LinkClicked?.Invoke(this, new(href));
  }

  private int WordAt(Point point) {
    for (var i = 0; i < _placed.Count; ++i) {
      var rect = this.IsRightToLeft ? RtlLayout.Mirror(_placed[i], this.Width) : _placed[i];
      if (rect.Contains(point))
        return i;
    }

    return -1;
  }

  private static int SpaceWidth(IPlatformBackend backend, Font font)
      => Math.Max(1, backend.MeasureText("x x", font).Width - (2 * backend.MeasureText("x", font).Width));

  /// <summary>
  /// Splits <paramref name="source"/> into words and line breaks; with <paramref name="enableLinks"/>, the
  /// words inside <c>&lt;a href="…"&gt;…&lt;/a&gt;</c> carry the href (one string per link) and the tags go.
  /// </summary>
  internal static void Parse(string source, bool enableLinks, List<Word> words) {
    var text = source.Replace("\r\n", "\n");
    var i = 0;
    var spaced = true;
    while (i < text.Length) {
      if (enableLinks && TryReadAnchor(text, i, out var href, out var inner, out var end)) {
        AddWords(inner, href, words, ref spaced);
        i = end;
        continue;
      }

      var next = enableLinks ? text.IndexOf("<a", i, StringComparison.OrdinalIgnoreCase) : -1;
      if (next == i)
        next = text.IndexOf("<a", i + 1, StringComparison.OrdinalIgnoreCase);

      var stop = next < 0 ? text.Length : next;
      AddWords(text[i..stop], null, words, ref spaced);
      i = stop;
    }
  }

  /// <summary>Adds the words of one run; <paramref name="spaced"/> carries whether whitespace came last across runs.</summary>
  private static void AddWords(string text, string? href, List<Word> words, ref bool spaced) {
    var start = -1;
    for (var i = 0; i < text.Length; ++i) {
      var c = text[i];
      if (c is ' ' or '\t' or '\n') {
        if (start >= 0)
          words.Add(new(text[start..i], href, !spaced && words.Count > 0));

        start = -1;
        spaced = true;
        if (c == '\n')
          words.Add(new("\n", null, false));

        continue;
      }

      if (start < 0)
        start = i;
    }

    if (start >= 0) {
      words.Add(new(text[start..], href, !spaced && words.Count > 0));
      spaced = false;
    }
  }

  /// <summary>Reads <c>&lt;a href="x"&gt;inner&lt;/a&gt;</c> at <paramref name="index"/>, as Win32's task dialog accepts it.</summary>
  private static bool TryReadAnchor(string text, int index, out string href, out string inner, out int end) {
    href = inner = string.Empty;
    end = index;
    if (!text.AsSpan(index).StartsWith("<a", StringComparison.OrdinalIgnoreCase) || index + 2 >= text.Length || text[index + 2] is not (' ' or '>'))
      return false;

    var close = text.IndexOf('>', index);
    var endTag = close < 0 ? -1 : text.IndexOf("</a>", close, StringComparison.OrdinalIgnoreCase);
    if (endTag < 0)
      return false;

    var attributes = text[(index + 2)..close];
    var at = attributes.IndexOf("href=", StringComparison.OrdinalIgnoreCase);
    if (at >= 0) {
      var value = attributes[(at + 5)..].Trim();
      if (value.Length > 0 && value[0] is '"' or '\'') {
        var quote = value[0];
        var last = value.IndexOf(quote, 1);
        href = last < 0 ? value[1..] : value[1..last];
      } else {
        var stop = value.IndexOf(' ');
        href = stop < 0 ? value : value[..stop];
      }
    }

    inner = text[(close + 1)..endTag];
    end = endTag + 4;
    return true;
  }
}

/// <summary>The composed task dialog's "See details" toggle: a round chevron button and its caption.</summary>
internal sealed class TaskDialogDisclosure : OwnerDrawnControl {
  protected override bool IsInputChar(char charCode) => false;

  private const int _Glyph = 18;
  private const int _GlyphGap = 6;
  private readonly string _expandedText;
  private readonly string _collapsedText;
  private bool _hot;

  internal TaskDialogDisclosure(string expandedText, string collapsedText) {
    _expandedText = expandedText;
    _collapsedText = collapsedText;
  }

  /// <summary>Whether the expanded information shows.</summary>
  internal bool Expanded {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Invalidate();
      this.ExpandedChanged?.Invoke(this, EventArgs.Empty);
    }
  }

  internal event EventHandler? ExpandedChanged;

  /// <summary>The caption it shows now: the page's, or the toolkit's (<see cref="Strings.TaskDialogShowDetails"/>).</summary>
  internal string Caption => this.Expanded
      ? _expandedText.Length > 0 ? _expandedText : Strings.TaskDialogHideDetails
      : _collapsedText.Length > 0 ? _collapsedText : Strings.TaskDialogShowDetails;

  protected override bool Focusable => true;

  private protected override AccessibleRole DefaultAccessibleRole => AccessibleRole.PushButton;

  internal Size Measure(IPlatformBackend backend, Font font) {
    var expanded = backend.MeasureText(TaskDialogForm.StripMnemonic(_expandedText.Length > 0 ? _expandedText : Strings.TaskDialogHideDetails), font);
    var collapsed = backend.MeasureText(TaskDialogForm.StripMnemonic(_collapsedText.Length > 0 ? _collapsedText : Strings.TaskDialogShowDetails), font);
    var scale = backend.GetDpiScale();
    var glyph = (int)Math.Round(_Glyph * scale);
    return new(glyph + (int)Math.Round(_GlyphGap * scale) + Math.Max(expanded.Width, collapsed.Width) + 4, Math.Max(glyph, expanded.Height) + 4);
  }

  protected override void OnClick(EventArgs e) {
    this.Expanded = !this.Expanded;
    base.OnClick(e);
  }

  protected override void OnMouseUp(MouseEventArgs e) {
    if (e.Button == MouseButtons.Left && HitTest.ClientContains(this, e.Location))
      this.OnClick(EventArgs.Empty);
  }

  protected override void OnMouseMove(MouseEventArgs e) {
    if (_hot)
      return;

    _hot = true;
    this.Invalidate();
  }

  protected override void OnMouseLeave(EventArgs e) {
    _hot = false;
    this.Invalidate();
  }

  protected override void OnKeyUp(KeyEventArgs e) {
    if (e.KeyCode is not (Keys.Space or Keys.Enter))
      return;

    this.OnClick(EventArgs.Empty);
    e.Handled = true;
  }

  protected override void OnPaint(PaintEventArgs e) {
    var g = e.Graphics;
    var theme = this.Theme;
    g.FillRectangle(this.BackColor, new(0, 0, this.Width, this.Height));
    var side = Math.Min(this.Height - 4, (int)Math.Round(_Glyph * (this.Height / 22.0)));
    side = Math.Max(10, Math.Min(side, this.Height));
    var disc = new Rectangle(2, (this.Height - side) / 2, side, side);
    var text = new Rectangle(disc.Right + 6, 0, Math.Max(0, this.Width - disc.Right - 6), this.Height);
    if (this.IsRightToLeft) {
      disc = RtlLayout.Mirror(disc, this.Width);
      text = RtlLayout.Mirror(text, this.Width);
    }

    if (_hot)
      g.FillEllipse(theme.SelectionBackground, disc);
    g.DrawEllipse(theme.Border, disc);

    // A chevron pointing down to open, up to close.
    var cx = disc.X + (disc.Width / 2);
    var cy = disc.Y + (disc.Height / 2);
    var arm = Math.Max(2, disc.Width / 5);
    var dy = this.Expanded ? -arm / 2 : arm / 2;
    var color = this.Enabled ? theme.ControlText : theme.DisabledText;
    g.DrawLine(color, cx - arm, cy - dy, cx, cy + dy, 2);
    g.DrawLine(color, cx, cy + dy, cx + arm, cy - dy, 2);

    g.DrawText(TaskDialogForm.StripMnemonic(this.Caption), this.Font, color, text, this.IsRightToLeft ? ContentAlignment.MiddleRight : ContentAlignment.MiddleLeft);
    if (this.Focused && this.ShowFocusCues)
      GlyphRenderer.DrawFocusRing(g, theme, new(0, 0, this.Width - 1, this.Height - 1));
  }
}

/// <summary>A command link of the composed task dialog: an arrow, a caption and an optional note under it.</summary>
internal sealed class TaskDialogCommandLink : OwnerDrawnControl {
  protected override bool IsInputChar(char charCode) => false;

  private const int _Pad = 8;
  private const int _Glyph = 16;
  private readonly string _caption;
  private readonly string? _description;
  private Font _captionFont;
  private Font _descriptionFont;
  private bool _fontsReady;
  private int _captionHeight;
  private readonly List<string> _lines = [];
  private int _lineHeight;
  private int _pad = _Pad;
  private int _glyph = _Glyph;
  private bool _hot;
  private bool _pressed;

  internal TaskDialogCommandLink(string caption, string? description, bool shield) {
    _caption = TaskDialogForm.StripMnemonic(caption);
    _description = string.IsNullOrEmpty(description) ? null : description;
    this.Shield = shield;
    this.Text = caption;
  }

  /// <summary>Whether a shield takes the arrow's place.</summary>
  internal bool Shield {
    get => field;
    set {
      field = value;
      this.Invalidate();
    }
  }

  internal string? Description => _description;

  protected override bool Focusable => true;

  private protected override AccessibleRole DefaultAccessibleRole => AccessibleRole.PushButton;

  internal int NaturalWidth(IPlatformBackend backend, double scale) {
    this.EnsureFonts(backend);
    var width = backend.MeasureText(_caption, _captionFont).Width;
    if (_description is not null)
      foreach (var line in _description.Replace("\r\n", "\n").Split('\n'))
        width = Math.Max(width, backend.MeasureText(line, _descriptionFont).Width);

    return width + (int)Math.Round(((3 * _Pad) + _Glyph) * scale);
  }

  /// <summary>Wraps the note within <paramref name="width"/> and returns the height the link takes.</summary>
  internal int Arrange(IPlatformBackend backend, int width, double scale) {
    this.EnsureFonts(backend);
    var pad = _pad = (int)Math.Round(_Pad * scale);
    _glyph = (int)Math.Round(_Glyph * scale);
    var textWidth = Math.Max(1, width - (3 * pad) - _glyph);
    _captionHeight = backend.MeasureText("Ag", _captionFont).Height;
    _lineHeight = backend.MeasureText("Ag", _descriptionFont).Height;
    _lines.Clear();
    if (_description is not null)
      _lines.AddRange(TextWrapper.Wrap(_description, textWidth, line => backend.MeasureText(line, _descriptionFont).Width));

    return (2 * pad) + _captionHeight + (_lines.Count * _lineHeight);
  }

  private void EnsureFonts(IPlatformBackend backend) {
    if (_fontsReady)
      return;

    _fontsReady = true;
    var font = Application.ThemeFor(backend).DefaultFont;
    _captionFont = new Font(font.Family, font.SizeInPoints * 1.15f, FontStyle.Regular);
    _descriptionFont = font;
  }

  protected override void OnMouseMove(MouseEventArgs e) {
    if (_hot)
      return;

    _hot = true;
    this.Invalidate();
  }

  protected override void OnMouseLeave(EventArgs e) {
    _hot = _pressed = false;
    this.Invalidate();
  }

  protected override void OnMouseDown(MouseEventArgs e) {
    if (e.Button != MouseButtons.Left)
      return;

    _pressed = true;
    this.Invalidate();
  }

  protected override void OnMouseUp(MouseEventArgs e) {
    var click = _pressed && e.Button == MouseButtons.Left && HitTest.ClientContains(this, e.Location);
    _pressed = false;
    this.Invalidate();
    if (click)
      this.OnClick(EventArgs.Empty);
  }

  protected override void OnKeyUp(KeyEventArgs e) {
    if (e.KeyCode is not (Keys.Space or Keys.Enter))
      return;

    this.OnClick(EventArgs.Empty);
    e.Handled = true;
  }

  protected override void OnPaint(PaintEventArgs e) {
    var g = e.Graphics;
    var theme = this.Theme;
    var bounds = new Rectangle(0, 0, this.Width, this.Height);
    g.FillRectangle(this.BackColor, bounds);
    var frame = new Rectangle(0, 0, this.Width - 1, this.Height - 1);
    var radius = Math.Max(2, theme.ButtonCornerRadius);
    if (this.Enabled && (_hot || _pressed)) {
      g.FillRoundedRectangle(_pressed ? theme.SelectionBackground : theme.ControlBackground, frame, radius);
      g.DrawRoundedRectangle(theme.Border, frame, radius);
    }

    var pad = _pad;
    var glyph = _glyph;
    var rtl = this.IsRightToLeft;
    var glyphRect = new Rectangle(pad, pad + Math.Max(0, (_captionHeight - glyph) / 2), glyph, glyph);
    if (rtl)
      glyphRect = RtlLayout.Mirror(glyphRect, this.Width);

    var accent = this.Enabled ? theme.Accent : theme.DisabledText;
    if (this.Shield)
      TaskDialogIconGlyph.PaintShield(g, glyphRect, Color.FromArgb(0xFF, 0x1F, 0x5F, 0xA8), null, this.Font);
    else {
      // An arrow pointing at the action (away from the text's start in right-to-left).
      var cy = glyphRect.Y + (glyph / 2);
      var (tail, head) = rtl ? (glyphRect.Right - 2, glyphRect.X + 2) : (glyphRect.X + 2, glyphRect.Right - 2);
      var back = rtl ? glyph / 3 : -glyph / 3;
      g.DrawLine(accent, tail, cy, head, cy, 2);
      g.DrawLine(accent, head, cy, head + back, cy - (glyph / 3), 2);
      g.DrawLine(accent, head, cy, head + back, cy + (glyph / 3), 2);
    }

    var textX = (2 * pad) + glyph;
    var textWidth = Math.Max(0, this.Width - textX - pad);
    var alignment = rtl ? ContentAlignment.TopRight : ContentAlignment.TopLeft;
    var captionRect = new Rectangle(textX, pad, textWidth, _captionHeight);
    if (rtl)
      captionRect = RtlLayout.Mirror(captionRect, this.Width);

    if (_fontsReady)
      g.DrawText(_caption, _captionFont, this.Enabled ? theme.ControlText : theme.DisabledText, captionRect, alignment);

    if (_fontsReady)
      for (var i = 0; i < _lines.Count; ++i) {
        var line = new Rectangle(textX, pad + _captionHeight + (i * _lineHeight), textWidth, _lineHeight);
        if (rtl)
          line = RtlLayout.Mirror(line, this.Width);

        g.DrawText(_lines[i], _descriptionFont, this.Enabled ? theme.ControlText : theme.DisabledText, line, alignment);
      }

    if (this.Focused && this.ShowFocusCues)
      GlyphRenderer.DrawFocusRing(g, theme, new(2, 2, Math.Max(0, this.Width - 5), Math.Max(0, this.Height - 5)), Math.Max(0, radius - 2));
  }
}

/// <summary>A themed task dialog icon: the severity discs of the message box, and the shields.</summary>
internal sealed class TaskDialogIconGlyph(TaskDialogStandardIcon icon) : OwnerDrawnControl {
  internal TaskDialogStandardIcon Icon => icon;

  protected override void OnPaint(PaintEventArgs e) {
    var g = e.Graphics;
    var side = Math.Min(this.Width, this.Height);
    var box = new Rectangle((this.Width - side) / 2, (this.Height - side) / 2, side, side);
    switch (icon) {
      case TaskDialogStandardIcon.Information:
        Disc(g, box, Color.FromArgb(0xFF, 0x2A, 0x7A, 0xD4), "i", this.Theme.DefaultFont);
        break;
      case TaskDialogStandardIcon.Warning:
        Disc(g, box, Color.FromArgb(0xFF, 0xE8, 0xA0, 0x0B), "!", this.Theme.DefaultFont);
        break;
      case TaskDialogStandardIcon.Error:
        Disc(g, box, Color.FromArgb(0xFF, 0xD1, 0x34, 0x38), "×", this.Theme.DefaultFont);
        break;
      case TaskDialogStandardIcon.ShieldWarningYellowBar:
        PaintShield(g, box, Color.FromArgb(0xFF, 0xE8, 0xA0, 0x0B), "!", this.Theme.DefaultFont);
        break;
      case TaskDialogStandardIcon.ShieldErrorRedBar:
        PaintShield(g, box, Color.FromArgb(0xFF, 0xD1, 0x34, 0x38), "×", this.Theme.DefaultFont);
        break;
      case TaskDialogStandardIcon.ShieldSuccessGreenBar:
        PaintShield(g, box, Color.FromArgb(0xFF, 0x2E, 0x9D, 0x40), "✓", this.Theme.DefaultFont);
        break;
      default:
        PaintShield(g, box, Color.FromArgb(0xFF, 0x2A, 0x7A, 0xD4), null, this.Theme.DefaultFont);
        break;
    }
  }

  private static void Disc(IGraphics g, Rectangle box, Color fill, string symbol, Font font) {
    g.FillEllipse(fill, box);
    g.DrawText(symbol, font, Color.White, box, ContentAlignment.MiddleCenter);
  }

  /// <summary>A shield outline filled with <paramref name="fill"/>, carrying <paramref name="symbol"/> when given.</summary>
  internal static void PaintShield(IGraphics g, Rectangle box, Color fill, string? symbol, Font font) {
    var w = box.Width;
    var h = box.Height;
    Span<Point> points = [
      new(box.X + (w / 2), box.Y),
      new(box.Right - 1, box.Y + (h / 6)),
      new(box.Right - 1, box.Y + (h / 2)),
      new(box.X + (w / 2), box.Bottom - 1),
      new(box.X, box.Y + (h / 2)),
      new(box.X, box.Y + (h / 6)),
    ];
    g.FillPolygon(fill, points);
    if (symbol is not null)
      g.DrawText(symbol, font, Color.White, box, ContentAlignment.MiddleCenter);
  }
}

/// <summary>The line above the composed task dialog's footnote.</summary>
internal sealed class TaskDialogSeparator : OwnerDrawnControl {
  protected override void OnPaint(PaintEventArgs e) => e.Graphics.FillRectangle(this.Theme.Border, new(0, 0, this.Width, this.Height));
}
