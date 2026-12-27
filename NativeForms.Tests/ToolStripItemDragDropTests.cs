using System.Drawing;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// Drag and drop on strip items (#761): an item with <c>AllowDrop</c> is offered the drags over it instead of its strip,
/// and an item starts a drag carried by its strip, hearing the source's feedback events.
/// </summary>
[TestFixture]
internal sealed class ToolStripItemDragDropTests {
  private sealed class Surface : OwnerDrawnControl;

  /// <summary>A form at the screen origin with a drag source (0,0,50,50) and a tool strip (0,100,300,25).</summary>
  private static (Surface Source, ToolStrip Strip, ToolStripButton Open, ToolStripButton Save) CreateScene() {
    var backend = new HeadlessBackend();
    var form = new Form { Bounds = new(0, 0, 400, 300) };
    var source = new Surface { Bounds = new(0, 0, 50, 50) };
    var strip = new ToolStrip { Bounds = new(0, 100, 300, 25) };
    var open = new ToolStripButton("Open");
    var save = new ToolStripButton("Save");
    strip.Items.Add(open);
    strip.Items.Add(save);
    form.Controls.Add(source);
    form.Controls.Add(strip);
    form.RealizeWindow(backend);
    ((HeadlessPeer)source.Peer!).ScreenOrigin = new Point(0, 0);
    ((HeadlessPeer)strip.Peer!).ScreenOrigin = new Point(0, 100);
    return (source, strip, open, save);
  }

  private static HeadlessCanvasPeer CanvasOf(Control control) => (HeadlessCanvasPeer)control.Peer!;

  private static Point Center(ToolStripItem item) {
    var b = item.Bounds;
    return new(b.X + (b.Width / 2), 100 + b.Y + (b.Height / 2));
  }

  [Test]
  public void An_item_that_allows_drops_takes_the_drag_over_it_and_the_strip_does_not() {
    var (source, strip, open, save) = CreateScene();
    save.AllowDrop = true;
    var events = new List<string>();
    strip.DragEnter += (_, _) => events.Add("strip enter");
    save.DragEnter += (_, e) => {
      events.Add("save enter");
      e.Effect = DragDropEffects.Copy;
    };
    save.DragOver += (_, _) => events.Add("save over");
    save.DragDrop += (_, e) => events.Add($"save drop {e.Data}");

    var at = Center(save);
    source.DoDragDrop("payload", DragDropEffects.Copy);
    CanvasOf(source).RaiseMouseMove(at.X, at.Y);
    CanvasOf(source).RaiseMouseMove(at.X + 1, at.Y);
    CanvasOf(source).RaiseMouseUp(at.X + 1, at.Y);

    Assert.Multiple(() => {
      Assert.That(strip.AllowDrop, Is.False, "the strip is a target through its item, not by its own flag");
      Assert.That(events, Is.EqualTo(new[] { "save enter", "save over", "save drop payload" }));
      Assert.That(open.AllowDrop, Is.False);
    });
  }

  [Test]
  public void Moving_off_the_item_onto_the_strip_leaves_the_item_and_enters_the_strip() {
    var (source, strip, open, save) = CreateScene();
    save.AllowDrop = true;
    strip.AllowDrop = true;
    var events = new List<string>();
    strip.DragEnter += (_, _) => events.Add("strip enter");
    strip.DragLeave += (_, _) => events.Add("strip leave");
    save.DragEnter += (_, _) => events.Add("save enter");
    save.DragLeave += (_, _) => events.Add("save leave");

    var onSave = Center(save);
    var onOpen = Center(open);
    source.DoDragDrop("payload", DragDropEffects.Copy);
    CanvasOf(source).RaiseMouseMove(onSave.X, onSave.Y);
    CanvasOf(source).RaiseMouseMove(onOpen.X, onOpen.Y);
    CanvasOf(source).RaiseMouseMove(10, 10);

    Assert.That(events, Is.EqualTo(new[] { "save enter", "save leave", "strip enter", "strip leave" }));
  }

  [Test]
  public void An_item_starts_a_drag_its_strip_carries_and_hears_the_feedback() {
    var (source, strip, open, _) = CreateScene();
    source.AllowDrop = true;
    var feedback = 0;
    var queries = 0;
    DragDropEffects? ended = null;
    object? dropped = null;
    open.GiveFeedback += (_, _) => ++feedback;
    open.QueryContinueDrag += (_, _) => ++queries;
    source.DragEnter += (_, e) => e.Effect = DragDropEffects.Move;
    source.DragDrop += (_, e) => dropped = e.Data;

    open.DoDragDrop("item", DragDropEffects.Move, effect => ended = effect);
    CanvasOf(strip).RaiseMouseMove(10, -90);
    CanvasOf(strip).RaiseMouseUp(10, -90);

    Assert.Multiple(() => {
      Assert.That(dropped, Is.EqualTo("item"));
      Assert.That(ended, Is.EqualTo(DragDropEffects.Move));
      Assert.That(feedback, Is.GreaterThan(0));
      Assert.That(queries, Is.GreaterThan(0));
    });
  }

  [Test]
  public void An_item_drags_with_an_image_its_feedback_carries() {
    var (source, strip, open, _) = CreateScene();
    source.AllowDrop = true;
    var image = new HeadlessBackend().CreateImage(8, 6, new int[48]);
    var seen = new List<(IImage? Image, Point Offset, bool UseDefault)>();
    open.GiveFeedback += (_, e) => seen.Add((e.DragImage, e.CursorOffset, e.UseDefaultDragImage));
    object? dropped = null;
    source.DragEnter += (_, e) => e.Effect = DragDropEffects.Copy;
    source.DragDrop += (_, e) => dropped = e.Data;

    open.DoDragDrop("item", DragDropEffects.Copy, image, new Point(3, 2), true);
    CanvasOf(strip).RaiseMouseMove(10, -90);
    CanvasOf(strip).RaiseMouseUp(10, -90);

    Assert.Multiple(() => {
      Assert.That(seen, Is.Not.Empty);
      Assert.That(seen, Has.All.EqualTo(((IImage?)image, new Point(3, 2), true)));
      Assert.That(dropped, Is.EqualTo("item"));
    });
  }

  [Test]
  public void A_detached_item_starts_nothing() {
    var item = new ToolStripButton("Loose");

    Assert.DoesNotThrow(() => item.DoDragDrop("x", DragDropEffects.Copy));
    Assert.DoesNotThrow(() => item.DoDragDrop("x", DragDropEffects.Copy, null, Point.Empty, false));
  }
}
