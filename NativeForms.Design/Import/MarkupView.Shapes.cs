using System.Drawing;
using System.Globalization;
using System.Text;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Design;

/// <summary>The shapes of WPF, their brushes and their geometries (#488). <c>docs/designer.md</c> has the rules.</summary>
internal sealed partial class MarkupView {
  private const string Drawn = "Hawkynt.NativeForms.Drawing.";

  /// <summary>The brushes and geometries whose members the report already has.</summary>
  private readonly HashSet<XamlObject> _looked = new(ReferenceEqualityComparer.Instance);

  /// <summary>Reads a shape, gives the element the size it wants, and returns what its control is set to.</summary>
  private List<string> Shape(ViewElement element, string target, string container) {
    var code = new List<string>();
    var opacity = Math.Clamp(element.Real("Opacity") ?? 1, 0, 1);
    var isPath = element.Kind is not ("Rectangle" or "Ellipse");
    // It measures the shape as the converted window will.
    using var shape = new ShapeBox();
    if (element.Kind == "Ellipse")
      Set("Kind", "ShapeKind.Ellipse");
    else if (isPath) {
      shape.Kind = ShapeKind.Path;
      Set("Kind", "ShapeKind.Path");
      if (this.PathOf(element) is { Length: > 0 } data) {
        shape.Data = data;
        Set("Data", Quote(data));
      }
    }

    if (this.Brush(element, "Fill", opacity) is { } fill)
      Write("Fill", fill.IsGradient, fill.Code, fill.Follows);
    if (this.Brush(element, "Stroke", opacity) is { } stroke) {
      shape.StrokeColor = Color.Black;
      Write("Stroke", false, stroke.Code, stroke.Follows);
    }

    if (element.Real("StrokeThickness") is { } thickness) {
      shape.StrokeThickness = (float)Math.Abs(thickness);
      Set("StrokeThickness", Number(Math.Abs(thickness)));
    }

    var cap = element.Get("StrokeStartLineCap");
    // One setting for both ends; the report has the other one.
    _ = element.GetIf("StrokeEndLineCap", value => value == (cap ?? "Flat"));
    if (cap is not null and not "Flat" && Enum.TryParse<StrokeCap>(cap, out var ends))
      Set("StrokeCap", $"StrokeCap.{shape.StrokeCap = ends}");
    if (element.Get("StrokeLineJoin") is { } join and not "Miter" && Enum.TryParse<StrokeJoin>(join, out var corners))
      Set("StrokeJoin", $"StrokeJoin.{shape.StrokeJoin = corners}");
    if (Lengths(element.GetIf("StrokeDashArray", static text => Lengths(text) is not null)) is { Length: > 0 } dashes)
      Set("DashPattern", $"new float[] {{ {string.Join(", ", dashes.Select(Number))} }}");
    if (element.Kind == "Rectangle")
      foreach (var axis in (string[])["X", "Y"])
        if (element.Real("Radius" + axis) is > 0 and var radius)
          Set("CornerRadius" + axis, Number(radius));
    if (element.Get("Stretch") is { } stretch && stretch != (isPath ? "None" : "Fill") && Enum.TryParse<Stretch>(stretch, out var fills) && (isPath || fills != Stretch.None))
      Set("Stretch", $"Stretch.{shape.Stretch = fills}");

    this.Size(element, shape, container, isPath, Set);
    return code;

    void Set(string member, string value) => code.Add($"{target}.{member} = {value};");

    void Write(string member, bool isGradient, string? value, string? follows) {
      if (follows is not null)
        _follows.Add($"{target}.{member}Color = theme.{follows};");
      else
        Set(isGradient ? member : member + "Color", value!);
    }
  }

