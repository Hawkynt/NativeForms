using System.ComponentModel;
using System.Data;
using System.Globalization;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms.Tests;

/// <summary>A customer as Windows Forms projects bind them: change-notifying, by member name.</summary>
[Bindable]
internal partial class BoundCustomer : ObservableObject {
  public string Name {
    get => field;
    set => this.SetProperty(ref field, value);
  } = string.Empty;

  public int Age {
    get => field;
    set => this.SetProperty(ref field, value);
  }

  public decimal Balance {
    get => field;
    set => this.SetProperty(ref field, value);
  }

  public string? Nickname {
    get => field;
    set => this.SetProperty(ref field, value);
  }

  public BoundAddress? Address {
    get => field;
    set => this.SetProperty(ref field, value);
  }

  /// <summary>Lets a test report a validation error the binding passes on.</summary>
  public void Report(string property, string? error) => this.SetError(property, error);
}

/// <summary>The object a nested member path reaches.</summary>
[Bindable]
internal partial class BoundAddress : ObservableObject {
  public string City {
    get => field;
    set => this.SetProperty(ref field, value);
  } = string.Empty;
}

/// <summary>A model with the Windows Forms <c>NameChanged</c> convention and no <see cref="INotifyPropertyChanged"/>.</summary>
[Bindable]
internal partial class BoundGadget {
  public string Label {
    get => field;
    set {
      field = value;
      this.LabelChanged?.Invoke(this, EventArgs.Empty);
    }
  } = string.Empty;

  public event EventHandler? LabelChanged;
}

/// <summary>An editable item, so ending and cancelling the current edit can be seen.</summary>
[Bindable]
internal partial class BoundEditable : ObservableObject, IEditableObject {
  private string? _saved;

  public string Name {
    get => field;
    set => this.SetProperty(ref field, value);
  } = string.Empty;

  public int Ended { get; private set; }

  public void BeginEdit() => _saved ??= this.Name;

  public void CancelEdit() {
    if (_saved is not null)
      this.Name = _saved;
    _saved = null;
  }

  public void EndEdit() {
    _saved = null;
    ++this.Ended;
  }
}

/// <summary>A model the generator does not serve: bound through compiled members only.</summary>
internal sealed class PlainPerson : INotifyPropertyChanged {
  public string Name {
    get => field;
    set {
      field = value;
      this.PropertyChanged?.Invoke(this, new(nameof(this.Name)));
    }
  } = string.Empty;

  public event PropertyChangedEventHandler? PropertyChanged;
}

/// <summary>A bool the check box binds.</summary>
[Bindable]
internal partial class BoundToggle : ObservableObject {
  public bool On {
    get => field;
    set => this.SetProperty(ref field, value);
  }
}

/// <summary>Two teams, each with its members.</summary>
internal sealed class BoundRoster {
  public List<BoundTeam> Teams { get; } = [new() { Members = [new() { Name = "Ada" }] }, new() { Members = [new() { Name = "Edsger" }] }];
}

/// <summary>A team, whose members list a related currency reaches.</summary>
[Bindable]
internal partial class BoundTeam {
  public List<BoundCustomer> Members { get; set; } = [];
}

/// <summary>
/// #469: Windows Forms simple binding — <see cref="Control.DataBindings"/>, <see cref="Binding"/> with its update
/// modes, formatting and events, <see cref="BindingContext"/> and the currencies — reflection-free, through the
/// <c>[Bindable]</c> lookup or compiled members.
/// </summary>
[TestFixture]
internal sealed class DataBindingsTests {
  private static readonly NumberFormatInfo _Dollars = Dollars();

  private static NumberFormatInfo Dollars() {
    var format = (NumberFormatInfo)NumberFormatInfo.InvariantInfo.Clone();
    format.CurrencySymbol = "$";
    return format;
  }

  private static List<BoundCustomer> Customers() => [
    new() { Name = "Ada", Age = 36, Balance = 3.5m },
    new() { Name = "Grace", Age = 85, Balance = 12m },
    new() { Name = "Linus", Age = 28 },
  ];

  /// <summary>A text box on a form, so it can be validated.</summary>
  private static TextBox BoxOnForm() {
    var box = new TextBox();
    new Form().Controls.Add(box);
    return box;
  }

