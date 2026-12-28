using Hawkynt.NativeForms.Tests.Fakes;
using Hawkynt.NativeForms.WinForms;
using Size = System.Drawing.Size;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <c>MenuItem.CloneMenu</c> and <c>MergeMenu</c> of owner-drawn items (#1020): as in the .NET Framework, the original
/// measures and draws its copies.
/// </summary>
[TestFixture]
internal sealed class WinFormsMenuCloneTests {
  private sealed class Swatch : ToolStripMenuItem {
    public int Painted;

    protected override void OnDrawItem(DrawItemEventArgs e) {
      base.OnDrawItem(e);
      ++this.Painted;
    }
  }

  private static HeadlessPopupPeer Show(ContextMenuStrip menu, out HeadlessBackend backend) {
    backend = new HeadlessBackend();
    var form = new Form();
    Application.Run(form, backend);
    menu.Show(form, new System.Drawing.Point(5, 5));
    return backend.Created.OfType<HeadlessPopupPeer>().Single();
  }

  [Test]
  public void Given_AnOwnerDrawnItem_When_ItsCopyShows_Then_TheOriginalMeasuresAndDrawsIt([Values] bool merged) {
    var senders = new List<object?>();
    var original = new Swatch { Text = "swatch", OwnerDraw = true };
    original.MeasureItem += (s, e) => {
      senders.Add(s);
      e.ItemHeight = 40;
      e.ItemWidth = 150;
    };
    original.DrawItem += (s, _) => senders.Add(s);
    var source = new ContextMenuStrip();
    source.Items.Add(original);
    var copy = merged ? new ContextMenuStrip() : source.CloneMenu();
    if (merged)
      copy.MergeMenu(source);

    var popup = Show(copy, out _);
    var g = popup.RaisePaint();
    Assert.Multiple(() => {
      Assert.That(copy.Items[0], Is.Not.SameAs(original));
      Assert.That(popup.ShowCalls.Single().Size, Is.EqualTo(new Size(2 + MenuDropDown.IconColumnWidth + 150 + MenuDropDown.ArrowColumnWidth, 42)));
      Assert.That(g.DrewText("swatch"), Is.False, "the application draws the row");
      Assert.That(original.Painted, Is.EqualTo(1), "an override runs too");
      Assert.That(senders, Is.EqualTo(new object[] { original, original }));
    });
  }

  [Test]
  public void Given_AThemedItem_When_ItsCopyShows_Then_ItStaysThemed() {
    var source = new ContextMenuStrip();
    source.Items.Add(new ToolStripMenuItem("plain"));
    Assert.That(Show(source.CloneMenu(), out _).RaisePaint().DrewText("plain"), Is.True);
  }

  [Test]
  public void Given_TheDefaultItem_When_TheMenuShows_Then_ItsRowIsBold() {
    var menu = new ContextMenuStrip();
    menu.Items.Add(new ToolStripMenuItem("Open") { DefaultItem = true });
    menu.Items.Add(new ToolStripMenuItem("Close"));
    var g = Show(menu, out _).RaisePaint();
    Assert.That(g.TextDraws.Select(t => (t.Text, Bold: (t.Font.Style & Drawing.FontStyle.Bold) != 0)), Is.EqualTo(new[] { ("Open", true), ("Close", false) }));
  }
}
