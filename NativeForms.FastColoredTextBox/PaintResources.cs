namespace FastColoredTextBoxNS;

/// <summary>
/// The pens, brushes and strings the paint path reuses, so that a repaint creates none of them.
/// </summary>
internal sealed class PaintResources {
  private const int maxCached = 256;
  private static readonly string[][] charPages = new string[256][];

  private readonly Dictionary<Color, SolidBrush> brushes = new Dictionary<Color, SolidBrush>();
  private readonly Dictionary<(Color, float, DashStyle), Pen> pens = new Dictionary<(Color, float, DashStyle), Pen>();
  private readonly Dictionary<int, string> numbers = new Dictionary<int, string>();

  private Graphics canvas;
  private LinearGradientBrush gradient;
  private (Rectangle, Color, Color, float) gradientOf;

  /// <summary>The GDI+ view of a surface, the same one for as long as the surface is; a transform left on it is gone.</summary>
  public Graphics Canvas(IGraphics surface) {
    if (canvas == null || !ReferenceEquals(canvas.Surface, surface))
      canvas = new Graphics(surface);
    canvas.ResetTransform();
    return canvas;
  }

  /// <summary>The gradient last asked for; a control draws one at a time.</summary>
  public LinearGradientBrush Gradient(Rectangle rect, Color from, Color to, float angle) {
    var key = (rect, from, to, angle);
    if (gradient == null || gradientOf != key) {
      gradient = new LinearGradientBrush(rect, from, to, angle);
      gradientOf = key;
    }

    return gradient;
  }

  public SolidBrush Brush(Color color) {
    if (brushes.TryGetValue(color, out var brush))
      return brush;
    if (brushes.Count >= maxCached)
      brushes.Clear();
    return brushes[color] = new SolidBrush(color);
  }

  public Pen Pen(Color color, float width = 1, DashStyle dash = DashStyle.Solid) {
    var key = (color, width, dash);
    if (pens.TryGetValue(key, out var pen))
      return pen;
    if (pens.Count >= maxCached)
      pens.Clear();
    return pens[key] = new Pen(color, width) { DashStyle = dash };
  }

  /// <summary>The digits of a line number.</summary>
  public string Number(int value) {
    if (numbers.TryGetValue(value, out var text))
      return text;
    if (numbers.Count >= 4 * maxCached)
      numbers.Clear();
    return numbers[value] = value.ToString(CultureInfo.InvariantCulture);
  }

  /// <summary>The char as a string, created once for the process.</summary>
  public static string Text(char c) {
    var page = charPages[c >> 8] ??= new string[256];
    return page[c & 0xff] ??= c.ToString();
  }
}
