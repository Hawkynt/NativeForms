using System.ComponentModel;
using Hawkynt.NativeForms.ComponentModel;
using ListChangedEventArgs = Hawkynt.NativeForms.ComponentModel.ListChangedEventArgs;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #348: <see cref="BindingSource"/>, a current-item view over a list — position and navigation, editing
/// through the source, sort and filter, master-detail and the change events — usable as a <c>Bind</c> source
/// without reflection.
/// </summary>
[TestFixture]
internal sealed partial class BindingSourceTests {
  private static List<BindablePerson> People() => [
    new() { Name = "Ada", Id = 1 },
    new() { Name = "Grace", Id = 2 },
    new() { Name = "Linus", Id = 3 },
  ];

  /// <summary>A view model whose list a source reaches through <see cref="BindingSource.DataMember"/>.</summary>
  private sealed partial class Team : IBindableItem {
    public List<BindablePerson> Members { get; } = People();

    public Func<object?, object?>? FindMember(string memberName)
      => memberName == nameof(this.Members) ? static o => ((Team)o!).Members : null;
  }

  /// <summary>An item that reports its own edits.</summary>
  private sealed class Editable : ObservableObject {
    public string Name {
      get => field;
      set => this.SetProperty(ref field, value);
    } = string.Empty;
  }

  // --- Acceptance -------------------------------------------------------------------------------

  [Test]
  public void A_text_box_bound_to_Current_follows_MoveNext() {
    var source = new BindingSource { DataSource = People() };
    var box = new TextBox();
    box.Bind(source, nameof(source.Current), static s => (s.Current as BindablePerson)?.Name ?? string.Empty, text => box.Text = text);

    source.MoveNext();

    Assert.That(box.Text, Is.EqualTo("Grace"));
  }

  // --- Currency ---------------------------------------------------------------------------------

  [Test]
  public void A_bound_source_starts_at_its_first_item() {
    var source = new BindingSource { DataSource = People() };

    Assert.Multiple(() => {
      Assert.That(source.Count, Is.EqualTo(3));
      Assert.That(source.Position, Is.Zero);
      Assert.That((source.Current as BindablePerson)?.Name, Is.EqualTo("Ada"));
    });
  }

  [Test]
  public void An_empty_source_has_no_current_item() {
    var source = new BindingSource();

    Assert.Multiple(() => {
      Assert.That(source.Position, Is.EqualTo(-1));
      Assert.That(source.Current, Is.Null);
    });
  }

  [Test]
  public void The_move_methods_walk_the_items_and_stop_at_the_ends() {
    var source = new BindingSource { DataSource = People() };
    var positions = new List<int>();
    source.PositionChanged += (_, _) => positions.Add(source.Position);

    source.MoveLast();
    source.MoveNext();
    source.MovePrevious();
    source.MoveFirst();
    source.MovePrevious();

    Assert.That(positions, Is.EqualTo(new[] { 2, 1, 0 }));
  }

  [Test]
  public void Position_clamps_to_the_items() {
    var source = new BindingSource { DataSource = People(), Position = 99 };

    Assert.That(source.Position, Is.EqualTo(2));
  }

  [Test]
  public void Moving_raises_CurrentChanged_and_CurrentItemChanged() {
    var source = new BindingSource { DataSource = People() };
    var log = new List<string>();
    source.CurrentChanged += (_, _) => log.Add("current");
    source.CurrentItemChanged += (_, _) => log.Add("item");
    source.PositionChanged += (_, _) => log.Add("position");

    source.MoveNext();

    Assert.That(log, Is.EqualTo(new[] { "position", "current", "item" }));
  }

  [Test]
  public void An_edit_of_the_current_item_raises_CurrentItemChanged_and_Current() {
    var item = new Editable { Name = "a" };
    var source = new BindingSource { DataSource = new List<Editable> { item } };
    var log = new List<string>();
    source.CurrentItemChanged += (_, _) => log.Add("item");
    source.PropertyChanged += (_, e) => log.Add(e.PropertyName!);

    item.Name = "b";

    Assert.That(log, Is.EqualTo(new[] { "item", "Current" }));
  }

  // --- Data sources -----------------------------------------------------------------------------

