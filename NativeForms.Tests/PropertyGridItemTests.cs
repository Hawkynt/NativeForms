using System.Drawing;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #771: a property grid row as WinForms' <c>GridItem</c> (label, value, tag, type, selection), the grid's
/// <c>ResetSelectedProperty</c>, <c>CanShowCommands</c>, <c>ContextMenuDefaultLocation</c>, flat toolbar and button
/// pictures, and <c>PropertyValueChangedEventArgs</c> built by code.
/// </summary>
[TestFixture]
internal sealed partial class PropertyGridItemTests {
  // The headless theme: rows are 22 px; without the toolbar the first category header is line 0.

  private sealed class Model {
    public string Name = "Widget";
    public string Size = "10";
  }

  private sealed partial class Picture(int width, int height) : IImage {
    public int Width => width;
    public int Height => height;
    public void Dispose() { }
  }

  private sealed class PicturedGrid : PropertyGrid {
    public IImage? Category;

    protected override IImage? SortByCategoryImage => this.Category;
  }

  private static PropertyGrid Create(Model model, out HeadlessCanvasPeer canvas, PropertyGrid? grid = null) {
    grid ??= new PropertyGrid();
    grid.Bounds = new(0, 0, 300, 300);
    grid.AddRow(new PropertyGridRow("Name", () => model.Name, v => model.Name = v) { Category = "General", Reset = () => model.Name = "Widget" });
    grid.AddRow(new PropertyGridRow("Size", () => model.Size, v => model.Size = v) { Category = "Layout" });
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(grid);
    Application.Run(form, backend);
    canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single();
    canvas.ScreenOrigin = new(100, 200);
    return grid;
  }

  [Test]
  public void A_row_reads_as_a_grid_item() {
    var row = new PropertyGridRow("Name", () => "Widget") { Tag = 42 };

    Assert.Multiple(() => {
      Assert.That(row.Label, Is.EqualTo("Name"));
      Assert.That(row.Value, Is.EqualTo("Widget"));
      Assert.That(row.Tag, Is.EqualTo(42));
      Assert.That(row.GridItemType, Is.EqualTo(GridItemType.Property));
      Assert.That(row.Expandable, Is.False);
      Assert.That(row.Expanded, Is.False);
      Assert.That(row.GridItems, Is.SameAs(GridItemCollection.Empty));
      Assert.That(row.GridItems.Count, Is.Zero);
      Assert.That(row.Parent, Is.Null);
      Assert.DoesNotThrow(() => row.Expanded = false);
      Assert.Throws<NotSupportedException>(() => row.Expanded = true);
    });
  }

  [Test]
  public void GridItemType_has_WinForms_values() {
    Assert.Multiple(() => {
      Assert.That((int)GridItemType.Property, Is.EqualTo(0));
      Assert.That((int)GridItemType.Category, Is.EqualTo(1));
      Assert.That((int)GridItemType.ArrayValue, Is.EqualTo(2));
      Assert.That((int)GridItemType.Root, Is.EqualTo(3));
    });
  }

  [Test]
  public void Select_selects_a_row_of_its_grid_and_refuses_one_in_no_grid() {
    var grid = Create(new Model(), out _);
    var size = grid.Rows[1];
    var loose = new PropertyGridRow("Loose", () => "");

    var selected = size.Select();
    var looseSelected = loose.Select();

    Assert.Multiple(() => {
      Assert.That(selected, Is.True);
      Assert.That(grid.SelectedRow, Is.SameAs(size));
      Assert.That(looseSelected, Is.False);
    });
  }

  [Test]
  public void A_row_taken_out_of_its_grid_no_longer_selects() {
    var grid = Create(new Model(), out _);
    var name = grid.Rows[0];

    grid.ClearRows();

    Assert.That(name.Select(), Is.False);
  }