  /// <summary>Validates <paramref name="control"/> the way leaving it does.</summary>
  private static bool Validate(Control control) => control.FindForm()!.ValidateChildren(ValidationConstraints.None);

  // --- Acceptance: the corpus shape ------------------------------------------------------------------

  [Test]
  public void Two_text_boxes_bound_to_a_binding_source_follow_its_current_item_and_each_other() {
    var source = new BindingSource { DataSource = Customers() };
    var first = new TextBox();
    var second = new TextBox();
    first.DataBindings.Add("Text", source, "Name", true, DataSourceUpdateMode.OnPropertyChanged);
    second.DataBindings.Add("Text", source, "Name", true, DataSourceUpdateMode.OnPropertyChanged);
    var completed = new List<BindingCompleteContext>();
    source.BindingComplete += (_, e) => {
      completed.Add(e.BindingCompleteContext);
      if (e.BindingCompleteContext == BindingCompleteContext.DataSourceUpdate && e.Exception is null)
        e.Binding!.BindingManagerBase!.EndCurrentEdit();
    };

    source.MoveNext();
    Assert.Multiple(() => {
      Assert.That(first.Text, Is.EqualTo("Grace"));
      Assert.That(second.Text, Is.EqualTo("Grace"));
    });

    first.Text = "Hopper";
    Assert.Multiple(() => {
      Assert.That(((BoundCustomer)source.Current!).Name, Is.EqualTo("Hopper"));
      Assert.That(second.Text, Is.EqualTo("Hopper"));
      Assert.That(completed, Does.Contain(BindingCompleteContext.DataSourceUpdate).And.Contain(BindingCompleteContext.ControlUpdate));
    });
  }

  // --- Update modes ----------------------------------------------------------------------------------

  [Test]
  public void A_plain_object_is_shown_and_its_changes_follow() {
    var customer = Customers()[0];
    var box = new TextBox();
    box.DataBindings.Add("Text", customer, "Name");

    Assert.That(box.Text, Is.EqualTo("Ada"));
    customer.Name = "Augusta";
    Assert.That(box.Text, Is.EqualTo("Augusta"));
  }

  [Test]
  public void OnPropertyChanged_writes_every_edit_back() {
    var customer = Customers()[0];
    var box = new TextBox();
    box.DataBindings.Add("Text", customer, "Name", false, DataSourceUpdateMode.OnPropertyChanged);

    box.Text = "Lovelace";

    Assert.That(customer.Name, Is.EqualTo("Lovelace"));
  }

  [Test]
  public void OnValidation_writes_back_only_when_the_control_validates() {
    var customer = Customers()[0];
    var box = BoxOnForm();
    box.DataBindings.Add("Text", customer, "Name");

    box.Text = "Lovelace";
    Assert.That(customer.Name, Is.EqualTo("Ada"), "not before validation");

    Validate(box);
    Assert.That(customer.Name, Is.EqualTo("Lovelace"));
  }

  [Test]
  public void Never_writes_back_only_through_WriteValue() {
    var customer = Customers()[0];
    var box = BoxOnForm();
    var binding = box.DataBindings.Add("Text", customer, "Name", false, DataSourceUpdateMode.Never);

    box.Text = "Lovelace";
    Validate(box);
    Assert.That(customer.Name, Is.EqualTo("Ada"));

    binding.WriteValue();
    Assert.That(customer.Name, Is.EqualTo("Lovelace"));
  }

  [Test]
  public void ControlUpdateMode_Never_shows_the_source_only_through_ReadValue() {
    var customer = Customers()[0];
    var box = new TextBox { Text = "typed" };
    var binding = new Binding("Text", customer, "Name") { ControlUpdateMode = ControlUpdateMode.Never };
    box.DataBindings.Add(binding);

    Assert.That(customer.Name, Is.EqualTo("typed"), "a control that is never updated writes its value at bind time");
    customer.Name = "Grace";
    Assert.That(box.Text, Is.EqualTo("typed"));

    binding.ReadValue();
    Assert.That(box.Text, Is.EqualTo("Grace"));
  }

