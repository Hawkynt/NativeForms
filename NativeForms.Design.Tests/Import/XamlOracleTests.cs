using System.Drawing;
using System.Globalization;
using System.Text;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>
/// #479: the XAML model and its values agree with WPF. <c>Fixtures/XamlModel.txt</c> holds the answers of WPF's own reader
/// and type converters (<c>tests/xaml-model/oracle</c>) to <c>tests/xaml-model/cases.txt</c>.
/// </summary>
[TestFixture]
internal sealed class XamlOracleTests {
  private const string Namespaces = """xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" xmlns:mc="http://schemas.openxmlformats.org/markup-compatibility/2006" xmlns:d="http://schemas.microsoft.com/expression/blend/2008" mc:Ignorable="d" """;

  private static (string Kind, string Text, string Answer)[] Cases => [.. File.ReadLines(Path.Combine(TestContext.CurrentContext.TestDirectory, "Import", "Fixtures", "XamlModel.txt")).Select(line => {
    var (space, at) = (line.IndexOf(' '), line.LastIndexOf(" => ", StringComparison.Ordinal));
    return (line[..space], line[(space + 1)..at].Replace("\\n", "\n").Replace("\\t", "\t"), line[(at + 4)..]);
  })];

  [Test]
  public void Given_MarkupReadByWpf_When_ReadHere_Then_TheNodesAreTheSame() {
    var cases = Cases.Where(c => c.Kind == "xaml").ToArray();
    Assert.That(cases, Has.Length.GreaterThan(100));
    Compare(cases, text => {
      var report = new MigrationReport();
      var root = XamlDocument.Read(new StringReader(text.Replace("$", Namespaces)), "View.xaml", report, XamlDialect.Wpf).Root;
      return root is null || report.Items.Count > 0 ? "throws" : Tree(root).Replace("\n", "\\n");
    });
  }

  [Test]
  public void Given_ValuesConvertedByWpf_When_ConvertedHere_Then_TheyAreTheSame() {
    var cases = Cases.Where(c => c.Kind != "xaml").ToArray();
    Assert.That(cases, Has.Length.GreaterThan(140));
    Compare([.. cases.Select(c => ("", c.Kind + " " + c.Text, c.Answer))], text => {
      var at = text.IndexOf(' ');
      return Value(XamlValues.Convert(text[..at] == "Length" ? "Double" : text[..at], text[(at + 1)..], XamlDialect.Wpf));
    });
  }

  private static void Compare((string, string Text, string Answer)[] cases, Func<string, string> read) {
    var different = cases.Select(c => (c.Text, c.Answer, Here: read(c.Text))).Where(c => c.Here != c.Answer).ToArray();
    Assert.That(different, Is.Empty, $"{different.Length} of {cases.Length}:\n{string.Join("\n", different.Select(d => $"{d.Text}\n    WPF  {d.Answer}\n    here {d.Here}"))}");
  }

  // As the oracle writes it: Type(Member=[values]), items without a member of their own, arguments with their position.
  private static string Tree(XamlObject node) {
    var arguments = 0;
    return $"{Type(node.Type.Name)}({string.Join(' ', node.Members.Select(m => {
      var values = string.Join(' ', m.Values.Select(v => v switch {
        XamlText t => $"'{t.Text}'",
        XamlObject { Form: XamlForm.Implicit } run => $"'{run.Text("Text")}'",
        XamlObject o => Tree(o),
        _ => throw new InvalidOperationException(),
      }));
      return m.IsArgument ? (m.Value is XamlText ? $"#{arguments++}" : "") + values
        : m.Name.StartsWith('_') ? values
        : $"{(m.Kind == XamlMemberKind.Directive ? "x:" : m.Kind == XamlMemberKind.Attached ? m.Owner!.Name + "." : "")}{m.Name}=[{values}]";
    }))})";
  }

  private static string Type(string name) => name switch {
    "Static" or "Null" or "Type" or "Array" or "StaticResource" or "DynamicResource" or "TemplateBinding" => name + "Extension",
    _ => name,
  };

  private static string N(double value) => double.IsNaN(value) ? "NaN" : Math.Round(value, 6).ToString("0.######", CultureInfo.InvariantCulture);

  private static string P(XamlPoint p) => $"{N(p.X)},{N(p.Y)}";

  private static string P(PathPoint p) => $"{N(p.X)},{N(p.Y)}";

  private static string Value(object? value) => value switch {
    null => "throws",
    XamlThickness t => $"{N(t.Left)} {N(t.Top)} {N(t.Right)} {N(t.Bottom)}",
    XamlCornerRadius c => $"{N(c.TopLeft)} {N(c.TopRight)} {N(c.BottomRight)} {N(c.BottomLeft)}",
    XamlGridLength g => g.Unit switch { XamlGridUnit.Auto => "Auto", XamlGridUnit.Star => N(g.Value) + "*", _ => N(g.Value) },
    Color c => $"#{c.A:X2}{c.R:X2}{c.G:X2}{c.B:X2}",
    XamlFontWeight w => w.Value.ToString(CultureInfo.InvariantCulture),
    XamlFontFamily f => string.Join(", ", f.Names),
    XamlPoint p => P(p),
    XamlRect r => r.IsEmpty ? "Empty" : $"{N(r.X)},{N(r.Y)},{N(r.Width)},{N(r.Height)}",
    XamlDuration d => d.Time?.ToString("c", CultureInfo.InvariantCulture) ?? (d.Forever ? "Forever" : "Automatic"),
    XamlKeyTime k => k.Time?.ToString("c", CultureInfo.InvariantCulture) ?? (k.Percent is { } percent ? N(percent) + "%" : k.Paced ? "Paced" : "Uniform"),
    TimeSpan t => t.ToString("c", CultureInfo.InvariantCulture),
    XamlEnum e => string.Join(", ", e.Values),
    PathGeometry g => Path_(g),
    double d => N(d),
    _ => value.ToString()!,
  };

  private static string Path_(PathGeometry geometry) {
    var text = new StringBuilder(geometry.NonZero ? "Nonzero" : "EvenOdd");
    foreach (var figure in geometry.Figures) {
      text.Append(" M").Append(P(figure.Start));
      foreach (var s in figure.Segments)
        text.Append(s switch {
          PathLine l => " L" + P(l.End),
          PathCubic c => $" C{P(c.Control1)} {P(c.Control2)} {P(c.End)}",
          PathQuadratic q => $" Q{P(q.Control)} {P(q.End)}",
          PathArc a => $" A{N(a.RadiusX)},{N(a.RadiusY)} {N(a.Rotation)} {(a.Large ? 1 : 0)} {(a.Clockwise ? 1 : 0)} {P(a.End)}",
          _ => throw new InvalidOperationException(),
        });
      if (figure.Closed)
        text.Append(" Z");
    }

    return text.ToString();
  }
}
