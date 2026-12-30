using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <see cref="ListView.OwnerDraw"/> (#451): <see cref="ListView.DrawItem"/>, <see cref="ListView.DrawSubItem"/>
/// and <see cref="ListView.DrawColumnHeader"/> paint through <see cref="Hawkynt.NativeForms.Drawing.IGraphics"/>, and
/// <c>DrawDefault</c> hands a part back to the list. Details: header 0..22, rows 22 px; "Name" 0..140, "Size" 140..220.
/// </summary>
[TestFixture]
internal sealed class ListViewOwnerDrawTests {
  private static readonly Color _Ink = Color.FromArgb(255, 1, 2, 3);

  private static string Hex(Color c) => $"#{c.A:X2}{c.R:X2}{c.G:X2}{c.B:X2}";

  private static ListView Make(out HeadlessCanvasPeer canvas) {
    var list = new ListView { Bounds = new(0, 0, 300, 120), OwnerDraw = true };
    list.Columns.AddRange([new ColumnHeader("Name", 140), new ColumnHeader("Size", 80)]);
    list.Items.AddRange([new ListViewItem("File1", "1 KB"), new ListViewItem("File2", "2 KB")]);
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(list);
    Application.Run(form, backend);
    canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single();
    return list;
  }

  [Test]
  public void OwnerDraw_is_off_by_default() => Assert.That(new ListView().OwnerDraw, Is.False);

  [Test]
  public void Without_handlers_an_owner_drawn_list_paints_as_usual() {
    var list = Make(out var canvas);

    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(g.DrewText("Name"), Is.True);
      Assert.That(g.DrewText("File1"), Is.True);
      Assert.That(g.DrewText("2 KB"), Is.True);
    });
  }

  [Test]
  public void DrawItem_paints_the_item_through_IGraphics_and_replaces_the_default() {
    var list = Make(out var canvas);
    var seen = new List<string>();
    list.DrawItem += (_, e) => {
      seen.Add($"{e.ItemIndex} {e.Item.Text} {e.Bounds}");
      e.Graphics.FillRectangle(_Ink, e.Bounds);
    };
    list.DrawSubItem += (_, _) => { };

    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(seen, Is.EqualTo(new[] { $"0 File1 {new Rectangle(0, 22, 300, 22)}", $"1 File2 {new Rectangle(0, 44, 300, 22)}" }));
      Assert.That(g.Operations, Does.Contain($"fill {Hex(_Ink)} 0,22,300,22"));
      Assert.That(g.DrewText("File1"), Is.False, "the handler drew no text and asked for no default");
    });
  }

  [Test]
  public void DrawDefault_in_DrawItem_paints_the_whole_row_by_default_and_skips_DrawSubItem() {
    var list = Make(out var canvas);
    list.DrawItem += (_, e) => e.DrawDefault = true;
    var cells = 0;
    list.DrawSubItem += (_, _) => ++cells;

    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(cells, Is.Zero);
      Assert.That(g.DrewText("File1"), Is.True);
      Assert.That(g.DrewText("1 KB"), Is.True);
    });
  }

  [Test]
  public void Given_OwnerDraw_with_DrawDefault_in_DrawSubItem_then_the_default_rendering_is_used_for_that_sub_item() {
    var list = Make(out var canvas);
    list.DrawItem += (_, _) => { };
    var cells = new List<string>();
    list.DrawSubItem += (_, e) => {
      cells.Add($"{e.ItemIndex}:{e.ColumnIndex} {e.Text} {e.Bounds.X},{e.Bounds.Width}");
      if (e.ColumnIndex == 1)
        e.DrawDefault = true;
      else
        e.Graphics.DrawText("custom", list.Font, _Ink, e.Bounds);
    };

    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(cells, Is.EqualTo(new[] { "0:0 File1 0,140", "0:1 1 KB 140,80", "1:0 File2 0,140", "1:1 2 KB 140,80" }));
      Assert.That(g.DrewText("1 KB"), Is.True, "default rendering for the sub-item");
      Assert.That(g.DrewText("File1"), Is.False, "column 0 was drawn by the handler");
      Assert.That(g.TextRects.Count(t => t.Text == "custom"), Is.EqualTo(2));
    });
  }

  [Test]
  public void The_item_state_reports_selection_focus_and_checks() {
    var list = Make(out var canvas);
    list.CheckBoxes = true;
    list.Items[1].Checked = true;
    list.SelectedIndex = 0;
    canvas.RaiseGotFocus();
    var states = new Dictionary<int, ListViewItemStates>();
    list.DrawItem += (_, e) => states[e.ItemIndex] = e.State;

    canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(states[0], Is.EqualTo(ListViewItemStates.Selected | ListViewItemStates.Focused));
      Assert.That(states[1], Is.EqualTo(ListViewItemStates.Checked));
    });
  }

  [Test]
  public void The_helpers_draw_the_background_text_and_focus_ring() {
    var list = Make(out var canvas);
    list.HideSelection = false;
    list.SelectedIndex = 0;
    list.DrawItem += (_, e) => {
      e.DrawBackground();
      e.DrawText();
      e.DrawFocusRectangle();
    };
    list.DrawSubItem += (_, _) => { };

    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(g.Operations, Does.Contain($"fill {Hex(list.Theme.SelectionBackground)} 0,22,300,22"), "selected background");
      Assert.That(g.Operations, Does.Contain($"fill {Hex(list.BackColor)} 0,44,300,22"), "plain background");
      Assert.That(g.Operations.Any(o => o.StartsWith($"text \"File1\" {Hex(list.Theme.SelectionText)}")), Is.True);
    });
  }

  [Test]
  public void DrawColumnHeader_paints_the_headers_and_DrawDefault_hands_one_back() {
    var list = Make(out var canvas);
    var headers = new List<string>();
    list.DrawColumnHeader += (_, e) => {
      headers.Add($"{e.ColumnIndex} {e.Header.Text} {e.Bounds}");
      if (e.ColumnIndex == 0) {
        e.DrawBackground();
        e.Graphics.DrawText("NAME", e.Font, e.ForeColor, e.Bounds);
      } else
        e.DrawDefault = true;
    };

    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(headers, Is.EqualTo(new[] { $"0 Name {new Rectangle(0, 0, 140, 22)}", $"1 Size {new Rectangle(140, 0, 80, 22)}" }));
      Assert.That(g.DrewText("NAME"), Is.True);
      Assert.That(g.DrewText("Name"), Is.False);
      Assert.That(g.DrewText("Size"), Is.True, "the default header");
    });
  }

  [Test]
  public void In_the_icon_views_only_DrawItem_is_raised() {
    var list = Make(out var canvas);
    list.View = ListViewView.LargeIcon;
    var items = 0;
    var cells = 0;
    list.DrawItem += (_, e) => ++items;
    list.DrawSubItem += (_, _) => ++cells;

    canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(items, Is.EqualTo(2));
      Assert.That(cells, Is.Zero);
    });
  }
}
