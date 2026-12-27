using System.Collections;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// WinForms' protected <c>ListControl</c> members as subclasses of <see cref="ListBox"/> and <see cref="ComboBox"/> use
/// them (#765): <c>AllowSelection</c>, <c>DataManager</c>, <c>FilterItemOnProperty</c>, <c>RefreshItem</c>/<c>RefreshItems</c>
/// and <c>SetItemCore</c>/<c>SetItemsCore</c>.
/// </summary>
[TestFixture]
internal sealed class ListControlProtectedMembersTests {
  private sealed class OpenListBox : ListBox {
    public bool Selectable => this.AllowSelection;
    public CurrencyManager? Manager => this.DataManager;
    public object? Display(object? item) => this.FilterItemOnProperty(item);
    public object? Member(object? item, string? field) => this.FilterItemOnProperty(item, field);
    public void Refresh(int index) => this.RefreshItem(index);
    public void RefreshAll() => this.RefreshItems();
    public void Put(int index, object value) => this.SetItemCore(index, value);
    public void PutAll(IList items) => this.SetItemsCore(items);
  }

  private sealed class OpenCombo : ComboBox {
    public bool Selectable => this.AllowSelection;
  }

  [Test]
  public void Given_a_selection_mode_Then_selection_is_allowed_unless_it_is_none() {
    var list = new OpenListBox();
    Assert.That((list.Selectable, new OpenCombo().Selectable), Is.EqualTo((true, true)));
    list.SelectionMode = SelectionMode.None;
    Assert.That(list.Selectable, Is.False);
  }

  [Test]
  public void Given_a_binding_source_Then_the_data_manager_is_its_currency_manager() {
    var list = new OpenListBox();
    Assert.That(list.Manager, Is.Null);
    var source = new BindingSource(new List<string> { "a", "b" }, null);
    list.DataSource = source;
    Assert.That(list.Manager, Is.SameAs(source.CurrencyManager));
    list.DataSource = new List<string> { "c" };
    Assert.That(list.Manager, Is.Null, "a plain list has no currency manager of its own");
  }

  [Test]
  public void Given_bindable_items_Then_filtering_reads_the_named_member_or_keeps_the_item() {
    var person = new BindablePerson { Name = "Ada", Id = 7 };
    var list = new OpenListBox();
    Assert.Multiple(() => {
      Assert.That(list.Display(person), Is.SameAs(person), "no display member: the item itself");
      Assert.That(list.Member(person, "Id"), Is.EqualTo(7));
      Assert.That(list.Member(person, "People.Name"), Is.EqualTo("Ada"));
      Assert.That(list.Member(person, "Missing"), Is.SameAs(person));
      Assert.That(list.Member(person, ""), Is.SameAs(person));
      Assert.That(list.Member(null, "Id"), Is.Null);
    });

    list.DisplayMember = "Name";
    Assert.That(list.Display(person), Is.EqualTo("Ada"));
  }

  [Test]
  public void Given_items_When_refreshed_or_replaced_Then_the_list_follows_and_keeps_the_selection() {
    var list = new OpenListBox();
    list.Items.AddRange(["a", "b", "c"]);
    list.SelectedIndex = 1;
    var changes = new List<ListChangeType>();
    list.Items.ListChanged += (_, e) => changes.Add(e.ChangeType);
    list.Refresh(1);
    list.RefreshAll();
    Assert.Multiple(() => {
      Assert.That(changes, Is.EqualTo(Enumerable.Repeat(ListChangeType.Replaced, 4)));
      Assert.That(list.SelectedIndex, Is.EqualTo(1));
      Assert.That(() => list.Refresh(3), Throws.InstanceOf<ArgumentOutOfRangeException>());
    });

    list.Put(0, "z");
    list.PutAll(new ArrayList { "x", "y" });
    Assert.That(list.Items, Is.EqualTo(new object?[] { "x", "y" }));
  }
}
