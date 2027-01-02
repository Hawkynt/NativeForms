using System.Collections.ObjectModel;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms.Tests;

/// <summary>Bindings along a path of the data context, or of another control (<see cref="BindingExtensions.BindPath"/>, #484).</summary>
[TestFixture]
internal sealed class PathBindingTests {
  private sealed class City : ObservableObject {
    public string Name { get; set => this.SetProperty(ref field, value); } = "";
  }

  private sealed class Customer : ObservableObject {
    public string Name { get; set => this.SetProperty(ref field, value); } = "";
    public City? City { get; set => this.SetProperty(ref field, value); }
  }

  private sealed class Shop : ObservableObject {
    public Customer? Customer { get; set => this.SetProperty(ref field, value); }
    public int Count { get; set => this.SetProperty(ref field, Math.Min(value, 10)); }
    public bool IsOpen { get; set => this.SetProperty(ref field, value && !this.IsLocked); }
    public bool IsLocked { get; init; }
  }

  private static PathBinding<TextBox, Shop, string> BindCity(TextBox box, DataSourceUpdateMode update = DataSourceUpdateMode.OnPropertyChanged)
    => box.BindPath<TextBox, Shop, string>("Customer.City.Name", [s => s.Customer, s => s.Customer!.City], s => s.Customer!.City!.Name, (c, v) => c.Text = v, BindingMode.TwoWay,
      (s, v) => s.Customer!.City!.Name = v, c => c.Text, (c, h) => c.TextChanged += h, (c, h) => c.TextChanged -= h, update, fallback: "none");

  [Test]
  public void Given_APathOfThreeNames_When_AnyPartChanges_Then_TheControlShowsIt() {
    var form = new Form();
    var box = new TextBox();
    form.Controls.Add(box);
    BindCity(box);
    Assert.That(box.Text, Is.EqualTo("none"), "no data context yet");

    var shop = new Shop();
    form.DataContext = shop;
    Assert.That(box.Text, Is.EqualTo("none"), "a broken path");

    shop.Customer = new() { City = new() { Name = "Bonn" } };
    Assert.That(box.Text, Is.EqualTo("Bonn"));
    shop.Customer.City!.Name = "Ulm";
    Assert.That(box.Text, Is.EqualTo("Ulm"));
    var old = shop.Customer.City;
    shop.Customer.City = new() { Name = "Kiel" };
    old.Name = "Jena";
    Assert.That(box.Text, Is.EqualTo("Kiel"), "the replaced object is not heard any more");
    form.DataContext = null;
    Assert.That(box.Text, Is.EqualTo("none"));
  }

  [Test]
  public void Given_ATwoWayPath_When_TheUserTypes_Then_TheSourceHasItWithEachChange() {
    var shop = new Shop { Customer = new() { City = new() { Name = "Bonn" } } };
    var box = new TextBox { DataContext = shop };
    BindCity(box);
    box.Text = "Bon";
    Assert.That(shop.Customer.City!.Name, Is.EqualTo("Bon"));
    shop.Customer.City = null;
    box.Text = "lost";
    shop.Customer.City = new() { Name = "Ulm" };
    Assert.That(box.Text, Is.EqualTo("Ulm"));
  }

  [Test]
  public void Given_AnUpdateOnValidation_When_TheControlIsValidated_Then_OnlyAnEditIsWritten() {
    var shop = new Shop { Customer = new() { City = new() { Name = "Bonn" } } };
    var box = new TextBox { DataContext = shop };
    BindCity(box, DataSourceUpdateMode.OnValidation);
    box.Text = "Bo";
    Assert.That(shop.Customer.City!.Name, Is.EqualTo("Bonn"));
    box.PerformControlValidation();
    Assert.That(shop.Customer.City.Name, Is.EqualTo("Bo"));
  }

