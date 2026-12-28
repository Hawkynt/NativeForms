using System.Drawing;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// What the removed <c>MenuItem</c> had beyond a themed row (#762): the highlight event, items the application
/// measures and draws, columns within a drop-down, and right-to-left drop-downs.
/// </summary>
[TestFixture]
internal sealed class MenuItemCapabilityTests {
  private static HeadlessPopupPeer Popup(HeadlessBackend backend, int index = 0)
      => backend.Created.OfType<HeadlessPopupPeer>().ElementAt(index);

  private static HeadlessPopupPeer Show(ContextMenuStrip menu, out HeadlessBackend backend, Panel? panel = null) {
    panel ??= new Panel();
    panel.Bounds = new(10, 10, 200, 150);
    backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(panel);
    Application.Run(form, backend);
    backend.Created.OfType<HeadlessCanvasPeer>().Single().ScreenOrigin = new(400, 300);
    menu.Show(panel, new Point(20, 30));
    return Popup(backend);
  }

  private static HeadlessCanvasPeer ShowBar(MenuStrip strip, out HeadlessBackend backend) {
    strip.Bounds = new(0, 0, 300, 24);
    backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(strip);
    Application.Run(form, backend);
    return backend.Created.OfType<HeadlessCanvasPeer>().Single();
  }

  private static int RowY(HeadlessBackend backend, int row) => 1 + (row * backend.Theme.RowHeight) + (backend.Theme.RowHeight / 2);

  // --- Highlight --------------------------------------------------------------------------------

  [Test]
  public void Given_AnOpenDropDown_When_ThePointerAndTheKeyboardMove_Then_TheHighlightedItemHearsIt() {
    var log = new List<string>();
    var menu = new ContextMenuStrip();
    foreach (var name in new[] { "a", "b" }) {
      var item = new ToolStripMenuItem(name);
      item.Highlighted += (s, _) => log.Add(((ToolStripItem)s!).Text + "+" + ((ToolStripItem)s!).Selected);
      item.SelectedChanged += (s, _) => log.Add(((ToolStripItem)s!).Text + "=" + ((ToolStripItem)s!).Selected);
      menu.Items.Add(item);
    }

    var popup = Show(menu, out var backend);
    popup.RaiseMouseMove(20, RowY(backend, 0));
    popup.RaiseMouseMove(25, RowY(backend, 0));
    popup.RaiseKeyDown(Keys.Down);
    menu.Close();

    Assert.That(log, Is.EqualTo(new[] { "a=True", "a+True", "a=False", "b=True", "b+True", "b=False" }));
  }

  [Test]
  public void Given_AMenuBar_When_ItsMenusOpen_Then_TheBarsItemsHearTheHighlight() {
    var log = new List<string>();
    var strip = new MenuStrip();
    foreach (var name in new[] { "File", "Edit" }) {
      var item = new ToolStripMenuItem(name);
      item.DropDownItems.Add(new ToolStripMenuItem("x"));
      item.Highlighted += (s, _) => log.Add(((ToolStripItem)s!).Text);
      strip.Items.Add(item);
    }

    var canvas = ShowBar(strip, out _);
    canvas.RaiseMouseMove(5, 5);
    canvas.RaiseMouseDown(5, 5);
    canvas.RaiseKeyDown(Keys.Right);
    Assert.Multiple(() => {
      Assert.That(log, Is.EqualTo(new[] { "File", "Edit" }));
      Assert.That(strip.Items[1].Selected, Is.True);
      Assert.That(strip.Items[0].Selected, Is.False);
    });
  }

  [Test]
  public void Given_AnyItem_When_PerformHighlight_Then_TheEventRunsWithoutAMenu() {
    var count = 0;
    var item = new ToolStripMenuItem("a") { Enabled = false };
    item.Highlighted += (_, _) => ++count;
    item.PerformHighlight();
    Assert.That((count, item.Selected), Is.EqualTo((1, false)));
  }

  [Test]
  public void Given_AnOpenDropDown_When_SelectIsCalled_Then_ItsRowIsHighlighted() {
    var menu = new ContextMenuStrip();
    var second = new ToolStripMenuItem("b");
    menu.Items.AddRange(new ToolStripMenuItem("a"), second);
    Show(menu, out _);
    second.Select();
    Assert.That(second.Selected, Is.True);
  }

