using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms.Tests;

/// <summary>A tool a strip item binds to.</summary>
[Bindable]
internal partial class BoundTool : ObservableObject {
  public string Caption {
    get => field;
    set => this.SetProperty(ref field, value);
  } = string.Empty;

  public bool On {
    get => field;
    set => this.SetProperty(ref field, value);
  }
}

/// <summary>
/// #626: a strip item is a bindable component, as in Windows Forms: <see cref="ToolStripItem.DataBindings"/> binds its
/// properties, through the <see cref="ToolStripItem.BindingContext"/> of the strip that hosts it, without reflection.
/// </summary>
[TestFixture]
internal sealed class ToolStripItemDataBindingsTests {
  private static ObservableList<BoundTool> Tools() => [new() { Caption = "Cut", On = true }, new() { Caption = "Copy" }];

  [Test]
  public void A_button_shows_the_current_items_member_and_follows_the_source() {
    var source = new BindingSource { DataSource = Tools() };
    var button = new ToolStripButton();
    var strip = new ToolStrip();
    strip.Items.Add(button);
    new Form().Controls.Add(strip);

    var binding = button.DataBindings.Add("Text", source, "Caption");
    source.MoveNext();

    Assert.Multiple(() => {
      Assert.That(button.Text, Is.EqualTo("Copy"));
      Assert.That(binding.BindableComponent, Is.SameAs(button));
      Assert.That(binding.Control, Is.Null, "a strip item is no control");
      Assert.That(button.DataBindings.BindableComponent, Is.SameAs(button));
      Assert.That(binding.IsBinding, Is.True);
    });
  }

  [Test]
  public void Checked_writes_back_on_property_change() {
    var tools = Tools();
    var source = new BindingSource { DataSource = tools };
    var button = new ToolStripButton();
    new ToolStrip().Items.Add(button);

    button.DataBindings.Add("Checked", source, "On", false, DataSourceUpdateMode.OnPropertyChanged);
    Assert.That(button.Checked, Is.True);

    button.Checked = false;

    Assert.That(tools[0].On, Is.False);
  }

  [Test]
  public void A_menu_item_in_a_drop_down_binds_through_the_menus_context() {
    var tools = Tools();
    var form = new Form();
    var menu = new MenuStrip();
    var edit = new ToolStripMenuItem("Edit");
    var cut = new ToolStripMenuItem();
    edit.DropDownItems.Add(cut);
    menu.Items.Add(edit);
    form.Controls.Add(menu);
    var box = new TextBox();
    form.Controls.Add(box);

    cut.DataBindings.Add("Text", tools, "Caption");
    box.DataBindings.Add("Text", tools, "Caption");
    form.BindingContext![tools].Position = 1;

    Assert.Multiple(() => {
      Assert.That(cut.BindingContext, Is.SameAs(form.BindingContext));
      Assert.That(cut.Text, Is.EqualTo("Copy"), "the form's currency, which the text box follows too");
      Assert.That(box.Text, Is.EqualTo("Copy"));
    });
  }

  [Test]
  public void An_item_bound_before_its_strip_joins_the_form_follows_the_forms_currency() {
    var tools = Tools();
    var button = new ToolStripButton();
    var strip = new ToolStrip();
    strip.Items.Add(button);
    button.DataBindings.Add("Text", tools, "Caption");
    var form = new Form();

    form.Controls.Add(strip);
    form.BindingContext![tools].Position = 1;

    Assert.That(button.Text, Is.EqualTo("Copy"));
  }

  [Test]
  public void An_own_context_is_kept_and_reported() {
    var button = new ToolStripButton();
    var strip = new ToolStrip();
    strip.Items.Add(button);
    var changed = 0;
    button.BindingContextChanged += (_, _) => ++changed;
    var own = new BindingContext();

    button.BindingContext = own;
    button.BindingContext = own;

    Assert.Multiple(() => {
      Assert.That(button.BindingContext, Is.SameAs(own));
      Assert.That(strip.BindingContext, Is.Not.SameAs(own));
      Assert.That(changed, Is.EqualTo(1));
    });
  }

  [Test]
  public void An_item_on_no_strip_binds_through_a_context_of_its_own() {
    var button = new ToolStripButton();

    button.DataBindings.Add("Text", new BoundTool { Caption = "Paste" }, "Caption");

    Assert.Multiple(() => {
      Assert.That(button.Text, Is.EqualTo("Paste"));
      Assert.That(button.BindingContext, Is.Not.Null);
    });
  }

