using System.Drawing;
using Hawkynt.NativeForms.Charting;

namespace Hawkynt.NativeForms.Demo;

/// <summary>A small, plausible data set for every chart type of the charting package, grouped by what a chart is used for.</summary>
internal static class ChartSamples {
  /// <summary>The groups of the Chart types page and their types.</summary>
  internal static (string Name, ChartType[] Types)[] Families { get; } = [
    ("Comparison", [
      ChartType.DivergingStackedBar, ChartType.Lollipop, ChartType.DotPlot, ChartType.Dumbbell, ChartType.Bullet,
      ChartType.Radar, ChartType.PolarArea, ChartType.Nightingale, ChartType.RangePlot, ChartType.SmallMultiples,
    ]),
    ("Trend", [
      ChartType.StreamGraph, ChartType.Sparkline, ChartType.RangeArea, ChartType.BumpArea, ChartType.Barcode,
    ]),
    ("Part-to-whole", [
      ChartType.SemiCircleDonut, ChartType.NestedDonut, ChartType.Treemap, ChartType.CircularTreemap, ChartType.ConvexTreemap,
      ChartType.Sunburst, ChartType.Waffle, ChartType.Icicle, ChartType.Mosaic, ChartType.Marimekko,
      ChartType.Parliament, ChartType.Unit,
    ]),
  ];

