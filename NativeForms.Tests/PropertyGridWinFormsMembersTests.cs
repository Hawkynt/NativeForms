using System.Drawing;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;
#if !NETFRAMEWORK // there for every file
using Font = Hawkynt.NativeForms.Drawing.Font;
#endif

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #466: the property grid's sort modes, toolbar, help and commands panes, colours, glyph style, the
/// selected objects and the selection events.
/// </summary>
[TestFixture]
internal sealed partial class PropertyGridWinFormsMembersTests {
  // The headless theme: rows are 22 px, a text line 16 px. With the toolbar, rows start at 26 (a 22 px
  // button and 2 px around it); with large buttons at 42. In the 300 px grid the description strip
  // takes the bottom 54 px (a name and two description lines plus 3 px above and below) from y = 246,
  // and the commands pane the 24 px above it (one line plus 4 px above and below) from y = 222.

  private sealed class Item(string name, string size) : IGridEditable {
    public string Name = name;
    public string Size = size;
    public string Notes = "";

    public void PopulateGrid(PropertyGrid grid) {
      grid.AddRow(new PropertyGridRow("Name", () => this.Name, v => this.Name = v) { Category = "General" });
      grid.AddRow(new PropertyGridRow("Size", () => this.Size, v => this.Size = v) { Category = "Layout" });
      grid.AddRow(new PropertyGridRow("Notes", () => this.Notes, v => this.Notes = v) { Category = "General", Description = "Free text." });
    }
  }

  private sealed class Label(string caption) : IGridEditable {
    public string Name = caption;

    public void PopulateGrid(PropertyGrid grid) {
      grid.AddRow(new PropertyGridRow("Name", () => this.Name, v => this.Name = v) { Category = "General" });
      grid.AddRow(new PropertyGridRow("Id", () => "7") { Category = "General" });
    }
  }

  private static PropertyGrid Create(out HeadlessCanvasPeer canvas, Action<PropertyGrid>? setup = null) {
    var grid = new PropertyGrid { Bounds = new(0, 0, 300, 300) };
    grid.AddRow(new PropertyGridRow("Zeta", () => "z", _ => { }) { Category = "Beta" });
    grid.AddRow(new PropertyGridRow("Alpha", () => "a", _ => { }) { Category = "Alef" });
    grid.AddRow(new PropertyGridRow("Mid", () => "m", _ => { }) { Category = "Beta" });
    setup?.Invoke(grid);
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(grid);
    Application.Run(form, backend);
    canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single(c => c.Bounds == grid.Bounds);
    return grid;
  }

  /// <summary>The texts drawn in the rows area, top to bottom.</summary>
  private static List<string> Lines(HeadlessCanvasPeer canvas, params string[] watched) {
    var g = canvas.RaisePaint();
    return [.. g.TextRects.Where(t => watched.Contains(t.Text)).OrderBy(t => t.Bounds.Y).Select(t => t.Text)];
  }

  private static readonly string[] _Watched = ["Alef", "Beta", "Alpha", "Mid", "Zeta"];

  private static void Click(HeadlessCanvasPeer canvas, int x, int y) {
    canvas.RaiseMouseDown(x, y, MouseButtons.Left, KeyModifiers.None);
    canvas.RaiseMouseUp(x, y, MouseButtons.Left, KeyModifiers.None);
  }

  [Test]
  public void Defaults() {
    var grid = new PropertyGrid();

    Assert.Multiple(() => {
      Assert.That(grid.PropertySort, Is.EqualTo(PropertySort.Categorized));
      Assert.That((grid.HelpVisible, grid.ToolbarVisible, grid.LargeButtons), Is.EqualTo((true, false, false)));
      Assert.That((grid.CommandsVisibleIfAvailable, grid.CommandsVisible, grid.CanShowVisualStyleGlyphs), Is.EqualTo((true, false, true)));
      Assert.That((grid.SelectedObject, grid.SelectedObjects), Is.EqualTo((null as object, Array.Empty<object>())));
      Assert.That(new[] { grid.ViewBackColor, grid.ViewForeColor, grid.ViewBorderColor, grid.LineColor, grid.CategoryForeColor, grid.CategorySplitterColor,
        grid.DisabledItemForeColor, grid.SelectedItemWithFocusBackColor, grid.SelectedItemWithFocusForeColor, grid.HelpBackColor, grid.HelpForeColor,
        grid.HelpBorderColor, grid.CommandsBackColor, grid.CommandsForeColor, grid.CommandsBorderColor, grid.CommandsLinkColor,
        grid.CommandsActiveLinkColor, grid.CommandsDisabledLinkColor }, Has.All.EqualTo(Color.Empty));
    });
  }

