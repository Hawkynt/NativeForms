using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>
/// The built-in glyph per <see cref="CodeCompletionKind"/>: plain shapes drawn through <see cref="IGraphics"/>,
/// so the completion list needs no image resources. Data members (fields, variables, properties) take the
/// theme's accent, callables a fixed purple, types and literals the code palette <see cref="CodeTextBox"/>
/// colours tokens with, and words (text, keywords, snippets, namespaces) the theme's text colours. On the selected row every glyph is drawn
/// in the selection text colour so it stays legible over the selection fill.
/// </summary>
internal static class CompletionGlyphs {
  private static readonly Color _Type = Color.FromArgb(0xFF, 0x26, 0x7F, 0x99);   // the Type token colour
  private static readonly Color _Callable = Color.FromArgb(0xFF, 0x65, 0x2D, 0x90); // methods, functions, constructors
  private static readonly Color _Value = Color.FromArgb(0xFF, 0xC2, 0x7D, 0x0E);  // enums, events
  private static readonly Color _Literal = Color.FromArgb(0xFF, 0x09, 0x86, 0x58); // the Number token colour

  /// <summary>The colour a kind's glyph is drawn in on an unselected row.</summary>
  internal static Color ColorFor(CodeCompletionKind kind, ITheme theme) => kind switch {
    CodeCompletionKind.Method or CodeCompletionKind.Function or CodeCompletionKind.Constructor => _Callable,
    CodeCompletionKind.Class or CodeCompletionKind.Struct or CodeCompletionKind.Interface => _Type,
    CodeCompletionKind.Field or CodeCompletionKind.Variable or CodeCompletionKind.Property => theme.Accent,
    CodeCompletionKind.Enum or CodeCompletionKind.EnumMember or CodeCompletionKind.Event => _Value,
    CodeCompletionKind.Constant => _Literal,
    CodeCompletionKind.Text => theme.DisabledText,
    _ => theme.ControlText,
  };

  /// <summary>Paints the glyph of <paramref name="kind"/> centred in <paramref name="cell"/>.</summary>
  internal static void Paint(IGraphics g, ITheme theme, CodeCompletionKind kind, Rectangle cell, bool selected) {
    var size = Math.Min(cell.Width, cell.Height) * 3 / 4;
    if (size < 4)
      return;

    var c = selected ? theme.SelectionText : ColorFor(kind, theme);
    var box = new Rectangle(cell.X + ((cell.Width - size) / 2), cell.Y + ((cell.Height - size) / 2), size, size);
    var half = size / 2;
    var cx = box.X + half;
    var cy = box.Y + half;
    var bar = Math.Max(1, size / 6);
    var radius = Math.Max(1, size / 5);
    switch (kind) {
      case CodeCompletionKind.Text:
        g.FillRectangle(c, new Rectangle(box.X, cy - bar - 1, size, bar));
        g.FillRectangle(c, new Rectangle(box.X, cy + 1, size * 2 / 3, bar));
        break;

      case CodeCompletionKind.Keyword:
        for (var i = 0; i < 3; ++i)
          g.FillRectangle(c, new Rectangle(box.X, box.Y + (i * size / 3) + 1, i == 1 ? size * 2 / 3 : size, bar));
        break;

      case CodeCompletionKind.Snippet:
        g.DrawLine(c, box.X, box.Y, box.Right - 1, box.Y, 1, DashStyle.Dot);
        g.DrawLine(c, box.X, box.Bottom - 1, box.Right - 1, box.Bottom - 1, 1, DashStyle.Dot);
        g.DrawLine(c, box.X, box.Y, box.X, box.Bottom - 1, 1, DashStyle.Dot);
        g.DrawLine(c, box.Right - 1, box.Y, box.Right - 1, box.Bottom - 1, 1, DashStyle.Dot);
        break;

      case CodeCompletionKind.Method or CodeCompletionKind.Function or CodeCompletionKind.Constructor: {
        Span<Point> diamond = [new(cx, box.Y), new(box.Right, cy), new(cx, box.Bottom), new(box.X, cy)];
        if (kind == CodeCompletionKind.Constructor)
          g.DrawPolygon(c, diamond, Math.Max(1, bar));
        else
          g.FillPolygon(c, diamond);
        break;
      }

      case CodeCompletionKind.Field:
        g.FillRectangle(c, Rectangle.Inflate(box, -bar, -bar));
        break;

      case CodeCompletionKind.Variable:
        g.DrawRectangle(c, Rectangle.Inflate(box, -bar, -bar), bar);
        break;

      case CodeCompletionKind.Property:
        g.FillRectangle(c, new Rectangle(box.X, cy - (size / 4), size, size / 2));
        break;

      case CodeCompletionKind.Event: {
        Span<Point> bolt = [
          new(box.X + (size * 5 / 8), box.Y), new(box.X + (size / 8), cy + (bar / 2)), new(cx, cy + (bar / 2)),
          new(box.X + (size * 3 / 8), box.Bottom), new(box.Right - (size / 8), cy - (bar / 2)), new(cx, cy - (bar / 2)),
        ];
        g.FillPolygon(c, bolt);
        break;
      }

      case CodeCompletionKind.Class:
        g.FillRoundedRectangle(c, box, radius);
        break;

      case CodeCompletionKind.Struct:
        g.DrawRoundedRectangle(c, box, radius, bar);
        break;

      case CodeCompletionKind.Interface:
        g.DrawEllipse(c, Rectangle.Inflate(box, -1, -1), Math.Max(1, bar));
        break;

      case CodeCompletionKind.Enum:
        g.FillRectangle(c, new Rectangle(box.X, box.Y + (size / 6), size, bar + 1));
        g.FillRectangle(c, new Rectangle(box.X, cy, size, bar + 1));
        g.FillRectangle(c, new Rectangle(box.X, box.Bottom - (size / 6) - bar - 1, size * 2 / 3, bar + 1));
        break;

      case CodeCompletionKind.EnumMember:
        g.FillRectangle(c, Rectangle.Inflate(box, -size / 4, -size / 4));
        break;

      case CodeCompletionKind.Constant:
        g.DrawRectangle(c, box);
        g.FillRectangle(c, new Rectangle(box.X + bar + 1, cy - bar - 1, size - (2 * bar) - 2, bar));
        g.FillRectangle(c, new Rectangle(box.X + bar + 1, cy + 1, size - (2 * bar) - 2, bar));
        break;

      case CodeCompletionKind.Namespace: {
        // A pair of curly braces.
        var w = Math.Max(2, size / 4);
        var notch = Math.Max(1, w / 2);
        Span<Point> left = [
          new(box.X + w, box.Y), new(box.X + notch, box.Y + bar), new(box.X + notch, cy - bar), new(box.X, cy),
          new(box.X + notch, cy + bar), new(box.X + notch, box.Bottom - 1 - bar), new(box.X + w, box.Bottom - 1),
        ];
        var r = box.Right - 1;
        Span<Point> right = [
          new(r - w, box.Y), new(r - notch, box.Y + bar), new(r - notch, cy - bar), new(r, cy),
          new(r - notch, cy + bar), new(r - notch, box.Bottom - 1 - bar), new(r - w, box.Bottom - 1),
        ];
        g.DrawPolyline(c, left);
        g.DrawPolyline(c, right);
        break;
      }
    }
  }
}
