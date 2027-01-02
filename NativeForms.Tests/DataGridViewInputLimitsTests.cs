using Hawkynt.NativeForms;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// What a cell's editor takes from the user (#715): a text column's <see cref="DataGridViewColumn.MaxInputLength"/> caps
/// the hosted text box, and a combo column's <see cref="DataGridViewColumn.AutoComplete"/> lets typing pick the choice
/// whose text starts with what was typed, as WinForms' combo editing control does.
/// </summary>
[TestFixture]
internal sealed class DataGridViewInputLimitsTests {
  private sealed class Row {
    public string Fruit { get; set; } = string.Empty;
  }

  private static HeadlessCanvasPeer Realize(DataGridView grid) {
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(grid);
    Application.Run(form, backend);
    return backend.Created.OfType<HeadlessCanvasPeer>().First(static peer => peer is not HeadlessPopupPeer);
  }

  private static (DataGridView Grid, HeadlessCanvasPeer Canvas, Row Row) MakeGrid(DataGridViewColumnKind kind, Action<DataGridViewColumn>? setUp = null) {
    var row = new Row();
    var grid = new DataGridView { Bounds = new(0, 0, 300, 110) }.Classic();
    grid.RowHeight = 22;
    grid.ColumnHeaderHeight = 22;
    var column = new DataGridViewColumn("Fruit", static o => ((Row)o!).Fruit) {
      Kind = kind,
      Width = 100,
      ValueSetter = static (o, value) => ((Row)o!).Fruit = (string)value!,
      TextSetter = static (o, value) => ((Row)o!).Fruit = value,
    };
    column.Items.Add("Apple");
    column.Items.Add("Apricot");
    column.Items.Add("Banana");
    column.Items.Add("cherry");
    setUp?.Invoke(column);
    grid.Columns.Add(column);
    grid.Items.Add(row);
    return (grid, Realize(grid), row);
  }

  private static void Type(HeadlessCanvasPeer canvas, string text) {
    foreach (var c in text)
      canvas.RaiseKeyPress(c);
  }

  [Test]
  public void A_column_takes_WinForms_defaults() {
    var column = new DataGridViewColumn("Any");

    Assert.Multiple(() => {
      Assert.That(column.MaxInputLength, Is.EqualTo(32767));
      Assert.That(column.AutoComplete, Is.True);
    });
  }

  [Test]
  public void A_text_cells_editor_takes_the_columns_MaxInputLength() {
    var (grid, _, _) = MakeGrid(DataGridViewColumnKind.Text, static c => c.MaxInputLength = 5);

    grid.BeginEdit(0, 0);

    Assert.That(((TextBox)grid.EditingControl!).MaxLength, Is.EqualTo(5));
  }

  [Test]
  public void MaxInputLength_floors_at_zero() {
    var column = new DataGridViewColumn("Any") { MaxInputLength = -3 };

    Assert.That(column.MaxInputLength, Is.Zero);
  }

  [Test]
  public void Typing_in_an_open_combo_moves_to_the_first_choice_that_starts_with_the_typed_text() {
    var (grid, canvas, row) = MakeGrid(DataGridViewColumnKind.ComboBox);

    grid.BeginEdit(0, 0);
    Type(canvas, "apr");
    canvas.RaiseKeyDown(Keys.Enter);

    Assert.That(row.Fruit, Is.EqualTo("Apricot"), "a, then ap (still Apple), then apr");
  }

  [Test]
  public void Typing_matches_regardless_of_case_and_starts_over_when_nothing_matches_any_more() {
    var (grid, canvas, row) = MakeGrid(DataGridViewColumnKind.ComboBox);

    grid.BeginEdit(0, 0);
    Type(canvas, "aC");
    canvas.RaiseKeyDown(Keys.Enter);

    Assert.That(row.Fruit, Is.EqualTo("cherry"), "no choice starts with ac, so c starts a new search");
  }

  [Test]
  public void Each_opening_starts_a_new_search() {
    var (grid, canvas, row) = MakeGrid(DataGridViewColumnKind.ComboBox);
    grid.BeginEdit(0, 0);
    Type(canvas, "b");
    canvas.RaiseKeyDown(Keys.Enter);

    grid.BeginEdit(0, 0);
    Type(canvas, "a");
    canvas.RaiseKeyDown(Keys.Enter);

    Assert.That(row.Fruit, Is.EqualTo("Apple"), "the b of the last edit is forgotten");
  }

  [Test]
  public void Without_AutoComplete_typing_leaves_the_choice_alone() {
    var (grid, canvas, row) = MakeGrid(DataGridViewColumnKind.ComboBox, static c => c.AutoComplete = false);
    row.Fruit = "Banana";

    grid.BeginEdit(0, 0);
    Type(canvas, "c");
    canvas.RaiseKeyDown(Keys.Enter);

    Assert.That(row.Fruit, Is.EqualTo("Banana"));
  }
}
