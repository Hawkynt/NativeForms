using System.Drawing;
using Hawkynt.NativeForms.Charting;

namespace Hawkynt.NativeForms.Demo;

internal sealed partial class MainForm {
  /// <summary>
  /// The Chart types page (#555): every further type of the charting package with a small data set, one
  /// group at a time, picked on the left. Clicking a point reports it in the status line.
  /// </summary>
  private TabPage BuildChartTypesPage() {
    var page = new TabPage("Chart types") { ImageIndex = _IconBlue };
    var families = new ListBox { Bounds = new(16, 12, 150, 592) };
    foreach (var (name, _) in ChartSamples.Families)
      families.Items.Add(name);

    var panel = new Panel { Bounds = new(176, 12, 1112, 592) };
    page.Controls.AddRange(families, panel);
    families.SelectedIndexChanged += (_, _) => ShowFamily();
    families.SelectedIndex = 0;
    if (panel.Controls.Count == 0)
      ShowFamily();

    this.Publish("chartTypes.families", families);
    return page;

    void ShowFamily() {
      var index = families.SelectedIndex;
      if (index < 0)
        return;

      for (var i = panel.Controls.Count - 1; i >= 0; --i) {
        var old = panel.Controls[i];
        panel.Controls.Remove(old);
        old.Dispose();
      }

      var types = ChartSamples.Families[index].Types;
      var columns = types.Length <= 4 ? 2 : types.Length <= 6 ? 3 : types.Length <= 12 ? 4 : 5;
      var rows = (types.Length + columns - 1) / columns;
      const int gap = 8;
      int width = (panel.Width - gap * (columns - 1)) / columns, height = (panel.Height - gap * (rows - 1)) / rows;
      for (var i = 0; i < types.Length; ++i) {
        var chart = ChartSamples.Create(types[i]);
        chart.Bounds = new(i % columns * (width + gap), i / columns * (height + gap), width, height);
        chart.DataPointClicked += (_, e) => this.SetStatus($"Chart: {e.Series.Name} point {e.PointIndex + 1} ({e.DataPoint}).");
        panel.Controls.Add(chart);
      }
    }
  }
}