  [Test]
  public void Given_AHandlerClosingTheMenu_When_AParentRowIsHighlighted_Then_NoSubmenuOpens() {
    var menu = new ContextMenuStrip();
    var parent = new ToolStripMenuItem("p");
    parent.DropDownItems.Add(new ToolStripMenuItem("c"));
    parent.Highlighted += (_, _) => menu.Close();
    menu.Items.Add(parent);
    var popup = Show(menu, out var backend);
    popup.RaiseMouseMove(20, RowY(backend, 0));
    Assert.Multiple(() => {
      Assert.That(menu.IsOpen, Is.False);
      Assert.That(backend.Created.OfType<HeadlessPopupPeer>().Count(), Is.EqualTo(1));
    });
  }

  // --- Owner draw -------------------------------------------------------------------------------

  private sealed class SwatchItem : ToolStripMenuItem {
    public readonly List<(int Index, Rectangle Bounds, DrawItemState State)> Drawn = [];

    public SwatchItem() => this.OwnerDraw = true;

    protected override void OnMeasureItem(MeasureItemEventArgs e) {
      base.OnMeasureItem(e);
      e.ItemHeight = 40;
      e.ItemWidth = 150;
    }

    protected override void OnDrawItem(DrawItemEventArgs e) {
      base.OnDrawItem(e);
      this.Drawn.Add((e.Index, e.Bounds, e.State));
      e.DrawBackground();
      e.Graphics.FillRectangle(Color.Red, e.Bounds);
    }
  }

  [Test]
  public void Given_AnOwnerDrawnItem_When_TheDropDownShows_Then_ItIsMeasuredAndDrawnByTheApplication() {
    var menu = new ContextMenuStrip();
    var swatch = new SwatchItem { Text = "swatch", Checked = true };
    menu.Items.AddRange(new ToolStripMenuItem("a"), swatch, new ToolStripMenuItem("c"));
    var popup = Show(menu, out var backend);
    var row = backend.Theme.RowHeight;
    var size = popup.ShowCalls.Single().Size;
    var g = popup.RaisePaint();
    var bounds = new Rectangle(1, 1 + row, size.Width - 2, 40);
    popup.RaiseMouseMove(20, 1 + row + 35);
    popup.RaisePaint();
    Assert.Multiple(() => {
      Assert.That(size, Is.EqualTo(new Size(2 + MenuDropDown.IconColumnWidth + 150 + MenuDropDown.ArrowColumnWidth, 2 + (2 * row) + 40)));
      Assert.That(g.DrewText("swatch"), Is.False, "the application draws the row");
      Assert.That(g.DrewText("a") && g.DrewText("c"), Is.True);
      Assert.That(swatch.Drawn, Is.EqualTo(new[] { (1, bounds, DrawItemState.Checked), (1, bounds, DrawItemState.Checked | DrawItemState.Selected) }));
      Assert.That(backend.LastBitmapSurface, Is.Not.Null, "the measuring surface");
    });
  }

  [Test]
  public void Given_AnOwnerDrawnItem_When_NobodyMeasures_Then_ItKeepsTheThemedSize() {
    var plain = new ContextMenuStrip();
    plain.Items.Add(new ToolStripMenuItem("caption") { ShortcutKeys = Keys.Control | Keys.C });
    var drawn = new ContextMenuStrip();
    var enabled = DrawItemState.None;
    var item = new ToolStripMenuItem("caption") { ShortcutKeys = Keys.Control | Keys.C, OwnerDraw = true, Enabled = false };
    item.DrawItem += (_, e) => enabled = e.State;
    drawn.Items.Add(item);
    var expected = Show(plain, out _).ShowCalls.Single().Size;
    var popup = Show(drawn, out _);
    popup.RaisePaint();
    Assert.That((popup.ShowCalls.Single().Size, enabled), Is.EqualTo((expected, DrawItemState.Disabled | DrawItemState.Grayed)));
  }

