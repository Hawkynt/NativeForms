using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Xaml;

// Answers the cases of ../cases.txt with WPF itself; the result is NativeForms.Design.Tests/Import/Fixtures/XamlModel.txt, the oracle of XamlOracleTests.
// A case is "xaml <markup>" (line breaks as \n), or "<type> <text>" for the type converters.
// dotnet publish -r win-x64 --self-contained, then XamlOracle.exe cases.txt result.txt on Windows or under Wine
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
const string Namespaces = """xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" xmlns:mc="http://schemas.openxmlformats.org/markup-compatibility/2006" xmlns:d="http://schemas.microsoft.com/expression/blend/2008" mc:Ignorable="d" """;
var result = new StringBuilder();
foreach (var line in File.ReadAllLines(args[0])) {
  if (line.Length == 0 || line[0] == '#')
    continue;
  var at = line.IndexOf(' ');
  var (kind, text) = (line[..at], line[(at + 1)..].Replace("\\n", "\n").Replace("\\t", "\t"));
  string answer;
  try {
    answer = kind == "xaml" ? Tree(text.Replace("$", Namespaces)) : Value(kind, text);
  } catch (Exception e) when (e is not OutOfMemoryException) {
    answer = "throws";
    if (args.Length > 2)
      Console.WriteLine($"{line}\n  {e.GetType().Name}: {e.Message}");
  }
  result.Append(line).Append(" => ").Append(answer.Replace("\n", "\\n").Replace("\t", "\\t")).Append('\n');
}
File.WriteAllText(args[1], result.ToString());

static string N(double value) => double.IsNaN(value) ? "NaN" : Math.Round(value, 6).ToString("0.######", CultureInfo.InvariantCulture);

static string P(Point p) => $"{N(p.X)},{N(p.Y)}";

static string Value(string kind, string text) {
  var type = kind switch {
    "Thickness" => typeof(Thickness), "CornerRadius" => typeof(CornerRadius), "GridLength" => typeof(GridLength), "Color" => typeof(Color), "Brush" => typeof(Brush),
    "FontWeight" => typeof(FontWeight), "FontFamily" => typeof(FontFamily), "Point" => typeof(Point), "Rect" => typeof(Rect), "Geometry" => typeof(Geometry),
    "Duration" => typeof(Duration), "KeyTime" => typeof(KeyTime), "TimeSpan" => typeof(TimeSpan),
    "Dock" => typeof(System.Windows.Controls.Dock), "ModifierKeys" => typeof(System.Windows.Input.ModifierKeys), "Length" => null,
    _ => throw new InvalidOperationException(kind),
  };
  var converter = type is null ? new LengthConverter() : type.IsEnum ? new EnumConverter(type) : TypeDescriptor.GetConverter(type);
  return converter.ConvertFromString(null, CultureInfo.InvariantCulture, text) switch {
    Thickness t => $"{N(t.Left)} {N(t.Top)} {N(t.Right)} {N(t.Bottom)}",
    CornerRadius c => $"{N(c.TopLeft)} {N(c.TopRight)} {N(c.BottomRight)} {N(c.BottomLeft)}",
    GridLength g => g.IsAuto ? "Auto" : g.IsStar ? N(g.Value) + "*" : N(g.Value),
    Color c => $"#{c.A:X2}{c.R:X2}{c.G:X2}{c.B:X2}",
    SolidColorBrush { Color: var c } => $"#{c.A:X2}{c.R:X2}{c.G:X2}{c.B:X2}",
    FontWeight w => w.ToOpenTypeWeight().ToString(CultureInfo.InvariantCulture),
    FontFamily f => f.Source,
    Point p => P(p),
    Rect r => r.IsEmpty ? "Empty" : $"{N(r.X)},{N(r.Y)},{N(r.Width)},{N(r.Height)}",
    Duration d => d.HasTimeSpan ? d.TimeSpan.ToString("c", CultureInfo.InvariantCulture) : d.ToString(),
    KeyTime k => k.Type switch { KeyTimeType.TimeSpan => k.TimeSpan.ToString("c", CultureInfo.InvariantCulture), KeyTimeType.Percent => N(k.Percent) + "%", _ => k.Type.ToString() },
    TimeSpan t => t.ToString("c", CultureInfo.InvariantCulture),
    Geometry g => Path(PathGeometry.CreateFromGeometry(g)),
    double d => N(d),
    Enum e => e.ToString(),
    var other => throw new InvalidOperationException(other?.GetType().Name),
  };
}

