namespace Hawkynt.NativeForms.Charting.Renderers;

/// <summary>What the charts of a hierarchy share: they fill the area without axes and the legend lists the top level.</summary>
public abstract class TreeRenderer : ShapeRenderer {
  private protected TreeRenderer() { }

  /// <inheritdoc/>
  public override bool UsesAxes => false;

  /// <inheritdoc/>
  public override void GetLegendItems(ChartSeries series, IList<LegendItem> items) {
    ArgumentNullException.ThrowIfNull(series);
    ArgumentNullException.ThrowIfNull(items);
    var alone = true;
    if (series.Chart is { } chart)
      foreach (var other in chart.Series.Items)
        alone &= ReferenceEquals(other, series) || !ReferenceEquals(other.Renderer, this);

    if (!alone) {
      base.GetLegendItems(series, items);
      return;
    }

    var place = 0;
    foreach (var index in ChartTree.TopLevel(series)) {
      var point = series.Points.Items[index];
      if (!point.IsVisibleInLegend) {
        ++place;
        continue;
      }

      items.Add(new() {
        Text = point.LegendText ?? point.ShownAxisLabel ?? (index + 1).ToString(System.Globalization.CultureInfo.CurrentCulture),
        Color = point.Color.IsEmpty ? series.Chart?.PaletteColor(place) ?? series.EffectiveColor : point.Color,
        Visible = series.Visible && !point.Hidden,
        Series = series,
        PointIndex = index,
        Tag = point,
      });
      ++place;
    }
  }

  /// <summary>The name of a node and, when labels are on, its value.</summary>
  private protected static string TextOf(ChartRenderContext context, ChartTree.Node node) {
    if (node.Point < 0)
      return node.Name;

    var series = context.Series[node.Series];
    var point = series.Points.Items[node.Point];
    return point.ShownLabel is not null ? context.Chart!.FormatLabel(series, node.Point, double.NaN)
      : WantsLabel(context, series, point) ? $"{node.Name} {ValueText(series, node.Value)}"
      : node.Name;
  }
}