  [Test]
  public void Given_AnOwnerDrawnBarItem_When_TheBarPaints_Then_TheApplicationMeasuresAndDrawsIt() {
    var strip = new MenuStrip();
    var drawn = new List<Rectangle>();
    var item = new ToolStripMenuItem("File") { OwnerDraw = true };
    item.MeasureItem += (_, e) => e.ItemWidth = 70;
    item.DrawItem += (_, e) => drawn.Add(e.Bounds);
    strip.Items.Add(item);
    var g = ShowBar(strip, out _).RaisePaint();
    Assert.Multiple(() => {
      Assert.That(drawn.Distinct(), Is.EqualTo(new[] { new Rectangle(0, 0, 70 + (2 * MenuStrip.ItemPadding), 24) }));
      Assert.That(g.DrewText("File"), Is.False);
    });
  }

  // --- Columns ----------------------------------------------------------------------------------

  private static ContextMenuStrip Columns(out ToolStripMenuItem[] items) {
    var menu = new ContextMenuStrip();
    items = new[] { "a", "b", "c", "d", "e" }.Select(static t => new ToolStripMenuItem(t)).ToArray();
    items[2].Break = true;
    items[4].BarBreak = true;
    menu.Items.AddRange(items);
    return menu;
  }

  [Test]
  public void Given_BreakAndBarBreak_When_TheDropDownShows_Then_EachStartsAColumn() {
    var menu = Columns(out var items);
    var clicked = "";
    foreach (var item in items)
      item.Click += (s, _) => clicked += ((ToolStripItem)s!).Text;
    var popup = Show(menu, out var backend);
    var size = popup.ShowCalls.Single().Size;
    var column = 0;
    foreach (var item in items)
      column = Math.Max(column, MenuDropDown.IconColumnWidth + MenuDropDown.ArrowColumnWidth + backend.MeasureText(item.Text, backend.Theme.DefaultFont).Width);

    var g = popup.RaisePaint();
    var bar = 1 + (2 * column) + (MenuDropDown.ColumnBarWidth / 2);
    Assert.Multiple(() => {
      Assert.That(size, Is.EqualTo(new Size(2 + (3 * column) + MenuDropDown.ColumnBarWidth, 2 + (2 * backend.Theme.RowHeight))));
      Assert.That(g.Operations.Count(o => o.StartsWith("line") && o.Contains($"{bar},1")), Is.EqualTo(1), string.Join("\n", g.Operations));
    });
    popup.RaiseMouseDown(1 + column + 5, RowY(backend, 1));
    Assert.That(clicked, Is.EqualTo("d"));
  }

  [Test]
  public void Given_Columns_When_LeftAndRightArePressed_Then_TheHighlightChangesColumn() {
    var menu = Columns(out var items);
    var popup = Show(menu, out _);
    items[1].Select();
    popup.RaiseKeyDown(Keys.Right);
    var second = items[3].Selected;
    popup.RaiseKeyDown(Keys.Right);
    var third = items[4].Selected;
    popup.RaiseKeyDown(Keys.Left);
    popup.RaiseKeyDown(Keys.Left);
    Assert.That((second, third, items[0].Selected, menu.IsOpen), Is.EqualTo((true, true, true, true)));
  }

  [Test]
  public void Given_AFirstVisibleItemWithABreak_Then_NoEmptyColumnShows() {
    var menu = Columns(out var items);
    items[0].Available = items[1].Available = false;
    items[4].BarBreak = false;
    var popup = Show(menu, out var backend);
    Assert.That(popup.ShowCalls.Single().Size.Height, Is.EqualTo(2 + (3 * backend.Theme.RowHeight)));
  }

  // --- Right to left ----------------------------------------------------------------------------

  [Test]
  public void Given_ARightToLeftMenu_When_ItShows_Then_ItExtendsLeftAndMirrorsItsRows() {
    var menu = new ContextMenuStrip { RightToLeft = RightToLeft.Yes };
    var parent = new ToolStripMenuItem("parent") { Checked = true };
    parent.DropDownItems.Add(new ToolStripMenuItem("child"));
    menu.Items.Add(parent);
    var popup = Show(menu, out var backend);
    var shown = popup.ShowCalls.Single();
    popup.RaiseMouseMove(20, RowY(backend, 0));
    var child = Popup(backend, 1).ShowCalls.Single();
    Assert.Multiple(() => {
      Assert.That(shown.Location.X + shown.Size.Width, Is.EqualTo(420), "the point is its top right corner");
      Assert.That(child.Location.X + child.Size.Width, Is.EqualTo(shown.Location.X), "submenus open on the left");
      Assert.That(parent.DropDown.RightToLeft, Is.EqualTo(RightToLeft.Inherit));
    });
  }

