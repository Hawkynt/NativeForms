using System.Drawing;
using Hawkynt.NativeForms.Backends.Windows;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #459: a <see cref="ToolStrip"/> hosting a control that resizes itself when placed must bring a real
/// Win32 form up and let it close, with the host in its slot and the strip painted a bounded number of
/// times. Each run is bounded, so a paint that moves a child window — which invalidates the strip and
/// queues the next paint, starving the timer that closes the form — fails the test instead of hanging
/// the suite.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class Win32ToolStripHostTests {
  private static readonly TimeSpan _Limit = TimeSpan.FromSeconds(20);

  /// <summary>A composite: owner-drawn, with a text box child kept at its right edge.</summary>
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

  /// <summary>A tool strip that counts its paints.</summary>
  private sealed class CountingStrip : ToolStrip {
    public int Paints { get; private set; }

    protected override void OnPaint(PaintEventArgs e) {
      ++this.Paints;
      base.OnPaint(e);
    }
  }

  private static IEnumerable<TestCaseData> Hosts() {
    yield return new TestCaseData(new Func<Control>(() => new ZoomBox()), false).SetName("an owner-drawn control with a text box child");
    yield return new TestCaseData(new Func<Control>(() => new ZoomBox(keptHeight: 30)), false).SetName("a composite that keeps its own height");
    yield return new TestCaseData(new Func<Control>(() => new ZoomBox(keptHeight: 30)), true).SetName("the same added after the form is shown");
    yield return new TestCaseData(new Func<Control>(() => new NumericUpDown()), false).SetName("a numeric up-down");
  }

  [TestCaseSource(nameof(Hosts))]
  public void A_form_with_a_self_sizing_tool_strip_host_shows_and_closes(Func<Control> create, bool addAfterShow) {
    if (!OperatingSystem.IsWindows())
      Assert.Ignore("Shows a real Win32 form.");

    var stage = "constructing";
    Rectangle placed = default;
    var realized = false;
    var paintsWhileIdle = 0;
    Exception? failure = null;
    var thread = new Thread(() => {
      try {
        var form = new Form { Text = "tool strip host", ClientSize = new(500, 300) };
        var strip = new CountingStrip { Dock = DockStyle.Top };
        strip.Items.Add(new ToolStripButton("Open"));
        var control = create();
        var host = new ToolStripControlHost(control) { HostWidth = 150 };
        if (!addAfterShow)
          strip.Items.Add(host);

        form.Controls.Add(strip);
        form.Load += (_, _) => stage = "loaded";

        var ticks = 0;
        var paintsAtSettle = 0;
        var timer = new Timer { Interval = 100 };
        timer.Tick += (_, _) => {
          switch (++ticks) {
            case 1:
              stage = "shown";
              if (addAfterShow)
                strip.Items.Add(host);

              strip.Invalidate();
              break;
            case 3:
              paintsAtSettle = strip.Paints;
              break;
            case 6:
              timer.Stop();
              paintsWhileIdle = strip.Paints - paintsAtSettle;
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
      Assert.That(paintsWhileIdle, Is.LessThanOrEqualTo(2), "an idle strip does not keep repainting");
    });
  }
}