  [Test]
  public void DefaultDataSourceUpdateMode_applies_to_the_bindings_added_by_name() {
    var customer = Customers()[0];
    var box = new TextBox();
    box.DataBindings.DefaultDataSourceUpdateMode = DataSourceUpdateMode.OnPropertyChanged;

    var binding = box.DataBindings.Add("Text", customer, "Name");
    box.Text = "Lovelace";

    Assert.Multiple(() => {
      Assert.That(binding.DataSourceUpdateMode, Is.EqualTo(DataSourceUpdateMode.OnPropertyChanged));
      Assert.That(customer.Name, Is.EqualTo("Lovelace"));
    });
  }

  // --- Conversion, Format and Parse ------------------------------------------------------------------

  [Test]
  public void Without_formatting_a_number_round_trips_through_text() {
    var customer = Customers()[0];
    var box = new TextBox();
    box.DataBindings.Add("Text", customer, "Age", false, DataSourceUpdateMode.OnPropertyChanged);

    Assert.That(box.Text, Is.EqualTo("36"));
    box.Text = "37";
    Assert.That(customer.Age, Is.EqualTo(37));
  }

  [Test]
  public void Without_formatting_a_value_that_does_not_parse_is_put_back() {
    var customer = Customers()[0];
    var box = BoxOnForm();
    box.DataBindings.Add("Text", customer, "Age");

    box.Text = "old";
    Assert.That(Validate(box), Is.True, "nothing cancels");

    Assert.Multiple(() => {
      Assert.That(customer.Age, Is.EqualTo(36));
      Assert.That(box.Text, Is.EqualTo("36"));
    });
  }

  [Test]
  public void FormatString_and_FormatInfo_format_and_parse_the_value() {
    var customer = Customers()[0];
    var box = BoxOnForm();
    box.DataBindings.Add("Text", customer, "Balance", true, DataSourceUpdateMode.OnValidation, null, "C2", _Dollars);

    Assert.That(box.Text, Is.EqualTo("$3.50"));
    box.Text = "$4.25";
    Validate(box);
    Assert.Multiple(() => {
      Assert.That(customer.Balance, Is.EqualTo(4.25m));
      Assert.That(box.Text, Is.EqualTo("$4.25"), "reformatted after the write");
    });
  }

  [Test]
  public void NullValue_stands_for_null_both_ways() {
    var customer = Customers()[0];
    var box = new TextBox();
    box.DataBindings.Add("Text", customer, "Nickname", true, DataSourceUpdateMode.OnPropertyChanged, "(none)");

    Assert.That(box.Text, Is.EqualTo("(none)"));
    box.Text = "Countess";
    Assert.That(customer.Nickname, Is.EqualTo("Countess"));
    box.Text = "(none)";
    Assert.That(customer.Nickname, Is.Null);
  }

  [Test]
  public void Format_and_Parse_handlers_convert_the_value() {
    var customer = Customers()[0];
    var box = new TextBox();
    var binding = new Binding("Text", customer, "Name", true, DataSourceUpdateMode.OnPropertyChanged);
    binding.Format += (_, e) => e.Value = ((string)e.Value!).ToUpperInvariant();
    binding.Parse += (_, e) => e.Value = ((string)e.Value!).ToLowerInvariant();
    box.DataBindings.Add(binding);

    Assert.That(box.Text, Is.EqualTo("ADA"));
    box.Text = "GRACE";
    Assert.That(customer.Name, Is.EqualTo("grace"));
  }

  [Test]
  public void With_formatting_a_value_that_does_not_parse_cancels_validation_and_reports_the_exception() {
    var customer = Customers()[0];
    var box = BoxOnForm();
    var binding = box.DataBindings.Add("Text", customer, "Age", true);
    BindingCompleteEventArgs? reported = null;
    binding.BindingComplete += (_, e) => reported = e;

    box.Text = "old";
    var valid = Validate(box);

    Assert.Multiple(() => {
      Assert.That(valid, Is.False, "the focus stays on the control");
      Assert.That(customer.Age, Is.EqualTo(36));
      Assert.That(box.Text, Is.EqualTo("old"), "the typed text is kept for correcting");
      Assert.That(reported!.BindingCompleteState, Is.EqualTo(BindingCompleteState.Exception));
      Assert.That(reported.BindingCompleteContext, Is.EqualTo(BindingCompleteContext.DataSourceUpdate));
      Assert.That(reported.Exception, Is.InstanceOf<FormatException>());
    });
  }

