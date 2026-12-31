using System.ComponentModel;
using System.Drawing;
using System.Globalization;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #1009: a row whose value has properties of its own opens into child rows. The parts come from built-in knowledge
/// of the toolkit's value types, a generated or hand-written description, or the value's own descriptors.
/// </summary>
[TestFixture]
internal sealed partial class PropertyGridExpandTests {
  // The headless theme: rows are 22 px. One category header is line 0, the first row line 1.
  private const int _Line = 22;

  private CultureInfo _before = CultureInfo.CurrentCulture;

  [SetUp]
  public void UseTheInvariantCulture() {
    _before = CultureInfo.CurrentCulture;
    CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
  }

  [TearDown]
  public void RestoreTheCulture() => CultureInfo.CurrentCulture = _before;

  private sealed class Model {
    public Size Size = new(10, 20);
    public Padding Padding = new(3);
    public Font Font = new("Segoe UI", 9f);
    public string Name = "Widget";
    public Address? Address = new() { Street = "Main", Inner = new() { Street = "Side" } };
  }

  /// <summary>A hand-written description, as the generator writes one.</summary>
  private sealed class Address : IGridEditable {
    public string Street = "";
    public Point At;
    public Address? Inner;

    public void PopulateGrid(PropertyGrid grid) {
      grid.AddRow("Street", () => this.Street, v => this.Street = v);
      grid.AddRow("At", () => this.At, v => this.At = v);
      grid.AddRow("Inner", () => this.Inner, v => this.Inner = v);
    }
  }

  private enum Shade {
    Light,
    Dark,
  }

  [Flags]
  private enum Sides {
    None = 0,
    Left = 1,
    Right = 2,
  }

  private sealed partial class Pen : IBindableItem {
    private static readonly BindableMember[] _Members = [
      BindableMember.Create<Pen, int>("Width", static p => p.Width, static (p, v) => p.Width = v, displayName: "Line width"),
      BindableMember.Create<Pen, Shade>("Shade", static p => p.Shade, static (p, v) => p.Shade = v),
      BindableMember.Create<Pen, Sides>("Sides", static p => p.Sides, static (p, v) => p.Sides = v),
      BindableMember.Create<Pen, Size>("Tip", static p => p.Tip, static (p, v) => p.Tip = v),
      BindableMember.Create<Pen, int>("Fixed", static _ => 7),
      BindableMember.Create<Pen, int>("Hidden", static _ => 7, browsable: false),
    ];

    public int Width = 1;
    public Shade Shade;
    public Sides Sides;
    public Size Tip = new(1, 2);

    public Func<object?, object?>? FindMember(string memberName) => null;

    public IReadOnlyList<BindableMember> GetBindableMembers() => _Members;
  }

  private sealed class Bag : CustomTypeDescriptor {
    public readonly Dictionary<string, object?> Values = new() { ["Port"] = 80, ["Host"] = "localhost" };

    public override PropertyDescriptorCollection GetProperties() => new([new Entry("Port", typeof(int)), new Entry("Host", typeof(string))]);

    private sealed class Entry(string name, Type type) : PropertyDescriptor(name, null) {
      public override Type ComponentType => typeof(Bag);
      public override bool IsReadOnly => false;
      public override Type PropertyType => type;
      public override string Description => "The " + this.Name;
      public override bool CanResetValue(object component) => type == typeof(int);
      public override object? GetValue(object? component) => ((Bag)component!).Values[this.Name];
      public override void ResetValue(object component) => ((Bag)component).Values[this.Name] = 80;
      public override void SetValue(object? component, object? value) => ((Bag)component!).Values[this.Name] = value;
      public override bool ShouldSerializeValue(object component) => true;
    }
  }

  private static PropertyGrid Show(out HeadlessCanvasPeer canvas, Action<PropertyGrid> fill) {
    var grid = new PropertyGrid { Bounds = new(0, 0, 300, 500) };
    fill(grid);
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(grid);
    Application.Run(form, backend);
    canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single();
    return grid;
  }