  // --- PropertySort -----------------------------------------------------------------------------

  [Test]
  public void Categorized_groups_rows_under_their_categories_in_the_order_they_first_appear() {
    Create(out var canvas);

    Assert.That(Lines(canvas, _Watched), Is.EqualTo(new[] { "Beta", "Zeta", "Mid", "Alef", "Alpha" }));
  }

  [Test]
  public void Given_PropertySort_Alphabetical_then_categories_disappear_and_rows_sort_by_name() {
    Create(out var canvas, g => g.PropertySort = PropertySort.Alphabetical);

    Assert.That(Lines(canvas, _Watched), Is.EqualTo(new[] { "Alpha", "Mid", "Zeta" }));
  }

  [Test]
  public void NoSort_lists_the_rows_in_the_order_they_were_added_without_headers() {
    Create(out var canvas, g => g.PropertySort = PropertySort.NoSort);

    Assert.That(Lines(canvas, _Watched), Is.EqualTo(new[] { "Zeta", "Alpha", "Mid" }));
  }

  [Test]
  public void CategorizedAlphabetical_sorts_the_categories_and_their_rows() {
    Create(out var canvas, g => g.PropertySort = PropertySort.CategorizedAlphabetical);

    Assert.That(Lines(canvas, _Watched), Is.EqualTo(new[] { "Alef", "Alpha", "Beta", "Mid", "Zeta" }));
  }

  [Test]
  public void PropertySortChanged_fires_once_per_change() {
    var grid = Create(out _);
    var raised = 0;
    grid.PropertySortChanged += (_, _) => ++raised;

    grid.PropertySort = PropertySort.Alphabetical;
    grid.PropertySort = PropertySort.Alphabetical;

    Assert.That(raised, Is.EqualTo(1));
    Assert.That(() => grid.PropertySort = (PropertySort)7, Throws.InstanceOf<ArgumentOutOfRangeException>());
  }

  [Test]
  public void Arrow_keys_follow_the_sorted_order() {
    var grid = Create(out var canvas, g => g.PropertySort = PropertySort.Alphabetical);

    canvas.RaiseKeyDown(Keys.Down);
    canvas.RaiseKeyDown(Keys.Down);

    Assert.That(grid.SelectedRow!.Name, Is.EqualTo("Mid"));
  }

  [Test]
  public void Collapsing_all_hides_every_row_and_expanding_all_brings_them_back() {
    var grid = Create(out var canvas);
    grid.SelectedRow = grid.Rows[0];

    grid.CollapseAllGridItems();
    Assert.Multiple(() => {
      Assert.That(Lines(canvas, _Watched), Is.EqualTo(new[] { "Beta", "Alef" }));
      Assert.That(grid.SelectedRow, Is.Null, "a collapsed row is deselected");
    });

    grid.ExpandAllGridItems();
    Assert.That(Lines(canvas, _Watched), Has.Count.EqualTo(5));
  }

  // --- Toolbar ----------------------------------------------------------------------------------

