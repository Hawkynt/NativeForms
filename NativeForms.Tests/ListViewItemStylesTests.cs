using System.Drawing;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;
#if !NETFRAMEWORK // there for every file
using Font = Hawkynt.NativeForms.Drawing.Font;
#endif

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The colours, fonts and indent of <see cref="ListViewItem"/> and its cells, as WinForms (#765): <c>ForeColor</c>,
/// <c>BackColor</c>, <c>Font</c>, <c>UseItemStyleForSubItems</c>, <c>IndentCount</c>, <c>ImageList</c>,
/// <c>ListViewSubItem.ResetStyle</c> and the constructors that take them.
/// </summary>
[TestFixture]
internal sealed class ListViewItemStylesTests {
  private static readonly Font Bold = new("Sans", 11, FontStyle.Bold);

  private static string Hex(Color c) => $"#{c.A:X2}{c.R:X2}{c.G:X2}{c.B:X2}";

  private static ListView Show(out HeadlessCanvasPeer canvas, params ListViewItem[] items) {
    var list = new ListView { Bounds = new(0, 0, 300, 110), View = ListViewView.Details };
    list.Columns.Add(new ColumnHeader("Name", 100));
    list.Columns.Add(new ColumnHeader("Size", 100));
    foreach (var item in items)
      list.Items.Add(item);

    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(list);
    Application.Run(form, backend);
    canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single();
    return list;
  }

  [Test]
  public void Given_an_item_without_style_Then_it_reads_the_lists_colours_and_font() {
    var list = new ListView { ForeColor = Color.Navy, BackColor = Color.Linen };
    var item = new ListViewItem("a");
    list.Items.Add(item);
    Assert.Multiple(() => {
      Assert.That((item.ForeColor, item.BackColor, item.Font), Is.EqualTo((Color.Navy, Color.Linen, list.Font)));
      Assert.That((item.UseItemStyleForSubItems, item.IndentCount), Is.EqualTo((true, 0)));
      Assert.That(new ListViewItem("free").Font, Is.EqualTo(Control.DefaultFont));
    });
  }

  [Test]
  public void Given_an_item_style_Then_it_is_its_first_cells_and_the_cells_fall_back_to_the_list() {
    var list = new ListView { ForeColor = Color.Navy };
    var item = new ListViewItem(["a", "b"]) { ForeColor = Color.Red, BackColor = Color.Yellow, Font = Bold };
    list.Items.Add(item);
    Assert.Multiple(() => {
      Assert.That((item.Cells[0].ForeColor, item.Cells[0].BackColor, item.Cells[0].Font), Is.EqualTo((Color.Red, Color.Yellow, Bold)));
      Assert.That(item.Cells[1].ForeColor, Is.EqualTo(Color.Navy));
    });

    item.Cells[0].ResetStyle();
    Assert.That(item.ForeColor, Is.EqualTo(Color.Navy));
  }

  [Test]
  public void Given_an_item_style_When_sub_items_change_straight_Then_the_item_keeps_it() {
    var item = new ListViewItem("a") { ForeColor = Color.Red };
    item.SubItems.Add("b");
    item.SubItems.Add("c");
    Assert.That(item.ForeColor, Is.EqualTo(Color.Red));
  }

  [Test]
  public void Given_the_colour_constructors_Then_item_and_cells_get_what_they_were_given() {
    var group = new ListViewGroup("g");
    var item = new ListViewItem(["a", "b"], 1, Color.Red, Color.Empty, Bold, group);
    var keyed = new ListViewItem(["c"], "icon", Color.Empty, Color.Blue, null);
    var cell = item.Cells.Add("c", Color.Green, Color.White, null);
    var free = new ListViewItem.ListViewSubItem(null, "d", Color.Empty, Color.Empty, null);
    Assert.Multiple(() => {
      Assert.That((item.ForeColor, item.Font, item.ImageIndex, item.Group), Is.EqualTo((Color.Red, Bold, 1, group)));
      Assert.That((keyed.BackColor, keyed.ImageKey), Is.EqualTo((Color.Blue, "icon")));
      Assert.That((cell.ForeColor, cell.BackColor, cell.Text, item.Cells.Count), Is.EqualTo((Color.Green, Color.White, "c", 3)));
      Assert.That(free.Text, Is.EqualTo("d"));
    });
  }

  [Test]
  public void Given_a_negative_indent_Then_it_throws() {
    var item = new ListViewItem("a") { IndentCount = 2 };
    Assert.Multiple(() => {
      Assert.That(item.IndentCount, Is.EqualTo(2));
      Assert.That(() => item.IndentCount = -1, Throws.InstanceOf<ArgumentOutOfRangeException>());
    });
  }

  [Test]
  public void Given_a_view_Then_the_image_list_follows_it() {
    var small = new ImageList();
    var large = new ImageList();
    var list = new ListView { SmallImageList = small, LargeImageList = large, View = ListViewView.Details };
    var item = new ListViewItem("a");
    Assert.That(item.ImageList, Is.Null);
    list.Items.Add(item);
    Assert.That(item.ImageList, Is.SameAs(small));
    list.View = ListViewView.LargeIcon;
    Assert.That(item.ImageList, Is.SameAs(large));
  }

  [Test]
  public void Given_a_clone_Then_it_carries_the_styles() {
    var item = new ListViewItem(["a", "b"]) { ForeColor = Color.Red, UseItemStyleForSubItems = false, IndentCount = 1 };
    item.Cells[1].BackColor = Color.Blue;
    var copy = item.Clone();
    Assert.That((copy.ForeColor, copy.UseItemStyleForSubItems, copy.IndentCount, copy.Cells[1].BackColor),
      Is.EqualTo((Color.Red, false, 1, Color.Blue)));
  }

  [Test]
  public void Given_an_item_style_Then_the_whole_row_paints_with_it() {
    var item = new ListViewItem(["Doc", "12 KB"]) { ForeColor = Color.Red, BackColor = Color.Yellow, Font = Bold };
    Show(out var canvas, item, new ListViewItem(["Plain", "1 KB"]));
    var g = canvas.RaisePaint();
    Assert.Multiple(() => {
      Assert.That(g.Operations.Any(static o => o.StartsWith($"text \"Doc\" {Hex(Color.Red)}")), Is.True, string.Join("\n", g.Operations));
      Assert.That(g.Operations.Any(static o => o.StartsWith($"text \"12 KB\" {Hex(Color.Red)}")), Is.True);
      Assert.That(g.Operations.Count(static o => o.StartsWith($"fill {Hex(Color.Yellow)}")), Is.EqualTo(2));
      Assert.That(g.TextDraws.Where(static t => t.Text is "Doc" or "12 KB").Select(static t => t.Font), Is.All.EqualTo(Bold));
      Assert.That(g.Operations.Any(static o => o.StartsWith($"text \"Plain\" {Hex(Color.Red)}")), Is.False);
    });
  }

  [Test]
  public void Given_own_cell_styles_Then_each_cell_paints_with_its_own() {
    var item = new ListViewItem(["Doc", "12 KB"]) { ForeColor = Color.Red, UseItemStyleForSubItems = false };
    item.Cells[1].ForeColor = Color.Green;
    item.Cells[1].BackColor = Color.Blue;
    var list = Show(out var canvas, item);
    var g = canvas.RaisePaint();
    Assert.Multiple(() => {
      Assert.That(g.Operations.Any(static o => o.StartsWith($"text \"Doc\" {Hex(Color.Red)}")), Is.True, string.Join("\n", g.Operations));
      Assert.That(g.Operations.Any(static o => o.StartsWith($"text \"12 KB\" {Hex(Color.Green)}")), Is.True);
      Assert.That(g.Operations.Any(static o => o.StartsWith($"fill {Hex(Color.Blue)} 100,")), Is.True);
    });

    item.UseItemStyleForSubItems = true;
    g = canvas.RaisePaint();
    Assert.That(g.Operations.Any(static o => o.StartsWith($"text \"12 KB\" {Hex(Color.Red)}")), Is.True);
    _ = list;
  }

  [Test]
  public void Given_an_indent_Then_the_label_starts_that_many_small_icons_further_in() {
    var item = new ListViewItem("Child");
    Show(out var canvas, item, new ListViewItem("Top"));
    var before = canvas.RaisePaint().TextRects.Single(static t => t.Text == "Child").Bounds.X;
    item.IndentCount = 2;
    var after = canvas.RaisePaint().TextRects.Single(static t => t.Text == "Child").Bounds.X;
    Assert.That(after - before, Is.EqualTo(32));
  }

  [Test]
  public void Given_a_selected_styled_item_Then_it_paints_as_selected() {
    var item = new ListViewItem(["Doc", "12 KB"]) { ForeColor = Color.Red, BackColor = Color.Yellow };
    var list = Show(out var canvas, item);
    list.Focus();
    item.Selected = true;
    var g = canvas.RaisePaint();
    Assert.Multiple(() => {
      Assert.That(g.Operations.Any(static o => o.StartsWith($"fill {Hex(Color.Yellow)}")), Is.False);
      Assert.That(g.Operations.Any(o => o.StartsWith($"text \"Doc\" {Hex(list.Theme.SelectionText)}")), Is.True, string.Join("\n", g.Operations));
    });
  }
}
