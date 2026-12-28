using System.Drawing;
using System.Globalization;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Diagrams.Renderers;

/// <summary>
/// Draws signals and lifelines in rows over one time axis. A lifeline is up during its
/// <see cref="DiagramControl.Activations"/>, whose numbers are times here.
/// </summary>
public sealed class TimingDiagramRenderer : DiagramRenderer {
  internal static readonly TimingDiagramRenderer Default = new();

  /// <summary>The height of a row; rows move closer where they do not all fit.</summary>
  public float RowHeight { get; init; } = 56;

  /// <inheritdoc/>
  public override DiagramType DiagramType => DiagramType.TimingDiagram;

  /// <inheritdoc/>
  public override void Layout(DiagramLayoutContext context) {
    ArgumentNullException.ThrowIfNull(context);
    var rows = new List<SignalRow>();
    foreach (var signal in ActivityDiagramRenderer.InOrder(context.Diagram.Signals, static signal => signal.Order))
      rows.Add(new(signal, signal.Text, signal.SignalType, signal.Color, SignalRow.InTime(signal.Transitions)));
    foreach (var lifeline in ActivityDiagramRenderer.InOrder(context.Diagram.Lifelines, static line => line.Order)) {
      var changes = new List<DiagramSignalTransition>();
      foreach (var activation in context.Diagram.Activations)
        if (activation.LifelineId == lifeline.Id) {
          changes.Add(new(activation.StartMessage, DiagramSignalLevel.High));
          changes.Add(new(activation.EndMessage, DiagramSignalLevel.Low));
        }

      rows.Add(new(lifeline, lifeline.Text, DiagramSignalType.Digital, lifeline.Color, SignalRow.InTime(changes)));
    }

    if (rows.Count > 0)
      SignalRow.Draw(context, rows, this.RowHeight);
  }
}

/// <summary>A signal over time, and the drawing of several over one axis.</summary>
internal sealed record SignalRow(DiagramElement Element, string Name, DiagramSignalType Type, Color? Color, List<DiagramSignalTransition> Changes) {
  /// <summary>Changes by their time; those at one time stay as they were added.</summary>
  public static List<DiagramSignalTransition> InTime(IEnumerable<DiagramSignalTransition> changes) {
    var sorted = new List<DiagramSignalTransition>();
    foreach (var change in changes)
      if (double.IsFinite(change.Time)) {
        var at = sorted.Count;
        while (at > 0 && sorted[at - 1].Time > change.Time)
          --at;
        sorted.Insert(at, change);
      }

    return sorted;
  }

  /// <summary>Draws rows from the top left of the viewport over its whole width, with the axis below.</summary>
  public static void Draw(DiagramLayoutContext context, List<SignalRow> rows, float rowHeight) {
    var scene = context.Scene;
    var room = context.Viewport;
    float names = 0, line = context.Measure("0", context.SmallFont).Height;
    double first = 0, last = 0;
    foreach (var row in rows) {
      names = Math.Max(names, context.Measure(row.Name, context.Font).Width);
      foreach (var change in row.Changes) {
        first = Math.Min(first, change.Time);
        last = Math.Max(last, change.Time);
      }
    }

    names = Math.Min(names, room.Width * 0.35f) + 12;
    // Something has to be seen after the last change.
    last = last > first ? last + (last - first) * 0.08 : first + 10;
    float left = names, width = Math.Max(40, room.Width - names - 8);
    var height = Math.Clamp((room.Height - line - 14) / rows.Count, 26, rowHeight);
    var bottom = height * rows.Count + 4;
    float X(double time) => left + (float)((time - first) / (last - first) * width);

    var step = NiceStep((last - first) / Math.Max(1, width / 60));
    for (var time = Math.Ceiling(first / step) * step; time <= last + step * 1e-6; time += step) {
      var x = X(time);
      scene.Line(new(x, 0), new(x, bottom + 4), context.FaintColor, 1, DashStyle.Dot);
      var text = Math.Abs(time) < step * 1e-6 ? "0" : time.ToString("0.######", CultureInfo.CurrentCulture);
      var size = context.Measure(text, context.SmallFont);
      scene.Text(text, context.SmallFont, context.Muted, new(x - size.Width / 2, bottom + 6, size.Width, line));
    }

    scene.Line(new(left, bottom), new(left + width, bottom), context.LineColor);
    for (var i = 0; i < rows.Count; ++i) {
      var row = rows[i];
      var top = i * height;
      var color = context.Visible(row.Color ?? context.Palette(0));
      var lane = new RectangleF(left, top + height * 0.18f, width, height * 0.64f);
      scene.Element = row.Element;
      scene.HitArea(new(0, top, left + width, height));
      scene.Text(row.Name, context.Font, context.Ink, new(0, top, names - 8, height), ContentAlignment.MiddleRight);
      if (row.Type == DiagramSignalType.Bus || row.CarriesData)
        row.DrawBus(context, lane, X, color);
      else
        row.DrawLine(context, lane, X, color, first, last);
    }

    scene.Element = null;
  }

  private bool CarriesData {
    get {
      foreach (var change in this.Changes)
        if (change.Level != DiagramSignalLevel.Data)
          return false;
      return this.Changes.Count > 0;
    }
  }

