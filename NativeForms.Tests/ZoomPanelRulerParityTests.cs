using System.Drawing;
using System.Text;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <see cref="ZoomPanel"/> paints its rulers through <see cref="Ruler"/> rather than a private painter
/// of its own. The switch must not change a pixel, so every draw call of a full panel paint is compared
/// with <c>Golden/ZoomPanelRulers.txt</c>, which was recorded from the private painter before the switch.
/// </summary>
[TestFixture]
internal sealed class ZoomPanelRulerParityTests {
  // width, height, content width, content height, zoom, pan x, pan y
  private static readonly (int W, int H, int Cw, int Ch, double Zoom, int Dx, int Dy)[] _Cases = [
    (200, 200, 400, 400, 0.5, 0, 0),
    (400, 300, 100, 100, 1.0, 0, 0),
    (400, 300, 100, 100, 2.5, 37, -21),
    (640, 480, 2000, 1500, 0.13, -11, 5),
    (320, 240, 64, 64, 7.0, 120, 90),
    (500, 400, 3000, 3000, 1.0, -1700, -2200),
  ];

  internal static string Record() {
    var text = new StringBuilder();
    foreach (var c in _Cases) {
      var panel = new ZoomPanel { Bounds = new(0, 0, c.W, c.H), ShowRulers = true };
      var backend = new HeadlessBackend();
      var form = new Form();
      form.Controls.Add(panel);
      Application.Run(form, backend);
      var canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single();
      panel.ContentSize = new Size(c.Cw, c.Ch);
      panel.ActualSize();
      panel.Zoom = c.Zoom;
      if (c.Dx != 0 || c.Dy != 0) {
        canvas.RaiseMouseDown(150, 150, MouseButtons.Middle);
        canvas.RaiseMouseMove(150 + c.Dx, 150 + c.Dy);
        canvas.RaiseMouseUp(150 + c.Dx, 150 + c.Dy, MouseButtons.Middle);
      }

      text.Append("== ").Append(c.ToString()).Append('\n');
      foreach (var op in canvas.RaisePaint().Operations)
        text.Append(op).Append('\n');
    }

    return text.ToString();
  }

  private static string GoldenPath
      => Path.Combine(TestContext.CurrentContext.TestDirectory, "Golden", "ZoomPanelRulers.txt");

  [Test]
  public void ZoomPanel_rulers_paint_exactly_what_the_private_painter_did() {
    var expected = File.ReadAllText(GoldenPath).Replace("\r\n", "\n");

    Assert.That(Record(), Is.EqualTo(expected));
  }
}
