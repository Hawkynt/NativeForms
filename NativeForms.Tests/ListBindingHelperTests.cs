using System.Collections;
using System.ComponentModel;
using System.Data;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #716: the list metadata Windows Forms describes through <c>PropertyDescriptor</c>s —
/// <see cref="ListBindingHelper"/>, <see cref="BindingManagerBase.GetItemProperties()"/>, a binding source's item
/// properties, sorting by descriptor and its related currencies — described from the items' <c>[Bindable]</c> lookup
/// or the list's own <see cref="ITypedList"/>, without reflection.
/// </summary>
[TestFixture]
internal sealed partial class ListBindingHelperTests {
  private static List<BindablePerson> People() => [
    new() { Name = "Grace", Id = 2 },
    new() { Name = "Ada", Id = 1 },
    new() { Name = "Linus", Id = 3 },
  ];

  /// <summary>A view model whose list a related currency reaches by name.</summary>
  private sealed partial class Team(string name) : IBindableItem {
    public string Name { get; } = name;

    public List<BindablePerson> Members { get; } = People();

    public Func<object?, object?>? FindMember(string memberName) => memberName switch {
      nameof(this.Members) => static o => ((Team)o!).Members,
      nameof(this.Name) => static o => ((Team)o!).Name,
      _ => null,
    };

    public IReadOnlyList<BindableMember> GetBindableMembers() => [
      BindableMember.Create<Team, string>(nameof(this.Name), static t => t.Name),
      BindableMember.Create<Team, List<BindablePerson>>(nameof(this.Members), static t => t.Members),
    ];
  }

  /// <summary>A hand-written item that lists none of its members: a name still finds them.</summary>
  private sealed partial class Bare(Team team) : IBindableItem {
    public Func<object?, object?>? FindMember(string memberName)
      => memberName == "Members" ? _ => team.Members : null;
  }

  private static DataTable Table() {
    var table = new DataTable("Customers");
    table.Columns.Add("Name", typeof(string));
    table.Columns.Add("Age", typeof(int));
    table.Rows.Add("Ada", 36);
    table.Rows.Add("Grace", 85);
    return table;
  }

  private static string[] Names(PropertyDescriptorCollection properties) {
    var names = new string[properties.Count];
    for (var i = 0; i < names.Length; ++i)
      names[i] = properties[i].Name;
    return names;
  }

  [Test]
  public void Given_AListOfBindableItems_When_ItsItemPropertiesAreRead_Then_EveryBindableMemberIsDescribed() {
    var properties = ListBindingHelper.GetListItemProperties(People());

    Assert.That(Names(properties), Is.SupersetOf(new[] { "Name", "Id", "Nickname", "Initial" }));
    var id = properties.Find("Id", ignoreCase: false)!;
    Assert.Multiple(() => {
      Assert.That(id.PropertyType, Is.EqualTo(typeof(int)));
      Assert.That(id.ComponentType, Is.EqualTo(typeof(BindablePerson)));
      Assert.That(id.IsReadOnly, Is.False);
      Assert.That(properties.Find("Initial", ignoreCase: false)!.IsReadOnly, Is.True);
    });
  }

  [Test]
  public void Given_ADescribedMember_When_ItIsReadAndWritten_Then_TheItemChanges() {
    var person = new BindablePerson { Name = "Ada" };
    var name = ListBindingHelper.GetListItemProperties(new[] { person }).Find("Name", ignoreCase: true)!;

    name.SetValue(person, "Grace");

    Assert.Multiple(() => {
      Assert.That(person.Name, Is.EqualTo("Grace"));
      Assert.That(name.GetValue(person), Is.EqualTo("Grace"));
    });
  }

  [Test]
  public void Given_ADataTable_When_ItsItemPropertiesAreRead_Then_TheColumnsAreDescribed() {
    var properties = ListBindingHelper.GetListItemProperties(Table());

    Assert.That(Names(properties), Is.EqualTo(new[] { "Name", "Age" }));
  }

  [Test]
  public void Given_AnEmptyListOrNothing_When_ItsItemPropertiesAreRead_Then_TheCollectionIsEmpty() {
    Assert.Multiple(() => {
      Assert.That(ListBindingHelper.GetListItemProperties(new List<BindablePerson>()).Count, Is.Zero);
      Assert.That(ListBindingHelper.GetListItemProperties(null).Count, Is.Zero);
    });
  }

