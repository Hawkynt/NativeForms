using System.Drawing;

namespace Hawkynt.NativeForms.Diagrams.Renderers;

/// <summary>The outlines of <see cref="DiagramNodeShape"/>: how large they are around a text, how they are drawn, where a line meets them.</summary>
internal static class DiagramShapes {
  /// <summary>The height of a cylinder's lid and of a document's wave.</summary>
  private const float _Curl = 8;

  /// <summary>The slant of parallelograms, hexagons and manual input.</summary>
  private const float _Slant = 14;

  /// <summary>The box a shape needs so that a text of a size stands inside its outline.</summary>
  public static SizeF Around(DiagramNodeShape shape, SizeF text) {
    float width = text.Width + 24, height = text.Height + 16;
    switch (shape) {
      case DiagramNodeShape.Circle: {
        var diameter = MathF.Sqrt(text.Width * text.Width + text.Height * text.Height) + 14;
        return new(diameter, diameter);
      }
      case DiagramNodeShape.Ellipse:
        return new(text.Width * 1.42f + 14, text.Height * 1.42f + 12);
      case DiagramNodeShape.Diamond:
        // A text in the middle of a diamond fits when w/W + h/H is at most 1.
        return new(text.Width * 1.5f + 28, text.Height * 3f + 14);
      case DiagramNodeShape.Triangle:
        return new(text.Width * 1.7f + 24, text.Height * 2.2f + 20);
      case DiagramNodeShape.Hexagon:
      case DiagramNodeShape.Parallelogram:
        return new(width + 2 * _Slant - 8, height);
      case DiagramNodeShape.Cylinder:
        return new(width, height + 2 * _Curl);
      case DiagramNodeShape.Document:
      case DiagramNodeShape.ManualInput:
        return new(width, height + _Curl);
      default:
        return new(width, height);
    }
  }

  /// <summary>Where the text of a shape stands.</summary>
  public static RectangleF TextBox(DiagramNodeShape shape, RectangleF box) => shape switch {
    DiagramNodeShape.Triangle => new(box.X + box.Width * 0.18f, box.Y + box.Height * 0.45f, box.Width * 0.64f, box.Height * 0.5f),
    DiagramNodeShape.Cylinder => RectangleF.FromLTRB(box.X, box.Y + _Curl * 1.5f, box.Right, box.Bottom),
    DiagramNodeShape.Document => new(box.X, box.Y, box.Width, box.Height - _Curl),
    DiagramNodeShape.ManualInput => RectangleF.FromLTRB(box.X, box.Y + _Curl, box.Right, box.Bottom),
    _ => box,
  };

  /// <summary>Draws a shape.</summary>
  public static void Draw(DiagramScene scene, DiagramNodeShape shape, RectangleF box, Color fill, Color stroke, float width = 1.5f) {
    switch (shape) {
      case DiagramNodeShape.Rectangle:
        scene.Rectangle(box, fill, stroke, width);
        return;
      case DiagramNodeShape.Circle:
      case DiagramNodeShape.Ellipse:
        scene.Ellipse(box, fill, stroke, width);
        return;
      case DiagramNodeShape.Cylinder: {
        var middle = box.X + box.Width / 2;
        scene.Vertex(new(box.Right, box.Y + _Curl));
        scene.Arc(new(middle, box.Bottom - _Curl), box.Width / 2, _Curl, 0, 180);
        scene.Vertex(new(box.X, box.Y + _Curl));
        scene.EndPolygon(fill, stroke, width);
        scene.Ellipse(new(box.X, box.Y, box.Width, _Curl * 2), fill, stroke, width);
        return;
      }
      case DiagramNodeShape.Document: {
        var edge = box.Bottom - _Curl;
        scene.Vertex(box.Location);
        scene.Vertex(new(box.Right, box.Y));
        scene.Curve(new(box.Right, edge), new(box.Right - box.Width / 3, edge - _Curl * 1.6f), new(box.X + box.Width / 3, edge + _Curl * 2.4f), new(box.X, edge));
        scene.EndPolygon(fill, stroke, width);
        return;
      }
      default: {
        Span<PointF> corners = stackalloc PointF[6];
        var count = Corners(shape, box, corners);
        if (count == 0)
          scene.Rounded(box, 6, fill, stroke, width);
        else
          scene.Polygon(corners[..count], fill, stroke, width);
        return;
      }
    }
  }

