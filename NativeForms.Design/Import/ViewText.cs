using System.Drawing;
using System.Globalization;
using Hawkynt.NativeForms.Text;
using ContentAlignment = Hawkynt.NativeForms.Drawing.ContentAlignment;
using FontStyle = Hawkynt.NativeForms.Drawing.FontStyle;

namespace Hawkynt.NativeForms.Design;

/// <summary>
/// The text of an element with its formatting (#489): the inlines of a <c>TextBlock</c>, or the blocks of a <c>FlowDocument</c>,
/// as the toolkit's rich-text model has them. <c>docs/designer.md</c> has the rules.
/// </summary>
internal sealed class ViewText {
  /// <summary>A link, by the text elements it covers.</summary>
  internal readonly record struct Link(ViewElement Element, int Start, int Length);

  /// <summary>An entry for the report.</summary>
  internal readonly record struct Note(int Line, string Item, string Detail, MigrationOutcome Outcome);

  /// <summary>What a part of a text has from those around it.</summary>
  private readonly record struct Format(FontStyle Style = FontStyle.Regular, float Size = 0, string? Family = null, Color Fore = default, Color Back = default, ContentAlignment Alignment = ContentAlignment.TopLeft, int Left = 0, int Right = 0);

  /// <summary>How far a list moves its items in, and a bullet its text.</summary>
  private const int _listIndent = 24;
  private const int _bulletIndent = 16;

  /// <summary>The distance, in pixels, from which on a margin is an empty line.</summary>
  private const int _halfLine = 8;

  private readonly bool _isDocument;
  private readonly bool _isSpaced;
  private readonly int _width;
  private readonly List<ViewElement> _elements = [];
  private readonly List<ViewElement> _formatted = [];
  private readonly List<Link> _links = [];
  private readonly List<Note> _notes = [];

  /// <summary>The marker for the next paragraph: a number, or an empty text for a bullet.</summary>
  private string? _marker;

  /// <summary>The margin below the last block; <see langword="null"/> where WPF chooses it.</summary>
  private double? _below;

  private ViewText(bool isDocument, bool isSpaced, int width) => (_isDocument, _isSpaced, _width) = (isDocument, isSpaced, width);

  /// <summary>Reads the inlines of <paramref name="element"/>, which has the font and alignment of those that set none.</summary>
  internal static ViewText OfInlines(ViewElement element, IReadOnlyList<ViewElement> inlines) {
    var text = new ViewText(false, false, 0);
    var format = new Format(
      element.Get("FontWeight") == "Bold" ? FontStyle.Bold : FontStyle.Regular,
      element.Number("FontSize") is > 0 and <= 256 and var size ? size * 0.75f : 0,
      Alignment: AlignmentOf(element.Get("TextAlignment")) ?? ContentAlignment.TopLeft);
    format = format with { Style = Decorated(element, format.Style) };
    text.Start(format);
    text.Inlines(inlines, format, false);
    return text;
  }

  /// <summary>Reads a document.</summary>
  /// <param name="document">The <c>FlowDocument</c>.</param>
  /// <param name="isSpaced">Whether an empty line stands for the distance WPF keeps between paragraphs; not where the text is edited.</param>
  /// <param name="width">About the width there is, for the columns of a table.</param>
  internal static ViewText OfDocument(ViewElement document, bool isSpaced, int width) {
    var text = new ViewText(true, isSpaced, width);
    text._elements.Add(document);
    text.Blocks(document.Inner, text.Of(document, default));
    return text;
  }

  internal RichDocument Document { get; } = new();

  /// <summary>The elements the text is made of, for the report on their other members.</summary>
  internal IReadOnlyList<ViewElement> Elements => _elements;

  /// <summary>Those that change the format of what is around them.</summary>
  internal IReadOnlyList<ViewElement> Formatted => _formatted;

  internal IReadOnlyList<Link> Links => _links;
  internal IReadOnlyList<Note> Notes => _notes;

  internal string Plain => this.Document.ToPlainText();

  /// <summary>The one format all of its characters have; <see langword="null"/> when they differ.</summary>
  internal RichTextRun? Uniform {
    get {
      RichTextRun? first = null;
      foreach (var run in this.Document.Paragraphs.SelectMany(static p => p.Runs).Where(static r => !string.IsNullOrWhiteSpace(r.Text)))
        if (first is null)
          first = run;
        else if (!first.Value.HasSameFormat(run))
          return null;
      return first ?? new RichTextRun("");
    }
  }