  [Test]
  public void A_validation_error_of_the_source_is_reported_as_a_data_error() {
    var customer = Customers()[0];
    var box = new TextBox();
    var binding = box.DataBindings.Add("Text", customer, "Name", true, DataSourceUpdateMode.OnPropertyChanged);
    BindingCompleteEventArgs? reported = null;
    binding.BindingComplete += (_, e) => reported = e;
    customer.Report(nameof(customer.Name), "Too short");

    box.Text = "A";

    Assert.Multiple(() => {
      Assert.That(reported!.BindingCompleteState, Is.EqualTo(BindingCompleteState.DataError));
      Assert.That(reported.ErrorText, Is.EqualTo("Too short"));
      Assert.That(customer.Name, Is.EqualTo("A"), "a data error does not stop the write");
    });
  }

  [Test]
  public void A_check_box_binds_Checked_and_a_numeric_up_down_Value() {
    var flag = new BoundToggle { On = true };
    var box = new CheckBox();
    box.DataBindings.Add("Checked", flag, "On", false, DataSourceUpdateMode.OnPropertyChanged);
    var customer = Customers()[0];
    var spinner = new NumericUpDown { Maximum = 200 };
    spinner.DataBindings.Add("Value", customer, "Age", false, DataSourceUpdateMode.OnPropertyChanged);

    Assert.Multiple(() => {
      Assert.That(box.Checked, Is.True);
      Assert.That(spinner.Value, Is.EqualTo(36m));
    });

    box.Checked = false;
    spinner.Value = 40m;
    Assert.Multiple(() => {
      Assert.That(flag.On, Is.False);
      Assert.That(customer.Age, Is.EqualTo(40));
    });
  }

  // --- Currency ---------------------------------------------------------------------------------------

  [Test]
  public void Controls_bound_to_the_same_list_on_one_form_share_its_position() {
    var customers = Customers();
    var form = new Form();
    var name = new TextBox();
    var age = new TextBox();
    form.Controls.Add(name);
    form.Controls.Add(age);
    name.DataBindings.Add("Text", customers, "Name");
    age.DataBindings.Add("Text", customers, "Age");

    var currency = form.BindingContext![customers];
    currency.Position = 1;

    Assert.Multiple(() => {
      Assert.That(currency, Is.InstanceOf<CurrencyManager>());
      Assert.That(currency.Count, Is.EqualTo(3));
      Assert.That(currency.Current, Is.SameAs(customers[1]));
      Assert.That(name.Text, Is.EqualTo("Grace"));
      Assert.That(age.Text, Is.EqualTo("85"));
      Assert.That(currency.Bindings, Has.Count.EqualTo(2));
    });
  }

  [Test]
  public void A_control_bound_before_it_is_added_follows_the_form_currency_afterwards() {
    var customers = Customers();
    var form = new Form();
    var box = new TextBox();
    box.DataBindings.Add("Text", customers, "Name");
    var panel = new Panel();
    panel.Controls.Add(box);
    form.Controls.Add(panel);

    form.BindingContext![customers].Position = 2;

    Assert.That(box.Text, Is.EqualTo("Linus"));
  }

  [Test]
  public void A_container_with_a_context_of_its_own_has_its_own_currency() {
    var customers = Customers();
    var form = new Form();
    var panel = new Panel { BindingContext = new BindingContext() };
    var inside = new TextBox();
    var outside = new TextBox();
    panel.Controls.Add(inside);
    form.Controls.Add(panel);
    form.Controls.Add(outside);
    var changed = 0;
    inside.BindingContextChanged += (_, _) => ++changed;
    inside.DataBindings.Add("Text", customers, "Name");
    outside.DataBindings.Add("Text", customers, "Name");

    panel.BindingContext[customers].Position = 1;

    Assert.Multiple(() => {
      Assert.That(inside.Text, Is.EqualTo("Grace"));
      Assert.That(outside.Text, Is.EqualTo("Ada"));
    });

    panel.BindingContext = form.BindingContext;
    Assert.Multiple(() => {
      Assert.That(changed, Is.EqualTo(1));
      Assert.That(inside.Text, Is.EqualTo("Ada"), "bound again through the form's currency");
    });
  }

