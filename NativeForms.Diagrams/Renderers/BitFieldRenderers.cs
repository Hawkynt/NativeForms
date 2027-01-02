using System.Drawing;
using System.Globalization;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Diagrams.Renderers;

/// <summary>Draws the fields of a packet one after the other in rows of bits, with the byte each row begins at.</summary>
public sealed class PacketDiagramRenderer : DiagramRenderer {
  internal static readonly PacketDiagramRenderer Default = new();

  /// <summary>How many bits a row has.</summary>
  public int BitsPerRow { get; init; } = 32;

  /// <inheritdoc/>
  public override DiagramType DiagramType => DiagramType.PacketDiagram;

  /// <inheritdoc/>
  public override void Layout(DiagramLayoutContext context) {
    ArgumentNullException.ThrowIfNull(context);
    var fields = new List<BitRows.Field>();
    var at = 0L;
    foreach (var field in context.Diagram.PacketFields) {
      if (field.Bits <= 0)
        continue;

      fields.Add(new(field, at, at + field.Bits - 1, field.Name, field.Value, null, field.Color));
      at += field.Bits;
    }

    BitRows.Draw(context, fields, this.BitsPerRow, fullRows: true, highestFirst: false);
  }
}

/// <summary>Draws the fields of a register above their bits.</summary>
public sealed class ByteFieldRenderer : DiagramRenderer {
  internal static readonly ByteFieldRenderer Default = new();

  /// <summary>How many bits a row has.</summary>
  public int BitsPerRow { get; init; } = 32;

  /// <summary>Whether the highest bit stands at the left, as in many data sheets.</summary>
  public bool HighestBitFirst { get; init; }

  /// <inheritdoc/>
  public override DiagramType DiagramType => DiagramType.ByteField;

  /// <inheritdoc/>
  public override void Layout(DiagramLayoutContext context) {
    ArgumentNullException.ThrowIfNull(context);
    var fields = new List<BitRows.Field>();
    foreach (var field in context.Diagram.ByteFields) {
      int first = Math.Min(field.StartBit, field.EndBit), last = Math.Max(field.StartBit, field.EndBit);
      if (last >= 0)
        fields.Add(new(field, Math.Max(0, first), last, field.Name, field.Value, field.Range, field.Color));
    }

    BitRows.Draw(context, fields, this.BitsPerRow, fullRows: false, this.HighestBitFirst);
  }
}

/// <summary>Fields over rows of bits. A field of many full rows is one box, drawn no higher than a few of them.</summary>
internal static class BitRows {
  internal readonly record struct Field(DiagramElement Element, long First, long Last, string Name, string? Value, string? Range, Color? Color) {
    public long Bits => this.Last - this.First + 1;
  }

  /// <summary>A part of a field: whole rows, or some bits of one.</summary>
  private readonly record struct Piece(int Field, long Row, long End, int First, int Last) {
    public int Bits => this.Last - this.First + 1;
  }

  private const float _WidestBit = 32, _Between = 14;
  private const int _MostRows = 3, _MostBits = 1024;

