using System.Collections;
using Hawkynt.NativeForms.WinForms;

namespace Hawkynt.NativeForms.Tests;

/// <summary><c>BindableComponent</c> and <c>BaseCollection</c> of the compatibility package (#771) behave as in WinForms.</summary>
[TestFixture]
internal sealed class WinFormsBindingCompatTests {
  private sealed class Person {
    public string Name { get; set; } = "";
  }

  private sealed class Status : BindableComponent {
    public string Caption {
      get;
      set {
        field = value;
        this.CaptionChanged?.Invoke(this, EventArgs.Empty);
      }
    } = "";

    public event EventHandler? CaptionChanged;
  }

  private static readonly BindableMember _name = BindableMember.Create<Person, string>("Name", static p => p.Name, static (p, v) => p.Name = v!);
  private static readonly BindableMember _caption = BindableMember.Create<Status, string>(
    "Caption", static c => c.Caption, static (c, v) => c.Caption = v!, static (c, h) => c.CaptionChanged += h, static (c, h) => c.CaptionChanged -= h);

  private static Binding Bind(object source)
    => new("Caption", source, "Name", true, DataSourceUpdateMode.OnPropertyChanged) { MemberPath = [_name], PropertyMember = _caption };

  [Test]
  public void Given_ABoundComponent_Then_ItShowsAndWritesTheSource() {
    var person = new Person { Name = "Ada" };
    using var status = new Status();
    status.DataBindings.Add(Bind(person));
    Assert.That(status.Caption, Is.EqualTo("Ada"));
    status.Caption = "Grace";
    Assert.Multiple(() => {
      Assert.That(person.Name, Is.EqualTo("Grace"));
      Assert.That(status.DataBindings.BindableComponent, Is.SameAs(status));
      Assert.That(status, Is.InstanceOf<System.ComponentModel.Component>());
    });
  }

  [Test]
  public void Given_ABoundComponent_When_ItGetsAnotherContext_Then_ItsBindingsFollowThatOnesRow() {
    var people = new List<Person> { new() { Name = "Ada" }, new() { Name = "Grace" } };
    var context = new BindingContext();
    context[people].Position = 1;
    using var status = new Status();
    var changes = 0;
    status.BindingContextChanged += (_, _) => ++changes;
    status.DataBindings.Add(Bind(people));
    var before = status.Caption;
    status.BindingContext = context;
    status.BindingContext = context;
    var after = status.Caption;
    context[people].Position = 0;
    Assert.That((before, after, status.Caption, changes), Is.EqualTo(("Ada", "Grace", "Ada", 1)));
  }

  [Test]
  public void Given_ABoundComponent_When_ItsContextIsTakenAway_Then_ItsBindingsMoveToItsOwn() {
    var people = new List<Person> { new() { Name = "Ada" }, new() { Name = "Grace" } };
    var context = new BindingContext();
    context[people].Position = 1;
    using var status = new Status { BindingContext = context };
    status.DataBindings.Add(Bind(people));
    var before = status.Caption;
    status.BindingContext = null;
    Assert.That((before, status.Caption), Is.EqualTo(("Grace", "Ada")));
    Assert.That(status.DataBindings[0].BindingManagerBase, Is.SameAs(status.BindingContext![people]));
  }

  [Test]
  public void Given_NoContextSet_Then_TheComponentMakesOneAndKeepsIt() {
    using var status = new Status();
    var own = status.BindingContext;
    Assert.That(own, Is.Not.Null.And.SameAs(status.BindingContext));
    status.BindingContext = null;
    Assert.That(status.BindingContext, Is.Not.Null.And.Not.SameAs(own));
  }

  private sealed class Names : BaseCollection {
    private readonly ArrayList _names = ["Ada", "Grace"];
    protected override ArrayList List => _names;
  }

  [Test]
  public void Given_ACollectionOverAList_Then_ItCountsCopiesAndEnumerates() {
    var names = new Names();
    var copy = new object[3];
    names.CopyTo(copy, 1);
    Assert.Multiple(() => {
      Assert.That(names.Count, Is.EqualTo(2));
      Assert.That(copy, Is.EqualTo(new object?[] { null, "Ada", "Grace" }));
      Assert.That(names.Cast<string>(), Is.EqualTo(new[] { "Ada", "Grace" }));
      Assert.That((names.IsReadOnly, names.IsSynchronized), Is.EqualTo((false, false)));
      Assert.That(names.SyncRoot, Is.SameAs(names));
      Assert.That(() => new BaseCollection().Count, Throws.InvalidOperationException);
    });
  }
}
