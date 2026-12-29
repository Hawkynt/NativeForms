using System.Drawing;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #1165: with <see cref="ContainerChildOrder.WindowsForms"/> the first child is on top, a filling child docks at its turn
/// and lies under the children before it, and <see cref="Control.BringToFront"/> makes a child the first one.
/// </summary>
[TestFixture]
public sealed class ContainerChildOrderTests {
  private HeadlessBackend _backend = null!;
  private Form _form = null!;

  [SetUp]
  public void Open() {
    _backend = new();
    _form = new() { ClientSize = new(200, 100), ChildOrder = ContainerChildOrder.WindowsForms };
  }

  private static Button Child(string name, DockStyle dock = DockStyle.None) => new() { Name = name, Text = name, Dock = dock, Bounds = new(10, 10, 80, 20) };

  /// <summary>The names in the collection's order, then the native children from the bottom to the top.</summary>
  private (string Collection, string Native) Order() => (
    string.Concat(_form.Controls.Select(static c => c.Name)),
    string.Concat(((HeadlessWindowPeer)_form.WindowPeer!).Children.Select(static p => ((HeadlessPeer)p).Text)));

  [Test]
  public void Given_AFillAfterADockedChild_When_LaidOut_Then_ItTakesTheWholeAreaUnderIt() {
    var (top, fill) = (Child("t", DockStyle.Top), Child("f", DockStyle.Fill));
    _form.Controls.AddRange(top, fill);
    _form.RealizeWindow(_backend);

    Assert.Multiple(() => {
      Assert.That((top.Bounds, fill.Bounds), Is.EqualTo((new Rectangle(0, 0, 200, 20), new Rectangle(0, 0, 200, 100))));
      Assert.That(this.Order(), Is.EqualTo(("tf", "ft")));
      Assert.That(_form.GetChildAtPoint(new(5, 5)), Is.SameAs(top));
    });
  }

  [Test]
  public void Given_AFillAfterADockedChild_When_ItIsBroughtToFront_Then_ItTakesTheRest([Values] bool shown) {
    var (top, fill) = (Child("t", DockStyle.Top), Child("f", DockStyle.Fill));
    _form.Controls.AddRange(top, fill);
    if (shown)
      _form.RealizeWindow(_backend);
    fill.BringToFront();
    if (!shown)
      _form.RealizeWindow(_backend);

    Assert.That((fill.Bounds, this.Order()), Is.EqualTo((new Rectangle(0, 20, 200, 80), ("ft", "tf"))));
  }

  [Test]
  public void Given_AShownContainer_When_ChildrenMove_Then_TheNativeOnesFollow() {
    var (a, b, c) = (Child("a"), Child("b"), Child("c"));
    _form.Controls.AddRange(a, b);
    _form.RealizeWindow(_backend);
    var orders = new List<(string, string)>();
    void Then(Action action) { action(); orders.Add(this.Order()); }

    Then(() => _form.Controls.Add(c));
    Then(() => c.BringToFront());
    Then(() => c.SendToBack());
    Then(() => _form.Controls.SetChildIndex(a, 1));
    Then(() => _form.Controls.SetChildIndex(a, 0));
    Then(() => _form.Controls.Add(a));
    Then(() => _form.ChildOrder = ContainerChildOrder.LastOnTop);

    Assert.That(orders, Is.EqualTo(new[] { ("abc", "cba"), ("cab", "bac"), ("abc", "cba"), ("bac", "cab"), ("abc", "cba"), ("bca", "acb"), ("bca", "bca") }));
  }

  [Test]
  public void Given_ChildrenThatDoNotOverlap_When_OneIsAdded_Then_TheOthersKeepTheirPeers() {
    var (a, b) = (Child("a", DockStyle.Top), Child("b", DockStyle.Top));
    _form.Controls.Add(a);
    _form.RealizeWindow(_backend);
    var before = _backend.Created.Count;

    _form.Controls.Add(b);

    Assert.That((_backend.Created.Count - before, a.Top, b.Top), Is.EqualTo((1, 20, 0)));
  }

  [Test]
  public void Given_NoOptIn_Then_TheLastChildIsOnTopAndAFillTakesTheRest() {
    var panel = new Panel { Size = new(200, 100) };
    var (top, fill) = (Child("t", DockStyle.Top), Child("f", DockStyle.Fill));
    panel.Controls.AddRange(top, fill);

    Assert.That((panel.ChildOrder, new GroupBox().ChildOrder, new Form().ChildOrder, fill.Bounds),
      Is.EqualTo((ContainerChildOrder.LastOnTop, ContainerChildOrder.LastOnTop, ContainerChildOrder.LastOnTop, new Rectangle(0, 20, 200, 80))));
  }
}