  /// <summary>The size a shape wants: a path to its rightmost and lowest point, as in WPF, any other its outline.</summary>
  private void Size(ViewElement element, ShapeBox shape, string container, bool isPath, Action<string, string> set) {
    var line = shape.StrokeColor.A == 0 ? 0 : shape.StrokeThickness;
    if (!isPath) {
      element.NaturalSize = new(Math.Max(1, Up(line)), Math.Max(1, Up(line)));
      return;
    }

    var bounds = shape.MeasurePath();
    if (shape.Stretch != Stretch.None) {
      element.NaturalSize = new(Math.Max(1, Up(bounds.Width)), Math.Max(1, Up(bounds.Height)));
      return;
    }

    // In a canvas the control is only as large as what it shows, also where that is left of the canvas or above it.
    if (container == "Canvas" && !((string[])["Width", "Height", "Canvas.Right", "Canvas.Bottom"]).Any(element.Has) && !bounds.IsEmpty) {
      var corner = new Point((int)Math.Floor(Math.Clamp(bounds.X, -32000f, 32000f)), (int)Math.Floor(Math.Clamp(bounds.Y, -32000f, 32000f)));
      element.NaturalSize = new(Math.Max(1, Up(bounds.Right) - corner.X), Math.Max(1, Up(bounds.Bottom) - corner.Y));
      element.Offset = corner;
      if (corner != Point.Empty)
        set("Origin", Place(corner.X, corner.Y));
      return;
    }

    element.NaturalSize = new(Math.Max(1, Up(bounds.Right)), Math.Max(1, Up(bounds.Bottom)));

    // What is a hair over a whole number is a rounding error of the curves.
    static int Up(float length) => (int)Math.Ceiling(Math.Min(32000, length) - 0.01);
  }

  private static string Number(double value) => ((float)value).ToString("0.######", CultureInfo.InvariantCulture) + "F";

  private static string Plain(double value) => value.ToString("0.######", CultureInfo.InvariantCulture);

  private static string Place(double x, double y) => $"new PointF({Number(x)}, {Number(y)})";

