using System.Drawing;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;
using Hawkynt.NativeForms.WinForms.Drawing;
using G = Hawkynt.NativeForms.WinForms.Drawing;

namespace Hawkynt.NativeForms.Tests;


/// <summary>
/// #768: the paths, outlines, warps, line caps and region data of the compatibility package against what GDI+ 10.0.26100
/// made on Windows Server 2025 (<c>Fixtures/GdiPlus/paths.txt</c>): the same points, to a few thousandths of a unit, and
/// exactly the same types and bytes. Bit 40 on a stroked cap's inner points, an undocumented mark GDI+ leaves there, is
/// passed over.
/// </summary>
[TestFixture]
[NonParallelizable]
internal sealed class WinFormsPathOutlineTests {
  private static readonly Dictionary<string, List<string>> Capture = Read();

  private static Dictionary<string, List<string>> Read() {
    var sections = new Dictionary<string, List<string>>();
    List<string> current = [];
    foreach (var line in File.ReadLines(Path.Combine(TestContext.CurrentContext.TestDirectory, "Fixtures", "GdiPlus", "paths.txt")))
      if (line.StartsWith("## ", StringComparison.Ordinal))
        sections[line[3..]] = current = [];
      else if (!line.StartsWith('#'))
        current.Add(Regex.Replace(Regex.Replace(line, @"(!\w+): [^.]*\.( \(Parameter '\w+'\))?", "$1"), ":([4c])(?=[0-9a-f]( |$))", static m => m.Groups[1].Value == "4" ? ":0" : ":8"));
    return sections;
  }

  private static readonly PointF[] Zigzag = [new(5, 50), new(20, 10), new(45, 60), new(70, 5), new(90, 40)];