  private static PropertyGrid Show(Model model, out HeadlessCanvasPeer canvas) => Show(out canvas, grid => {
    grid.AddRow("Size", () => model.Size, v => model.Size = v);
    grid.AddRow("Name", () => model.Name, v => model.Name = v);
  });

  private static string[] Labels(PropertyGridRow row) => [.. row.GridItems.Select(static r => r.Label)];

  private static string[] Values(PropertyGridRow row) => [.. row.GridItems.Select(static r => r.Get())];

  private static string[] Drawn(HeadlessCanvasPeer canvas, params string[] names)
    => [.. names.Where(name => canvas.RaisePaint().Operations.Any(o => o.StartsWith("text", StringComparison.Ordinal) && o.Contains(name, StringComparison.Ordinal)))];

  [Test]
  public void Given_a_size_When_it_opens_Then_its_parts_are_rows_below_it() {
    var grid = Show(new Model(), out var canvas);
    var size = grid.Rows[0];
    var closed = Drawn(canvas, "Width", "Height");

    size.Expanded = true;

    Assert.Multiple(() => {
      Assert.That(closed, Is.Empty);
      Assert.That(size.Get(), Is.EqualTo("10, 20"));
      Assert.That(size.Expandable, Is.True);
      Assert.That(size.Expanded, Is.True);
      Assert.That(Labels(size), Is.EqualTo(new[] { "Width", "Height" }));
      Assert.That(Values(size), Is.EqualTo(new[] { "10", "20" }));
      Assert.That(size.GridItems[0].Parent, Is.SameAs(size));
      Assert.That(size.Parent, Is.Null);
      Assert.That(size.GridItems["Height"]!.Expandable, Is.False);
      Assert.That(Drawn(canvas, "Width", "Height"), Is.EqualTo(new[] { "Width", "Height" }));
      Assert.That(grid.Rows, Has.Count.EqualTo(2), "the child rows are not rows of the grid itself");
    });

    size.Expanded = false;
    Assert.That(Drawn(canvas, "Width", "Height"), Is.Empty);
  }

  [Test]
  public void Given_an_open_size_When_a_child_is_edited_Then_the_parents_value_follows_and_the_change_names_the_child() {
    var model = new Model();
    var grid = Show(model, out var canvas);
    var size = grid.Rows[0];
    size.Expanded = true;
    PropertyValueChangedEventArgs? seen = null;
    grid.PropertyValueChanged += (_, e) => seen = e;

    canvas.RaiseMouseDown(200, (2 * _Line) + 5); // Width's value
    var editor = grid.Controls.OfType<TextBox>().Single();
    editor.Text = "33";
    grid.SelectedRow = grid.Rows[1];
    canvas.RaiseMouseDown(20, _Line + 5);

    Assert.Multiple(() => {
      Assert.That(model.Size, Is.EqualTo(new Size(33, 20)));
      Assert.That(size.Get(), Is.EqualTo("33, 20"));
      Assert.That(seen, Is.Not.Null);
      Assert.That(seen!.ChangedItem, Is.SameAs(size.GridItems[0]));
      Assert.That((seen.OldValue, seen.NewValue), Is.EqualTo(("10", "33")));
      Assert.That(size.Expanded, Is.True, "still open");
    });
  }

  [Test]
  public void Given_a_padding_Then_All_sets_every_side() {
    var model = new Model();
    var grid = Show(out _, g => g.AddRow("Padding", () => model.Padding, v => model.Padding = v));
    var padding = grid.Rows[0];
    var labels = Labels(padding);

    padding.GridItems["Left"]!.Set!("8");
    var mixed = padding.GridItems["All"]!.Get();
    padding.GridItems["All"]!.Set!("5");

    Assert.Multiple(() => {
      Assert.That(labels, Is.EqualTo(new[] { "All", "Left", "Top", "Right", "Bottom" }));
      Assert.That(mixed, Is.EqualTo("-1"));
      Assert.That(model.Padding, Is.EqualTo(new Padding(5)));
    });
  }

