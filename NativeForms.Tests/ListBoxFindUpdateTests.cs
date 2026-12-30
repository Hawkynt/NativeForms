using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The WinForms <see cref="ListBox"/> members code reaches for at run time (#765): <c>FindString</c> and
/// <c>FindStringExact</c> with <c>NoMatches</c>, the <c>BeginUpdate</c>/<c>EndUpdate</c> bracket, and a settable
/// <c>TopIndex</c> that scrolls the painted list and a platform list alike.
/// </summary>
[TestFixture]
internal sealed class ListBoxFindUpdateTests {
  private static ListBox List(int count = 4) {
    var list = new ListBox { Bounds = new(0, 0, 200, 120) };
    if (count == 4)
      list.Items.AddRange(["Alpha", "beta", "Gamma", "alphabet"]);
    else
      for (var i = 0; i < count; ++i)
        list.Items.Add("Row " + i);
    return list;
  }

  private static ListBox Realize(ListBox list, HeadlessBackend backend) {
    var form = new Form();
    form.Controls.Add(list);
    Application.Run(form, backend);
    return list;
  }

  [TearDown]
  public void Restore() => Application.PreferNativeWidgets = true;

  [Test]
  public void Given_items_When_searched_by_prefix_Then_the_first_match_ignoring_case_after_the_start_is_found() {
    var list = List();
    Assert.Multiple(() => {
      Assert.That(ListBox.NoMatches, Is.EqualTo(-1));
      Assert.That(list.FindString("alp"), Is.EqualTo(0));
      Assert.That(list.FindString("ALP", 0), Is.EqualTo(3), "the search starts after the start index");
      Assert.That(list.FindString("alp", 3), Is.EqualTo(0), "and wraps past the last item");
      Assert.That(list.FindString("zeta"), Is.EqualTo(ListBox.NoMatches));
      Assert.That(list.FindString(null), Is.EqualTo(ListBox.NoMatches));
      Assert.That(new ListBox().FindString("a"), Is.EqualTo(ListBox.NoMatches));
      Assert.That(() => list.FindString("a", 4), Throws.TypeOf<ArgumentOutOfRangeException>());
      Assert.That(() => list.FindString("a", -2), Throws.TypeOf<ArgumentOutOfRangeException>());
    });
  }

  [Test]
  public void Given_items_When_searched_for_a_whole_text_Then_only_an_equal_one_ignoring_case_is_found() {
    var list = List();
    Assert.Multiple(() => {
      Assert.That(list.FindStringExact("ALPHA"), Is.EqualTo(0));
      Assert.That(list.FindStringExact("alph"), Is.EqualTo(ListBox.NoMatches));
      Assert.That(list.FindStringExact("gamma", 2), Is.EqualTo(2), "the search wraps back to the start index");
    });
  }

  [Test]
  public void Given_an_update_bracket_When_items_change_inside_it_Then_the_list_holds_them_afterwards() {
    var list = Realize(List(), new HeadlessBackend());
    list.BeginUpdate();
    list.BeginUpdate();
    for (var i = 0; i < 10; ++i)
      list.Items.Add("More " + i);
    list.EndUpdate();
    list.EndUpdate();
    Assert.That(list.Items.Count, Is.EqualTo(14));
  }

  [Test]
  public void Given_a_painted_list_When_its_top_index_is_set_Then_it_scrolls_there_within_its_rows() {
    var list = Realize(List(50), new HeadlessBackend());
    Assert.That(list.IsNativeWidget, Is.False);

    list.TopIndex = 10;
    Assert.That(list.TopIndex, Is.EqualTo(10));

    list.TopIndex = 49;
    var last = list.TopIndex;
    list.TopIndex = 1000;
    Assert.Multiple(() => {
      Assert.That(last, Is.InRange(11, 48), "the last row stays at the bottom");
      Assert.That(list.TopIndex, Is.EqualTo(last));
    });

    list.TopIndex = -5;
    Assert.That(list.TopIndex, Is.EqualTo(0));
  }

  [Test]
  public void Given_a_list_before_it_is_shown_When_its_top_index_is_set_Then_it_opens_scrolled_there() {
    var list = List(50);
    list.TopIndex = 7;
    Realize(list, new HeadlessBackend());
    Assert.That(list.TopIndex, Is.EqualTo(7));
  }

  [Test]
  public void Given_a_platform_list_When_its_top_index_is_set_Then_the_widget_scrolls_there() {
    var backend = new HeadlessBackend { OfferNativeListBox = true };
    var list = Realize(List(50), backend);
    Assert.That(list.IsNativeWidget, Is.True);

    list.TopIndex = 12;

    Assert.Multiple(() => {
      Assert.That(list.TopIndex, Is.EqualTo(12));
      Assert.That(backend.Created.OfType<HeadlessListBoxPeer>().Single().TopIndex, Is.EqualTo(12));
    });
  }
}