  private static int Corners(DiagramNodeShape shape, RectangleF box, Span<PointF> corners) {
    float x = box.X + box.Width / 2, y = box.Y + box.Height / 2;
    var slant = Math.Min(_Slant, box.Width / 3);
    ReadOnlySpan<PointF> points = shape switch {
      DiagramNodeShape.Diamond => [new(x, box.Y), new(box.Right, y), new(x, box.Bottom), new(box.X, y)],
      DiagramNodeShape.Triangle => [new(x, box.Y), new(box.Right, box.Bottom), new(box.X, box.Bottom)],
      DiagramNodeShape.Hexagon => [new(box.X + slant, box.Y), new(box.Right - slant, box.Y), new(box.Right, y), new(box.Right - slant, box.Bottom), new(box.X + slant, box.Bottom), new(box.X, y)],
      DiagramNodeShape.Parallelogram => [new(box.X + slant, box.Y), new(box.Right, box.Y), new(box.Right - slant, box.Bottom), new(box.X, box.Bottom)],
      DiagramNodeShape.ManualInput => [new(box.X, box.Y + _Curl), new(box.Right, box.Y), new(box.Right, box.Bottom), new(box.X, box.Bottom)],
      _ => [],
    };
    points.CopyTo(corners);
    return points.Length;
  }

  /// <summary>Where the way from <paramref name="outside"/> to <paramref name="inside"/> first meets the outline.</summary>
  public static PointF Border(DiagramNodeShape shape, RectangleF box, PointF inside, PointF outside) {
    float dx = inside.X - outside.X, dy = inside.Y - outside.Y;
    if (shape is DiagramNodeShape.Circle or DiagramNodeShape.Ellipse) {
      float rx = box.Width / 2, ry = box.Height / 2;
      if (rx <= 0 || ry <= 0)
        return inside;

      float x = (outside.X - box.X - rx) / rx, y = (outside.Y - box.Y - ry) / ry;
      float u = dx / rx, v = dy / ry;
      float a = u * u + v * v, b = 2 * (x * u + y * v), c = x * x + y * y - 1;
      var root = b * b - 4 * a * c;
      if (a <= 0 || root < 0)
        return inside;

      var t = (-b - MathF.Sqrt(root)) / (2 * a);
      return t is >= 0 and <= 1 ? new(outside.X + dx * t, outside.Y + dy * t) : inside;
    }

    Span<PointF> corners = stackalloc PointF[6];
    var count = Corners(shape, box, corners);
    if (count == 0) {
      // The wave of a document rises above its box in part; a line that ends at its highest point is covered elsewhere.
      var bottom = shape == DiagramNodeShape.Document ? box.Bottom - _Curl - 3 : box.Bottom;
      ReadOnlySpan<PointF> frame = [box.Location, new(box.Right, box.Y), new(box.Right, bottom), new(box.X, bottom)];
      frame.CopyTo(corners);
      count = 4;
    }

    var first = float.MaxValue;
    for (int i = 0, j = count - 1; i < count; j = i++) {
      float ex = corners[i].X - corners[j].X, ey = corners[i].Y - corners[j].Y;
      var cross = dx * ey - dy * ex;
      if (Math.Abs(cross) < 1e-6f)
        continue;

      float px = corners[j].X - outside.X, py = corners[j].Y - outside.Y;
      var t = (px * ey - py * ex) / cross;
      var s = (px * dy - py * dx) / cross;
      if (t is >= 0 and <= 1 && s is >= -0.0001f and <= 1.0001f)
        first = Math.Min(first, t);
    }

    return first <= 1 ? new(outside.X + dx * first, outside.Y + dy * first) : inside;
  }

  public static PointF Center(RectangleF box) => new(box.X + box.Width / 2, box.Y + box.Height / 2);
}
