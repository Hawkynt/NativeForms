using System.Collections;
using System.Collections.Specialized;
using System.Data;
using System.Drawing;
using System.Globalization;
using Hawkynt.NativeForms.WinForms.VisualBasic;
using Microsoft.VisualBasic.CompilerServices;

namespace Hawkynt.NativeForms.Tests;

/// <summary>The compatibility package's late-bound operators against the Visual Basic runtime's own (#1029, #1056).</summary>
[TestFixture]
internal sealed class LateBoundTests {
  private enum Level : byte { None, Low, High = 200 }

  private static readonly object?[] Values = [
    null, true, false, (sbyte)-1, (sbyte)5, (byte)1, (byte)200, (short)-1, (short)300, (ushort)1, ushort.MaxValue, -1, 0, 1, int.MaxValue, 1u, uint.MaxValue,
    -1L, 1L, long.MaxValue, long.MinValue, 0ul, 1ul, ulong.MaxValue, -1f, 1f, 0.1f, 16777216f, float.NaN, 1d, 0.1, -1d, double.NaN, double.PositiveInfinity, 16777217, 0.1m, 1m, -1m,
    1.0m, decimal.MaxValue, '\0', '1', 'a', 'B', "", "1", " 1 ", "-1", "a", "A", "b", "True", "false", "abc", "&HFF", "2020-01-02", "1e3", new DateTime(2020, 1, 2), DateTime.MinValue,
    new[] { 'a' }, new[] { '1' }, Array.Empty<char>(), DBNull.Value, Level.None, Level.Low, Level.High, DayOfWeek.Monday,
    TimeSpan.Zero, TimeSpan.FromHours(1), Guid.Empty, new Guid("11111111-2222-3333-4444-555555555555"), new DateTimeOffset(2020, 1, 2, 0, 0, 0, TimeSpan.Zero),
    new DateTimeOffset(2020, 1, 2, 1, 0, 0, TimeSpan.FromHours(1)), Color.Red, Color.FromArgb(255, 255, 0, 0), Point.Empty, new Point(1, 2), new Size(1, 2), new Rectangle(1, 2, 3, 4),
    new object(), new int[1], typeof(int), typeof(string),
  ];

  private static readonly (string Name, Func<object?, object?, bool, bool> Actual, Func<object?, object?, bool, bool> Expected)[] Comparisons = [
    ("=", LateBound.Equal, Operators.ConditionalCompareObjectEqual),
    ("<>", LateBound.NotEqual, Operators.ConditionalCompareObjectNotEqual),
    ("<", LateBound.Less, Operators.ConditionalCompareObjectLess),
    ("<=", LateBound.LessOrEqual, Operators.ConditionalCompareObjectLessEqual),
    (">", LateBound.Greater, Operators.ConditionalCompareObjectGreater),
    (">=", LateBound.GreaterOrEqual, Operators.ConditionalCompareObjectGreaterEqual),
  ];

  [Test]
  public void Every_pair_of_values_compares_as_in_the_Visual_Basic_runtime([Values] bool ignoreCase) {
    var wrong = new List<string>();
    foreach (var left in Values)
      foreach (var right in Values)
        foreach (var (name, actual, expected) in Comparisons) {
#if NETFRAMEWORK
          if (left is Guid || right is Guid)
            continue; // the runtime of .NET Framework does not order them yet
#endif
          var ours = Outcome(actual, left, right, ignoreCase);
          var theirs = Outcome(expected, left, right, ignoreCase);
          if (ours != theirs)
            wrong.Add($"{Text(left)} {name} {Text(right)}: {ours}, Visual Basic {theirs}");
        }
    Assert.That(wrong, Is.Empty, () => string.Join("\n", wrong.Take(60)));
  }

  [Test]
  public void Types_Visual_Basic_does_not_compare_say_so() {
    var error = Assert.Throws<InvalidCastException>(() => LateBound.Less(new Version(1, 0), 1));
    Assert.That(error!.Message, Is.EqualTo("Operator '<' is not defined for type 'Version' and type 'Int32'."));
  }

  private static readonly (string Name, Func<object?, object?, object?> Actual, Func<object?, object?, object?> Expected)[] Binary = [
    ("+", LateBound.Add, Operators.AddObject),
    ("-", LateBound.Subtract, Operators.SubtractObject),
    ("*", LateBound.Multiply, Operators.MultiplyObject),
    ("/", LateBound.Divide, Operators.DivideObject),
    ("\\", LateBound.IntegerDivide, Operators.IntDivideObject),
    ("Mod", LateBound.Modulo, Operators.ModObject),
    ("^", LateBound.Power, Operators.ExponentObject),
    ("And", LateBound.And, Operators.AndObject),
    ("Or", LateBound.Or, Operators.OrObject),
    ("Xor", LateBound.Xor, Operators.XorObject),
    ("<<", LateBound.ShiftLeft, Operators.LeftShiftObject),
    (">>", LateBound.ShiftRight, Operators.RightShiftObject),
    ("&", (left, right) => LateBound.Text(left) + LateBound.Text(right), Operators.ConcatenateObject),
  ];