  private static readonly (string Name, Action<GraphicsPath> Add)[] Shapes = [
    ("ellipse", static p => p.AddEllipse(10, 20, 60, 40)),
    ("circle", static p => p.AddEllipse(3.5f, 4.25f, 11, 11)),
    ("ellipse0", static p => p.AddEllipse(10, 20, 0, 40)),
    ("ellipseneg", static p => p.AddEllipse(40, 20, -30, 10)),
    ("arc90", static p => p.AddArc(10, 20, 60, 40, 0, 90)),
    ("arc30", static p => p.AddArc(10, 20, 60, 40, 30, 200)),
    ("arcneg", static p => p.AddArc(10, 20, 60, 40, 45, -100)),
    ("arc360", static p => p.AddArc(10, 20, 60, 40, 10, 360)),
    ("arc400", static p => p.AddArc(10, 20, 60, 40, 10, -400)),
    ("arc0", static p => p.AddArc(10, 20, 60, 40, 10, 0)),
    ("arccircle", static p => p.AddArc(10, 20, 40, 40, 200, 170)),
    ("arcsmall", static p => p.AddArc(10, 20, 40, 40, 0, 1)),
    ("arcempty", static p => p.AddArc(10, 20, 0, 40, 0, 90)),
    ("arcbig", static p => p.AddArc(10, 20, 60, 40, 700, 91)),
    ("arcs", static p => { p.AddArc(0, 0, 10, 10, 180, 90); p.AddArc(30, 0, 10, 10, 270, 90); p.AddArc(30, 20, 10, 10, 0, 90); p.AddArc(0, 20, 10, 10, 90, 90); p.CloseFigure(); }),
    ("arcjoined", static p => { p.AddLine(0, 0, 70, 40); p.AddArc(10, 20, 60, 40, 0, 90); p.AddLine(40, 60, 1, 1); }),
    ("pie", static p => p.AddPie(10, 20, 60, 40, 30, 100)),
    ("pie360", static p => p.AddPie(10, 20, 60, 40, 30, 360)),
    ("pie0", static p => p.AddPie(10, 20, 60, 40, 30, 0)),
    ("rounded", static p => p.AddRoundedRectangle(new RectangleF(5, 6, 50, 30), new SizeF(12, 8))),
    ("rounded0", static p => p.AddRoundedRectangle(new RectangleF(5, 6, 50, 30), new SizeF(0, 0))),
    ("roundedbig", static p => p.AddRoundedRectangle(new RectangleF(5, 6, 50, 30), new SizeF(80, 80))),
    ("curve", static p => p.AddCurve(Zigzag)),
    ("curve1", static p => p.AddCurve(Zigzag, 1f)),
    ("curve0", static p => p.AddCurve(Zigzag, 0f)),
    ("curvepart", static p => p.AddCurve(Zigzag, 1, 2, 0.5f)),
    ("curve2", static p => p.AddCurve(Zigzag[..2])),
    ("curveone", static p => p.AddCurve(Zigzag[..1])),
    ("closed", static p => p.AddClosedCurve(Zigzag)),
    ("closed3", static p => p.AddClosedCurve(Zigzag[..3], 0.8f)),
    ("closed2", static p => p.AddClosedCurve(Zigzag[..2])),
    ("bezier", static p => p.AddBezier(1, 2, 30, 40, 50, -20, 60, 30)),
    ("beziers", static p => p.AddBeziers(Zigzag[0], Zigzag[1], Zigzag[2], Zigzag[3])),
    ("beziersbad", static p => p.AddBeziers(Zigzag)),
    ("beziersjoined", static p => { p.AddLine(0, 0, 5, 50); p.AddBeziers(Zigzag[0], Zigzag[1], Zigzag[2], Zigzag[3]); }),
    ("line", static p => p.AddLine(1, 2, 1, 2)),
    ("lines", static p => { p.AddLine(1, 2, 3, 4); p.AddLine(3, 4, 3, 4); p.AddLine(5, 6, 7, 8); }),
    ("linesrep", static p => p.AddLines(new PointF[] { new(1, 1), new(1, 1), new(2, 2), new(2, 2) })),
    ("linesone", static p => p.AddLines(Zigzag[..1])),
    ("linesnone", static p => p.AddLines(Zigzag[..0])),
    ("rect", static p => p.AddRectangle(new RectangleF(1, 2, 3, 4))),
    ("rect0", static p => p.AddRectangle(new RectangleF(1, 2, 0, 4))),
    ("rectneg", static p => p.AddRectangle(new RectangleF(10, 20, -3, -4))),
    ("polygon", static p => p.AddPolygon(Zigzag)),
    ("polygonclosed", static p => p.AddPolygon(new PointF[] { Zigzag[0], Zigzag[1], Zigzag[2], Zigzag[0] })),
    ("polygon2", static p => p.AddPolygon(Zigzag[..2])),
    ("polygon3same", static p => p.AddPolygon(new PointF[] { Zigzag[0], Zigzag[1], Zigzag[0] })),
    ("mixed", static p => { p.AddLine(0, 0, 10, 0); p.AddRectangle(new Rectangle(1, 1, 5, 5)); p.AddLine(20, 20, 30, 30); p.CloseFigure(); p.CloseFigure(); p.AddLine(50, 50, 60, 60); p.StartFigure(); p.StartFigure(); p.AddEllipse(1, 1, 4, 4); }),
    ("closeall", static p => { p.AddLine(0, 0, 10, 0); p.StartFigure(); p.AddLine(20, 20, 30, 30); p.StartFigure(); p.AddLine(50, 50, 60, 60); p.CloseAllFigures(); p.AddLine(1, 1, 2, 2); }),
    ("path", static p => { using var q = new GraphicsPath(); q.AddLine(5, 5, 9, 9); q.AddLine(9, 9, 1, 9); q.StartFigure(); q.AddLine(40, 40, 50, 50); p.AddLine(0, 0, 10, 0); p.AddPath(q, true); }),
    ("pathoff", static p => { using var q = new GraphicsPath(); q.AddLine(5, 5, 9, 9); p.AddLine(0, 0, 10, 0); p.AddPath(q, false); p.AddLine(3, 3, 4, 4); }),
    ("pathsame", static p => { using var q = new GraphicsPath(); q.AddLine(10, 0, 9, 9); p.AddLine(0, 0, 10, 0); p.AddPath(q, true); }),
    ("pathclosed", static p => { using var q = new GraphicsPath(); q.AddRectangle(new Rectangle(5, 5, 4, 4)); p.AddLine(0, 0, 10, 0); p.AddPath(q, true); }),
    ("pathafterclosed", static p => { using var q = new GraphicsPath(); q.AddLine(5, 5, 9, 9); p.AddRectangle(new Rectangle(0, 0, 10, 10)); p.AddPath(q, true); }),
    ("pathempty", static p => { using var q = new GraphicsPath(); p.AddLine(0, 0, 10, 0); p.AddPath(q, true); }),
    ("pathself", static p => { p.AddLine(0, 0, 10, 0); p.AddPath(p, false); }),
  ];

  // ---- as the capture writes it ---------------------------------------------------------------------

  private static string F(float value) => value.ToString("R", CultureInfo.InvariantCulture);
  private static string R(RectangleF r) => $"{F(r.X)},{F(r.Y)},{F(r.Width)},{F(r.Height)}";

  private static string Text(GraphicsPath path) {
    if (path.PointCount == 0)
      return "empty";

    var types = path.PathTypes;
    return string.Join(" ", path.PathPoints.Select((p, i) => $"{F(p.X)},{F(p.Y)}:{types[i]:x2}"));
  }

  private static string Try(Func<string> make) {
    try {
      return make();
    } catch (Exception e) {
      return $"!{e.GetType().Name}";
    }
  }

