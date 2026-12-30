using System.Drawing;
using Hawkynt.NativeForms;
using Hawkynt.NativeForms.Backends.Windows;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The <c>IDropSource</c> a drag handed to OLE runs with (#441), called through its own vtable as OLE's
/// drag loop calls it. The object is plain memory and function pointers, so it runs everywhere; the
/// drag itself is the headless peer's scripted handover.
/// </summary>
[TestFixture]
internal sealed unsafe class Win32DropSourceTests {
  private sealed class Surface : OwnerDrawnControl;

  private const int S_OK = 0;
  private const int DRAGDROP_S_DROP = 0x00040100;
  private const int DRAGDROP_S_CANCEL = 0x00040101;
  private const int DRAGDROP_S_USEDEFAULTCURSORS = 0x00040102;

  private static void* Slot(nint instance, int slot) => ((void**)*(void**)instance)[slot];

  private static int QueryContinueDrag(nint source, bool escape, uint keyState)
      => ((delegate* unmanaged<nint, int, uint, int>)Slot(source, 3))(source, escape ? 1 : 0, keyState);

  private static int GiveFeedback(nint source, uint effect)
      => ((delegate* unmanaged<nint, uint, int>)Slot(source, 4))(source, effect);

  /// <summary>Runs <paramref name="body"/> with a fresh drop source while <paramref name="control"/>'s drag is in OLE's hands.</summary>
  private static void DuringHandover(Surface control, Action<nint> body) {
    var form = new Form { Bounds = new(0, 0, 300, 200) };
    form.Controls.Add(control);
    control.Bounds = new(0, 0, 50, 50);
    form.RealizeWindow(new HeadlessBackend());
    ((HeadlessPeer)control.Peer!).ScreenOrigin = Point.Empty;
    var file = Path.Combine(TestContext.CurrentContext.WorkDirectory, "nf-dropsource-" + Guid.NewGuid().ToString("N"));
    File.WriteAllText(file, "x");
    try {
      ((HeadlessCanvasPeer)control.Peer!).NativeFileDrag = (_, _, completed) => {
        var source = Win32DropSource.Create();
        try {
          body(source);
        } finally {
          ((delegate* unmanaged<nint, uint>)Slot(source, 2))(source);
        }

        completed(DragDropEffects.None);
        return true;
      };
      control.DoDragDrop(new[] { file }, DragDropEffects.Copy);
      ((HeadlessCanvasPeer)control.Peer!).RaiseMouseMove(400, 10);
    } finally {
      File.Delete(file);
    }
  }

  [Test]
  public void Given_NoHandler_Then_TheAnswersAreOlesDefaults() {
    var control = new Surface();
    var results = new List<int>();
    DuringHandover(control, source => {
      results.Add(QueryContinueDrag(source, false, 0x0001)); // left button held
      results.Add(QueryContinueDrag(source, false, 0));      // released
      results.Add(QueryContinueDrag(source, true, 0x0001));  // Escape
      results.Add(GiveFeedback(source, 1));
    });

    Assert.That(results, Is.EqualTo(new[] { S_OK, DRAGDROP_S_DROP, DRAGDROP_S_CANCEL, DRAGDROP_S_USEDEFAULTCURSORS }));
  }

  [Test]
  public void Given_Handlers_Then_TheSourceDecides_AndSeesOlesKeyStateAndEffect() {
    var control = new Surface();
    var queries = new List<(int KeyState, bool Escape, DragAction Proposed)>();
    var effects = new List<DragDropEffects>();
    var handedOver = false;
    control.QueryContinueDrag += (_, e) => {
      queries.Add((e.KeyState, e.EscapePressed, e.Action));
      if (handedOver)
        e.Action = DragAction.Cancel;
    };
    control.GiveFeedback += (_, e) => {
      effects.Add(e.Effect);
      e.UseDefaultCursors = false;
    };
    var results = new List<int>();
    DuringHandover(control, source => {
      // Only OLE's question is cancelled; the session's static native source may still name a control of
      // another fixture whose scripted platform drag never reported back.
      handedOver = true;
      results.Add(QueryContinueDrag(source, false, 0x0001 | 0x0008));
      results.Add(GiveFeedback(source, 2 | 0x80000000)); // Move, plus DROPEFFECT_SCROLL
    });

    Assert.Multiple(() => {
      Assert.That(results, Is.EqualTo(new[] { DRAGDROP_S_CANCEL, S_OK }));

      // The in-process move that led to the handover asked first.
      Assert.That(queries, Is.EqualTo(new[] { (0, false, DragAction.Continue), (1 | 8, false, DragAction.Continue) }));
      Assert.That(effects, Is.EqualTo(new[] { DragDropEffects.Move }));
    });
  }
}