  private static double[]? Lengths(string? text) {
    if (text is null)
      return null;

    var parts = text.Split([',', ' ', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
    var numbers = new double[parts.Length];
    for (var i = 0; i < parts.Length; ++i)
      if (!double.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture, out numbers[i]) || !double.IsFinite(numbers[i]) || numbers[i] < 0)
        return null;
    return numbers;
  }

  /// <summary>A brush as code, or the theme's colour it follows; <see langword="null"/> where there is none or it is no colour and no gradient, which the report then has.</summary>
  private (string? Code, string? Follows, bool IsGradient)? Brush(ViewElement element, string member, double opacity) {
    switch (element.Typed(member)) {
      case Color { A: 0 }:
        element.Accept(member);
        return null;

      case Color colour:
        element.Accept(member);
        return (opacity < 1 ? Shaded(colour, opacity) : this.Shared(element, "Color", Shaded(colour, 1), member), null, false);

      case string follows when element.Colour(member) is string:
        return (null, follows, false);

      case ViewElement { Kind: "SolidColorBrush" } solid when solid.Typed("Color") is Color colour: {
        solid.Accept("Color");
        element.Accept(member);
        var code = Shaded(colour, opacity * Math.Clamp(solid.Real("Opacity") ?? 1, 0, 1));
        this.Look(element, solid, member);
        return (code, null, false);
      }

      case ViewElement { Kind: "LinearGradientBrush" or "RadialGradientBrush" } gradient when this.Gradient(element, gradient, opacity) is { } made:
        if (member == "Fill") {
          element.Accept(member);
          this.Look(element, gradient, member);
          return (made.Code, null, true);
        }

        // An outline has one colour: the gradient's first one, and the report says that there were others.
        return made.First is { } first ? (first, null, false) : null;

      default:
        return null;
    }
  }

  private static string Shaded(Color colour, double opacity) {
    var alpha = (int)Math.Round(colour.A * opacity);
    return alpha == 255 ? Name(colour) : $"Color.FromArgb({alpha}, {colour.R}, {colour.G}, {colour.B})";
  }

  private (string Code, string? First)? Gradient(ViewElement element, ViewElement brush, double opacity) {
    opacity *= Math.Clamp(brush.Real("Opacity") ?? 1, 0, 1);
    var (width, height) = (1.0, 1.0);
    if (brush.GetIf("MappingMode", value => value != "Absolute" || element is { } e && e.Number("Width") > 0 && e.Number("Height") > 0) == "Absolute")
      (width, height) = (element.Number("Width"), element.Number("Height"));
    else if (brush.Has("MappingMode") && brush.Typed("MappingMode") is XamlEnum { Values: ["Absolute"] })
      return null;

    var stops = new List<string>();
    string? first = null;
    foreach (var stop in brush.Children) {
      if (stop.Kind != "GradientStop" || stop.Has("Color") && stop.Typed("Color") is not Color)
        return null;

      var colour = stop.Typed("Color") is Color own ? own : Color.Transparent;
      stop.Accept("Color");
      var code = Shaded(colour, opacity);
      first ??= code;
      stops.Add($", new {Drawn}GradientStop({code}, {Number(stop.Real("Offset") ?? 0)})");
      _converted.Add(stop);
    }

    // The stops can also be a binding or a resource of their own.
    if (stops.Count == 0 && brush.Has("GradientStops"))
      return null;

    var text = brush.Kind == "LinearGradientBrush"
      ? $"new {Drawn}LinearGradientFill({At("StartPoint", 0)}, {At("EndPoint", 1)}"
      : $"new {Drawn}RadialGradientFill({At("Center", 0.5)}, {At("GradientOrigin", 0.5)}, {Number((brush.Real("RadiusX") ?? 0.5) / width)}, {Number((brush.Real("RadiusY") ?? 0.5) / height)}";
    var spread = brush.Get("SpreadMethod") is ("Reflect" or "Repeat") and var method ? $" {{ Spread = {Drawn}GradientSpread.{method} }}" : "";
    return ($"{text}{string.Concat(stops)}){spread}", first);

    string At(string member, double initial) {
      if (brush.Typed(member) is not XamlPoint point)
        return Place(initial, initial);

      brush.Accept(member);
      return Place(point.X / width, point.Y / height);
    }
  }

  /// <summary>Has the report name what a brush or geometry says that was not read: at its own line, or at the element's when it is a resource.</summary>
  private void Look(ViewElement element, ViewElement part, string member) {
    if (part.Written is not { } node)
      return;

    if (!part.IsResource)
      _converted.Add(part);
    else {
      _own?.Take(node);
      resources?.Take(node);
      if (_looked.Add(node))
        foreach (var name in part.Unread)
          this.Record(element.LineOf(member), member, $"Review {name} of the {part.Kind} it refers to.");
    }
  }

  /// <summary>The path of a shape in the mini-language.</summary>
  private string? PathOf(ViewElement element) {
    switch (element.Kind) {
      case "Line":
        return $"M {Plain(element.Real("X1") ?? 0)},{Plain(element.Real("Y1") ?? 0)} L {Plain(element.Real("X2") ?? 0)},{Plain(element.Real("Y2") ?? 0)}";

      case "Polyline" or "Polygon": {
        var rule = element.Get("FillRule") == "Nonzero" ? "F1 " : "";
        var end = element.Kind == "Polygon" ? " Z" : "";
        return element.GetIf("Points", static text => IsPoints(text)) is { } points ? $"{rule}M {Joined(points)}{end}" : null;
      }

      default:
        switch (element.Typed("Data")) {
          case PathGeometry:
            return Joined(element.Get("Data")!);

          case ViewElement geometry when this.Figures(geometry) is { } figures:
            element.Accept("Data");
            this.Look(element, geometry, "Data");
            return geometry.Get("FillRule") == "Nonzero" && figures.Length > 0 ? "F1 " + figures : figures;

          default:
            return null;
        }
    }
  }

  private static bool IsPoints(string text) => PathGeometry.Parse("M " + text) is { Figures.Count: 1 };

  /// <summary>A text on one line.</summary>
  private static string Joined(string text) => string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

  /// <summary>The figures of a geometry written as elements; <see langword="null"/> for one that is no outline of its own, such as a combined one.</summary>
  private string? Figures(ViewElement geometry) {
    switch (geometry.Kind) {
      case "LineGeometry":
        return $"M {At(geometry, "StartPoint")} L {At(geometry, "EndPoint")}";

      // Without its place a rectangle is empty.
      case "RectangleGeometry" when !geometry.Has("Rect"):
        return "";

      case "RectangleGeometry": {
        if (geometry.Typed("Rect") is not XamlRect { IsEmpty: false } rect)
          return null;

        geometry.Accept("Rect");
        var (x, y) = (Math.Min(geometry.Real("RadiusX") ?? 0, rect.Width / 2), Math.Min(geometry.Real("RadiusY") ?? 0, rect.Height / 2));
        var (right, bottom) = (rect.X + rect.Width, rect.Y + rect.Height);
        if (x <= 0 || y <= 0)
          return $"M {Plain(rect.X)},{Plain(rect.Y)} H {Plain(right)} V {Plain(bottom)} H {Plain(rect.X)} Z";

        var arc = $"A {Plain(x)},{Plain(y)} 0 0 1";
        return $"M {Plain(rect.X + x)},{Plain(rect.Y)} H {Plain(right - x)} {arc} {Plain(right)},{Plain(rect.Y + y)} V {Plain(bottom - y)} {arc} {Plain(right - x)},{Plain(bottom)}"
          + $" H {Plain(rect.X + x)} {arc} {Plain(rect.X)},{Plain(bottom - y)} V {Plain(rect.Y + y)} {arc} {Plain(rect.X + x)},{Plain(rect.Y)} Z";
      }

      case "EllipseGeometry": {
        var center = geometry.Typed("Center") is XamlPoint point ? point : default;
        geometry.Accept("Center");
        var (x, y) = (geometry.Real("RadiusX") ?? 0, geometry.Real("RadiusY") ?? 0);
        var arc = $"A {Plain(x)},{Plain(y)} 0 0 1";
        return $"M {Plain(center.X + x)},{Plain(center.Y)} {arc} {Plain(center.X - x)},{Plain(center.Y)} {arc} {Plain(center.X + x)},{Plain(center.Y)} Z";
      }

      case "GeometryGroup": {
        var parts = new List<string>();
        foreach (var child in geometry.Children) {
          if (this.Figures(child) is not { } part)
            return null;
          _converted.Add(child);
          parts.Add(part);
        }

        return string.Join(' ', parts);
      }

      case "PathGeometry": {
        if (geometry.Typed("Figures") is PathGeometry)
          return Joined(geometry.Get("Figures")!);

        var figures = new StringBuilder();
        foreach (var figure in geometry.Children) {
          if (figure.Kind != "PathFigure")
            return null;

          _converted.Add(figure);
          figures.Append(figures.Length == 0 ? "M " : " M ").Append(At(figure, "StartPoint"));
          foreach (var segment in figure.Children) {
            if (Segment(segment) is not { } written)
              return null;
            _converted.Add(segment);
            figures.Append(' ').Append(written);
          }

          if (figure.Get("IsClosed") == "True")
            figures.Append(" Z");
        }

        return figures.ToString();
      }

      default:
        return null;
    }

    static string At(ViewElement element, string member) {
      var point = element.Typed(member) is XamlPoint own ? own : default;
      element.Accept(member);
      return $"{Plain(point.X)},{Plain(point.Y)}";
    }

    static string? Segment(ViewElement segment) => segment.Kind switch {
      "LineSegment" => $"L {At(segment, "Point")}",
      "BezierSegment" => $"C {At(segment, "Point1")} {At(segment, "Point2")} {At(segment, "Point3")}",
      "QuadraticBezierSegment" => $"Q {At(segment, "Point1")} {At(segment, "Point2")}",
      "PolyLineSegment" => Points(segment, "L", 1),
      "PolyBezierSegment" => Points(segment, "C", 3),
      "PolyQuadraticBezierSegment" => Points(segment, "Q", 2),
      "ArcSegment" => Arc(segment),
      _ => null,
    };

    // WPF leaves out points that are too few for a curve.
    static string? Points(ViewElement segment, string command, int group) {
      if (!segment.Has("Points"))
        return "";

      if (segment.GetIf("Points", IsPoints) is not { } text || PathGeometry.Parse("M " + text) is not { Figures: [var figure] })
        return null;

      var points = figure.Segments.Select(static s => s.End).Prepend(figure.Start).ToArray();
      return string.Join(' ', points.Chunk(group).Where(c => c.Length == group).Select(c => $"{command} {string.Join(' ', c.Select(static p => $"{Plain(p.X)},{Plain(p.Y)}"))}"));
    }

    static string Arc(ViewElement segment) {
      var size = segment.GetIf("Size", static text => XamlValues.Point(text) is not null) is { } text ? XamlValues.Point(text)!.Value : default;
      var (large, clockwise) = (segment.Get("IsLargeArc") == "True" ? 1 : 0, segment.Get("SweepDirection") == "Clockwise" ? 1 : 0);
      return $"A {Plain(size.X)},{Plain(size.Y)} {Plain(segment.Real("RotationAngle") ?? 0)} {large} {clockwise} {At(segment, "Point")}";
    }
  }
}
