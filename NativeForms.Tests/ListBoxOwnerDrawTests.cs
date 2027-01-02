using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The rarer <see cref="ListBox"/> settings (PRD §7.4, #446): owner drawing through
/// <see cref="ListBox.DrawItem"/>/<see cref="ListBox.MeasureItem"/>, columns, sideways scrolling, sorting,
/// whole rows, always-visible bars, tab stops and the border — and which of them keep the painter.
/// </summary>
[TestFixture]
internal sealed class ListBoxOwnerDrawTests {
  private static HeadlessCanvasPeer Realize(Control control, HeadlessBackend? backend = null) {
    backend ??= new HeadlessBackend();
    var form = new Form { Bounds = new(0, 0, 640, 480) };
    form.Controls.Add(control);
    Application.Run(form, backend);
    return backend.Created.OfType<HeadlessCanvasPeer>().FirstOrDefault(c => c is not HeadlessPopupPeer)!; // none while promoted
  }

  private static string Hex(Color c) => $"#{c.A:X2}{c.R:X2}{c.G:X2}{c.B:X2}";

  /// <summary>A list of <paramref name="count"/> items named "item 0", "item 1", …, 22 pixels a row.</summary>
  private static ListBox ListOf(int count, int width = 120, int height = 110) {
    var list = new ListBox { Bounds = new(0, 0, width, height), ItemHeight = 22 };
    for (var i = 0; i < count; ++i)
      list.Items.Add($"item {i}");

    return list;
  }

  // --- DrawMode.OwnerDrawFixed -------------------------------------------------------------------

  [Test]
  public void Owner_drawn_fixed_rows_raise_DrawItem_once_per_visible_item_with_bounds_and_state() {
    var list = ListOf(10);
    list.DrawMode = DrawMode.OwnerDrawFixed;
    var drawn = new List<(int Index, Rectangle Bounds, DrawItemState State)>();
    list.DrawItem += (_, e) => drawn.Add((e.Index, e.Bounds, e.State));
    var canvas = Realize(list);
    list.SelectedIndex = 1;
    drawn.Clear();

    canvas.RaisePaint();

    var width = list.ContentWidthForTest();
    Assert.Multiple(() => {
      Assert.That(drawn.Select(d => d.Index), Is.EqualTo(new[] { 0, 1, 2, 3, 4 }), "five whole rows fit in 110 px");
      Assert.That(drawn[2].Bounds, Is.EqualTo(new Rectangle(0, 44, width, 22)));
      Assert.That(drawn[1].State.HasFlag(DrawItemState.Selected), Is.True);
      Assert.That(drawn[0].State, Is.EqualTo(DrawItemState.None));
    });
  }

  [Test]
  public void An_owner_drawn_list_leaves_the_rows_to_the_handler() {
    var list = ListOf(3);
    list.DrawMode = DrawMode.OwnerDrawFixed;
    var canvas = Realize(list);
    list.SelectedIndex = 0;

    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(g.TextDraws, Is.Empty, "no text of its own");
      Assert.That(g.Operations.Count(op => op.StartsWith("fill ", StringComparison.Ordinal)), Is.EqualTo(1), "only the background, no selection highlight");
    });
  }

  [Test]
  public void DrawItem_args_paint_the_background_text_colour_and_focus_ring_of_the_theme() {
    var list = ListOf(3);
    list.DrawMode = DrawMode.OwnerDrawFixed;
    list.DrawItem += (_, e) => {
      e.DrawBackground();
      e.Graphics.DrawText(list.Items[e.Index]!.ToString()!, e.Font, e.ForeColor, e.Bounds);
      e.DrawFocusRectangle();
    };
    var canvas = Realize(list);
    list.Focus();
    list.SelectedIndex = 1;

    var g = canvas.RaisePaint();
    var theme = list.Theme;

    Assert.Multiple(() => {
      Assert.That(g.Operations, Has.Some.StartsWith($"fill {Hex(theme.SelectionBackground)} 0,22,"));
      Assert.That(g.Operations, Has.Some.Contains($"\"item 1\" {Hex(theme.SelectionText)}"));
      Assert.That(g.Operations, Has.Some.Contains($"\"item 0\" {Hex(list.ForeColor)}"));
      Assert.That(g.Operations.Count(op => op.StartsWith("rect ", StringComparison.Ordinal)), Is.EqualTo(2), "the focus ring on the focused row, then the border");
    });
  }

  [Test]
  public void A_DrawItem_handler_is_clipped_to_its_row() {
    var list = ListOf(3);
    list.DrawMode = DrawMode.OwnerDrawFixed;
    list.DrawItem += (_, e) => e.Graphics.FillRectangle(Color.Red, new Rectangle(e.Bounds.X, e.Bounds.Y, e.Bounds.Width, 500));
    var canvas = Realize(list);

    var g = canvas.RaisePaint();

    Assert.That(g.OutOfBoundsOperations, Has.Count.EqualTo(3), "each row's oversized fill reaches past its own clip");
  }

  // --- DrawMode.OwnerDrawVariable ----------------------------------------------------------------

  [Test]
  public void Variable_rows_are_measured_once_per_item_and_laid_out_at_their_heights() {
    var list = ListOf(6, height: 200);
    list.DrawMode = DrawMode.OwnerDrawVariable;
    var measured = new List<int>();
    list.MeasureItem += (_, e) => {
      measured.Add(e.Index);
      e.ItemHeight = 10 + (e.Index * 10);
    };
    var bounds = new List<Rectangle>();
    list.DrawItem += (_, e) => bounds.Add(e.Bounds);
    var canvas = Realize(list);
    canvas.RaisePaint();
    bounds.Clear();
    canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(measured, Is.EqualTo(new[] { 0, 1, 2, 3, 4, 5 }), "asked once each, across two paints");
      Assert.That(bounds.Select(b => (b.Y, b.Height)), Is.EqualTo(new[] { (0, 10), (10, 20), (30, 30), (60, 40), (100, 50) }), "the 60 px row would not fit whole");
      Assert.That(list.GetItemHeight(3), Is.EqualTo(40));
      Assert.That(list.IndexFromPoint(5, 35), Is.EqualTo(2));
      Assert.That(list.IndexFromPoint(5, 99), Is.EqualTo(3));
    });
  }

  [Test]
  public void A_replaced_item_is_measured_again_and_the_others_are_not() {
    var list = ListOf(3);
    list.DrawMode = DrawMode.OwnerDrawVariable;
    var measured = new List<int>();
    list.MeasureItem += (_, e) => measured.Add(e.Index);
    var canvas = Realize(list);
    canvas.RaisePaint();
    measured.Clear();

    list.Items[1] = "new";
    canvas.RaisePaint();

    Assert.That(measured, Is.EqualTo(new[] { 1 }));
  }

  [Test]
  public void Variable_rows_scroll_to_the_last_row_that_still_fills_the_list() {
    var list = ListOf(10, height: 100);
    list.DrawMode = DrawMode.OwnerDrawVariable;
    list.MeasureItem += (_, e) => e.ItemHeight = e.Index == 9 ? 90 : 20;
    Realize(list).RaisePaint();

    list.EnsureVisible(9);

    Assert.That(list.TopIndex, Is.EqualTo(9), "the 90 px last row fills the list alone");
  }

  [Test]
  public void Variable_rows_and_columns_do_not_mix() {
    var list = new ListBox { MultiColumn = true };
    var variable = new ListBox { DrawMode = DrawMode.OwnerDrawVariable };

    Assert.Multiple(() => {
      Assert.Throws<ArgumentException>(() => list.DrawMode = DrawMode.OwnerDrawVariable);
      Assert.Throws<ArgumentException>(() => variable.MultiColumn = true);
    });
  }

  // --- MultiColumn -------------------------------------------------------------------------------

  [Test]
  public void Columns_flow_items_top_to_bottom_and_scroll_sideways() {
    var list = ListOf(20, width: 200, height: 110);
    list.MultiColumn = true;
    list.ColumnWidth = 80;
    var canvas = Realize(list);

    var g = canvas.RaisePaint();
    var bar = list.Theme.ScrollBarSize;
    var rows = (110 - bar) / 22; // the sideways bar takes the bottom strip

    Assert.Multiple(() => {
      Assert.That(list.GetItemRectangle(rows), Is.EqualTo(new Rectangle(80, 0, 80, 22)), "the first item of the second column");
      Assert.That(list.IndexFromPoint(85, 25), Is.EqualTo(rows + 1));
      Assert.That(g.TextDraws.Select(d => d.Text), Does.Contain("item 0").And.Contain($"item {(3 * rows) - 1}").And.Not.Contain($"item {3 * rows}"), "two whole columns and the part of a third that fits");
    });

    canvas.RaiseMouseWheel(-120);

    Assert.That(list.TopIndex, Is.EqualTo(rows), "a notch scrolls one column");
  }

  [Test]
  public void Arrow_keys_cross_columns_in_a_multi_column_list() {
    var list = ListOf(20, width: 200, height: 110);
    list.MultiColumn = true;
    list.ColumnWidth = 80;
    var canvas = Realize(list);
    list.SelectedIndex = 1;
    var rows = (110 - list.Theme.ScrollBarSize) / 22;

    canvas.RaiseKeyDown(Keys.Right);

    Assert.That(list.SelectedIndex, Is.EqualTo(1 + rows));
  }

  [Test]
  public void ColumnWidth_zero_means_the_default_column() {
    var list = ListOf(20);
    list.MultiColumn = true;
    Realize(list);

    Assert.That(list.GetItemRectangle(0).Width, Is.EqualTo(120));
  }

  // --- Sorted ------------------------------------------------------------------------------------

  [Test]
  public void A_sorted_list_keeps_added_items_in_culture_order() {
    var list = new ListBox { Sorted = true };
    list.Items.AddRange(["pear", "Apple", "banana", "apple", "Äpfel"]);

    var expected = new[] { "pear", "Apple", "banana", "apple", "Äpfel" }.Order(StringComparer.CurrentCulture).ToArray();
    Assert.That(list.Items, Is.EqualTo(expected));
  }

  [Test]
  public void Turning_Sorted_on_sorts_and_the_selection_follows_its_items() {
    var list = new ListBox { SelectionMode = SelectionMode.MultiExtended };
    list.Items.AddRange(["c", "a", "b"]);
    list.SetSelected(0, true); // "c"
    list.SetSelected(2, true); // "b"

    list.Sorted = true;

    Assert.Multiple(() => {
      Assert.That(list.Items, Is.EqualTo(new[] { "a", "b", "c" }));
      Assert.That(list.SelectedItems, Is.EqualTo(new[] { "b", "c" }));
    });
  }

  [Test]
  public void A_sorted_checked_list_keeps_each_check_on_its_item() {
    var list = new CheckedListBox();
    list.Items.AddRange(["c", "a", "b"]);
    list.SetItemChecked(0, true); // "c"

    list.Sorted = true;
    list.Items.Add("aa");

    Assert.Multiple(() => {
      Assert.That(list.Items, Is.EqualTo(new[] { "a", "aa", "b", "c" }));
      Assert.That(list.CheckedItems, Is.EqualTo(new[] { "c" }));
    });
  }

  [Test]
  public void A_sorted_promoted_list_shows_the_widget_the_sorted_items() {
    var backend = new HeadlessBackend { OfferNativeListBox = true };
    var list = new ListBox { Bounds = new(0, 0, 100, 100) };
    list.Items.AddRange(["b", "a"]);
    Realize(list, backend);

    list.Sorted = true;

    Assert.Multiple(() => {
      Assert.That(list.IsNativeWidget, Is.True, "sorting is the core's business, so the widget stays");
      Assert.That(backend.LastListBox!.Items, Is.EqualTo(new[] { "a", "b" }));
    });
  }

  // --- Scrolling, rows, tabs, border -------------------------------------------------------------

  [Test]
  public void A_horizontal_scrollbar_scrolls_rows_wider_than_the_list() {
    var list = ListOf(2, width: 100, height: 110);
    list.HorizontalScrollbar = true;
    list.HorizontalExtent = 300;
    var canvas = Realize(list);
    var bar = list.Theme.ScrollBarSize;

    canvas.RaiseMouseDown(100 - bar - 2, 110 - (bar / 2)); // the increase arrow at the bar's right end
    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(list.GetItemRectangle(0).X, Is.LessThan(0), "the rows moved left");
      Assert.That(list.GetItemRectangle(0).Width, Is.EqualTo(300));
      Assert.That(g.TextRects.First(t => t.Text == "item 0").Bounds.X, Is.LessThan(2));
    });
  }

  [Test]
  public void Without_HorizontalExtent_the_widest_row_sets_how_far_it_scrolls() {
    var list = new ListBox { Bounds = new(0, 0, 100, 110), HorizontalScrollbar = true };
    list.Items.Add(new string('x', 40)); // 280 px in the headless font
    Realize(list);

    Assert.That(list.GetItemRectangle(0).Width, Is.EqualTo((40 * 7) + 4));
  }

  [Test]
  public void IntegralHeight_shows_whole_rows_only() {
    var whole = ListOf(10, height: 100);
    var partial = ListOf(10, height: 100);
    partial.IntegralHeight = false;

    var wholeRows = Realize(whole).RaisePaint().TextDraws.Count;
    var partialRows = Realize(partial).RaisePaint().TextDraws.Count;

    Assert.Multiple(() => {
      Assert.That(wholeRows, Is.EqualTo(4));
      Assert.That(partialRows, Is.EqualTo(5));
    });
  }

  [Test]
  public void ScrollAlwaysVisible_keeps_the_bar_while_everything_fits() {
    var list = ListOf(2);
    list.ScrollAlwaysVisible = true;
    Realize(list);

    Assert.That(list.GetItemRectangle(0).Width, Is.EqualTo(120 - list.Theme.ScrollBarSize));
  }

  [Test]
  public void Tabs_advance_to_tab_stops_unless_UseTabStops_is_off() {
    var tabbed = new ListBox { Bounds = new(0, 0, 300, 50) };
    tabbed.Items.Add("a\tb");
    var plain = new ListBox { Bounds = new(0, 0, 300, 50), UseTabStops = false };
    plain.Items.Add("a\tb");

    var pieces = Realize(tabbed).RaisePaint().TextRects;
    var whole = Realize(plain).RaisePaint().TextRects;

    Assert.Multiple(() => {
      Assert.That(pieces.Select(p => p.Text), Is.EqualTo(new[] { "a", "b" }));
      Assert.That(pieces[1].Bounds.X - pieces[0].Bounds.X, Is.EqualTo(7 * 8), "eight average characters of the headless font");
      Assert.That(whole.Select(p => p.Text), Is.EqualTo(new[] { "a\tb" }));
    });
  }

  [Test]
  public void BorderStyle_None_paints_no_frame() {
    var framed = ListOf(1);
    var bare = ListOf(1);
    bare.BorderStyle = BorderStyle.None;

    Assert.Multiple(() => {
      Assert.That(framed.BorderStyle, Is.EqualTo(BorderStyle.Fixed3D));
      Assert.That(Realize(framed).RaisePaint().Operations, Has.Some.StartsWith("rect "));
      Assert.That(Realize(bare).RaisePaint().Operations, Has.None.StartsWith("rect "));
    });
  }

  // --- The native gate ---------------------------------------------------------------------------

  private static IEnumerable<TestCaseData> OffTheGate() {
    yield return new TestCaseData(new Action<ListBox>(static l => l.DrawMode = DrawMode.OwnerDrawFixed)).SetName("{m}(owner drawn)");
    yield return new TestCaseData(new Action<ListBox>(static l => l.MultiColumn = true)).SetName("{m}(columns)");
    yield return new TestCaseData(new Action<ListBox>(static l => l.HorizontalScrollbar = true)).SetName("{m}(horizontal bar)");
    yield return new TestCaseData(new Action<ListBox>(static l => l.ScrollAlwaysVisible = true)).SetName("{m}(bar always visible)");
    yield return new TestCaseData(new Action<ListBox>(static l => l.IntegralHeight = false)).SetName("{m}(partial rows)");
    yield return new TestCaseData(new Action<ListBox>(static l => l.UseTabStops = false)).SetName("{m}(no tab stops)");
    yield return new TestCaseData(new Action<ListBox>(static l => l.BorderStyle = BorderStyle.None)).SetName("{m}(no border)");
  }

  /// <summary>A list a platform list can show: default row height, plain rows.</summary>
  private static ListBox PromotableList() {
    var list = new ListBox { Bounds = new(0, 0, 120, 110) };
    list.Items.AddRange(["b", "a", "c"]);
    return list;
  }

  [TestCaseSource(nameof(OffTheGate))]
  public void A_setting_a_platform_list_cannot_show_keeps_the_painter(Action<ListBox> configure) {
    var list = PromotableList();
    var backend = new HeadlessBackend { OfferNativeListBox = true };
    Realize(list, backend);
    Assert.That(list.IsNativeWidget, Is.True, "promoted before the change");

    configure(list);

    Assert.That(list.IsNativeWidget, Is.False);
  }

  [Test]
  public void Back_to_normal_drawing_the_list_is_promoted_again() {
    var list = PromotableList();
    list.DrawMode = DrawMode.OwnerDrawFixed;
    Realize(list, new HeadlessBackend { OfferNativeListBox = true });
    Assert.That(list.IsNativeWidget, Is.False, "painted while owner-drawn");

    list.DrawMode = DrawMode.Normal;

    Assert.That(list.IsNativeWidget, Is.True);
  }

  // --- CheckedListBox ----------------------------------------------------------------------------

  [Test]
  public void A_checked_list_paints_its_own_rows_whatever_DrawMode_is_set_to() {
    var list = new CheckedListBox { Bounds = new(0, 0, 120, 50), DrawMode = DrawMode.OwnerDrawFixed };
    list.Items.Add("a");
    var raised = 0;
    list.DrawItem += (_, _) => ++raised;

    var g = Realize(list).RaisePaint();

    Assert.Multiple(() => {
      Assert.That(list.DrawMode, Is.EqualTo(DrawMode.Normal));
      Assert.That(raised, Is.Zero);
      Assert.That(g.TextDraws.Select(d => d.Text), Is.EqualTo(new[] { "a" }));
    });
  }

  [Test]
  public void ThreeDCheckBoxes_adds_a_sunken_edge_to_every_box() {
    var flat = new CheckedListBox { Bounds = new(0, 0, 120, 50) };
    flat.Items.Add("a");
    var sunken = new CheckedListBox { Bounds = new(0, 0, 120, 50), ThreeDCheckBoxes = true };
    sunken.Items.Add("a");

    var flatLines = Realize(flat).RaisePaint().Operations.Count(op => op.StartsWith("line ", StringComparison.Ordinal));
    var sunkenLines = Realize(sunken).RaisePaint().Operations.Count(op => op.StartsWith("line ", StringComparison.Ordinal));

    Assert.That(sunkenLines - flatLines, Is.EqualTo(8), "two lines deep on each of the four sides");
  }

  // --- DomainUpDown ------------------------------------------------------------------------------

  [Test]
  public void A_sorted_domain_keeps_its_items_in_order_and_its_selection() {
    var domain = new DomainUpDown();
    domain.Items.AddRange(["Zulu", "Alpha"]);
    domain.SelectedIndex = 0; // Zulu

    domain.Sorted = true;
    domain.Items.Add("Mike");

    Assert.Multiple(() => {
      Assert.That(domain.Items, Is.EqualTo(new[] { "Alpha", "Mike", "Zulu" }));
      Assert.That(domain.SelectedItem, Is.EqualTo("Zulu"));
    });
  }
}

/// <summary>Reads what the rows of a list get, for asserting row bounds.</summary>
internal static class ListBoxTestExtensions {
  public static int ContentWidthForTest(this ListBox list) => list.GetItemRectangle(0).Width;
}
