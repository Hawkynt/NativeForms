using System.Drawing;
using Hawkynt.NativeForms.Charting;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#1169: the design surface shows what InitializeComponent builds a chart from, and runs nothing of the project.</summary>
[TestFixture]
internal sealed class ChartReplayTests {
  private static string Form(string body) => $$"""
    namespace Sample;

    partial class Sales
    {
        private void InitializeComponent()
        {
            ChartArea chartArea1 = new ChartArea();
            ChartLegend legend1 = new ChartLegend();
            global::Hawkynt.NativeForms.Charting.ChartSeries series1 = new global::Hawkynt.NativeForms.Charting.ChartSeries();
            this.chart1 = new global::Hawkynt.NativeForms.Charting.Chart();
            ((System.ComponentModel.ISupportInitialize)(this.chart1)).BeginInit();
            this.SuspendLayout();
    {{body}}
            this.chart1.Location = new Point(10, 20);
            this.chart1.Name = "chart1";
            this.chart1.Size = new Size(300, 200);
            ((System.ComponentModel.ISupportInitialize)(this.chart1)).EndInit();
            this.Controls.Add(this.chart1);
            this.ResumeLayout(false);
        }

        private global::Hawkynt.NativeForms.Charting.Chart chart1;
    }
    """;

  private static (DesignScene Scene, Chart Chart) Show(string body) {
    var source = Form(body);
    var document = DesignDocument.Parse(source);
    var scene = DesignScene.Build(document, ToolkitCatalog.Catalog);
    Assert.That(document.Write(), Is.EqualTo(source), "showing the form changes nothing in its file");
    return (scene, (Chart)scene.Find("chart1")!);
  }

  /// <summary>Paints the form a chart is on headless and tells whether it says that something is left out.</summary>
  private static bool SaysIncomplete(Chart chart) {
    var root = (Control)chart;
    while (root.Parent is { } parent)
      root = parent;

    using var form = new Form { ClientSize = new(400, 300) };
    form.Controls.Add(root);
    var backend = new HeadlessBackend();
    Application.Run(form, backend);
    return backend.Created.OfType<HeadlessCanvasPeer>().Any(static c => c.RaisePaint().Operations.Any(static o => o.Contains(DesignScene.PartsNote, StringComparison.Ordinal)));
  }

  [Test]
  public void Two_series_built_in_locals_show_with_their_points_and_colours() {
    var (scene, chart) = Show("""
              ChartSeries series2 = new ChartSeries();
              ChartPoint dataPoint1 = new ChartPoint(1, 70);
              ChartPoint dataPoint2 = new ChartPoint(2D, "80,3");
              chartArea1.Name = "Default";
              chartArea1.XAxis.MajorGrid.LineColor = Color.FromArgb(64, 64, 64);
              this.chart1.ChartAreas.Add(chartArea1);
              legend1.Name = "Main";
              this.chart1.Legends.Add(legend1);
              series1.ChartArea = "Default";
              series1.ChartType = global::Hawkynt.NativeForms.Charting.ChartType.Column;
              series1.Color = Color.FromArgb(((int)(((byte)(220)))), ((int)(((byte)(65)))), ((int)(((byte)(140)))), ((int)(((byte)(240)))));
              series1.Name = "East";
              dataPoint1.AxisLabel = "Jan";
              series1.Points.Add(dataPoint1);
              series1.Points.Add(dataPoint2);
              series2.Name = "West";
              series2.Color = Color.Red;
              series2.Points.AddRange(new ChartPoint[] { new ChartPoint(1, 5), new ChartPoint(2, 6) });
              this.chart1.Series.Add(series1);
              this.chart1.Series.Add(series2);
              this.chart1.Titles.Add(new ChartTitle("Sales"));
      """);

    Assert.Multiple(() => {
      Assert.That(chart.Series.Select(s => s.Name), Is.EqualTo(new[] { "East", "West" }));
      Assert.That(chart.Series[0].Color, Is.EqualTo(Color.FromArgb(220, 65, 140, 240)));
      Assert.That(chart.Series[0].ChartType, Is.EqualTo(ChartType.Column));
      Assert.That(chart.Series[0].Points[0].AxisLabel, Is.EqualTo("Jan"));
      Assert.That(chart.Series[0].Points[1].YValues, Is.EqualTo(new double[] { 80, 3 }));
      Assert.That(chart.Series[1].Color.ToArgb(), Is.EqualTo(Color.Red.ToArgb()));
      Assert.That(chart.Series[1].Points.Select(p => p.Y), Is.EqualTo(new double[] { 5, 6 }));
      Assert.That(chart.ChartAreas["Default"].XAxis.MajorGrid.LineColor, Is.EqualTo(Color.FromArgb(64, 64, 64)));
      Assert.That(chart.Legends.Single().Name, Is.EqualTo("Main"));
      Assert.That(chart.Titles.Single().Text, Is.EqualTo("Sales"));
      Assert.That(chart.Size, Is.EqualTo(new Size(300, 200)));
      Assert.That(scene.Tray, Is.Empty);
      Assert.That(SaysIncomplete(chart), Is.False);
    });
  }

