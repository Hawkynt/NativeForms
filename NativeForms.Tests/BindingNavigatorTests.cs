using Hawkynt.NativeForms.ComponentModel;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>#348: <see cref="BindingNavigator"/>, the tool strip that pages through a <see cref="BindingSource"/>.</summary>
[TestFixture]
internal sealed class BindingNavigatorTests {
  private static BindingSource Source() => new() {
    DataSource = new List<BindablePerson> { new() { Name = "Ada" }, new() { Name = "Grace" }, new() { Name = "Linus" } },
  };

  private static string TextOf(ToolStripItem? item) => item is ToolStripTextBox box ? box.Text : item?.Text ?? string.Empty;

  [Test]
  public void The_position_box_reads_two_of_three_and_next_moves_to_the_third() {
    var source = Source();
    var navigator = new BindingNavigator(source);
    source.Position = 1;

    var before = (TextOf(navigator.PositionItem), TextOf(navigator.CountItem));
    navigator.MoveNextItem!.PerformClick();

    Assert.Multiple(() => {
      Assert.That(before, Is.EqualTo(("2", "of 3")));
      Assert.That(source.Position, Is.EqualTo(2));
      Assert.That(TextOf(navigator.PositionItem), Is.EqualTo("3"));
    });
  }

  [Test]
  public void The_standard_items_are_added_and_wired() {
    var navigator = new BindingNavigator(true);

    Assert.Multiple(() => {
      Assert.That(navigator.Items, Has.Count.EqualTo(11), "eight items and three separators");
      Assert.That(navigator.PositionItem, Is.InstanceOf<ToolStripTextBox>());
      Assert.That(new[] { navigator.MoveFirstItem, navigator.MovePreviousItem, navigator.MoveNextItem, navigator.MoveLastItem, navigator.AddNewItem, navigator.DeleteItem, navigator.CountItem },
        Has.All.Not.Null);
    });
  }

  [Test]
  public void A_parameterless_navigator_has_no_items_as_in_Windows_Forms()
      => Assert.That(new BindingNavigator().Items, Is.Empty);

  [Test]
  public void The_move_items_are_enabled_only_where_they_can_move() {
    var source = Source();
    var navigator = new BindingNavigator(source);

    var atFirst = (navigator.MoveFirstItem!.Enabled, navigator.MovePreviousItem!.Enabled, navigator.MoveNextItem!.Enabled, navigator.MoveLastItem!.Enabled);
    source.MoveLast();
    var atLast = (navigator.MoveFirstItem.Enabled, navigator.MovePreviousItem.Enabled, navigator.MoveNextItem.Enabled, navigator.MoveLastItem.Enabled);

    Assert.Multiple(() => {
      Assert.That(atFirst, Is.EqualTo((false, false, true, true)));
      Assert.That(atLast, Is.EqualTo((true, true, false, false)));
    });
  }

  [Test]
  public void Delete_removes_the_current_record_and_the_count_follows() {
    var source = Source();
    var navigator = new BindingNavigator(source);

    navigator.DeleteItem!.PerformClick();

    Assert.Multiple(() => {
      Assert.That(source.Count, Is.EqualTo(2));
      Assert.That(TextOf(navigator.CountItem), Is.EqualTo("of 2"));
    });
  }

  [Test]
  public void Add_adds_a_record_and_moves_to_it() {
    var source = Source();
    source.NewItemFactory = static () => new BindablePerson { Name = "New" };
    var navigator = new BindingNavigator(source);

    navigator.AddNewItem!.PerformClick();

    Assert.Multiple(() => {
      Assert.That(source.Count, Is.EqualTo(4));
      Assert.That(TextOf(navigator.PositionItem), Is.EqualTo("4"));
    });
  }

  [Test]
  public void An_empty_source_disables_delete_and_the_position_box() {
    var navigator = new BindingNavigator(new BindingSource());

    Assert.Multiple(() => {
      Assert.That(navigator.DeleteItem!.Enabled, Is.False);
      Assert.That(navigator.PositionItem!.Enabled, Is.False);
      Assert.That(TextOf(navigator.CountItem), Is.EqualTo("of 0"));
    });
  }

  [Test]
  public void A_typed_position_moves_there_on_Enter() {
    var source = Source();
    var navigator = new BindingNavigator(source) { Bounds = new(0, 0, 400, 25) };
    var backend = new HeadlessBackend();
    var form = new Form { Bounds = new(0, 0, 640, 480) };
    form.Controls.Add(navigator);
    Application.Run(form, backend);
    var box = (ToolStripTextBox)navigator.PositionItem!;
    box.Text = "3";

    backend.Created.OfType<HeadlessTextBoxPeer>().Single().SimulateKeyDown(Keys.Enter);

    Assert.That(source.Position, Is.EqualTo(2));
  }

  [Test]
  public void A_custom_count_format_is_used() {
    var navigator = new BindingNavigator(Source()) { CountItemFormat = "/ {0}" };

    Assert.That(TextOf(navigator.CountItem), Is.EqualTo("/ 3"));
  }

  [Test]
  public void Designer_written_items_are_wired_through_the_properties() {
    var source = Source();
    var next = new ToolStripButton("next");
    var count = new ToolStripLabel();
    var navigator = new BindingNavigator((IContainer?)null) { MoveNextItem = next, CountItem = count, BindingSource = source, CountItemFormat = "of {0}" };
    navigator.Items.AddRange(next, count);

    next.PerformClick();

    Assert.Multiple(() => {
      Assert.That(source.Position, Is.EqualTo(1));
      Assert.That(count.Text, Is.EqualTo("of 3"));
    });
  }

  [Test]
  public void RefreshItems_is_raised_when_the_source_moves() {
    var source = Source();
    var navigator = new BindingNavigator(source);
    var raised = 0;
    navigator.RefreshItems += (_, _) => ++raised;

    source.MoveNext();

    Assert.That(raised, Is.GreaterThan(0));
  }
}
