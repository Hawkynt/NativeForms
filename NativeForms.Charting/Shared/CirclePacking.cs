#if NATIVEFORMS_DIAGRAMS
namespace Hawkynt.NativeForms.Diagrams;
#else
namespace Hawkynt.NativeForms.Charting;
#endif

/// <summary>
/// Packs circles side by side without overlap around the origin. Converted from d3-hierarchy's
/// packSiblings (ISC, THIRD-PARTY-NOTICE.d3-hierarchy.txt): each circle touches two of the front chain,
/// the pair nearest the middle first.
/// </summary>
internal static class CirclePacking {
  internal sealed class Circle {
    public double X, Y, Radius;
    public Circle Next = null!, Previous = null!;
  }

  /// <summary>Places the circles; returns the radius of the circle around the origin that holds them all.</summary>
  public static double Pack(ReadOnlySpan<Circle> circles) {
    if (circles.Length == 0)
      return 0;

    var a = circles[0];
    (a.X, a.Y) = (0, 0);
    if (circles.Length == 1)
      return a.Radius;

    var b = circles[1];
    a.X = -b.Radius;
    (b.X, b.Y) = (a.Radius, 0);
    if (circles.Length == 2)
      return a.Radius + b.Radius;

    var c = circles[2];
    Place(b, a, c);
    a.Next = c.Previous = b;
    b.Next = a.Previous = c;
    c.Next = b.Previous = a;
    for (var i = 3; i < circles.Length; ++i) {
      c = circles[i];
      Place(a, b, c);

      // The nearest circle on the front chain in the way, by distance along the chain, ahead or behind.
      Circle j = b.Next, k = a.Previous;
      double sj = b.Radius, sk = a.Radius;
      var blocked = false;
      do {
        if (sj <= sk) {
          if (Intersects(j, c)) {
            b = j;
            blocked = true;
            break;
          }

          sj += j.Radius;
          j = j.Next;
        } else {
          if (Intersects(k, c)) {
            a = k;
            blocked = true;
            break;
          }

          sk += k.Radius;
          k = k.Previous;
        }
      } while (!ReferenceEquals(j, k.Next));

      if (blocked) {
        a.Next = b;
        b.Previous = a;
        --i;
        continue;
      }

      c.Previous = a;
      c.Next = b;
      a.Next = b.Previous = b = c;

      // The pair of the chain closest to the middle takes the next circle.
      var best = Score(a);
      while (!ReferenceEquals(c = c.Next, b)) {
        var score = Score(c);
        if (score >= best)
          continue;

        a = c;
        best = score;
      }

      b = a.Next;
    }

    return Center(circles);
  }

  private static void Place(Circle b, Circle a, Circle c) {
    double dx = b.X - a.X, dy = b.Y - a.Y, d2 = dx * dx + dy * dy;
    if (d2 == 0) {
      c.X = a.X + c.Radius;
      c.Y = a.Y;
      return;
    }

    double a2 = (a.Radius + c.Radius) * (a.Radius + c.Radius), b2 = (b.Radius + c.Radius) * (b.Radius + c.Radius);
    if (a2 > b2) {
      var x = (d2 + b2 - a2) / (2 * d2);
      var y = Math.Sqrt(Math.Max(0, b2 / d2 - x * x));
      c.X = b.X - x * dx - y * dy;
      c.Y = b.Y - x * dy + y * dx;
    } else {
      var x = (d2 + a2 - b2) / (2 * d2);
      var y = Math.Sqrt(Math.Max(0, a2 / d2 - x * x));
      c.X = a.X + x * dx - y * dy;
      c.Y = a.Y + x * dy + y * dx;
    }
  }

  private static bool Intersects(Circle a, Circle b) {
    double reach = a.Radius + b.Radius - 1e-6, dx = b.X - a.X, dy = b.Y - a.Y;
    return reach > 0 && reach * reach > dx * dx + dy * dy;
  }

  private static double Score(Circle node) {
    Circle a = node, b = node.Next;
    double ab = a.Radius + b.Radius, dx = (a.X * b.Radius + b.X * a.Radius) / ab, dy = (a.Y * b.Radius + b.Y * a.Radius) / ab;
    return dx * dx + dy * dy;
  }

  /// <summary>Moves the middle towards the farthest circle in ever smaller steps, then the circles around it.</summary>
  private static double Center(ReadOnlySpan<Circle> circles) {
    double x = 0, y = 0, radius = 0;
    for (var step = 0; step <= 200; ++step) {
      Circle farthest = circles[0];
      radius = double.NegativeInfinity;
      foreach (var circle in circles) {
        var reach = Math.Sqrt((circle.X - x) * (circle.X - x) + (circle.Y - y) * (circle.Y - y)) + circle.Radius;
        if (reach <= radius)
          continue;

        radius = reach;
        farthest = circle;
      }

      if (step == 200)
        break;

      double dx = farthest.X - x, dy = farthest.Y - y, distance = Math.Sqrt(dx * dx + dy * dy);
      if (distance == 0)
        break;

      // Towards the farthest point of that circle, not its middle.
      var share = (distance + farthest.Radius) / distance / (step + 2);
      x += dx * share;
      y += dy * share;
    }

    foreach (var circle in circles) {
      circle.X -= x;
      circle.Y -= y;
    }

    return radius;
  }
}
