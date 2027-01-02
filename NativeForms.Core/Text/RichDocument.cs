using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Text;

/// <summary>
/// A run of characters sharing one character format — the atom of the rich-text model. A default
/// <see cref="Color"/> (<see cref="Color.Empty"/>), a <see cref="FontSize"/> of 0 and a <see langword="null"/>
/// <see cref="FontFamily"/> mean "inherit the control's defaults", so plain text costs nothing to describe.
/// </summary>
public readonly struct RichTextRun(
    string text,
    FontStyle style = FontStyle.Regular,
    Color color = default,
    float fontSize = 0f,
    string? fontFamily = null,
    Color backColor = default,
    int offset = 0) {
  /// <summary>The run's characters (never a line break — paragraphs model those).</summary>
  public string Text { get; } = text ?? string.Empty;

  /// <summary>The style flags (bold/italic/underline/strikeout) of every character in the run.</summary>
  public FontStyle Style { get; } = style;

  /// <summary>The text color, or <see cref="Color.Empty"/> for the default.</summary>
  public Color Color { get; } = color;

  /// <summary>The size in points, or 0 for the default.</summary>
  public float FontSize { get; } = fontSize;

  /// <summary>The font family, or <see langword="null"/> for the control's own.</summary>
  public string? FontFamily { get; } = string.IsNullOrEmpty(fontFamily) ? null : fontFamily;

  /// <summary>The highlight behind the characters, or <see cref="Color.Empty"/> for none.</summary>
  public Color BackColor { get; } = backColor;

  /// <summary>How far, in pixels, the characters sit above the baseline; negative lowers them (WinForms'
  /// <c>SelectionCharOffset</c>; RTF <c>\up</c> and <c>\dn</c>).</summary>
  public int Offset { get; } = offset;

  /// <summary>Whether this run carries the same formatting as <paramref name="other"/>.</summary>
  public bool HasSameFormat(in RichTextRun other)
      => this.Style == other.Style
         && this.Color == other.Color
         && this.FontSize.Equals(other.FontSize)
         && string.Equals(this.FontFamily, other.FontFamily, StringComparison.Ordinal)
         && this.BackColor == other.BackColor
         && this.Offset == other.Offset;

  /// <summary>Other characters in this run's format.</summary>
  public RichTextRun WithText(string text) => new(text, this.Style, this.Color, this.FontSize, this.FontFamily, this.BackColor, this.Offset);
}

/// <summary>A paragraph: a sequence of formatted runs plus the per-paragraph properties.</summary>
public sealed class RichParagraph {
  /// <summary>The formatted runs the paragraph consists of, in order.</summary>
  public List<RichTextRun> Runs { get; } = [];

  /// <summary>
  /// The paragraph alignment. Only the horizontal component is meaningful (left/center/right);
  /// the vertical component is ignored, mirroring how the peers interpret it.
  /// </summary>
  public ContentAlignment Alignment { get; set; } = ContentAlignment.TopLeft;

  /// <summary>Whether the paragraph is a bulleted list item.</summary>
  public bool Bullet { get; set; }

  /// <summary>How far, in pixels, the paragraph's first line starts from the left edge (WinForms'
  /// <c>SelectionIndent</c>; RTF <c>\li</c> plus <c>\fi</c>).</summary>
  public int Indent { get; set; }

  /// <summary>How far, in pixels, the lines after the first start to the right of the first one (WinForms'
  /// <c>SelectionHangingIndent</c>; RTF <c>-\fi</c>).</summary>
  public int HangingIndent { get; set; }

  /// <summary>How far, in pixels, the lines end from the right edge (WinForms' <c>SelectionRightIndent</c>; RTF <c>\ri</c>).</summary>
  public int RightIndent { get; set; }

  /// <summary>The tab stops, in pixels from the left edge, in ascending order (WinForms' <c>SelectionTabs</c>; RTF
  /// <c>\tx</c>). Treated as immutable: change the paragraph's tab stops by assigning another array.</summary>
  public int[] Tabs { get; set; } = [];

