using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>#770: the index and key members of <c>Controls</c> Windows Forms code reorders and removes children with.</summary>
[TestFixture]
internal sealed class ControlCollectionMembersTests {
  private static (Form Form, Button A, Button B, Button C) Three() {
    var form = new Form();
    Button a = new() { Name = "a", Text = "a" }, b = new() { Name = "b", Text = "b" }, c = new() { Name = "c", Text = "c" };
    form.Controls.AddRange(a, b, c);
    return (form, a, b, c);
  }

  private static string[] Names(Control parent) => [.. parent.Controls.Select(static x => x.Name)];

  [Test]
  public void Owner_is_the_control_the_collection_belongs_to() {
    var panel = new Panel();

    Assert.That(panel.Controls.Owner, Is.SameAs(panel));
  }

  [Test]
  public void IndexOf_and_GetChildIndex_give_the_position_of_a_child() {
    var (form, _, b, _) = Three();
    var stranger = new Button();

    Assert.Multiple(() => {
      Assert.That(form.Controls.IndexOf(b), Is.EqualTo(1));
      Assert.That(form.Controls.IndexOf(stranger), Is.EqualTo(-1));
      Assert.That(form.Controls.GetChildIndex(b), Is.EqualTo(1));
      Assert.That(form.Controls.GetChildIndex(stranger, false), Is.EqualTo(-1));
      Assert.That(() => form.Controls.GetChildIndex(stranger), Throws.ArgumentException);
    });
  }

  [TestCase(0, new[] { "c", "a", "b" })]
  [TestCase(1, new[] { "a", "c", "b" })]
  [TestCase(2, new[] { "a", "b", "c" })]
  [TestCase(-1, new[] { "a", "b", "c" })]
  [TestCase(7, new[] { "a", "b", "c" })]
  public void SetChildIndex_moves_the_child_to_that_position(int index, string[] expected) {
    var (form, _, _, c) = Three();

    form.Controls.SetChildIndex(c, index);

    Assert.Multiple(() => {
      Assert.That(Names(form), Is.EqualTo(expected));
      Assert.That(c.Parent, Is.SameAs(form));
    });
  }

  [Test]
  public void SetChildIndex_of_a_stranger_throws_and_changes_nothing() {
    var (form, _, _, _) = Three();

    Assert.Multiple(() => {
      Assert.That(() => form.Controls.SetChildIndex(new Button(), 0), Throws.ArgumentException);
      Assert.That(Names(form), Is.EqualTo(new[] { "a", "b", "c" }));
    });
  }

  [Test]
  public void SetChildIndex_changes_the_docking_order() {
    var form = new Form { ClientSize = new(200, 200) };
    var top = new Panel { Dock = DockStyle.Top, Height = 20 };
    var bar = new Panel { Dock = DockStyle.Top, Height = 30 };
    form.Controls.AddRange(top, bar);

    // The last child docks first: before the move, bar is at the edge.
    var before = (top.Top, bar.Top);
    form.Controls.SetChildIndex(top, 1);

    Assert.Multiple(() => {
      Assert.That(before, Is.EqualTo((30, 0)));
      Assert.That(top.Top, Is.EqualTo(0));
      Assert.That(bar.Top, Is.EqualTo(20));
    });
  }

  [Test]
  public void SetChildIndex_restacks_the_native_children_in_the_new_order() {
    var backend = new HeadlessBackend();
    var (form, a, _, _) = Three();
    form.RealizeWindow(backend);
    var window = (HeadlessWindowPeer)form.WindowPeer!;

    form.Controls.SetChildIndex(a, 2);

    Assert.Multiple(() => {
      Assert.That(Names(form), Is.EqualTo(new[] { "b", "c", "a" }));
      Assert.That(window.Children.Select(static p => ((HeadlessPeer)p).Text), Is.EqualTo(new[] { "b", "c", "a" }));
      Assert.That(form.Controls.All(static x => x.IsHandleCreated), Is.True);
    });
  }

  [Test]
  public void RemoveAt_removes_the_child_at_that_position() {
    var (form, _, b, _) = Three();

    form.Controls.RemoveAt(1);

    Assert.Multiple(() => {
      Assert.That(Names(form), Is.EqualTo(new[] { "a", "c" }));
      Assert.That(b.Parent, Is.Null);
      Assert.That(() => form.Controls.RemoveAt(5), Throws.InstanceOf<ArgumentOutOfRangeException>());
    });
  }

  [Test]
  public void The_key_members_find_a_child_by_name_ignoring_case() {
    var (form, _, b, _) = Three();

    Assert.Multiple(() => {
      Assert.That(form.Controls.IndexOfKey("B"), Is.EqualTo(1));
      Assert.That(form.Controls.IndexOfKey("missing"), Is.EqualTo(-1));
      Assert.That(form.Controls.IndexOfKey(null), Is.EqualTo(-1));
      Assert.That(form.Controls.IndexOfKey(""), Is.EqualTo(-1));
      Assert.That(form.Controls.ContainsKey("c"), Is.True);
      Assert.That(form.Controls.ContainsKey("d"), Is.False);
      Assert.That(form.Controls["B"], Is.SameAs(b));
      Assert.That(form.Controls["missing"], Is.Null);
    });

    form.Controls.RemoveByKey("b");
    form.Controls.RemoveByKey("missing");

    Assert.Multiple(() => {
      Assert.That(Names(form), Is.EqualTo(new[] { "a", "c" }));
      Assert.That(b.Parent, Is.Null);
    });
  }
}
