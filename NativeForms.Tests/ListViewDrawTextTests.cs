using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;
using Hawkynt.NativeForms.WinForms;
using Hawkynt.NativeForms.WinForms.Drawing;
#if !NETFRAMEWORK // there for every file
using ContentAlignment = Hawkynt.NativeForms.Drawing.ContentAlignment;
#endif
using TextFormatFlags = Hawkynt.NativeForms.Drawing.TextFormatFlags;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The list view owner-draw text members as WinForms (#765): <c>DrawText</c> placed by an alignment (and, from the
/// compatibility package, by <c>TextFormatFlags</c>) on the item, cell and header arguments, and the cell's <c>SubItem</c>.
/// </summary>
[TestFixture]
internal sealed class ListViewDrawTextTests {
  private static ListView Make(out HeadlessCanvasPeer canvas) {
    var list = new ListView { Bounds = new(0, 0, 300, 120), OwnerDraw = true };
    list.Columns.AddRange([new ColumnHeader("Name", 140), new ColumnHeader("Size", 80)]);
    list.Items.AddRange([new ListViewItem("File1", "1 KB")]);
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(list);
    Application.Run(form, backend);
    canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single();
    return list;
  }

  private static string? AlignmentOf(RecordingGraphics g, string text) {
    var prefix = $"text \"{text}\" ";
    return g.Operations.FirstOrDefault(o => o.StartsWith(prefix, StringComparison.Ordinal))?[prefix.Length..].Split(' ')[1];
  }

  [Test]
  public void Given_format_flags_Then_item_cell_and_header_text_are_placed_as_they_say() {
    var list = Make(out var canvas);
    list.DrawItem += static (_, e) => e.DrawText(TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
    list.DrawSubItem += static (_, e) => {
      if (e.ColumnIndex == 1)
        e.DrawText(TextFormatFlags.HorizontalCenter | TextFormatFlags.Bottom);
    };
    list.DrawColumnHeader += static (_, e) => e.DrawText(e.ColumnIndex == 0 ? TextFormatFlags.Default : TextFormatFlags.Right);
    var g = canvas.RaisePaint();
    Assert.Multiple(() => {
      Assert.That(AlignmentOf(g, "File1"), Is.EqualTo(nameof(ContentAlignment.MiddleRight)));
      Assert.That(AlignmentOf(g, "1 KB"), Is.EqualTo(nameof(ContentAlignment.BottomCenter)));
      Assert.That(AlignmentOf(g, "Name"), Is.EqualTo(nameof(ContentAlignment.TopLeft)));
      Assert.That(AlignmentOf(g, "Size"), Is.EqualTo(nameof(ContentAlignment.TopRight)));
    });
  }

  [Test]
  public void Given_an_alignment_Then_the_cell_text_is_placed_there() {
    var list = Make(out var canvas);
    list.DrawItem += static (_, _) => { };
    list.DrawSubItem += static (_, e) => e.DrawText(ContentAlignment.MiddleCenter);
    var g = canvas.RaisePaint();
    Assert.That(AlignmentOf(g, "1 KB"), Is.EqualTo(nameof(ContentAlignment.MiddleCenter)));
  }

  [Test]
  public void Given_a_cell_Then_its_sub_item_is_the_items_cell() {
    var list = Make(out var canvas);
    var seen = new List<string?>();
    list.DrawItem += static (_, _) => { };
    list.DrawSubItem += (_, e) => seen.Add(e.SubItem?.Text);
    canvas.RaisePaint();
    Assert.That(seen, Is.EqualTo(new[] { "File1", "1 KB" }));
    Assert.That(list.Items[0].Cells[1].Text, Is.EqualTo("1 KB"));
  }
}
