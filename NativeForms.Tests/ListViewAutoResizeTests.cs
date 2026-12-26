using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// Sizing a <see cref="ListView"/>'s columns to fit (#765), as WinForms' <c>AutoResizeColumn</c>,
/// <c>AutoResizeColumns</c>, <c>ColumnHeader.AutoResize</c> and the widths -1 (fit the content) and -2 (fit the
/// header, the last column filling the rest), with <c>ColumnHeader.ImageList</c> and <c>ColumnHeader.Clone</c>.
/// </summary>
[TestFixture]
internal sealed class ListViewAutoResizeTests {
  private const int _Pad = 2;

  private static int TextWidth(string text) => RecordingGraphics.Measure(text).Width;

  private static ListView List(params ColumnHeader[] columns) {
    var list = new ListView { Bounds = new(0, 0, 400, 200), View = ListViewView.Details };
    foreach (var column in columns)
      list.Columns.Add(column);
    list.Items.Add(new ListViewItem("a", "short", "x"));
    list.Items.Add(new ListViewItem("bb", "a much longer text", "y"));
    return list;
  }

  private static ListView Realize(ListView list) {
    var form = new Form();
    form.Controls.Add(list);
    Application.Run(form, new HeadlessBackend());
    return list;
  }

  private static ColumnHeader[] Three() => [new("Name", 50), new("Description", 50), new("Size", 50)];

  [Test]
  public void Given_a_column_sized_to_its_content_Then_it_fits_its_longest_text() {
    var list = Realize(List(Three()));
    list.AutoResizeColumn(1, ColumnHeaderAutoResizeStyle.ColumnContent);
    Assert.That(list.Columns[1].Width, Is.EqualTo(TextWidth("a much longer text") + (2 * _Pad)));
  }

  [Test]
  public void Given_a_column_sized_to_its_header_Then_it_fits_the_caption_and_the_last_one_fills_the_rest() {
    var list = Realize(List(Three()));
    list.AutoResizeColumn(1, ColumnHeaderAutoResizeStyle.HeaderSize);
    list.AutoResizeColumn(2, ColumnHeaderAutoResizeStyle.HeaderSize);
    Assert.Multiple(() => {
      Assert.That(list.Columns[1].Width, Is.EqualTo(TextWidth("Description") + (2 * _Pad) + 2));
      Assert.That(list.Columns[2].Width, Is.EqualTo(400 - list.Columns[0].Width - list.Columns[1].Width), "the last column reaches the right edge");
    });
  }

  [Test]
  public void Given_every_column_sized_When_none_is_asked_Then_the_widths_stay() {
    var list = Realize(List(Three()));
    list.AutoResizeColumns(ColumnHeaderAutoResizeStyle.None);
    Assert.That(list.Columns.Select(c => c.Width), Is.EqualTo(new[] { 50, 50, 50 }));

    list.AutoResizeColumns(ColumnHeaderAutoResizeStyle.ColumnContent);
    Assert.Multiple(() => {
      Assert.That(list.Columns[1].Width, Is.EqualTo(TextWidth("a much longer text") + (2 * _Pad)));
      Assert.That(list.Columns[2].Width, Is.EqualTo(TextWidth("x") + (2 * _Pad)));
      Assert.That(list.Columns[0].Width, Is.EqualTo(TextWidth("bb") + (2 * _Pad)));
    });
    Assert.That(() => list.AutoResizeColumn(3, ColumnHeaderAutoResizeStyle.HeaderSize), Throws.TypeOf<ArgumentOutOfRangeException>());
  }

  [Test]
  public void Given_check_boxes_Then_the_first_columns_content_width_makes_room_for_them() {
    var plain = Realize(List(Three()));
    var checks = List(Three());
    checks.CheckBoxes = true;
    Realize(checks);
    plain.AutoResizeColumn(0, ColumnHeaderAutoResizeStyle.ColumnContent);
    checks.AutoResizeColumn(0, ColumnHeaderAutoResizeStyle.ColumnContent);
    Assert.That(checks.Columns[0].Width, Is.GreaterThan(plain.Columns[0].Width));
  }

  [Test]
  public void Given_a_column_When_it_resizes_itself_Then_its_list_sizes_it() {
    var list = Realize(List(Three()));
    list.Columns[1].AutoResize(ColumnHeaderAutoResizeStyle.ColumnContent);
    Assert.That(list.Columns[1].Width, Is.EqualTo(TextWidth("a much longer text") + (2 * _Pad)));
    Assert.DoesNotThrow(() => new ColumnHeader().AutoResize(ColumnHeaderAutoResizeStyle.HeaderSize), "a column in no list keeps its width");
  }

  [Test]
  public void Given_the_winforms_widths_before_the_list_is_shown_Then_they_fit_once_it_is() {
    var list = List(new ColumnHeader("Name", 50), new ColumnHeader("Description", -1), new ColumnHeader("Size", -2));
    Assert.That(list.Columns[1].Width, Is.EqualTo(-1), "kept until the list can measure");
    Realize(list);
    Assert.Multiple(() => {
      Assert.That(list.Columns[1].Width, Is.EqualTo(TextWidth("a much longer text") + (2 * _Pad)));
      Assert.That(list.Columns[2].Width, Is.EqualTo(400 - 50 - list.Columns[1].Width));
    });
  }

  [Test]
  public void Given_a_shown_list_When_a_column_gets_a_winforms_width_or_is_added_with_one_Then_it_fits_at_once() {
    var list = Realize(List(Three()));
    list.Columns[1].Width = -1;
    list.Columns.Add("Extra", -2, Drawing.ContentAlignment.MiddleLeft);
    Assert.Multiple(() => {
      Assert.That(list.Columns[1].Width, Is.EqualTo(TextWidth("a much longer text") + (2 * _Pad)));
      Assert.That(list.Columns[3].Width, Is.GreaterThanOrEqualTo(TextWidth("Extra") + (2 * _Pad) + 2));
    });
  }

  [Test]
  public void Given_a_column_Then_its_image_list_is_its_lists_small_one_and_a_clone_copies_caption_width_and_alignment() {
    using var images = new ImageList();
    var list = List(Three());
    list.SmallImageList = images;
    var column = list.Columns[0];
    column.TextAlign = Drawing.ContentAlignment.MiddleRight;
    column.Name = "key";

    var copy = column.Clone();

    Assert.Multiple(() => {
      Assert.That(column.ImageList, Is.SameAs(images));
      Assert.That(new ColumnHeader().ImageList, Is.Null);
      Assert.That((copy.Text, copy.Width, copy.TextAlign), Is.EqualTo(("Name", 50, Drawing.ContentAlignment.MiddleRight)));
      Assert.That(copy.ListView, Is.Null);
      Assert.That(copy.Name, Is.Empty, "WinForms' Clone copies caption, width and alignment only");
    });
  }
}