  [Test]
  public void Given_AFormattedValue_When_NothingWasEdited_Then_ValidationWritesNothingAndAnEditIsFormattedAgain() {
    var shop = new Shop { Count = 7 };
    var box = new TextBox { DataContext = shop };
    var writes = 0;
    var binding = box.BindPath<TextBox, Shop, string>("Count", [], s => $"{s.Count:00}", (c, v) => c.Text = v, BindingMode.TwoWay,
      (s, v) => { ++writes; s.Count = int.Parse(v); }, c => c.Text, update: DataSourceUpdateMode.OnValidation);
    box.PerformControlValidation();
    Assert.That((writes, box.Text), Is.EqualTo((0, "07")));
    box.Text = "99";
    box.PerformControlValidation();
    Assert.That((writes, shop.Count, box.Text), Is.EqualTo((1, 10, "10")), "the source made 10 of it");

    box.Text = "x";
    box.PerformControlValidation();
    Assert.That((shop.Count, box.Text, binding.Error), Is.EqualTo((10, "x", binding.Error)));
    Assert.That(binding.Error, Is.InstanceOf<FormatException>());
    box.Text = "3";
    box.PerformControlValidation();
    Assert.That((shop.Count, box.Text, binding.Error), Is.EqualTo((3, "03", (Exception?)null)));
  }

  [Test]
  public void Given_ASourceThatRefusesAValue_Then_ACheckBoxGoesBack() {
    var box = new CheckBox { DataContext = new Shop { IsLocked = true } };
    box.BindPath<CheckBox, Shop, bool>("IsOpen", [], s => s.IsOpen, (c, v) => c.Checked = v, BindingMode.TwoWay,
      (s, v) => s.IsOpen = v, c => c.Checked, (c, h) => c.CheckedChanged += h, (c, h) => c.CheckedChanged -= h);
    box.Checked = true;
    Assert.That(box.Checked, Is.False);
  }

  [Test]
  public void Given_OneTimeAndToSource_Then_ValuesGoThatWayOnly() {
    var shop = new Shop { Count = 2 };
    var once = new Label { DataContext = shop };
    once.BindPath<Label, Shop, string>("Count", [], s => s.Count.ToString(), (c, v) => c.Text = v, BindingMode.OneTime);
    var bar = new TrackBar { Value = 5, DataContext = shop };
    bar.BindPath<TrackBar, Shop, int>("Count", [], s => s.Count, (c, v) => c.Value = v, BindingMode.OneWayToSource,
      (s, v) => s.Count = v, c => c.Value, (c, h) => c.ValueChanged += h, (c, h) => c.ValueChanged -= h);
    Assert.That((once.Text, shop.Count), Is.EqualTo(("2", 5)));
    shop.Count = 8;
    Assert.That((once.Text, bar.Value), Is.EqualTo(("2", 5)));
  }

  [Test]
  public void Given_AnotherControlAsTheSource_Then_ItsEventRefreshesTheTarget() {
    var bar = new TrackBar { Value = 3 };
    var box = new TextBox();
    box.BindPath<TextBox, TrackBar, string>("Value", [], s => s.Value.ToString(), (c, v) => c.Text = v, BindingMode.TwoWay,
      (s, v) => s.Value = int.Parse(v), c => c.Text, (c, h) => c.TextChanged += h, (c, h) => c.TextChanged -= h,
      source: bar, subscribeSource: (s, h) => s.ValueChanged += h, unsubscribeSource: (s, h) => s.ValueChanged -= h);
    Assert.That(box.Text, Is.EqualTo("3"));
    bar.Value = 4;
    Assert.That(box.Text, Is.EqualTo("4"));
    box.Text = "9";
    Assert.That(bar.Value, Is.EqualTo(9));
  }

  [Test]
  public void Given_ADataContextBoundToThatOfThePanel_Then_TheChildrenFollowTheSelectedObject() {
    var panel = new Panel { DataContext = new Shop { Customer = new() { Name = "Ada" } } };
    var inner = new Panel();
    var label = new Label();
    panel.Controls.Add(inner);
    inner.Controls.Add(label);
    inner.BindPath<Panel, Shop, object?>("Customer", [], s => s.Customer, (c, v) => c.DataContext = v, context: panel);
    label.BindPath<Label, Customer, string>("Name", [], s => s.Name, (c, v) => c.Text = v);
    Assert.That(label.Text, Is.EqualTo("Ada"));
    ((Shop)panel.DataContext!).Customer = new() { Name = "Bob" };
    Assert.That(label.Text, Is.EqualTo("Bob"));
    ((Shop)panel.DataContext!).Customer = null;
    Assert.That(label.Text, Is.Empty);
  }

  [Test]
  public void Given_ADisposedControl_Then_TheSourceForgetsIt() {
    var shop = new Shop();
    var pushes = 0;
    var label = new Label { DataContext = shop };
    label.BindPath<Label, Shop, int>("Count", [], s => s.Count, (_, _) => ++pushes);
    shop.Count = 1;
    label.Dispose();
    shop.Count = 2;
    Assert.That(pushes, Is.EqualTo(2));
  }