  [Test]
  public void The_toolbar_pushes_the_rows_down_and_its_buttons_switch_the_sort() {
    var grid = Create(out var canvas, g => g.ToolbarVisible = true);
    var raised = 0;
    grid.PropertySortChanged += (_, _) => ++raised;
    var g = canvas.RaisePaint();
    Assert.That(g.TextRects.Single(t => t.Text == "Beta").Bounds.Y, Is.EqualTo(26), "the first header sits below the 26 px toolbar");

    Click(canvas, 37, 12); // Alphabetical
    Assert.That(grid.PropertySort, Is.EqualTo(PropertySort.Alphabetical));

    Click(canvas, 13, 12); // Categorized
    Assert.Multiple(() => {
      Assert.That(grid.PropertySort, Is.EqualTo(PropertySort.CategorizedAlphabetical), "as WinForms, the Categorized button also sorts by name");
      Assert.That(raised, Is.EqualTo(2));
    });

    Click(canvas, 37, 59); // the first row below the Alef header, under the toolbar
    Assert.That(grid.SelectedRow!.Name, Is.EqualTo("Alpha"));
  }

  [Test]
  public void Large_buttons_make_the_toolbar_taller() {
    Create(out var canvas, g => { g.ToolbarVisible = true; g.LargeButtons = true; });

    Assert.That(canvas.RaisePaint().TextRects.Single(t => t.Text == "Beta").Bounds.Y, Is.EqualTo(42));
  }

  [Test]
  public void Without_the_toolbar_nothing_is_painted_above_the_rows() {
    Create(out var canvas);

    Assert.That(canvas.RaisePaint().TextRects.Single(t => t.Text == "Beta").Bounds.Y, Is.Zero);
  }

  // --- Help and commands panes ------------------------------------------------------------------

  [Test]
  public void Given_HelpVisible_false_then_the_description_pane_is_hidden() {
    var item = new Item("Box", "S");
    var grid = Create(out var canvas, g => g.SelectedObject = item);
    grid.SelectedRow = grid.Rows.Single(r => r.Name == "Notes");
    Assert.That(canvas.RaisePaint().Operations, Has.Some.Contains("\"Free text.\""));

    grid.HelpVisible = false;

    var ops = canvas.RaisePaint().Operations;
    Assert.Multiple(() => {
      Assert.That(ops, Has.None.Contains("\"Free text.\""));
      Assert.That(ops, Has.None.Contains(" 0,246-"), "no strip border either");
    });
  }

  [Test]
  public void Commands_show_as_links_that_run_when_clicked() {
    var ran = new List<string>();
    var grid = Create(out var canvas);
    grid.Commands.Add(new PropertyGridCommand("Reset", () => ran.Add("Reset")));
    grid.Commands.Add(new PropertyGridCommand("Edit", () => ran.Add("Edit")) { Enabled = false });
    grid.Commands.Add(new PropertyGridCommand("Copy", () => ran.Add("Copy")));
    Assert.That(grid.CommandsVisible, Is.True);

    var g = canvas.RaisePaint();
    var reset = g.TextRects.Single(t => t.Text == "Reset").Bounds;
    var edit = g.TextRects.Single(t => t.Text == "Edit").Bounds;
    var copy = g.TextRects.Single(t => t.Text == "Copy").Bounds;
    Assert.Multiple(() => {
      Assert.That(reset.Y, Is.EqualTo(226), "the pane sits above the description strip");
      Assert.That(edit.X, Is.EqualTo(reset.Right + 14), "after a \", \" separator");
    });

    Click(canvas, reset.X + 2, reset.Y + 4);
    Click(canvas, edit.X + 2, edit.Y + 4);
    Click(canvas, copy.X + 2, copy.Y + 4);
    Assert.That(ran, Is.EqualTo(new[] { "Reset", "Copy" }), "a disabled command does not run");

    grid.CommandsVisibleIfAvailable = false;
    Assert.Multiple(() => {
      Assert.That(grid.CommandsVisible, Is.False);
      Assert.That(canvas.RaisePaint().Operations, Has.None.Contains("\"Reset\""));
    });
  }