  /// <summary>About the height it has in a box of a width.</summary>
  /// <param name="width">The width.</param>
  /// <param name="size">The size, in pixels, of a text that has none of its own.</param>
  /// <param name="wraps">Whether it breaks lines that do not fit.</param>
  internal int Height(int width, int size, bool wraps) {
    var height = 4.0;
    foreach (var paragraph in this.Document.Paragraphs) {
      var (length, line) = (0.0, paragraph.Runs.Count == 0 ? size : 0.0);
      foreach (var run in paragraph.Runs) {
        var pixels = run.FontSize > 0 ? run.FontSize / 0.75 : size;
        line = Math.Max(line, pixels);
        length += run.Text.Length * pixels * 0.55;
      }

      height += Math.Ceiling(line * 1.35) * (wraps ? Math.Max(1, Math.Ceiling(length / Math.Max(1, width))) : 1);
    }

    return (int)Math.Min(height, 32000);
  }

  private RichParagraph Start(Format format, int indent = 0) {
    var paragraph = new RichParagraph { Alignment = format.Alignment, Indent = Math.Max(0, format.Left + indent), HangingIndent = -Math.Min(indent, format.Left + indent), RightIndent = format.Right };
    if (_marker is { } marker) {
      var hanging = marker.Length == 0 ? _bulletIndent : _listIndent;
      (paragraph.Indent, paragraph.HangingIndent, paragraph.Bullet) = (Math.Max(0, format.Left - hanging), hanging, marker.Length == 0);
      if (marker.Length > 0)
        paragraph.Runs.Add(Run(marker + " ", format));

      _marker = null;
    }

    this.Document.Paragraphs.Add(paragraph);
    return paragraph;
  }

  private static RichTextRun Run(string text, Format format) => new(text, format.Style, format.Fore, format.Size, format.Family, format.Back);

  private void Append(string text, Format format) {
    var lines = text.ReplaceLineEndings("\n").Split('\n');
    for (var i = 0; i < lines.Length; ++i) {
      if (i > 0)
        this.Break();
      if (lines[i].Length > 0)
        this.Document.Paragraphs[^1].Runs.Add(Run(lines[i], format));
    }
  }

  /// <summary>A new line of the same paragraph: one that starts where its other lines do.</summary>
  private void Break() {
    var last = this.Document.Paragraphs[^1];
    this.Document.Paragraphs.Add(new() { Alignment = last.Alignment, Indent = last.Indent + last.HangingIndent, RightIndent = last.RightIndent });
  }

  private void Inlines(IReadOnlyList<ViewElement> inlines, Format around, bool isLinked) {
    // What stands beside the text in WPF comes after it here.
    var anchored = new List<ViewElement>();
    foreach (var inline in inlines)
      this.Inline(inline, around, isLinked, anchored);
    foreach (var block in anchored)
      this.Blocks(block.Inner, this.Of(block, around));
  }

  private void Inline(ViewElement inline, Format around, bool isLinked, List<ViewElement> anchored) {
    if (inline.Kind is "InlineUIContainer" or "BlockUIContainer") {
      this.Hosts(inline);
      return;
    }

    _elements.Add(inline);
    switch (inline.Kind) {
      case "LineBreak":
        this.Break();
        break;
      case "Run":
        if (inline.Caption("Text") is { } text)
          this.Append(text, this.Of(inline, around));
        break;
      case "Bold" or "Italic" or "Underline" or "Span":
        this.Inlines(inline.Inner, this.Of(inline, around), isLinked);
        break;
      case "Hyperlink":
        this.Linked(inline, around, isLinked);
        break;
      case "Figure" or "Floater":
        anchored.Add(inline);
        this.Say(inline, "Its text comes after the paragraph, which cannot flow around it.");
        break;
      default:
        _elements.Remove(inline);
        _notes.Add(new(inline.Line, inline.Kind, $"Recreate this {inline.Kind}: the import does not know it as a part of a text.", MigrationOutcome.Fallback));
        break;
    }
  }

  private void Linked(ViewElement link, Format around, bool isLinked) {
    var format = this.Of(link, around);
    if (_isDocument) {
      // No part of a document answers a click, so it only looks like a link.
      this.Inlines(link.Inner, format with { Style = format.Style | FontStyle.Underline, Fore = format.Fore.IsEmpty ? Color.Blue : format.Fore }, true);
      this.Say(link, $"Recreate this link{(link.Get("NavigateUri") is { } address ? $" to {address}" : "")}: a part of a RichTextBox answers no click.");
      return;
    }

    var start = this.Position;
    this.Inlines(link.Inner, format, true);
    if (this.Position - start is > 0 and var length && !isLinked)
      _links.Add(new(link, start, length));
    else
      this.Say(link, "Give this link a text of its own.");
  }