  private static string Shape(Action<GraphicsPath> add, Func<GraphicsPath, string> say) => Try(() => {
    using var path = new GraphicsPath();
    add(path);
    return say(path);
  });

  /// <summary>Whether two lines hold the same words, with numbers that differ by no more than the tolerance.</summary>
  private static bool Same(string expected, string actual, float tolerance) {
    static string[] Words(string line) => line.Split([' ', ',', ':', '{', '}', '='], StringSplitOptions.RemoveEmptyEntries);

    var (a, b) = (Words(expected), Words(actual));
    return a.Length == b.Length && a.Zip(b).All(pair => pair.First == pair.Second
      || (float.TryParse(pair.First, NumberStyles.Float, CultureInfo.InvariantCulture, out var x) && float.TryParse(pair.Second, NumberStyles.Float, CultureInfo.InvariantCulture, out var y) && MathF.Abs(x - y) <= tolerance));
  }

  private static void AreCaptured(string section, IEnumerable<string> lines, float tolerance = 0.001f) => AreCaptured(Capture[section], lines, tolerance);

  private static void AreCaptured(List<string> expected, IEnumerable<string> lines, float tolerance) {
    var actual = lines.ToList();
    Assert.Multiple(() => {
      Assert.That(actual, Has.Count.EqualTo(expected.Count));
      foreach (var (want, got) in expected.Zip(actual))
        if (!Same(want, got, tolerance))
          Assert.Fail($"GDI+: {want}\nhere: {got}");
    });
  }

  private static Matrix Skew() => new(1.5f, 0.25f, 0, 2, 3, 4);

  // ---- paths ----------------------------------------------------------------------------------------

  [Test]
  public void Given_EveryKindOfFigure_When_Added_Then_ThePathHasGdiPlusPointsAndTypes()
    => AreCaptured("shapes", Shapes.Select(static s => $"{s.Name} {Shape(s.Add, Text)}"));

  [Test]
  public void Given_Curves_When_Flattened_Then_TheChordsEndWhereGdiPlusEndsThem() => AreCaptured("flats", (
    from shape in Shapes
    where shape.Name is "ellipse" or "circle" or "arc30" or "arcneg" or "rounded" or "curve" or "closed" or "bezier" or "arcjoined"
    from flatness in new[] { 0.25f, 1f, 0.05f }
    from mapped in new[] { false, true }
    select $"{shape.Name} {F(flatness)} {mapped} " + Shape(shape.Add, p => {
      p.Flatten(mapped ? Skew() : null, flatness);
      return Text(p);
    })).Concat([
    "line " + Shape(static p => p.AddLine(0.03f, 0.1f, 5.77f, 9.99f), static p => Flat(p, 1)),
    "default " + Shape(static p => p.AddEllipse(10, 20, 60, 40), static p => Flat(p, 0.25f)),
    "big " + Shape(static p => p.AddBezier(0, 0, 3000, 100, -200, 2500, 2800, 2600), static p => Flat(p, 0.25f)),
  ]));

  private static string Flat(GraphicsPath path, float flatness) {
    path.Flatten(null, flatness);
    return Text(path);
  }

  [Test]
  public void Given_AMatrixAndAPen_When_BoundsAreAsked_Then_TheyLeaveGdiPlusRoom() => AreCaptured("bounds", Shapes.Select(static s => $"{s.Name} " + Shape(s.Add, static p => {
    var (wide, arrow) = (new Pen(Color.Black, 5), new Pen(Color.Black, 3) { EndCap = LineCap.ArrowAnchor });
    return $"{R(p.GetBounds())} {R(p.GetBounds(Skew()))} {R(p.GetBounds(null, wide))} {R(p.GetBounds(Skew(), arrow))} {p.GetLastPoint()}";
  })), 0.02f);

  [Test]
  public void Given_AReversedPath_When_ALineIsAdded_Then_ItGoesOnAsInGdiPlus() => AreCaptured("reverse",
    from shape in Shapes
    where shape.Name is "arc30" or "mixed" or "closeall" or "arcjoined" or "ellipse" or "pathoff"
    select $"{shape.Name} " + Shape(shape.Add, static p => {
      p.Reverse();
      p.AddLine(100, 100, 110, 110);
      return Text(p);
    }));

  [Test]
  public void Given_PointTypes_When_APathIsMadeOfThem_Then_OnlyRealFiguresAreTaken() => AreCaptured("types", Capture["types"].Select(static line => {
    var hex = line[..line.IndexOf(' ')];
    var types = Convert.FromHexString(hex);
    PointF[] points = [new(0, 0), new(3, 1), new(6, 4), new(9, 9), new(12, 16), new(15, 25)];
    return $"{hex} " + Try(() => Text(new(points[..types.Length], types)));
  }));