  [Test]
  public void Command_colours_paint_the_pane_and_its_links() {
    var grid = Create(out var canvas, g => {
      g.CommandsBackColor = Color.Ivory;
      g.CommandsBorderColor = Color.Olive;
      g.CommandsForeColor = Color.Gray;
      g.CommandsLinkColor = Color.Navy;
      g.CommandsActiveLinkColor = Color.Red;
      g.CommandsDisabledLinkColor = Color.Silver;
    });
    grid.Commands.Add(new PropertyGridCommand("Reset", () => { }));
    grid.Commands.Add(new PropertyGridCommand("Edit", () => { }) { Enabled = false });

    var ops = canvas.RaisePaint().Operations;
    Assert.Multiple(() => {
      Assert.That(ops, Has.Some.StartsWith($"fill {Hex(Color.Ivory)} 0,222,"));
      Assert.That(ops, Has.Some.StartsWith($"line {Hex(Color.Olive)} 0,222-"));
      Assert.That(ops, Has.Some.StartsWith($"text \", \" {Hex(Color.Gray)}"));
      Assert.That(ops, Has.Some.StartsWith($"text \"Reset\" {Hex(Color.Navy)}"));
      Assert.That(ops, Has.Some.StartsWith($"text \"Edit\" {Hex(Color.Silver)}"));
    });

    canvas.RaiseMouseMove(6, 230);
    Assert.That(canvas.RaisePaint().Operations, Has.Some.StartsWith($"text \"Reset\" {Hex(Color.Red)}"), "the link under the pointer");
  }

  // --- Colours ----------------------------------------------------------------------------------

  [Test]
  public void View_category_and_help_colours_paint_their_parts() {
    var item = new Item("Box", "S");
    var grid = Create(out var canvas, g => {
      g.SelectedObject = item;
      g.ViewBackColor = Color.Ivory;
      g.ViewForeColor = Color.DarkGreen;
      g.ViewBorderColor = Color.Maroon;
      g.LineColor = Color.Khaki;
      g.CategoryForeColor = Color.Purple;
      g.CategorySplitterColor = Color.Orange;
      g.HelpBackColor = Color.Linen;
      g.HelpForeColor = Color.Teal;
      g.HelpBorderColor = Color.Olive;
    });
    grid.SelectedRow = grid.Rows.Single(r => r.Name == "Notes");

    var ops = canvas.RaisePaint().Operations;
    Assert.Multiple(() => {
      Assert.That(ops, Has.Some.StartsWith($"fill {Hex(Color.Ivory)} 0,0,300,300"), "the view background");
      Assert.That(ops, Has.Some.StartsWith($"text \"Box\" {Hex(Color.DarkGreen)}"), "a value");
      Assert.That(ops, Has.Some.StartsWith($"rect {Hex(Color.Maroon)} 0,0,300,300"), "the frame");
      Assert.That(ops, Has.Some.StartsWith($"fill {Hex(Color.Khaki)} 0,0,300,22"), "a category header");
      Assert.That(ops, Has.Some.StartsWith($"line {Hex(Color.Khaki)} "), "the splitter");
      Assert.That(ops, Has.Some.StartsWith($"text \"General\" {Hex(Color.Purple)}"));
      Assert.That(ops, Has.Some.StartsWith($"line {Hex(Color.Orange)} 0,66-"), "above the second header (General: Name, Notes)");
      Assert.That(ops, Has.None.StartsWith($"line {Hex(Color.Orange)} 0,0-"), "never above the first");
      Assert.That(ops, Has.Some.StartsWith($"fill {Hex(Color.Linen)} 0,246,"), "the help pane");
      Assert.That(ops, Has.Some.StartsWith($"line {Hex(Color.Olive)} 0,246-"));
      Assert.That(ops, Has.Some.StartsWith($"text \"Free text.\" {Hex(Color.Teal)}"));
    });
  }

  [Test]
  public void Read_only_values_use_the_disabled_item_colour() {
    Create(out var canvas, g => {
      g.SelectedObject = new Label("Caption");
      g.DisabledItemForeColor = Color.Sienna;
    });

    Assert.That(canvas.RaisePaint().Operations, Has.Some.StartsWith($"text \"7\" {Hex(Color.Sienna)}"));
  }

