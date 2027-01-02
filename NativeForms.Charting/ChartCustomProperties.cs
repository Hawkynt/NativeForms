using System.Drawing;
using System.Globalization;
using System.Text;

namespace Hawkynt.NativeForms.Charting;

/// <summary>
/// The settings DataVisualization passes as text (<c>series["PointWidth"] = "0.5"</c>): kept as written, and applied to
/// the typed ones of <see cref="ChartSeriesOptions"/> and <see cref="ChartPoint"/> where the charts know them. The names
/// are those of its CustomPropertyRegistry.
/// </summary>
internal sealed class ChartCustomProperties {
  private readonly List<(string Name, string Value)> _all = [];

  public string this[string name] => this.Find(name) is var at and >= 0 ? _all[at].Value : string.Empty;

  public ChartCustomProperties Clone() {
    var copy = new ChartCustomProperties();
    copy._all.AddRange(_all);
    return copy;
  }

  public bool Contains(string name) => this.Find(name) >= 0;

  private int Find(string name) => _all.FindIndex(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));

  public void Set(string name, string value) {
    if (this.Find(name) is var at and >= 0)
      _all[at] = (_all[at].Name, value);
    else
      _all.Add((name, value));
  }

  public bool Remove(string name) {
    var at = this.Find(name);
    if (at >= 0)
      _all.RemoveAt(at);
    return at >= 0;
  }

  /// <summary><c>A=1, B=2</c>; a comma or backslash in a value is escaped by a backslash.</summary>
  public override string ToString()
    => string.Join(", ", _all.Select(static p => p.Name + "=" + p.Value.Replace("\\", "\\\\", StringComparison.Ordinal).Replace(",", "\\,", StringComparison.Ordinal)));

  /// <summary>The names and values of a text as <see cref="ToString"/> writes it.</summary>
  public static IEnumerable<(string Name, string Value)> Parse(string? text) {
    var part = new StringBuilder();
    text ??= string.Empty;
    for (var i = 0; i <= text.Length; ++i) {
      if (i < text.Length && text[i] == '\\' && i + 1 < text.Length) {
        part.Append(text[++i]);
        continue;
      }

      if (i < text.Length && text[i] != ',') {
        part.Append(text[i]);
        continue;
      }

      var one = part.ToString();
      part.Clear();
      var equals = one.IndexOf('=', StringComparison.Ordinal);
      if (equals > 0)
        yield return (one[..equals].Trim(), one[(equals + 1)..].Trim());
    }
  }

  /// <summary>Applies a setting of a series; an empty value puts the default back.</summary>
  public static void Apply(ChartSeriesOptions options, string name, string value) {
    var standard = ChartSeriesOptions.Default;
    switch (name.ToUpperInvariant()) {
      case "POINTWIDTH":
        options.PointWidth = Number(value, standard.PointWidth);
        break;
      case "PIXELPOINTWIDTH":
        options.PixelPointWidth = (int)Number(value, 0);
        break;
      case "MINPIXELPOINTWIDTH":
        options.MinPixelPointWidth = (int)Number(value, 0);
        break;
      case "MAXPIXELPOINTWIDTH":
        options.MaxPixelPointWidth = (int)Number(value, 0);
        break;
      case "PIXELPOINTDEPTH":
        options.PixelPointDepth = (int)Number(value, 0);
        break;
      case "PIXELPOINTGAPDEPTH":
        options.PixelPointGapDepth = (int)Number(value, 0);
        break;
      case "DRAWSIDEBYSIDE":
        options.DrawSideBySide = !Is(value, "False");
        break;
      case "STACKEDGROUPNAME":
        options.StackedGroupName = value;
        break;
      case "DRAWINGSTYLE":
        options.DrawingStyle = Enum(value, standard.DrawingStyle);
        break;
      case "LABELSTYLE" or "BARLABELSTYLE":
        options.LabelPlacement = Enum(value, ChartLabelPlacement.Auto);
        break;
      case "LINETENSION":
        options.LineTension = Number(value, standard.LineTension);
        break;
      case "SHOWMARKERLINES":
        options.ShowMarkerLines = Is(value, "True");
        break;
      case "PIESTARTANGLE":
        // Counted from the right there, from the top here.
        options.PieStartAngle = value.Length == 0 ? 0 : Number(value, 0) + 90;
        break;
      case "PIEDRAWINGSTYLE":
        options.PieDrawingStyle = Enum(value, standard.PieDrawingStyle);
        break;
      case "PIELABELSTYLE":
        options.PieLabelStyle = PieLabels(value);
        break;
      case "PIELINECOLOR" or "CALLOUTLINECOLOR":
        options.PieLineColor = Ink(value);
        break;
      case "LABELSRADIALLINESIZE":
        options.LabelsRadialLineSize = Number(value, standard.LabelsRadialLineSize);
        break;
      case "LABELSHORIZONTALLINESIZE":
        options.LabelsHorizontalLineSize = Number(value, standard.LabelsHorizontalLineSize);
        break;
      case "DOUGHNUTRADIUS":
        options.HoleRatio = value.Length == 0 ? double.NaN : 1 - Math.Clamp(Number(value, 60), 0, 100) / 100;
        break;
      case "EXPLODED":
        options.Exploded = Is(value, "True");
        break;
      case "COLLECTEDTHRESHOLD":
        options.CollectedThreshold = Number(value, 0);
        break;
      case "COLLECTEDTHRESHOLDUSEPERCENT":
        options.CollectedThresholdUsePercent = !Is(value, "False");
        break;
      case "COLLECTEDCOLOR":
        options.CollectedColor = Ink(value);
        break;
      case "COLLECTEDLABEL":
        options.CollectedLabel = value;
        break;
      case "COLLECTEDLEGENDTEXT":
        options.CollectedLegendText = value.Length == 0 ? standard.CollectedLegendText : value;
        break;
      case "COLLECTEDTOOLTIP":
        options.CollectedToolTip = value;
        break;
      case "COLLECTEDSLICEEXPLODED":
        options.CollectedSliceExploded = Is(value, "True");
        break;
      case "RADARDRAWINGSTYLE" or "POLARDRAWINGSTYLE":
        options.RadarDrawingStyle = Enum(value, standard.RadarDrawingStyle);
        break;
      case "AREADRAWINGSTYLE":
        options.RoundWeb = Is(value, "Circle") ? true : Is(value, "Polygon") ? false : null;
        break;
      case "CIRCULARLABELSSTYLE":
        options.CircularLabelsStyle = Enum(value, standard.CircularLabelsStyle);
        break;
      case "BUBBLEMAXSIZE":
        options.BubbleMaxSize = Number(value, standard.BubbleMaxSize);
        break;
      case "BUBBLEMINSIZE":
        options.BubbleMinSize = Number(value, standard.BubbleMinSize);
        break;
      case "BUBBLESCALEMIN":
        options.BubbleScaleMin = Number(value, double.NaN);
        break;
      case "BUBBLESCALEMAX":
        options.BubbleScaleMax = Number(value, double.NaN);
        break;
      case "BUBBLEUSESIZEFORLABEL":
        options.BubbleUseSizeForLabel = Is(value, "True");
        break;
      case "BOXPLOTSHOWAVERAGE":
        options.ShowAverage = !Is(value, "False");
        break;
      case "BOXPLOTSHOWMEDIAN":
        options.ShowMedian = !Is(value, "False");
        break;
      case "BOXPLOTSHOWUNUSUALVALUES":
        options.ShowUnusualValues = !Is(value, "False");
        break;
      case "BOXPLOTSERIES":
        options.BoxPlotSeries = value;
        break;
      case "BOXPLOTPERCENTILE":
        options.BoxPlotPercentile = Number(value, standard.BoxPlotPercentile);
        break;
      case "BOXPLOTWHISKERPERCENTILE":
        options.BoxPlotWhiskerPercentile = Number(value, standard.BoxPlotWhiskerPercentile);
        break;
      case "BOXSIZE":
        options.BoxSize = value.EndsWith('%') ? 0 : Number(value, 0);
        break;
      case "REVERSALAMOUNT":
        options.ReversalAmount = Number(value.TrimEnd('%'), 0);
        break;
      case "ERRORBARSERIES":
        options.ErrorBarSeries = value;
        break;
      case "ERRORBARTYPE": {
        // "StandardError(2)": the name, and in brackets the amount.
        var bracket = value.IndexOf('(', StringComparison.Ordinal);
        options.ErrorBarType = System.Enum.TryParse<ChartErrorBarType>(bracket < 0 ? value : value[..bracket], true, out var amount) && System.Enum.IsDefined(amount) ? amount : null;
        options.ErrorBarAmount = bracket < 0 ? double.NaN : Number(value[(bracket + 1)..].TrimEnd(')'), double.NaN);
        break;
      }
      case "ERRORBARSTYLE":
        options.ErrorBarStyle = Enum(value, standard.ErrorBarStyle);
        break;
      case "ERRORBARCENTERMARKERSTYLE":
        options.ErrorBarCenterLine = Is(value, "Line");
        options.ErrorBarCenterMarkerStyle = value.StartsWith("Star", StringComparison.OrdinalIgnoreCase) ? ChartMarkerStyle.Star : Enum(value, ChartMarkerStyle.None);
        break;
      case "NUMBEROFLINESINBREAK":
        options.LinesInBreak = (int)Number(value, standard.LinesInBreak);
        break;
      case "USEDYVALUE":
        options.UsedYValue = (int)Number(value, standard.UsedYValue);
        break;
      case "MINIMUMRELATIVEPIESIZE":
        options.MinPieSize = Number(value, standard.MinPieSize);
        break;
      case "FUNNELSTYLE":
        options.StageLayout = Is(value, "YIsHeight") ? ChartStageLayout.Height : Is(value, "YIsWidth") ? ChartStageLayout.Width : standard.StageLayout;
        break;
      case "FUNNELNECKWIDTH":
        // Whichever of the two is given, the other is 5 percent.
        options.NeckWidth = Number(value, double.NaN) / 100;
        if (options.NeckHeight == 0)
          options.NeckHeight = 0.05;
        break;
      case "FUNNELNECKHEIGHT":
        options.NeckHeight = Number(value, 5) / 100;
        if (double.IsNaN(options.NeckWidth))
          options.NeckWidth = 0.05;
        break;
      case "FUNNELPOINTGAP" or "PYRAMIDPOINTGAP":
        options.StageGap = Number(value, double.NaN);
        break;
      case "FUNNEL3DDRAWINGSTYLE" or "PYRAMID3DDRAWINGSTYLE":
        options.StageBase = Is(value, "CircularBase") ? ChartStageBase.Round : Is(value, "SquareBase") ? ChartStageBase.Square : standard.StageBase;
        break;
      case "FUNNEL3DROTATIONANGLE" or "PYRAMID3DROTATIONANGLE":
        options.StageTilt = (int)Number(value, standard.StageTilt);
        break;
      case "FUNNELMINPOINTHEIGHT" or "PYRAMIDMINPOINTHEIGHT":
        options.MinStageHeight = Number(value, 0);
        break;
      case "FUNNELLABELSTYLE" or "PYRAMIDLABELSTYLE":
        options.StageLabelStyle = Enum(value, standard.StageLabelStyle);
        break;
      case "FUNNELOUTSIDELABELPLACEMENT" or "PYRAMIDOUTSIDELABELPLACEMENT":
        options.StageLabelsLeft = Is(value, "Left");
        break;
      case "FUNNELINSIDELABELALIGNMENT" or "PYRAMIDINSIDELABELALIGNMENT":
        options.StageLabelAlignment = Enum(value, standard.StageLabelAlignment);
        break;
      case "PYRAMIDVALUETYPE":
        options.WeighsBySurface = Is(value, "Surface");
        break;
      case "OPENCLOSESTYLE":
        options.OpenCloseStyle = Enum(value, standard.OpenCloseStyle);
        break;
      case "SHOWOPENCLOSE":
        options.OpenCloseMarks = Enum(value, standard.OpenCloseMarks);
        break;
      case "LABELVALUETYPE":
        options.LabelPrice = System.Enum.TryParse<ChartPriceValue>(value, true, out var price) && System.Enum.IsDefined(price) ? price : null;
        break;
      case "USEDYVALUEHIGH":
        options.UsedHighValue = (int)Number(value, -1);
        break;
      case "USEDYVALUELOW":
        options.UsedLowValue = (int)Number(value, -1);
        break;
      case "PROPORTIONALSYMBOLS":
        options.ProportionalSymbols = value.Length == 0 || Is(value, "True");
        break;
      case "PRICEUPCOLOR":
        options.RisingColor = Ink(value);
        break;
      case "PRICEDOWNCOLOR":
        options.FallingColor = Ink(value);
        break;
    }
  }

  /// <summary>Applies a setting of a point; an empty value takes the series' again.</summary>
  public static void Apply(ChartLook look, string name, string value) {
    var unset = value.Length == 0;
    switch (name.ToUpperInvariant()) {
      case "DRAWINGSTYLE":
        look.Drawing = unset ? null : Enum(value, ChartBarDrawingStyle.Default);
        break;
      case "LABELSTYLE" or "BARLABELSTYLE":
        look.LabelPlacement = unset ? null : Enum(value, ChartLabelPlacement.Auto);
        break;
      case "PIELABELSTYLE":
        look.PieLabels = unset ? null : PieLabels(value);
        break;
      case "EXPLODED":
        look.Exploded = unset ? null : Is(value, "True");
        break;
    }
  }

  private static bool Is(string value, string expected) => string.Equals(value, expected, StringComparison.OrdinalIgnoreCase);

  private static double Number(string value, double fallback) => double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ? number : fallback;

  private static T Enum<T>(string value, T fallback) where T : struct, Enum => System.Enum.TryParse<T>(value, true, out var parsed) && System.Enum.IsDefined(parsed) ? parsed : fallback;

  private static ChartPieLabelStyle PieLabels(string value) => Is(value, "Ellipse") ? ChartPieLabelStyle.Outside : Enum(value, ChartPieLabelStyle.Inside);

  /// <summary>A colour by name, as <c>#RRGGBB</c>, or as three or four numbers.</summary>
  private static Color Ink(string value) {
    if (value.Length == 0)
      return Color.Empty;
    if (value[0] == '#' && uint.TryParse(value.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var hex))
      return Color.FromArgb(value.Length > 7 ? (int)hex : (int)(hex | 0xFF000000));

    var parts = TrimmedSplit.SplitAll(value, ',');
    if (parts.Length is 3 or 4) {
      Span<int> channels = stackalloc int[4];
      for (var i = 0; i < parts.Length; ++i)
        if (!int.TryParse(parts[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out channels[i]) || channels[i] is < 0 or > 255)
          return Color.Empty;
      return parts.Length == 3 ? Color.FromArgb(channels[0], channels[1], channels[2]) : Color.FromArgb(channels[0], channels[1], channels[2], channels[3]);
    }

    var named = Color.FromName(value);
    return named.IsKnownColor ? named : Color.Empty;
  }
}