  [Test]
  public void Given_ARightToLeftMenu_When_ItPaints_Then_EveryPartIsTheMirrorOfTheLeftToRightOne() {
    var texts = new List<(string Text, Rectangle Bounds, ContentAlignment Alignment)>[2];
    var widths = new int[2];
    for (var i = 0; i < 2; ++i) {
      var menu = new ContextMenuStrip { RightToLeft = i == 1 ? RightToLeft.Yes : RightToLeft.No };
      menu.Items.AddRange(new ToolStripMenuItem("a") { ShortcutKeys = Keys.F5 }, new ToolStripMenuItem("b") { Break = true });
      var popup = Show(menu, out _);
      widths[i] = popup.ShowCalls.Single().Size.Width;
      var g = new TextGraphics();
      popup.RaisePaint(g);
      texts[i] = g.Texts;
    }

    Assert.That(widths[1], Is.EqualTo(widths[0]));
    Assert.That(texts[1], Is.EqualTo(texts[0].Select(t => (t.Text, t.Bounds with { X = widths[0] - t.Bounds.Right },
      t.Alignment == ContentAlignment.MiddleLeft ? ContentAlignment.MiddleRight : ContentAlignment.MiddleLeft))));
  }

  [Test]
  public void Given_ARightToLeftControl_When_ItsMenuOpens_Then_TheMenuFollowsUnlessItSaysOtherwise() {
    var menu = new ContextMenuStrip();
    menu.Items.Add(new ToolStripMenuItem("a"));
    var shown = Show(menu, out _, new Panel { RightToLeft = RightToLeft.Yes }).ShowCalls.Single();
    var fixedMenu = new ContextMenuStrip { RightToLeft = RightToLeft.No };
    fixedMenu.Items.Add(new ToolStripMenuItem("a"));
    var kept = Show(fixedMenu, out _, new Panel { RightToLeft = RightToLeft.Yes }).ShowCalls.Single();
    Assert.That((shown.Location.X + shown.Size.Width, kept.Location.X), Is.EqualTo((420, 420)));
  }

  [Test]
  public void Given_ARightToLeftMenu_When_TheArrowKeysArePressed_Then_LeftOpensASubmenuAndRightClosesIt() {
    var menu = new ContextMenuStrip { RightToLeft = RightToLeft.Yes };
    var parent = new ToolStripMenuItem("parent");
    parent.DropDownItems.Add(new ToolStripMenuItem("child"));
    menu.Items.Add(parent);
    var popup = Show(menu, out _);
    parent.Select();
    popup.RaiseKeyDown(Keys.Left);
    var opened = parent.DropDown.IsOpen;
    popup.RaiseKeyDown(Keys.Right);
    Assert.That((opened, parent.DropDown.IsOpen, menu.IsOpen), Is.EqualTo((true, false, true)));
  }

  /// <summary>Records where each text goes and how it is aligned.</summary>
  private sealed class TextGraphics : IGraphics {
    public List<(string Text, Rectangle Bounds, ContentAlignment Alignment)> Texts { get; } = [];

    public void DrawText(string text, Font font, Color color, Rectangle bounds, ContentAlignment alignment = ContentAlignment.TopLeft) => this.Texts.Add((text, bounds, alignment));
    public Size MeasureText(string text, Font font) => RecordingGraphics.Measure(text);
    public void FillRectangle(Color color, Rectangle bounds) { }
    public void DrawRectangle(Color color, Rectangle bounds, int thickness = 1) { }
    public void FillEllipse(Color color, Rectangle bounds) { }
    public void DrawEllipse(Color color, Rectangle bounds, int thickness = 1) { }
    public void FillRoundedRectangle(Color color, Rectangle bounds, int radius) { }
    public void DrawRoundedRectangle(Color color, Rectangle bounds, int radius, int thickness = 1) { }
    public void DrawLine(Color color, int x1, int y1, int x2, int y2, int thickness = 1) { }
    public void DrawImage(IImage image, Rectangle bounds) { }
    public void PushClip(Rectangle bounds) { }
    public void PopClip() { }
  }
}