  [Test]
  public void Given_AListAccessor_When_ItemPropertiesAreRead_Then_TheyDescribeTheListItReaches() {
    var teams = new List<Team> { new("Core") };
    var members = ListBindingHelper.GetListItemProperties(teams).Find("Members", ignoreCase: false)!;

    var properties = ListBindingHelper.GetListItemProperties(teams, [members]);

    Assert.That(Names(properties), Does.Contain("Initial"));
  }

  [Test]
  public void Given_AListSourceOrAMember_When_TheListIsAskedFor_Then_TheListItNamesIsReturned() {
    var table = Table();
    var teams = new List<Team> { new("Core"), new("Tools") };

    Assert.Multiple(() => {
      Assert.That(ListBindingHelper.GetList(table), Is.SameAs(((IListSource)table).GetList()));
      Assert.That(ListBindingHelper.GetList(teams), Is.SameAs(teams));
      Assert.That(ListBindingHelper.GetList(teams, "Members"), Is.SameAs(teams[0].Members));
      Assert.That(ListBindingHelper.GetList(teams, ""), Is.SameAs(teams));
      Assert.That(ListBindingHelper.GetList(null), Is.Null);
    });
  }

  [Test]
  public void Given_ABindingSource_When_ListBindingHelperFollowsAMember_Then_ItReadsTheCurrentItem() {
    var source = new BindingSource { DataSource = new List<Team> { new("Core"), new("Tools") } };
    source.Position = 1;

    Assert.That(ListBindingHelper.GetList(source, "Name"), Is.EqualTo("Tools"));
  }

  [Test]
  public void Given_AnItemThatListsNoMembers_When_AMemberIsNamed_Then_ItsLookupFindsIt() {
    var team = new Team("Core");

    Assert.That(ListBindingHelper.GetList(new List<Bare> { new(team) }, "Members"), Is.SameAs(team.Members));
  }

  [Test]
  public void Given_AnUnknownMember_When_TheListIsAskedFor_Then_ItThrows()
    => Assert.That(() => ListBindingHelper.GetList(new List<Team> { new("Core") }, "Nope"), Throws.ArgumentException);

  [Test]
  public void Given_Lists_When_TheirItemTypeIsAskedFor_Then_ItComesFromTheArrayTheGenericListOrTheFirstItem() {
    Assert.Multiple(() => {
      Assert.That(ListBindingHelper.GetListItemType(new BindablePerson[0]), Is.EqualTo(typeof(BindablePerson)));
      Assert.That(ListBindingHelper.GetListItemType(new List<BindablePerson>()), Is.EqualTo(typeof(BindablePerson)));
      Assert.That(ListBindingHelper.GetListItemType(new ArrayList { new Team("Core") }), Is.EqualTo(typeof(Team)));
      Assert.That(ListBindingHelper.GetListItemType(new ArrayList()), Is.EqualTo(typeof(object)));
      Assert.That(ListBindingHelper.GetListItemType(new Team("Core")), Is.EqualTo(typeof(Team)));
      Assert.That(ListBindingHelper.GetListItemType(null), Is.Null);
      Assert.That(ListBindingHelper.GetListItemType(new List<Team> { new("Core") }, "Members"), Is.EqualTo(typeof(BindablePerson)));
    });
  }

  [Test]
  public void Given_Lists_When_TheirNameIsAskedFor_Then_ItIsTheTypedListsOrTheItemTypes() {
    Assert.Multiple(() => {
      Assert.That(ListBindingHelper.GetListName(People(), null), Is.EqualTo(nameof(BindablePerson)));
      Assert.That(ListBindingHelper.GetListName(((IListSource)Table()).GetList(), null), Is.EqualTo("Customers"));
    });
  }

  [Test]
  public void Given_ACurrency_When_ItsItemPropertiesAreRead_Then_TheyDescribeItsItems() {
    var context = new BindingContext();
    var people = People();

    Assert.Multiple(() => {
      Assert.That(Names(context[people].GetItemProperties()), Does.Contain("Nickname"));
      Assert.That(Names(context[people[0]].GetItemProperties()), Does.Contain("Nickname"));
      Assert.That(context[people].GetListName(null), Is.EqualTo(nameof(BindablePerson)));
    });
  }

