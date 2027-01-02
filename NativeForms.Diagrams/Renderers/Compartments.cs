using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Diagrams.Renderers;

/// <summary>A box of text rows with lines between its parts, as classes, objects and entities are drawn: a head, then compartments.</summary>
internal sealed class Compartments(DiagramLayoutContext context) {
  /// <param name="Text">The text; in the head it is centred.</param>
  /// <param name="Font">Its font.</param>
  /// <param name="Mark">What stands in a narrow column before it.</param>
  /// <param name="Detail">What stands at the right end of the row.</param>
  /// <param name="IsUnderlined">Whether a line runs below the text.</param>
  /// <param name="Size">The size of <paramref name="Text"/>.</param>
  private readonly record struct Row(string Text, Font Font, string? Mark, string? Detail, bool IsUnderlined, SizeF Size);

  /// <summary>The least width of the box.</summary>
  public float Width { get; init; }

  /// <summary>The least height of its head.</summary>
  public float HeadHeight { get; init; }

  /// <summary>The least height of a row below the head.</summary>
  public float RowHeight { get; init; }

  private const float _Side = 10, _Above = 5, _Between = 1;

  private readonly List<Row> _rows = [];
  private readonly List<int> _rules = [];
  private float _marks, _details;

  /// <summary>Adds a row.</summary>
  public void Add(string? text, Font? font = null, string? mark = null, string? detail = null, bool underlined = false) {
    text = string.IsNullOrEmpty(text) ? " " : text;
    var used = font ?? context.Font;
    SizeF size = context.Measure(text, used);
    if (_rules.Count > 0 && this.RowHeight > size.Height)
      size.Height = this.RowHeight;
    _rows.Add(new(text, used, mark, detail, underlined, size));
    if (!string.IsNullOrEmpty(mark))
      _marks = Math.Max(_marks, context.Measure(mark, context.SmallFont).Width + 8);
    if (!string.IsNullOrEmpty(detail))
      _details = Math.Max(_details, context.Measure(detail, context.SmallFont).Width + 14);
  }

  /// <summary>Adds a stereotype and a name, as heads have them.</summary>
  public void AddHead(string? stereotype, string name, Font? font = null, bool underlined = false) {
    if (!string.IsNullOrEmpty(stereotype))
      this.Add(Guillemets(stereotype), context.SmallFont);
    this.Add(name, font ?? context.BoldFont, underlined: underlined);
  }

  /// <summary>Begins the next compartment.</summary>
  public void Rule() => _rules.Add(_rows.Count);

  /// <summary>A stereotype between its guillemets, which it may already have.</summary>
  public static string Guillemets(string text) => text.StartsWith('«') ? text : $"«{text}»";

  /// <summary>What the head is higher than its rows need.</summary>
  private float HeadRoom {
    get {
      var height = 2 * _Above;
      for (var i = 0; i < (_rules.Count > 0 ? _rules[0] : _rows.Count); ++i)
        height += _rows[i].Size.Height + _Between;
      return this.HeadHeight > height ? this.HeadHeight - height : 0;
    }
  }

  /// <summary>The room the rows take.</summary>
  public SizeF Size {
    get {
      float width = 0, height = _Above * 2 * (_rules.Count + 1) + this.HeadRoom;
      var head = _rules.Count > 0 ? _rules[0] : _rows.Count;
      for (var i = 0; i < _rows.Count; ++i) {
        width = Math.Max(width, _rows[i].Size.Width + (i < head ? 0 : _marks + _details));
        height += _rows[i].Size.Height + _Between;
      }

      width += 2 * _Side;
      return new(this.Width > width ? this.Width : width, height);
    }
  }

  /// <summary>Writes the rows, centred, into a box drawn elsewhere.</summary>
  public void Write(RectangleF box, Color ink) {
    var height = 0f;
    foreach (var row in _rows)
      height += row.Size.Height + _Between;

    var y = box.Y + (box.Height - height) / 2;
    foreach (var row in _rows) {
      context.Scene.Text(row.Text, row.Font, ink, new(box.X, y, box.Width, row.Size.Height));
      y += row.Size.Height + _Between;
    }
  }

  /// <summary>Draws the rows into a box: the head tinted, the rest on the background.</summary>
  public void Draw(RectangleF box, Color? own, Color given) {
    context.Inks(own, given, out var fill, out var stroke, out var ink);
    var scene = context.Scene;
    var head = _rules.Count > 0 ? _rules[0] : _rows.Count;
    scene.Rectangle(box, head < _rows.Count ? context.Background : fill, stroke, 1.5f);
    var room = this.HeadRoom;
    if (head < _rows.Count) {
      var height = 2 * _Above + room;
      for (var i = 0; i < head; ++i)
        height += _rows[i].Size.Height + _Between;
      scene.Rectangle(box with { Height = height }, fill, stroke, 1.5f);
    }

    var y = box.Y;
    var rule = 0;
    for (var i = 0; i <= _rows.Count; ++i) {
      if (i == 0)
        y += _Above + room / 2;
      if (i == head)
        y += room / 2;
      while (rule < _rules.Count && _rules[rule] == i) {
        y += _Above;
        if (rule++ > 0)
          scene.Line(new(box.X, y), new(box.Right, y), stroke);
        y += _Above;
      }

      if (i == _rows.Count)
        break;

      var row = _rows[i];
      var line = new RectangleF(box.X + _Side, y, box.Width - 2 * _Side, row.Size.Height);
      if (i < head) {
        scene.Text(row.Text, row.Font, ink, line);
        if (row.IsUnderlined)
          context.Underline(row.Text, row.Font, ink, line);
      } else {
        scene.Text(row.Mark, context.SmallFont, context.Muted, line, ContentAlignment.MiddleLeft);
        scene.Text(row.Detail, context.SmallFont, context.Muted, line, ContentAlignment.MiddleRight);
        var at = new RectangleF(line.X + _marks, line.Y, line.Width - _marks - _details, line.Height);
        scene.Text(row.Text, row.Font, context.Ink, at, ContentAlignment.MiddleLeft);
        if (row.IsUnderlined)
          context.Underline(row.Text, row.Font, context.Ink, at, atLeft: true);
      }

      y += row.Size.Height + _Between;
    }
  }
}

/// <summary>What stands in what, where each part names the one around it.</summary>
internal static class Nesting {
  /// <summary>
  /// Puts the indices of parts into an order in which each follows the one around it. A part inside itself, in a
  /// circle too, loses its parent.
  /// </summary>
  public static List<int> Order(int[] parents) {
    var order = new List<int>(parents.Length);
    var state = new byte[parents.Length];
    var chain = new Stack<int>();
    for (var i = 0; i < parents.Length; ++i) {
      for (var at = i; at >= 0 && state[at] == 0; at = parents[at]) {
        state[at] = 1;
        chain.Push(at);
        if (parents[at] >= 0 && state[parents[at]] == 1)
          parents[at] = -1;
      }

      while (chain.TryPop(out var next)) {
        state[next] = 2;
        order.Add(next);
      }
    }

    return order;
  }
}