  private sealed class Choice : ObservableObject {
    public ObservableCollection<string> Names { get; } = ["a", "b"];
    public string? Name { get; set => this.SetProperty(ref field, value); }
  }

  /// <summary>Clearing a list raises no selection event (#1177): a path that ends or starts there follows all the same.</summary>
  [TestCase(typeof(ComboBox), BindingMode.TwoWay)]
  [TestCase(typeof(ComboBox), BindingMode.OneWayToSource)]
  [TestCase(typeof(ListBox), BindingMode.TwoWay)]
  [TestCase(typeof(ListBox), BindingMode.OneWayToSource)]
  public void Given_ABoundSelection_When_TheListIsCleared_Then_TheSourceAndAPathFromTheListFollow(Type type, BindingMode mode) {
    var choice = new Choice();
    ListControl list = type == typeof(ComboBox) ? new ComboBox() : new ListBox();
    list.DataContext = choice;
    list.BindPath<ListControl, Choice, object?>("Names", [], s => s.Names, (c, v) => c.SetDataSource(v, false));
    var selection = list.BindPath<ListControl, Choice, object?>("Name", [], s => s.Name, (c, v) => c.SelectedValue = v, mode,
      (s, v) => s.Name = (string?)v, c => c.SelectedValue, (c, h) => c.SelectedValueChanged += h, (c, h) => c.SelectedValueChanged -= h);
    var label = new Label();
    var shown = label.BindPath<Label, ListControl, string>("SelectedValue", [], s => $"<{s.SelectedValue}>", (c, v) => c.Text = v,
      source: list, subscribeSource: (s, h) => s.SelectedValueChanged += h, unsubscribeSource: (s, h) => s.SelectedValueChanged -= h);
    list.SelectedIndex = 1;
    Assert.That((choice.Name, label.Text), Is.EqualTo(("b", "<b>")));

    choice.Names.Clear();
    Assert.That((list.SelectedIndex, choice.Name, label.Text), Is.EqualTo((-1, (string?)null, "<>")));

    choice.Names.Add("c");
    list.SelectedIndex = 0;
    selection.Dispose();
    shown.Dispose();
    choice.Names.Clear();
    Assert.That((choice.Name, label.Text), Is.EqualTo(("c", "<c>")), "a binding that has ended hears nothing");
  }

  [Test]
  public void Given_MissingWriteBack_Then_ATwoWayPathThrows()
    => Assert.Throws<ArgumentException>(() => new TextBox().BindPath<TextBox, Shop, int>("Count", [], s => s.Count, (_, _) => { }, BindingMode.TwoWay));

  [TestCase(typeof(ComboBox))]
  [TestCase(typeof(ListBox))]
  public void Given_ASourceWithoutAFirstSelection_Then_NothingIsSelectedAndASelectedItemStaysSelected(Type type) {
    ListControl list = type == typeof(ComboBox) ? new ComboBox() : new ListBox();
    var items = new ObservableCollection<string> { "a", "b", "c" };
    var seen = new List<int>();
    if (list is ComboBox combo)
      combo.SelectedIndexChanged += (_, _) => seen.Add(combo.SelectedIndex);
    else
      ((ListBox)list).SelectedIndexChanged += (_, _) => seen.Add(list.SelectedIndex);

    list.SetDataSource(items, selectFirst: false);
    Assert.That((list.SelectedIndex, list.Items.Count, seen.Count), Is.EqualTo((-1, 3, 0)));
    list.SelectedIndex = 1;
    items.Insert(0, "new");
    Assert.That(list.SelectedValue, Is.EqualTo("b"), "an item added before it");
    items.Move(2, 0);
    Assert.That(list.SelectedValue, Is.EqualTo("b"), "moved");
    items.Remove("a");
    Assert.That(list.SelectedValue, Is.EqualTo("b"), "an item removed");
    list.SetDataSource(new[] { "x", "y", "b" }, selectFirst: false);
    Assert.That(list.SelectedValue, Is.EqualTo("b"), "the new list has it too");
    list.SetDataSource(new[] { "x" }, selectFirst: false);
    Assert.That(list.SelectedIndex, Is.EqualTo(-1));
  }
}