  private static (ContextMenuStrip Menu, ToolStripMenuItem First, ToolStripMenuItem Second, ToolStripMenuItem Nested) BoundContextMenu(object tools) {
    var menu = new ContextMenuStrip();
    ToolStripMenuItem first = new(), second = new(), nested = new();
    menu.Items.Add(first);
    menu.Items.Add(second);
    second.DropDownItems.Add(nested);
    foreach (var item in new[] { first, second, nested })
      item.DataBindings.Add("Text", tools, "Caption");
    return (menu, first, second, nested);
  }

  [Test]
  public void Given_AContextMenu_When_TheCurrencyMoves_Then_AllItsItemsFollow() {
    var tools = Tools();
    var (menu, first, second, nested) = BoundContextMenu(tools);

    menu.BindingContext![tools].Position = 1;

    Assert.Multiple(() => {
      Assert.That(first.BindingContext, Is.SameAs(menu.BindingContext));
      Assert.That(second.BindingContext, Is.SameAs(menu.BindingContext));
      Assert.That(nested.BindingContext, Is.SameAs(menu.BindingContext));
      Assert.That(new[] { first.Text, second.Text, nested.Text }, Is.All.EqualTo("Copy"));
    });
  }

  [Test]
  public void Given_AContextMenu_When_ItTakesTheFormsContext_Then_ItsItemsRebindAndAreTold() {
    var tools = Tools();
    var (menu, first, _, nested) = BoundContextMenu(tools);
    var form = new Form();
    form.BindingContext![tools].Position = 1;
    var told = 0;
    menu.BindingContextChanged += (_, _) => ++told;
    nested.BindingContextChanged += (_, _) => ++told;

    menu.BindingContext = form.BindingContext;
    menu.BindingContext = form.BindingContext;

    Assert.Multiple(() => {
      Assert.That(first.Text, Is.EqualTo("Copy"));
      Assert.That(nested.Text, Is.EqualTo("Copy"));
      Assert.That(told, Is.EqualTo(2), "the menu and the nested item, once each");
    });
  }

  [Test]
  public void Given_AContextMenu_When_AnItemOnAFormOwnsIt_Then_ItsItemsFollowTheFormUntilItIsLetGo() {
    var tools = Tools();
    var (menu, first, _, nested) = BoundContextMenu(tools);
    var strip = new ToolStrip();
    var button = new ToolStripDropDownButton();
    strip.Items.Add(button);
    var form = new Form();
    form.Controls.Add(strip);
    form.BindingContext![tools].Position = 1;

    button.DropDown = menu;
    Assert.That(new[] { first.Text, nested.Text }, Is.All.EqualTo("Copy"));

    button.DropDown = null!;
    Assert.Multiple(() => {
      Assert.That(menu.BindingContext, Is.Not.SameAs(form.BindingContext));
      Assert.That(first.BindingContext, Is.SameAs(menu.BindingContext));
      Assert.That(first.Text, Is.EqualTo("Cut"), "a context of the menu's own again, at the first tool");
    });
  }

  [Test]
  public void Given_ADropDownWithItsOwnContext_When_TheStripsChanges_Then_ItsItemsKeepIt() {
    var tools = Tools();
    var own = new BindingContext();
    var item = new ToolStripMenuItem();
    var edit = new ToolStripMenuItem("Edit");
    edit.DropDownItems.Add(item);
    edit.DropDown.BindingContext = own;
    item.DataBindings.Add("Text", tools, "Caption");
    var menu = new MenuStrip();
    menu.Items.Add(edit);
    var form = new Form { BindingContext = new() };
    form.BindingContext[tools].Position = 1;

    form.Controls.Add(menu);

    Assert.That((item.BindingContext, item.Text), Is.EqualTo((own, "Cut")));
  }

  [Test]
  public void Removing_the_binding_lets_the_item_go() {
    var tool = new BoundTool { Caption = "Cut" };
    var button = new ToolStripButton();
    var binding = button.DataBindings.Add("Text", tool, "Caption");

    button.DataBindings.Remove(binding);
    tool.Caption = "Copy";

    Assert.Multiple(() => {
      Assert.That(button.Text, Is.EqualTo("Cut"));
      Assert.That(button.DataBindings, Is.Empty);
      Assert.That(binding.BindableComponent, Is.Null);
    });
  }
}