  [Test]
  public void Given_a_font_Then_its_family_size_and_styles_are_edited_apart() {
    var model = new Model();
    var grid = Show(out _, g => g.AddRow("Font", () => model.Font, v => model.Font = v));
    var font = grid.Rows[0];
    var before = font.Get();

    font.GridItems["Name"]!.Set!("Arial");
    font.GridItems["Size"]!.Set!("12.5");
    font.GridItems["Bold"]!.Set!("True");
    font.GridItems["Underline"]!.Set!("True");

    Assert.Multiple(() => {
      Assert.That(before, Is.EqualTo("Segoe UI, 9pt"));
      Assert.That(Labels(font), Is.EqualTo(new[] { "Name", "Size", "Bold", "Italic", "Strikeout", "Underline" }));
      Assert.That(font.GridItems["Bold"]!.Editor, Is.EqualTo(PropertyGridEditor.Boolean));
      Assert.That(model.Font, Is.EqualTo(new Font("Arial", 12.5f, FontStyle.Bold | FontStyle.Underline)));
      Assert.That(font.Get(), Is.EqualTo("Arial, 12.5pt, style=Bold, Underline"));
    });
  }

  [Test]
  public void Given_the_toolkits_value_types_Then_each_has_a_text_that_reads_back() {
    static T RoundTrip<T>(T value, string text) {
      var held = value;
      var row = new PropertyGrid().AddRow("Value", () => held, v => held = v);
      Assert.That(row.Get(), Is.EqualTo(text));
      held = default!;
      row.Set!(text);
      return held;
    }

    Assert.Multiple(() => {
      Assert.That(RoundTrip(new Size(1, 2), "1, 2"), Is.EqualTo(new Size(1, 2)));
      Assert.That(RoundTrip(new SizeF(1.5f, 2), "1.5, 2"), Is.EqualTo(new SizeF(1.5f, 2)));
      Assert.That(RoundTrip(new Point(-1, 2), "-1, 2"), Is.EqualTo(new Point(-1, 2)));
      Assert.That(RoundTrip(new PointF(0.25f, 2), "0.25, 2"), Is.EqualTo(new PointF(0.25f, 2)));
      Assert.That(RoundTrip(new Rectangle(1, 2, 3, 4), "1, 2, 3, 4"), Is.EqualTo(new Rectangle(1, 2, 3, 4)));
      Assert.That(RoundTrip(new RectangleF(1, 2, 3.5f, 4), "1, 2, 3.5, 4"), Is.EqualTo(new RectangleF(1, 2, 3.5f, 4)));
      Assert.That(RoundTrip(new Padding(1, 2, 3, 4), "1, 2, 3, 4"), Is.EqualTo(new Padding(1, 2, 3, 4)));
      Assert.That(RoundTrip(new Font("Arial", 9.5f, FontStyle.Bold | FontStyle.Italic), "Arial, 9.5pt, style=Bold, Italic"),
        Is.EqualTo(new Font("Arial", 9.5f, FontStyle.Bold | FontStyle.Italic)));
    });
  }

  [Test]
  public void Given_a_culture_with_a_decimal_comma_Then_the_text_uses_its_list_separator() {
    var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
    culture.NumberFormat.NumberDecimalSeparator = ",";
    culture.NumberFormat.NumberGroupSeparator = ".";
    culture.TextInfo.ListSeparator = ";";
    CultureInfo.CurrentCulture = culture;
    var size = new SizeF(1.5f, 2);
    var row = new PropertyGrid().AddRow("Size", () => size, v => size = v);
    var text = row.Get();

    row.Set!("2,5; 3");

    Assert.Multiple(() => {
      Assert.That(text, Is.EqualTo("1,5; 2"));
      Assert.That(size, Is.EqualTo(new SizeF(2.5f, 3)));
    });
  }

  [TestCase("1")]
  [TestCase("1, 2, 3")]
  [TestCase("a, b")]
  public void Given_a_text_that_is_no_size_Then_the_value_stays_and_the_row_says_why(string text) {
    var model = new Model();
    var grid = Show(model, out var canvas);
    canvas.RaiseMouseDown(200, _Line + 5);
    grid.Controls.OfType<TextBox>().Single().Text = text;

    canvas.RaiseMouseDown(20, (2 * _Line) + 5);

    Assert.Multiple(() => {
      Assert.That(model.Size, Is.EqualTo(new Size(10, 20)));
      Assert.That(grid.Rows[0].ErrorText, Is.Not.Null.And.Not.Empty);
    });
  }

