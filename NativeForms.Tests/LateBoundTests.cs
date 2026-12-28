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
}
