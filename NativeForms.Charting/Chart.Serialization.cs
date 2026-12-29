using System.Drawing;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms.Charting;

public partial class Chart {
  /// <summary>Saves the chart to XML and loads it again, whole or only its look; reads files and templates of DataVisualization.</summary>
  [DesignerBrowsable(false)]
  public ChartSerializer Serializer => (_output ??= new()).Serializer ??= new(this);

  /// <summary>
  /// Gives the chart the look of a template: a file with <c>_Template_</c> on its series, areas, legends and titles, each
  /// of which counts for one or for all of the chart's. The data stay as they are.
  /// </summary>
  /// <param name="name">The path of the file.</param>
  /// <exception cref="InvalidOperationException">The file is no template.</exception>
  public void LoadTemplate(string name) {
    ArgumentException.ThrowIfNullOrEmpty(name);
    using var stream = File.OpenRead(!File.Exists(name) && Path.DirectorySeparatorChar == '/' ? name.Replace('\\', '/') : name);
    this.LoadTemplate(stream);
  }

  /// <inheritdoc cref="LoadTemplate(string)"/>
  /// <param name="stream">The file.</param>
  public void LoadTemplate(Stream stream) {
    ArgumentNullException.ThrowIfNull(stream);
    this.Serializer.LoadTemplate(stream);
  }

  /// <summary>Sorts, fills, filters and groups the points of the series, and gives their statistics.</summary>
  [DesignerBrowsable(false)]
  public ChartDataManipulator DataManipulator => (_output ??= new()).Data ??= new(this);

  // What the file reads without creating it.
  internal ChartSurfaceStyle? Surface => _look?.Surface;
  internal ChartSurfaceStyle OwnSurface => (_look ??= new()).OwnSurface;
  internal ChartBorderSkin? OwnSkin => _look?.Skin;
  internal ChartSeriesCollection? OwnSeries => _series;
  internal ChartAreaCollection? OwnAreas => _areas;
  internal ChartLegendCollection? OwnLegends => _legends;
  internal ChartTitleCollection? OwnTitles => _titles;
  internal ChartNamedElementCollection<ChartAnnotation>? OwnNotes => _notes?.Items;

  internal bool HasOwnBackColor => !this.ExplicitBackColor.IsEmpty;
  internal bool HasOwnForeColor => !this.ExplicitForeColor.IsEmpty;

  /// <summary>The area or legend a chart without any shows, which may have been set up through <see cref="DefaultArea"/> and <see cref="DefaultLegend"/>.</summary>
  internal ChartArea? ImpliedArea => _implicitArea;

  internal ChartLegend? ImpliedLegend => this.ShowLegend ? _implicitLegend : null;

  internal void ForgetImplied() => (_implicitArea, _implicitLegend) = (null, null);
}
