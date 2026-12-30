using System.Drawing;
using Hawkynt.NativeForms;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The drop description of a drag (#764, PRD §8): <see cref="DragEventArgs.DropImageType"/>,
/// <see cref="DragEventArgs.Message"/> and <see cref="DragEventArgs.MessageReplacementToken"/>, which a target sets
/// and which stay for the rest of its hover, as Windows Forms carries its last arguments into the next event; and
/// <see cref="DragEventArgs.KeyState"/>. Two targets side by side: left (100,0,50,50) and right (200,0,50,50), a
/// source at (0,0,50,50).
/// </summary>
[TestFixture]
internal sealed class DropDescriptionTests {
  private sealed class TestSurface : OwnerDrawnControl;

  private static (IWindowPeer Window, TestSurface Source, TestSurface Left, TestSurface Right) CreateScene() {
    var form = new Form { Bounds = new(0, 0, 300, 200) };
    var source = new TestSurface { Bounds = new(0, 0, 50, 50) };
    var left = new TestSurface { Bounds = new(100, 0, 50, 50), AllowDrop = true };
    var right = new TestSurface { Bounds = new(200, 0, 50, 50), AllowDrop = true };
    form.Controls.Add(source);
    form.Controls.Add(left);
    form.Controls.Add(right);
    var window = form.RealizeWindow(new HeadlessBackend());
    ((HeadlessPeer)source.Peer!).ScreenOrigin = new Point(0, 0);
    ((HeadlessPeer)left.Peer!).ScreenOrigin = new Point(100, 0);
    ((HeadlessPeer)right.Peer!).ScreenOrigin = new Point(200, 0);
    return (window, source, left, right);
  }

  private static HeadlessCanvasPeer CanvasOf(Control control) => (HeadlessCanvasPeer)control.Peer!;

  private static string Describe(DragEventArgs e) => $"{e.DropImageType} '{e.Message}' '{e.MessageReplacementToken}'";

  [Test]
  public void Given_the_WinForms_constructors_when_created_then_they_keep_every_argument_and_start_without_a_description() {
    var data = new DataObject("Text", "cat");

    var plain = new DragEventArgs(data, 9, 1, 2, DragDropEffects.All, DragDropEffects.Copy);
    var described = new DragEventArgs(data, 1, 3, 4, DragDropEffects.Copy, DragDropEffects.Copy, DropImageType.Link, "Link %1", "cat");
    var empty = new DragEventArgs(null, 0, 0, 0, DragDropEffects.None, DragDropEffects.None);

    Assert.Multiple(() => {
      Assert.That(plain.Data, Is.SameAs(data));
      Assert.That((plain.KeyState, plain.X, plain.Y, plain.AllowedEffect, plain.Effect), Is.EqualTo((9, 1, 2, DragDropEffects.All, DragDropEffects.Copy)));
      Assert.That(Describe(plain), Is.EqualTo("Invalid '' ''"));
      Assert.That(Describe(described), Is.EqualTo("Link 'Link %1' 'cat'"));
      Assert.That(empty.Data, Is.InstanceOf<IDataObject>(), "a null data object becomes an empty one");
      Assert.That(Describe(new DragEventArgs("x", DragDropEffects.Copy, 0, 0)), Is.EqualTo("Invalid '' ''"));
    });
  }

  [Test]
  public void Given_a_target_that_describes_the_drop_when_the_drag_moves_on_and_drops_then_every_later_event_starts_with_it() {
    var (_, source, left, _) = CreateScene();
    var seen = new List<string>();
    left.DragEnter += (_, e) => {
      seen.Add("enter " + Describe(e));
      e.Effect = DragDropEffects.Copy;
      e.DropImageType = DropImageType.Copy;
      e.Message = "Copy to %1";
      e.MessageReplacementToken = "Cats";
    };
    left.DragOver += (_, e) => seen.Add("over " + Describe(e));
    left.DragDrop += (_, e) => seen.Add("drop " + Describe(e));

    source.DoDragDrop("cat", DragDropEffects.Copy);
    CanvasOf(source).RaiseMouseMove(110, 10);
    CanvasOf(source).RaiseMouseMove(120, 10);
    CanvasOf(source).RaiseMouseUp(120, 10);

    Assert.That(seen, Is.EqualTo(new[] {
      "enter Invalid '' ''",
      "over Copy 'Copy to %1' 'Cats'",
      "drop Copy 'Copy to %1' 'Cats'",
    }));
  }

  [Test]
  public void Given_a_description_when_a_later_handler_sets_Invalid_then_the_earlier_one_stays_as_in_WinForms() {
    var (_, source, left, _) = CreateScene();
    var seen = new List<string>();
    left.DragEnter += (_, e) => {
      e.Effect = DragDropEffects.Copy;
      e.DropImageType = DropImageType.Warning;
      e.Message = "Careful";
    };
    left.DragOver += (_, e) => {
      seen.Add(Describe(e));
      e.DropImageType = DropImageType.Invalid;
      e.Message = "ignored";
    };

    source.DoDragDrop("cat", DragDropEffects.Copy);
    CanvasOf(source).RaiseMouseMove(110, 10);
    CanvasOf(source).RaiseMouseMove(111, 10);
    CanvasOf(source).RaiseMouseMove(112, 10);

    Assert.That(seen, Is.EqualTo(new[] { "Warning 'Careful' ''", "Warning 'Careful' ''" }));
  }

  [Test]
  public void Given_a_described_target_when_the_drag_moves_to_another_target_then_that_one_starts_without_a_description() {
    var (_, source, left, right) = CreateScene();
    string? entered = null;
    left.DragEnter += (_, e) => {
      e.Effect = DragDropEffects.Copy;
      e.DropImageType = DropImageType.Copy;
      e.Message = "Copy";
    };
    right.DragEnter += (_, e) => entered = Describe(e);

    source.DoDragDrop("cat", DragDropEffects.Copy);
    CanvasOf(source).RaiseMouseMove(110, 10);
    CanvasOf(source).RaiseMouseMove(210, 10);

    Assert.That(entered, Is.EqualTo("Invalid '' ''"));
  }

  [Test]
  public void Given_buttons_and_keys_held_when_the_drag_moves_then_KeyState_combines_them_as_WinForms_does() {
    var (_, source, left, _) = CreateScene();
    var states = new List<int>();
    left.DragEnter += (_, e) => {
      states.Add(e.KeyState);
      e.Effect = DragDropEffects.Copy;
    };
    left.DragOver += (_, e) => states.Add(e.KeyState);
    left.DragDrop += (_, e) => states.Add(e.KeyState);

    source.DoDragDrop("cat", DragDropEffects.Copy);
    CanvasOf(source).RaiseMouseMove(new MouseEventArgs(MouseButtons.Left, 110, 10, 0, KeyModifiers.Control));
    CanvasOf(source).RaiseMouseMove(new MouseEventArgs(MouseButtons.Left, 111, 10, 0, KeyModifiers.Shift | KeyModifiers.Alt));
    CanvasOf(source).RaiseMouseUp(111, 10, MouseButtons.Left, KeyModifiers.Control);

    Assert.That(states, Is.EqualTo(new[] { 1 | 8, 1 | 4 | 32, 8 }));
  }

  [Test]
  public void Given_an_operating_system_drag_when_a_target_describes_it_then_the_backend_reads_the_description_until_the_target_is_left() {
    var (window, _, left, _) = CreateScene();
    var seen = new List<string>();
    left.DragEnter += (_, e) => {
      seen.Add($"enter {e.KeyState}");
      e.Effect = DragDropEffects.Link;
      e.DropImageType = DropImageType.Link;
      e.Message = "%1 (shellapi.h)";
      e.MessageReplacementToken = "DragAcceptFiles";
    };
    left.DragOver += (_, e) => seen.Add("over " + Describe(e));
    left.DragDrop += (_, e) => seen.Add($"drop {e.KeyState} " + Describe(e));

    var before = ExternalDropBridge.GetDropDescription(window, out _, out _);
    ExternalDropBridge.DragEnter(window, new[] { "a" }, DragDropEffects.Link, new Point(110, 10), 1);
    var during = ExternalDropBridge.GetDropDescription(window, out var message, out var token);
    ExternalDropBridge.DragOver(window, DragDropEffects.Link, new Point(111, 10), 1);
    ExternalDropBridge.Drop(window, DragDropEffects.Link, new Point(111, 10), 4);
    var after = ExternalDropBridge.GetDropDescription(window, out _, out _);

    Assert.Multiple(() => {
      Assert.That(before, Is.EqualTo(DropImageType.Invalid));
      Assert.That((during, message, token), Is.EqualTo((DropImageType.Link, "%1 (shellapi.h)", "DragAcceptFiles")));
      Assert.That(after, Is.EqualTo(DropImageType.Invalid), "the drop ends the hover and its description");
      Assert.That(seen, Is.EqualTo(new[] {
        "enter 1",
        "over Link '%1 (shellapi.h)' 'DragAcceptFiles'",
        "drop 4 Link '%1 (shellapi.h)' 'DragAcceptFiles'",
      }));
    });
  }

  [Test]
  public void Given_an_operating_system_drag_with_a_description_when_it_leaves_then_none_is_left() {
    var (window, _, left, _) = CreateScene();
    left.DragEnter += (_, e) => {
      e.Effect = DragDropEffects.Copy;
      e.DropImageType = DropImageType.Copy;
    };

    ExternalDropBridge.DragEnter(window, new[] { "a" }, DragDropEffects.Copy, new Point(110, 10));
    ExternalDropBridge.DragLeave(window);

    Assert.That(ExternalDropBridge.GetDropDescription(window, out _, out _), Is.EqualTo(DropImageType.Invalid));
  }
}
