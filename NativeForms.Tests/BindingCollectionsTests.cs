using System.Collections;
using System.ComponentModel;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #716: the parts of Windows Forms binding a project extends or watches — the context's and the bindings'
/// collection members and their change events, the currencies' constructors, protected hooks and events, and
/// <see cref="BindingNavigator"/>'s initialization.
/// </summary>
[TestFixture]
internal sealed class BindingCollectionsTests {
  private static List<BoundCustomer> Customers() => [
    new() { Name = "Ada", Age = 36 },
    new() { Name = "Grace", Age = 85 },
    new() { Name = "Linus", Age = 54 },
  ];

  /// <summary>A context as a project extends it, recording its protected hooks.</summary>
  private sealed class RecordingContext : BindingContext {
    public List<string> Calls { get; } = [];

    public void Put(object dataSource, BindingManagerBase manager) => this.Add(dataSource, manager);

    public void Drop(object dataSource) => this.Remove(dataSource);

    public void Empty() => this.Clear();

    protected override void AddCore(object dataSource, BindingManagerBase listManager) {
      this.Calls.Add("add");
      base.AddCore(dataSource, listManager);
    }

    protected override void RemoveCore(object dataSource) {
      this.Calls.Add("remove");
      base.RemoveCore(dataSource);
    }

    protected override void ClearCore() {
      this.Calls.Add("clear");
      base.ClearCore();
    }

    protected override void OnCollectionChanged(CollectionChangeEventArgs ccevent) {
      this.Calls.Add("changed " + ccevent.Action);
      base.OnCollectionChanged(ccevent);
    }
  }

  [Test]
  public void Given_AContext_When_ACurrencyIsAddedRemovedAndCleared_Then_ItHoldsItAndReportsEachChange() {
    var context = new RecordingContext();
    var customer = new BoundCustomer();
    var manager = new PropertyManager();
    var actions = new List<CollectionChangeAction>();
    context.CollectionChanged += (_, e) => actions.Add(e.Action);

    context.Put(customer, manager);
    var held = (context.Contains(customer), context[customer]);
    context.Drop(customer);
    var dropped = context.Contains(customer);
    context.Put(customer, manager);
    context.Empty();

    Assert.Multiple(() => {
      Assert.That(held, Is.EqualTo((true, (BindingManagerBase)manager)));
      Assert.That(dropped, Is.False);
      Assert.That(context.Count, Is.Zero);
      Assert.That(context.Calls, Is.EqualTo(new[] { "add", "changed Add", "remove", "changed Remove", "add", "changed Add", "clear", "changed Refresh" }));
      Assert.That(actions, Is.EqualTo(new[] { CollectionChangeAction.Add, CollectionChangeAction.Remove, CollectionChangeAction.Add, CollectionChangeAction.Refresh }));
    });
  }

  [Test]
  public void Given_ABinding_When_ItIsUpdatedToAnotherContext_Then_ItFollowsThatContextsCurrency() {
    var customers = Customers();
    var box = new TextBox();
    var binding = box.DataBindings.Add("Text", customers, "Name");
    var other = new BindingContext();
    other[customers].Position = 2;

    BindingContext.UpdateBinding(other, binding);

    Assert.Multiple(() => {
      Assert.That(binding.BindingManagerBase, Is.SameAs(other[customers]));
      Assert.That(other[customers].Bindings, Does.Contain(binding));
      Assert.That(box.Text, Is.EqualTo("Linus"));
    });
    box.DataBindings.Clear(); // a bound control keeps the static context listener alive
  }

  [Test]
  public void Given_ABinding_When_ItIsUpdatedToNoContext_Then_ItLeavesItsCurrency() {
    var customers = Customers();
    var box = new TextBox();
    var binding = box.DataBindings.Add("Text", customers, "Name");
    var manager = binding.BindingManagerBase!;

    BindingContext.UpdateBinding(null, binding);

    Assert.Multiple(() => {
      Assert.That(binding.BindingManagerBase, Is.Null);
      Assert.That(manager.Bindings, Does.Not.Contain(binding));
      Assert.That(binding.IsBinding, Is.False);
    });
    box.DataBindings.Clear(); // a bound control keeps the static context listener alive
  }

  /// <summary>A bindings collection as a project extends it.</summary>
  private sealed class RecordingBindings(IBindableComponent component) : ControlBindingsCollection(component) {
    public List<string> Calls { get; } = [];

    protected override void AddCore(Binding dataBinding) {
      this.Calls.Add("add " + dataBinding.PropertyName);
      base.AddCore(dataBinding);
    }

