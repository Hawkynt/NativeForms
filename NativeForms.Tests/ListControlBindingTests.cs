using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using Hawkynt.NativeForms.ComponentModel;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// PRD §6 and #445: the data binding of Windows Forms' <c>ListControl</c> — <see cref="ListControl.DataSource"/>,
/// <see cref="ListControl.DisplayMember"/>, <see cref="ListControl.ValueMember"/>,
/// <see cref="ListControl.SelectedValue"/> and formatting — on every list control, without reflection: a
/// member name resolves through the item's generated <see cref="IBindableItem"/> lookup, and the typed
/// <c>SetDisplayMember</c> needs none at all.
/// </summary>
[TestFixture]
internal sealed class ListControlBindingTests {
  private static BindablePerson[] People() => [
    new() { Name = "Ada", Id = 1 },
    new() { Name = "Grace", Id = 2 },
    new() { Name = "Linus", Id = 3 },
  ];

  /// <summary>An item type with no generated lookup.</summary>
  private sealed record Plain(string Name) {
    public override string ToString() => "plain " + this.Name;
  }

  private static IEnumerable<TestCaseData> Lists() {
    yield return new TestCaseData(new Func<ListControl>(static () => new ComboBox())).SetName("{m}(ComboBox)");
    yield return new TestCaseData(new Func<ListControl>(static () => new ListBox())).SetName("{m}(ListBox)");
    yield return new TestCaseData(new Func<ListControl>(static () => new CheckedListBox())).SetName("{m}(CheckedListBox)");
  }

  private static string[] Texts(ListControl list) => [.. list.Items.Select(list.GetItemText)];

  // --- Acceptance -------------------------------------------------------------------------------

  [TestCaseSource(nameof(Lists))]
  public void SelectedValue_selects_the_item_with_that_value_and_shows_it_by_name(Func<ListControl> create) {
    var list = create();
    list.DataSource = People();
    list.DisplayMember = nameof(BindablePerson.Name);
    list.ValueMember = nameof(BindablePerson.Id);

    list.SelectedValue = 2;

    Assert.Multiple(() => {
      Assert.That(list.SelectedIndex, Is.EqualTo(1));
      Assert.That(list.GetItemText(list.Items[list.SelectedIndex]), Is.EqualTo("Grace"));
      Assert.That(list.SelectedValue, Is.EqualTo(2));
    });
  }

  [TestCaseSource(nameof(Lists))]
  public void A_format_string_shows_decimals_as_currency(Func<ListControl> create) {
    var list = create();
    var dollars = (NumberFormatInfo)CultureInfo.InvariantCulture.NumberFormat.Clone();
    dollars.CurrencySymbol = "$";
    list.FormatInfo = dollars;
    list.FormattingEnabled = true;
    list.FormatString = "C2";

    list.DataSource = new[] { 1.5m, 20m };

    Assert.That(Texts(list), Is.EqualTo(new[] { "$1.50", "$20.00" }));
  }

  [TestCaseSource(nameof(Lists))]
  public void An_observable_source_shows_an_added_item_without_rebinding(Func<ListControl> create) {
    var list = create();
    var people = new ObservableList<BindablePerson>(People());
    list.DataSource = people;
    list.DisplayMember = nameof(BindablePerson.Name);

    people.Add(new() { Name = "Barbara", Id = 4 });
    people.RemoveAt(0);
    people[0] = new() { Name = "Margaret", Id = 5 };

    Assert.That(Texts(list), Is.EqualTo(new[] { "Margaret", "Linus", "Barbara" }));
  }

  // --- Data source ------------------------------------------------------------------------------

  [Test]
  public void Binding_selects_the_first_item_and_raises_DataSourceChanged() {
    var combo = new ComboBox();
    var raised = 0;
    combo.DataSourceChanged += (_, _) => ++raised;

    combo.DataSource = People();

    Assert.Multiple(() => {
      Assert.That(combo.Items, Has.Count.EqualTo(3));
      Assert.That(combo.SelectedIndex, Is.EqualTo(0), "Windows Forms puts a bound list at its first record");
      Assert.That(raised, Is.EqualTo(1));
    });
  }

  [Test]
  public void Unbinding_empties_the_list() {
    var list = new ListBox { DataSource = People() };

    list.DataSource = null;

    Assert.Multiple(() => {
      Assert.That(list.Items, Is.Empty);
      Assert.That(list.DataSource, Is.Null);
    });
  }

