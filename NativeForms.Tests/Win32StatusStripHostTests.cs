using System.Drawing;
using Hawkynt.NativeForms.Backends.Windows;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #426: a <see cref="StatusStrip"/> hosting a composite owner-drawn control — one with children of its
/// own, like a zoom slider beside an input box — must bring a real Win32 form up and let it close, with
/// the host placed in its slot. Each run is bounded, so a layout and realization pass that keeps
/// re-entering fails the test instead of hanging the suite.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class Win32StatusStripHostTests {
  private static readonly TimeSpan _Limit = TimeSpan.FromSeconds(20);

  /// <summary>A zoom control: owner-drawn, with a text box child kept at its right edge.</summary>
  private sealed class ZoomBox : OwnerDrawnControl {
    public ZoomBox(int keptHeight = 0) {
      this.Box = new TextBox { Text = "100%" };
      this.Controls.Add(this.Box);
      this.Resize += (_, _) => {
        // A composite that keeps the height its text box wants, whatever slot it is handed.
        if (keptHeight > 0 && this.Height != keptHeight)
          this.Height = keptHeight;

        this.Box.Bounds = new(Math.Max(0, this.Width - 40), 0, Math.Min(40, this.Width), this.Height);
      };
    }

    public TextBox Box { get; }

    protected override Size DefaultSize => new(150, 22);

    protected override void OnPaint(PaintEventArgs e) => e.Graphics.FillRectangle(this.Theme.ControlBackground, new(0, 0, this.Width, this.Height));
  }

  /// <summary>A user control laid out by docking: a slider filling what a right-docked text box leaves.</summary>
  private static UserControl DockedZoom() {
    var zoom = new UserControl { Size = new(150, 22) };
    zoom.Controls.Add(new TrackBar { Dock = DockStyle.Fill });
    zoom.Controls.Add(new TextBox { Text = "100%", Width = 40, Dock = DockStyle.Right });
    return zoom;
  }

  private static IEnumerable<TestCaseData> Hosts() {
    yield return new TestCaseData(new Func<Control>(() => new ZoomBox()), 150, false).SetName("an owner-drawn control with a text box child");
    yield return new TestCaseData(new Func<Control>(() => new ZoomBox()), 0, false).SetName("the same at its preferred width");
    yield return new TestCaseData(new Func<Control>(() => new ZoomBox()), 120, true).SetName("the same added after the form is shown");
    yield return new TestCaseData(new Func<Control>(() => new ZoomBox(keptHeight: 30)), 150, false).SetName("a composite that keeps its own height");
    yield return new TestCaseData(new Func<Control>(DockedZoom), 150, false).SetName("a user control with docked children");
    yield return new TestCaseData(new Func<Control>(() => new NumericUpDown()), 80, false).SetName("a numeric up-down");
  }

  [TestCaseSource(nameof(Hosts))]
  public void A_form_with_a_composite_status_host_shows_and_closes(Func<Control> create, int hostWidth, bool addAfterShow) {
    if (!OperatingSystem.IsWindows())
      Assert.Ignore("Shows a real Win32 form.");

    var stage = "constructing";
    Rectangle placed = default;
    var realized = false;
    Exception? failure = null;
    var thread = new Thread(() => {
      try {
        var form = new Form { Text = "status host", ClientSize = new(500, 300) };
        var strip = new StatusStrip { Dock = DockStyle.Bottom };
        strip.Items.Add(new ToolStripStatusLabel("Ready") { Spring = true });
        var control = create();
        var host = new ToolStripControlHost(control) { HostWidth = hostWidth };
        if (!addAfterShow)
          strip.Items.Add(host);

        form.Controls.Add(strip);
        form.Load += (_, _) => stage = "loaded";

        var ticks = 0;
        var timer = new Timer { Interval = 100 };
        timer.Tick += (_, _) => {
          switch (++ticks) {
            case 1:
              stage = "shown";
              if (addAfterShow)
                strip.Items.Add(host);

              strip.Invalidate();
              break;
            case 4:
              timer.Stop();
              placed = control.Bounds;
              realized = control.IsHandleCreated;
              stage = "closing";
              form.Close();
              break;
          }
        };
        timer.Start();
        stage = "realizing";
        Application.Run(form, new Win32Backend());
        stage = "closed";
      } catch (Exception e) {
        failure = e;
      }
    }) { IsBackground = true };
    if (OperatingSystem.IsWindows())
      thread.SetApartmentState(ApartmentState.STA);
    thread.Start();

    if (!thread.Join(_Limit))
      Assert.Fail($"the form did not come up and close within {_Limit.TotalSeconds} s; stuck while {stage}");

    Assert.Multiple(() => {
      Assert.That(failure, Is.Null);
      Assert.That(stage, Is.EqualTo("closed"));
      Assert.That(realized, Is.True, "the hosted control was realized");
      Assert.That(placed.Width, Is.GreaterThan(0), "and given a slot");
    });
  }
}