    protected override void RemoveCore(Binding dataBinding) {
      this.Calls.Add("remove " + dataBinding.PropertyName);
      base.RemoveCore(dataBinding);
    }

    protected override void ClearCore() {
      this.Calls.Add("clear");
      base.ClearCore();
    }

    protected override void OnCollectionChanging(CollectionChangeEventArgs e) {
      this.Calls.Add("changing " + e.Action);
      base.OnCollectionChanging(e);
    }

    protected override void OnCollectionChanged(CollectionChangeEventArgs ccevent) {
      this.Calls.Add("changed " + ccevent.Action);
      base.OnCollectionChanged(ccevent);
    }

    public bool Serializes => this.ShouldSerializeMyAll();
  }

  [Test]
  public void Given_ABindingsCollection_When_BindingsAreAddedAndRemoved_Then_ItsHooksAndEventsRunInWindowsFormsOrder() {
    var customer = new BoundCustomer { Name = "Ada", Age = 36 };
    var box = new TextBox();
    var bindings = new RecordingBindings(box);
    var changed = new List<CollectionChangeAction>();
    bindings.CollectionChanged += (_, e) => changed.Add(e.Action);
    var changing = 0;
    bindings.CollectionChanging += (_, _) => ++changing;

    var empty = bindings.Serializes;
    var text = bindings.Add("Text", customer, "Name");
    bindings.Add("Tag", customer, "Age");
    var bound = (box.Text, bindings.Serializes);
    bindings.Remove(text);
    bindings.Clear();

    Assert.Multiple(() => {
      Assert.That(empty, Is.False);
      Assert.That(bound, Is.EqualTo(("Ada", true)));
      Assert.That(bindings.Count, Is.Zero);
      Assert.That(text.IsBinding, Is.False);
      Assert.That(bindings.Calls, Is.EqualTo(new[] {
        "changing Add", "add Text", "changed Add", "changing Add", "add Tag", "changed Add",
        "changing Remove", "remove Text", "changed Remove", "changing Refresh", "clear", "changed Refresh",
      }));
      Assert.That(changed, Is.EqualTo(new[] { CollectionChangeAction.Add, CollectionChangeAction.Add, CollectionChangeAction.Remove, CollectionChangeAction.Refresh }));
      Assert.That(changing, Is.EqualTo(4));
    });
  }

  [Test]
  public void Given_ACurrency_When_ABindingJoinsAndLeaves_Then_ItsBindingsReportIt() {
    var customers = Customers();
    var context = new BindingContext();
    var box = new TextBox { BindingContext = context };
    var actions = new List<CollectionChangeAction>();
    context[customers].Bindings.CollectionChanged += (_, e) => actions.Add(e.Action);

    var binding = box.DataBindings.Add("Text", customers, "Name");
    box.DataBindings.Remove(binding);

    Assert.That(actions, Is.EqualTo(new[] { CollectionChangeAction.Add, CollectionChangeAction.Remove }));
  }

  [Test]
  public void Given_AProjectsOwnCurrency_Then_ItDerivesFromTheBaseAndItsHandlersBackTheEvents() {
    var manager = new CountingManager();
    var current = 0;
    var position = 0;
    manager.CurrentChanged += (_, _) => ++current;
    manager.PositionChanged += (_, _) => ++position;

    manager.Move();

    Assert.Multiple(() => {
      Assert.That((current, position), Is.EqualTo((1, 1)));
      Assert.That(manager.HasHandlers, Is.True);
    });
  }

  /// <summary>A currency written against the base, as a project may.</summary>
  private sealed class CountingManager : BindingManagerBase {
    private int _position;

    public bool HasHandlers => this.onCurrentChangedHandler is not null && this.onPositionChangedHandler is not null;

    public void Move() {
      ++_position;
      this.onPositionChangedHandler?.Invoke(this, EventArgs.Empty);
      this.OnCurrentChanged(EventArgs.Empty);
    }

    public override object? Current => _position;

    public override int Position {
      get => _position;
      set => _position = value;
    }

    public override int Count => 10;

    public override bool IsBindingSuspended => false;

    public override void AddNew() { }

    public override void RemoveAt(int index) { }

    public override void SuspendBinding() { }

    public override void ResumeBinding() { }

    public override void EndCurrentEdit() { }

    public override void CancelCurrentEdit() { }

    protected internal override string GetListName(ArrayList? listAccessors) => "Counter";

    protected override void UpdateIsBinding() { }
  }

