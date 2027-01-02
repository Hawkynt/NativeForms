using System.Drawing;
using Hawkynt.NativeForms;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// A row's own settings through its <see cref="DataGridViewRow"/> view (#449): <see cref="DataGridViewRow.Height"/>,
/// <see cref="DataGridViewRow.Visible"/>, <see cref="DataGridViewRow.ReadOnly"/>, <see cref="DataGridViewRow.Resizable"/>,
/// <see cref="DataGridViewRow.ErrorText"/>, <see cref="DataGridViewRow.Tag"/> and <see cref="DataGridViewRow.DefaultCellStyle"/>,
/// kept per row item so they follow it through sorting, as Windows Forms keeps them per row.
/// </summary>
[TestFixture]
internal sealed class DataGridViewRowStateTests {
  private sealed class Row(string name) {
    public string Name = name;
  }

  private static readonly Color _Red = Color.FromArgb(255, 200, 0, 0);

  private static HeadlessBackend RealizeBackend(DataGridView grid) {
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(grid);
    Application.Run(form, backend);
    return backend;
  }

  private static HeadlessCanvasPeer CanvasOf(HeadlessBackend backend)
      => backend.Created.OfType<HeadlessCanvasPeer>().First(static peer => peer is not HeadlessPopupPeer);

  // 22px header + rows at 22px: Alice 22..44, Bob 44..66, Carol 66..88. Name 0..100.
  private static DataGridView MakeGrid() {
    var grid = new DataGridView { Bounds = new(0, 0, 200, 132) }.Classic();
    grid.Columns.Add(new DataGridViewColumn("Name", static o => ((Row)o!).Name) {
      SortMode = DataGridViewColumnSortMode.Automatic,
      TextSetter = static (o, value) => ((Row)o!).Name = value,
    });
    grid.Items.AddRange([new Row("Carol"), new Row("Alice"), new Row("Bob")]);
    return grid;
  }

  [Test]
  public void Given_a_row_When_its_Height_is_set_Then_that_row_alone_takes_it() {
    var grid = MakeGrid();

    var before = grid.Rows[1].Height;
    grid.Rows[1].Height = 40;

    Assert.Multiple(() => {
      Assert.That(before, Is.EqualTo(22), "a row reads the height it is painted at");
      Assert.That(grid.Rows[1].Height, Is.EqualTo(40));
      Assert.That(grid.GetCellBounds(1, 0).Height, Is.EqualTo(40));
      Assert.That(grid.GetCellBounds(2, 0).Height, Is.EqualTo(22));
    });
  }

  [Test]
  public void Given_a_tiny_Height_When_it_is_set_Then_the_row_keeps_the_smallest_height() {
    var grid = MakeGrid();

    grid.Rows[0].Height = 1;

    Assert.That(grid.Rows[0].Height, Is.EqualTo(4));
  }

  [Test]
  public void Given_row_settings_When_the_grid_sorts_Then_they_follow_their_items() {
    var grid = MakeGrid();
    grid.Rows[0].Tag = "carol's";
    grid.Rows[0].Height = 30;

    grid.Sort(grid.Columns[0], SortOrder.Ascending);

    Assert.Multiple(() => {
      Assert.That(grid.Rows[0].Tag, Is.EqualTo("carol's"), "Rows[i] is Items[i], whatever the display order");
      Assert.That(grid.GetCellBounds(0, 0), Is.EqualTo(new Rectangle(0, 66, 100, 30)), "Carol is displayed last, at her own height");
    });
  }

  [Test]
  public void Given_a_hidden_row_When_the_grid_lays_out_Then_the_rows_below_move_up() {
    var grid = MakeGrid();

    grid.Rows[1].Visible = false;

    Assert.Multiple(() => {
      Assert.That(grid.Rows[1].Visible, Is.False);
      Assert.That(grid.GetCellBounds(2, 0).Y, Is.EqualTo(44), "Bob takes Alice's place");
      Assert.That(grid.Rows[0].Visible, Is.True);
    });

    grid.Rows[1].Visible = true;

    Assert.That(grid.GetCellBounds(2, 0).Y, Is.EqualTo(66));
  }

