using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.ComponentModel;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>What custom controls and components take from <c>System.ComponentModel.Component</c> (#1030): the
/// <c>Events</c> list, <c>DesignMode</c>, and the constructors that join a container.</summary>
[TestFixture]
internal sealed class ComponentMembersTests {
  private static readonly object _pinned = new();

  private sealed class Pane : Panel {
    public int Repaints;

    public event EventHandler Pinned {
      add => this.Events.AddHandler(_pinned, value);
      remove => this.Events.RemoveHandler(_pinned, value);
    }

    public bool Designing => this.DesignMode;

    public void Pin() => (this.Events[_pinned] as EventHandler)?.Invoke(this, EventArgs.Empty);

    public override void Invalidate() {
      ++this.Repaints;
      base.Invalidate();
    }
  }

  private sealed class Watch : Component {
    public event EventHandler Pinned {
      add => this.Events.AddHandler(_pinned, value);
      remove => this.Events.RemoveHandler(_pinned, value);
    }

    public bool Designing => this.DesignMode;

    public void Pin() => (this.Events[_pinned] as EventHandler)?.Invoke(this, EventArgs.Empty);
  }

  [Test]
  public void Given_AControlsOwnEventInEvents_Then_ItIsRaised_AndDisposingDropsItsHandlers() {
    var pane = new Pane();
    var raised = 0;
    pane.Pinned += (_, _) => ++raised;
    var duringDisposed = 0;
    pane.Disposed += (_, _) => { pane.Pin(); duringDisposed = raised; };

    pane.Pin();
    pane.Dispose();
    pane.Pin();

    Assert.That((raised, duringDisposed, pane.Designing), Is.EqualTo((2, 2, false)));
  }

  [Test]
  public void Given_AComponentsOwnEventInEvents_Then_ItIsRaised_AndDisposingDropsItsHandlers() {
    var watch = new Watch();
    var raised = 0;
    EventHandler handler = (_, _) => ++raised;
    watch.Pinned += handler;
    watch.Pin();
    watch.Pinned -= handler;
    watch.Pin();
    watch.Pinned += handler;

    watch.Dispose();
    watch.Pin();

    Assert.That((raised, watch.Designing), Is.EqualTo((1, false)));
  }

  [Test]
  public void Given_AContainer_When_AComponentIsCreatedWithIt_Then_TheContainerOwnsAndDisposesIt() {
    var container = new Container();
    Component[] made = [new ToolTip(container), new Timer(container), new NotifyIcon(container), new ErrorProvider(container), new ContextMenuStrip(container)];
    Assert.That(container.Components, Is.EqualTo(made));
    var disposed = 0;
    foreach (var component in made)
      component.Disposed += (_, _) => ++disposed;

    container.Dispose();

    Assert.That(disposed, Is.EqualTo(made.Length));
    Assert.Throws<ArgumentNullException>(() => _ = new ToolTip((IContainer)null!));
  }

  [Test]
  public void Given_ChildrenToo_When_Invalidated_Then_EveryControlInsideRepaints_AndWithoutThemOnlyTheControl() {
    var outer = new Pane();
    var inner = new Pane();
    outer.Controls.Add(inner);
    (outer.Repaints, inner.Repaints) = (0, 0);

    outer.Invalidate(false);
    Assert.That((outer.Repaints, inner.Repaints), Is.EqualTo((1, 0)));

    outer.Invalidate(true);
    Assert.That((outer.Repaints, inner.Repaints), Is.EqualTo((2, 1)));
  }

  [Test]
  public void Given_PaintArgumentsWithMoreInThem_Then_AControlLibraryCanDeriveThem() {
    var g = new RecordingGraphics();
    var e = new LineArgs(3, g, new Rectangle(1, 2, 3, 4));
    Assert.That((e.Line, e.Graphics, e.ClipRectangle), Is.EqualTo((3, (Drawing.IGraphics)g, new Rectangle(1, 2, 3, 4))));
  }

  private sealed class LineArgs(int line, Drawing.IGraphics g, Rectangle clip) : PaintEventArgs(g, clip) {
    public int Line { get; } = line;
  }
}