  [Test]
  public void The_selected_row_uses_the_focus_colours_while_the_grid_has_the_focus() {
    var grid = Create(out var canvas, g => {
      g.SelectedItemWithFocusBackColor = Color.Navy;
      g.SelectedItemWithFocusForeColor = Color.Yellow;
    });

    Click(canvas, 40, 33); // Zeta, and the grid takes the focus
    var ops = canvas.RaisePaint().Operations;

    Assert.Multiple(() => {
      Assert.That(grid.Focused, Is.True);
      Assert.That(ops, Has.Some.StartsWith($"fill {Hex(Color.Navy)} 0,22,300,22"));
      Assert.That(ops, Has.Some.StartsWith($"text \"Zeta\" {Hex(Color.Yellow)}"));
    });
  }

  // --- Glyphs -----------------------------------------------------------------------------------

  private sealed partial class ThemedSurface(RecordingGraphics inner) : IGraphics {
    public int Parts;
    public void FillRectangle(Color color, Rectangle bounds) => inner.FillRectangle(color, bounds);
    public void DrawRectangle(Color color, Rectangle bounds, int thickness = 1) => inner.DrawRectangle(color, bounds, thickness);
    public void FillEllipse(Color color, Rectangle bounds) => inner.FillEllipse(color, bounds);
    public void DrawEllipse(Color color, Rectangle bounds, int thickness = 1) => inner.DrawEllipse(color, bounds, thickness);
    public void FillRoundedRectangle(Color color, Rectangle bounds, int radius) => inner.FillRoundedRectangle(color, bounds, radius);
    public void DrawRoundedRectangle(Color color, Rectangle bounds, int radius, int thickness = 1) => inner.DrawRoundedRectangle(color, bounds, radius, thickness);
    public void DrawLine(Color color, int x1, int y1, int x2, int y2, int thickness = 1) => inner.DrawLine(color, x1, y1, x2, y2, thickness);
    public void DrawText(string text, Font font, Color color, Rectangle bounds, ContentAlignment alignment = ContentAlignment.TopLeft) => inner.DrawText(text, font, color, bounds, alignment);
    public Size MeasureText(string text, Font font) => inner.MeasureText(text, font);
    public void DrawImage(IImage image, Rectangle bounds) => inner.DrawImage(image, bounds);
    public void PushClip(Rectangle bounds) => inner.PushClip(bounds);
    public void PopClip() => inner.PopClip();

    public bool DrawThemePart(ThemePart part, ThemePartState state, Rectangle bounds) {
      ++this.Parts;
      return true;
    }
  }

  [Test]
  public void CanShowVisualStyleGlyphs_false_draws_the_classic_box_where_the_platform_has_a_glyph() {
    var grid = Create(out var canvas);
    var themed = new ThemedSurface(new RecordingGraphics());
    canvas.RaisePaint(themed);
    Assert.That(themed.Parts, Is.EqualTo(2), "one platform glyph per header");

    grid.CanShowVisualStyleGlyphs = false;
    var classic = new ThemedSurface(new RecordingGraphics());
    canvas.RaisePaint(classic);
    Assert.That(classic.Parts, Is.Zero);
  }

  // --- Selected objects -------------------------------------------------------------------------

  [Test]
  public void SelectedObject_shows_the_rows_the_object_describes() {
    var item = new Item("Box", "S");
    var grid = Create(out _);

    grid.SelectedObject = item;
    grid.Rows.Single(r => r.Name == "Size").Set!("L");

    Assert.Multiple(() => {
      Assert.That(grid.Rows.Select(r => r.Name), Is.EqualTo(new[] { "Name", "Size", "Notes" }), "the earlier rows are replaced");
      Assert.That(item.Size, Is.EqualTo("L"));
      Assert.That(grid.SelectedObject, Is.SameAs(item));
      Assert.That(grid.SelectedObjects, Is.EqualTo(new object[] { item }));
    });
  }

