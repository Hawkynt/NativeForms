using System.Drawing;
using System.Text.RegularExpressions;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The frame of an owner-drawn control lies on its edge (#1084): <see cref="Drawing.IGraphics"/> keeps a stroke inside
/// its bounds (<see cref="FramePixelTests"/>), so a frame drawn at <c>Width - 1</c> leaves a column of background beside it.
/// </summary>
[TestFixture]
internal sealed partial class OwnerDrawnFrameTests {
  private const int _Width = 180;
  private const int _Height = 90;

#if NET7_0_OR_GREATER
  [GeneratedRegex(@"^(rect|round) \S+ 0,\d+,(\d+),(\d+)")]
  private static partial Regex Outline();
#else
  private static Regex Outline() => _outline;
  private static readonly Regex _outline = new(@"^(rect|round) \S+ 0,\d+,(\d+),(\d+)");
#endif

  private static IEnumerable<Type> Controls()
      => typeof(OwnerDrawnControl).Assembly.GetExportedTypes()
          .Where(t => t.IsSubclassOf(typeof(OwnerDrawnControl)) && !t.IsAbstract && t.GetConstructor([]) is not null)
          .OrderBy(t => t.Name, StringComparer.Ordinal);

  [TestCaseSource(nameof(Controls))]
  public void Given_AControl_When_Painted_Then_ItsFrameReachesTheLastColumnAndRow(Type type) {
    using var control = (Control)Activator.CreateInstance(type)!;
    control.Dock = DockStyle.None;
    control.AutoSize = false;
    control.Bounds = new(0, 0, _Width, _Height);
    var backend = new HeadlessBackend();
    var form = new Form { ClientSize = new(400, 300) };
    form.Controls.Add(control);
    Application.Run(form, backend);
    var shy = new List<string>();
    foreach (var canvas in backend.Created.OfType<HeadlessCanvasPeer>())
      if (canvas.Bounds.Size == control.Size)
        foreach (var focused in new[] { false, true }) {
          if (focused)
            canvas.RaiseGotFocus();
          foreach (var op in canvas.RaisePaint().Operations)
            if (Outline().Match(op) is { Success: true } m && (m.Groups[2].Value == $"{control.Width - 1}" || m.Groups[3].Value == $"{control.Height - 1}"))
              shy.Add(op);
        }

    Assert.That(shy, Is.Empty);
  }
}