  [Test]
  public void A_currency_raises_its_events_and_moves_its_bindings() {
    var source = new BindingSource { DataSource = Customers() };
    var currency = source.CurrencyManager;
    var events = new List<string>();
    currency.PositionChanged += (_, _) => events.Add("position");
    currency.CurrentChanged += (_, _) => events.Add("current");
    currency.CurrentItemChanged += (_, _) => events.Add("item");

    currency.Position = 2;

    Assert.Multiple(() => {
      Assert.That(events, Is.EqualTo(new[] { "position", "current", "item" }));
      Assert.That(currency.Current, Is.SameAs(source.Current));
      Assert.That(currency.List, Is.SameAs(source.List));
      Assert.That(new BindingContext()[source], Is.SameAs(currency), "a binding source is its own currency in any context");
    });
  }

  [Test]
  public void EndCurrentEdit_writes_the_pending_values_and_ends_the_item_edit() {
    var item = new BoundEditable { Name = "Ada" };
    var source = new BindingSource { DataSource = new List<BoundEditable> { item } };
    var box = new TextBox();
    box.DataBindings.Add("Text", source, "Name");

    box.Text = "Grace";
    source.CurrencyManager.EndCurrentEdit();

    Assert.Multiple(() => {
      Assert.That(item.Name, Is.EqualTo("Grace"));
      Assert.That(item.Ended, Is.EqualTo(1));
    });
  }

  [Test]
  public void CancelCurrentEdit_rolls_the_item_back_and_shows_it_again() {
    var item = new BoundEditable { Name = "Ada" };
    var source = new BindingSource { DataSource = new List<BoundEditable> { item } };
    var box = new TextBox();
    box.DataBindings.Add("Text", source, "Name", false, DataSourceUpdateMode.OnPropertyChanged);
    item.BeginEdit();

    box.Text = "Grace";
    source.CurrencyManager.CancelCurrentEdit();

    Assert.Multiple(() => {
      Assert.That(item.Name, Is.EqualTo("Ada"));
      Assert.That(box.Text, Is.EqualTo("Ada"));
    });
  }

  [Test]
  public void Refresh_shows_a_change_the_item_did_not_report() {
    var people = new List<BindablePerson> { new() { Name = "Ada" } };
    var form = new Form();
    var box = new TextBox();
    form.Controls.Add(box);
    box.DataBindings.Add("Text", people, "Name");

    people[0].Name = "Grace";
    Assert.That(box.Text, Is.EqualTo("Ada"), "BindablePerson does not notify");
    ((CurrencyManager)form.BindingContext![people]).Refresh();

    Assert.That(box.Text, Is.EqualTo("Grace"));
  }

  [Test]
  public void A_single_object_has_a_property_manager() {
    var customer = Customers()[0];
    var manager = new BindingContext()[customer];

    Assert.Multiple(() => {
      Assert.That(manager, Is.InstanceOf<PropertyManager>());
      Assert.That(manager.Current, Is.SameAs(customer));
      Assert.That(manager.Count, Is.EqualTo(1));
      Assert.That(manager.AddNew, Throws.InstanceOf<NotSupportedException>());
    });
  }

  [Test]
  public void A_related_currency_follows_the_parent_item() {
    var team = new BoundRoster();
    var context = new BindingContext();
    var parent = context[team.Teams];
    var members = context[team.Teams, "Members"];

    Assert.That(members.Current, Is.SameAs(team.Teams[0].Members[0]));
    parent.Position = 1;
    Assert.That(members.Current, Is.SameAs(team.Teams[1].Members[0]));
  }

  // --- Paths and change conventions ------------------------------------------------------------------

