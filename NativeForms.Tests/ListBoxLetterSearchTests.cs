using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #1130: a letter typed on a painted list goes to the next item starting with it, one letter at a time however quickly they
/// follow. The items and the expected rows are those of a run of the real Windows Forms controls.
/// </summary>
[TestFixture]
public sealed class ListBoxLetterSearchTests {
  internal static readonly string[] Names = ["alpha", "beta", "bravo", "brown", "bbq", "gamma", "red", "rust", " space", "1one", "\u00e4rger", "[box]", "b"];

  private static HeadlessCanvasPeer Show(ListControl list) {
    list.UseNativeWidget = false;
    list.Bounds = new(0, 0, 200, 80);
    list.Items.AddRange(Names);
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(list);
    Application.Run(form, backend);
    list.Focus();
    return backend.Created.OfType<HeadlessCanvasPeer>().First(p => ReferenceEquals(p.AccessibleOwner, list));
  }

  private static int[] Type(HeadlessCanvasPeer canvas, string typed, Func<int> at) {
    var result = new int[typed.Length];
    for (var i = 0; i < typed.Length; ++i) {
      canvas.RaiseKeyPress(typed[i]);
      result[i] = at();
    }

    return result;
  }

  [TestCase("bro", new[] { 1, 6, 6 })]
  [TestCase("bbbbbb", new[] { 1, 2, 3, 4, 12, 1 })]
  [TestCase("bxr", new[] { 1, 1, 6 })]
  [TestCase("rrr", new[] { 6, 7, 6 })]
  [TestCase("BR", new[] { 1, 6 })]
  [TestCase("\u00c4", new[] { 10 })]
  [TestCase("[1", new[] { 11, 9 })]
  [TestCase(" s", new[] { 8, 8 })]
  public void Given_a_painted_list_When_letters_are_typed_Then_each_selects_the_next_match(string typed, int[] expected) {
    foreach (var list in new ListControl[] { new ListBox(), new CheckedListBox(), new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList } }) {
      var canvas = Show(list);
      list.SelectedIndex = 0;

      Assert.That(Type(canvas, typed, () => list.SelectedIndex), Is.EqualTo(expected), list.GetType().Name);
    }
  }

  [Test]
  public void Given_nothing_selected_When_a_letter_is_typed_Then_the_first_match_is_selected_once_and_scrolled_to() {
    var list = new ListBox();
    var canvas = Show(list);
    var changed = 0;
    list.SelectedIndexChanged += (_, _) => ++changed;

    canvas.RaiseKeyPress('[');
    canvas.RaiseKeyPress('[');

    Assert.Multiple(() => {
      Assert.That(list.SelectedIndex, Is.EqualTo(11));
      Assert.That(list.TopIndex, Is.GreaterThan(0));
      Assert.That(changed, Is.EqualTo(1));
    });
  }

  [TestCase(SelectionMode.MultiExtended, new[] { 2 })]
  [TestCase(SelectionMode.MultiSimple, new[] { 0 })]
  [TestCase(SelectionMode.None, new int[0])]
  public void Given_another_selection_mode_When_letters_are_typed_Then_the_caret_moves_and_it_selects_as_the_arrows_do(SelectionMode mode, int[] selected) {
    var list = new ListBox();
    var canvas = Show(list);
    canvas.RaiseKeyDown(Keys.Home);
    list.SelectionMode = mode;
    if (mode != SelectionMode.None)
      list.SetSelected(0, true);

    Assert.Multiple(() => {
      Assert.That(Type(canvas, "bb", () => list.FocusedIndex), Is.EqualTo(new[] { 1, 2 }));
      Assert.That(list.SelectedIndices, Is.EqualTo(selected));
    });
  }

  [Test]
  public void Given_MultiSimple_When_Space_is_typed_Then_it_toggles_and_searches_nothing() {
    var list = new ListBox { SelectionMode = SelectionMode.MultiSimple };
    var canvas = Show(list);
    canvas.RaiseKeyDown(Keys.Home);

    canvas.RaiseKeyDown(Keys.Space);
    canvas.RaiseKeyPress(' ');

    Assert.Multiple(() => {
      Assert.That(list.FocusedIndex, Is.Zero);
      Assert.That(list.SelectedIndices, Is.EqualTo(new[] { 0 }));
    });
  }

  [Test]
  public void Given_a_KeyPress_handler_When_it_takes_or_changes_the_letter_Then_the_search_follows() {
    var list = new ListBox();
    var canvas = Show(list);
    list.SelectedIndex = 0;
    list.KeyPress += (_, e) => {
      if (e.KeyChar == 'b')
        e.Handled = true;
      else
        e.KeyChar = 'g';
    };

    Assert.That(Type(canvas, "bx", () => list.SelectedIndex), Is.EqualTo(new[] { 0, 5 }));
  }

  [Test]
  public void Given_an_empty_list_When_a_letter_is_typed_Then_nothing_happens() {
    var list = new ListBox();
    var canvas = Show(list);
    list.Items.Clear();

    canvas.RaiseKeyPress('b');

    Assert.That(list.SelectedIndex, Is.EqualTo(-1));
  }
}
