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
      ChartType.RangeColumn, ChartType.RangeBar, ChartType.Polar,
    ]),
    ("Trend", [
      ChartType.StreamGraph, ChartType.Sparkline, ChartType.RangeArea, ChartType.BumpArea, ChartType.Barcode,
      ChartType.SplineArea, ChartType.SplineRange,
    ]),
    ("Part-to-whole", [
      ChartType.SemiCircleDonut, ChartType.NestedDonut, ChartType.Treemap, ChartType.CircularTreemap, ChartType.ConvexTreemap,
      ChartType.Sunburst, ChartType.Waffle, ChartType.Icicle, ChartType.Mosaic, ChartType.Marimekko,
      ChartType.Parliament, ChartType.Unit,
    ]),
    ("Distribution", [
      ChartType.Histogram, ChartType.RadialHistogram, ChartType.BoxPlot, ChartType.Violin, ChartType.Density,
      ChartType.Beeswarm, ChartType.StripPlot, ChartType.JitterPlot, ChartType.Ridgeline, ChartType.Horizon,
      ChartType.Cumulative, ChartType.PopulationPyramid, ChartType.OneDimensionalHeatmap, ChartType.ErrorBar,
    ]),
    ("Correlation", [
      ChartType.CategoricalScatter, ChartType.ConnectedScatter, ChartType.QuadrantChart, ChartType.Heatmap, ChartType.MatrixChart,
      ChartType.Correlogram, ChartType.ScatterMatrix, ChartType.Hexbin, ChartType.Contour,
    ]),
    ("Ranking", [
      ChartType.OrderedBar, ChartType.Slope, ChartType.Bump, ChartType.ParallelCoordinates, ChartType.RadialBar,
      ChartType.TableHeatmap, ChartType.TableChart,
    ]),
    ("Geospatial", [
      ChartType.Choropleth, ChartType.GeographicHeatmap, ChartType.TileMap, ChartType.BubbleMap, ChartType.ConnectionMap,
      ChartType.DotMap,
    ]),
    ("Temporal", [
      ChartType.Timeline, ChartType.Gantt, ChartType.CalendarHeatmap, ChartType.Seasonal, ChartType.Spiral,
    ]),
    ("Financial", [
      ChartType.Waterfall, ChartType.Kagi, ChartType.Renko, ChartType.PointFigure, ChartType.ThreeLineBreak,
    ]),
    ("Specialized", [
      ChartType.Funnel, ChartType.Pyramid, ChartType.Gauge, ChartType.CircularGauge, ChartType.WordCloud,
      ChartType.Pictogram, ChartType.IconArray, ChartType.Venn, ChartType.EulerDiagram,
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
        chart.Title = "Quarter and target";
        chart.ShowLegend = false;
        var actual = chart.Series.Add("Actual");
        actual.Points.AddXY("Revenue", 268, 250, 150, 225, 300);
        actual.Points.AddXY("Orders", 187, 220, 120, 190, 260);
        actual.Points.AddXY("Profit", 95, 80, 40, 75, 110);
        break;
      }
      case ChartType.Radar:
        chart.Title = "Bike test";
        string[] criteria = ["Comfort", "Grip", "Brakes", "Weight", "Range", "Price"];
        Labelled(chart, "Tourer", criteria, 9, 6, 8, 4, 9, 5);
        Labelled(chart, "Racer", criteria, 4, 9, 7, 9, 5, 3);
        break;
      case ChartType.PolarArea:
      case ChartType.Nightingale:
        chart.Title = type == ChartType.PolarArea ? "Calls (radius)" : "Calls (area)";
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
      case ChartType.Polar: {
        chart.Title = "Aerial, dB over angle";
        ChartSeries front = chart.Series.Add("Front"), rear = chart.Series.Add("Rear");
        for (var angle = 0; angle <= 360; angle += 10) {
          var radians = angle * Math.PI / 180;
          front.Points.AddXY(angle, Math.Round(12 + 11 * Math.Cos(radians), 2));
          rear.Points.AddXY(angle, Math.Round(8 * Math.Abs(Math.Sin(2 * radians)), 2));
        }

        break;
      }
      case ChartType.RangeColumn: {
        chart.Title = "Opening hours";
        chart.YAxis.LabelStyle.Format = "0':00'";
        foreach (var (name, from, to) in new (string, double[], double[])[] { ("Shop", [9, 9, 9, 9, 9, 10], [18, 18, 18, 20, 18, 14]), ("Workshop", [7, 7, 7, 7, 7, 8], [16, 16, 16, 16, 13, 12]) }) {
          var hours = chart.Series.Add(name);
          for (var i = 0; i < from.Length; ++i)
            hours.Points.AddXY(((string[])["Mon", "Tue", "Wed", "Thu", "Fri", "Sat"])[i], from[i], to[i]);
        }

        break;
      }
      case ChartType.RangeBar: {
        chart.Title = "Plan and progress";
        chart.YAxis.ScaleType = ChartScaleType.DateTime;
        chart.YAxis.LabelStyle.Format = "MM/dd";
        var start = new DateTime(2025, 3, 3).ToOADate();
        ChartSeries tasks = chart.Series.Add("Planned"), done = chart.Series.Add("Done");
        foreach (var (row, name, from, to, reached) in new (int, string, int, int, int)[] { (1, "Design", 0, 4, 4), (2, "Build", 5, 11, 11), (3, "Test", 8, 15, 12), (1, "Design", 12, 15, 13), (4, "Launch", 16, 20, 16) }) {
          tasks.Points[tasks.Points.AddXY(row, start + from, start + to)].AxisLabel = name;
          if (reached > from)
            done.Points.AddXY(row, start + from, start + reached);
        }

        tasks.Options.PointWidth = 0.7;
        done.Options.PointWidth = 0.25;
        done.Options.DrawSideBySide = false;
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
      case ChartType.SplineArea:
        chart.Title = "Visitors and buyers";
        Values(chart, "Visitors", Wave(12, 60, 22, 1));
        Values(chart, "Buyers", Wave(12, 25, 10, 4));
        break;
      case ChartType.RangeArea:
      case ChartType.SplineRange: {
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

      case ChartType.Histogram:
        chart.Title = "Parcel weight, kg";
        chart.ShowLegend = false;
        chart.Series.Add("Parcels").Points.AddRange(ChartStatistics.Histogram(Bell(400, 12, 3.5, 1), 14));
        break;
      case ChartType.RadialHistogram: {
        chart.Title = "Calls by hour";
        chart.ShowLegend = false;
        var hours = chart.Series.Add("Calls");
        for (var hour = 0; hour < 24; ++hour)
          hours.Points.AddXY($"{hour}h", Math.Round(8 + 30 * Math.Max(0, Math.Sin((hour - 6) / 14.0 * Math.PI)) + hour * 5 % 4));
        break;
      }
      case ChartType.ErrorBar: {
        chart.Title = "Growth, cm";
        var growth = Labelled(chart, "Mean", ["Sand", "Loam", "Clay", "Peat"], 14, 23, 17, 26);
        growth.ChartType = ChartType.Column;
        var error = chart.Series.Add("Deviation");
        error.Options.ErrorBarSeries = "Mean";
        error.Options.ErrorBarType = ChartErrorBarType.Percentage;
        error.Options.ErrorBarAmount = 15;
        break;
      }
      case ChartType.BoxPlot:
      case ChartType.Violin: {
        chart.Title = type == ChartType.BoxPlot ? "Marks by class" : "Waiting time, min";
        chart.ShowLegend = false;
        var groups = chart.Series.Add("Values");
        string[] names = type == ChartType.BoxPlot ? ["7a", "7b", "8a", "8b"] : ["Mon", "Wed", "Fri", "Sat"];
        for (var i = 0; i < names.Length; ++i)
          groups.Points.Add(new SampledPoint(names[i], Bell(80, 50 + i % 3 * 9, 9 + i * 2, i + 2)));
        break;
      }
      case ChartType.Density:
        chart.Title = "Height, cm";
        chart.Series.Add("Women").Points.AddRange(ChartStatistics.Density(Bell(300, 166, 6.5, 3)));
        chart.Series.Add("Men").Points.AddRange(ChartStatistics.Density(Bell(300, 179, 7, 4)));
        chart.YAxis.LabelStyle.Format = "P0";
        break;
      case ChartType.Beeswarm:
      case ChartType.StripPlot:
      case ChartType.JitterPlot:
        chart.Title = type switch { ChartType.Beeswarm => "Reaction time, ms", ChartType.StripPlot => "Load time, ms", _ => "Queue length" };
        chart.ShowLegend = false;
        for (var group = 0; group < 3; ++group)
          Values(chart, $"Group {group + 1}", Bell(60, 240 + group * 40, 32, group + 5));
        break;
      case ChartType.Ridgeline:
        chart.Title = "Temperature by month";
        for (var month = 0; month < 6; ++month)
          chart.Series.Add(Months[month]).Points.AddRange(ChartStatistics.Density(Bell(200, 2 + month * 3.4, 3.4, month + 9)));
        break;
      case ChartType.Horizon:
        chart.Title = "Deviation from plan";
        for (var plant = 0; plant < 5; ++plant)
          for (var row = chart.Series.Add($"Plant {plant + 1}").Points; row.Count < 80;)
            row.AddY(8 * Math.Sin(row.Count * 0.09 + plant * 1.3) + 4 * Math.Sin(row.Count * 0.31 + plant));
        chart.XAxis.Interval = 10;
        break;
      case ChartType.Cumulative: {
        chart.Title = "Orders delivered within … days";
        foreach (var (carrier, mean) in new (string, double)[] { ("Post", 3.4), ("Courier", 1.8) }) {
          var orders = chart.Series.Add(carrier);
          orders.ShowMarkers = false;
          foreach (var days in Bell(60, mean, 0.8, (int)(mean * 10)))
            orders.Points.AddXY(Math.Max(0.2, days), 1d);
        }

        break;
      }
      case ChartType.PopulationPyramid:
        chart.Title = "Members by age";
        string[] ages = ["80+", "70–79", "60–69", "50–59", "40–49", "30–39", "20–29", "10–19", "0–9"];
        Labelled(chart, "Women", ages, 210, 340, 480, 610, 560, 520, 470, 430, 390);
        Labelled(chart, "Men", ages, 120, 270, 440, 630, 590, 560, 500, 450, 410);
        break;
      case ChartType.OneDimensionalHeatmap:
        chart.Title = "Sunshine hours";
        Labelled(chart, "Hamburg", Months, 46, 71, 129, 187, 233, 224, 231, 213, 156, 108, 55, 37);
        Labelled(chart, "Freiburg", Months, 56, 83, 137, 171, 201, 223, 249, 228, 167, 112, 66, 48);
        break;

      case ChartType.CategoricalScatter: {
        chart.Title = "Test runs, s";
        string[] machines = ["linux", "windows", "macos", "arm"];
        Labelled(chart, "Debug", machines, 41, 58, 47, 66);
        Labelled(chart, "Release", machines, 33, 44, 36, 52);
        Labelled(chart, "AOT", machines, 21, 29, 24, 31);
        break;
      }
      case ChartType.ConnectedScatter: {
        chart.Title = "Price and demand by year";
        chart.ShowLegend = false;
        chart.XAxis.IsStartedFromZero = false;
        chart.YAxis.IsStartedFromZero = false;
        var years = chart.Series.Add("Years");
        (double Price, double Demand)[] path = [(42, 80), (48, 74), (56, 72), (60, 61), (54, 56), (47, 60), (44, 68), (51, 86)];
        for (var i = 0; i < path.Length; ++i)
          years.Points.Add(new ChartPoint(path[i].Price, path[i].Demand, $"{2018 + i}"));
        break;
      }
      case ChartType.QuadrantChart: {
        chart.Title = "Effort and benefit";
        chart.ShowLegend = false;
        var ideas = chart.Series.Add("Ideas");
        ideas.Options.QuadrantNames = ["Plan", "Do first", "Fill in", "Drop"];
        ideas.MarkerSize = 10;
        foreach (var (name, effort, benefit) in new[] { ("Search", 2.5, 8), ("Export", 4, 6.2), ("Sync", 8.2, 8.8), ("Skins", 6.4, 2.4), ("Icons", 1.5, 2.8), ("Mobile", 9, 5.8) })
          ideas.Points.Add(new ChartPoint(effort, benefit, name));
        (chart.XAxis.Minimum, chart.XAxis.Maximum, chart.YAxis.Minimum, chart.YAxis.Maximum) = (0, 10, 0, 10);
        break;
      }
      case ChartType.Heatmap: {
        chart.Title = "Visits by hour";
        string[] hours = ["8", "9", "10", "11", "12", "13", "14", "15", "16", "17"];
        var noise = new Random(4);
        foreach (var day in new[] { "Mon", "Tue", "Wed", "Thu", "Fri", "Sat" })
          Labelled(chart, day, hours, Array.ConvertAll(hours, hour => Math.Round(40 + 30 * Math.Sin((int.Parse(hour) - 7) / 3.2) + noise.Next(20) - (day == "Sat" ? 25 : 0))));
        break;
      }
      case ChartType.MatrixChart: {
        chart.Title = "Recognized as";
        string[] shapes = ["Circle", "Square", "Star", "Cross"];
        double[,] counts = { { 48, 1, 0, 1 }, { 2, 45, 1, 2 }, { 0, 3, 41, 6 }, { 1, 0, 5, 44 } };
        var cells = chart.Series.Add("Answers");
        for (var row = 0; row < 4; ++row)
          for (var column = 0; column < 4; ++column)
            cells.Points.Add(new ChartCell(row, column, counts[row, column]) { RowLabel = shapes[row], AxisLabel = shapes[column] });
        break;
      }
      case ChartType.Correlogram:
      case ChartType.ScatterMatrix: {
        chart.Title = type == ChartType.Correlogram ? "What goes with what" : "Cars: every measure against every other";
        double[] weight = Bell(60, 1400, 220, 1), noise = Bell(180, 0, 1, 2);
        Values(chart, "Weight", weight);
        Values(chart, "Power", Array.ConvertAll(Enumerable(60), i => weight[i] / 11 + 14 * noise[i]));
        Values(chart, "Range", Array.ConvertAll(Enumerable(60), i => 900 - weight[i] / 4 + 40 * noise[i + 60]));
        Values(chart, "Age", Array.ConvertAll(Enumerable(60), i => 6 + 2 * noise[i + 120]));
        break;
      }
      case ChartType.Hexbin: {
        chart.Title = "Clicks on the page";
        chart.ShowLegend = false;
        var clicks = chart.Series.Add("Clicks");
        double[] x = Bell(900, 40, 14, 5), y = Bell(900, 55, 16, 6), x2 = Bell(300, 75, 7, 7), y2 = Bell(300, 30, 7, 8);
        for (var i = 0; i < x.Length; ++i)
          clicks.Points.AddXY(Math.Clamp(x[i], 1, 99), Math.Clamp(y[i], 1, 99));
        for (var i = 0; i < x2.Length; ++i)
          clicks.Points.AddXY(Math.Clamp(x2[i], 1, 99), Math.Clamp(y2[i], 1, 99));
        break;
      }
      case ChartType.Contour: {
        chart.Title = "Terrain, m";
        var heights = chart.Series.Add("Height");
        for (var row = 0; row < 10; ++row)
          for (var column = 0; column < 14; ++column)
            heights.Points.Add(new ChartCell(row, column, Math.Round(200 + 420 * Math.Exp(-(Math.Pow(column - 4, 2) + Math.Pow(row - 3.5, 2)) / 9) + 300 * Math.Exp(-(Math.Pow(column - 10, 2) / 6 + Math.Pow(row - 6.5, 2) / 4)))));
        break;
      }

      case ChartType.OrderedBar:
        chart.Title = "Wood used, m³";
        chart.ShowLegend = false;
        chart.Series.Add("m³").IsValueShownAsLabel = true;
        string[] woods = ["Oak", "Spruce", "Beech", "Larch", "Pine", "Maple"];
        for (var i = 0; i < woods.Length; ++i)
          chart.Series[0].Points.AddXY(woods[i], new[] { 24, 61, 38, 17, 52, 9 }[i]);
        break;
      case ChartType.Slope: {
        chart.Title = "Market share, %";
        string[] ends = ["2020", "2025"];
        Labelled(chart, "North", ends, 34, 41);
        Labelled(chart, "East", ends, 28, 19);
        Labelled(chart, "South", ends, 22, 24);
        Labelled(chart, "West", ends, 16, 17);
        break;
      }
      case ChartType.Bump: {
        chart.Title = "Points per season, by rank";
        string[] seasons = ["2020", "2021", "2022", "2023", "2024", "2025"];
        Labelled(chart, "Lions", seasons, 61, 55, 48, 66, 70, 58);
        Labelled(chart, "Bears", seasons, 58, 60, 62, 52, 49, 61);
        Labelled(chart, "Hawks", seasons, 45, 49, 57, 59, 63, 66);
        Labelled(chart, "Foxes", seasons, 40, 52, 41, 47, 55, 44);
        Labelled(chart, "Otters", seasons, 38, 36, 44, 40, 42, 50);
        break;
      }
      case ChartType.ParallelCoordinates: {
        chart.Title = "Three laptops";
        string[] measures = ["Price", "Weight", "Hours", "Score"];
        Labelled(chart, "Light", measures, 1400, 1.1, 14, 71);
        Labelled(chart, "Allround", measures, 950, 1.6, 10, 78);
        Labelled(chart, "Power", measures, 2300, 2.4, 6, 95);
        break;
      }
      case ChartType.RadialBar: {
        chart.Title = "Steps per day";
        chart.ShowLegend = false;
        var steps = chart.Series.Add("Steps");
        foreach (var (day, count) in new (string, double)[] { ("Mon", 8200), ("Tue", 6400), ("Wed", 9800), ("Thu", 4300), ("Fri", 7600) })
          steps.Points.AddXY(day, count);
        break;
      }
      case ChartType.TableHeatmap:
      case ChartType.TableChart: {
        chart.Title = "Plants";
        string[] plants = ["Hamburg", "Kiel", "Leipzig", "Mainz", "Ulm"];
        Labelled(chart, "Units", plants, 1240, 860, 1910, 1475, 640);
        Labelled(chart, "Scrap", plants, 0.021, 0.034, 0.012, 0.017, 0.041);
        Labelled(chart, "Shifts", plants, 3, 2, 3, 3, 1);
        chart.Series[1].LabelFormat = "P1";
        break;
      }

      case ChartType.Choropleth:
        chart.Title = "Rain per year, mm";
        chart.Series.Add("Rain").Points.AddRange(Island(820, 640, 1130, 930, 710, 560));
        break;
      case ChartType.GeographicHeatmap: {
        chart.Title = "Sightings";
        chart.Series.Add("Island").Points.AddRange(Island());
        var sightings = chart.Series.Add("Sightings");
        double[] x = Bell(70, 0, 7, 3), y = Bell(70, 0, 7, 4);
        for (var i = 0; i < x.Length; ++i)
          sightings.Points.AddXY((i % 3 == 0 ? 34 : 64) + x[i], (i % 3 == 0 ? 62 : 44) + y[i]);
        break;
      }
      case ChartType.TileMap: {
        chart.Title = "Wind power, share of demand";
        var tiles = chart.Series.Add("Share");
        tiles.LabelFormat = "P0";
        foreach (var (name, row, column, share) in new (string, int, int, double)[] {
                   ("SH", 0, 2, 1.45), ("HB", 1, 1, 0.18), ("HH", 1, 2, 0.06), ("MV", 1, 3, 1.32), ("NI", 2, 1, 0.92), ("ST", 2, 2, 0.98), ("BB", 2, 3, 1.05), ("BE", 2, 4, 0.02),
                   ("NW", 3, 0, 0.21), ("HE", 3, 1, 0.24), ("TH", 3, 2, 0.38), ("SN", 3, 3, 0.16), ("SL", 4, 0, 0.2), ("RP", 4, 1, 0.33), ("BW", 5, 1, 0.07), ("BY", 5, 2, 0.08),
                 })
          tiles.Points.Add(new ChartCell(row, column, share) { AxisLabel = name });
        break;
      }
      case ChartType.BubbleMap: {
        chart.Title = "Inhabitants";
        chart.ShowLegend = false;
        chart.Series.Add("Island").Points.AddRange(Island());
        var towns = chart.Series.Add("Towns");
        towns.IsValueShownAsLabel = true;
        foreach (var (name, x, y, size) in new (string, double, double, double)[] { ("Norhaven", 38, 74, 210), ("Port Ell", 70, 60, 640), ("Midway", 50, 48, 90), ("Sund", 28, 34, 330), ("Cape Om", 74, 26, 150) })
          towns.Points.Add(new ChartPoint(x, y, size) { AxisLabel = name, Label = "#AXISLABEL" });
        break;
      }
      case ChartType.ConnectionMap: {
        chart.Title = "Ferries per day";
        chart.ShowLegend = false;
        chart.Series.Add("Island").Points.AddRange(Island());
        var ports = chart.Series.Add("Ports");
        foreach (var (name, x, y) in new (string, double, double)[] { ("Norhaven", 38, 76), ("Port Ell", 80, 56), ("Sund", 18, 34), ("Cape Om", 74, 24) })
          ports.Points.Add(new ChartPoint(x, y) { AxisLabel = name, Label = "#AXISLABEL" });
        var ferries = chart.Series.Add("Ferries");
        ferries.Points.Add(new ChartLink("Norhaven", "Port Ell", 9));
        ferries.Points.Add(new ChartLink("Norhaven", "Sund", 4));
        ferries.Points.Add(new ChartLink("Port Ell", "Cape Om", 6));
        ferries.Points.Add(new ChartLink("Sund", "Cape Om", 2));
        ferries.Points.Add(new ChartLink("Sund", "Port Ell", 3));
        break;
      }
      case ChartType.DotMap: {
        chart.Title = "Trees counted";
        chart.Series.Add("Island").Points.AddRange(Island());
        chart.Series[0].IsVisibleInLegend = false;
        for (var kind = 0; kind < 2; ++kind) {
          var trees = chart.Series.Add(kind == 0 ? "Oaks" : "Pines");
          double[] x = Bell(110, 44 + kind * 16, 10, 20 + kind), y = Bell(110, 58 - kind * 16, 10, 30 + kind);
          for (var i = 0; i < x.Length; ++i)
            trees.Points.AddXY(x[i], y[i]);
        }

        break;
      }

      case ChartType.Timeline: {
        chart.Title = "Project";
        chart.ShowLegend = false;
        foreach (var (month, day, title, text) in new (int, int, string, string?)[] {
                   (1, 12, "Kickoff", null), (2, 20, "Prototype", "runs on Linux"), (4, 3, "Review", null), (5, 18, "Beta", "40 testers"), (6, 4, "Freeze", null), (7, 1, "Release", "version 1.0"),
                 }) {
          var events = chart.Series.Count == 0 ? chart.Series.Add("Events") : chart.Series[0];
          events.Points.Add(new TimelineEvent(new(2025, month, day), title, text));
        }

        break;
      }
      case ChartType.Gantt: {
        chart.Title = "Building the house";
        chart.ShowLegend = false;
        var tasks = chart.Series.Add("Tasks").Points;
        tasks.Add(new GanttTask("plan", "Plans", new(2025, 3, 3), new(2025, 3, 21)) { Progress = 100 });
        tasks.Add(new GanttTask("base", "Foundation", new(2025, 3, 24), new(2025, 4, 11), "plan") { Progress = 100 });
        tasks.Add(new GanttTask("walls", "Walls", new(2025, 4, 14), new(2025, 5, 16), "base") { Progress = 60 });
        tasks.Add(new GanttTask("roof", "Roof", new(2025, 5, 12), new(2025, 6, 6), "walls") { Progress = 10 });
        tasks.Add(new GanttTask("wires", "Wiring", new(2025, 5, 19), new(2025, 6, 13), "walls"));
        tasks.Add(new GanttTask("done", "Handover", new(2025, 6, 20), new(2025, 6, 20), "roof", "wires"));
        break;
      }
      case ChartType.CalendarHeatmap: {
        chart.Title = "Commits per day";
        var commits = chart.Series.Add("Commits");
        var random = new Random(11);
        for (var day = new DateTime(2025, 1, 1); day < new DateTime(2025, 6, 15); day = day.AddDays(1))
          if (random.Next(5) > 0)
            commits.Points.AddXY(day, (double)(day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday ? random.Next(4) : random.Next(3, 16)));
        break;
      }
      case ChartType.Seasonal: {
        chart.Title = "Power drawn, MWh, by month";
        chart.XAxis.ScaleType = ChartScaleType.DateTime;
        var noise = Bell(48, 0, 5, 21);
        for (var house = 0; house < 2; ++house) {
          var draw = chart.Series.Add(house == 0 ? "Hall 1" : "Hall 2");
          for (var month = 0; month < 48; ++month)
            draw.Points.AddXY(new DateTime(2021, 1, 1).AddMonths(month), 90 - house * 35 + (28 - house * 12) * Math.Cos((month - 0.5) / 6 * Math.PI) + noise[(month + house * 7) % 48]);
        }

        break;
      }
      case ChartType.Spiral: {
        chart.Title = "Temperature, three years";
        var degrees = chart.Series.Add("°C");
        var noise = Bell(36, 0, 1.2, 8);
        for (var month = 0; month < 36; ++month)
          degrees.Points.AddXY(Months[month % 12], Math.Round(10 - 10 * Math.Cos(month / 6.0 * Math.PI) + noise[month], 1));
        break;
      }

      case ChartType.Waterfall: {
        chart.Title = "Result, million €";
        chart.ShowLegend = false;
        var items = chart.Series.Add("Result");
        items.IsValueShownAsLabel = true;
        items.Points.AddXY("Sales", 42);
        items.Points.AddXY("Service", 11);
        items.Points.Add(new ChartTotal("Income"));
        items.Points.AddXY("Material", -19);
        items.Points.AddXY("Wages", -14);
        items.Points.AddXY("Tax", -5);
        items.Points.Add(new ChartTotal("Profit"));
        break;
      }
      case ChartType.Kagi:
      case ChartType.Renko:
      case ChartType.PointFigure:
      case ChartType.ThreeLineBreak: {
        chart.Title = type switch { ChartType.Kagi => "Kagi", ChartType.Renko => "Renko", ChartType.ThreeLineBreak => "Three line break", _ => "Point and figure" };
        chart.ShowLegend = false;
        chart.YAxis.IsStartedFromZero = false;
        var price = chart.Series.Add("Price");
        var steps = Bell(160, 0, 2.2, 14);
        var last = 120d;
        for (var day = 0; day < steps.Length; ++day)
          price.Points.AddXY(new DateTime(2025, 1, 2).AddDays(day), last += steps[day] * 1.4 + Math.Sin(day / 5.0) * 1.5);
        chart.XAxis.ScaleType = ChartScaleType.DateTime;
        chart.XAxis.LabelStyle.Format = "MM/dd";
        break;
      }

      case ChartType.Funnel:
      case ChartType.Pyramid: {
        chart.Title = type == ChartType.Funnel ? "From visit to order" : "Staff by level";
        chart.ShowLegend = false;
        var stages = type == ChartType.Funnel
          ? Labelled(chart, "Visitors", ["Visit", "Product", "Basket", "Address", "Order"], 8400, 5200, 2100, 1300, 960)
          : Labelled(chart, "People", ["Board", "Leads", "Seniors", "Staff"], 6, 14, 31, 58);
        stages.IsValueShownAsLabel = true;
        break;
      }
      case ChartType.Gauge:
        chart.Title = "Load, %";
        chart.ShowLegend = false;
        chart.YAxis.StripLines.Add(new(0, 60, Color.FromArgb(46, 160, 87)));
        chart.YAxis.StripLines.Add(new(60, 25, Color.FromArgb(230, 160, 30)));
        chart.YAxis.StripLines.Add(new(85, 15, Color.FromArgb(208, 59, 59)));
        Labelled(chart, "Load", ["Server"], 72);
        break;
      case ChartType.CircularGauge:
        chart.Title = "Goals reached, %";
        chart.ShowLegend = false;
        Labelled(chart, "Goal", ["Sales", "Service", "Delivery"], 82, 64, 37);
        break;
      case ChartType.WordCloud: {
        chart.Title = "Words in reviews";
        var words = chart.Series.Add("Mentions");
        string[] names = ["fast", "simple", "native", "stable", "small", "clean", "charts", "themes", "keyboard", "dark mode", "tables", "docs", "import", "layout", "printing", "touch", "fonts", "icons", "menus", "speed", "colour", "tests", "samples", "scaling"];
        for (var i = 0; i < names.Length; ++i)
          words.Points.AddXY(names[i], Math.Round(120 / Math.Pow(i + 1, 0.8)));
        break;
      }
      case ChartType.Pictogram:
        chart.Title = "Members by club";
        chart.ShowLegend = false;
        Labelled(chart, "Members", ["Rowing", "Chess", "Hiking", "Choir"], 87, 34, 62, 45).IsValueShownAsLabel = true;
        break;
      case ChartType.IconArray:
        chart.Title = "Of 100 patients";
        Labelled(chart, "Patients", ["Recovered", "Improved", "Unchanged"], 64, 25, 11);
        break;
      case ChartType.Venn:
      case ChartType.EulerDiagram: {
        chart.Title = type == ChartType.Venn ? "Languages spoken" : "Customers by product";
        chart.ShowDataLabels = true;
        string[] names = type == ChartType.Venn ? ["English", "French", "Spanish"] : ["Mail", "Office", "Cloud", "Phone"];
        var sets = type == ChartType.Venn ? Labelled(chart, "People", names, 48, 31, 27) : Labelled(chart, "Customers", names, 520, 300, 140, 90);
        if (type == ChartType.Venn) {
          sets.Points.Add(new SetOverlap(14, names[0], names[1]));
          sets.Points.Add(new SetOverlap(11, names[0], names[2]));
          sets.Points.Add(new SetOverlap(9, names[1], names[2]));
          sets.Points.Add(new SetOverlap(5, names));
          break;
        }

        sets.Points.Add(new SetOverlap(130, names[0], names[1]));
        sets.Points.Add(new SetOverlap(60, names[0], names[2]));
        break;
      }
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

  /// <summary>The six districts of an island that does not exist, on a map from 0 to 100.</summary>
  private static MapRegion[] Island(params double[] values) {
    double Value(int index) => index < values.Length ? values[index] : 0;
    PointF[] coast = [new(22, 78), new(40, 90), new(58, 86), new(76, 74), new(88, 60), new(84, 40), new(90, 22), new(70, 10), new(50, 16), new(30, 12), new(12, 28), new(18, 48), new(10, 62)];
    PointF north = new(44, 64), south = new(56, 40);
    return [
      new("Northshore", Value(0), coast[12], coast[0], coast[1], north, coast[11]),
      new("Eastcliff", Value(1), coast[1], coast[2], coast[3], north),
      new("Portland", Value(2), coast[3], coast[4], coast[5], south, north),
      new("Cape", Value(3), coast[5], coast[6], coast[7], coast[8], south),
      new("Southmoor", Value(4), coast[8], coast[9], coast[10], south),
      new("Westfield", Value(5), coast[10], coast[11], north, south),
    ];
  }

  private static int[] Enumerable(int count) {
    var indices = new int[count];
    for (var i = 0; i < count; ++i)
      indices[i] = i;
    return indices;
  }

  /// <summary>Repeatable values spread normally around <paramref name="mean"/>.</summary>
  private static double[] Bell(int count, double mean, double deviation, int seed) {
    var values = new double[count];
    var random = new Random(seed);
    for (var i = 0; i < count; ++i)
      values[i] = Math.Round(mean + deviation * Math.Sqrt(-2 * Math.Log(1 - random.NextDouble())) * Math.Cos(2 * Math.PI * random.NextDouble()), 2);
    return values;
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