  [Test]
  public void Given_AMatrix_When_ThePathIsTransformed_Then_ItsCurvesMoveWithIt() {
    var ellipse = new GraphicsPath();
    ellipse.AddEllipse(1, 2, 30, 20);
    ellipse.Transform(new(1.5f, 0.25f, 0.5f, 2, 3, 4));
    var line = new GraphicsPath();
    line.AddLine(0, 0, 10, 10);
    line.Transform(new(1.5f, 0.25f, 0.5f, 2, 3, 4));
    line.AddLine(1, 1, 2, 2);
    AreCaptured("transform", [Text(ellipse), $"visible {ellipse.IsVisible(20, 30)}{ellipse.IsVisible(3, 5)}", Text(line)]);
  }

  // ---- the iterator ---------------------------------------------------------------------------------

  private static GraphicsPath Marked() {
    var p = new GraphicsPath();
    p.AddRectangle(new Rectangle(0, 0, 10, 10));
    p.SetMarkers();
    p.AddLine(20, 0, 30, 0);
    p.AddLine(30, 0, 30, 10);
    p.SetMarkers();
    p.StartFigure();
    p.AddBezier(40, 0, 45, 10, 50, 10, 55, 0);
    p.CloseFigure();
    p.AddLine(0, 50, 10, 60);
    return p;
  }

  [Test]
  public void Given_FiguresAndMarkers_When_Iterated_Then_TheRunsAreGdiPlusOwn() {
    AreCaptured("iterator", Walk());

    static IEnumerable<string> Walk() {
      using var path = Marked();
      yield return $"path {Text(path)}";
      using var it = new GraphicsPathIterator(path);
      yield return $"count {it.Count} sub {it.SubpathCount} curve {it.HasCurve()}";
      for (var i = 0; i < 6; ++i)
        yield return $"sub {it.NextSubpath(out var s, out var e, out var closed)} {s} {e} {closed}";
      it.Rewind();
      for (var i = 0; i < 5; ++i)
        yield return $"marker {it.NextMarker(out var s, out var e)} {s} {e}";
      it.Rewind();
      for (var i = 0; i < 5; ++i) {
        using var part = new GraphicsPath();
        yield return $"markerpath {it.NextMarker(part)} {Text(part)}";
      }

      it.Rewind();
      for (var i = 0; i < 5; ++i) {
        using var part = new GraphicsPath();
        yield return $"subpath {it.NextSubpath(part, out var closed)} {closed} {Text(part)}";
      }

      it.Rewind();
      for (var i = 0; i < 6; ++i) {
        it.NextSubpath(out _, out _, out _);
        for (var j = 0; j < 3; ++j)
          yield return $"type {it.NextPathType(out var type, out var s, out var e)} {type} {s} {e}";
      }

      it.Rewind();
      for (var i = 0; i < 4; ++i)
        yield return $"typeonly {it.NextPathType(out var type, out var s, out var e)} {type} {s} {e}";

      var (points, types) = (new PointF[it.Count], new byte[it.Count]);
      yield return $"enum {it.Enumerate(ref points, ref types)} {Convert.ToHexString(types).ToLowerInvariant()}";
      yield return $"copy {it.CopyData(ref points, ref types, 2, 5)} {string.Join(" ", points.Take(6))} {Convert.ToHexString(types).ToLowerInvariant()}";
      string Copy(int from, int to) => Try(() => $"{it.CopyData(ref points, ref types, from, to)}");
      yield return $"copybad {Copy(5, 2)} {Copy(0, 99)} {Copy(-1, 2)}";
      string Enumerate(int pointCount, int typeCount) => Try(() => {
        var (p, t) = (new PointF[pointCount], new byte[typeCount]);
        return $"{it.Enumerate(ref p, ref t)}";
      });
      yield return $"enumbad {Enumerate(2, 2)}{Enumerate(2, 3)}";
      using var none = new GraphicsPathIterator(null);
      yield return $"null {none.Count} {none.SubpathCount} {none.HasCurve()} {none.NextSubpath(out _, out _, out _)} {none.NextMarker(out _, out _)}";
      path.ClearMarkers();
      yield return $"cleared {Text(path)}";
      using var empty = new GraphicsPath();
      empty.SetMarkers();
      yield return $"empty {Text(empty)}";
      using var flat = Marked();
      flat.Flatten();
      yield return $"flat {Text(flat)}";
      using var reversed = Marked();
      reversed.Reverse();
      yield return $"reversed {Text(reversed)}";
    }
  }

  // ---- outlines -------------------------------------------------------------------------------------

  private static GraphicsPath Line(params PointF[] points) {
    var path = new GraphicsPath();
    path.AddLines(points);
    return path;
  }