  [Test]
  public void Given_ABindingSource_When_ItsItemPropertiesAndNameAreRead_Then_TheyDescribeItsItems() {
    var source = new BindingSource { DataSource = People() };

    Assert.Multiple(() => {
      Assert.That(Names(source.GetItemProperties(null)), Does.Contain("Id"));
      Assert.That(source.GetListName(null), Is.EqualTo(nameof(BindablePerson)));
    });
  }

  [Test]
  public void Given_ABindingSource_When_ItIsSortedByADescriptor_Then_ItShowsThatOrderAndReportsTheSort() {
    var source = new BindingSource { DataSource = People() };
    var id = source.GetItemProperties(null).Find("Id", ignoreCase: false)!;

    source.ApplySort(id, ListSortDirection.Descending);

    Assert.Multiple(() => {
      Assert.That(((BindablePerson)source[0]!).Id, Is.EqualTo(3));
      Assert.That(source.IsSorted, Is.True);
      Assert.That(source.SortProperty, Is.SameAs(id));
      Assert.That(source.SortDirection, Is.EqualTo(ListSortDirection.Descending));
      Assert.That(source.SortDescriptions!.Count, Is.EqualTo(1));
    });

    source.RemoveSort();

    Assert.Multiple(() => {
      Assert.That(((BindablePerson)source[0]!).Id, Is.EqualTo(2));
      Assert.That(source.SortProperty, Is.Null);
      Assert.That(source.SortDescriptions!.Count, Is.Zero);
    });
  }

  [Test]
  public void Given_ABindingSource_When_ItIsSortedBySeveralDescriptions_Then_TheLaterBreakTies() {
    var people = People();
    people.Add(new() { Name = "Ada", Id = 0 });
    var source = new BindingSource { DataSource = people };
    var properties = source.GetItemProperties(null);

    source.ApplySort(new ListSortDescriptionCollection([
      new(properties.Find("Name", false), ListSortDirection.Ascending),
      new(properties.Find("Id", false), ListSortDirection.Descending),
    ]));

    Assert.That(source.Cast<BindablePerson>().Select(static p => p.Id), Is.EqualTo(new[] { 1, 0, 2, 3 }));
  }

  [Test]
  public void Given_ATextSort_When_ItsDescriptionsAreRead_Then_TheyNameItsMembers() {
    var source = new BindingSource { DataSource = People(), Sort = "Name DESC" };

    Assert.Multiple(() => {
      Assert.That(source.SortProperty?.Name, Is.EqualTo("Name"));
      Assert.That(source.SortDirection, Is.EqualTo(ListSortDirection.Descending));
    });
  }

  [Test]
  public void Given_ABindingSource_Then_ItSortsFiltersSearchesAndNotifiesItself() {
    var source = new BindingSource();

    Assert.Multiple(() => {
      Assert.That(source.SupportsSorting, Is.True);
      Assert.That(source.SupportsAdvancedSorting, Is.True);
      Assert.That(source.SupportsFiltering, Is.True);
      Assert.That(source.SupportsSearching, Is.True);
      Assert.That(source.SupportsChangeNotification, Is.True);
    });
  }

  [Test]
  public void Given_ABindingSource_When_ARelatedCurrencyIsAskedFor_Then_ItFollowsTheMemberOfTheCurrentItem() {
    var teams = new List<Team> { new("Core"), new("Tools") };
    var source = new BindingSource { DataSource = teams };
    ICurrencyManagerProvider provider = source;

    var members = provider.GetRelatedCurrencyManager("Members");

    Assert.Multiple(() => {
      Assert.That(members.List, Is.EqualTo(teams[0].Members));
      Assert.That(provider.GetRelatedCurrencyManager("Members"), Is.SameAs(members));
      Assert.That(provider.GetRelatedCurrencyManager(""), Is.SameAs(source.CurrencyManager));
      Assert.That(provider.CurrencyManager, Is.SameAs(source.CurrencyManager));
    });

    source.Position = 1;

    Assert.That(members.List, Is.EqualTo(teams[1].Members));
  }

  [Test]
  public void Given_AllowNewWasSet_When_ItIsReset_Then_TheListDecidesAgain() {
    var source = new BindingSource { DataSource = People(), AllowNew = false };

    source.ResetAllowNew();

    Assert.That(source.AllowNew, Is.True);
  }
}
