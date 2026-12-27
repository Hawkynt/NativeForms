using System.ComponentModel;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms.Tests;

/// <summary>A record that reports its own errors, as WinForms data sources do through <see cref="IDataErrorInfo"/>.</summary>
[Bindable]
internal partial class CheckedPerson : ObservableObject, IDataErrorInfo {
  public string Name {
    get => field;
    set => this.SetProperty(ref field, value);
  } = string.Empty;

  public int Age {
    get => field;
    set => this.SetProperty(ref field, value);
  }

  string IDataErrorInfo.Error => string.Empty;

  string IDataErrorInfo.this[string columnName] => columnName switch {
    nameof(this.Name) when this.Name.Length == 0 => "A name is needed.",
    nameof(this.Age) when this.Age < 0 => "The age cannot be negative.",
    _ => string.Empty,
  };
}

/// <summary>
/// <see cref="ErrorProvider"/> bound to data (#769), as WinForms binds it: <c>DataSource</c>/<c>DataMember</c>
/// (or <c>BindToDataAndErrors</c>) on a <c>ContainerControl</c> show the current item's <see cref="IDataErrorInfo"/>
/// errors beside the controls bound to it; <c>UpdateBinding</c>, <c>HasErrors</c> and <c>CanExtend</c>.
/// </summary>
[TestFixture]
internal sealed class ErrorProviderDataBindingTests {
  private static (Form Form, TextBox Name, NumericUpDown Age, BindingSource Source) Bound(params CheckedPerson[] people) {
    var form = new Form();
    var name = new TextBox();
    var age = new NumericUpDown { Minimum = -10 };
    form.Controls.Add(name);
    form.Controls.Add(age);
    var source = new BindingSource { DataSource = new List<CheckedPerson>(people) };
    name.DataBindings.Add("Text", source, nameof(CheckedPerson.Name));
    age.DataBindings.Add("Value", source, nameof(CheckedPerson.Age));
    return (form, name, age, source);
  }

  [Test]
  public void A_bound_provider_shows_the_current_items_errors() {
    var (form, name, age, source) = Bound(new() { Name = "", Age = -1 }, new() { Name = "Ada", Age = 36 });
    using var errors = new ErrorProvider(form) { DataSource = source };

    Assert.Multiple(() => {
      Assert.That(errors.ContainerControl, Is.SameAs(form));
      Assert.That(errors.GetError(name), Is.EqualTo("A name is needed."));
      Assert.That(errors.GetError(age), Is.EqualTo("The age cannot be negative."));
      Assert.That(errors.HasErrors, Is.True);
    });
  }

  [Test]
  public void Moving_to_another_item_shows_its_errors() {
    var (form, name, age, source) = Bound(new() { Name = "", Age = -1 }, new() { Name = "Ada", Age = 36 });
    using var errors = new ErrorProvider(form) { DataSource = source };

    source.Position = 1;

    Assert.Multiple(() => {
      Assert.That(errors.GetError(name), Is.Empty);
      Assert.That(errors.GetError(age), Is.Empty);
      Assert.That(errors.HasErrors, Is.False);
    });
  }

  [Test]
  public void An_item_that_changes_updates_its_errors() {
    var person = new CheckedPerson { Name = "Ada", Age = 36 };
    var (form, name, _, source) = Bound(person);
    using var errors = new ErrorProvider(form) { DataSource = source };
    Assert.That(errors.GetError(name), Is.Empty);

    person.Name = "";

    Assert.That(errors.GetError(name), Is.EqualTo("A name is needed."));
  }

  [Test]
  public void BindToDataAndErrors_sets_both_and_binds_bindings_added_later() {
    var form = new Form();
    var name = new TextBox();
    form.Controls.Add(name);
    var source = new BindingSource { DataSource = new List<CheckedPerson> { new() { Name = "" } } };
    using var errors = new ErrorProvider { ContainerControl = form };
    errors.BindToDataAndErrors(source, null);

    name.DataBindings.Add("Text", source, nameof(CheckedPerson.Name));

    Assert.Multiple(() => {
      Assert.That(errors.DataSource, Is.SameAs(source));
      Assert.That(errors.DataMember, Is.Null);
      Assert.That(errors.GetError(name), Is.EqualTo("A name is needed."));
    });
  }

  [Test]
  public void UpdateBinding_reads_the_errors_again() {
    var person = new ErrorsOnDemand();
    var form = new Form();
    var name = new TextBox();
    form.Controls.Add(name);
    var source = new BindingSource { DataSource = new List<ErrorsOnDemand> { person } };
    name.DataBindings.Add("Text", source, nameof(ErrorsOnDemand.Name));
    using var errors = new ErrorProvider(form) { DataSource = source };
    Assert.That(errors.GetError(name), Is.Empty);

    person.Problem = "Checked again.";
    errors.UpdateBinding();

    Assert.That(errors.GetError(name), Is.EqualTo("Checked again."));
  }

  [Test]
  public void An_emptied_list_takes_the_errors_away() {
    var form = new Form();
    var name = new TextBox();
    form.Controls.Add(name);
    var source = new BindingSource { DataSource = new List<CheckedPerson> { new() { Name = "" } } };
    name.DataBindings.Add("Text", source, nameof(CheckedPerson.Name));
    using var errors = new ErrorProvider(form) { DataSource = source };
    Assert.That(errors.HasErrors, Is.True);

    source.RemoveAt(0);

    Assert.Multiple(() => {
      Assert.That(errors.GetError(name), Is.Empty);
      Assert.That(errors.HasErrors, Is.False);
    });
  }

  [Test]
  public void HasErrors_follows_SetError() {
    using var errors = new ErrorProvider();
    var box = new TextBox();
    Assert.That(errors.HasErrors, Is.False);
    errors.SetError(box, "wrong");
    Assert.That(errors.HasErrors, Is.True);
    errors.SetError(box, "");
    Assert.That(errors.HasErrors, Is.False);
  }

  [Test]
  public void CanExtend_takes_controls_but_not_forms() {
    using var errors = new ErrorProvider();

    Assert.Multiple(() => {
      Assert.That(errors.CanExtend(new TextBox()), Is.True);
      Assert.That(errors.CanExtend(new Form()), Is.False);
      Assert.That(errors.CanExtend("text"), Is.False);
      Assert.That(errors.CanExtend(null), Is.False);
    });
  }

  [Test]
  public void The_container_constructor_needs_a_control()
    => Assert.That(() => new ErrorProvider((Control)null!), Throws.ArgumentNullException);
}

/// <summary>A record whose error changes without telling anyone, so only <c>UpdateBinding</c> sees it.</summary>
[Bindable]
internal partial class ErrorsOnDemand : ObservableObject, IDataErrorInfo {
  public string Name {
    get => field;
    set => this.SetProperty(ref field, value);
  } = "x";

  public string Problem { get; set; } = string.Empty;

  string IDataErrorInfo.Error => string.Empty;

  string IDataErrorInfo.this[string columnName] => columnName == nameof(this.Name) ? this.Problem : string.Empty;
}
