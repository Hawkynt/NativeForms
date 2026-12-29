using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Charting;

/// <summary>
/// A band or line across the plot at a value of an axis (<see cref="ChartAxis.StripLines"/>): a target, a limit, a
/// weekend. On the value axis of a gauge the bands are its zones.
/// </summary>
public class ChartStripLine : ChartElement {
  /// <summary>A line at 0; set <see cref="IntervalOffset"/> and <see cref="StripWidth"/>.</summary>
  public ChartStripLine() { }

  /// <summary>One band from <paramref name="start"/>, <paramref name="width"/> wide in axis units; a width of 0 is a line.</summary>
  public ChartStripLine(double start, double width, Color backColor = default, string text = "") {
    this.IntervalOffset = start;
    this.StripWidth = width;
    this.BackColor = backColor;
    this.Text = text;
  }

  private void Set<T>(ref T storage, T value) {
    if (EqualityComparer<T>.Default.Equals(storage, value))
      return;

    storage = value;
    this.Changed();
  }

  /// <summary>The distance at which the band repeats; 0 (the default) shows it once, at <see cref="IntervalOffset"/>.</summary>
  public double Interval {
    get => field;
    set => this.Set(ref field, double.IsFinite(value) ? Math.Max(0, value) : 0);
  }

  /// <summary>Where the band starts: a value of the axis, or the distance from each multiple of <see cref="Interval"/>. Categories count from 1.</summary>
  public double IntervalOffset {
    get => field;
    set => this.Set(ref field, double.IsFinite(value) ? value : 0);
  }

  /// <summary>The unit of <see cref="Interval"/>.</summary>
  public ChartIntervalType IntervalType {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>The unit of <see cref="IntervalOffset"/>; automatic takes that of <see cref="IntervalType"/>.</summary>
  public ChartIntervalType IntervalOffsetType {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>The unit of <see cref="StripWidth"/>.</summary>
  public ChartIntervalType StripWidthType {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>How wide the band is in axis units; 0 (the default) draws a line.</summary>
  public double StripWidth {
    get => field;
    set => this.Set(ref field, double.IsFinite(value) ? Math.Max(0, value) : 0);
  }

  /// <summary>The band's fill; <see cref="Color.Empty"/> takes a quiet shade of the theme.</summary>
  public Color BackColor {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>The colour of the line, or of the band's edges; <see cref="Color.Empty"/> takes the theme's text colour for a line and no edges for a band.</summary>
  public Color BorderColor {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>The width of the line in pixels at 96 dpi.</summary>
  public int BorderWidth {
    get => field;
    set => this.Set(ref field, Math.Max(0, value));
  } = 1;

  /// <summary>How the line is drawn.</summary>
  public ChartLineStyle BorderDashStyle {
    get => field;
    set => this.Set(ref field, value);
  } = ChartLineStyle.Solid;

  /// <summary>A text on the band or beside the line.</summary>
  public string Text {
    get => field;
    set => this.Set(ref field, value ?? string.Empty);
  } = string.Empty;

  /// <summary>The text's colour; <see cref="Color.Empty"/> takes the theme's text colour.</summary>
  public Color ForeColor {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>The text's font; <see langword="null"/> takes the chart's.</summary>
  public Font? Font {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>Where on a band the text sits; beside a line only left, centre and right count.</summary>
  public Drawing.ContentAlignment TextAlignment {
    get => field;
    set => this.Set(ref field, value);
  } = Drawing.ContentAlignment.TopRight;

  /// <summary>Where the text sits from left to right: the columns of <see cref="TextAlignment"/>.</summary>
  public ChartAlignment Alignment {
    get => (ChartAlignment)((int)this.TextAlignment % 3);
    set => this.TextAlignment = (Drawing.ContentAlignment)((int)this.TextAlignment / 3 * 3 + (int)value);
  }

  /// <summary>Where the text sits from top to bottom: the rows of <see cref="TextAlignment"/>.</summary>
  public ChartAlignment LineAlignment {
    get => (ChartAlignment)((int)this.TextAlignment / 3);
    set => this.TextAlignment = (Drawing.ContentAlignment)((int)value * 3 + (int)this.TextAlignment % 3);
  }

  /// <summary>How the text runs; automatic lets it lie.</summary>
  public ChartTextOrientation TextOrientation {
    get => field;
    set => this.Set(ref field, value);
  }
}

/// <summary>The strip lines of an axis.</summary>
public sealed class ChartStripLineCollection : ChartElementCollection<ChartStripLine> {
  internal ChartStripLineCollection(ChartAxis owner) : base(owner) { }
}
