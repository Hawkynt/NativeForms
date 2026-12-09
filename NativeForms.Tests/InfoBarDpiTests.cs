using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// An <see cref="InfoBar"/> lays out at the backend's DPI scale (#123): the action area is the
/// measured action text plus scaled padding, and the stripe, icon and close zone are 96-dpi design
/// lengths scaled by <see cref="Control.LogicalToDevice(int)"/>. At 100 % nothing moves.
/// </summary>
[TestFixture]
internal sealed class InfoBarDpiTests {
  private const int _Width = 400;
  private const int _Height = 40;

  private static InfoBar Create(double scale, string actionText, out HeadlessCanvasPeer canvas, out HeadlessBackend backend) {
    var bar = new InfoBar { Bounds = new(0, 0, _Width, _Height), Title = "Saved", Message = "Your changes are saved.", ActionText = actionText };
    backend = new HeadlessBackend { DpiScale = scale, ScalesText = true };
    var form = new Form();
    form.Controls.Add(bar);
    Application.Run(form, backend);
    canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single();
    return bar;
  }

  private static int Scaled(int logical, double scale) => (int)Math.Round(logical * scale);

  private static bool ActionHit(InfoBar bar, HeadlessCanvasPeer canvas, int x) {
    var hits = 0;
    void Handler(object? sender, EventArgs e) => ++hits;
    bar.ActionClicked += Handler;
    canvas.RaiseMouseDown(x, _Height / 2);
    bar.ActionClicked -= Handler;
    return hits > 0;
  }

  [TestCase(1.0)]
  [TestCase(1.25)]
  [TestCase(1.5)]
  [TestCase(2.0)]
  public void The_action_area_is_the_measured_text_plus_scaled_padding(double scale) {
    var bar = Create(scale, "Configure…", out var canvas, out var backend);
    var measured = backend.MeasureText("Configure…", bar.Theme.DefaultFont).Width;
    var right = _Width - Scaled(26, scale);              // the close zone starts here
    var left = right - measured - (2 * Scaled(8, scale)); // the action area starts here

    Assert.Multiple(() => {
      Assert.That(ActionHit(bar, canvas, left), Is.True, "the leftmost action pixel");
      Assert.That(ActionHit(bar, canvas, right - 1), Is.True, "the rightmost action pixel");
      Assert.That(ActionHit(bar, canvas, left - 1), Is.False, "just left of the action area");
      Assert.That(ActionHit(bar, canvas, right), Is.False, "the close zone is not the action");
    });
  }

  [Test]
  public void At_150_percent_the_action_text_is_drawn_in_an_area_wider_than_its_measure() {
    var bar = Create(1.5, "Configure…", out var canvas, out var backend);
    var measured = backend.MeasureText("Configure…", bar.Theme.DefaultFont).Width;

    var g = canvas.RaisePaint();
    var expectedLeft = _Width - Scaled(26, 1.5) - measured - (2 * Scaled(8, 1.5));

    Assert.Multiple(() => {
      Assert.That(g.Operations.Exists(o => o.StartsWith("text \"Configure…\"") && o.EndsWith($"@{expectedLeft},0")), Is.True,
          string.Join("\n", g.Operations));
      Assert.That(g.StayedInBounds, Is.True, string.Join("\n", g.OutOfBoundsOperations));
    });
  }

  [Test]
  public void At_100_percent_the_layout_is_unchanged() {
    var bar = Create(1.0, "Undo", out var canvas, out _);

    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(g.Operations.Exists(o => o.StartsWith("fill ") && o.EndsWith(" 0,0,4,40")), Is.True, "a 4 px stripe");
      Assert.That(g.Operations.Exists(o => o.StartsWith("fillellipse ") && o.EndsWith(" 12,12,16,16")), Is.True, "a 16 px icon disc");
      Assert.That(g.Operations.Exists(o => o.StartsWith("text \"Undo\"") && o.EndsWith("@330,0")), Is.True,
          "the action area is 4 chars * 7 px + 2 * 8 px wide, ending at the 26 px close zone");
    });
  }

  [Test]
  public void At_150_percent_the_stripe_icon_and_close_zone_scale() {
    var bar = Create(1.5, string.Empty, out var canvas, out _);
    var closed = 0;
    bar.Closed += (_, _) => ++closed;

    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(g.Operations.Exists(o => o.StartsWith("fill ") && o.EndsWith(" 0,0,6,40")), Is.True, "a 6 px stripe");
      Assert.That(g.Operations.Exists(o => o.StartsWith("fillellipse ") && o.EndsWith(" 18,8,24,24")), Is.True,
          string.Join("\n", g.Operations));
    });

    canvas.RaiseMouseDown(_Width - Scaled(26, 1.5) - 1, _Height / 2);
    Assert.That(closed, Is.Zero, "just left of the 39 px close zone");

    canvas.RaiseMouseDown(_Width - Scaled(26, 1.5), _Height / 2);
    Assert.That(closed, Is.EqualTo(1), "the leftmost close-zone pixel");
  }

  [Test]
  public void An_empty_action_text_has_no_action_area() {
    var bar = Create(1.5, string.Empty, out var canvas, out _);

    Assert.That(ActionHit(bar, canvas, _Width - Scaled(26, 1.5) - 1), Is.False);
  }

  [Test]
  public void Without_a_close_button_the_action_area_ends_one_scaled_pad_from_the_edge() {
    var bar = Create(1.5, "Undo", out var canvas, out _);
    bar.ShowCloseButton = false;
    var right = _Width - Scaled(8, 1.5);

    Assert.Multiple(() => {
      Assert.That(ActionHit(bar, canvas, right - 1), Is.True);
      Assert.That(ActionHit(bar, canvas, right), Is.False);
    });
  }
}