  /// <summary>A chart of <paramref name="type"/> with sample data.</summary>
  internal static Chart Create(ChartType type) {
    var chart = new Chart { ChartType = type };
    switch (type) {
      case ChartType.DivergingStackedBar:
        chart.Title = "Survey answers, %";
        string[] questions = ["Easy to learn", "Fast enough", "Good value", "Would recommend"];
        Labelled(chart, "Disagree", questions, -18, -9, -24, -12);
        Labelled(chart, "Strongly disagree", questions, -7, -4, -13, -5);
        Labelled(chart, "Agree", questions, 41, 48, 32, 39);
        Labelled(chart, "Strongly agree", questions, 22, 31, 14, 35);
        break;
      case ChartType.Lollipop:
        chart.Title = "Deliveries per depot";
        chart.ShowLegend = false;
        chart.ShowDataLabels = true;
        Labelled(chart, "Deliveries", ["Bremen", "Köln", "Leipzig", "Ulm", "Kiel"], 128, 164, 97, 61, 83);
        break;
      case ChartType.DotPlot:
        chart.Title = "Response time, ms";
        Labelled(chart, "Median", ["Search", "Login", "Basket", "Checkout", "Export"], 42, 65, 71, 118, 164);
        Labelled(chart, "95th percentile", ["Search", "Login", "Basket", "Checkout", "Export"], 96, 131, 148, 214, 297);
        break;
      case ChartType.Dumbbell:
        chart.Title = "Renewables share, %";
        Labelled(chart, "2015", ["Wind", "Solar", "Biomass", "Hydro"], 12.3, 6.0, 6.9, 2.9);
        Labelled(chart, "2024", ["Wind", "Solar", "Biomass", "Hydro"], 26.9, 14.4, 7.2, 4.1);
        chart.ShowDataLabels = true;
        break;
      case ChartType.Bullet: {
        chart.Title = "This quarter against target";
        chart.ShowLegend = false;
        var actual = chart.Series.Add("Actual");
        actual.Points.AddXY("Revenue", 268, 250, 150, 225, 300);
        actual.Points.AddXY("Orders", 187, 220, 120, 190, 260);
        actual.Points.AddXY("Profit", 95, 80, 40, 75, 110);
        break;
      }
      case ChartType.Radar:
        chart.Title = "Bike test";
        string[] criteria = ["Comfort", "Handling", "Brakes", "Weight", "Range", "Price"];
        Labelled(chart, "Tourer", criteria, 9, 6, 8, 4, 9, 5);
        Labelled(chart, "Racer", criteria, 4, 9, 7, 9, 5, 3);
        break;
      case ChartType.PolarArea:
      case ChartType.Nightingale:
        chart.Title = type == ChartType.PolarArea ? "Calls by weekday (radius)" : "Calls by weekday (area)";
        Labelled(chart, "Calls", ["Mon", "Tue", "Wed", "Thu", "Fri", "Sat"], 62, 48, 51, 39, 57, 18);
        break;
      case ChartType.RangePlot: {
        chart.Title = "Temperature, °C";
        chart.ShowLegend = false;
        var range = chart.Series.Add("Temperature");
        double[] low = [-2, -1, 2, 5, 9, 12, 14], high = [4, 6, 11, 16, 20, 24, 26];
        for (var i = 0; i < low.Length; ++i)
          range.Points.AddXY(Months[i], low[i], high[i], (low[i] + high[i]) / 2);
        break;
      }
      case ChartType.SmallMultiples:
        chart.Title = "Visitors per site";
        for (var site = 0; site < 6; ++site)
          Values(chart, $"Site {(char)('A' + site)}", Wave(12, 40 + site * 6, 6 + site * 2, site));
        break;

      case ChartType.StreamGraph:
        chart.Title = "Listening hours by genre";
        for (var genre = 0; genre < 5; ++genre) {
          var stream = Values(chart, ((string[])["Rock", "Pop", "Jazz", "Classical", "Podcasts"])[genre], Wave(24, 20 + genre % 3 * 8, 14, genre * 2));
          for (var i = 0; i < stream.Points.Count; ++i)
            stream.Points[i].Y = Math.Max(1, stream.Points[i].Y);
        }

        break;
      case ChartType.Sparkline:
        chart.Title = "Last 30 days";
        chart.ShowDataLabels = true;
        Values(chart, "CPU", Wave(30, 50, 22, 1));
        Values(chart, "Memory", Wave(30, 60, 8, 4));
        Values(chart, "Disk", Wave(30, 30, 16, 7));
        break;
      case ChartType.RangeArea: {
        chart.Title = "Forecast with its range";
        chart.ShowLegend = false;
        var forecast = chart.Series.Add("Forecast");
        var middles = Wave(14, 60, 12, 3);
        for (var i = 0; i < middles.Length; ++i)
          forecast.Points.AddXY(i + 1, Math.Round(middles[i] - 3 - i * 0.9, 1), Math.Round(middles[i] + 3 + i * 0.9, 1), middles[i]);
        break;
      }
      case ChartType.BumpArea:
        chart.Title = "Club ranking by season";
        double[][] clubs = [[1, 2, 2, 1, 1, 3], [2, 1, 3, 3, 2, 1], [3, 4, 1, 2, 4, 2], [4, 3, 4, 4, 3, 4]];
        for (var club = 0; club < clubs.Length; ++club)
          Labelled(chart, $"Club {club + 1}", ["2019", "2020", "2021", "2022", "2023", "2024"], clubs[club]);
        break;
      case ChartType.Barcode: {
        chart.Title = "Mean temperature by year";
        chart.ShowLegend = false;
        var years = chart.Series.Add("Temperature");
        years.LineWidth = 4;
        var temperatures = Wave(60, 9, 0.6, 5);
        for (var i = 0; i < temperatures.Length; ++i)
          years.Points.AddXY(1965d + i, Math.Round(temperatures[i] + i * 0.03, 2));
        break;
      }

      case ChartType.SemiCircleDonut:
        chart.Title = "Energy mix";
        Labelled(chart, "Mix", ["Wind", "Solar", "Gas", "Coal", "Other"], 34, 21, 17, 16, 12);
        chart.Series[0].LabelFormat = "0'%'";
        chart.ShowDataLabels = true;
        break;
      case ChartType.NestedDonut:
        chart.Title = "Revenue by channel";
        Labelled(chart, "2024", ["Shop", "Web", "Partners"], 38, 47, 15);
        Labelled(chart, "2020", ["Shop", "Web", "Partners"], 61, 24, 15);
        Labelled(chart, "2016", ["Shop", "Web", "Partners"], 80, 9, 11);
        break;
      case ChartType.Treemap:
      case ChartType.CircularTreemap:
      case ChartType.ConvexTreemap:
      case ChartType.Sunburst:
      case ChartType.Icicle: {
        chart.Title = "Disk usage, GB";
        chart.ShowLegend = type is ChartType.CircularTreemap or ChartType.ConvexTreemap;
        var disk = chart.Series.Add("Disk");
        foreach (var (id, parent, size) in new (string, string?, double)[] {
                   ("Home", null, 0), ("System", null, 0), ("Media", null, 0), ("Backup", null, 90),
                   ("Photos", "Media", 74), ("Music", "Media", 41), ("Films", "Media", 118),
                   ("Documents", "Home", 22), ("Projects", "Home", 0), ("Mail", "Home", 14),
                   ("Sources", "Projects", 31), ("Builds", "Projects", 27),
                   ("Programs", "System", 46), ("Libraries", "System", 28), ("Logs", "System", 7),
                 })
          disk.Points.Add(new ChartNode(id, id, size, parent));
        break;
      }
      case ChartType.Waffle:
        chart.Title = "How people commute";
        Labelled(chart, "Commute", ["Car", "Train", "Bike", "On foot"], 47, 26, 18, 9);
        break;
      case ChartType.Mosaic:
      case ChartType.Marimekko:
        chart.Title = type == ChartType.Mosaic ? "Tickets by cabin" : "Market by region";
        string[] parts = type == ChartType.Mosaic ? ["First", "Second", "Third"] : ["Phones", "Tablets", "Laptops"];
        Labelled(chart, type == ChartType.Mosaic ? "Women" : "Europe", parts, 144, 103, 196);
        Labelled(chart, type == ChartType.Mosaic ? "Men" : "Asia", parts, 179, 168, 493);
        Labelled(chart, type == ChartType.Mosaic ? "Children" : "America", parts, 60, 124, 109);
        chart.ShowDataLabels = true;
        break;
      case ChartType.Parliament:
        chart.Title = "Seats";
        Labelled(chart, "Seats", ["Left", "Greens", "Centre", "Liberals", "Right"], 39, 118, 206, 92, 152);
        break;
      case ChartType.Unit:
        chart.Title = "Volunteers";
        Labelled(chart, "Volunteers", ["North", "South", "East"], 42, 27, 18);
        break;
    }

    return chart;
  }

  private static string[] Months => ["Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec"];

  private static ChartSeries Labelled(Chart chart, string name, string[] labels, params double[] values) {
    var series = chart.Series.Add(name);
    for (var i = 0; i < labels.Length; ++i)
      series.Points.AddXY(labels[i], values[i]);
    return series;
  }

  private static ChartSeries Values(Chart chart, string name, params double[] values) {
    var series = chart.Series.Add(name);
    foreach (var value in values)
      series.Points.AddY(value);
    return series;
  }

  /// <summary>A repeatable up and down with a little unrest.</summary>
  private static double[] Wave(int count, double middle, double swing, int seed) {
    var values = new double[count];
    var random = new Random(seed + 1);
    for (var i = 0; i < count; ++i)
      values[i] = Math.Round(middle + swing * Math.Sin(i * 0.7 + seed) + (random.NextDouble() - 0.5) * swing, 1);
    return values;
  }
}
