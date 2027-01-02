using System.Drawing;
using Hawkynt.NativeForms;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The drag source's side of a drag (#441): <see cref="Control.GiveFeedback"/> after every hover step,
/// and <see cref="Control.QueryContinueDrag"/> on every pointer move, key and release, whose
/// <see cref="QueryContinueDragEventArgs.Action"/> decides how the drag goes on — the Windows Forms
/// <c>IDropSource</c> contract, for the in-process drag and for one handed to the operating system.
/// </summary>
[TestFixture]
internal sealed class DragFeedbackTests {
  private sealed class TestSurface : OwnerDrawnControl {
    public List<Keys> KeysDown { get; } = [];

    protected override void OnKeyDown(KeyEventArgs e) {
      this.KeysDown.Add(e.KeyCode);
      base.OnKeyDown(e);
    }
  }

  private static (TestSurface Source, TestSurface Target) CreateScene() {
    var backend = new HeadlessBackend();
    var form = new Form { Bounds = new(0, 0, 300, 200) };
    var source = new TestSurface { Bounds = new(0, 0, 50, 50) };
    var target = new TestSurface { Bounds = new(100, 0, 50, 50), AllowDrop = true };
    form.Controls.Add(source);
    form.Controls.Add(target);
    form.RealizeWindow(backend);

    ((HeadlessPeer)source.Peer!).ScreenOrigin = new Point(0, 0);
    ((HeadlessPeer)target.Peer!).ScreenOrigin = new Point(100, 0);
    target.DragEnter += (_, e) => e.Effect = DragDropEffects.Copy;
    return (source, target);
  }

  private static HeadlessCanvasPeer CanvasOf(Control control) => (HeadlessCanvasPeer)control.Peer!;

  [Test]
  public void Given_ADrag_When_ThePointerMovesOverAndOffATarget_Then_TheSourceGetsTheEffectAsFeedback() {
    var (source, _) = CreateScene();
    var feedback = new List<(DragDropEffects Effect, bool Defaults)>();
    source.GiveFeedback += (sender, e) => {
      Assert.That(sender, Is.SameAs(source));
      feedback.Add((e.Effect, e.UseDefaultCursors));
    };

    source.DoDragDrop("payload", DragDropEffects.Copy | DragDropEffects.Move);
    CanvasOf(source).RaiseMouseMove(20, 10);  // over nothing
    CanvasOf(source).RaiseMouseMove(110, 10); // enters the target
    CanvasOf(source).RaiseMouseMove(120, 10); // moves over it
    CanvasOf(source).RaiseMouseMove(220, 10); // leaves it

    Assert.That(feedback, Is.EqualTo(new[] {
      (DragDropEffects.None, true),
      (DragDropEffects.Copy, true),
      (DragDropEffects.Copy, true),
      (DragDropEffects.None, true),
    }));
  }

  [Test]
  public void Given_ADrag_Then_EachMoveAsksToContinue_AndTheReleaseProposesTheDrop() {
    var (source, target) = CreateScene();
    var queries = new List<(int KeyState, bool Escape, DragAction Action)>();
    source.QueryContinueDrag += (sender, e) => {
      Assert.That(sender, Is.SameAs(source));
      queries.Add((e.KeyState, e.EscapePressed, e.Action));
    };
    var dropped = false;
    target.DragDrop += (_, _) => dropped = true;

    source.DoDragDrop("payload", DragDropEffects.Copy);
    CanvasOf(source).RaiseMouseMove(new MouseEventArgs(MouseButtons.Left, 110, 10, 0, KeyModifiers.Control));
    CanvasOf(source).RaiseMouseUp(110, 10, MouseButtons.Left, KeyModifiers.Shift);

    Assert.Multiple(() => {
      Assert.That(queries, Is.EqualTo(new[] {
        (1 | 8, false, DragAction.Continue), // left button and Ctrl held
        (4, false, DragAction.Drop),         // the button released, Shift held
      }));
      Assert.That(dropped, Is.True);
    });
  }