  /// <summary>An empty paragraph with this one's alignment, bullet, indents and tab stops.</summary>
  public RichParagraph CopyFormat()
      => new() {
        Alignment = this.Alignment,
        Bullet = this.Bullet,
        Indent = this.Indent,
        HangingIndent = this.HangingIndent,
        RightIndent = this.RightIndent,
        Tabs = this.Tabs,
      };

  /// <summary>The paragraph's characters without formatting.</summary>
  public string ToPlainText() {
    var length = 0;
    for (var i = 0; i < this.Runs.Count; ++i)
      length += this.Runs[i].Text.Length;

    var result = new System.Text.StringBuilder(length);
    for (var i = 0; i < this.Runs.Count; ++i)
      result.Append(this.Runs[i].Text);

    return result.ToString();
  }
}

/// <summary>
/// The platform-neutral rich-text document: an ordered list of paragraphs of formatted runs. It is
/// the pivot every backend shares — the core RTF reader/writer serializes it, the headless peer
/// records it, and the GTK peer rebuilds its tag soup from it where the platform has no native RTF.
/// </summary>
public sealed class RichDocument {
  /// <summary>The document's paragraphs, in order. An empty document renders as empty text.</summary>
  public List<RichParagraph> Paragraphs { get; } = [];

  /// <summary>Builds an unformatted document from plain text, splitting paragraphs on line breaks.</summary>
  public static RichDocument FromPlainText(string text) {
    var document = new RichDocument();
    foreach (var line in (text ?? string.Empty).Replace("\r\n", "\n").Split('\n')) {
      var paragraph = new RichParagraph();
      if (line.Length != 0)
        paragraph.Runs.Add(new(line));

      document.Paragraphs.Add(paragraph);
    }

    return document;
  }

  /// <summary>The number of characters of <see cref="ToPlainText"/>: every paragraph break counts as one.</summary>
  public int Length {
    get {
      var length = Math.Max(0, this.Paragraphs.Count - 1);
      foreach (var paragraph in this.Paragraphs)
        foreach (var run in paragraph.Runs)
          length += run.Text.Length;

      return length;
    }
  }

  /// <summary>
  /// A copy of the characters <paramref name="start"/> to <paramref name="start"/> + <paramref name="length"/> of
  /// <see cref="ToPlainText"/>, with their formats and the properties of every paragraph they touch. The range is
  /// clamped to the document; an empty range is one empty paragraph.
  /// </summary>
  public RichDocument Slice(int start, int length) {
    var (from, to) = this.Clamp(start, length);
    var result = new RichDocument();
    if (this.Paragraphs.Count == 0) {
      result.Paragraphs.Add(new());
      return result;
    }

    var (first, firstOffset) = this.Locate(from);
    var (last, lastOffset) = this.Locate(to);
    for (var p = first; p <= last; ++p) {
      var source = this.Paragraphs[p];
      var copy = source.CopyFormat();
      CopyRuns(source, p == first ? firstOffset : 0, p == last ? lastOffset : int.MaxValue, copy);
      result.Paragraphs.Add(copy);
    }

    return result;
  }

  /// <summary>
  /// Replaces the characters <paramref name="start"/> to <paramref name="start"/> + <paramref name="length"/> of
  /// <see cref="ToPlainText"/> with <paramref name="fragment"/>, as a rich editor pastes: the fragment's first
  /// paragraph continues the paragraph the range starts in and its last one runs on into the rest of the paragraph
  /// the range ends in, which keeps its own properties. With several paragraphs the first one ends in the
  /// fragment's paragraph mark and takes the fragment's first paragraph's properties. Neighbouring runs of the same
  /// format merge.
  /// </summary>
  /// <returns>The number of characters inserted, the fragment's <see cref="Length"/>.</returns>
  public int Replace(int start, int length, RichDocument fragment) {
    ArgumentNullException.ThrowIfNull(fragment);
    if (ReferenceEquals(fragment, this))
      fragment = this.Slice(0, this.Length);
    if (this.Paragraphs.Count == 0)
      this.Paragraphs.Add(new());

    var (from, to) = this.Clamp(start, length);
    var (first, firstOffset) = this.Locate(from);
    var (last, lastOffset) = this.Locate(to);
    var head = this.Paragraphs[first];
    var tail = this.Paragraphs[last];
    List<RichParagraph> pieces = fragment.Paragraphs.Count == 0 ? [new()] : fragment.Paragraphs;

    var replacement = new List<RichParagraph>(pieces.Count);
    for (var i = 0; i < pieces.Count; ++i) {
      var piece = pieces[i];
      var paragraph = i == pieces.Count - 1
          ? tail.CopyFormat()
          : piece.CopyFormat();
      if (i == 0)
        CopyRuns(head, 0, firstOffset, paragraph);
      CopyRuns(piece, 0, int.MaxValue, paragraph);
      if (i == pieces.Count - 1)
        CopyRuns(tail, lastOffset, int.MaxValue, paragraph);
      replacement.Add(paragraph);
    }

    this.Paragraphs.RemoveRange(first, last - first + 1);
    this.Paragraphs.InsertRange(first, replacement);
    return fragment.Length;
  }