  public static void Draw(DiagramLayoutContext context, List<Field> fields, int bitsPerRow, bool fullRows, bool highestFirst) {
    if (fields.Count == 0)
      return;

    bitsPerRow = Math.Clamp(bitsPerRow, 1, _MostBits);
    var pieces = new List<Piece>();
    var breaks = new SortedSet<long>();
    var bits = 0L;
    for (var i = 0; i < fields.Count; ++i) {
      bits = Math.Max(bits, fields[i].Last + 1);
      long at = fields[i].First, last = fields[i].Last;
      while (at <= last) {
        var row = at / bitsPerRow;
        var from = (int)(at % bitsPerRow);
        var whole = from == 0 ? (last + 1 - at) / bitsPerRow : 0;
        var piece = whole > 0
          ? new Piece(i, row, row + whole, 0, bitsPerRow - 1)
          : new Piece(i, row, row + 1, from, (int)Math.Min(bitsPerRow - 1, from + last - at));
        pieces.Add(piece);
        breaks.Add(piece.Row);
        breaks.Add(piece.End);
        at += whole > 0 ? whole * bitsPerRow : piece.Bits;
      }
    }

    var columns = fullRows || bits > bitsPerRow ? bitsPerRow : (int)bits;
    float small = context.Measure("0", context.SmallFont).Height, line = context.Measure("X").Height;
    float bit = context.Measure(columns > 100 ? "0000" : "00", context.SmallFont).Width + 6, height = line + 12;
    foreach (var field in fields) {
      height = Math.Max(height, line + 12 + (string.IsNullOrEmpty(field.Value) ? 0 : small) + (field.Range is null ? 0 : small));
      var width = Math.Max(context.Measure(field.Name).Width, Math.Max(context.Measure(field.Value, context.SmallFont).Width, context.Measure(field.Range, context.SmallFont).Width));
      bit = Math.Max(bit, Math.Min(_WidestBit, (width + 8) / Math.Min(field.Bits, columns)));
    }

    // The rows between two breaks look alike and are drawn as one band; many of them are cut short.
    var rows = new long[breaks.Count];
    breaks.CopyTo(rows);
    var tops = new float[rows.Length];
    var bottoms = new float[rows.Length];
    var scene = context.Scene;
    var y = 0f;
    var numbered = rows[^1] > 1;
    for (var i = 0; i + 1 < rows.Length; ++i) {
      tops[i] = bottoms[i] = y;
      var used = false;
      foreach (var piece in pieces)
        used |= piece.Row <= rows[i] && piece.End >= rows[i + 1];
      if (!used) {
        y += _Between;
        continue;
      }

      var count = rows[i + 1] - rows[i];
      var shown = (int)Math.Min(count, _MostRows);
      bottoms[i] = y + shown * height;
      scene.Rectangle(new(0, y, columns * bit, shown * height), Color.Empty, context.FaintColor);
      for (var row = 0; numbered && row < shown; ++row) {
        var last = row == shown - 1;
        var text = count > _MostRows && row > 0 && !last ? "⋮" : Offset(last ? rows[i + 1] - 1 : rows[i] + row);
        scene.Text(text, context.SmallFont, context.Muted, new(-64, y + row * height, 56, height), ContentAlignment.MiddleRight);
      }

      y = bottoms[i];
    }

    for (var i = 0; i < columns; ++i) {
      var number = highestFirst ? columns - 1 - i : i;
      scene.Text(number.ToString(CultureInfo.CurrentCulture), context.SmallFont, context.Muted, new(i * bit, -small - 5, bit, small));
      scene.Line(new(i * bit, -4), new(i * bit, 0), context.FaintColor);
    }

    scene.Line(new(columns * bit, -4), new(columns * bit, 0), context.FaintColor);

    for (var i = 0; i < pieces.Count; ++i) {
      var piece = pieces[i];
      var field = fields[piece.Field];
      var column = highestFirst ? columns - 1 - piece.Last : piece.First;
      var box = RectangleF.FromLTRB(column * bit, tops[Array.BinarySearch(rows, piece.Row)], (column + piece.Bits) * bit, bottoms[Array.BinarySearch(rows, piece.End) - 1]);
      context.Inks(field.Color, context.Palette(0), out var fill, out var stroke, out var ink);
      scene.Element = field.Element;
      scene.Rectangle(box, fill, stroke, 1.5f);
      // The name stands on every part, the rest on the widest one.
      var main = true;
      foreach (var other in pieces)
        main &= other.Field != piece.Field || other.Bits <= piece.Bits;

      var value = main && !string.IsNullOrEmpty(field.Value);
      var range = main && field.Range is not null;
      var top = box.Y + (box.Height - line - (value ? small : 0) - (range ? small : 0)) / 2;
      var text = new RectangleF(box.X + 2, top, box.Width - 4, line);
      scene.Text(field.Name, context.Font, ink, text);
      text = new(text.X, text.Bottom, text.Width, small);
      if (value) {
        scene.Text(field.Value, context.SmallFont, ink, text);
        text.Y += small;
      }

      if (range)
        scene.Text(field.Range, context.SmallFont, field.Color is null ? context.Muted : ink, text);
    }

    scene.Element = null;

    string Offset(long row) => (bitsPerRow % 8 == 0 ? row * (bitsPerRow / 8) : row * bitsPerRow).ToString(CultureInfo.CurrentCulture);
  }
}