  /// <summary>How many text elements there are so far, as <c>LinkLabel</c> counts them.</summary>
  private int Position => new StringInfo(this.Plain).LengthInTextElements;

  private void Blocks(IReadOnlyList<ViewElement> blocks, Format around) {
    foreach (var block in blocks) {
      if (block.Kind is "BlockUIContainer") {
        this.Hosts(block);
        continue;
      }

      _elements.Add(block);
      var format = this.Of(block, around);
      switch (block.Kind) {
        case "Paragraph":
          this.Space(block);
          this.Start(format, block.Number("TextIndent"));
          this.Inlines(block.Inner, format, false);
          break;
        case "Section":
          this.Blocks(block.Inner, format);
          break;
        case "List":
          this.Space(block);
          this.Items(block, format with { Left = format.Left + _listIndent });
          break;
        case "Table":
          this.Space(block);
          this.Table(block, format);
          break;
        default:
          _elements.Remove(block);
          _notes.Add(new(block.Line, block.Kind, $"Recreate this {block.Kind}: the import does not know it as a part of a document.", MigrationOutcome.Fallback));
          break;
      }
    }
  }

  /// <summary>An empty line where WPF keeps a distance to the block before. Only the greater of two margins counts.</summary>
  private void Space(ViewElement block) {
    var margin = block.Spacing("Margin");
    if (_isSpaced && this.Document.Paragraphs.Count > 0 && _marker is null && (_below, margin?.Top) is var (below, above) && (below is null && above is null || Math.Max(below ?? 0, above ?? 0) >= _halfLine))
      this.Document.Paragraphs.Add(new());
    _below = margin?.Bottom;
  }

  private void Items(ViewElement list, Format format) {
    var style = list.Get("MarkerStyle") ?? "Disc";
    var number = Math.Max(1, list.Number("StartIndex", 1));
    foreach (var item in list.Inner) {
      _elements.Add(item);
      _marker = style switch { "None" => null, "Disc" or "Circle" or "Square" or "Box" => "", _ => Marker(style, number) + "." };
      ++number;
      var (first, inside) = (true, this.Of(item, format));
      foreach (var block in item.Inner) {
        // The items of a list stand close together, and so does a list in one of them.
        if (first || block.Kind == "List")
          _below = 0;
        this.Blocks([block], inside);
        first = false;
      }

      if (_marker is not null)
        this.Start(inside);
      _below = 0;
    }

    _below = null;
  }

  /// <summary>The number of an item as WPF writes it.</summary>
  internal static string Marker(string style, int number) {
    switch (style) {
      case "LowerLatin" or "UpperLatin": {
        var letters = "";
        for (var rest = number; rest > 0; rest = (rest - 1) / 26)
          letters = (char)((style == "LowerLatin" ? 'a' : 'A') + (rest - 1) % 26) + letters;
        return letters;
      }

      case "LowerRoman" or "UpperRoman" when number < 4000: {
        var roman = "";
        foreach (var (value, sign) in ((int, string)[])[(1000, "M"), (900, "CM"), (500, "D"), (400, "CD"), (100, "C"), (90, "XC"), (50, "L"), (40, "XL"), (10, "X"), (9, "IX"), (5, "V"), (4, "IV"), (1, "I")])
          for (; number >= value; number -= value)
            roman += sign;
        return style == "LowerRoman" ? roman.ToLowerInvariant() : roman;
      }

      default:
        return number.ToString(CultureInfo.InvariantCulture);
    }
  }

  /// <summary>Each row is a line, its cells at tab stops.</summary>
  private void Table(ViewElement table, Format around) {
    this.Say(table, "Each row is a line with its cells at tab stops. Recreate the table where it needs widths, borders or cells of several lines.");
    var rows = new List<(ViewElement Row, Format Format)>();
    foreach (var group in table.Inner) {
      _elements.Add(group);
      var inGroup = this.Of(group, around);
      foreach (var row in group.Inner) {
        _elements.Add(row);
        rows.Add((row, this.Of(row, inGroup)));
      }
    }

    var columns = Math.Max(1, rows.Select(static r => r.Row.Inner.Count).DefaultIfEmpty(1).Max());
    var stops = Enumerable.Range(1, columns - 1).Select(i => around.Left + i * Math.Max(1, _width / columns)).ToArray();
    foreach (var (row, format) in rows) {
      this.Start(format).Tabs = stops;
      var isFirst = true;
      foreach (var cell in row.Inner) {
        if (!isFirst)
          this.Append("\t", format);
        isFirst = false;
        _elements.Add(cell);
        this.Cell(cell.Inner, this.Of(cell, format), true);
      }
    }
  }

