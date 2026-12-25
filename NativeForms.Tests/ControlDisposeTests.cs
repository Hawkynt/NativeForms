using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <see cref="Control.Dispose()"/> and its overridable <c>Dispose(bool)</c> (#578): what docking and other
/// custom-control libraries rely on when they release their own state with the control.
/// </summary>
[TestFixture]
[NonParallelizable]
internal sealed class ControlDisposeTests {
  [SetUp]
  [TearDown]
  public void Reset() => BackendRegistry.Clear();

  /// <summary>An owner-drawn control that records how its <c>Dispose(bool)</c> override ran.</summary>
  private sealed class Tracked : OwnerDrawnControl {
    public readonly List<string> Calls = [];

    protected override void Dispose(bool disposing) {
      this.Calls.Add($"{disposing} disposed={this.IsDisposed} disposing={this.Disposing} handle={this.IsHandleCreated}");
      base.Dispose(disposing);
    }
  }

  private static Form Realize(params Control[] controls) {
    var form = new Form();
    form.Controls.AddRange(controls);
    form.RealizeWindow(new HeadlessBackend());
    return form;
  }

  [Test]
  public void Given_a_control_When_it_is_created_Then_it_is_not_disposed() {
    var control = new Tracked();

    Assert.That(control.IsDisposed, Is.False);
    Assert.That(control.Disposing, Is.False);
  }

  [Test]
  public void Given_an_owner_drawn_control_When_disposed_twice_Then_its_override_runs_once_before_IsDisposed_is_set() {
    var control = new Tracked();
    Realize(control);

    control.Dispose();
    control.Dispose();

    Assert.That(control.Calls, Is.EqualTo(new[] { "True disposed=False disposing=True handle=True" }));
    Assert.That(control.IsDisposed, Is.True);
    Assert.That(control.Disposing, Is.False);
  }

  [Test]
  public void Given_a_realized_child_When_disposed_Then_it_leaves_its_parent_and_releases_its_peer() {
    var control = new Tracked();
    var form = Realize(control);
    var peer = (HeadlessPeer)control.Peer!;

    control.Dispose();

    Assert.That(form.Controls.Contains(control), Is.False);
    Assert.That(control.Parent, Is.Null);
    Assert.That(control.IsHandleCreated, Is.False);
    Assert.That(peer.Disposed, Is.True);
  }

  [Test]
  public void Given_a_container_When_disposed_Then_its_children_are_disposed_too() {
    var inner = new Tracked();
    var panel = new Panel();
    panel.Controls.Add(inner);
    Realize(panel);

    panel.Dispose();

    Assert.That(inner.IsDisposed, Is.True);
    Assert.That(inner.Calls, Has.Count.EqualTo(1));
    Assert.That(panel.Controls.Count, Is.Zero);
  }

  [Test]
  public void Given_a_Disposed_handler_When_the_control_is_disposed_Then_it_is_raised_once_after_IsDisposed() {
    var control = new Tracked();
    var raised = new List<bool>();
    control.Disposed += (sender, _) => raised.Add(((Control)sender!).IsDisposed);

    control.Dispose();
    control.Dispose();

    Assert.That(raised, Is.EqualTo(new[] { true }));
  }

  [Test]
  public void Given_an_unsubscribed_Disposed_handler_When_disposed_Then_it_is_not_raised() {
    var control = new Tracked();
    var raised = 0;
    EventHandler handler = (_, _) => ++raised;
    control.Disposed += handler;
    control.Disposed -= handler;

    control.Dispose();

    Assert.That(raised, Is.Zero);
  }

  [Test]
  public void Given_a_shown_form_When_disposed_Then_its_window_closes_and_its_controls_are_disposed() {
    var control = new Tracked();
    var form = Realize(control);

    using (form) { }

    Assert.That(form.IsDisposed, Is.True);
    Assert.That(form.IsHandleCreated, Is.False);
    Assert.That(control.IsDisposed, Is.True);
  }

  [Test]
  public void Given_a_modal_dialog_When_disposed_while_it_runs_Then_it_stays_usable() {
    var dialog = new Form();
    bool? disposedInside = null;
    var backend = new HeadlessBackend {
      ModalAction = window => {
        dialog.Dispose();
        disposedInside = dialog.IsDisposed;
        window.Close();
      },
    };

    dialog.ShowDialog(null, backend);

    Assert.That(disposedInside, Is.False);
  }

  [Test]
  public void Given_a_control_that_was_never_realized_When_disposed_Then_nothing_throws() {
    var control = new Tracked();

    Assert.DoesNotThrow(control.Dispose);
    Assert.That(control.IsDisposed, Is.True);
  }
}
