using Hawkynt.NativeForms;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// WinForms' image column (#715): a <see cref="DataGridViewColumnKind.Image"/> cell shows its value as an image, else the
/// column's <see cref="DataGridViewColumn.Image"/>, laid out by <see cref="DataGridViewColumn.ImageLayout"/>; a click on
/// the image is a content click, and <see cref="DataGridViewColumn.Description"/> names it for assistive technology.
/// </summary>
[TestFixture]
internal sealed class DataGridViewImageColumnTests {
  private sealed class Row(IImage? picture) {
    public IImage? Picture { get; } = picture;
  }

  private static HeadlessCanvasPeer Realize(DataGridView grid) {
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(grid);
    Application.Run(form, backend);
    return backend.Created.OfType<HeadlessCanvasPeer>().First(static peer => peer is not HeadlessPopupPeer);
  }

  // A 22px header over 40px rows, no grid lines; one 100px image column: the first cell is 0,22,100,40.
  private static (DataGridView Grid, DataGridViewColumn Column) MakeGrid(params Row[] rows) {
    var grid = new DataGridView { Bounds = new(0, 0, 300, 150), ShowGridLines = false }.Classic();
    grid.RowHeight = 40;
    grid.ColumnHeaderHeight = 22;
    var column = new DataGridViewColumn("Picture", static o => ((Row)o!).Picture) { Kind = DataGridViewColumnKind.Image, Width = 100 };
    grid.Columns.Add(column);
    grid.Items.AddRange(rows);
    return (grid, column);
  }

  private static bool DrewImage(RecordingGraphics g, string at) => g.Operations.Exists(o => o.StartsWith("image " + at));

  [Test]
  public void A_column_lays_images_out_normally_and_has_no_default_image_or_description() {
    var column = new DataGridViewColumn("Any");

    Assert.Multiple(() => {
      Assert.That(column.ImageLayout, Is.EqualTo(DataGridViewImageCellLayout.Normal));
      Assert.That(column.Image, Is.Null);
      Assert.That(column.Description, Is.Empty);
    });
  }

  [Test]
  public void Normal_centres_the_image_at_its_own_size_and_clips_it_to_the_cell() {
    var (grid, _) = MakeGrid(new Row(new HeadlessImage(20, 10)), new Row(new HeadlessImage(160, 10)));
    var canvas = Realize(grid);

    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(DrewImage(g, "20x10 @40,37,20,10"), Is.True, "(100-20)/2 and 22+(40-10)/2");
      Assert.That(DrewImage(g, "160x10 @-30,77,160,10"), Is.True, "a wider image keeps its size, centred");
      Assert.That(g.Operations, Has.Some.StartsWith("clip 0,62,100,40"), "and is cut off at the cell");
    });
  }

  [Test]
  public void Stretch_fills_the_cell_and_Zoom_fits_it_keeping_the_proportions() {
    var (grid, column) = MakeGrid(new Row(new HeadlessImage(20, 10)));
    var canvas = Realize(grid);

    column.ImageLayout = DataGridViewImageCellLayout.Stretch;
    var stretched = canvas.RaisePaint();
    column.ImageLayout = DataGridViewImageCellLayout.Zoom;
    var zoomed = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(DrewImage(stretched, "20x10 @0,22,100,40"), Is.True);
      Assert.That(DrewImage(zoomed, "20x10 @10,22,80,40"), Is.True, "four times: the height is the limit");
    });
  }

  [Test]
  public void A_cell_without_an_image_shows_the_columns_Image_or_nothing() {
    var (grid, column) = MakeGrid(new Row(null));
    var canvas = Realize(grid);

    var empty = canvas.RaisePaint();
    column.Image = new HeadlessImage(8, 8);
    var fallback = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(empty.Operations, Has.None.StartsWith("image "));
      Assert.That(DrewImage(fallback, "8x8 @46,38,8,8"), Is.True);
    });
  }

  [Test]
  public void A_click_on_the_image_is_a_content_click_and_one_beside_it_is_not() {
    var (grid, _) = MakeGrid(new Row(new HeadlessImage(20, 10)));
    var canvas = Realize(grid);
    var contents = new List<(int Column, int Row)>();
    grid.CellContentClick += (_, e) => contents.Add((e.ColumnIndex, e.RowIndex));
    var clicks = 0;
    grid.CellClick += (_, _) => ++clicks;

    canvas.RaiseMouseDown(50, 42);
    canvas.RaiseMouseUp(50, 42);
    canvas.RaiseMouseDown(5, 42);
    canvas.RaiseMouseUp(5, 42);

    Assert.Multiple(() => {
      Assert.That(contents, Is.EqualTo(new[] { (0, 0) }));
      Assert.That(clicks, Is.EqualTo(2), "both are cell clicks");
    });
  }

  [Test]
  public void An_image_cell_shows_no_text_and_is_named_by_the_columns_Description() {
    var (grid, column) = MakeGrid(new Row(new HeadlessImage(20, 10)));
    column.Description = "Product photo";
    var canvas = Realize(grid);

    var g = canvas.RaisePaint();
    var cell = grid.AccessibilityObject.GetChild(1)!.GetChild(0)!;

    Assert.Multiple(() => {
      Assert.That(g.Operations, Has.None.Contains("HeadlessImage"), "the value is no text");
      Assert.That(cell.Name, Is.EqualTo("Product photo"));
      Assert.That(cell.Description, Is.EqualTo("Product photo"));
      Assert.That(grid.BeginEdit(0, 0), Is.False, "an image cell does not edit");
    });
  }
}
