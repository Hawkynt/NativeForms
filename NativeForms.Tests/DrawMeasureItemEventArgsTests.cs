using System.Drawing;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The public constructors of <see cref="DrawItemEventArgs"/> and <see cref="MeasureItemEventArgs"/> (#765): a
/// subclass paints or measures a row by hand with arguments of its own, as WinForms code does.
/// </summary>
[TestFixture]
internal sealed class DrawMeasureItemEventArgsTests {
  private static ITheme Theme => Application.Theme ?? Application.SystemTheme;

  [Test]
  public void Given_colours_When_the_row_is_not_selected_Then_it_paints_in_them() {
    var g = new RecordingGraphics();
    using var e = new DrawItemEventArgs(g, null, new(0, 0, 40, 16), 2, DrawItemState.None, Color.Navy, Color.Beige);

    e.DrawBackground();

    Assert.Multiple(() => {
      Assert.That(e.Graphics, Is.SameAs(g));
      Assert.That(e.Index, Is.EqualTo(2));
      Assert.That(e.Bounds, Is.EqualTo(new Rectangle(0, 0, 40, 16)));
      Assert.That(e.ForeColor, Is.EqualTo(Color.Navy));
      Assert.That(e.BackColor, Is.EqualTo(Color.Beige));
      Assert.That(e.Font, Is.EqualTo(Control.DefaultFont));
      Assert.That(g.Operations, Has.Some.StartsWith($"fill #{Color.Beige.ToArgb():X8}"));
    });
  }

  [Test]
  public void Given_a_selected_row_Then_it_takes_the_selection_colours() {
    var e = new DrawItemEventArgs(new RecordingGraphics(), null, new(0, 0, 40, 16), 0, DrawItemState.Selected, Color.Navy, Color.Beige);

    Assert.Multiple(() => {
      Assert.That(e.ForeColor, Is.EqualTo(Theme.SelectionText));
      Assert.That(e.BackColor, Is.EqualTo(Theme.SelectionBackground));
    });
  }

  [Test]
  public void Given_no_colours_Then_the_row_is_in_the_list_colours() {
    var font = new Hawkynt.NativeForms.Drawing.Font("Serif", 11);
    var e = new DrawItemEventArgs(new RecordingGraphics(), font, new(0, 0, 40, 16), 0, DrawItemState.Focus);

    Assert.Multiple(() => {
      Assert.That(e.ForeColor, Is.EqualTo(Theme.ControlText));
      Assert.That(e.BackColor, Is.EqualTo(Theme.FieldBackground));
      Assert.That(e.Font, Is.EqualTo(font));
      Assert.That(e.State, Is.EqualTo(DrawItemState.Focus));
    });
  }

  [Test]
  public void A_list_box_subclass_paints_its_rows_through_arguments_of_its_own() {
    var list = new RecolouredList { DrawMode = DrawMode.OwnerDrawFixed, Bounds = new(0, 0, 120, 60) };
    list.Items.Add("Alpha");
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(list);
    Application.Run(form, backend);

    var frame = backend.Created.OfType<HeadlessCanvasPeer>().Single().RaisePaint();

    Assert.That(frame.Operations, Has.Some.StartsWith($"fill #{Color.Beige.ToArgb():X8}"));
  }

  [Test]
  public void Measuring_by_hand_starts_at_the_given_height_and_no_width() {
    var g = new RecordingGraphics();
    var short_ = new MeasureItemEventArgs(g, 3);
    var tall = new MeasureItemEventArgs(g, 4, 20);

    Assert.Multiple(() => {
      Assert.That(short_.Graphics, Is.SameAs(g));
      Assert.That((short_.Index, short_.ItemHeight, short_.ItemWidth), Is.EqualTo((3, 0, 0)));
      Assert.That((tall.Index, tall.ItemHeight, tall.ItemWidth), Is.EqualTo((4, 20, 0)));
    });
  }

  private sealed class RecolouredList : ListBox {
    protected override void OnDrawItem(DrawItemEventArgs e) {
      using var args = new DrawItemEventArgs(e.Graphics, e.Font, e.Bounds, e.Index, e.State & ~DrawItemState.Selected, Color.Navy, Color.Beige);
      args.DrawBackground();
      base.OnDrawItem(args);
    }
  }
}
