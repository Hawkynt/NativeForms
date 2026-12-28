using System.Drawing;

namespace Hawkynt.NativeForms.Diagrams.Renderers;

/// <summary>The outlines of <see cref="DiagramNodeShape"/>: how large they are around a text, how they are drawn, where a line meets them.</summary>
internal static class DiagramShapes {
  /// <summary>The height of a cylinder's lid and of a document's wave.</summary>
  private const float _Curl = 8;

  /// <summary>The slant of parallelograms, hexagons and manual input.</summary>
  private const float _Slant = 14;

  /// <summary>The height of the figure of an actor, and of the tab of a package.</summary>
  private const float _Figure = 40, _Tab = 12;

  /// <summary>Whether a shape has a size of its own and its text beside it.</summary>
  public static bool IsSymbol(DiagramNodeShape shape) => SymbolSize(shape) != SizeF.Empty;

  private static SizeF SymbolSize(DiagramNodeShape shape) => shape switch {
    DiagramNodeShape.InitialState => new(18, 18),
    DiagramNodeShape.FinalState => new(22, 22),
    DiagramNodeShape.ShallowHistory or DiagramNodeShape.DeepHistory => new(26, 26),
    DiagramNodeShape.Choice or DiagramNodeShape.MergeNode => new(26, 26),
    DiagramNodeShape.Junction or DiagramNodeShape.Port => new(12, 12),
    DiagramNodeShape.EntryPoint or DiagramNodeShape.ExitPoint or DiagramNodeShape.Interface => new(18, 18),
    DiagramNodeShape.Fork or DiagramNodeShape.Join => new(90, 6),
    DiagramNodeShape.TimeEvent => new(20, 26),
    _ => SizeF.Empty,
  };