  private static readonly (string Name, Func<object?, object?> Actual, Func<object?, object?> Expected)[] Unary = [
    ("Not", LateBound.Not, Operators.NotObject), ("-", LateBound.Negate, Operators.NegateObject),
  ];

  [Test]
  public void Every_pair_of_values_computes_as_in_the_Visual_Basic_runtime([Range(0, 12)] int index) {
    var (name, actual, expected) = Binary[index];
    var wrong = new List<string>();
    foreach (var left in Values.Append(new DateTime(2020, 1, 2, 3, 4, 5)))
      foreach (var right in Values.Append(new DateTime(2020, 1, 2, 3, 4, 5))) {
        if (BringsOperators(left) || BringsOperators(right))
          continue;
#if NETFRAMEWORK
        // Mistakes of the older runtime, corrected in .NET Core's: a date + Nothing in the wrong order, Mod by Nothing and by a small Decimal.
        if (name == "+" && left is DateTime && right is null || name == "Mod" && (left is sbyte && right is null || left is decimal.MaxValue && right is 0.1m))
          continue;
#endif
        var ours = Outcome(() => actual(left, right));
        var theirs = Outcome(() => expected(left, right));
        // The runtime keeps DBNull & DBNull as DBNull; as text it is empty.
        if (ours != theirs && !(name == "&" && left is DBNull && right is DBNull))
          wrong.Add($"{Text(left)} {name} {Text(right)}: {ours}, Visual Basic {theirs}");
      }
    Assert.That(wrong, Is.Empty, () => wrong.Count + "\n" + string.Join("\n", wrong.Take(60)));
  }

  [Test]
  public void Every_value_negates_as_in_the_Visual_Basic_runtime() {
    var wrong = new List<string>();
    foreach (var (name, actual, expected) in Unary)
      foreach (var value in Values.Where(v => !BringsOperators(v))) {
        var ours = Outcome(() => actual(value));
        var theirs = Outcome(() => expected(value));
        if (ours != theirs)
          wrong.Add($"{name} {Text(value)}: {ours}, Visual Basic {theirs}");
      }
    Assert.That(wrong, Is.Empty, () => string.Join("\n", wrong));
  }

  [Test]
  public void Dates_and_spans_compute_with_their_own_operators() {
    var date = new DateTime(2020, 1, 2);
    var hour = TimeSpan.FromHours(1);
    Assert.Multiple(() => {
      Assert.That(LateBound.Subtract(date.AddHours(1), date), Is.EqualTo(hour).And.EqualTo(Operators.SubtractObject(date.AddHours(1), date)));
      Assert.That(LateBound.Add(date, hour), Is.EqualTo(date.AddHours(1)).And.EqualTo(Operators.AddObject(date, hour)));
      Assert.That(LateBound.Subtract(date, hour), Is.EqualTo(date.AddHours(-1)));
      Assert.That(LateBound.Add(hour, hour), Is.EqualTo(TimeSpan.FromHours(2)));
      Assert.That(LateBound.Subtract(new DateTimeOffset(date, TimeSpan.Zero), new DateTimeOffset(date, hour)), Is.EqualTo(hour));
      Assert.Throws<InvalidCastException>(() => LateBound.Multiply(new Version(1, 0), 2));
    });
  }

  [Test]
  public void An_Object_is_indexed_as_in_the_Visual_Basic_runtime() {
    var table = new DataTable { Columns = { { "a", typeof(int) }, { "b", typeof(string) } }, Rows = { { 1, "x" } } };
    (object? Target, object?[] Indices)[] cases = [
      (new[] { 1, 2 }, [1]), (new[] { 1, 2 }, ["1"]), (new[] { 1, 2 }, [0.6]), (new[] { 1, 2 }, [5]), (new[] { 1, 2 }, [1, 1]), (new[,] { { 1, 2 }, { 3, 4 } }, [1, 0]),
      ("text", [2]), ("text", ["2"]), ("text", [9]), (new List<string> { "a", "b" }, [1]), (new ArrayList { 1, "z" }, [1L]), (new List<int>(), [0]),
      (new Dictionary<string, int> { ["k"] = 3 }, ["k"]), (new Dictionary<string, int>(), ["k"]), (new Hashtable { ["k"] = 4 }, ["k"]), (new Hashtable(), ["k"]),
      (new NameValueCollection { ["n"] = "v" }, ["n"]), (new NameValueCollection { ["n"] = "v" }, [0]), (table.Rows[0], ["b"]), (table.Rows[0], [0]), (table.DefaultView[0], ["a"]),
      (null, [0]), (new object(), [0]),
    ];
    var wrong = new List<string>();
    foreach (var (target, indices) in cases) {
      var ours = Outcome(() => LateBound.Index(target, indices));
      var theirs = Outcome(() => NewLateBinding.LateIndexGet(target!, (object?[])indices.Clone(), null!));
      if (ours != theirs)
        wrong.Add($"{Text(target)}({string.Join(", ", indices)}): {ours}, Visual Basic {theirs}");
    }
    Assert.That(wrong, Is.Empty, () => string.Join("\n", wrong));
  }