  private static GraphicsPath Widened(string name) {
    switch (name) {
      case "line": return Line(new(10, 20), new(50, 20));
      case "bend": return Line(new(10, 10), new(50, 10), new(50, 50));
      case "sharp": return Line(new(10, 30), new(50, 30), new(12, 40));
      default:
        var path = new GraphicsPath();
        if (name == "rect")
          path.AddRectangle(new Rectangle(15, 15, 30, 20));
        else
          path.AddBezier(10, 10, 20, 60, 40, 60, 50, 10);
        return path;
    }
  }

  private static Pen WidePen(string name) => name switch {
    "w1" => new(Color.Black, 1),
    "w0" => new(Color.Black, 0.2f),
    "bevel" => new(Color.Black, 6) { LineJoin = LineJoin.Bevel },
    "round" => new(Color.Black, 6) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round },
    "square" => new(Color.Black, 6) { StartCap = LineCap.Square, EndCap = LineCap.Triangle },
    "arrow" => new(Color.Black, 4) { StartCap = LineCap.RoundAnchor, EndCap = LineCap.ArrowAnchor },
    "anchors" => new(Color.Black, 4) { StartCap = LineCap.SquareAnchor, EndCap = LineCap.DiamondAnchor },
    "dash" => new(Color.Black, 4) { DashStyle = DashStyle.Dash },
    "clip" => new(Color.Black, 6) { LineJoin = LineJoin.MiterClipped, MiterLimit = 2 },
    "miter2" => new(Color.Black, 6) { MiterLimit = 2 },
    "inset" => new(Color.Black, 6) { Alignment = PenAlignment.Inset },
    "compound" => new(Color.Black, 8) { CompoundArray = [0, 0.25f, 0.5f, 1] },
    _ => new(Color.Black, 6),
  };

  private static string Outline(GraphicsPath path, Pen pen) => Try(() => {
    path.Widen(pen);
    return Text(path);
  });

  [Test]
  public void Given_APen_When_APathIsWidened_Then_TheOutlineIsGdiPlusOwn() => AreCaptured("widen", Capture["widen"].Select(static line => {
    var words = line.Split(' ');
    if (words[0] == "matrix") {
      var bend = Widened("bend");
      bend.Widen(WidePen("w6"), new(2, 0, 0, 1, 3, 4), 0.25f);
      return $"matrix {Text(bend)}";
    }

    return words[0] == "empty"
      ? $"empty {Outline(new(), Pens.Black)} null {Outline(Widened("line"), null!)}"
      : $"{words[0]} {words[1]} {Hawkynt.NativeForms.Drawing.FillMode.Winding} {Outline(Widened(words[0]), WidePen(words[1]))}";
  }));

  [Test]
  public void Given_AnArrowCap_When_ALineIsWidened_Then_TheArrowIsGdiPlusOwn() {
    AreCaptured("caps", Arrows());

    static IEnumerable<string> Arrows() {
      foreach (var (width, height, filled, inset) in new[] { (4f, 6f, true, 0f), (4f, 6f, false, 0f), (4f, 6f, true, 2f), (3f, 3f, true, 0f) })
        foreach (var pen in new[] { 1f, 2f, 5f }) {
          using var cap = new AdjustableArrowCap(width, height, filled) { MiddleInset = inset };
          yield return $"cap {width} {height} {filled} {inset} base={cap.BaseCap} bi={F(cap.BaseInset)} join={cap.StrokeJoin} scale={cap.WidthScale} mi={cap.MiddleInset}";
          foreach (var line in new[] { Line(new(10, 32), new(54, 32)), Line(new(10, 10), new(50, 40)) })
            yield return $"widen {Outline(line, new(Color.Black, pen) { CustomEndCap = cap })}";
        }
    }
  }

  private static CustomLineCap Cap(string name) {
    using var vee = Line(new(-3, -2), new(0, 3), new(3, -2));
    using var ellipse = new GraphicsPath();
    ellipse.AddEllipse(-2, -4, 4, 4);
    switch (name) {
      case "fill":
        vee.CloseFigure();
        return new(vee, null);
      case "stroke": return new(null, vee);
      case "strokebase":
        var cap = new CustomLineCap(null, vee, LineCap.Round, 2) { StrokeJoin = LineJoin.Round, WidthScale = 0.5f };
        cap.SetStrokeCaps(LineCap.Round, LineCap.Square);
        return cap;
      case "fillbase": return new(ellipse, null, LineCap.Square, 1) { WidthScale = 2 };
      case "both": return new(ellipse, Line(new(-5, 0), new(5, 0)));
      default: return new(vee, null);
    }
  }

  [Test]
  public void Given_ACustomCap_When_ALineIsWidened_Then_TheFigureIsGdiPlusOwn() => AreCaptured("custom", Capture["custom"].Select(static text => {
    var words = text.Split(' ');
    switch (words[0]) {
      case "accept":
        PointF[] polygon = words[1] switch {
          "yaxis" => [new(0, -1), new(2, -3), new(-2, -3)],
          "above" => [new(0, 1), new(2, 3), new(-2, 3)],
          "right" => [new(1, -1), new(2, -3), new(3, -3)],
          _ => [new(0, 0), new(2, 3), new(3, 3)],
        };
        using (var path = new GraphicsPath()) {
          path.AddPolygon(polygon);
          return $"accept {words[1]} {Try(() => $"ok {new CustomLineCap(path, null).BaseInset}")} {Try(() => $"ok {new CustomLineCap(null, path).BaseInset}")}";
        }
      case "base": return $"base {words[1]} {new CustomLineCap(null, Line(new(0, 0), new(0, 3)), Enum.Parse<LineCap>(words[1])).BaseCap}";
      case "cap": {
        var cap = Enum.Parse<LineCap>(words[1]);
        return $"cap {words[1]} {words[2]} {Outline(Line(new(30, 30), new(90, 30)), new(Color.Black, float.Parse(words[2], CultureInfo.InvariantCulture)) { StartCap = cap, EndCap = cap })}";
      }
      case "dash": return $"dash {words[1]} " + Outline(Line(new(10, 30), new(90, 30)), new(Color.Black, 6) {
        DashStyle = DashStyle.DashDot, DashCap = Enum.Parse<DashCap>(words[1]), StartCap = LineCap.Round, EndCap = LineCap.ArrowAnchor, DashOffset = 1,
      });
      case "arrowprops":
        var arrow = new AdjustableArrowCap(4, 6) { Width = 8, Height = 2 };
        var inset = F(arrow.BaseInset);
        arrow.Filled = false;
        arrow.MiddleInset = 1;
        return $"arrowprops {inset} {F(arrow.BaseInset)} {arrow.BaseCap} {((AdjustableArrowCap)arrow.Clone()).Width}";
      case "arrowneg":
        var (negative, none) = (new AdjustableArrowCap(-4, 6), new AdjustableArrowCap(0, 0));
        return $"arrowneg {negative.Width} {F(negative.BaseInset)} zero {none.Width} {none.BaseInset}";
      default:
        return $"{words[0]} {words[1]} {words[2]} " + Try(() => {
          using var cap = Cap(words[0]);
          var pen = new Pen(Color.Black, float.Parse(words[1], CultureInfo.InvariantCulture));
          if (words[2] == "True")
            pen.CustomStartCap = cap;
          else
            pen.CustomEndCap = cap;
          return $"{cap.BaseCap} {F(cap.BaseInset)} {Outline(Line(new(30, 30), new(90, 30)), pen)}";
        });
    }
  }));

  [Test]
  public void Given_ThePenKeepsItsCap_When_TheCapOrThePenChanges_Then_OnlyThatOneDoes() {
    var cap = new AdjustableArrowCap(2, 2);
    var pen = new Pen(Color.Black);
    Assert.Throws<ArgumentException>(() => _ = pen.CustomEndCap);
    pen.CustomEndCap = cap;
    cap.Width = 9;
    var copy = (Pen)pen.Clone();
    Assert.Multiple(() => {
      Assert.That(pen.EndCap, Is.EqualTo(LineCap.Custom));
      Assert.That(((AdjustableArrowCap)pen.CustomEndCap).Width, Is.EqualTo(2));
      Assert.That(pen.CustomEndCap, Is.Not.SameAs(pen.CustomEndCap));
    });

    pen.EndCap = LineCap.Flat;
    Assert.Throws<ArgumentException>(() => _ = pen.CustomEndCap);
    Assert.That(copy.CustomEndCap, Is.InstanceOf<AdjustableArrowCap>());
    Assert.Throws<ArgumentException>(() => Pens.Black.CustomEndCap = cap);
  }

  [Test]
  public void Given_StrokeCapsAndABaseCap_Then_AnAnchorIsRefusedAsInGdiPlus() {
    using var cap = new CustomLineCap(null, Line(new(0, 0), new(0, 3)), LineCap.Round, 1.5f);
    cap.SetStrokeCaps(LineCap.Round, LineCap.Triangle);
    cap.GetStrokeCaps(out var start, out var end);
    Assert.Multiple(() => {
      Assert.That((start, end, cap.BaseCap, cap.BaseInset), Is.EqualTo((LineCap.Round, LineCap.Triangle, LineCap.Round, 1.5f)));
      Assert.Throws<ArgumentException>(() => cap.SetStrokeCaps(LineCap.ArrowAnchor, LineCap.Flat));
      Assert.Throws<ArgumentException>(() => cap.BaseCap = LineCap.ArrowAnchor);
      Assert.Throws<ArgumentException>(() => _ = new CustomLineCap(null, null));
    });
  }

  [TestCase]
  [TestCase(0f)]
  [TestCase(0f, 1f, 0.5f)]
  [TestCase(0.5f, 0.2f)]
  [TestCase(0f, 2f)]
  [TestCase(-1f, 1f)]
  public void Given_AnImpossibleCompoundArray_Then_ItIsRefused(params float[] lines) {
    var pen = new Pen(Color.Black, 10);
    Assert.Throws<ArgumentException>(() => pen.CompoundArray = lines);
    Assert.That(pen.CompoundArray, Is.Empty);
  }

  // ---- drawn ----------------------------------------------------------------------------------------

  private static RecordingGraphics Drawn(Action<Graphics> draw) {
    var recording = new RecordingGraphics();
    using var g = new Graphics(recording);
    draw(g);
    return recording;
  }


  [Test]
  public void Given_AnArrowAnchor_When_ALineIsDrawn_Then_TheLineStopsUnderTheFilledArrow() {
    var drawn = Drawn(static g => g.DrawLine(new Pen(Color.Red, 4) { EndCap = LineCap.ArrowAnchor }, 10, 30, 90, 30)).Operations;
    Assert.That(string.Join("\n", drawn), Is.EqualTo("polyline #FFFF0000 10,30 86,30 t4\nfillpath #FFFF0000 90,30 83,34 83,26 Winding"));
  }

  [Test]
  public void Given_ACustomCap_When_AnOpenPathIsDrawn_Then_EveryFigureGetsIt() {
    using var cap = new AdjustableArrowCap(4, 6);
    using var path = Line(new(10, 30), new(90, 30));
    path.StartFigure();
    path.AddLine(10, 60, 90, 60);
    var drawn = Drawn(g => g.DrawPath(new Pen(Color.Red, 2) { CustomStartCap = cap }, path)).Operations;
    Assert.That(string.Join("\n", drawn), Is.EqualTo("polyline #FFFF0000 13,30 90,30 t2\nfillpath #FFFF0000 22,34 10,30 22,26 Winding\npolyline #FFFF0000 13,60 90,60 t2\nfillpath #FFFF0000 22,64 10,60 22,56 Winding"));
  }

  [Test]
  public void Given_ACompoundPen_When_ARectangleIsDrawn_Then_ItsLinesRunSideBySide() {
    var drawn = Drawn(static g => g.DrawRectangle(new Pen(Color.Red, 8) { CompoundArray = [0, 0.25f, 0.75f, 1] }, 20, 20, 40, 40)).Operations;
    Assert.That(string.Join("\n", drawn), Is.EqualTo("fillpath #FFFF0000 16,16 64,16 64,64 16,64 | 18,62 62,62 62,18 18,18 | 22,22 58,22 58,58 22,58 | 24,56 56,56 56,24 24,24 Winding"));
  }

  [Test]
  public void Given_AnEllipse_When_AGradientIsMadeOfItsPath_Then_ItsCentreIsTheEllipses() {
    using var path = new GraphicsPath();
    path.AddEllipse(10, 20, 60, 40);
    using var brush = new PathGradientBrush(path);
    Assert.That((brush.CenterPoint.X, brush.CenterPoint.Y), Is.EqualTo((40f, 40f)).Using<(float X, float Y)>(static (a, b) => MathF.Abs(a.X - b.X) < 1 && MathF.Abs(a.Y - b.Y) < 1));
  }

  // ---- warps ----------------------------------------------------------------------------------------

  [Test]
  public void Given_AQuadrilateral_When_APathIsWarped_Then_ItLandsWhereGdiPlusPutsIt() {
    PointF[][] corners = [
      [new(0, 0), new(100, 0), new(0, 100)],
      [new(10, 5), new(120, 20), new(0, 90)],
      [new(10, 5), new(120, 20), new(0, 90), new(100, 130)],
      [new(0, 0), new(100, 0), new(25, 100), new(75, 100)],
    ];
    AreCaptured(Capture["warp"][..^1], Warps(), 0.0005f);

    IEnumerable<string> Warps() {
      foreach (var to in corners)
        foreach (var mode in new[] { WarpMode.Perspective, WarpMode.Bilinear })
          foreach (var mapped in new[] { false, true }) {
            var path = Line(new(10, 10), new(90, 20), new(50, 80), new(50, 50));
            path.Warp(to, new(0, 0, 100, 100), mapped ? new(1, 0, 0, 2, 5, 7) : null, mode, 0.25f);
            yield return $"{string.Join(" ", to)} {mode} {mapped} {Text(path)}";
          }

      var ellipse = new GraphicsPath();
      ellipse.AddEllipse(10, 10, 60, 40);
      ellipse.Warp(corners[2], new(0, 0, 100, 100));
      yield return $"ellipse {Text(ellipse)}";
      var rect = new GraphicsPath();
      rect.AddRectangle(new Rectangle(10, 10, 60, 40));
      rect.Warp(corners[3], new(5, 5, 100, 50));
      yield return $"rect {Text(rect)}";
    }
  }

  // ---- region data ----------------------------------------------------------------------------------

  private static Region Region(string name) {
    var region = new Region(new Rectangle(1, 2, name is "exclude" or "xor3" ? 30 : 3, name is "exclude" or "xor3" ? 40 : 4));
    var small = new Rectangle(10, 10, 5, 5);
    switch (name) {
      case "infinite": return new();
      case "empty": region.MakeEmpty(); break;
      case "union": region.Union(small); break;
      case "exclude": region.Exclude(small); break;
      case "xor3":
        region.Xor(small);
        region.Intersect(new RectangleF(0, 0, 8.5f, 8));
        region.Complement(new Rectangle(0, 0, 9, 9));
        break;
      case "path":
        var triangle = Line(new(0, 0), new(10, 0), new(5, 8));
        triangle.CloseFigure();
        return new(triangle);
      case "pathf":
        var open = new GraphicsPath(Hawkynt.NativeForms.Drawing.FillMode.Winding);
        open.AddLines(new PointF[] { new(0.5f, 0), new(10, 0), new(5, 8) });
        return new(open);
      default: break;
    }

    return region;
  }

  [TestCase("infinite")]
  [TestCase("empty")]
  [TestCase("rect")]
  [TestCase("union")]
  [TestCase("exclude")]
  [TestCase("xor3")]
  [TestCase("path")]
  [TestCase("pathf")]
  public void Given_ARegion_When_ItsDataIsAsked_Then_TheBytesAreGdiPlusOwnAndMakeItAgain(string name) {
    var bytes = Capture["region"].First(l => l.StartsWith(name + " ", StringComparison.Ordinal)).Split(' ')[1];
    var region = Region(name);
    var data = region.GetRegionData()!;
    Assert.That(Convert.ToHexString(data.Data!).ToLowerInvariant(), Is.EqualTo(bytes));

    using var g = new Graphics(new RecordingGraphics());
    data.Data = Convert.FromHexString(bytes);
    using var again = new Region(data);
    Assert.Multiple(() => {
      Assert.That(again.Equals(region, g), Is.True);
      Assert.That(again.GetRegionData()!.Data, Is.EqualTo(data.Data));
      Assert.That(again.GetBounds(g), Is.EqualTo(region.GetBounds(g)));
    });
  }

  [Test]
  public void Given_DamagedRegionData_Then_TheErrorIsGdiPlusOwn() {
    var data = Region("xor3").GetRegionData()!;
    var whole = data.Data!;
    for (var length = 0; length < whole.Length; ++length) {
      data.Data = whole[..length];
      Assert.Throws<ExternalException>(() => _ = new Region(data));
    }

    for (var i = 0; i < whole.Length; ++i) {
      data.Data = [.. whole];
      data.Data[i] ^= 0x55;
      Assert.Throws<ExternalException>(() => _ = new Region(data), $"byte {i}");
    }
  }

  [Test]
  public void Given_TwoRegions_When_Compared_Then_TheirAreasCount() {
    using var g = new Graphics(new RecordingGraphics());
    var square = new Region(new Rectangle(0, 0, 5, 5));
    var halves = new Region(new Rectangle(0, 0, 2, 5));
    halves.Union(new Rectangle(2, 0, 3, 5));
    Assert.Multiple(() => {
      Assert.That(square.Equals(new(new RectangleF(0, 0, 5, 5)), g), Is.True);
      Assert.That(square.Equals(halves, g), Is.True);
      Assert.That(square.Equals(new(new RectangleF(0, 0, 5.2f, 5)), g), Is.False);
      Assert.That(new Region().Equals(new Region(), g), Is.True);
      Assert.That(new Region().Equals(square, g), Is.False);
      Assert.Throws<ArgumentNullException>(() => square.Equals(null!, g));
      Assert.Throws<ArgumentNullException>(() => square.Equals(square, null!));
    });
  }

  [Test]
  public void Given_ARegionThatMoves_Then_ItsDataMovesWithIt() {
    using var g = new Graphics(new RecordingGraphics());
    var region = Region("union");
    region.Translate(3, 4);
    region.Transform(new(2, 0, 0, 1, 0, 0));
    using var again = new Region(region.GetRegionData()!);
    Assert.Multiple(() => {
      Assert.That(again.Equals(region, g), Is.True);
      Assert.That(again.GetBounds(g), Is.EqualTo(new RectangleF(8, 6, 28, 13)));
    });
  }
}