  [Test]
  public void Given_APropertyManagerWithoutASource_Then_ItHasNoCurrentItem() {
    var manager = new PropertyManager();

    Assert.Multiple(() => {
      Assert.That(manager.Current, Is.Null);
      Assert.That(manager.Count, Is.EqualTo(1));
      Assert.That(() => manager.EndCurrentEdit(), Throws.Nothing);
    });
  }

  /// <summary>A list currency as a project extends it.</summary>
  private sealed class Probe(CurrencyManager inner) {
    public List<int> Items { get; } = [];

    public List<ListChangedType> Lists { get; } = [];

    public int MetaData { get; private set; }

    public void Watch() {
      inner.ItemChanged += (_, e) => this.Items.Add(e.Index);
      inner.ListChanged += (_, e) => this.Lists.Add(e.ListChangedType);
      inner.MetaDataChanged += (_, _) => ++this.MetaData;
    }
  }

  [Test]
  public void Given_AListCurrency_When_ItsListChanges_Then_ItReportsTheItemTheListAndTheShape() {
    var customers = new ObservableList<BoundCustomer>(Customers());
    var source = new BindingSource { DataSource = customers };
    var probe = new Probe(source.CurrencyManager);
    probe.Watch();

    source.ResetItem(1);
    customers.Add(new() { Name = "Ken" });
    source.ResetBindings(true);

    Assert.Multiple(() => {
      Assert.That(probe.Items, Is.EqualTo(new[] { 1, -1, -1 }));
      Assert.That(probe.Lists, Is.EqualTo(new[] { ListChangedType.ItemChanged, ListChangedType.ItemAdded, ListChangedType.Reset }));
      Assert.That(probe.MetaData, Is.EqualTo(1));
    });
  }

  /// <summary>A list currency as a project derives from it, reaching its protected members.</summary>
  private sealed class DerivedCurrency(BindingSource source) : CurrencyManager(source) {
    public void Check() => this.CheckEmpty();

    public int ListPosition => this.listposition;

    public Type? FinalType => this.finalType;
  }

  [Test]
  public void Given_AnEmptyListCurrency_When_ItChecksForItems_Then_ItThrows() {
    var full = new DerivedCurrency(new BindingSource { DataSource = Customers() });
    var empty = new DerivedCurrency(new BindingSource { DataSource = new List<BoundCustomer>() });

    Assert.Multiple(() => {
      Assert.That(full.Check, Throws.Nothing);
      Assert.That(empty.Check, Throws.InvalidOperationException);
    });
  }

  [Test]
  public void Given_AListCurrency_Then_ItsPositionAndItemTypeFieldsFollowTheList() {
    var source = new BindingSource { DataSource = Customers() };
    var manager = new DerivedCurrency(source);

    source.Position = 2;

    Assert.Multiple(() => {
      Assert.That(manager.ListPosition, Is.EqualTo(2));
      Assert.That(manager.FinalType, Is.EqualTo(typeof(BoundCustomer)));
    });
  }

  [Test]
  public void Given_AControlBindingsCollection_When_ItIsMadeForAComponent_Then_ItBelongsToIt() {
    var box = new TextBox();
    var bindings = new ControlBindingsCollection(box);

    Assert.Multiple(() => {
      Assert.That(bindings.BindableComponent, Is.SameAs(box));
      Assert.That(bindings.Control, Is.SameAs(box));
      Assert.That(() => new ControlBindingsCollection(null!), Throws.ArgumentNullException);
    });
  }

  /// <summary>A navigator as a project extends it.</summary>
  private sealed class CountingNavigator(BindingSource source) : BindingNavigator(source) {
    public int Refreshes { get; private set; }

    protected override void OnRefreshItems() {
      ++this.Refreshes;
      base.OnRefreshItems();
    }
  }

  [Test]
  public void Given_ANavigatorBeingInitialized_When_ItsSourceChanges_Then_ItRefreshesOnceAtTheEnd() {
    var source = new BindingSource { DataSource = Customers() };
    var navigator = new CountingNavigator(source);
    var raised = 0;
    navigator.RefreshItems += (_, _) => ++raised;
    var before = navigator.Refreshes;

    navigator.BeginInit();
    source.Position = 1;
    source.Position = 2;
    var during = navigator.Refreshes - before;
    navigator.EndInit();

    Assert.Multiple(() => {
      Assert.That(during, Is.Zero);
      Assert.That(navigator.Refreshes - before, Is.EqualTo(1));
      Assert.That(raised, Is.EqualTo(1));
    });
  }
}