  [Test]
  public void An_Object_stores_by_index_as_in_the_Visual_Basic_runtime() {
    (Func<object?> Target, object?[] Indices, object? Value)[] cases = [
      (() => new[] { 1, 2 }, [1], "7"), (() => new[] { 1, 2 }, ["0"], 2.5), (() => new[] { 1, 2 }, [1], null), (() => new[] { 1, 2 }, [1], "x"), (() => new[] { 1, 2 }, [4], 1),
      (() => new[] { "a" }, [0], 5), (() => new object[1], [0], 5), (() => new[] { DayOfWeek.Monday }, [0], 3), (() => new[,] { { 1d, 2 } }, [0, 1], "1.5"),
      (() => new List<int> { 1 }, [0], 2.5), (() => new List<string> { "a" }, [0], 3), (() => new List<int> { 1 }, [3], 2), (() => new ArrayList { 1 }, [0], "q"),
      (() => new Dictionary<string, string> { ["a"] = "b" }, ["c"], 3), (() => new Hashtable(), ["c"], 3), (() => new NameValueCollection(), ["c"], 3),
      (() => null, [0], 1), (() => new object(), [0], 1),
    ];
    var wrong = new List<string>();
    foreach (var (create, indices, value) in cases) {
      object? mine = create(), its = create();
      var ours = Outcome(() => { LateBound.SetIndex(mine, indices, value); return Held(mine); });
      var theirs = Outcome(() => { NewLateBinding.LateIndexSet(its!, [.. indices, value], null!); return Held(its); });
      if (ours != theirs)
        wrong.Add($"{Text(mine)}({string.Join(", ", indices)}) = {Text(value)}: {ours}, Visual Basic {theirs}");
    }
    Assert.That(wrong, Is.Empty, () => string.Join("\n", wrong));
  }

  private static string Held(object? target) => target switch {
    IDictionary map => string.Join("|", map.Keys.Cast<object>().Select(k => k + "=" + Text(map[k]))),
    NameValueCollection values => string.Join("|", values.AllKeys.Select(k => k + "=" + values[k])),
    IEnumerable items => string.Join("|", items.Cast<object?>().Select(Text)),
    _ => "",
  };

  // The values whose types bring operators of their own; the runtime finds those through reflection.
  private static bool BringsOperators(object? value) => value is TimeSpan or DateTimeOffset or Point or Size or Rectangle or Color or Guid or Type;

  private static string Outcome(Func<object?> operation) {
    try {
      return Text(operation());
    } catch (System.Reflection.AmbiguousMatchException) {
      // The runtime's search for an operator of DateTime that takes the other type finds two; there is none.
      return nameof(InvalidCastException);
    } catch (Exception e) {
      return e.GetType().Name;
    }
  }

  private static string Outcome(Func<object?, object?, bool, bool> comparison, object? left, object? right, bool ignoreCase) {
    try {
      return comparison(left, right, ignoreCase).ToString();
    } catch (System.Reflection.AmbiguousMatchException) {
      // The runtime's search for an operator of System.Type; a type without one is an InvalidCastException.
      return nameof(InvalidCastException);
    } catch (Exception e) {
      return e.GetType().Name;
    }
  }

  private static string Text(object? value) => value is null ? "Nothing" : value.GetType().Name + " " + Convert.ToString(value, CultureInfo.InvariantCulture);

  [Test]
  public void A_missing_member_throws_what_the_Visual_Basic_runtime_throws() {
    foreach (var target in Values.Append(new int[1][,]).Append(new List<int>()).Append(new Dictionary<string, List<long[]>>()).Append(new KeyValuePair<short, DateTime>())) {
      var theirs = Assert.Catch(() => NewLateBinding.LateGet(target, null, "Frobnicate", [], null, null, null))!;
      var ours = LateBound.Missing(target, "Frobnicate");
      Assert.That(ours, Is.TypeOf(theirs.GetType()), $"{target}");
      if (target is not null)
        Assert.That(ours.Message, Is.EqualTo(theirs.Message));
    }
  }
}