static string Path(PathGeometry path) {
  var text = new StringBuilder(path.FillRule.ToString());
  foreach (var figure in path.Figures) {
    text.Append(" M").Append(P(figure.StartPoint));
    foreach (var segment in figure.Segments)
      text.Append(segment switch {
        LineSegment l => " L" + P(l.Point),
        PolyLineSegment l => string.Concat(l.Points.Select(p => " L" + P(p))),
        BezierSegment b => $" C{P(b.Point1)} {P(b.Point2)} {P(b.Point3)}",
        PolyBezierSegment b => string.Concat(b.Points.Chunk(3).Select(c => $" C{P(c[0])} {P(c[1])} {P(c[2])}")),
        QuadraticBezierSegment q => $" Q{P(q.Point1)} {P(q.Point2)}",
        PolyQuadraticBezierSegment q => string.Concat(q.Points.Chunk(2).Select(c => $" Q{P(c[0])} {P(c[1])}")),
        ArcSegment a => $" A{N(a.Size.Width)},{N(a.Size.Height)} {N(a.RotationAngle)} {(a.IsLargeArc ? 1 : 0)} {(a.SweepDirection == SweepDirection.Clockwise ? 1 : 0)} {P(a.Point)}",
        _ => throw new InvalidOperationException(segment.GetType().Name),
      });
    if (figure.IsClosed)
      text.Append(" Z");
  }
  return text.ToString();
}

// The nodes as Type(Member=value ...), without the collections and wrappers System.Xaml puts between.
static string Tree(string markup) {
  using var reader = new XamlXmlReader(System.Xml.XmlReader.Create(new StringReader(markup)), System.Windows.Markup.XamlReader.GetWpfSchemaContext());
  var text = new StringBuilder();
  var hidden = new Stack<bool>();
  var positional = false;
  var argument = 0;
  var types = new Stack<XamlType?>();
  while (reader.Read())
    switch (reader.NodeType) {
      case XamlNodeType.StartObject:
        Space();
        text.Append(reader.Type.Name).Append('(');
        types.Push(reader.Type);
        break;
      case XamlNodeType.GetObject:
        types.Push(null);
        break;
      case XamlNodeType.EndObject:
        if (types.Pop() is not null)
          text.Append(')');
        break;
      case XamlNodeType.StartMember:
        positional = reader.Member == XamlLanguage.PositionalParameters;
        argument = 0;
        var hide = reader.Member == XamlLanguage.Items || reader.Member == XamlLanguage.UnknownContent || reader.Member == XamlLanguage.Initialization || positional || reader.Member == XamlLanguage.Base;
        hidden.Push(hide);
        if (!hide) {
          Space();
          text.Append(reader.Member.IsDirective ? "x:" + reader.Member.Name : reader.Member.IsAttachable ? $"{reader.Member.DeclaringType.Name}.{reader.Member.Name}" : reader.Member.Name).Append("=[");
        }
        break;
      case XamlNodeType.EndMember:
        if (!hidden.Pop())
          text.Append(']');
        positional = false;
        break;
      case XamlNodeType.Value:
        Space();
        if (positional)
          text.Append('#').Append(argument++);
        text.Append('\'').Append(reader.Value).Append('\'');
        break;
    }
  return text.ToString();

  void Space() {
    if (text.Length > 0 && text[^1] is not ('(' or '['))
      text.Append(' ');
  }
}