  [Test]
  public void ResetSelectedProperty_puts_the_default_back_and_reports_the_change() {
    var model = new Model { Name = "Gadget" };
    var grid = Create(model, out _);
    PropertyValueChangedEventArgs? seen = null;
    grid.PropertyValueChanged += (_, e) => seen = e;
    grid.SelectedRow = grid.Rows[0];

    grid.ResetSelectedProperty();

    Assert.Multiple(() => {
      Assert.That(model.Name, Is.EqualTo("Widget"));
      Assert.That(seen, Is.Not.Null);
      Assert.That(seen!.ChangedItem, Is.SameAs(grid.Rows[0]));
      Assert.That(seen.OldValue, Is.EqualTo("Gadget"));
      Assert.That(seen.NewValue, Is.EqualTo("Widget"));
    });
  }

  [Test]
  public void ResetSelectedProperty_without_a_reset_or_a_selection_changes_nothing() {
    var model = new Model { Size = "12" };
    var grid = Create(model, out _);
    var raised = 0;
    grid.PropertyValueChanged += (_, _) => ++raised;

    grid.ResetSelectedProperty();
    grid.SelectedRow = grid.Rows[1];
    grid.ResetSelectedProperty();

    Assert.Multiple(() => {
      Assert.That(model.Size, Is.EqualTo("12"));
      Assert.That(raised, Is.Zero);
    });
  }

  [Test]
  public void CanShowCommands_follows_the_commands_whatever_their_visibility() {
    var grid = new PropertyGrid { CommandsVisibleIfAvailable = false };
    var before = grid.CanShowCommands;

    grid.Commands.Add(new PropertyGridCommand("Reset", static () => { }));

    Assert.Multiple(() => {
      Assert.That(before, Is.False);
      Assert.That(grid.CanShowCommands, Is.True);
      Assert.That(grid.CommandsVisible, Is.False);
    });
  }

  [Test]
  public void ContextMenuDefaultLocation_is_below_the_selected_row_on_the_screen() {
    var grid = Create(new Model(), out _);
    var none = grid.ContextMenuDefaultLocation;

    grid.SelectedRow = grid.Rows[0]; // line 1, under the General header

    Assert.Multiple(() => {
      Assert.That(none, Is.EqualTo(new Point(100, 200)), "the top left of the rows");
      Assert.That(grid.ContextMenuDefaultLocation, Is.EqualTo(new Point(116, 244)), "the row's bottom edge, past the indent");
    });
  }

  [Test]
  public void A_flat_toolbar_frames_the_pressed_button_instead_of_pushing_it() {
    var grid = Create(new Model(), out var canvas);
    grid.ToolbarVisible = true;
    var pushed = canvas.RaisePaint();

    grid.DrawFlatToolbar = true;
    var flat = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(grid.DrawFlatToolbar, Is.True);
      Assert.That(flat.Operations, Is.Not.EqualTo(pushed.Operations));
      Assert.That(flat.Operations.Except(pushed.Operations), Has.Some.StartsWith("rect"), "the frame of the flat button");
    });
  }

  [Test]
  public void A_derived_grid_pictures_its_sort_button() {
    var grid = new PicturedGrid { Category = new Picture(16, 16) };
    Create(new Model(), out var canvas, grid);
    grid.ToolbarVisible = true;

    var g = canvas.RaisePaint();

    Assert.That(g.Operations, Has.Some.StartsWith("image 16x16"));
  }

  [Test]
  public void PropertyValueChangedEventArgs_built_by_code_read_the_new_value_from_the_row() {
    var row = new PropertyGridRow("Size", () => "12");

    var args = new PropertyValueChangedEventArgs(row, 10);

    Assert.Multiple(() => {
      Assert.That(args.ChangedItem, Is.SameAs(row));
      Assert.That(args.OldValue, Is.EqualTo("10"));
      Assert.That(args.NewValue, Is.EqualTo("12"));
    });
  }

  [Test]
  public void GridItemCollection_finds_items_by_position_and_label() {
    var empty = GridItemCollection.Empty;

    Assert.Multiple(() => {
      Assert.That(empty.Count, Is.Zero);
      Assert.That(empty["Name"], Is.Null);
      Assert.That(empty, Is.Empty);
      Assert.Throws<ArgumentOutOfRangeException>(() => _ = empty[0]);
    });
  }
}
