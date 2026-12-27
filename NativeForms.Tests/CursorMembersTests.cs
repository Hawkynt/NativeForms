using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Tests.Fakes;
using Hawkynt.NativeForms.WinForms;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The cursor members WinForms code calls beyond <see cref="Cursor.Current"/> and reading <see cref="Cursor.Position"/> (#769):
/// loading from a stream or file, comparing, moving, hiding and clipping the pointer, and the extra stock shapes.
/// </summary>
[TestFixture]
[NonParallelizable]
internal sealed class CursorMembersTests {
  [SetUp]
  [TearDown]
  public void Reset() {
    BackendRegistry.Clear();
    while (Cursor.IsHidden)
      Cursor.Show();
    Cursor.Clip = Rectangle.Empty;
  }

  /// <summary>A 2×2 32-bit <c>.cur</c> with its hotspot at (1, 0).</summary>
  private static byte[] TinyCur() {
    var bytes = new List<byte>();
    void U16(int v) { bytes.Add((byte)v); bytes.Add((byte)(v >> 8)); }
    void U32(int v) { U16(v & 0xFFFF); U16((v >> 16) & 0xFFFF); }
    U16(0); U16(2); U16(1);                         // ICONDIR: reserved, type 2 (cursor), one image
    bytes.Add(2); bytes.Add(2); bytes.Add(0); bytes.Add(0);
    U16(1); U16(0);                                 // hotspot x, y
    var dib = 40 + (2 * 2 * 4) + (2 * 4);           // header, pixels, AND mask (rows padded to 4 bytes)
    U32(dib); U32(22);
    U32(40); U32(2); U32(4); U16(1); U16(32); U32(0); U32(0); U32(0); U32(0); U32(0); U32(0);
    for (var i = 0; i < 4; ++i)
      U32(unchecked((int)0xFF00FF00));
    for (var i = 0; i < 8; ++i)
      bytes.Add(0);
    return [.. bytes];
  }

  [Test]
  public void A_cursor_loads_from_a_stream_with_its_hotspot_and_size() {
    using var stream = new MemoryStream(TinyCur());

    var cursor = new Cursor(stream);

    Assert.Multiple(() => {
      Assert.That(cursor.Kind, Is.EqualTo(CursorKind.Custom));
      Assert.That(cursor.Size, Is.EqualTo(new Size(2, 2)));
      Assert.That(cursor.HotSpot, Is.EqualTo(new Point(1, 0)));
    });
  }

  [Test]
  public void A_cursor_loads_from_a_file() {
    var path = Path.Combine(TestContext.CurrentContext.WorkDirectory, "tiny-" + Guid.NewGuid().ToString("N") + ".cur");
    File.WriteAllBytes(path, TinyCur());
    try {
      Assert.That(new Cursor(path).HotSpot, Is.EqualTo(new Point(1, 0)));
    } finally {
      File.Delete(path);
    }
  }

  [Test]
  public void A_stock_cursor_is_the_system_cursor_size_with_no_hotspot_of_its_own() => Assert.Multiple(() => {
    Assert.That(Cursors.Arrow.Size, Is.EqualTo(SystemInformation.CursorSize));
    Assert.That(Cursors.Arrow.HotSpot, Is.EqualTo(Point.Empty));
  });

  [Test]
  public void Cursors_compare_by_shape_and_custom_ones_by_instance() {
    var one = Cursor.FromImage(new int[4], 2, 2);
    var other = Cursor.FromImage(new int[4], 2, 2);
    Cursor current = Cursors.WaitCursor;

    Assert.Multiple(() => {
      Assert.That(current == Cursors.Wait, Is.True);
      Assert.That(current != Cursors.Arrow, Is.True);
      Assert.That(one == other, Is.False);
      var same = one;
      Assert.That(one != same, Is.False);
      Assert.That(one.Equals(other), Is.False);
      Assert.That((Cursor?)null == null, Is.True);
      Assert.That(Cursors.Hand.GetHashCode(), Is.EqualTo(Cursors.Hand.GetHashCode()));
    });
  }

  [Test]
  public void Tag_and_Dispose_are_there_for_code_that_keeps_them() {
    var cursor = Cursor.FromImage(new int[4], 2, 2);
    cursor.Tag = "mine";
    cursor.Dispose();

    Assert.That(cursor.Tag, Is.EqualTo("mine"));
  }

  [Test]
  public void Setting_Position_moves_the_pointer_through_the_backend() {
    var backend = new HeadlessBackend();
    BackendRegistry.Register(backend);

    Cursor.Position = new Point(40, 50);

    Assert.Multiple(() => {
      Assert.That(backend.CursorPosition, Is.EqualTo(new Point(40, 50)));
      Assert.That(Cursor.Position, Is.EqualTo(new Point(40, 50)));
    });
  }

  [Test]
  public void Hide_shows_a_blank_pointer_everywhere_until_as_many_Shows() {
    var backend = new HeadlessBackend();
    var form = new Form();
    var link = new Button { Cursor = Cursors.Hand };
    form.Controls.Add(link);
    form.RealizeWindow(backend);
    var peer = (HeadlessPeer)link.Peer!;

    Cursor.Hide();
    Cursor.Hide();
    var hidden = peer.Cursor;
    Cursor.Show();
    var stillHidden = peer.Cursor;
    Cursor.Show();
    form.Close();

    Assert.Multiple(() => {
      Assert.That(hidden!.Kind, Is.EqualTo(CursorKind.Custom));
      Assert.That(hidden.Pixels, Is.All.EqualTo(0), "fully transparent");
      Assert.That(stillHidden, Is.SameAs(hidden));
      Assert.That(peer.Cursor, Is.SameAs(Cursors.Hand), "each control gets its own back");
      Assert.That(Cursor.IsHidden, Is.False);
    });
  }

  [Test]
  public void Clip_confines_through_the_backend_and_Empty_releases() {
    var backend = new HeadlessBackend();
    BackendRegistry.Register(backend);

    Cursor.Clip = new Rectangle(10, 20, 300, 200);
    var clipped = (Cursor.Clip, backend.CursorClip);
    Cursor.Clip = Rectangle.Empty;

    Assert.Multiple(() => {
      Assert.That(clipped, Is.EqualTo((new Rectangle(10, 20, 300, 200), (Rectangle?)new Rectangle(10, 20, 300, 200))));
      Assert.That(backend.CursorClip, Is.Null);
    });
  }

  [Test]
  public void Without_a_clip_Clip_is_the_virtual_screen() {
    var main = new ScreenInfo(new(0, 0, 1920, 1080), new(0, 0, 1920, 1040), true, "MAIN");
    BackendRegistry.Register(new HeadlessBackend { Screens = [main] });

    Assert.That(Cursor.Clip, Is.EqualTo(new Rectangle(0, 0, 1920, 1080)));
  }

  [Test]
  public void The_pan_and_no_move_cursors_are_bitmaps_with_the_hotspot_in_the_middle() {
    Cursor[] shapes = [Cursors.NoMove2D, Cursors.NoMoveHoriz, Cursors.NoMoveVert, Cursors.PanEast, Cursors.PanNE, Cursors.PanNorth,
      Cursors.PanNW, Cursors.PanSE, Cursors.PanSouth, Cursors.PanSW, Cursors.PanWest];

    Assert.Multiple(() => {
      foreach (var shape in shapes) {
        Assert.That(shape.Kind, Is.EqualTo(CursorKind.Custom));
        Assert.That(shape.HotSpot, Is.EqualTo(new Point(16, 16)));
        Assert.That(shape.Pixels!.Count(static p => p != 0), Is.GreaterThan(40), "something is drawn");
      }
      Assert.That(shapes.Distinct().Count(), Is.EqualTo(shapes.Length), "each shape is its own");
      Assert.That(Cursors.PanEast, Is.SameAs(Cursors.PanEast), "built once");
    });
  }

  [Test]
  public void The_pan_arrows_point_their_way() {
    static int Ink(Cursor c, int x0, int x1, int y0, int y1) {
      var n = 0;
      for (var y = y0; y < y1; ++y)
        for (var x = x0; x < x1; ++x)
          n += c.Pixels![(y * 32) + x] != 0 ? 1 : 0;
      return n;
    }

    Assert.Multiple(() => {
      Assert.That(Ink(Cursors.PanEast, 22, 32, 10, 22), Is.GreaterThan(0));
      Assert.That(Ink(Cursors.PanEast, 0, 10, 10, 22), Is.Zero);
      Assert.That(Ink(Cursors.PanNorth, 10, 22, 0, 10), Is.GreaterThan(0));
      Assert.That(Ink(Cursors.PanNorth, 10, 22, 22, 32), Is.Zero);
    });
  }

  [Test]
  public void UpArrow_points_up_with_the_hotspot_at_its_tip() {
    var up = Cursors.UpArrow;

    Assert.Multiple(() => {
      Assert.That(up.Kind, Is.EqualTo(CursorKind.Custom));
      Assert.That(up.HotSpot.Y, Is.LessThan(4));
      Assert.That(up.Pixels![(up.HotSpot.Y * 32) + up.HotSpot.X], Is.Not.Zero);
    });
  }

  [Test]
  public void DrawStretched_draws_a_bitmap_cursor_into_the_rectangle_and_a_stock_one_draws_nothing() {
    BackendRegistry.Register(new HeadlessBackend());
    var recorder = new RecordingGraphics();
    var g = new Hawkynt.NativeForms.WinForms.Drawing.Graphics(recorder);

    Cursors.PanEast.DrawStretched(g, new Rectangle(4, 5, 64, 64));
    Cursors.Arrow.DrawStretched(g, new Rectangle(4, 5, 64, 64));
    Cursors.Arrow.Draw(g, new Rectangle(4, 5, 64, 64));

    Assert.That(recorder.DrawnImages.Single().Width, Is.EqualTo(32));
  }
}
