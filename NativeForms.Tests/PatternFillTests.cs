using System.Drawing;
using System.Numerics;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <see cref="IGraphics.FillPath(in PixelPattern, ReadOnlySpan{Point}, ReadOnlySpan{int}, FillMode)"/> (#572):
/// what the default member fills from rectangles on a surface without native patterns, and what the headless
/// recorder logs. <see cref="GtkPathPrimitiveTests"/> and <see cref="Win32SmoothShapeTests"/> pin the same
/// fills on Cairo and GDI+.
/// </summary>
[TestFixture]
internal sealed class PatternFillTests {
  private const int _A = unchecked((int)0xFF102030);
  private const int _B = unchecked((int)0xFFA0B0C0);

  /// <summary>Implements only the abstract members, so a pattern fill runs the default.</summary>
  private sealed class PixelGraphics : IGraphics {
    public Dictionary<Point, int> Pixels { get; } = [];

    public int Fills { get; private set; }

    public void FillRectangle(Color color, Rectangle bounds) {
      ++this.Fills;
      for (var y = bounds.Top; y < bounds.Bottom; ++y)
        for (var x = bounds.Left; x < bounds.Right; ++x) {
          Assert.That(this.Pixels.ContainsKey(new(x, y)), Is.False, $"pixel {x},{y} filled twice");
          this.Pixels[new(x, y)] = color.ToArgb();
        }
    }

    public void DrawRectangle(Color color, Rectangle bounds, int thickness = 1) { }
    public void FillEllipse(Color color, Rectangle bounds) { }
    public void DrawEllipse(Color color, Rectangle bounds, int thickness = 1) { }
    public void FillRoundedRectangle(Color color, Rectangle bounds, int radius) { }
    public void DrawRoundedRectangle(Color color, Rectangle bounds, int radius, int thickness = 1) { }
    public void DrawLine(Color color, int x1, int y1, int x2, int y2, int thickness = 1) { }
    public void DrawText(string text, Font font, Color color, Rectangle bounds, ContentAlignment alignment = ContentAlignment.TopLeft) { }
    public Size MeasureText(string text, Font font) => Size.Empty;
    public void DrawImage(IImage image, Rectangle bounds) { }
    public void PushClip(Rectangle bounds) { }
    public void PopClip() { }
  }

  /// <summary>A 2 × 2 checkerboard: A at the top left and bottom right.</summary>
  private static readonly int[] _Checker = [_A, _B, _B, _A];

  /// <summary>A 2 × 1 tile: A then B.</summary>
  private static readonly int[] _Pair = [_A, _B];

  private static ReadOnlySpan<Point> Square(int left, int top, int size) => new Point[] { new(left, top), new(left + size, top), new(left + size, top + size), new(left, top + size) };

  [Test]
  public void A_tiled_pattern_repeats_from_the_surface_origin_across_the_path() {
    var recorder = new PixelGraphics();
    IGraphics g = recorder;

    g.FillPath(new PixelPattern(_Checker, 2, 2, Matrix3x2.Identity), Square(1, 1, 4), [4]);

    Assert.Multiple(() => {
      Assert.That(recorder.Pixels, Has.Count.EqualTo(16));
      Assert.That(recorder.Pixels[new(1, 1)], Is.EqualTo(_A), "the tile is anchored at the surface's origin, not at the path's corner");
    });
  }

  [Test]
  public void Each_pixel_takes_the_tile_colour_at_its_centre() {
    var recorder = new PixelGraphics();
    IGraphics g = recorder;

    g.FillPath(new PixelPattern(_Checker, 2, 2, Matrix3x2.Identity), Square(0, 0, 4), [4]);

    for (var y = 0; y < 4; ++y)
      for (var x = 0; x < 4; ++x)
        Assert.That(recorder.Pixels[new(x, y)], Is.EqualTo(((x + y) & 1) == 0 ? _A : _B), $"pixel {x},{y}");
  }

  [Test]
  public void A_translation_moves_the_tile() {
    var recorder = new PixelGraphics();
    IGraphics g = recorder;

    g.FillPath(new PixelPattern(_Pair, 2, 1, Matrix3x2.CreateTranslation(1, 0)), Square(0, 0, 4), [4]);

    Assert.That(Row(recorder, 0, 4), Is.EqualTo(new[] { _B, _A, _B, _A }));
  }

  [Test]
  public void A_scale_enlarges_each_pattern_pixel() {
    var recorder = new PixelGraphics();
    IGraphics g = recorder;

    g.FillPath(new PixelPattern(_Pair, 2, 1, Matrix3x2.CreateScale(2)), Square(0, 0, 8), [4]);

    Assert.Multiple(() => {
      Assert.That(Row(recorder, 0, 8), Is.EqualTo(new[] { _A, _A, _B, _B, _A, _A, _B, _B }));
      Assert.That(recorder.Fills, Is.EqualTo(8 * 4), "one rectangle per stretch of one colour");
    });
  }

  [Test]
  public void TileFlipX_mirrors_every_other_tile_left_to_right() {
    var recorder = new PixelGraphics();
    IGraphics g = recorder;

    g.FillPath(new PixelPattern(_Pair, 2, 1, Matrix3x2.Identity, PatternWrap.TileFlipX), Square(0, 0, 6), [4]);

    Assert.That(Row(recorder, 0, 6), Is.EqualTo(new[] { _A, _B, _B, _A, _A, _B }));
  }

  [Test]
  public void TileFlipY_mirrors_every_other_row_of_tiles() {
    var recorder = new PixelGraphics();
    IGraphics g = recorder;
    int[] column = [_A, _B];

    g.FillPath(new PixelPattern(column, 1, 2, Matrix3x2.Identity, PatternWrap.TileFlipY), Square(0, 0, 4), [4]);

    Assert.That(new[] { recorder.Pixels[new(0, 0)], recorder.Pixels[new(0, 1)], recorder.Pixels[new(0, 2)], recorder.Pixels[new(0, 3)] },
        Is.EqualTo(new[] { _A, _B, _B, _A }));
  }

  [Test]
  public void A_clamped_pattern_fills_only_where_its_pixels_are() {
    var recorder = new PixelGraphics();
    IGraphics g = recorder;

    g.FillPath(new PixelPattern(_Checker, 2, 2, Matrix3x2.CreateTranslation(1, 1), PatternWrap.Clamp), Square(0, 0, 5), [4]);

    Assert.Multiple(() => {
      Assert.That(recorder.Pixels.Keys, Is.EquivalentTo(new Point[] { new(1, 1), new(2, 1), new(1, 2), new(2, 2) }));
      Assert.That(recorder.Pixels[new(1, 1)], Is.EqualTo(_A));
    });
  }

  [Test]
  public void Transparent_pattern_pixels_are_not_filled() {
    var recorder = new PixelGraphics();
    IGraphics g = recorder;
    int[] holes = [_A, 0];

    g.FillPath(new PixelPattern(holes, 2, 1, Matrix3x2.Identity), Square(0, 0, 4), [4]);

    Assert.That(recorder.Pixels, Has.Count.EqualTo(8));
  }

  [Test]
  public void A_hole_of_the_path_stays_empty_by_the_alternate_rule() {
    var recorder = new PixelGraphics();
    IGraphics g = recorder;
    Point[] ring = [new(0, 0), new(10, 0), new(10, 10), new(0, 10), new(3, 3), new(7, 3), new(7, 7), new(3, 7)];

    g.FillPath(new PixelPattern(_Checker, 2, 2, Matrix3x2.Identity), ring, [4, 4]);

    Assert.Multiple(() => {
      Assert.That(recorder.Pixels, Has.Count.EqualTo(100 - 16));
      Assert.That(recorder.Pixels.ContainsKey(new(5, 5)), Is.False);
    });
  }

  [Test]
  public void A_rotated_pattern_samples_through_its_inverse() {
    var recorder = new PixelGraphics();
    IGraphics g = recorder;
    int[] column = [_A, _B];

    // A 1 × 2 column turned a quarter clockwise reads as a 2 × 1 row; the turn about the origin moves it left, so shift it back.
    var turn = Matrix3x2.CreateRotation(MathF.PI / 2) * Matrix3x2.CreateTranslation(2, 0);
    g.FillPath(new PixelPattern(column, 1, 2, turn), Square(0, 0, 4), [4]);

    Assert.That(Row(recorder, 0, 4), Is.EqualTo(new[] { _B, _A, _B, _A }));
  }

  [Test]
  public void A_pattern_that_collapses_the_plane_fills_nothing() {
    var recorder = new PixelGraphics();
    IGraphics g = recorder;

    g.FillPath(new PixelPattern(_Checker, 2, 2, Matrix3x2.CreateScale(0)), Square(0, 0, 4), [4]);

    Assert.That(recorder.Pixels, Is.Empty);
  }

  [Test]
  public void A_pattern_with_too_few_pixels_is_rejected() {
    Assert.Throws<ArgumentException>(() => _ = new PixelPattern(_Pair, 2, 2, Matrix3x2.Identity));
  }

  [Test]
  public void The_recording_surface_logs_a_pattern_fill_and_keeps_the_pattern() {
    var recorder = new RecordingGraphics();
    IGraphics g = recorder;

    g.FillPath(new PixelPattern(_Pair, 2, 1, Matrix3x2.CreateTranslation(3, 4), PatternWrap.TileFlipX), [new(0, 0), new(4, 0), new(4, 4), new(5, 5), new(6, 5), new(6, 6)], [3, 3]);

    Assert.Multiple(() => {
      Assert.That(recorder.Operations, Is.EqualTo(new[] { "fillpattern 2x1 TileFlipX 1,0,0,1,3,4 0,0 4,0 4,4 | 5,5 6,5 6,6 Alternate" }));
      Assert.That(recorder.FilledPatterns[0].Argb, Is.EqualTo(_Pair));
    });
  }

  [Test]
  public void A_mirrored_surface_mirrors_the_path_and_the_pattern_with_it() {
    var recorder = new RecordingGraphics();
    var mirrored = new MirroredGraphics().Bind(recorder, 10);

    mirrored.FillPath(new PixelPattern(_Pair, 2, 1, Matrix3x2.Identity), Square(0, 0, 4), [4]);

    Assert.That(recorder.Operations, Is.EqualTo(new[] { "fillpattern 2x1 Tile -1,0,0,1,10,0 10,0 6,0 6,4 10,4 Alternate" }));
  }

  [Test]
  public void The_lite_surface_forwards_a_pattern_fill_unchanged() {
    var recorder = new RecordingGraphics();

    new LiteGraphics().Bind(recorder).FillPath(new PixelPattern(_Pair, 2, 1, Matrix3x2.Identity), Square(0, 0, 4), [4]);

    Assert.That(recorder.Operations, Is.EqualTo(new[] { "fillpattern 2x1 Tile 1,0,0,1,0,0 0,0 4,0 4,4 0,4 Alternate" }));
  }

  [Test]
  public void The_default_pattern_fill_allocates_nothing_once_warm() {
    IGraphics g = new NullGraphics();
    ReadOnlySpan<Point> star = [new(50, 0), new(79, 90), new(2, 35), new(98, 35), new(21, 90)];

    void Paint(ReadOnlySpan<Point> points) => g.FillPath(new PixelPattern(_Checker, 2, 2, Matrix3x2.CreateRotation(0.3f)), points, [5], FillMode.Winding);

    Paint(star);
    var before = GC.GetAllocatedBytesForCurrentThread();
    Paint(star);

    Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
  }

  private static int[] Row(PixelGraphics recorder, int y, int width) {
    var row = new int[width];
    for (var x = 0; x < width; ++x)
      row[x] = recorder.Pixels[new(x, y)];
    return row;
  }
}
