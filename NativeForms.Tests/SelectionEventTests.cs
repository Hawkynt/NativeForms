using System.Globalization;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #1177: with <see cref="ControlBehavior.WindowsForms"/> a change made in code raises the events it raises in Windows Forms, in
/// that order and as often. <c>Fixtures/SelectionEvents.txt</c> holds what <c>tests/selection-events</c> measured there with
/// the same cases, <c>Fixtures/SelectionEventDifferences.txt</c>, under the reason for each, what the toolkit does otherwise even
/// so, and <c>Fixtures/SelectionEventDefaults.txt</c> what its own behaviour, the default, does otherwise than that.
/// </summary>
[TestFixture]
[NonParallelizable]
internal sealed class SelectionEventTests {
  private const string _Separator = " => ";

  private static readonly string[] _Controls = [
    nameof(ComboBox), nameof(ListBox), nameof(CheckedListBox), nameof(ListView), nameof(TreeView), nameof(TabControl),
    nameof(NumericUpDown), nameof(TrackBar), nameof(DateTimePicker), nameof(CheckBox), nameof(RadioButton),
  ];

  private CultureInfo _culture = CultureInfo.InvariantCulture;

  [SetUp]
  public void Invariant() {
    _culture = CultureInfo.CurrentCulture;
    CultureInfo.CurrentCulture = CultureInfo.InvariantCulture; // the culture the oracle ran in
  }

  [TearDown]
  public void Restore() {
    CultureInfo.CurrentCulture = _culture;
    Application.ResetControlBehavior();
  }

  private static Dictionary<string, string> Fixture(string name) {
    var results = new Dictionary<string, string>();
    foreach (var line in File.ReadLines(Path.Combine(TestContext.CurrentContext.TestDirectory, "Fixtures", name)))
      if (line.Length > 0 && line[0] != '#' && line.IndexOf(_Separator, StringComparison.Ordinal) is >= 0 and var at)
        results.Add(line[..at], line[(at + _Separator.Length)..]);
    return results;
  }

  private static string Run(SelectionEventCase item, bool shown) {
    var backend = new HeadlessBackend();
    return item.Run(shown, form => form.RealizeWindow(backend));
  }

  [Test]
  public void A_change_in_code_raises_the_events_of_Windows_Forms([ValueSource(nameof(_Controls))] string control, [Values] ControlBehavior behavior) {
    Application.ControlBehavior = behavior;
    var defaults = behavior == ControlBehavior.NativeForms ? Fixture("SelectionEventDefaults.txt") : [];
    var windows = Fixture("SelectionEvents.txt");
    var differences = Fixture("SelectionEventDifferences.txt");
    var count = 0;
    Assert.Multiple(() => {
      foreach (var item in SelectionEventCases.All) {
        if (!item.Name.StartsWith(control + " ", StringComparison.Ordinal))
          continue;

        foreach (var shown in (ReadOnlySpan<bool>)[false, true]) {
          var key = $"{item.Name} | {(shown ? "shown" : "unshown")}";
          var known = differences.TryGetValue(key, out var ours);
          var expected = known ? ours : windows[key];
          if (defaults.TryGetValue(key, out var own)) {
            Assert.That(own, Is.Not.EqualTo(expected), $"{key} is no different by default any more");
            expected = own;
          }

          Assert.That(Run(item, shown), Is.EqualTo(expected), key);
          if (known)
            Assert.That(ours, Is.Not.EqualTo(windows[key]), $"{key} is no difference any more");
          ++count;
        }
      }
    });
    Assert.That(count, Is.Positive);
  }

  [Test]
  public void A_strip_combo_box_shows_no_text_once_its_items_are_cleared() {
    var combo = new ToolStripComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
    combo.Items.AddRange(["a", "b"]);
    combo.SelectedIndex = 1;

    combo.Items.Clear();

    Assert.That(combo.Text, Is.Empty);
  }

  [Test]
  public void Every_known_difference_names_a_measured_case()
    => Assert.That(Fixture("SelectionEventDifferences.txt").Keys.Concat(Fixture("SelectionEventDefaults.txt").Keys).Except(Fixture("SelectionEvents.txt").Keys), Is.Empty);
}