  [Test]
  public void Given_AHandlerCancellingOnAMove_Then_TheTargetIsLeft_AndTheDragEndsWithNoEffect() {
    var (source, target) = CreateScene();
    var events = new List<string>();
    target.DragLeave += (_, _) => events.Add("leave");
    target.DragDrop += (_, _) => events.Add("drop");
    var cancel = false;
    source.QueryContinueDrag += (_, e) => {
      if (cancel)
        e.Action = DragAction.Cancel;
    };
    DragDropEffects? result = null;

    source.DoDragDrop("payload", DragDropEffects.Copy, effect => result = effect);
    CanvasOf(source).RaiseMouseMove(110, 10);
    cancel = true;
    CanvasOf(source).RaiseMouseMove(120, 10);
    CanvasOf(source).RaiseMouseUp(120, 10);

    Assert.Multiple(() => {
      Assert.That(events, Is.EqualTo(new[] { "leave" }));
      Assert.That(result, Is.EqualTo(DragDropEffects.None));
      Assert.That(DragDropSession.Source, Is.Null);
    });
  }

  [Test]
  public void Given_AHandlerCancellingTheRelease_Then_NothingIsDropped() {
    var (source, target) = CreateScene();
    var dropped = false;
    target.DragDrop += (_, _) => dropped = true;
    source.QueryContinueDrag += (_, e) => {
      if (e.Action == DragAction.Drop)
        e.Action = DragAction.Cancel;
    };
    DragDropEffects? result = null;

    source.DoDragDrop("payload", DragDropEffects.Copy, effect => result = effect);
    CanvasOf(source).RaiseMouseMove(110, 10);
    CanvasOf(source).RaiseMouseUp(110, 10);

    Assert.Multiple(() => {
      Assert.That(dropped, Is.False);
      Assert.That(result, Is.EqualTo(DragDropEffects.None));
    });
  }

  [Test]
  public void Given_AHandlerDroppingOnAMove_Then_TheDropHappensAtOnce() {
    var (source, target) = CreateScene();
    DragEventArgs? dropped = null;
    target.DragDrop += (_, e) => dropped = e;
    var drop = false;
    source.QueryContinueDrag += (_, e) => {
      if (drop)
        e.Action = DragAction.Drop;
    };
    DragDropEffects? result = null;

    source.DoDragDrop("payload", DragDropEffects.Copy, effect => result = effect);
    CanvasOf(source).RaiseMouseMove(110, 10);
    drop = true;
    CanvasOf(source).RaiseMouseMove(115, 10);

    Assert.Multiple(() => {
      Assert.That(dropped?.Effect, Is.EqualTo(DragDropEffects.Copy));
      Assert.That(result, Is.EqualTo(DragDropEffects.Copy));
      Assert.That(DragDropSession.Source, Is.Null);
    });
  }

  [Test]
  public void Given_AHandlerContinuingPastTheRelease_Then_TheDragGoesOn_UntilALaterReleaseDrops() {
    var (source, target) = CreateScene();
    var drops = 0;
    target.DragDrop += (_, _) => ++drops;
    var hold = true;
    source.QueryContinueDrag += (_, e) => {
      if (hold && e.Action == DragAction.Drop)
        e.Action = DragAction.Continue;
    };

    source.DoDragDrop("payload", DragDropEffects.Copy);
    CanvasOf(source).RaiseMouseMove(110, 10);
    CanvasOf(source).RaiseMouseUp(110, 10);
    Assert.That(DragDropSession.Source, Is.SameAs(source), "the drag goes on");

    hold = false;
    CanvasOf(source).RaiseMouseMove(120, 10);
    CanvasOf(source).RaiseMouseUp(120, 10);
    Assert.That(drops, Is.EqualTo(1));
  }

