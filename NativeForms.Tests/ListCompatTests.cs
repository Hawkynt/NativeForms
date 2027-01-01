using System.Collections.Generic;
using System.Linq;
using Hawkynt.NativeForms.Charting;
using Hawkynt.NativeForms.WinForms.Collections;

namespace Hawkynt.NativeForms.Tests;

/// <summary>The methods of a List&lt;T&gt; on a collection of the toolkit (#557), against List&lt;T&gt; itself.</summary>
[TestFixture]
internal sealed class ListCompatTests {
  private static readonly double[] Values = [5, 1, 4, 1, 3];

  private static (ChartPointCollection Mine, List<double> Oracle) Lists() {
    var series = new Chart { ChartType = ChartType.Line }.Series.Add("S");
    for (var i = 0; i < Values.Length; ++i)
      series.Points.AddXY(i, Values[i]);
    return (series.Points, [.. Values]);
  }

  private static IEnumerable<double> Y(IEnumerable<ChartPoint> points) => points.Select(static p => p.Y);

  [TestCase(1d)]
  [TestCase(4d)]
  [TestCase(9d)]
  public void Searches_find_what_a_List_finds(double wanted) {
    var (mine, oracle) = Lists();
    Assert.Multiple(() => {
      Assert.That(mine.FindIndex(p => p.Y == wanted), Is.EqualTo(oracle.FindIndex(y => y == wanted)));
      Assert.That(mine.Find(p => p.Y == wanted)?.X, Is.EqualTo(oracle.IndexOf(wanted) is >= 0 and var first ? first : null));
      Assert.That(mine.FindLast(p => p.Y == wanted)?.X, Is.EqualTo(oracle.LastIndexOf(wanted) is >= 0 and var last ? last : null));
      Assert.That(Y(mine.FindAll(p => p.Y >= wanted)), Is.EqualTo(oracle.FindAll(y => y >= wanted)));
      Assert.That(mine.Exists(p => p.Y == wanted), Is.EqualTo(oracle.Exists(y => y == wanted)));
      Assert.That(mine.TrueForAll(p => p.Y < wanted), Is.EqualTo(oracle.TrueForAll(y => y < wanted)));
    });
  }

  [Test]
  public void Copies_and_visits_go_through_every_item_in_order() {
    var (mine, oracle) = Lists();
    var seen = new List<double>();
    mine.ForEach(p => seen.Add(p.Y));
    Assert.Multiple(() => {
      Assert.That(seen, Is.EqualTo(oracle));
      Assert.That(mine.ConvertAll(static p => p.Y * 2), Is.EqualTo(oracle.ConvertAll(static y => y * 2)));
      Assert.That(Y(mine.GetRange(1, 3)), Is.EqualTo(oracle.GetRange(1, 3)));
    });
  }

  [Test]
  public void Changes_leave_what_a_List_leaves() {
    var (mine, oracle) = Lists();
    Assert.That(mine.RemoveAll(static p => p.Y == 1), Is.EqualTo(oracle.RemoveAll(static y => y == 1)));
    Assert.That(Y(mine), Is.EqualTo(oracle));

    mine.InsertRange(1, [new ChartPoint(8, 8), new ChartPoint(9, 9)]);
    oracle.InsertRange(1, [8, 9]);
    Assert.That(Y(mine), Is.EqualTo(oracle));

    mine.RemoveRange(0, 2);
    oracle.RemoveRange(0, 2);
    Assert.That(Y(mine), Is.EqualTo(oracle));
    Assert.That(() => mine.RemoveRange(2, 5), Throws.InstanceOf<ArgumentException>());

    mine.Sort(static (a, b) => b.Y.CompareTo(a.Y));
    oracle.Sort(static (a, b) => b.CompareTo(a));
    Assert.That(Y(mine), Is.EqualTo(oracle));

    mine.ReverseItems();
    oracle.Reverse();
    Assert.That(Y(mine), Is.EqualTo(oracle));
    Assert.That(mine, Has.All.Matches<ChartPoint>(p => p.Parent is not null), "a moved point still belongs to its series");

    IList<int> numbers = new List<int> { 3, 1, 2 };
    numbers.Sort();
    Assert.That(numbers, Is.Ordered);
  }
}