  [Test]
  public void Given_an_object_that_describes_itself_Then_its_rows_open_below_and_nest() {
    var model = new Model();
    var grid = Show(out _, g => g.AddRow("Address", () => model.Address, v => model.Address = v, category: "Contact"));
    var address = grid.Rows[0];
    address.Expanded = true;
    var inner = address.GridItems["Inner"]!;
    inner.Expanded = true;
    var at = inner.GridItems["At"]!;
    at.Expanded = true;

    at.GridItems["Y"]!.Set!("9");

    Assert.Multiple(() => {
      Assert.That(model.Address!.Inner!.At, Is.EqualTo(new Point(0, 9)));
      Assert.That(address.Set, Is.Null, "an object has no text to type");
      Assert.That(at.Parent!.Parent, Is.SameAs(address));
      Assert.That(at.Category, Is.EqualTo("Contact"), "a child belongs to its parent's category");
      Assert.That(inner.GridItems["Inner"]!.Expandable, Is.False, "there is no object to open");
      Assert.That(grid.Rows, Has.Count.EqualTo(1));
    });
  }

  [Test]
  public void Given_a_bindable_value_Then_its_generated_members_are_the_child_rows() {
    var pen = new Pen();
    var grid = Show(out _, g => g.AddRow("Pen", () => pen, v => pen = v));
    var items = grid.Rows[0].GridItems;

    items["Line width"]!.Set!("4");
    items["Shade"]!.Set!("Dark");
    items["Sides"]!.Set!("Left, Right");
    items["Tip"]!.GridItems["Width"]!.Set!("6");

    Assert.Multiple(() => {
      Assert.That(Labels(grid.Rows[0]), Is.EqualTo(new[] { "Line width", "Shade", "Sides", "Tip", "Fixed" }));
      Assert.That((pen.Width, pen.Shade, pen.Sides, pen.Tip), Is.EqualTo((4, Shade.Dark, Sides.Left | Sides.Right, new Size(6, 2))));
      Assert.That(items["Shade"]!.Editor, Is.EqualTo(PropertyGridEditor.Choice));
      Assert.That(items["Shade"]!.Choices, Is.EqualTo(new[] { "Light", "Dark" }));
      Assert.That(items["Sides"]!.Editor, Is.EqualTo(PropertyGridEditor.Flags));
      Assert.That(items["Sides"]!.Choices, Is.EqualTo(new[] { "Left", "Right" }));
      Assert.That(items["Fixed"]!.Set, Is.Null);
    });
  }

  [Test]
  public void Given_a_value_with_descriptors_of_its_own_Then_they_are_the_child_rows() {
    var bag = new Bag();
    var grid = Show(out _, g => g.AddRow("Bag", () => bag, v => bag = v));
    var port = grid.Rows[0].GridItems["Port"]!;

    port.Set!("8080");
    var set = bag.Values["Port"];
    port.Reset!();

    Assert.Multiple(() => {
      Assert.That(set, Is.EqualTo(8080));
      Assert.That(bag.Values["Port"], Is.EqualTo(80));
      Assert.That(port.Editor, Is.EqualTo(PropertyGridEditor.Number));
      Assert.That(port.Description, Is.EqualTo("The Port"));
      Assert.That(grid.Rows[0].GridItems["Host"]!.Reset, Is.Null);
    });
  }