  [Test]
  public void Given_ADrag_When_EscapeIsPressed_Then_TheQueryProposesCancel_AndTheKeyGoesNoFurther() {
    var (source, target) = CreateScene();
    QueryContinueDragEventArgs? query = null;
    source.QueryContinueDrag += (_, e) => query = e;
    var left = false;
    target.DragLeave += (_, _) => left = true;
    DragDropEffects? result = null;

    source.DoDragDrop("payload", DragDropEffects.Copy, effect => result = effect);
    CanvasOf(source).RaiseMouseMove(110, 10);
    CanvasOf(source).RaiseKeyDown(Keys.Escape);

    Assert.Multiple(() => {
      Assert.That(query?.EscapePressed, Is.True);
      Assert.That(query?.Action, Is.EqualTo(DragAction.Cancel));
      Assert.That(left, Is.True);
      Assert.That(result, Is.EqualTo(DragDropEffects.None));
      Assert.That(source.KeysDown, Is.Empty);
    });
  }

  [Test]
  public void Given_ADrag_When_AModifierIsPressed_Then_TheSourceIsAsked_AndTheDragGoesOn() {
    var (source, _) = CreateScene();
    QueryContinueDragEventArgs? query = null;
    source.QueryContinueDrag += (_, e) => query = e;

    source.DoDragDrop("payload", DragDropEffects.Copy);
    CanvasOf(source).RaiseMouseMove(new MouseEventArgs(MouseButtons.Left, 110, 10, 0));
    CanvasOf(source).RaiseKeyDown(Keys.ControlKey, KeyModifiers.Control);

    Assert.Multiple(() => {
      Assert.That(query?.KeyState, Is.EqualTo(1 | 8));
      Assert.That(query?.EscapePressed, Is.False);
      Assert.That(query?.Action, Is.EqualTo(DragAction.Continue));
      Assert.That(DragDropSession.Source, Is.SameAs(source));
    });
  }

  [Test]
  public void Given_NoDrag_Then_KeysReachTheControl() {
    var (source, _) = CreateScene();

    CanvasOf(source).RaiseKeyDown(Keys.Escape);

    Assert.That(source.KeysDown, Is.EqualTo(new[] { Keys.Escape }));
  }

  [Test]
  public void Given_ADragHandedToThePlatform_Then_ThePlatformsQueriesAndFeedbackReachTheSource() {
    var (source, _) = CreateScene();
    var file = Path.Combine(TestContext.CurrentContext.WorkDirectory, "nf-feedback-" + Guid.NewGuid().ToString("N") + ".txt");
    File.WriteAllText(file, "x");
    try {
      var queries = new List<(bool Escape, DragAction Proposed)>();
      source.QueryContinueDrag += (_, e) => {
        queries.Add((e.EscapePressed, e.Action));
        if (e.EscapePressed)
          e.Action = DragAction.Continue; // the handler overrides the platform's default
      };
      source.GiveFeedback += (_, e) => e.UseDefaultCursors = e.Effect != DragDropEffects.Move;
      DragAction? answered = null;
      bool? defaults = null;
      CanvasOf(source).NativeFileDrag = (_, _, completed) => {
        answered = DragDropSession.QueryNativeDrag(1, escapePressed: true, DragAction.Cancel);
        defaults = DragDropSession.GiveNativeFeedback(DragDropEffects.Move);
        completed(DragDropEffects.Copy);
        return true;
      };

      source.DoDragDrop(new[] { file }, DragDropEffects.Copy | DragDropEffects.Move);
      CanvasOf(source).RaiseMouseMove(400, 10); // leaves the window: handed over

      Assert.Multiple(() => {
        Assert.That(queries, Is.EqualTo(new[] { (false, DragAction.Continue), (true, DragAction.Cancel) }));
        Assert.That(answered, Is.EqualTo(DragAction.Continue));
        Assert.That(defaults, Is.False);
        Assert.That(DragDropSession.NativeSource, Is.Null, "the platform drag ended");
        Assert.That(DragDropSession.QueryNativeDrag(0, false, DragAction.Drop), Is.EqualTo(DragAction.Drop));
      });
    } finally {
      File.Delete(file);
    }
  }
}