  [Test]
  public void A_type_says_what_the_items_will_be_but_brings_none() {
    var source = new BindingSource { DataSource = typeof(BindablePerson) };

    Assert.Multiple(() => {
      Assert.That(source.Count, Is.Zero);
      Assert.That(source.AllowNew, Is.True);
    });
  }

  [Test]
  public void A_single_object_is_a_list_of_one() {
    var person = new BindablePerson { Name = "Ada" };
    var source = new BindingSource { DataSource = person };

    Assert.That(source.Current, Is.SameAs(person));
  }

  [Test]
  public void A_sequence_is_copied_into_a_list_of_the_sources_own() {
    var source = new BindingSource { DataSource = Enumerable.Range(1, 3) };

    Assert.That(source.Cast<object>(), Is.EqualTo(new object[] { 1, 2, 3 }));
  }

  [Test]
  public void A_data_member_picks_a_list_of_the_data_source() {
    var source = new BindingSource(new Team(), nameof(Team.Members));

    Assert.That(source.Count, Is.EqualTo(3));
  }

  [Test]
  public void An_unknown_data_member_raises_DataError_and_leaves_the_source_empty() {
    var source = new BindingSource();
    Exception? error = null;
    source.DataError += (_, e) => error = e.Exception;

    source.DataSource = new Team();
    source.DataMember = "Nope";

    Assert.Multiple(() => {
      Assert.That(error, Is.InstanceOf<ArgumentException>());
      Assert.That(source.Count, Is.Zero);
    });
  }

  [Test]
  public void A_detail_source_follows_the_masters_current_item() {
    var teams = new List<Team> { new(), new() };
    teams[1].Members.RemoveAt(0);
    var master = new BindingSource { DataSource = teams };
    var detail = new BindingSource(master, nameof(Team.Members));

    master.MoveNext();

    Assert.Multiple(() => {
      Assert.That(detail.Count, Is.EqualTo(2));
      Assert.That((detail.Current as BindablePerson)?.Name, Is.EqualTo("Grace"));
    });
  }

  [Test]
  public void Changing_the_data_source_raises_DataSourceChanged_and_a_reset() {
    var source = new BindingSource();
    var log = new List<string>();
    source.DataSourceChanged += (_, _) => log.Add("source");
    source.ListChanged += (_, e) => log.Add(e.ChangeType.ToString());

    source.DataSource = People();

    Assert.That(log, Is.EqualTo(new[] { "Reset", "source" }));
  }

  // --- Editing ----------------------------------------------------------------------------------

  [Test]
  public void Add_on_a_plain_list_is_reported() {
    var people = People();
    var source = new BindingSource { DataSource = people };
    var changes = new List<(ListChangeType, int)>();
    source.ListChanged += (_, e) => changes.Add((e.ChangeType, e.Index));

    source.Add(new BindablePerson { Name = "Barbara" });

    Assert.Multiple(() => {
      Assert.That(people, Has.Count.EqualTo(4), "added to the data source itself");
      Assert.That(changes, Is.EqualTo(new[] { (ListChangeType.Added, 3) }));
    });
  }

  [Test]
  public void An_observable_list_is_followed() {
    var people = new ObservableList<BindablePerson>(People());
    var source = new BindingSource { DataSource = people };
    var changes = new List<ListChangeType>();
    source.ListChanged += (_, e) => changes.Add(e.ChangeType);

    people.Insert(0, new() { Name = "Barbara" });

    Assert.Multiple(() => {
      Assert.That(changes, Is.EqualTo(new[] { ListChangeType.Added }));
      Assert.That(source.Position, Is.EqualTo(1), "the current item stays current");
      Assert.That((source.Current as BindablePerson)?.Name, Is.EqualTo("Ada"));
    });
  }

  [Test]
  public void AddNew_takes_the_item_from_AddingNew_and_makes_it_current() {
    var source = new BindingSource { DataSource = People() };
    var made = new BindablePerson { Name = "New" };
    source.AddingNew += (_, e) => e.NewObject = made;

    var added = source.AddNew();

    Assert.Multiple(() => {
      Assert.That(added, Is.SameAs(made));
      Assert.That(source.Current, Is.SameAs(made));
      Assert.That(source.Position, Is.EqualTo(3));
    });
  }

