using System.Drawing;
using Hawkynt.NativeForms.Drawing;
using System.Globalization;

namespace Hawkynt.NativeForms.Diagrams.Renderers;

/// <summary>
/// Draws a board: columns in their order with how many cards they have and may have, and the cards below. A column
/// with more than its limit has a red frame and a mark. Cards of an unknown column stand in one of its own at the end.
/// </summary>
public sealed class KanbanRenderer : DiagramRenderer {
  internal static readonly KanbanRenderer Default = new();

  private const float _Width = 190, _Gap = 10, _Padding = 8, _Disc = 20;
  private static readonly Color _tooMany = Color.FromArgb(220, 50, 47);

  /// <inheritdoc/>
  public override DiagramType DiagramType => DiagramType.Kanban;

  /// <inheritdoc/>
  public override void Layout(DiagramLayoutContext context) {
    ArgumentNullException.ThrowIfNull(context);
    var diagram = context.Diagram;
    var columns = new List<(DiagramKanbanColumn? Column, string Name, List<DiagramKanbanCard> Cards)>();
    var index = new Dictionary<string, int>(StringComparer.Ordinal);
    foreach (var column in ActivityDiagramRenderer.InOrder(diagram.KanbanColumns, static column => column.Order)) {
      index.TryAdd(column.Id, columns.Count);
      columns.Add((column, column.Text, []));
    }

    var people = new Dictionary<string, int>(StringComparer.Ordinal);
    foreach (var card in diagram.KanbanCards)
      if (!string.IsNullOrEmpty(card.Assignee))
        people.TryAdd(card.Assignee, people.Count);
    foreach (var card in ActivityDiagramRenderer.InOrder(diagram.KanbanCards, static card => card.Order)) {
      if (!index.TryGetValue(card.ColumnId, out var at)) {
        index.Add(card.ColumnId, at = columns.Count);
        columns.Add((null, card.ColumnId, []));
      }

      columns[at].Cards.Add(card);
    }

    var scene = context.Scene;
    var names = new List<string>[columns.Count];
    var counts = new string[columns.Count];
    var header = 0f;
    var bottom = 0f;
    for (var i = 0; i < names.Length; ++i) {
      var (column, name, cards) = columns[i];
      var count = cards.Count.ToString(CultureInfo.CurrentCulture);
      counts[i] = column is { WipLimit: > 0 and var limit }
        ? $"{count} / {limit.ToString(CultureInfo.CurrentCulture)}{(cards.Count > limit ? " !" : null)}"
        : count;
      names[i] = context.Wrap(name, context.BoldFont, _Width - 3 * _Padding - context.Measure(counts[i], context.BoldFont).Width);
      header = Math.Max(header, context.Measure(names[i], context.BoldFont).Height + 14);
    }

    // The boards behind the cards are as high as the longest.
    var texts = new Dictionary<DiagramKanbanCard, (List<string> Lines, SizeF Size)>(diagram.KanbanCards.Count);
    foreach (var (_, _, cards) in columns) {
      var y = header + _Padding;
      foreach (var card in cards) {
        var lines = context.Wrap(card.Text, context.Font, _Width - 2 * _Padding - 20);
        var size = context.Measure(lines, context.Font);
        texts[card] = (lines, size);
        y += HeightOf(card, size) + _Padding;
      }

      bottom = Math.Max(bottom, y);
    }

    bottom = Math.Max(bottom, header + 60);
    for (var i = 0; i < names.Length; ++i) {
      var (column, _, cards) = columns[i];
      var isOver = column is { WipLimit: > 0 } && cards.Count > column.WipLimit;
      var board = new RectangleF(i * (_Width + _Gap), 0, _Width, bottom);
      var color = column?.Color;
      var countWidth = context.Measure(counts[i], context.BoldFont).Width;
      scene.Element = column;
      scene.Rounded(board, 6, context.Tint(color ?? context.Ink, 0.06), isOver ? context.Visible(_tooMany) : context.FaintColor, isOver ? 2 : 1);
      scene.Rounded(new(board.X + 2, 2, _Width - 4, header - 2), 5, color is { } own ? context.Tint(own, 0.35) : context.Tint(context.Ink, 0.1));
      context.Write(names[i], context.BoldFont, context.Ink, new(board.X + _Padding, 0, _Width - 3 * _Padding - countWidth, header), ContentAlignment.MiddleLeft);
      scene.Text(counts[i], isOver ? context.BoldFont : context.Font, isOver ? context.Ink : context.Muted, new(board.Right - _Padding - countWidth, 0, countWidth, header), ContentAlignment.MiddleRight);

      var y = header + _Padding;
      foreach (var card in cards) {
        var (lines, size) = texts[card];
        var box = new RectangleF(board.X + _Padding, y, _Width - 2 * _Padding, HeightOf(card, size));
        scene.Element = card;
        scene.Rounded(box, 4, context.Background, context.LineColor);
        if (card.Color is { } mark)
          scene.Rectangle(new(box.X + 1, box.Y + 4, 4, box.Height - 8), context.Visible(mark));
        context.Write(lines, context.Font, context.Ink, new(box.X + 11, box.Y + 7, box.Width - 18, size.Height), ContentAlignment.MiddleLeft);
        if (!string.IsNullOrEmpty(card.Assignee)) {
          var person = context.Palette(people[card.Assignee]);
          var disc = new RectangleF(box.X + 11, box.Bottom - 6 - _Disc, _Disc, _Disc);
          scene.Ellipse(disc, context.Tint(person, 0.35), context.Visible(person));
          scene.Text(Initial(card.Assignee), context.SmallFont, context.Ink, disc);
          scene.Text(card.Assignee, context.SmallFont, context.Muted, RectangleF.FromLTRB(disc.Right + 6, disc.Y, box.Right - 6, disc.Bottom), ContentAlignment.MiddleLeft);
        }

        y = box.Bottom + _Padding;
      }
    }

    scene.Element = null;

    static float HeightOf(DiagramKanbanCard card, SizeF text) => text.Height + 14 + (string.IsNullOrEmpty(card.Assignee) ? 0 : _Disc + 4);
  }

  /// <summary>The first letter of a name, whole where it takes two characters.</summary>
  private static string Initial(string name) {
    var trimmed = name.TrimStart();
    return trimmed.Length == 0 ? "?" : StringInfo.GetNextTextElement(trimmed).ToUpper(CultureInfo.CurrentCulture);
  }

  /// <inheritdoc/>
  public override void GetLegendItems(DiagramLayoutContext context, IList<DiagramLegendItem> items) { }
}
