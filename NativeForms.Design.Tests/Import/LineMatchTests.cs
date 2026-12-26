namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#620: which line of one version of a file each line of another version is.</summary>
[TestFixture]
internal sealed class LineMatchTests {
  [Test]
  public void Kept_lines_map_to_themselves_and_changed_lines_to_the_lines_they_replaced() {
    string[] before = ["a", "b", "c", "d", "e"];
    string[] after = ["using X;", "a", "b", "C1", "C2", "d", "e"];

    var (toBefore, toAfter) = LineMatch.Map(before, after);

    Assert.Multiple(() => {
      // The added first line maps to the start; "C1" and "C2" replaced "c".
      Assert.That(toBefore, Is.EqualTo(new[] { 0, 0, 1, 2, 2, 3, 4 }));
      Assert.That(toAfter, Is.EqualTo(new[] { 1, 2, 3, 5, 6 }));
    });
  }

  [Test]
  public void Removed_lines_map_to_the_kept_line_before_them() {
    string[] before = ["a", "#if X", "b", "#endif", "c"];
    string[] after = ["a", "b", "c"];

    var (toBefore, toAfter) = LineMatch.Map(before, after);

    Assert.Multiple(() => {
      Assert.That(toBefore, Is.EqualTo(new[] { 0, 2, 4 }));
      Assert.That(toAfter, Is.EqualTo(new[] { 0, 0, 1, 1, 2 }));
    });
  }

  [Test]
  public void Many_changes_are_matched_without_a_quadratic_table() {
    var before = Enumerable.Range(0, 20000).Select(i => "line " + i).ToArray();
    // Every fiftieth line gets a guard around it, as the C# import does to code it keeps aside.
    var after = before.SelectMany((l, i) => i % 50 == 0 ? new[] { "#if WINFORMS_ORIGINAL", l, "#endif" } : [l]).ToArray();

    var (toBefore, _) = LineMatch.Map(before, after);

    Assert.That(Enumerable.Range(0, after.Length).Where(i => !after[i].StartsWith('#')).All(i => before[toBefore[i]] == after[i]), Is.True);
  }
}