  [Test]
  public void A_nested_path_is_followed_and_re_followed_when_an_object_on_it_is_replaced() {
    var customer = new BoundCustomer { Address = new() { City = "London" } };
    var box = new TextBox();
    box.DataBindings.Add("Text", customer, "Address.City", false, DataSourceUpdateMode.OnPropertyChanged);

    Assert.That(box.Text, Is.EqualTo("London"));
    customer.Address.City = "Paris";
    Assert.That(box.Text, Is.EqualTo("Paris"));
    var old = customer.Address;
    customer.Address = new() { City = "Rome" };
    Assert.That(box.Text, Is.EqualTo("Rome"));
    old.City = "Ignored";
    Assert.That(box.Text, Is.EqualTo("Rome"), "the replaced object is no longer observed");
    box.Text = "Berlin";
    Assert.That(customer.Address.City, Is.EqualTo("Berlin"));
  }

  [Test]
  public void The_NameChanged_convention_reports_a_change_without_INotifyPropertyChanged() {
    var gadget = new BoundGadget { Label = "On" };
    var box = new TextBox();
    box.DataBindings.Add("Text", gadget, "Label");

    gadget.Label = "Off";

    Assert.That(box.Text, Is.EqualTo("Off"));
  }

  [Test]
  public void One_control_property_can_be_bound_to_another_controls() {
    var source = new TextBox { Text = "mirror" };
    var label = new Label();
    label.DataBindings.Add("Text", source, "Text");

    source.Text = "changed";

    Assert.That(label.Text, Is.EqualTo("changed"));
  }

  [Test]
  public void Binding_to_the_current_item_itself_shows_it() {
    var source = new BindingSource { DataSource = new List<string> { "red", "green" } };
    var box = new TextBox();
    box.DataBindings.Add("Text", source, "");

    source.MoveNext();

    Assert.That(box.Text, Is.EqualTo("green"));
  }

  // --- Compiled members -------------------------------------------------------------------------------

  [Test]
  public void Compiled_members_bind_a_class_the_generator_does_not_serve() {
    var person = new PlainPerson { Name = "Ada" };
    var box = new TextBox();
    box.DataBindings.Add(new Binding("Text", person, "Name", false, DataSourceUpdateMode.OnPropertyChanged) {
      MemberPath = [BindableMember.Create<PlainPerson, string>("Name", static p => p.Name, static (p, v) => p.Name = v)],
    });

    Assert.That(box.Text, Is.EqualTo("Ada"));
    person.Name = "Grace";
    Assert.That(box.Text, Is.EqualTo("Grace"));
    box.Text = "Linus";
    Assert.That(person.Name, Is.EqualTo("Linus"));
  }

  [Test]
  public void A_compiled_control_property_binds_one_the_control_lookup_does_not_know() {
    var customer = Customers()[0];
    var box = new TextBox();
    box.DataBindings.Add(new Binding("AccessibleName", customer, "Name") {
      PropertyMember = BindableMember.Create<TextBox, string?>("AccessibleName", static c => c.AccessibleName, static (c, v) => c.AccessibleName = v),
    });

    Assert.That(box.AccessibleName, Is.EqualTo("Ada"));
  }

  [Test]
  public void Compiled_members_bind_DataTable_columns() {
    var table = new DataTable();
    table.Columns.Add("Beverage", typeof(string));
    table.Rows.Add("coffee");
    table.Rows.Add("tea");
    var source = new BindingSource { DataSource = table };
    var box = new TextBox();
    box.DataBindings.Add(new Binding("Text", source, "Beverage", true, DataSourceUpdateMode.OnPropertyChanged) {
      MemberPath = [BindableMember.Create<DataRowView, object?>("Beverage", static r => r["Beverage"], static (r, v) => r["Beverage"] = v)],
    });

    Assert.That(box.Text, Is.EqualTo("coffee"));
    source.MoveNext();
    Assert.That(box.Text, Is.EqualTo("tea"));
    box.Text = "milk";
    source.EndEdit();
    Assert.That(table.Rows[1]["Beverage"], Is.EqualTo("milk"));
  }