  [Test]
  public void Given_rows_written_by_hand_Then_they_open_like_any_others() {
    var calls = 0;
    var row = new PropertyGridRow("Server", () => "db1") {
      CreateGridItems = () => {
        ++calls;
        return [new PropertyGridRow("Port", () => "80")];
      },
    };
    var grid = Show(out var canvas, g => g.AddRow(row));
    canvas.RaisePaint();
    var before = calls;

    row.Expanded = true;
    canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(before, Is.Zero, "asked for only when the row opens");
      Assert.That(calls, Is.EqualTo(1));
      Assert.That(Labels(row), Is.EqualTo(new[] { "Port" }));
      Assert.That(row.GridItems[0].Select(), Is.True);
      Assert.That(grid.SelectedRow!.Label, Is.EqualTo("Port"));
    });
  }

  [Test]
  public void Given_a_read_only_row_Then_its_parts_open_but_do_not_edit() {
    var grid = Show(out _, g => g.AddRow("Size", static () => new Size(1, 2), static _ => { }).Set = null);

    Assert.Multiple(() => {
      Assert.That(grid.Rows[0].Expandable, Is.True);
      Assert.That(grid.Rows[0].GridItems.Select(static r => r.Set), Is.All.Null);
    });
  }

  [Test]
  public void Given_a_rule_on_the_parent_Then_a_child_edit_obeys_it() {
    var model = new Model();
    var grid = Show(model, out var canvas);
    var size = grid.Rows[0];
    size.Validate = static text => text.StartsWith('0') ? "A width is needed." : null;
    size.Expanded = true;
    canvas.RaiseMouseDown(200, (2 * _Line) + 5);
    grid.Controls.OfType<TextBox>().Single().Text = "0";

    canvas.RaiseMouseDown(20, _Line + 5);

    Assert.Multiple(() => {
      Assert.That(model.Size, Is.EqualTo(new Size(10, 20)));
      Assert.That(size.GridItems[0].ErrorText, Is.EqualTo("A width is needed."));
    });
  }

  [Test]
  public void Given_a_setter_put_around_the_typed_one_Then_a_child_edit_goes_through_it() {
    var model = new Model();
    var grid = Show(model, out _);
    var size = grid.Rows[0];
    var typed = size.Set!;
    var writes = 0;
    size.Set = text => {
      ++writes;
      typed(text);
    };

    size.GridItems[1].Set!("7");

    Assert.That((model.Size, writes), Is.EqualTo((new Size(10, 7), 1)));
  }

  [Test]
  public void Given_the_pointer_Then_the_glyph_opens_and_closes_the_row() {
    var grid = Show(new Model(), out var canvas);
    var size = grid.Rows[0];

    canvas.RaiseMouseDown(8, _Line + 5);
    var opened = size.Expanded;
    canvas.RaiseMouseDown(60, _Line + 5);
    var afterName = size.Expanded;
    canvas.RaiseMouseDown(8, _Line + 5);

    Assert.Multiple(() => {
      Assert.That(opened, Is.True);
      Assert.That(afterName, Is.True, "a click on the name only selects");
      Assert.That(size.Expanded, Is.False);
      Assert.That(grid.SelectedRow, Is.SameAs(size));
    });
  }

  [Test]
  public void Given_the_arrow_keys_Then_they_open_walk_and_close_the_rows() {
    var grid = Show(new Model(), out var canvas);
    var size = grid.Rows[0];
    grid.SelectedRow = size;

    canvas.RaiseKeyDown(Keys.Right);
    var opened = size.Expanded;
    canvas.RaiseKeyDown(Keys.Right);
    var first = grid.SelectedRow;
    canvas.RaiseKeyDown(Keys.Down);
    var second = grid.SelectedRow;
    canvas.RaiseKeyDown(Keys.Left);
    var parent = grid.SelectedRow;
    canvas.RaiseKeyDown(Keys.Left);

    Assert.Multiple(() => {
      Assert.That(opened, Is.True);
      Assert.That(first, Is.SameAs(size.GridItems[0]));
      Assert.That(second, Is.SameAs(size.GridItems[1]));
      Assert.That(parent, Is.SameAs(size));
      Assert.That(size.Expanded, Is.False);
    });
  }

  [Test]
  public void Given_a_selected_child_When_its_parent_closes_Then_the_parent_is_selected() {
    var grid = Show(new Model(), out _);
    var size = grid.Rows[0];
    size.Expanded = true;
    grid.SelectedRow = size.GridItems[1];

    size.Expanded = false;

    Assert.That(grid.SelectedRow, Is.SameAs(size));
  }

  [Test]
  public void Given_a_hidden_child_When_it_is_selected_Then_its_parents_and_its_category_open() {
    var grid = Show(new Model(), out _);
    grid.CollapseAllGridItems();
    var height = grid.Rows[0].GridItems[1];

    var selected = height.Select();

    Assert.Multiple(() => {
      Assert.That(selected, Is.True);
      Assert.That(grid.SelectedRow, Is.SameAs(height));
      Assert.That(grid.Rows[0].Expanded, Is.True);
    });
  }

  [Test]
  public void Given_all_items_expand_Then_every_level_opens_once_even_where_an_object_leads_back_to_itself() {
    var model = new Model();
    model.Address!.Inner!.Inner = model.Address;
    var grid = Show(out _, g => g.AddRow("Address", () => model.Address, v => model.Address = v));

    grid.ExpandAllGridItems();
    var inner = grid.Rows[0].GridItems["Inner"]!;
    var again = inner.GridItems["Inner"]!;
    var state = (inner.Expanded, again.Expandable, again.Expanded);
    grid.CollapseAllGridItems();

    Assert.Multiple(() => {
      Assert.That(state, Is.EqualTo((true, true, false)));
      Assert.That(grid.Rows[0].Expanded, Is.False);
      Assert.That(inner.Expanded, Is.False);
    });
  }

  [Test]
  public void Given_the_same_object_selected_again_Then_open_rows_and_the_selected_child_stay() {
    var address = new Address { Street = "Main" };
    var grid = Show(out _, g => g.SelectedObject = address);
    grid.Rows[1].Expanded = true;
    grid.SelectedRow = grid.Rows[1].GridItems["Y"];

    grid.SelectedObject = address;

    Assert.Multiple(() => {
      Assert.That(grid.Rows[1].Expanded, Is.True);
      Assert.That(grid.SelectedRow, Is.SameAs(grid.Rows[1].GridItems["Y"]));
    });
  }

  [Test]
  public void Given_several_objects_Then_a_child_shows_what_they_share_and_writes_them_all() {
    var one = new Address { At = new(1, 2) };
    var two = new Address { At = new(1, 5) };
    var grid = Show(out _, g => g.SelectedObjects = [one, two]);
    var at = grid.Rows.Single(static r => r.Name == "At");
    var values = Values(at);

    at.GridItems["Y"]!.Set!("9");

    Assert.Multiple(() => {
      Assert.That(values, Is.EqualTo(new[] { "1", "" }));
      Assert.That((one.At, two.At), Is.EqualTo((new Point(1, 9), new Point(1, 9))));
      Assert.That(at.GridItems["Y"]!.Parent, Is.SameAs(at));
    });
  }

  [Test]
  public void Given_another_object_behind_the_property_Then_the_open_row_shows_that_one() {
    var model = new Model();
    var grid = Show(out var canvas, g => {
      g.AddRow("Address", () => model.Address, v => model.Address = v);
      g.AddRow(new PropertyGridRow("Swap", static () => "", _ => model.Address = new() { Street = "New" }));
    });
    var address = grid.Rows[0];
    address.Expanded = true;

    canvas.RaiseMouseDown(200, (5 * _Line) + 5);
    grid.Controls.OfType<TextBox>().Single().Text = "x";
    canvas.RaiseMouseDown(60, _Line + 5);

    Assert.Multiple(() => {
      Assert.That(address.Expanded, Is.True);
      Assert.That(address.GridItems["Street"]!.Get(), Is.EqualTo("New"));
    });
  }

  [Test]
  public void Given_a_plain_row_Then_nothing_opens() {
    var row = new PropertyGrid().AddRow("Name", static () => "x", static _ => { });

    Assert.Multiple(() => {
      Assert.That(row.Expandable, Is.False);
      Assert.That(row.GridItems, Is.SameAs(GridItemCollection.Empty));
      Assert.Throws<NotSupportedException>(() => row.Expanded = true);
    });
  }
}
