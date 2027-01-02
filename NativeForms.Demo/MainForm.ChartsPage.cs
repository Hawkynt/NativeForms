using Hawkynt.NativeForms.Charting;

namespace Hawkynt.NativeForms.Demo;

internal sealed partial class MainForm {
  private static readonly string[] _Months = ["Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec"];

  /// <summary>
  /// The Charts page (#352): four <see cref="Chart"/>s from the charting package — lines, a spline and an
  /// area sharing one plot, stacked columns, a donut with its percentages, and a candlestick price
  /// chart. Clicking a point or a legend item reports it in the status line, and a check box draws all of them with depth.
  /// </summary>
  private TabPage BuildChartsPage() {
    var page = new TabPage("Charts") { ImageIndex = _IconBlue };

    var trend = new Chart {
      Bounds = new(16, 12, 480, 260),
      Title = "Visitors",
      Subtitle = "line, spline and area",
    };
    var visits = trend.Series.Add("Visits");
    visits.ChartType = ChartType.Area;
    var signups = trend.Series.Add("Sign-ups");
    signups.ChartType = ChartType.Spline;
    var target = trend.Series.Add("Target");
    target.ChartType = ChartType.Line;
    target.LineStyle = ChartLineStyle.Dash;
    target.ShowMarkers = false;
    double[] visitValues = [42, 48, 51, 60, 58, 66, 73, 70, 64, 69, 77, 85];
    double[] signupValues = [12, 15, 14, 21, 19, 25, 31, 28, 24, 27, 33, 39];
    for (var i = 0; i < _Months.Length; ++i) {
      visits.Points.AddXY(_Months[i], visitValues[i]);
      signups.Points.AddXY(_Months[i], signupValues[i]);
      target.Points.AddXY(_Months[i], 55 + i * 2);
    }
    trend.YAxis.Title = "thousands";

    var revenue = new Chart {
      Bounds = new(506, 12, 480, 260),
      Title = "Revenue by region",
      ChartType = ChartType.StackedColumn,
    };
    foreach (var (region, values) in new (string, double[])[] {
               ("North", [12, 17, 9, 14]), ("South", [8, 11, 15, 13]), ("West", [5, 7, 6, 10]),
             }) {
      var series = revenue.Series.Add(region);
      series.Points.AddXY("Q1", values[0]);
      series.Points.AddXY("Q2", values[1]);
      series.Points.AddXY("Q3", values[2]);
      series.Points.AddXY("Q4", values[3]);
    }
    revenue.YAxis.Title = "kEUR";

    var share = new Chart {
      Bounds = new(16, 282, 480, 260),
      Title = "Browser share",
      ChartType = ChartType.Donut,
    };
    var browsers = share.Series.Add("Share");
    browsers.Points.AddXY("Firefox", 31);
    browsers.Points.AddXY("Chromium", 44);
    browsers.Points.AddXY("WebKit", 17);
    browsers.Points.AddXY("Other", 8);
    for (var i = 0; i < browsers.Points.Count; ++i)
      browsers.Points[i].Label = "#PERCENT{P0}";

    var price = new Chart {
      Bounds = new(506, 282, 480, 260),
      Title = "Share price",
      Subtitle = "candlestick: high, low, open, close",
      ShowLegend = false,
    };
    var candles = price.Series.Add("ACME");
    candles.ChartType = ChartType.Candlestick;
    var close = 100d;
    double[] moves = [2.5, -1.8, 3.1, 0.6, -2.9, -1.2, 4.0, 1.7, -0.8, 2.2, -3.4, 1.1, 2.8, -1.5];
    for (var day = 0; day < moves.Length; ++day) {
      var open = close;
      close = open + moves[day];
      var high = Math.Max(open, close) + 1.2 + day % 3 * 0.4;
      var low = Math.Min(open, close) - 1.0 - day % 2 * 0.6;
      candles.Points.AddXY(day + 1, high, low, open, close);
    }
    price.XAxis.Title = "day";
    price.YAxis.IsStartedFromZero = false;

    foreach (var chart in new[] { trend, revenue, share, price }) {
      chart.DataPointClicked += (_, e) => this.SetStatus($"Chart: {e.Series.Name} point {e.PointIndex + 1} ({e.DataPoint}).");
      chart.LegendItemClicked += (_, e) => this.SetStatus($"Chart: legend item {e.Item.Text} toggled.");
    }

    var depth = new CheckBox { Bounds = new(16, 548, 200, 22), Text = "With depth (3-D)" };
    depth.CheckedChanged += (_, _) => {
      foreach (var chart in new[] { trend, revenue, share, price })
        chart.DefaultArea.Area3DStyle.Enable3D = depth.Checked;
    };

    page.Controls.AddRange(trend, revenue, share, price, depth);
    this.Publish("charts.depth", depth);
    this.Publish("charts.trend", trend);
    this.Publish("charts.revenue", revenue);
    this.Publish("charts.share", share);
    this.Publish("charts.price", price);
    return page;
  }
}