  [Test]
  public void Given_a_read_only_row_When_its_cells_are_asked_Then_they_are_read_only() {
    var grid = MakeGrid();

    grid.Rows[2].ReadOnly = true;

    Assert.Multiple(() => {
      Assert.That(grid.Rows[2].ReadOnly, Is.True);
      Assert.That(grid.IsCellReadOnly(grid.Items[2], grid.Columns[0]), Is.True);
      Assert.That(grid.IsCellReadOnly(grid.Items[1], grid.Columns[0]), Is.False);
      Assert.That(grid.BeginEdit(2, 0), Is.False, "a read-only row does not edit");
    });

    grid.ReadOnly = true;

    Assert.That(grid.Rows[1].ReadOnly, Is.True, "a read-only grid makes every row read-only, as in WinForms");
  }

  [Test]
  public void Given_a_row_that_is_not_resizable_When_its_edge_is_dragged_Then_it_keeps_its_height() {
    var grid = MakeGrid();
    grid.ShowRowHeaders = true;
    grid.Rows[0].Resizable = DataGridViewTriState.False;
    var canvas = CanvasOf(RealizeBackend(grid));

    canvas.RaiseMouseDown(10, 43); // Carol's bottom edge in the row header
    canvas.RaiseMouseMove(new MouseEventArgs(MouseButtons.Left, 10, 53, 0));
    canvas.RaiseMouseUp(10, 53);

    Assert.Multiple(() => {
      Assert.That(grid.Rows[0].Resizable, Is.EqualTo(DataGridViewTriState.False));
      Assert.That(grid.Rows[1].Resizable, Is.EqualTo(DataGridViewTriState.True), "the others follow AllowUserToResizeRows");
      Assert.That(grid.Rows[0].Height, Is.EqualTo(22));
    });
  }

  [Test]
  public void Given_a_row_ErrorText_When_the_grid_paints_Then_the_row_header_shows_the_glyph() {
    var grid = MakeGrid();
    grid.ShowRowHeaders = true;
    var canvas = CanvasOf(RealizeBackend(grid));

    grid.Rows[1].ErrorText = "Duplicate";
    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(grid.Rows[1].ErrorText, Is.EqualTo("Duplicate"));
      Assert.That(grid.Rows[0].ErrorText, Is.Empty);
      Assert.That(grid.GetRowErrorText(1), Is.EqualTo("Duplicate"));
      Assert.That(g.Operations.Count(static o => o.StartsWith("fillellipse ")), Is.EqualTo(1));
    });
  }

  [Test]
  public void Given_a_row_DefaultCellStyle_When_the_grid_paints_Then_the_row_uses_it() {
    var grid = MakeGrid();
    var canvas = CanvasOf(RealizeBackend(grid));

    grid.Rows[1].DefaultCellStyle = new() { BackColor = _Red };
    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(grid.Rows[1].DefaultCellStyle.BackColor, Is.EqualTo(_Red));
      Assert.That(grid.Rows[0].DefaultCellStyle.IsEmpty, Is.True);
      Assert.That(g.Operations, Has.Some.StartsWith("fill #FFC80000 0,44,"));
      Assert.That(g.Operations, Has.None.StartsWith("fill #FFC80000 0,22,"));
    });
  }

  [Test]
  public void Given_the_new_row_When_a_setting_is_stored_Then_the_new_row_keeps_it() {
    var grid = MakeGrid();
    grid.AllowUserToAddRows = true;
    grid.NewItemFactory = static () => new Row("");
    var defaults = grid.Rows[3].Tag;

    grid.Rows[3].Tag = "x";

    Assert.Multiple(() => {
      Assert.That(defaults, Is.Null, "the new row reads the defaults");
      Assert.That(grid.Rows[3].Tag, Is.EqualTo("x"), "WinForms code that walks every row sets the new row's too");
    });
  }

  [Test]
  public void Given_a_removed_row_When_its_item_comes_back_Then_its_settings_come_back_with_it() {
    var grid = MakeGrid();
    var carol = grid.Items[0];
    grid.Rows[0].Tag = "kept with the item";

    grid.Rows.RemoveAt(0);
    grid.Items.Add(carol);

    Assert.That(grid.Rows[2].Tag, Is.EqualTo("kept with the item"), "settings belong to the item, not to a row slot");
  }
}