  /// <summary>
  /// Reformats the characters <paramref name="start"/> to <paramref name="start"/> + <paramref name="length"/> of
  /// <see cref="ToPlainText"/>: every run of the range, split at its ends, becomes what <paramref name="format"/> makes of
  /// it. The text and the paragraphs stay as they are.
  /// </summary>
  public void Format(int start, int length, Func<RichTextRun, RichTextRun> format) {
    ArgumentNullException.ThrowIfNull(format);
    var (from, to) = this.Clamp(start, length);
    if (from == to)
      return;

    var range = this.Slice(from, to - from);
    foreach (var paragraph in range.Paragraphs)
      for (var r = 0; r < paragraph.Runs.Count; ++r)
        paragraph.Runs[r] = format(paragraph.Runs[r]).WithText(paragraph.Runs[r].Text);

    this.Replace(from, to - from, range);
  }

  /// <summary>The range clamped to the document, as start and end offsets.</summary>
  private (int From, int To) Clamp(int start, int length) {
    var total = this.Length;
    var from = Math.Clamp(start, 0, total);
    return (from, from + Math.Clamp(length, 0, total - from));
  }

  /// <summary>
  /// The first and last paragraph a range touches — at least the one holding <paramref name="start"/>, as a paragraph
  /// format applies to the paragraph under the caret.
  /// </summary>
  public (int First, int Last) ParagraphsOf(int start, int length) {
    var total = this.Length;
    start = Math.Clamp(start, 0, total);
    var end = Math.Clamp(start + Math.Max(0, length), start, total);
    return (this.Locate(start).Paragraph, this.Locate(end).Paragraph);
  }

  /// <summary>The paragraph a document offset falls in and the offset within it; a break belongs to the paragraph it ends.</summary>
  private (int Paragraph, int Offset) Locate(int offset) {
    for (var p = 0; p < this.Paragraphs.Count; ++p) {
      var length = 0;
      foreach (var run in this.Paragraphs[p].Runs)
        length += run.Text.Length;

      if (offset <= length || p == this.Paragraphs.Count - 1)
        return (p, Math.Min(offset, length));

      offset -= length + 1;
    }

    return (0, 0);
  }

  /// <summary>Appends the characters <paramref name="from"/> to <paramref name="to"/> of <paramref name="source"/>'s
  /// runs to <paramref name="target"/>, merging a run into the last one when the formats agree.</summary>
  private static void CopyRuns(RichParagraph source, int from, int to, RichParagraph target) {
    var position = 0;
    foreach (var run in source.Runs) {
      var runStart = position;
      position += run.Text.Length;
      var a = Math.Max(from, runStart);
      var b = Math.Min(to, position);
      if (a >= b)
        continue;

      var text = run.Text.Substring(a - runStart, b - a);
      if (target.Runs.Count != 0 && target.Runs[^1] is var previous && previous.HasSameFormat(in run))
        target.Runs[^1] = previous.WithText(previous.Text + text);
      else
        target.Runs.Add(run.WithText(text));
    }
  }

  /// <summary>The document's characters without formatting, paragraphs joined by <c>'\n'</c>.</summary>
  public string ToPlainText() {
    var result = new System.Text.StringBuilder();
    for (var i = 0; i < this.Paragraphs.Count; ++i) {
      if (i != 0)
        result.Append('\n');

      result.Append(this.Paragraphs[i].ToPlainText());
    }

    return result.ToString();
  }
}
