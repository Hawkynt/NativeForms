using System.Drawing;
using Hawkynt.NativeForms;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The WinForms editing pipeline around a cell edit (#449): <see cref="DataGridView.CellFormatting"/> on
/// the way to the screen, <see cref="DataGridView.CellParsing"/>, <see cref="DataGridView.CellValueChanged"/>
/// and <see cref="DataGridView.CellValidated"/> on the way back, <see cref="DataGridView.DataError"/> when a
/// setter throws, <see cref="DataGridView.EditingControlShowing"/>, <see cref="DataGridView.CurrentCellChanged"/>,
/// <see cref="DataGridView.StandardTab"/>, the editing pencil and the cell and row error glyphs.
/// </summary>
[TestFixture]
internal sealed class DataGridViewEditingPipelineTests {
  private sealed class Row {
    public string Name = string.Empty;
    public int Age;
    public bool Done;
    public string? Error;
  }

  private static HeadlessBackend RealizeBackend(OwnerDrawnControl control) {
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(control);
    Application.Run(form, backend);
    return backend;
  }

  private static HeadlessCanvasPeer CanvasOf(HeadlessBackend backend)
      => backend.Created.OfType<HeadlessCanvasPeer>().First(static peer => peer is not HeadlessPopupPeer);

  // 22px header + rows at 22px; columns Name 0..100, Age 100..160, Done 160..200.
  private static DataGridView MakeGrid(out List<Row> rows) {
    rows = [new() { Name = "Alice", Age = 30 }, new() { Name = "Bob", Age = 25 }, new() { Name = "Carol", Age = 40 }];
    // The coordinates below are those of a grid without row headers and with 22 px header and data rows.
    var grid = new DataGridView { Bounds = new(0, 0, 220, 110), ShowRowHeaders = false, ColumnHeaderHeight = 22, RowHeight = 22 };
    grid.Columns.Add(new DataGridViewColumn("Name", static o => ((Row)o!).Name) {
      TextSetter = static (o, value) => ((Row)o!).Name = value,
    });
    grid.Columns.Add(new DataGridViewColumn("Age", static o => ((Row)o!).Age) {
      Width = 60,
      TextSetter = static (o, value) => ((Row)o!).Age = int.Parse(value, System.Globalization.CultureInfo.InvariantCulture),
      ValueSetter = static (o, value) => ((Row)o!).Age = (int)value!,
    });
    grid.Columns.Add(new DataGridViewColumn("Done", static o => ((Row)o!).Done) {
      Width = 40,
      Kind = DataGridViewColumnKind.Check,
      CheckedSelector = static o => ((Row)o!).Done,
      CheckedSetter = static (o, value) => ((Row)o!).Done = value,
    });
    grid.DataSource = rows;
    return grid;
  }

  // --- CellFormatting --------------------------------------------------------------------------

  [Test]
  public void Given_CellFormatting_sets_FormattingApplied_When_painted_Then_the_cell_shows_the_handlers_text() {
    var grid = MakeGrid(out _);
    var backend = RealizeBackend(grid);
    grid.CellFormatting += (_, e) => {
      if (e.ColumnIndex == 1) {
        e.Value = $"{e.Value}y";
        e.FormattingApplied = true;
      }
    };

    var g = CanvasOf(backend).RaisePaint();

    Assert.Multiple(() => {
      Assert.That(g.DrewText("30y"), Is.True);
      Assert.That(g.DrewText("Alice"), Is.True, "other columns keep their text");
    });
  }

  [Test]
  public void Given_CellFormatting_replaces_the_value_without_FormattingApplied_Then_the_style_still_formats_it() {
    var grid = MakeGrid(out _);
    var backend = RealizeBackend(grid);
    grid.Columns[1].DefaultCellStyle = new() { Format = "N1" };
    grid.CellFormatting += (_, e) => {
      if (e.ColumnIndex == 1)
        e.Value = 2.5d;
    };

    var g = CanvasOf(backend).RaisePaint();

    Assert.That(g.DrewText(2.5d.ToString("N1", System.Globalization.CultureInfo.CurrentCulture)), Is.True);
  }

  [Test]
  public void Given_CellFormatting_changes_the_CellStyle_When_painted_Then_the_cell_takes_its_colour() {
    var grid = MakeGrid(out _);
    var backend = RealizeBackend(grid);
    grid.CellFormatting += (_, e) => {
      if (e.ColumnIndex == 0 && e.RowIndex == 1)
        e.CellStyle.BackColor = Color.FromArgb(255, 1, 2, 3);
    };

    var g = CanvasOf(backend).RaisePaint();

    Assert.That(g.Operations, Has.Some.StartsWith("fill #FF010203 0,44,100,22"));
  }

  [Test]
  public void CellFormatting_text_reaches_the_clipboard_copy() {
    var grid = MakeGrid(out _);
    RealizeBackend(grid);
    grid.CellFormatting += (_, e) => {
      if (e.ColumnIndex == 0) {
        e.Value = "#" + e.Value;
        e.FormattingApplied = true;
      }
    };
    grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
    grid.SelectedRowIndex = 0;

    Assert.That(grid.GetClipboardContent(), Does.StartWith("#Alice\t30"));
  }

  // --- CellParsing, CellValueChanged, CellValidated --------------------------------------------

  [Test]
  public void Given_CellParsing_sets_ParsingApplied_Then_the_parsed_value_is_stored_without_the_default_conversion() {
    var grid = MakeGrid(out var rows);
    RealizeBackend(grid);
    grid.CellParsing += (_, e) => {
      Assert.That(e.Value, Is.EqualTo("forty-two"));
      Assert.That(e.DesiredType, Is.EqualTo(typeof(string)));
      e.Value = 42;
      e.ParsingApplied = true;
    };

    grid.BeginEdit(0, 1);
    grid.EditingControl!.Text = "forty-two"; // int.Parse in the TextSetter would throw
    var committed = grid.CommitEdit();

    Assert.Multiple(() => {
      Assert.That(committed, Is.True);
      Assert.That(rows[0].Age, Is.EqualTo(42), "stored through the ValueSetter");
    });
  }

  [Test]
  public void Given_CellParsing_replaces_the_text_without_ParsingApplied_Then_the_default_conversion_runs_on_it() {
    var grid = MakeGrid(out var rows);
    RealizeBackend(grid);
    grid.CellParsing += (_, e) => e.Value = ((string)e.Value!).Trim().ToUpperInvariant();

    grid.BeginEdit(0, 0);
    grid.EditingControl!.Text = "  dave ";
    grid.CommitEdit();

    Assert.That(rows[0].Name, Is.EqualTo("DAVE"));
  }

  // --- ValueType: the DesiredType of an edit ---------------------------------------------------

  private sealed class Measure {
    public int? Count;
    public decimal Price;
  }

  private static DataGridView MakeTypedGrid(out List<Measure> rows) {
    rows = [new() { Count = 3, Price = 1.25m }];
    var grid = new DataGridView { Bounds = new(0, 0, 220, 110), ShowRowHeaders = false, ColumnHeaderHeight = 22, RowHeight = 22 };
    grid.Columns.Add(new DataGridViewColumn("Count", static o => ((Measure)o!).Count) {
      ValueType = typeof(int?),
      ValueSetter = static (o, value) => ((Measure)o!).Count = (int?)value,
    });
    grid.Columns.Add(new DataGridViewColumn("Price", static o => ((Measure)o!).Price) {
      ValueType = typeof(decimal),
      ValueSetter = static (o, value) => ((Measure)o!).Price = (decimal)value!,
    });
    grid.DataSource = rows;
    return grid;
  }

  [Test]
  public void ValueType_defaults_to_none_and_the_DesiredType_to_string() {
    var column = new DataGridViewColumn("Name", static o => o);

    Assert.That(column.ValueType, Is.Null);
  }

  [Test]
  public void Given_a_ValueType_When_a_text_edit_commits_Then_the_text_is_converted_and_stored_through_the_ValueSetter() {
    var grid = MakeTypedGrid(out var rows);
    RealizeBackend(grid);
    Type? desired = null;
    grid.CellParsing += (_, e) => desired = e.DesiredType;

    var began = grid.BeginEdit(0, 0);
    grid.EditingControl!.Text = "42";
    var committed = grid.CommitEdit();

    Assert.Multiple(() => {
      Assert.That(began, Is.True, "a ValueSetter with a ValueType makes the text cell editable");
      Assert.That(committed, Is.True);
      Assert.That(rows[0].Count, Is.EqualTo(42));
      Assert.That(desired, Is.EqualTo(typeof(int?)));
    });
  }

  [Test]
  public void Given_a_ValueType_Then_the_conversion_reads_the_cells_FormatProvider() {
    var grid = MakeTypedGrid(out var rows);
    grid.Columns[1].DefaultCellStyle = grid.Columns[1].DefaultCellStyle with { FormatProvider = new System.Globalization.NumberFormatInfo { NumberDecimalSeparator = "," } };
    RealizeBackend(grid);

    grid.BeginEdit(0, 1);
    grid.EditingControl!.Text = "2,5";
    grid.CommitEdit();

    Assert.That(rows[0].Price, Is.EqualTo(2.5m));
  }

  [Test]
  public void Given_a_nullable_ValueType_Then_empty_text_stores_null() {
    var grid = MakeTypedGrid(out var rows);
    RealizeBackend(grid);

    grid.BeginEdit(0, 0);
    grid.EditingControl!.Text = string.Empty;
    grid.CommitEdit();

    Assert.That(rows[0].Count, Is.Null);
  }

  [Test]
  public void Given_a_ValueType_Then_unconvertible_text_reaches_DataError_and_keeps_the_cell_editing() {
    var grid = MakeTypedGrid(out var rows);
    RealizeBackend(grid);
    DataGridViewDataErrorEventArgs? error = null;
    grid.DataError += (_, e) => error = e;

    grid.BeginEdit(0, 1);
    grid.EditingControl!.Text = "cheap";
    var committed = grid.CommitEdit();

    Assert.Multiple(() => {
      Assert.That(committed, Is.False);
      Assert.That(grid.IsEditing, Is.True);
      Assert.That(rows[0].Price, Is.EqualTo(1.25m));
      Assert.That(error?.Exception, Is.InstanceOf<FormatException>());
    });
  }

  [Test]
  public void Given_CellParsing_applies_its_value_Then_no_conversion_to_the_ValueType_runs() {
    var grid = MakeTypedGrid(out var rows);
    RealizeBackend(grid);
    grid.CellParsing += (_, e) => {
      e.Value = 7;
      e.ParsingApplied = true;
    };

    grid.BeginEdit(0, 0);
    grid.EditingControl!.Text = "seven";
    grid.CommitEdit();

    Assert.That(rows[0].Count, Is.EqualTo(7));
  }

  [Test]
  public void An_unbound_text_cell_edits_into_its_row_converted_to_the_ValueType() {
    var grid = new DataGridView { Bounds = new(0, 0, 220, 110), ShowRowHeaders = false, ColumnHeaderHeight = 22, RowHeight = 22 };
    grid.Columns.Add("name", "Name");
    grid.Columns.Add("count", "Count");
    grid.Columns["count"]!.ValueType = typeof(int);
    grid.Rows.Add("Pens", 3);
    RealizeBackend(grid);

    grid.BeginEdit(0, 0);
    grid.EditingControl!.Text = "Pencils";
    grid.CommitEdit();
    grid.BeginEdit(0, 1);
    grid.EditingControl!.Text = "12";
    grid.CommitEdit();

    Assert.Multiple(() => {
      Assert.That(grid[0, 0].Value, Is.EqualTo("Pencils"));
      Assert.That(grid[1, 0].Value, Is.EqualTo(12));
    });
  }

  [Test]
  public void A_commit_raises_validating_parsing_value_changed_validated_and_end_edit_in_order() {
    var grid = MakeGrid(out _);
    RealizeBackend(grid);
    var order = new List<string>();
    grid.CellValidating += (_, _) => order.Add("validating");
    grid.CellParsing += (_, _) => order.Add("parsing");
    grid.CellValueChanged += (_, e) => order.Add($"changed {e.RowIndex},{e.ColumnIndex}");
    grid.CellValidated += (_, e) => order.Add($"validated {e.RowIndex},{e.ColumnIndex}");
    grid.CellEndEdit += (_, _) => order.Add("end");

    grid.BeginEdit(1, 0);
    grid.EditingControl!.Text = "Bobby";
    grid.CommitEdit();

    Assert.That(order, Is.EqualTo(new[] { "validating", "parsing", "changed 1,0", "validated 1,0", "end" }));
  }

  [Test]
  public void A_vetoed_commit_raises_neither_parsing_nor_value_changed_nor_validated() {
    var grid = MakeGrid(out _);
    RealizeBackend(grid);
    var raised = new List<string>();
    grid.CellValidating += (_, e) => e.Cancel = true;
    grid.CellParsing += (_, _) => raised.Add("parsing");
    grid.CellValueChanged += (_, _) => raised.Add("changed");
    grid.CellValidated += (_, _) => raised.Add("validated");

    grid.BeginEdit(1, 0);
    grid.EditingControl!.Text = "Bobby";

    Assert.Multiple(() => {
      Assert.That(grid.CommitEdit(), Is.False);
      Assert.That(raised, Is.Empty);
    });
  }

  [Test]
  public void Toggling_a_check_cell_raises_CellValueChanged() {
    var grid = MakeGrid(out var rows);
    var backend = RealizeBackend(grid);
    DataGridViewCellEventArgs? changed = null;
    grid.CellValueChanged += (_, e) => changed = e;

    var canvas = CanvasOf(backend);
    canvas.RaiseMouseDown(180, 52); // row 1, Done
    canvas.RaiseMouseUp(180, 52);

    Assert.Multiple(() => {
      Assert.That(rows[1].Done, Is.True);
      Assert.That(changed, Is.Not.Null);
      Assert.That(changed!.RowIndex, Is.EqualTo(1));
      Assert.That(changed.ColumnIndex, Is.EqualTo(2));
    });
  }

  [Test]
  public void A_pasted_cell_raises_CellValueChanged() {
    var grid = MakeGrid(out _);
    RealizeBackend(grid);
    var changed = new List<(int, int)>();
    grid.CellValueChanged += (_, e) => changed.Add((e.RowIndex, e.ColumnIndex));
    grid.SelectedRowIndex = 0;

    grid.Paste("Zed\n");

    Assert.That(changed, Is.EqualTo(new[] { (0, 0) }));
  }

  // --- DataError -------------------------------------------------------------------------------

  [Test]
  public void Given_a_throwing_setter_and_a_DataError_handler_Then_the_cell_stays_in_edit_mode() {
    var grid = MakeGrid(out var rows);
    RealizeBackend(grid);
    DataGridViewDataErrorEventArgs? error = null;
    grid.DataError += (_, e) => error = e;

    grid.BeginEdit(0, 1);
    grid.EditingControl!.Text = "not a number";
    var committed = grid.CommitEdit();

    Assert.Multiple(() => {
      Assert.That(committed, Is.False);
      Assert.That(grid.IsEditing, Is.True);
      Assert.That(rows[0].Age, Is.EqualTo(30));
      Assert.That(error, Is.Not.Null);
      Assert.That(error!.Exception, Is.InstanceOf<FormatException>());
      Assert.That(error.RowIndex, Is.Zero);
      Assert.That(error.ColumnIndex, Is.EqualTo(1));
      Assert.That(error.Context, Is.EqualTo(DataGridViewDataErrorContexts.Parsing | DataGridViewDataErrorContexts.Commit));
      Assert.That(error.Cancel, Is.True);
    });
  }

  [Test]
  public void Given_DataError_clears_Cancel_Then_the_edit_ends_without_writing() {
    var grid = MakeGrid(out var rows);
    RealizeBackend(grid);
    grid.DataError += (_, e) => e.Cancel = false;

    grid.BeginEdit(0, 1);
    grid.EditingControl!.Text = "not a number";
    grid.CommitEdit();

    Assert.Multiple(() => {
      Assert.That(grid.IsEditing, Is.False);
      Assert.That(rows[0].Age, Is.EqualTo(30));
    });
  }

  [Test]
  public void Given_DataError_asks_to_ThrowException_Then_the_setters_exception_propagates() {
    var grid = MakeGrid(out _);
    RealizeBackend(grid);
    grid.DataError += (_, e) => e.ThrowException = true;

    grid.BeginEdit(0, 1);
    grid.EditingControl!.Text = "not a number";

    Assert.That(() => grid.CommitEdit(), Throws.InstanceOf<FormatException>());
  }

  [Test]
  public void Without_a_DataError_handler_the_setters_exception_propagates() {
    var grid = MakeGrid(out _);
    RealizeBackend(grid);

    grid.BeginEdit(0, 1);
    grid.EditingControl!.Text = "not a number";

    Assert.That(() => grid.CommitEdit(), Throws.InstanceOf<FormatException>());
  }

  // --- EditingControlShowing -------------------------------------------------------------------

  [Test]
  public void EditingControlShowing_hands_the_hosted_editor_before_the_user_types() {
    var grid = MakeGrid(out _);
    RealizeBackend(grid);
    Control? shown = null;
    grid.EditingControlShowing += (_, e) => shown = e.Control;

    grid.BeginEdit(1, 0);

    Assert.Multiple(() => {
      Assert.That(shown, Is.SameAs(grid.EditingControl));
      Assert.That(shown!.Text, Is.EqualTo("Bob"));
    });
  }

  [Test]
  public void EditingControlShowing_hands_the_cells_inherited_style_and_applies_it_to_the_editor_afterwards() {
    var grid = MakeGrid(out _);
    var font = new Font("Serif", 14f);
    grid.DefaultCellStyle = grid.DefaultCellStyle with { BackColor = Color.LightYellow, Font = font };
    grid.Columns[1].DefaultCellStyle = grid.Columns[1].DefaultCellStyle with { Alignment = ContentAlignment.MiddleRight };
    RealizeBackend(grid);
    DataGridViewCellStyle seen = default;
    grid.EditingControlShowing += (_, e) => {
      seen = e.CellStyle;
      e.CellStyle.ForeColor = Color.DarkRed;
    };

    grid.BeginEdit(0, 1);
    var editor = (TextBox)grid.EditingControl!;

    Assert.Multiple(() => {
      Assert.That(seen.BackColor, Is.EqualTo(Color.LightYellow), "the style the cell inherits");
      Assert.That(seen.Alignment, Is.EqualTo(ContentAlignment.MiddleRight));
      Assert.That(editor.BackColor.ToArgb(), Is.EqualTo(Color.LightYellow.ToArgb()));
      Assert.That(editor.ForeColor, Is.EqualTo(Color.DarkRed), "a handler's change reaches the editor");
      Assert.That(editor.Font.SizeInPoints, Is.EqualTo(font.SizeInPoints), "the cell's font");
      Assert.That(editor.TextAlign, Is.EqualTo(ContentAlignment.MiddleRight));
    });
  }

  [Test]
  public void Without_a_style_the_editor_keeps_its_own_look() {
    var grid = MakeGrid(out _);
    RealizeBackend(grid);
    var plain = new TextBox();

    grid.BeginEdit(0, 0);
    var editor = (TextBox)grid.EditingControl!;

    Assert.Multiple(() => {
      Assert.That(editor.TextAlign, Is.EqualTo(ContentAlignment.MiddleLeft));
      Assert.That(editor.BackColor, Is.EqualTo(plain.BackColor));
    });
  }

  // --- CurrentCellChanged ----------------------------------------------------------------------

  [Test]
  public void CurrentCellChanged_fires_when_the_row_or_the_column_of_the_current_cell_moves() {
    var grid = MakeGrid(out _);
    var backend = RealizeBackend(grid);
    var changes = 0;
    grid.CurrentCellChanged += (_, _) => ++changes;

    grid.SelectedRowIndex = 1;
    Assert.That(changes, Is.EqualTo(1), "row");
    Assert.That(grid.CurrentCellAddress, Is.EqualTo(new Point(0, 1)));

    CanvasOf(backend).RaiseMouseDown(130, 52); // same row, Age
    Assert.That(changes, Is.EqualTo(2), "column");
    Assert.That(grid.CurrentCellAddress, Is.EqualTo(new Point(1, 1)));

    CanvasOf(backend).RaiseMouseDown(130, 52);
    Assert.That(changes, Is.EqualTo(2), "a click on the current cell moves nothing");

    grid.CurrentColumnIndex = 0;
    Assert.That(changes, Is.EqualTo(3), "assigned column");
  }

  [Test]
  public void CurrentCellAddress_is_empty_without_a_current_row() {
    var grid = MakeGrid(out _);

    Assert.That(grid.CurrentCellAddress, Is.EqualTo(new Point(-1, -1)));
  }

  // --- StandardTab -----------------------------------------------------------------------------

  [Test]
  public void Given_StandardTab_off_When_Tab_is_pressed_outside_an_edit_Then_the_current_cell_moves_right_and_wraps() {
    var grid = MakeGrid(out _);
    var backend = RealizeBackend(grid);
    grid.SelectedRowIndex = 0;
    grid.CurrentColumnIndex = 2;

    var claimed = grid.WantsInputKey(Keys.Tab);
    CanvasOf(backend).RaiseKeyDown(Keys.Tab);

    Assert.Multiple(() => {
      Assert.That(claimed, Is.True, "the grid keeps Tab while there is a next cell");
      Assert.That(grid.CurrentCellAddress, Is.EqualTo(new Point(0, 1)), "wrapped to the next row's first cell");
    });

    CanvasOf(backend).RaiseKeyDown(Keys.Tab, KeyModifiers.Shift);
    Assert.That(grid.CurrentCellAddress, Is.EqualTo(new Point(2, 0)), "Shift+Tab walks back over the row edge");
  }

  [Test]
  public void Given_StandardTab_off_Then_Tab_on_the_last_cell_leaves_the_grid() {
    var grid = MakeGrid(out _);
    RealizeBackend(grid);
    grid.SelectedRowIndex = 2;
    grid.CurrentColumnIndex = 2;

    Assert.Multiple(() => {
      Assert.That(grid.WantsInputKey(Keys.Tab), Is.False);
      Assert.That(grid.WantsInputKey(Keys.Tab | Keys.Shift), Is.True);
    });
  }

  [Test]
  public void Given_StandardTab_on_Then_Tab_outside_an_edit_moves_the_focus_on() {
    var grid = MakeGrid(out _);
    RealizeBackend(grid);
    grid.StandardTab = true;
    grid.SelectedRowIndex = 0;

    Assert.That(grid.WantsInputKey(Keys.Tab), Is.False);
  }

  // --- Editing icon and errors -----------------------------------------------------------------

  [Test]
  public void The_row_header_shows_the_editing_pencil_while_a_cell_edits_unless_ShowEditingIcon_is_off() {
    var grid = MakeGrid(out _);
    var backend = RealizeBackend(grid);
    grid.ShowRowHeaders = true;
    grid.SelectedRowIndex = 1;
    var marker = CanvasOf(backend).RaisePaint().Operations.Count(static o => o.StartsWith("line "));

    grid.BeginEdit(1, 0);
    var editing = CanvasOf(backend).RaisePaint();
    grid.ShowEditingIcon = false;
    var hidden = CanvasOf(backend).RaisePaint();

    Assert.Multiple(() => {
      Assert.That(grid.ShowEditingIcon, Is.False);
      Assert.That(editing.Operations, Has.Some.StartsWith("fillpolygon "), "the pencil replaces the marker");
      Assert.That(hidden.Operations, Has.None.StartsWith("fillpolygon "));
      Assert.That(hidden.Operations.Count(static o => o.StartsWith("line ")), Is.EqualTo(marker), "the plain marker returns");
    });
  }

  [Test]
  public void A_cell_error_paints_the_error_glyph_and_shows_its_text_as_the_tooltip() {
    var grid = MakeGrid(out var rows);
    var backend = RealizeBackend(grid);
    rows[1].Error = "Name is taken";
    grid.Columns[0].ErrorTextSelector = static o => ((Row)o!).Error;

    var g = CanvasOf(backend).RaisePaint();

    Assert.Multiple(() => {
      Assert.That(grid.GetCellErrorText(1, 0), Is.EqualTo("Name is taken"));
      Assert.That(grid.GetCellErrorText(0, 0), Is.Empty);
      Assert.That(grid.GetCellTooltip(1, 0), Is.EqualTo("Name is taken"), "the error wins over the tooltip");
      Assert.That(g.Operations.Count(static o => o.StartsWith("fillellipse ")), Is.EqualTo(1), "one error glyph");
    });

    grid.ShowCellErrors = false;
    Assert.That(CanvasOf(backend).RaisePaint().Operations, Has.None.StartsWith("fillellipse "));
  }

  [Test]
  public void CellErrorTextNeeded_can_supply_or_override_the_error_text() {
    var grid = MakeGrid(out _);
    RealizeBackend(grid);
    grid.CellErrorTextNeeded += (_, e) => {
      if (e.RowIndex == 2 && e.ColumnIndex == 1)
        e.ErrorText = "Too old";
    };

    Assert.Multiple(() => {
      Assert.That(grid.GetCellErrorText(2, 1), Is.EqualTo("Too old"));
      Assert.That(grid.GetCellErrorText(1, 1), Is.Empty);
    });
  }

  [Test]
  public void A_row_error_paints_the_glyph_in_the_row_header_unless_ShowRowErrors_is_off() {
    var grid = MakeGrid(out _);
    var backend = RealizeBackend(grid);
    grid.ShowRowHeaders = true;
    grid.RowErrorTextNeeded += (_, e) => e.ErrorText = e.RowIndex == 0 ? "Row is incomplete" : e.ErrorText;
    grid.RowErrorTextSelector = static o => ((Row)o!).Name == "Carol" ? "Duplicate" : null;

    var g = CanvasOf(backend).RaisePaint();

    Assert.Multiple(() => {
      Assert.That(grid.GetRowErrorText(0), Is.EqualTo("Row is incomplete"));
      Assert.That(grid.GetRowErrorText(2), Is.EqualTo("Duplicate"));
      Assert.That(grid.GetRowErrorText(1), Is.Empty);
      Assert.That(g.Operations.Count(static o => o.StartsWith("fillellipse ")), Is.EqualTo(2));
    });

    grid.ShowRowErrors = false;
    Assert.That(CanvasOf(backend).RaisePaint().Operations, Has.None.StartsWith("fillellipse "));
  }

  [Test]
  public void The_new_switches_default_like_WinForms() {
    var grid = new DataGridView();

    Assert.Multiple(() => {
      Assert.That(grid.ShowEditingIcon, Is.True);
      Assert.That(grid.ShowCellErrors, Is.True);
      Assert.That(grid.ShowRowErrors, Is.True);
      Assert.That(grid.StandardTab, Is.False);
    });
  }
}