  [Test]
  public void A_replaced_source_is_no_longer_followed() {
    var list = new ListBox();
    var first = new ObservableList<string>(["a"]);
    list.DataSource = first;
    list.DataSource = new[] { "x", "y" };

    first.Add("b");

    Assert.That(list.Items, Is.EqualTo(new[] { "x", "y" }));
  }

  [Test]
  public void A_binding_list_is_followed() {
    var list = new ListBox();
    var names = new BindingList<string> { "a" };
    list.DataSource = names;

    names.Add("b");
    names[0] = "c";

    Assert.That(list.Items, Is.EqualTo(new[] { "c", "b" }));
  }

  [Test]
  public void An_observable_collection_is_followed() {
    var list = new ComboBox();
    var names = new ObservableCollection<string> { "a" };
    list.DataSource = names;

    names.Insert(0, "z");

    Assert.That(list.Items, Is.EqualTo(new[] { "z", "a" }));
  }

  [Test]
  public void A_list_source_binds_its_list() {
    var list = new ListBox { DataSource = new Source(["one", "two"]) };

    Assert.That(list.Items, Is.EqualTo(new[] { "one", "two" }));
  }

  private sealed class Source(string[] items) : IListSource {
    public bool ContainsListCollection => false;

    public System.Collections.IList GetList() => items;
  }

  [Test]
  public void A_sorted_list_still_follows_its_source() {
    var list = new ListBox { Sorted = true };
    var names = new ObservableList<string>(["b", "c"]);
    list.DataSource = names;

    names.Add("a");

    Assert.That(list.Items, Is.EqualTo(new[] { "a", "b", "c" }));
  }

  // --- Members ----------------------------------------------------------------------------------

  [Test]
  public void An_item_without_the_named_member_shows_itself() {
    var list = new ListBox { DataSource = new[] { new Plain("x") }, DisplayMember = "Name" };

    Assert.That(list.GetItemText(list.Items[0]), Is.EqualTo("plain x"));
  }

  [Test]
  public void A_member_path_names_the_field_last() {
    var list = new ListBox { DataSource = People(), DisplayMember = "People.Name" };

    Assert.That(list.GetItemText(list.Items[0]), Is.EqualTo("Ada"));
  }

  [Test]
  public void A_typed_display_member_needs_no_lookup() {
    var list = new ComboBox { DataSource = new[] { new Plain("x"), new Plain("y") } };

    list.SetDisplayMember(static (Plain p) => p.Name, nameof(Plain.Name));

    Assert.Multiple(() => {
      Assert.That(Texts(list), Is.EqualTo(new[] { "x", "y" }));
      Assert.That(list.DisplayMember, Is.EqualTo("Name"));
    });
  }

  [Test]
  public void A_typed_value_member_feeds_SelectedValue() {
    var list = new ListBox { DataSource = People() };
    list.SetValueMember(static (BindablePerson p) => p.Id, nameof(BindablePerson.Id));

    list.SelectedValue = 3;

    Assert.Multiple(() => {
      Assert.That(list.SelectedIndex, Is.EqualTo(2));
      Assert.That(list.ValueMember, Is.EqualTo("Id"));
    });
  }

  [Test]
  public void Setting_the_same_name_keeps_the_typed_accessor() {
    var list = new ListBox { DataSource = new[] { new Plain("x") } };
    list.SetDisplayMember(static (Plain p) => p.Name, "Name");

    list.DisplayMember = "Name";

    Assert.That(list.GetItemText(list.Items[0]), Is.EqualTo("x"));
  }

  [Test]
  public void An_unknown_value_clears_the_selection() {
    var combo = new ComboBox { DataSource = People(), ValueMember = "Id" };

    combo.SelectedValue = 42;

    Assert.That(combo.SelectedIndex, Is.EqualTo(-1));
  }

  [Test]
  public void Member_changes_raise_their_events() {
    var combo = new ComboBox();
    var log = new List<string>();
    combo.DisplayMemberChanged += (_, _) => log.Add("display");
    combo.ValueMemberChanged += (_, _) => log.Add("value");
    combo.SelectedValueChanged += (_, _) => log.Add("selected value");
    combo.FormatStringChanged += (_, _) => log.Add("format");
    combo.FormattingEnabledChanged += (_, _) => log.Add("enabled");
    combo.FormatInfoChanged += (_, _) => log.Add("info");

    combo.DisplayMember = "Name";
    combo.ValueMember = "Id";
    combo.FormatString = "N0";
    combo.FormattingEnabled = true;
    combo.FormatInfo = CultureInfo.InvariantCulture;
    combo.DisplayMember = "Name";

    Assert.That(log, Is.EqualTo(new[] { "display", "value", "selected value", "format", "enabled", "info" }));
  }