  [Test]
  public void Points_from_a_method_are_left_out_and_the_chart_says_so([Values(
      "series1.Points.Add(this.Load());",
      "this.Load(series1);",
      "foreach (var p in this.Load()) series1.Points.Add(p);",
      "series1.Points.DataBindY(this.values);",
      "this.Fill(this.chart1);",
      "series1.Points.Add(new ChartPoint(Next(), 1));",
      "this.chart1.Series.Add(this.Make());",
      "this.chart1.Series.Add(new Special.ChartSeries());",
      "series1.Name = Strings.Sales;")] string statement) {
    var (_, chart) = Show($"""
              this.chart1.ChartAreas.Add(chartArea1);
              series1.Name = "East";
              this.chart1.Series.Add(series1);
              {statement}
      """);

    Assert.Multiple(() => {
      Assert.That(chart.ChartAreas, Has.Count.EqualTo(1));
      Assert.That(chart.Series.Select(s => s.Name), Is.EqualTo(new[] { "East" }));
      Assert.That(chart.Series[0].Points, Is.Empty);
      Assert.That(SaysIncomplete(chart), Is.True);
    });
  }

  [Test]
  public void What_does_not_change_the_chart_gives_no_note([Values(
      "this.chart1.Click += this.Clicked;",
      "this.toolTip1.SetToolTip(this.chart1, \"Sales\");",
      "this.other.Fill();",
      "ChartSeries unused = new ChartSeries(); unused.Points.Add(this.Load());")] string statement)
    => Assert.That(SaysIncomplete(Show($"this.chart1.Series.Add(series1);\n{statement}").Chart), Is.False);

  [Test]
  public void Elements_are_found_by_name_and_index() {
    var (_, chart) = Show("""
              this.chart1.Series.Add("East");
              this.chart1.Series["East"].Points.AddXY(1, 20);
              this.chart1.Series[0].Points.AddXY("Feb", 30);
              this.chart1.Series[0].Points.AddY(40);
              this.chart1.Series[0].Points[0].Color = Color.Blue;
              this.chart1.XAxis.Title = "Month " + "and year";
              this.chart1.XAxis.CustomLabels.Add(new ChartCustomLabel(0.5, 1.5, "one"));
      """);

    Assert.Multiple(() => {
      Assert.That(chart.Series.Single().Points.Select(p => p.Y), Is.EqualTo(new double[] { 20, 30, 40 }));
      Assert.That(chart.Series[0].Points[1].AxisLabel, Is.EqualTo("Feb"));
      Assert.That(chart.Series[0].Points[0].Color.ToArgb(), Is.EqualTo(Color.Blue.ToArgb()));
      Assert.That(chart.XAxis.Title, Is.EqualTo("Month and year"));
      Assert.That(chart.XAxis.CustomLabels.Single().ToPosition, Is.EqualTo(1.5));
      Assert.That(SaysIncomplete(chart), Is.False);
    });
  }

  [Test]
  public void A_value_the_chart_refuses_is_no_error() {
    var (_, chart) = Show("""
              this.chart1.Series.Add(series1);
              this.chart1.Series.Add(null);
              this.chart1.Series[7].Name = "none";
              series1.NoSuchMember = 3;
              series1.ChartType = ChartType.NoSuchType;
              series1.Points.Add(new ChartPoint(1, "not a number"));
      """);

    Assert.Multiple(() => {
      Assert.That(chart.Series, Has.Count.EqualTo(1));
      Assert.That(SaysIncomplete(chart), Is.True);
    });
  }

  [Test]
  public void Parts_held_in_fields_belong_to_the_chart_and_another_chart_does_not() {
    const string source = """
      partial class Sales {
        Chart chart1, chart2;
        ChartSeries east;
        void InitializeComponent() {
          this.chart1 = new Chart();
          this.chart2 = new Chart();
          this.east = new ChartSeries("East");
          this.east.Points.AddY(4);
          this.chart1.Series.Add(this.east);
          this.Controls.Add(this.chart1);
          this.chart2.Title = "West";
        }
      }
      """;
    var scene = DesignScene.Build(DesignDocument.Parse(source), ToolkitCatalog.Catalog);

    Assert.Multiple(() => {
      Assert.That(((Chart)scene.Find("chart1")!).Series.Single().Name, Is.EqualTo("East"));
      Assert.That(scene.Tray.Select(static c => c.Name), Is.EqualTo(new[] { "chart2" }));
      Assert.That(SaysIncomplete((Chart)scene.Find("chart1")!), Is.False);
    });
  }
}