  /// <summary>The box a shape needs so that a text of a size stands inside its outline.</summary>
  public static SizeF Around(DiagramNodeShape shape, SizeF text) {
    if (SymbolSize(shape) is { IsEmpty: false } symbol)
      return symbol;

    float width = text.Width + 24, height = text.Height + 16;
    switch (shape) {
      case DiagramNodeShape.Circle: {
        var diameter = MathF.Sqrt(text.Width * text.Width + text.Height * text.Height) + 14;
        return new(diameter, diameter);
      }
      case DiagramNodeShape.Ellipse:
      case DiagramNodeShape.UseCase:
        return new(text.Width * 1.42f + 14, text.Height * 1.42f + 12);
      case DiagramNodeShape.Diamond:
      case DiagramNodeShape.Decision:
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
      case DiagramNodeShape.Package:
        return new(Math.Max(width, 90), height + _Tab);
      case DiagramNodeShape.AcceptEvent:
      case DiagramNodeShape.SendSignal:
        return new(width + _Slant, height);
      case DiagramNodeShape.Actor:
        return new(Math.Max(text.Width + 4, 40), _Figure + 4 + text.Height);
      case DiagramNodeShape.Component:
        return new(width + 28, height + 6);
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
    DiagramNodeShape.Package => RectangleF.FromLTRB(box.X, box.Y + _Tab, box.Right, box.Bottom),
    DiagramNodeShape.AcceptEvent => RectangleF.FromLTRB(box.X + _Slant, box.Y, box.Right, box.Bottom),
    DiagramNodeShape.SendSignal => new(box.X, box.Y, box.Width - _Slant, box.Height),
    DiagramNodeShape.Actor => RectangleF.FromLTRB(box.X, box.Y + _Figure + 4, box.Right, box.Bottom),
    DiagramNodeShape.Component => new(box.X, box.Y, box.Width - 24, box.Height),
    _ => box,
  };

  /// <summary>Draws a shape.</summary>
  public static void Draw(DiagramScene scene, DiagramNodeShape shape, RectangleF box, Color fill, Color stroke, float width = 1.5f) {
    switch (shape) {
      case DiagramNodeShape.Rectangle:
      case DiagramNodeShape.SystemBoundary:
      case DiagramNodeShape.Port:
        scene.Rectangle(box, fill, stroke, width);
        return;
      case DiagramNodeShape.Circle:
      case DiagramNodeShape.Ellipse:
      case DiagramNodeShape.UseCase:
      case DiagramNodeShape.EntryPoint:
      case DiagramNodeShape.Interface:
        scene.Ellipse(box, fill, stroke, width);
        return;
      case DiagramNodeShape.InitialState:
      case DiagramNodeShape.Junction:
        scene.Ellipse(box, stroke, stroke, width);
        return;
      case DiagramNodeShape.FinalState:
        scene.Ellipse(box, fill, stroke, width);
        scene.Ellipse(RectangleF.Inflate(box, -5, -5), stroke);
        return;
      case DiagramNodeShape.ExitPoint: {
        scene.Ellipse(box, fill, stroke, width);
        var reach = box.Width * 0.35f;
        Cross(scene, Center(box), reach, stroke, width);
        return;
      }
      case DiagramNodeShape.ShallowHistory:
      case DiagramNodeShape.DeepHistory: {
        scene.Ellipse(box, fill, stroke, width);
        var middle = Center(box);
        var left = middle.X - (shape == DiagramNodeShape.DeepHistory ? 6.5f : 4);
        scene.Line(new(left, middle.Y - 6), new(left, middle.Y + 6), stroke, width);
        scene.Line(new(left + 8, middle.Y - 6), new(left + 8, middle.Y + 6), stroke, width);
        scene.Line(new(left, middle.Y), new(left + 8, middle.Y), stroke, width);
        if (shape == DiagramNodeShape.DeepHistory) {
          PointF star = new(left + 12, middle.Y - 4);
          scene.Line(new(star.X - 2.5f, star.Y), new(star.X + 2.5f, star.Y), stroke, 1);
          Cross(scene, star, 2, stroke, 1);
        }

        return;
      }
      case DiagramNodeShape.Fork:
      case DiagramNodeShape.Join:
        scene.Rectangle(box, stroke, stroke);
        return;
      case DiagramNodeShape.TimeEvent:
        scene.Polygon([box.Location, new(box.Right, box.Y), new(box.X, box.Bottom), new(box.Right, box.Bottom)], fill, stroke, width);
        return;
      case DiagramNodeShape.Actor:
        scene.HitArea(box);
        Figure(scene, new(box.X + box.Width / 2, box.Y), _Figure, fill, stroke, width);
        return;
      case DiagramNodeShape.Component:
        scene.Rectangle(box, fill, stroke, width);
        ComponentMark(scene, box, fill, stroke);
        return;
      case DiagramNodeShape.DataStore:
        scene.Rectangle(box, fill);
        scene.Line([new(box.Right, box.Y), box.Location, new(box.X, box.Bottom), new(box.Right, box.Bottom)], stroke, width);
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

  /// <summary>Draws a stick figure below a point.</summary>
  public static void Figure(DiagramScene scene, PointF top, float height, Color fill, Color stroke, float width) {
    var head = height * 0.15f;
    float shoulder = top.Y + height * 0.42f, hip = top.Y + height * 0.66f, reach = height * 0.24f;
    scene.Circle(new(top.X, top.Y + head + width / 2), head, fill, stroke, width);
    scene.Line(new(top.X, top.Y + 2 * head + width / 2), new(top.X, hip), stroke, width);
    scene.Line(new(top.X - reach, shoulder), new(top.X + reach, shoulder), stroke, width);
    scene.Line([new(top.X - reach, top.Y + height), new(top.X, hip), new(top.X + reach, top.Y + height)], stroke, width);
  }

  /// <summary>Draws the symbol of a component in the upper right corner of its box.</summary>
  public static void ComponentMark(DiagramScene scene, RectangleF box, Color fill, Color stroke) {
    float x = box.Right - 18, y = box.Y + 5;
    scene.Rectangle(new(x, y, 12, 14), fill, stroke);
    scene.Rectangle(new(x - 4, y + 2, 8, 4), fill, stroke);
    scene.Rectangle(new(x - 4, y + 8, 8, 4), fill, stroke);
  }

  /// <summary>Draws a diagonal cross.</summary>
  public static void Cross(DiagramScene scene, PointF at, float reach, Color color, float width) {
    scene.Line(new(at.X - reach, at.Y - reach), new(at.X + reach, at.Y + reach), color, width);
    scene.Line(new(at.X - reach, at.Y + reach), new(at.X + reach, at.Y - reach), color, width);
  }

  private static int Corners(DiagramNodeShape shape, RectangleF box, Span<PointF> corners) {
    float x = box.X + box.Width / 2, y = box.Y + box.Height / 2;
    var slant = Math.Min(_Slant, box.Width / 3);
    ReadOnlySpan<PointF> points = shape switch {
      DiagramNodeShape.Diamond or DiagramNodeShape.Decision or DiagramNodeShape.Choice or DiagramNodeShape.MergeNode => [new(x, box.Y), new(box.Right, y), new(x, box.Bottom), new(box.X, y)],
      DiagramNodeShape.Triangle => [new(x, box.Y), new(box.Right, box.Bottom), new(box.X, box.Bottom)],
      DiagramNodeShape.Hexagon => [new(box.X + slant, box.Y), new(box.Right - slant, box.Y), new(box.Right, y), new(box.Right - slant, box.Bottom), new(box.X + slant, box.Bottom), new(box.X, y)],
      DiagramNodeShape.Parallelogram => [new(box.X + slant, box.Y), new(box.Right, box.Y), new(box.Right - slant, box.Bottom), new(box.X, box.Bottom)],
      DiagramNodeShape.ManualInput => [new(box.X, box.Y + _Curl), new(box.Right, box.Y), new(box.Right, box.Bottom), new(box.X, box.Bottom)],
      DiagramNodeShape.Package => [box.Location, new(box.X + box.Width * 0.4f, box.Y), new(box.X + box.Width * 0.4f, box.Y + _Tab), new(box.Right, box.Y + _Tab), new(box.Right, box.Bottom), new(box.X, box.Bottom)],
      DiagramNodeShape.AcceptEvent => [box.Location, new(box.Right, box.Y), new(box.Right, box.Bottom), new(box.X, box.Bottom), new(box.X + slant, y)],
      DiagramNodeShape.SendSignal => [box.Location, new(box.Right - slant, box.Y), new(box.Right, y), new(box.Right - slant, box.Bottom), new(box.X, box.Bottom)],
      _ => [],
    };
    points.CopyTo(corners);
    return points.Length;
  }

  /// <summary>Where the way from <paramref name="outside"/> to <paramref name="inside"/> first meets the outline.</summary>
  public static PointF Border(DiagramNodeShape shape, RectangleF box, PointF inside, PointF outside) {
    float dx = inside.X - outside.X, dy = inside.Y - outside.Y;
    if (shape is DiagramNodeShape.Circle or DiagramNodeShape.Ellipse or DiagramNodeShape.UseCase or DiagramNodeShape.InitialState or DiagramNodeShape.FinalState
        or DiagramNodeShape.ShallowHistory or DiagramNodeShape.DeepHistory or DiagramNodeShape.Junction or DiagramNodeShape.EntryPoint or DiagramNodeShape.ExitPoint
        or DiagramNodeShape.Interface) {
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