  [TestCaseSource(nameof(Lists))]
  public void SelectedValueChanged_follows_every_selection_change(Func<ListControl> create) {
    var list = create();
    list.DataSource = People();
    var raised = 0;
    list.SelectedValueChanged += (_, _) => ++raised;

    list.SelectedIndex = 2;
    list.SelectedIndex = 1;

    Assert.That(raised, Is.EqualTo(2));
  }

  // --- Formatting -------------------------------------------------------------------------------

  [Test]
  public void Without_formatting_a_value_is_written_in_the_current_culture() {
    var list = new ListBox { FormatString = "C2", DataSource = new[] { 1.5m } };

    Assert.That(list.GetItemText(list.Items[0]), Is.EqualTo(1.5m.ToString(CultureInfo.CurrentCulture)), "FormatString needs FormattingEnabled, as in Windows Forms");
  }

  [Test]
  public void The_format_event_decides_the_text() {
    var list = new ComboBox { FormattingEnabled = true, FormatString = "N2", DataSource = People(), DisplayMember = "Id" };
    list.Format += (_, e) => {
      if (e.ListItem is BindablePerson { Name: "Grace" })
        e.Value = "the admiral";
    };

    Assert.That(Texts(list), Is.EqualTo(new[] { 1m.ToString("N2", CultureInfo.CurrentCulture), "the admiral", 3m.ToString("N2", CultureInfo.CurrentCulture) }));
  }

  [Test]
  public void The_format_event_sees_the_display_value_and_the_item() {
    var list = new ListBox { FormattingEnabled = true, DataSource = People(), DisplayMember = "Name" };
    var seen = new List<(object? Value, object? Item, Type? Type)>();
    list.Format += (_, e) => seen.Add((e.Value, e.ListItem, e.DesiredType));

    _ = list.GetItemText(list.Items[0]);

    Assert.That(seen, Is.EqualTo(new[] { ((object?)"Ada", list.Items[0], typeof(string)) }));
  }

  [Test]
  public void A_null_item_has_no_text()
      => Assert.That(new ComboBox().GetItemText(null), Is.Empty);

  // --- Painting and widgets ---------------------------------------------------------------------

  [Test]
  public void A_native_combo_receives_the_display_member_texts() {
    var backend = new HeadlessBackend { OfferNativeComboBox = true };
    var combo = new ComboBox { Bounds = new(0, 0, 200, 26), DataSource = People() };
    var form = new Form();
    form.Controls.Add(combo);
    Application.Run(form, backend);

    combo.DisplayMember = "Name";

    Assert.That(backend.LastComboBox!.Items, Is.EqualTo(new[] { "Ada", "Grace", "Linus" }));
  }

  [Test]
  public void The_owner_drawn_list_paints_the_display_member() {
    var backend = new HeadlessBackend();
    var list = new ListBox { Bounds = new(0, 0, 200, 120), DataSource = People(), DisplayMember = "Name" };
    var form = new Form { Bounds = new(0, 0, 640, 480) };
    form.Controls.Add(list);
    Application.Run(form, backend);

    var g = backend.Created.OfType<HeadlessCanvasPeer>().First(c => c is not HeadlessPopupPeer).RaisePaint();

    Assert.That(g.TextDraws.Select(d => d.Text), Does.Contain("Grace"));
  }

  // --- Binding source ---------------------------------------------------------------------------

  [Test]
  public void A_list_bound_to_a_binding_source_moves_with_its_position() {
    var source = new BindingSource { DataSource = People() };
    var list = new ListBox { DataSource = source, DisplayMember = "Name" };

    source.Position = 2;

    Assert.That(list.SelectedIndex, Is.EqualTo(2));
  }

  [Test]
  public void Selecting_moves_the_binding_source() {
    var source = new BindingSource { DataSource = People() };
    var combo = new ComboBox { DataSource = source };

    combo.SelectedIndex = 1;

    Assert.That(source.Current, Is.SameAs(combo.Items[1]));
  }

  [Test]
  public void A_list_follows_items_added_through_the_binding_source() {
    var source = new BindingSource { DataSource = new List<BindablePerson>(People()) };
    var combo = new ComboBox { DataSource = source, DisplayMember = "Name" };

    source.Add(new BindablePerson { Name = "Barbara", Id = 4 });

    Assert.That(Texts(combo), Is.EqualTo(new[] { "Ada", "Grace", "Linus", "Barbara" }));
  }
}