  [Test]
  public void Compiled_members_bind_a_DataSet_tables_current_row() {
    var set = new DataSet();
    var table = set.Tables.Add("Menu");
    table.Columns.Add("Beverage", typeof(string));
    table.Rows.Add("coffee");
    table.Rows.Add("tea");
    var box = BoxOnForm();
    box.DataBindings.Add(new Binding("Text", set, "Menu.Beverage") {
      MemberPath = [
        BindableMember.Create<DataSet, DataTable>("Menu", static s => s.Tables["Menu"]!),
        BindableMember.Create<DataRowView, object?>("Beverage", static r => r["Beverage"], static (r, v) => r["Beverage"] = v),
      ],
    });

    Assert.That(box.Text, Is.EqualTo("coffee"));
    Assert.That(box.DataBindings["Text"]!.BindingManagerBase, Is.InstanceOf<PropertyManager>(), "a source of lists has no current item of its own");
    ((CurrencyManager)box.BindingContext![table]).Position = 1;
    Assert.That(box.Text, Is.EqualTo("tea"), "the table's currency moves the row");
  }

  [Test]
  public void A_member_path_of_the_wrong_length_is_rejected()
    => Assert.That(() => new Binding("Text", new PlainPerson(), "A.B") { MemberPath = [BindableMember.Create<PlainPerson, string>("Name", static p => p.Name)] },
      Throws.ArgumentException);

  // --- The collection --------------------------------------------------------------------------------

  [Test]
  public void Remove_and_Clear_let_the_source_go() {
    var customer = Customers()[0];
    var box = new TextBox();
    var name = box.DataBindings.Add("Text", customer, "Name");
    box.DataBindings.Add("Tag", customer, "Age");

    Assert.That(box.DataBindings["text"], Is.SameAs(name), "found ignoring case");
    box.DataBindings.Remove(name);
    customer.Name = "Grace";
    Assert.Multiple(() => {
      Assert.That(box.Text, Is.EqualTo("Ada"));
      Assert.That(name.Control, Is.Null);
      Assert.That(name.IsBinding, Is.False);
      Assert.That(box.DataBindings, Has.Count.EqualTo(1));
    });

    box.DataBindings.Clear();
    customer.Age = 1;
    Assert.Multiple(() => {
      Assert.That(box.DataBindings, Is.Empty);
      Assert.That(box.Tag, Is.EqualTo(36));
    });
  }

  [Test]
  public void A_property_bound_twice_or_a_binding_of_another_control_is_rejected() {
    var customer = Customers()[0];
    var box = new TextBox();
    var binding = box.DataBindings.Add("Text", customer, "Name");

    Assert.Multiple(() => {
      Assert.That(() => box.DataBindings.Add("Text", customer, "Nickname"), Throws.ArgumentException);
      Assert.That(() => new TextBox().DataBindings.Add(binding), Throws.ArgumentException);
    });
  }

  [Test]
  public void A_name_that_resolves_nowhere_throws_at_the_call_that_named_it() {
    var box = new TextBox();

    Assert.Multiple(() => {
      Assert.That(() => box.DataBindings.Add("Text", Customers()[0], "Missing"), Throws.ArgumentException.With.Message.Contains("[Bindable]"));
      Assert.That(() => box.DataBindings.Add("Nonsense", Customers()[0], "Name"), Throws.ArgumentException);
      Assert.That(box.DataBindings, Is.Empty);
    });
  }

  [Test]
  public void Add_by_name_takes_compiled_members_and_returns_the_binding() {
    var table = new DataTable();
    table.Columns.Add("Beverages");
    table.Rows.Add("coffee");
    var box = new TextBox();
    var form = new Form();
    form.Controls.Add(box);
    var member = BindableMember.Create("Beverages", static (DataRowView o) => o["Beverages"], static (o, v) => o["Beverages"] = v);
    var accessible = BindableMember.Create("AccessibleName", static (TextBox c) => c.AccessibleName, static (c, v) => c.AccessibleName = v);

    var binding = box.DataBindings.Add("AccessibleName", table, "Beverages", memberPath: [member], propertyMember: accessible);

    Assert.Multiple(() => {
      Assert.That(box.AccessibleName, Is.EqualTo("coffee"));
      Assert.That(binding.MemberPath, Is.EqualTo(new[] { member }));
      Assert.That(binding.PropertyMember, Is.SameAs(accessible));
      Assert.That(box.DataBindings, Is.EqualTo(new[] { binding }));
    });
  }
}
