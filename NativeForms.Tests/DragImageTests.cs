using System.Drawing;
using Hawkynt.NativeForms;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The drag image of a drag source (#764, PRD §8): <see cref="Control.DoDragDrop(object, DragDropEffects, IImage, Point, bool)"/>
/// gives it, every <see cref="Control.GiveFeedback"/> carries it (<see cref="GiveFeedbackEventArgs.DragImage"/>,
/// <see cref="GiveFeedbackEventArgs.CursorOffset"/>, <see cref="GiveFeedbackEventArgs.UseDefaultDragImage"/>), a handler
/// may change it, and the operating-system drag a file list is handed to reads it. A source at (0,0,50,50) and a target
/// at (100,0,50,50) in a 300 × 200 window.
/// </summary>
[TestFixture]
internal sealed class DragImageTests {
  private sealed class TestSurface : OwnerDrawnControl;

  private static readonly HeadlessBackend _Images = new();

  private static IImage Image(int width, int height) => _Images.CreateImage(width, height, new int[width * height]);

  private string _file = string.Empty;

  [SetUp]
  public void CreateFile() {
    _file = Path.Combine(Path.GetTempPath(), "nf-drag-image-" + Guid.NewGuid().ToString("N") + ".txt");
    File.WriteAllText(_file, "cat");
  }

  [TearDown]
  public void DeleteFile() => File.Delete(_file);

  private static (TestSurface Source, TestSurface Target) CreateScene() {
    var form = new Form { Bounds = new(0, 0, 300, 200) };
    var source = new TestSurface { Bounds = new(0, 0, 50, 50) };
    var target = new TestSurface { Bounds = new(100, 0, 50, 50), AllowDrop = true };
    form.Controls.Add(source);
    form.Controls.Add(target);
    form.RealizeWindow(new HeadlessBackend());
    ((HeadlessPeer)source.Peer!).ScreenOrigin = new Point(0, 0);
    ((HeadlessPeer)target.Peer!).ScreenOrigin = new Point(100, 0);
    target.DragEnter += (_, e) => e.Effect = DragDropEffects.Copy;
    return (source, target);
  }

  private static HeadlessCanvasPeer CanvasOf(Control control) => (HeadlessCanvasPeer)control.Peer!;

  [Test]
  public void Given_the_WinForms_constructors_when_created_then_they_keep_every_argument() {
    var image = Image(4, 3);

    var plain = new GiveFeedbackEventArgs(DragDropEffects.Copy, true);
    var imaged = new GiveFeedbackEventArgs(DragDropEffects.Move, false, image, new Point(2, 1), true);

    Assert.Multiple(() => {
      Assert.That((plain.Effect, plain.UseDefaultCursors, plain.DragImage, plain.CursorOffset, plain.UseDefaultDragImage),
          Is.EqualTo((DragDropEffects.Copy, true, (IImage?)null, Point.Empty, false)));
      Assert.That((imaged.Effect, imaged.UseDefaultCursors, imaged.DragImage, imaged.CursorOffset, imaged.UseDefaultDragImage),
          Is.EqualTo((DragDropEffects.Move, false, (IImage?)image, new Point(2, 1), true)));
    });
  }

  [Test]
  public void Given_a_drag_with_an_image_when_it_moves_then_every_feedback_carries_it_and_a_change_stays_for_the_next() {
    var (source, _) = CreateScene();
    var first = Image(8, 8);
    var second = Image(16, 16);
    var seen = new List<(IImage? Image, Point Offset, bool UseDefault, bool Cursors)>();
    source.GiveFeedback += (_, e) => {
      seen.Add((e.DragImage, e.CursorOffset, e.UseDefaultDragImage, e.UseDefaultCursors));
      if (seen.Count == 1) {
        e.DragImage = second;
        e.CursorOffset = new Point(8, 8);
      }
    };

    source.DoDragDrop("cat", DragDropEffects.Copy, first, new Point(4, 4), false);
    CanvasOf(source).RaiseMouseMove(20, 10);
    CanvasOf(source).RaiseMouseMove(110, 10);
    CanvasOf(source).RaiseMouseUp(110, 10);

    Assert.That(seen, Is.EqualTo(new[] {
      ((IImage?)first, new Point(4, 4), false, false),
      ((IImage?)second, new Point(8, 8), false, false),
    }), "a drag image of its own turns the platform's cursors off, as in Windows Forms");
  }

  [Test]
  public void Given_a_drag_without_an_image_when_it_moves_then_the_feedback_has_none_and_the_default_cursors() {
    var (source, _) = CreateScene();
    GiveFeedbackEventArgs? seen = null;
    source.GiveFeedback += (_, e) => seen = e;

    source.DoDragDrop("cat", DragDropEffects.Copy);
    CanvasOf(source).RaiseMouseMove(20, 10);
    CanvasOf(source).RaiseMouseUp(20, 10);

    Assert.Multiple(() => {
      Assert.That(seen!.DragImage, Is.Null);
      Assert.That(seen.UseDefaultCursors, Is.True);
    });
  }

  [Test]
  public void Given_a_file_list_with_an_image_when_handed_to_the_platform_then_its_drag_reads_the_image_until_it_ends() {
    var (source, _) = CreateScene();
    var image = Image(8, 8);
    var changed = Image(4, 4);
    DragImage during = default, afterFeedback = default;
    Action<DragDropEffects>? finish = null;
    CanvasOf(source).NativeFileDrag = (_, _, completed) => {
      during = DragDropSession.NativeImage;
      finish = completed;
      return true;
    };
    source.GiveFeedback += (_, e) => e.DragImage = changed;

    source.DoDragDrop(new[] { _file }, DragDropEffects.Copy, image, new Point(1, 2), true);
    CanvasOf(source).RaiseMouseMove(400, 10);
    DragDropSession.GiveNativeFeedback(DragDropEffects.Copy);
    afterFeedback = DragDropSession.NativeImage;
    finish!(DragDropEffects.Copy);

    Assert.Multiple(() => {
      Assert.That(during, Is.EqualTo(new DragImage(image, new Point(1, 2), true)));
      Assert.That(afterFeedback.Image, Is.SameAs(changed), "a platform that follows a change finds it here");
      Assert.That(DragDropSession.NativeImage, Is.EqualTo(DragImage.None));
    });
  }

  [Test]
  public void Given_the_shell_drag_image_when_laid_out_then_SHDRAGIMAGE_matches_the_Windows_SDK() {
    // SIZE, POINT, HBITMAP, COLORREF: 8 + 8 + pointer + 4, padded to the pointer's alignment.
    var expected = IntPtr.Size == 8 ? 32 : 24;

    Assert.Multiple(() => {
      Assert.That(System.Runtime.InteropServices.Marshal.SizeOf<Hawkynt.NativeForms.Backends.Windows.Win32DragImage.SHDRAGIMAGE>(), Is.EqualTo(expected));
      Assert.That(System.Runtime.InteropServices.Marshal.OffsetOf<Hawkynt.NativeForms.Backends.Windows.Win32DragImage.SHDRAGIMAGE>("hbmpDragImage"), Is.EqualTo((nint)16));
    });
  }
}
