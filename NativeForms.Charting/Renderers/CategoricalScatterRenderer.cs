using System.Drawing;

namespace Hawkynt.NativeForms.Charting.Renderers;

/// <summary>A marker per point over the category of the point (<see cref="ChartType.CategoricalScatter"/>).</summary>
public sealed class CategoricalScatterRenderer : ShapeRenderer {
  /// <summary>The renderer.</summary>
  public static CategoricalScatterRenderer CategoricalScatter { get; } = new();

  private CategoricalScatterRenderer() { }

  /// <inheritdoc/>
  public override ChartType ChartType => ChartType.CategoricalScatter;

  /// <inheritdoc/>
  public override bool IsCategorical => true;

  /// <inheritdoc/>
  public override bool StartsFromZero => false;

  /// <inheritdoc/>
  protected override LegendSymbolType LegendSymbol => LegendSymbolType.Circle;

  /// <inheritdoc/>
  protected override void LayoutShapes(ChartRenderContext context, ChartShapes shapes) {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(shapes);
    for (var s = 0; s < context.Series.Count; ++s) {
      var series = context.Series[s];
      for (var i = 0; i < series.Points.Count; ++i) {
        var point = series.Points.Items[i];
        if (!IsShown(point))
          continue;

        var place = context.ToPixel(context.CategoryOf(series, i), point.Y, series.YAxisType);
        shapes.Marker(s, i, place, point.MarkerStyle ?? (series.HasMarkers ? series.MarkerStyle : ChartMarkerStyle.Circle), context.Scale(series.MarkerSize + 2), this.ColorOf(series, i), context.Chart!.BackColor);
        context.AddLabel(series, i, place);
      }
    }
  }
}