  /// <summary>The text of a cell on the line it is on.</summary>
  private void Cell(IReadOnlyList<ViewElement> blocks, Format around, bool isFirst) {
    foreach (var block in blocks) {
      if (!isFirst)
        this.Append(" ", around);
      isFirst = false;
      if (block.Kind is "BlockUIContainer") {
        this.Hosts(block);
        continue;
      }

      _elements.Add(block);
      var format = this.Of(block, around);
      if (block.Kind == "Paragraph")
        this.Inlines(block.Inner, format, false);
      else
        this.Cell(block.Inner, format, true);
    }
  }

  private void Hosts(ViewElement container) {
    foreach (var child in container.Inner is { Count: > 0 } children ? children : [container])
      _notes.Add(new(child.Line, child.Kind, $"Recreate this {child.Kind}: a text here holds no controls.", MigrationOutcome.Fallback));
  }

  private void Say(ViewElement element, string detail) => _notes.Add(new(element.Line, element.Kind, detail, MigrationOutcome.NeedsAttention));

  private static ContentAlignment? AlignmentOf(string? alignment) => alignment switch {
    "Left" or "Justify" => ContentAlignment.TopLeft, "Center" => ContentAlignment.TopCenter, "Right" => ContentAlignment.TopRight, _ => null,
  };

  /// <summary>A style with the lines an element sets; they have to be all of it, as in WPF.</summary>
  internal static FontStyle Decorated(ViewElement element, FontStyle style) => element.GetIf("TextDecorations", IsDecoration) is { } lines
    ? style & ~(FontStyle.Underline | FontStyle.Strikeout) | (lines.Contains("Underline", StringComparison.OrdinalIgnoreCase) ? FontStyle.Underline : 0) | (lines.Contains("Strikethrough", StringComparison.OrdinalIgnoreCase) ? FontStyle.Strikeout : 0)
    : style;

  private static bool IsDecoration(string text)
    => text.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).All(static t => t.ToUpperInvariant() is "UNDERLINE" or "STRIKETHROUGH" or "NONE");

  /// <summary>A family by its name; one from a file of the project is no font here.</summary>
  private static bool IsFamily(string text) => text.Length > 0 && !text.Contains('#') && !text.Contains('/');

  /// <summary>The format of an element: its own, else that around it.</summary>
  private Format Of(ViewElement element, Format around) {
    var style = element.Kind switch { "Bold" => around.Style | FontStyle.Bold, "Italic" => around.Style | FontStyle.Italic, "Underline" => around.Style | FontStyle.Underline, _ => around.Style };
    style = element.Get("FontWeight") switch { "Bold" => style | FontStyle.Bold, "Normal" => style & ~FontStyle.Bold, _ => style };
    style = element.Get("FontStyle") switch { "Italic" or "Oblique" => style | FontStyle.Italic, "Normal" => style & ~FontStyle.Italic, _ => style };
    var format = around with { Style = Decorated(element, style) };
    if (element.Number("FontSize") is > 0 and <= 256 and var size)
      format = format with { Size = size * 0.75f };
    if (element.GetIf("FontFamily", IsFamily) is { } family)
      format = format with { Family = family.Split(',')[0].Trim() };
    format = format with { Fore = Coloured(format.Fore, "Foreground"), Back = Coloured(format.Back, "Background") };
    if (format != around)
      _formatted.Add(element);

    // Only a block has these.
    if (AlignmentOf(element.Get("TextAlignment")) is { } alignment) {
      format = format with { Alignment = alignment };
      if (element.Get("TextAlignment") == "Justify")
        this.Say(element, "A RichTextBox has no justified text here; it is aligned to the left.");
    }

    if (_isDocument && element.Kind is not ("FlowDocument" or "Figure" or "Floater") && element.Spacing("Margin") is { } margin)
      format = format with { Left = around.Left + (int)Math.Round(margin.Left), Right = around.Right + (int)Math.Round(margin.Right) };
    return format;

    Color Coloured(Color inherited, string name) {
      switch (element.Colour(name)) {
        case Color { A: 0 }:
          return Color.Empty;
        case Color colour:
          return colour;
        case string follows:
          this.Say(element, $"Its {name} follows the theme's {follows}, which a part of a text cannot: set it in code.");
          return inherited;
        default:
          return inherited;
      }
    }
  }
}