  [Test]
  public void AddNew_falls_back_on_the_factory() {
    var source = new BindingSource { DataSource = typeof(BindablePerson), NewItemFactory = static () => new BindablePerson() };

    Assert.That(source.AddNew(), Is.InstanceOf<BindablePerson>());
  }

  [Test]
  public void AddNew_without_a_maker_says_so()
      => Assert.That(() => new BindingSource { DataSource = People() }.AddNew(), Throws.InvalidOperationException);

  [Test]
  public void CancelEdit_takes_a_new_item_out_again_and_EndEdit_keeps_it() {
    var source = new BindingSource { DataSource = People(), NewItemFactory = static () => new BindablePerson() };

    source.AddNew();
    source.CancelEdit();
    var afterCancel = source.Count;
    source.AddNew();
    source.EndEdit();
    source.CancelEdit();

    Assert.Multiple(() => {
      Assert.That(afterCancel, Is.EqualTo(3));
      Assert.That(source.Count, Is.EqualTo(4));
    });
  }

  [Test]
  public void RemoveCurrent_removes_the_current_item_and_the_next_one_takes_over() {
    var source = new BindingSource { DataSource = People() };
    source.Position = 1;

    source.RemoveCurrent();

    Assert.Multiple(() => {
      Assert.That(source.Count, Is.EqualTo(2));
      Assert.That((source.Current as BindablePerson)?.Name, Is.EqualTo("Linus"));
    });
  }

  [Test]
  public void RemoveCurrent_on_an_empty_source_throws()
      => Assert.That(() => new BindingSource().RemoveCurrent(), Throws.InvalidOperationException);

  [Test]
  public void AllowNew_is_off_for_a_fixed_size_list()
      => Assert.That(new BindingSource { DataSource = new[] { 1, 2 } }.AllowNew, Is.False);

  [Test]
  public void Find_resolves_the_member_by_name() {
    var source = new BindingSource { DataSource = People() };

    Assert.Multiple(() => {
      Assert.That(source.Find(nameof(BindablePerson.Id), 3), Is.EqualTo(2));
      Assert.That(source.Find(static p => p is BindablePerson { Name: "Grace" }), Is.EqualTo(1));
      Assert.That(source.Find("Id", 42), Is.EqualTo(-1));
    });
  }

  // --- Sort and filter --------------------------------------------------------------------------

  [Test]
  public void Sort_orders_the_view_by_named_members() {
    var people = People();
    people.Add(new() { Name = "Ada", Id = 0 });
    var source = new BindingSource { DataSource = people, Sort = "Name DESC, Id" };

    Assert.That(source.Cast<BindablePerson>().Select(p => (p.Name, p.Id)), Is.EqualTo(new[] { ("Linus", 3), ("Grace", 2), ("Ada", 0), ("Ada", 1) }));
  }

  [Test]
  public void A_sort_comparison_wins_over_the_sort_string() {
    var source = new BindingSource {
      DataSource = People(),
      Sort = "Name",
      SortComparison = static (a, b) => ((BindablePerson)b!).Id.CompareTo(((BindablePerson)a!).Id),
    };

    Assert.That(source.Cast<BindablePerson>().Select(p => p.Id), Is.EqualTo(new[] { 3, 2, 1 }));
  }

  [Test]
  public void A_bad_sort_string_is_refused()
      => Assert.That(() => new BindingSource { Sort = "Name SIDEWAYS" }, Throws.ArgumentException);

  [TestCase("Id > 1", new[] { "Grace", "Linus" })]
  [TestCase("Id >= 2 AND Name <> 'linus'", new[] { "Grace" })]
  [TestCase("Name = 'ada' OR Id = 3", new[] { "Ada", "Linus" })]
  [TestCase("NOT (Id = 2)", new[] { "Ada", "Linus" })]
  [TestCase("Name LIKE 'g*'", new[] { "Grace" })]
  [TestCase("Name LIKE '%u%'", new[] { "Linus" })]
  [TestCase("Id IN (1, 3)", new[] { "Ada", "Linus" })]
  [TestCase("Nickname IS NULL", new[] { "Grace", "Linus" })]
  [TestCase("Nickname IS NOT NULL", new[] { "Ada" })]
  [TestCase("[Name] NOT LIKE 'A*'", new[] { "Grace", "Linus" })]
  public void Filter_shows_the_items_the_expression_accepts(string filter, string[] expected) {
    var people = People();
    people[0].Nickname = "A";
    var source = new BindingSource { DataSource = people, Filter = filter };

    Assert.That(source.Cast<BindablePerson>().Select(p => p.Name), Is.EqualTo(expected));
  }