  [Test]
  public void An_object_that_does_not_describe_itself_shows_no_rows() {
    var grid = Create(out _);

    grid.SelectedObject = new object();

    Assert.That(grid.Rows, Is.Empty);
  }

  [Test]
  public void Given_a_new_selection_then_SelectedObjectsChanged_fires_once() {
    var item = new Item("Box", "S");
    var grid = Create(out _);
    var raised = 0;
    grid.SelectedObjectsChanged += (_, _) => ++raised;

    grid.SelectedObject = item;
    Assert.That(raised, Is.EqualTo(1));

    grid.SelectedObject = item;
    grid.SelectedObjects = [item];
    Assert.That(raised, Is.EqualTo(1), "the same selection again only re-reads the rows");

    grid.SelectedObject = null;
    Assert.Multiple(() => {
      Assert.That(raised, Is.EqualTo(2));
      Assert.That(grid.Rows, Is.Empty);
    });
  }

  [Test]
  public void Several_objects_share_the_rows_they_all_have() {
    var a = new Item("Box", "S");
    var b = new Item("Crate", "S");
    var label = new Label("Caption");
    var grid = Create(out _);

    grid.SelectedObjects = [a, b];
    var name = grid.Rows.Single(r => r.Name == "Name");
    var size = grid.Rows.Single(r => r.Name == "Size");
    Assert.Multiple(() => {
      Assert.That(grid.Rows.Select(r => r.Name), Is.EqualTo(new[] { "Name", "Size", "Notes" }));
      Assert.That(name.Get(), Is.Empty, "the names differ");
      Assert.That(size.Get(), Is.EqualTo("S"), "the sizes agree");
      Assert.That(grid.SelectedObject, Is.SameAs(a));
    });

    name.Set!("Pallet");
    Assert.That((a.Name, b.Name), Is.EqualTo(("Pallet", "Pallet")), "a commit writes every object");

    grid.SelectedObjects = [a, label];
    Assert.Multiple(() => {
      Assert.That(grid.Rows.Select(r => r.Name), Is.EqualTo(new[] { "Name" }), "only the row both have");
      Assert.That(() => grid.SelectedObjects = [a, null!], Throws.ArgumentException);
    });
  }

  [Test]
  public void A_row_read_only_on_one_object_is_read_only_for_the_selection() {
    var grid = Create(out _);

    grid.SelectedObjects = [new Label("A"), new Label("B")];

    Assert.That(grid.Rows.Single(r => r.Name == "Id").Set, Is.Null);
  }

  [Test]
  public void A_new_selection_keeps_the_selected_row_by_name() {
    var grid = Create(out _);
    grid.SelectedObject = new Item("Box", "S");
    grid.SelectedRow = grid.Rows.Single(r => r.Name == "Size");
    SelectedRowChangedEventArgs? change = null;
    grid.SelectedRowChanged += (_, e) => change = e;

    grid.SelectedObject = new Item("Crate", "M");

    Assert.Multiple(() => {
      Assert.That(grid.SelectedRow!.Name, Is.EqualTo("Size"));
      Assert.That(grid.SelectedRow.Get(), Is.EqualTo("M"));
      Assert.That(change!.OldSelection!.Get(), Is.EqualTo("S"), "the event carries the row selected before");
      Assert.That(change.NewSelection, Is.SameAs(grid.SelectedRow));
    });
  }

  [Test]
  public void SelectedRowChanged_carries_the_old_and_the_new_row() {
    var grid = Create(out _);
    var events = new List<SelectedRowChangedEventArgs>();
    grid.SelectedRowChanged += (_, e) => events.Add(e);

    grid.SelectedRow = grid.Rows[0];
    grid.SelectedRow = grid.Rows[1];

    Assert.That(events.Select(e => (e.OldSelection?.Name, e.NewSelection?.Name)),
      Is.EqualTo(new (string?, string?)[] { (null, "Zeta"), ("Zeta", "Alpha") }));
  }

  private static string Hex(Color c) => $"#{c.A:X2}{c.R:X2}{c.G:X2}{c.B:X2}";
}