  private void DrawLine(DiagramLayoutContext context, RectangleF lane, Func<double, float> x, Color color, double first, double last) {
    var scene = context.Scene;
    var changes = this.Changes;
    if (changes.Count == 0 && this.Type == DiagramSignalType.Clock) {
      changes = [];
      var beats = Math.Min(400, Math.Max(1, (int)(lane.Width / 12)));
      var step = Math.Max(NiceStep((last - first) / 40), (last - first) / beats) / 2;
      for (var i = 0; first + i * step < last; ++i)
        changes.Add(new(first + i * step, i % 2 == 0 ? DiagramSignalLevel.High : DiagramSignalLevel.Low));
    }

    float at = lane.Left, y = lane.Bottom;
    var open = false;
    for (var i = 0; i < changes.Count; ++i) {
      var change = changes[i];
      var next = x(change.Time);
      var end = i + 1 < changes.Count ? x(changes[i + 1].Time) : lane.Right;
      if (change.Level is DiagramSignalLevel.X or DiagramSignalLevel.Unknown or DiagramSignalLevel.Data) {
        To(next);
        Close();
        this.Block(context, lane, next, end, change, color);
        at = end;
        // Whatever comes next begins on its own level.
        y = i + 1 < changes.Count ? LevelOf(lane, changes[i + 1].Level) : y;
        continue;
      }

      To(next);
      y = LevelOf(lane, change.Level);
      // An analog signal moves to its next level, a digital one jumps there.
      if (this.Type == DiagramSignalType.Analog && i + 1 < changes.Count && changes[i + 1].Level is not (DiagramSignalLevel.X or DiagramSignalLevel.Unknown or DiagramSignalLevel.Data)) {
        scene.Vertex(new(next, y));
        open = true;
        at = end;
        y = LevelOf(lane, changes[i + 1].Level);
        scene.Vertex(new(end, y));
        continue;
      }

      scene.Vertex(new(next, y));
      open = true;
      at = next;
    }

    To(lane.Right);
    Close();

    void To(float until) {
      if (until <= at + 0.01f)
        return;

      scene.Vertex(new(at, y));
      scene.Vertex(new(until, y));
      open = true;
      at = until;
    }

    void Close() {
      if (open)
        scene.EndLine(color, 2);
      open = false;
    }
  }

  private static float LevelOf(RectangleF lane, DiagramSignalLevel level) => level switch {
    DiagramSignalLevel.High or DiagramSignalLevel.Rising => lane.Top,
    DiagramSignalLevel.HighZ => lane.Top + lane.Height / 2,
    _ => lane.Bottom,
  };

  private void DrawBus(DiagramLayoutContext context, RectangleF lane, Func<double, float> x, Color color) {
    var middle = lane.Top + lane.Height / 2;
    var start = this.Changes.Count > 0 ? x(this.Changes[0].Time) : lane.Right;
    if (start > lane.Left)
      context.Scene.Line(new(lane.Left, middle), new(start, middle), color, 2);
    for (var i = 0; i < this.Changes.Count; ++i) {
      var change = this.Changes[i];
      float from = x(change.Time), to = i + 1 < this.Changes.Count ? x(this.Changes[i + 1].Time) : lane.Right;
      if (change.Level == DiagramSignalLevel.HighZ)
        context.Scene.Line(new(from, middle), new(to, middle), color, 2);
      else
        this.Block(context, lane, from, to, change, color);
    }
  }

  /// <summary>Draws a time in which data or nothing certain is on the line.</summary>
  private void Block(DiagramLayoutContext context, RectangleF lane, float from, float to, DiagramSignalTransition change, Color color) {
    if (to - from < 1)
      return;

    var scene = context.Scene;
    var middle = lane.Top + lane.Height / 2;
    var slant = Math.Min(5, (to - from) / 2);
    var unknown = change.Level is DiagramSignalLevel.X or DiagramSignalLevel.Unknown;
    ReadOnlySpan<PointF> outline = [new(from, middle), new(from + slant, lane.Top), new(to - slant, lane.Top), new(to, middle), new(to - slant, lane.Bottom), new(from + slant, lane.Bottom)];
    scene.Polygon(outline, unknown ? context.Background : context.Tint(color), color, 1.5f);
    if (unknown)
      for (var at = from + slant; at + lane.Height / 2 <= to - slant; at += 8)
        scene.Line(new(at, lane.Bottom), new(at + lane.Height / 2, lane.Top), context.LineColor);

    var text = change.Data ?? (this.Type == DiagramSignalType.Bus && change.Level is DiagramSignalLevel.High or DiagramSignalLevel.Low ? change.Level == DiagramSignalLevel.High ? "1" : "0" : null);
    if (text is null)
      return;

    var size = context.Measure(text, context.SmallFont);
    if (size.Width <= to - from - 2 * slant)
      scene.Text(text, context.SmallFont, context.Ink, RectangleF.FromLTRB(from + slant, lane.Top, to - slant, lane.Bottom));
  }

  private static double NiceStep(double least) {
    if (!(least > 0) || !double.IsFinite(least))
      return 1;

    var power = Math.Pow(10, Math.Floor(Math.Log10(least)));
    foreach (var factor in (ReadOnlySpan<double>)[1, 2, 5])
      if (factor * power >= least)
        return factor * power;
    return 10 * power;
  }
}