  [TestCase("Id >", TestName = "a comparison without its right side")]
  [TestCase("Name = 'open", TestName = "an unclosed string")]
  [TestCase("(Id = 1", TestName = "an unclosed parenthesis")]
  [TestCase("Id = 1 Name", TestName = "trailing text")]
  public void A_bad_filter_is_refused(string filter)
      => Assert.That(() => new BindingSource { Filter = filter }, Throws.ArgumentException);

  [Test]
  public void A_filter_predicate_and_the_filter_string_both_apply() {
    var source = new BindingSource { DataSource = People(), Filter = "Id > 1", FilterPredicate = static p => p is BindablePerson { Name: not "Linus" } };

    Assert.That(source.Cast<BindablePerson>().Select(p => p.Name), Is.EqualTo(new[] { "Grace" }));

    source.RemoveFilter();

    Assert.That(source.Count, Is.EqualTo(3));
  }

  [Test]
  public void The_current_item_stays_current_through_a_sort() {
    var source = new BindingSource { DataSource = People() };
    source.Position = 0;

    source.Sort = "Id DESC";

    Assert.Multiple(() => {
      Assert.That((source.Current as BindablePerson)?.Name, Is.EqualTo("Ada"));
      Assert.That(source.Position, Is.EqualTo(2));
    });
  }

  [Test]
  public void An_item_added_to_a_sorted_source_lands_in_order() {
    var source = new BindingSource { DataSource = People(), Sort = "Name" };

    source.Add(new BindablePerson { Name = "Barbara", Id = 4 });

    Assert.That(source.Cast<BindablePerson>().Select(p => p.Name), Is.EqualTo(new[] { "Ada", "Barbara", "Grace", "Linus" }));
  }

  [Test]
  public void A_member_the_items_do_not_have_is_reported_once() {
    var source = new BindingSource { DataSource = new List<Team> { new(), new() } };
    var errors = 0;
    source.DataError += (_, _) => ++errors;

    source.Sort = "Missing";

    Assert.That(errors, Is.EqualTo(1));
  }

  // --- Notifications ----------------------------------------------------------------------------

  [Test]
  public void SuspendBinding_holds_notifications_back_until_ResumeBinding() {
    var source = new BindingSource { DataSource = People() };
    var changes = new List<ListChangeType>();
    source.ListChanged += (_, e) => changes.Add(e.ChangeType);

    source.SuspendBinding();
    source.Add(new BindablePerson());
    source.Add(new BindablePerson());
    var whileSuspended = changes.Count;
    source.ResumeBinding();

    Assert.Multiple(() => {
      Assert.That(whileSuspended, Is.Zero);
      Assert.That(changes, Is.EqualTo(new[] { ListChangeType.Reset }));
    });
  }

  [Test]
  public void RaiseListChangedEvents_off_keeps_ListChanged_quiet() {
    var source = new BindingSource { DataSource = People(), RaiseListChangedEvents = false };
    var raised = 0;
    source.ListChanged += (_, _) => ++raised;

    source.Add(new BindablePerson());

    Assert.That(raised, Is.Zero);
  }

  [Test]
  public void ResetCurrentItem_reports_the_current_item_as_replaced() {
    var source = new BindingSource { DataSource = People() };
    source.MoveNext();
    ListChangedEventArgs? change = null;
    source.ListChanged += (_, e) => change = e;

    source.ResetCurrentItem();

    Assert.That((change?.ChangeType, change?.Index), Is.EqualTo((ListChangeType.Replaced, 1)));
  }

  [Test]
  public void A_container_owns_the_source() {
    using var container = new Hawkynt.NativeForms.ComponentModel.Container();
    var source = new BindingSource(container);

    Assert.That(container.Components, Does.Contain(source));
  }
}
